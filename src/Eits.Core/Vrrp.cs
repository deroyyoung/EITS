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
/// Each layer 2 segment elects its own master, so separate LANs may reuse a group number and address.
/// Pings to the virtual address are answered by the master, which models RFC 9568's Accept_Mode set to true (the RFC defaults it to false).
/// Simplified: elections are instant (no advertisement, skew or master-down timers); one virtual address per group;
/// no authentication, object tracking, IPv6 or HSRP. Election memory is runtime only.
/// </remarks>
public sealed class Vrrp(LabState lab)
{
    public const int MaxGroupsPerInterface = 16;

    public sealed record Member(Device Router, Link Wire, int? Vlan, Addressing Address, VrrpGroup Group)
    {
        public bool Owner => Address.IPv4 == Group.Address;
        public int Effective => Owner ? 255 : Group.Priority;
        public (Guid, Guid, int?) Key => (Router.Id, Wire.Id, Vlan);
        public NetworkEngine.Interface Interface => new(Router, Wire, Address, Vlan);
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

    static IEnumerable<Member> Best(IEnumerable<Member> members) =>
        members.OrderByDescending(m => m.Effective).ThenByDescending(m => Number(m.Address.IPv4));

    /// <summary>
    /// The up members of <paramref name="member"/>'s group that share its layer 2 segment, itself included. Two routers share it
    /// only when frames pass both ways, since each must hear the other's advertisements; the segment is the closure of that
    /// relation, so every member of it computes the same segment and agrees on one election.
    /// </summary>
    IReadOnlyList<Member> Segment(Member member)
    {
        var up = Members(member.Group.Group, member.Group.Address).Where(Up).ToList();
        if (!up.Any(m => m.Key == member.Key)) up.Add(member);
        var net = new NetworkEngine(lab);
        var reached = up.ToDictionary(m => m.Key, m => net.Neighbors(m.Interface, virtualToo: false)
            .Select(h => (h.Interface.Device.Id, h.Interface.Cable!.Id, h.Interface.Vlan)).ToHashSet());
        var found = new List<Member> { member };
        for (var i = 0; i < found.Count; i++)
            foreach (var m in up)
                if (!found.Any(f => f.Key == m.Key) && reached[found[i].Key].Contains(m.Key) && reached[m.Key].Contains(found[i].Key))
                    found.Add(m);
        return found;
    }

    /// <summary>
    /// The master of <paramref name="member"/>'s segment, or null when the member is down. A master keeps its role until it goes
    /// down or a backup that may preempt it (preemption on, or the address owner) has a higher priority; with no master yet the
    /// best router wins. Each segment elects separately, so other LANs reusing the group and address do not interfere.
    /// </summary>
    public Member? Master(Member member)
    {
        if (!Up(member)) return null;
        var segment = Segment(member);
        var key = (member.Group.Group, member.Group.Address);
        var remembered = lab.VrrpMasters.TryGetValue(key, out var set) ? set : lab.VrrpMasters[key] = [];
        // A router that went down lost its role; forget it so it returns as a backup.
        remembered.RemoveWhere(k => !Members(key.Group, key.Address).Any(m => m.Key == k && Up(m)));
        var current = Best(segment.Where(m => remembered.Contains(m.Key))).FirstOrDefault();
        // RFC 9568 6.4.2: each backup decides for itself, so only challengers that may preempt are considered.
        var chosen = current is null ? Best(segment).First() :
            Best(segment.Where(m => (m.Group.Preempt || m.Owner) && m.Effective > current.Effective)).FirstOrDefault() ?? current;
        foreach (var m in segment) remembered.Remove(m.Key);
        remembered.Add(chosen.Key);
        if (lab.VrrpMasters.Count > 4096) lab.VrrpMasters.Remove(lab.VrrpMasters.Keys.First());
        return chosen;
    }

    /// <summary>The virtual addresses this router interface answers for as master.</summary>
    public IEnumerable<VrrpGroup> Mastered(Device router, Link wire, int? vlan, Addressing address) =>
        (address.Vrrp ?? []).Select(g => new Member(router, wire, vlan, address, g)).Where(m => Master(m)?.Key == m.Key).Select(m => m.Group);

    public string State(Member m) => !Up(m) ? "Init" : Master(m)?.Key == m.Key ? "Master" : "Backup";
}
