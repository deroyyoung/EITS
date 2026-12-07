using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace Eits.Core;

/// <param name="Group">Virtual router ID, 1–255.</param>
/// <param name="Address">The virtual IPv4 address hosts use as their default gateway.</param>
/// <param name="Priority">1–254; the router whose own interface address is the virtual address always counts as 255.</param>
/// <param name="Preempt">Whether this router takes over from a lower-priority master.</param>
public sealed record VrrpGroup(int Group, string Address, int Priority = 100, bool Preempt = true);

/// <summary>
/// Simulated VRRP first-hop redundancy. Elects one master router per group and lets it answer for the virtual address and MAC.
/// It reads lab state and keeps only runtime election memory; nothing here sends real VRRP or ARP traffic.
/// </summary>
/// <remarks>
/// Modeled on VRRP version 3 for IPv4 (RFC 9568) with Cisco IOS-style commands: the highest priority wins, the higher primary
/// address breaks a tie, the address owner counts as 255 and always preempts, other routers preempt only when preemption is on,
/// and the master answers ARP for the virtual address with the virtual MAC 00-00-5E-00-01-{VRID}.
/// Simplified: elections are instant (no advertisement, skew or master-down timers); routers in a group are assumed to share
/// the segment; one virtual address per group; no authentication, object tracking, IPv6 or HSRP. Election memory is runtime only.
/// </remarks>
public sealed class Vrrp(LabState lab)
{
    public const int MaxGroupsPerInterface = 16;

    public sealed record Member(Device Router, Link Wire, int? Vlan, Addressing Address, VrrpGroup Group)
    {
        public bool Owner => Address.IPv4 == Group.Address;
        public int Effective => Owner ? 255 : Group.Priority;
        public (Guid, Guid, int?) Key => (Router.Id, Wire.Id, Vlan);
    }

    public static string VirtualMac(int group) => $"00-00-5E-00-01-{group:X2}";
    /// <summary>A router-independent identity for the virtual router, so hosts' ARP entries survive a failover.</summary>
    public static Guid VirtualId(int group, string address)
    {
        Span<byte> bytes = stackalloc byte[16];
        bytes.Clear();
        bytes[0] = 0x56; bytes[1] = 0x52; bytes[2] = (byte)group;
        if (IpMath.Parse(address, out var ip)) ip.GetAddressBytes().CopyTo(bytes[4..]);
        return new Guid(bytes);
    }

    static bool Unicast(string? text) =>
        text is not null && IpMath.Parse(text, out var ip) && ip.AddressFamily == AddressFamily.InterNetwork &&
        ip.GetAddressBytes()[0] is > 0 and < 224 && !IPAddress.IsLoopback(ip);
    /// <summary>Checks one interface's saved groups.</summary>
    public static bool Valid(List<VrrpGroup>? groups) =>
        groups is null || groups.Count is >= 1 and <= MaxGroupsPerInterface &&
        groups.All(g => g is not null && g.Group is >= 1 and <= 255 && Unicast(g.Address) && g.Priority is >= 1 and <= 254) &&
        groups.Select(g => g.Group).Distinct().Count() == groups.Count && groups.Select(g => g.Address).Distinct().Count() == groups.Count;

    /// <summary>Every router interface configured for this group and virtual address, up or not.</summary>
    public IEnumerable<Member> Members(int group, string address)
    {
        foreach (var link in lab.Links)
            foreach (var router in new[] { lab.Get(link.A), lab.Get(link.B) }.Where(d => d.Kind == DeviceKind.Router))
            {
                var port = link.At(router.Id);
                if (port.Network.Vrrp?.FirstOrDefault(g => g.Group == group && g.Address == address) is { } own)
                    yield return new(router, link, null, port.Network, own);
                foreach (var sub in port.Subinterfaces ?? [])
                    if (sub.Network.Vrrp?.FirstOrDefault(g => g.Group == group && g.Address == address) is { } tagged)
                        yield return new(router, link, sub.Vlan, sub.Network, tagged);
            }
    }

    /// <summary>Init when the interface cannot take part: router or link down, or no IPv4 address in the virtual address's subnet.</summary>
    public bool Up(Member m)
    {
        var link = m.Wire; var far = lab.Get(link.Other(m.Router.Id));
        if (!lab.Links.Contains(link) || !link.Enabled || !link.PortA.Enabled || !link.PortB.Enabled || !m.Router.Online || !far.Online) return false;
        if (m.Vlan is int vlan && link.At(m.Router.Id).Subinterfaces?.FirstOrDefault(s => s.Vlan == vlan)?.Enabled != true) return false;
        if (new PortSecurity(lab).ErrDisabled(far, link)) return false;
        return IpMath.Parse(m.Address.IPv4, out var ip) && ip.AddressFamily == AddressFamily.InterNetwork &&
            IpMath.Parse(m.Group.Address, out var vip) && IpMath.Matches(vip, ip, m.Address.Prefix4);
    }

    static uint Number(string ip) => IpMath.Parse(ip, out var a) ? BinaryPrimitives.ReadUInt32BigEndian(a.GetAddressBytes()) : 0;

    /// <summary>
    /// The current master, or null when no configured router is up. A master keeps its role until it goes down or a router with a
    /// higher priority preempts it; with nothing remembered the best router wins.
    /// </summary>
    public Member? Master(int group, string address)
    {
        var key = (group, address);
        var up = Members(group, address).Where(Up).ToArray();
        if (up.Length == 0) { lab.VrrpMasters.Remove(key); return null; }
        var best = up.OrderByDescending(m => m.Effective).ThenByDescending(m => Number(m.Address.IPv4)).First();
        var current = lab.VrrpMasters.TryGetValue(key, out var remembered) ? up.FirstOrDefault(m => m.Key == remembered) : null;
        var chosen = current is null || best.Key != current.Key && best.Effective > current.Effective && (best.Group.Preempt || best.Owner)
            ? best : current;
        lab.VrrpMasters[key] = chosen.Key;
        return chosen;
    }

    /// <summary>The virtual addresses this router interface answers for as master.</summary>
    public IEnumerable<VrrpGroup> Mastered(Device router, Link wire, int? vlan, Addressing address) =>
        (address.Vrrp ?? []).Where(g => Master(g.Group, g.Address)?.Key == (router.Id, wire.Id, vlan));

    public string State(Member m) => !Up(m) ? "Init" : Master(m.Group.Group, m.Group.Address)?.Key == m.Key ? "Master" : "Backup";
}
