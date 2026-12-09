using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace Eits.Core;

public sealed record PlannedSubnet(string Network, string Mask, string UsableRange,
    string VlanHints, string Gateways, string Pools, string Devices)
{
    /// <summary>Devices with an adapter in this subnet, so the canvas can highlight them. Display only.</summary>
    public IReadOnlyList<Guid> DeviceIds { get; init; } = [];
}
public sealed record AddressPlanReport(IReadOnlyList<PlannedSubnet> Subnets, IReadOnlyList<string> Warnings);

/// <summary>Read-only IPv4 inventory of explicit adapter and DHCP configuration.</summary>
public static class AddressPlan
{
    readonly record struct Subnet(uint First, int Prefix)
    {
        public uint Mask => Prefix == 0 ? 0 : uint.MaxValue << (32 - Prefix);
        public uint Last => First | ~Mask;
        public string Cidr => $"{Dotted(First)}/{Prefix}";
        public bool Contains(uint address) => address >= First && address <= Last;
        public bool Usable(uint address) => Contains(address) && (Prefix >= 31 || (address != First && address != Last));
    }

    sealed class Entry(Subnet subnet)
    {
        public Subnet Subnet { get; } = subnet;
        public SortedSet<string> Vlans { get; } = new(StringComparer.Ordinal);
        public SortedSet<string> Gateways { get; } = new(StringComparer.Ordinal);
        public SortedSet<string> Pools { get; } = new(StringComparer.Ordinal);
        public SortedSet<string> Devices { get; } = new(StringComparer.Ordinal);
        public List<Guid> DeviceIds { get; } = [];
    }

    static bool IPv4(string? value, out uint address)
    {
        address = 0;
        if (value is null || !IpMath.Parse(value, out var ip) || ip.AddressFamily != AddressFamily.InterNetwork) return false;
        address = BinaryPrimitives.ReadUInt32BigEndian(ip.GetAddressBytes());
        return true;
    }

    static string Dotted(uint n) => $"{n >> 24}.{n >> 16 & 255}.{n >> 8 & 255}.{n & 255}";
    static Subnet Network(uint n, int p) => new(p == 0 ? 0 : n & (uint.MaxValue << (32 - p)), p);
    static string Join(IEnumerable<string> values) => string.Join(", ", values.DefaultIfEmpty("—"));

