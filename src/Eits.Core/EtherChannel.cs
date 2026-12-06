namespace Eits.Core;

/// <summary>How a switch port joins its port-channel: LACP active, LACP passive, or a static bundle without LACP.</summary>
public enum ChannelMode { Active, Passive, On }
public enum MemberState { Bundled, Suspended, Down }

/// <summary>
/// Lab-only EtherChannel/LACP model. Parallel cables between two switches whose ports share a channel group act as one
/// logical port-channel. Negotiation is evaluated instantly from the saved port settings; no LACP frames, timers or real
/// network traffic exist. A member that cannot bundle is suspended and carries no frames, in any VLAN.
/// </summary>
public sealed class EtherChannel(LabState lab)
{
    public const int MaxGroup = 64;
    /// <summary>Most ports one switch may place in a single channel group, and most cables between two switches.</summary>
    public const int MaxMembers = 8;

    public sealed record Member(Link Cable, MemberState State, string Reason);
    public sealed record Bundle(Device Switch, int Group, ChannelMode Mode, Device? Partner, int? PartnerGroup, IReadOnlyList<Member> Members)
    {
        public IReadOnlyList<Link> Active => Members.Where(m => m.State == MemberState.Bundled).Select(m => m.Cable).ToArray();
        public bool Up => Members.Any(m => m.State == MemberState.Bundled);
        public string Protocol => Mode == ChannelMode.On ? "-" : "LACP";
        /// <summary>Aggregate capacity in Gb/s: every simulated switch port runs at 1 Gb/s.</summary>
        public int Gbps => Members.Count(m => m.State == MemberState.Bundled);
    }

    public static bool ValidGroup(int? group) => group is null or >= 1 and <= MaxGroup;
    public static bool ValidMode(ChannelMode? mode) => mode is null || Enum.IsDefined(mode.Value);
    /// <summary>Channel settings belong to switch ports only, come as a group-and-mode pair, and each group on a switch has one mode and at most <see cref="MaxMembers"/> ports.</summary>
    internal static bool ValidPorts(IEnumerable<(int? Group, ChannelMode? Mode)> ports, bool bridge)
    {
        var list = ports.ToArray();
        if (list.Any(p => !ValidGroup(p.Group) || !ValidMode(p.Mode) || p.Group.HasValue != p.Mode.HasValue || (!bridge && p.Group is not null))) return false;
        return list.Where(p => p.Group is not null).GroupBy(p => p.Group).All(g => g.Count() <= MaxMembers && g.Select(p => p.Mode).Distinct().Count() == 1);
    }
    static bool Compatible(ChannelMode a, ChannelMode b) =>
        a == ChannelMode.On ? b == ChannelMode.On : b != ChannelMode.On && (a == ChannelMode.Active || b == ChannelMode.Active);
    static bool SameVlans(Port a, Port b) =>
        a.TaggedVlans.Count > 0 ? b.TaggedVlans.Count > 0 && a.TaggedVlans.Order().SequenceEqual(b.TaggedVlans.Order()) : b.TaggedVlans.Count == 0 && a.AccessVlan == b.AccessVlan;

    /// <summary>Spanning tree sees a bundle as one port, so every member needs the same explicit cost and port-priority.</summary>
    static bool SameStp(Port a, Port b) => a.StpCost == b.StpCost && a.StpPriority == b.StpPriority;

    readonly Dictionary<(Guid, int), Bundle> cache = [];
    bool Up(Link l) => l.Enabled && l.PortA.Enabled && l.PortB.Enabled && lab.Get(l.A).Online && lab.Get(l.B).Online;
    Link[] Ports(Device sw) => lab.Links.Where(l => l.Has(sw.Id)).ToArray();
    /// <summary>The CLI alias of a switch port, matching <see cref="SwitchConsole"/>.</summary>
    public string Alias(Device sw, Link cable) => $"Gi1/0/{Array.IndexOf(Ports(sw), cable) + 1}";

    /// <summary>
    /// The far switch and group this group pairs with, judged by its first member in port order that faces a channel-group
    /// port on a switch. Link state is ignored on purpose: a failed member lowers capacity or takes the bundle down, but never
    /// changes which switch the bundle pairs with or whose VLAN settings the other members must match.
    /// </summary>
    (Device Peer, int Group, Link Reference)? Partner(Device sw, int group)
    {
        foreach (var l in Ports(sw).Where(l => l.At(sw.Id).ChannelGroup == group))
        {
            var peer = lab.Get(l.Other(sw.Id));
            if (peer.Kind == DeviceKind.Switch && l.At(peer.Id).ChannelGroup is int far) return (peer, far, l);
        }
        return null;
    }