    public static AddressPlanReport Build(LabState lab)
    {
        var engine = new NetworkEngine(lab);
        var entries = new Dictionary<Subnet, Entry>();
        var warningSet = new HashSet<string>(StringComparer.Ordinal);
        var warnings = new List<string>();
        int omitted = 0;
        void Warn(string detail)
        {
            if (warnings.Count >= 250) { omitted++; return; }
            if (warningSet.Add(detail)) warnings.Add(detail);
        }
        Entry Get(Subnet network)
        {
            if (!entries.TryGetValue(network, out var entry)) entries.Add(network, entry = new(network));
            return entry;
        }
        void Gateway(Entry entry, string owner, string gateway)
        {
            if (string.IsNullOrWhiteSpace(gateway)) return;
            entry.Gateways.Add(gateway);
            if (!IPv4(gateway,out var address) || !entry.Subnet.Usable(address))
                Warn($"{owner}: gateway {gateway} is not a usable address in {entry.Subnet.Cidr}.");
        }

        var scopes = new List<(Device Server, DhcpScope Scope, Subnet Subnet, uint First, uint Last)>();
        foreach (var server in lab.Devices.Where(d => d.Kind == DeviceKind.Server))
            foreach (var scope in server.Server.DhcpScopes)
            {
                if (scope.Prefix is < 1 or > 30 || !IPv4(scope.Start, out var first) ||
                    !IPv4(scope.End, out var last) || first > last)
                {
                    Warn($"{server.Name}: DHCP pool has an invalid IPv4 range.");
                    continue;
                }
                var subnet = Network(first, scope.Prefix);
                if (!subnet.Usable(first) || !subnet.Usable(last))
                    Warn($"{server.Name}: DHCP pool {scope.Start}–{scope.End} leaves the usable range of {subnet.Cidr}.");
                scopes.Add((server, scope, subnet, first, last));
                var entry = Get(subnet);
                entry.Pools.Add($"{server.Name}: {scope.Start}–{scope.End}");
                Gateway(entry, $"{server.Name} DHCP", scope.Gateway);
                if (IPv4(scope.Gateway, out var gateway) && gateway >= first && gateway <= last)
                    Warn($"{server.Name}: DHCP pool {scope.Start}–{scope.End} includes its gateway {scope.Gateway}.");
            }

        for (int i = 0; i < scopes.Count; i++)
            for (int j = i + 1; j < scopes.Count; j++)
            {
                var a = scopes[i]; var b = scopes[j];
                if (a.First <= b.Last && b.First <= a.Last)
                    Warn($"Overlapping DHCP pools: {a.Server.Name} ({a.Scope.Start}–{a.Scope.End}) and {b.Server.Name} ({b.Scope.Start}–{b.Scope.End}).");
            }

        foreach (var device in lab.Devices)
            foreach (var adapter in engine.Adapters(device))
            {
                var address = adapter.Address;
                if (string.IsNullOrWhiteSpace(address.IPv4)) continue;
                var label = $"{device.Name} {engine.AdapterName(adapter)}";
                if (!IPv4(address.IPv4,out var ip) || address.Prefix4 is < 0 or > 32)
                {
                    Warn($"{label}: invalid IPv4 address or prefix.");
                    continue;
                }
                var subnet = Network(ip,address.Prefix4);
                var entry = Get(subnet);
                entry.Devices.Add($"{label}: {address.IPv4}");
                if (!entry.DeviceIds.Contains(device.Id)) entry.DeviceIds.Add(device.Id);
                if (!subnet.Usable(ip)) Warn($"{label}: {address.IPv4} is a network or broadcast address in {subnet.Cidr}.");
                var peerPort = adapter.Cable is { } wire && lab.Get(wire.Other(device.Id)).Kind == DeviceKind.Switch
                    ? wire.At(wire.Other(device.Id)) : null;
                if (adapter.Vlan is int tagged) entry.Vlans.Add($"{tagged} tagged");
                else if (peerPort is not null) entry.Vlans.Add($"{peerPort.AccessVlan} access/native");
                if (!device.IsGateway) Gateway(entry,label,address.Gateway4);
                // Only frames this adapter can exchange count: same-VLAN neighbors through switches, never an isolated VLAN.
                var domain = adapter.Cable is null ? [] : engine.Neighbors(adapter).Select(n => n.Interface).ToArray();
                foreach (var peer in domain.Where(n => n.Address.IPv4 == address.IPv4 && n.Device.Id != device.Id))
                {
                    var names = new[] { label, $"{peer.Device.Name} {engine.AdapterName(peer)}" }.Order(StringComparer.Ordinal).ToArray();
                    Warn($"Duplicate IPv4 {address.IPv4} on one broadcast domain: {names[0]} and {names[1]}.");
                }
                foreach (var s in scopes.Where(s => ip >= s.First && ip <= s.Last && (s.Subnet.Contains(ip)) && Serves(s.Server, s.Subnet, adapter, domain)))
                {
                    bool allocatedToDevice = s.Scope.Leases.TryGetValue(device.Id, out var lease) && IPv4(lease,out var leased) && leased == ip;
                    if (!allocatedToDevice)
                        Warn($"{label}: {address.IPv4} is inside {s.Server.Name}'s DHCP pool but is not recorded as its lease. Check for a static-address conflict.");
                }
            }

        // A pool applies to a cabled adapter only if its server can offer there: the server is on the adapter's broadcast
        // domain with an address in the pool's subnet, or a router interface there relays to the server from that subnet.
        // Uncabled devices keep the conservative check, since nothing yet shows they are isolated.
        bool Serves(Device server, Subnet subnet, NetworkEngine.Interface adapter, NetworkEngine.Interface[] domain)
        {
            if (adapter.Cable is null || !engine.Adapters(server).Any(i => i.Cable is not null)) return true;
            return domain.Any(n => n.Device.Id == server.Id && IPv4(n.Address.IPv4, out var at) && subnet.Contains(at) ||
                n.Device.Kind == DeviceKind.Router && n.Address.DhcpHelper is { } helper &&
                engine.Adapters(server).Any(i => i.Address.IPv4 == helper) && IPv4(n.Address.IPv4, out var giaddr) && subnet.Contains(giaddr));
        }

        var sorted = entries.Values.OrderBy(e => e.Subnet.First).ThenBy(e => e.Subnet.Prefix).ToArray();
        for (int i = 0; i < sorted.Length; i++)
            for (int j = i + 1; j < sorted.Length && sorted[j].Subnet.First <= sorted[i].Subnet.Last; j++)
                Warn($"Overlapping IPv4 definitions: {sorted[i].Subnet.Cidr} and {sorted[j].Subnet.Cidr}. Check masks and whether these networks are meant to be separate.");
        if (omitted > 0) warnings.Add("More findings exist; only the first 250 are shown.");
        return new(sorted.Select(e =>
        {
            var s = e.Subnet;
            var first = s.Prefix < 31 ? s.First + 1 : s.First;
            var last = s.Prefix < 31 ? s.Last - 1 : s.Last;
            return new PlannedSubnet(s.Cidr,Dotted(s.Mask),first == last ? Dotted(first) : $"{Dotted(first)}–{Dotted(last)}",
                Join(e.Vlans),Join(e.Gateways),Join(e.Pools),Join(e.Devices)) { DeviceIds = e.DeviceIds.ToArray() };
        }).ToArray(),warnings);
    }
}