    public IReadOnlyList<Bundle> Bundles(Device sw) => sw.Kind != DeviceKind.Switch ? [] :
        Ports(sw).Select(l => l.At(sw.Id).ChannelGroup).OfType<int>().Distinct().Order().Select(g => Get(sw, g)!).ToArray();

    public Bundle? Get(Device sw, int group)
    {
        if (cache.TryGetValue((sw.Id, group), out var known)) return known;
        var members = Ports(sw).Where(l => l.At(sw.Id).ChannelGroup == group).ToArray();
        if (members.Length == 0) return null;
        var mode = members[0].At(sw.Id).ChannelMode ?? ChannelMode.On;
        var partner = Partner(sw, group);
        var back = partner is { } p ? Partner(p.Peer, p.Group) : null;
        bool paired = partner is not null && back is { } b && b.Peer == sw && b.Group == group;
        var farMode = partner is { } q ? q.Reference.At(q.Peer.Id).ChannelMode ?? ChannelMode.On : mode;
        var rows = members.Select(l =>
        {
            if (!Up(l)) return new Member(l, MemberState.Down, "link down");
            var peer = lab.Get(l.Other(sw.Id));
            var far = l.At(peer.Id);
            string? problem =
                peer.Kind != DeviceKind.Switch ? $"{peer.Name} is not a switch" :
                far.ChannelGroup is null ? $"{peer.Name}'s port is not in a channel group" :
                partner is not { } pair ? "no partner" :
                peer != pair.Peer ? $"connects to {peer.Name}, but Po{group} pairs with {pair.Peer.Name}" :
                far.ChannelGroup != pair.Group ? $"{peer.Name}'s port is in Po{far.ChannelGroup}, not Po{pair.Group}" :
                !paired ? $"{peer.Name} Po{pair.Group} pairs with another switch" :
                !Compatible(mode, farMode) ? (mode == ChannelMode.Passive && farMode == ChannelMode.Passive
                    ? "both ends are LACP passive, so neither starts negotiation"
                    : $"mode mismatch: {Name(mode)} here, {Name(farMode)} on {peer.Name}") :
                !SameVlans(l.At(sw.Id), pair.Reference.At(sw.Id)) ? $"VLAN settings differ from {Alias(sw, pair.Reference)}" :
                !SameVlans(far, pair.Reference.At(peer.Id)) ? $"{peer.Name}'s VLAN settings differ from its other members" :
                !SameStp(l.At(sw.Id), pair.Reference.At(sw.Id)) ? $"spanning-tree settings differ from {Alias(sw, pair.Reference)}" :
                !SameStp(far, pair.Reference.At(peer.Id)) ? $"{peer.Name}'s spanning-tree settings differ from its other members" : null;
            return problem is null ? new Member(l, MemberState.Bundled, "bundled") : new Member(l, MemberState.Suspended, problem);
        }).ToArray();
        var bundle = new Bundle(sw, group, mode, paired ? partner!.Value.Peer : null, paired ? partner!.Value.Group : null, rows);
        cache[(sw.Id, group)] = bundle;
        return bundle;
    }
    public static string Name(ChannelMode mode) => mode switch { ChannelMode.Active => "LACP active", ChannelMode.Passive => "LACP passive", _ => "static on" };

    /// <summary>Whether a switch may send or accept frames on this cable. Ports outside a channel group are not affected.</summary>
    public bool Forwards(Device sw, Link cable) =>
        sw.Kind != DeviceKind.Switch || cable.At(sw.Id).ChannelGroup is not int g ||
        Get(sw, g)!.Members.Any(m => m.Cable == cable && m.State == MemberState.Bundled);

    /// <summary>
    /// The one member a frame uses to leave <paramref name="sw"/> through the bundle that holds <paramref name="cable"/>.
    /// Like source-MAC load balancing, the last byte of the source MAC picks among the bundled members in port order,
    /// so each sender's frames stay on one member and move to a survivor only when that member fails.
    /// </summary>
    public Link? Egress(Device sw, Link cable, string sourceMac)
    {
        if (cable.At(sw.Id).ChannelGroup is not int g) return cable;
        var active = Get(sw, g)!.Active;
        if (active.Count == 0) return null;
        var last = Convert.ToByte(sourceMac[^2..], 16);
        return active[last % active.Count];
    }
}
