namespace Eits.Core;

public enum StpRole { Root, Designated, Alternate, Disabled }
public enum StpState { Forwarding, Discarding }

/// <summary>
/// Lab-only Rapid Spanning Tree (IEEE 802.1D-2004 clause 17 / 802.1w) for simulated switches. It is recomputed from the
/// current topology every time it is read, so failover and recovery take effect on the next simulated frame. It never
/// sends or receives real BPDUs.
/// <para>A bundled EtherChannel is one logical port: its first bundled member in lab order stands for the whole
/// port-channel, and every bundled member takes that port's role. Members that cannot bundle are disabled.</para>
/// <para>Simplifications: one common spanning tree for every VLAN (no per-VLAN or MST instances); every switch-to-switch
/// cable is point-to-point, so there are no backup ports; ports facing routers, firewalls and endpoints are edge ports;
/// convergence is immediate instead of a proposal/agreement exchange with timers; and spanning tree cannot be turned off.</para>
/// </summary>
public sealed class SpanningTree
{
    public const int DefaultBridgePriority = 32768;
    public const int DefaultPortPriority = 128;
    /// <summary>802.1D-2004 recommended long path cost for a 1 Gb/s link, the speed every simulated port reports.</summary>
    public const int DefaultPortCost = 20000;
    public const int MaxPortCost = 200_000_000;

    public static bool ValidBridgePriority(int? value) => value is null or (>= 0 and <= 61440) && value % 4096 is null or 0;
    public static bool ValidPortPriority(int? value) => value is null or (>= 0 and <= 240) && value % 16 is null or 0;
    public static bool ValidPortCost(int? value) => value is null or (>= 1 and <= MaxPortCost);

    public readonly record struct BridgeId(int Priority, string Mac) : IComparable<BridgeId>
    {
        public int CompareTo(BridgeId other) => Priority != other.Priority ? Priority.CompareTo(other.Priority) : string.CompareOrdinal(Mac, other.Mac);
        /// <summary>Cisco-style dotted MAC, for example 02ab.cdef.0123.</summary>
        public string Address => Mac.Replace("-", "").ToLowerInvariant() is var hex ? $"{hex[..4]}.{hex[4..8]}.{hex[8..]}" : "";
        public override string ToString() => $"{Priority}/{Address}";
    }
    public readonly record struct PortId(int Priority, int Number) : IComparable<PortId>
    {
        public int CompareTo(PortId other) => Priority != other.Priority ? Priority.CompareTo(other.Priority) : Number.CompareTo(other.Number);
        public override string ToString() => $"{Priority}.{Number}";
    }
    public sealed record PortStatus(Link Cable, string Alias, PortId Id, int Cost, StpRole Role, bool Edge)
    {
        public StpState State => Role is StpRole.Root or StpRole.Designated ? StpState.Forwarding : StpState.Discarding;
        public bool Forwarding => State == StpState.Forwarding;
    }
    public sealed record BridgeStatus(Device Switch, BridgeId Bridge, BridgeId Root, long RootCost, PortStatus? RootPort, IReadOnlyList<PortStatus> Ports)
    {
        public bool IsRoot => Bridge == Root;
    }

    readonly Dictionary<Guid, BridgeStatus> bridges = [];
    readonly Dictionary<(Guid Switch, Guid Cable), PortStatus> ports = [];

    public static BridgeId Identity(Device sw) =>
        new(sw.BridgePriority ?? DefaultBridgePriority, AdapterMac.Of(new NetworkEngine.Interface(sw, null, new Addressing())));
    public static int Cost(Port port) => port.StpCost ?? DefaultPortCost;
    /// <summary>A port-channel's default cost follows its bandwidth, as in 802.1D-2004: 20,000 divided by the bundled 1 Gb/s members.</summary>
    public static int Cost(Port port, int members) => port.StpCost ?? DefaultPortCost / Math.Max(1, members);

    public SpanningTree(LabState lab)
    {
        var switches = lab.Devices.Where(d => d.Kind == DeviceKind.Switch && d.Online).ToArray();
        var ids = switches.ToDictionary(s => s.Id, Identity);
        var numbered = switches.ToDictionary(s => s.Id, s => lab.Links.Where(l => l.Has(s.Id)).ToArray());
        var byId = switches.ToDictionary(s => s.Id);
        var channels = new EtherChannel(lab);
        // Bundled members collapse to one logical port, represented by the bundle's first member in lab order. Both ends
        // agree on it because a bundle's members are the same cables seen from either switch.
        EtherChannel.Bundle? Bundle(Guid sw, Link l) => l.At(sw).ChannelGroup is int g ? channels.Get(byId[sw], g) : null;
        Link Representative(Guid sw, Link l) => Bundle(sw, l) is { } b && b.Active.Contains(l) ? b.Active[0] : l;
        int PortCost(Guid sw, Link l) => Bundle(sw, l) is { } b && b.Active.Contains(l) ? Cost(l.At(sw), b.Active.Count) : Cost(l.At(sw));
        // A bundle's port number is its first member's in port order, bundled or not, so a member failure never changes it.
        // Bundled members always share cost and priority (EtherChannel suspends any that differ), so those are stable too.
        PortId Pid(Guid sw, Link l) => new(l.At(sw).StpPriority ?? DefaultPortPriority,
            Array.IndexOf(numbered[sw], Bundle(sw, l) is { } b && b.Active.Contains(l) ? b.Members[0].Cable : l) + 1);
        // A channel-group member that cannot bundle carries nothing, so spanning tree treats it as down.
        // So is a port that port security has err-disabled.
        var security = new PortSecurity(lab);
        bool Up(Link l) => l.Enabled && l.PortA.Enabled && l.PortB.Enabled && lab.Get(l.A).Online && lab.Get(l.B).Online &&
            channels.Forwards(lab.Get(l.A), l) && channels.Forwards(lab.Get(l.B), l) &&
            !security.ErrDisabled(lab.Get(l.A), l) && !security.ErrDisabled(lab.Get(l.B), l);
        bool Trunked(Link l) => ids.ContainsKey(l.A) && ids.ContainsKey(l.B) && Up(l);

        // Best root priority vector each bridge has heard: (root ID, root path cost, sender bridge ID, sender port ID,
        // receiving port ID). Path cost is a long: up to 200,000,000 per hop overflows int after 11 hops.
        // Bellman-Ford style relaxation converges because every comparison is a strict total order.
        var best = switches.ToDictionary(s => s.Id, s => (Root: ids[s.Id], Cost: 0L, Via: (Link?)null, Sender: ids[s.Id], SenderPort: default(PortId), Receiver: default(PortId)));
        var inter = lab.Links.Where(l => Trunked(l) && Representative(l.A, l) == l).ToArray();
        for (var changed = true; changed;)
        {
            changed = false;
            foreach (var link in inter)
                foreach (var (from, to) in new[] { (link.A, link.B), (link.B, link.A) })
                {
                    var sender = best[from];
                    // A bridge advertises only through a port that is not its own root port.
                    if (sender.Via == link) continue;
                    var candidate = (Root: sender.Root, Cost: sender.Cost + PortCost(to, link), Via: (Link?)link, Sender: ids[from],
                        SenderPort: Pid(from, link), Receiver: Pid(to, link));
                    var current = best[to];
                    if (Better(candidate, current) && candidate.Root.CompareTo(ids[to]) < 0)
                    {
                        best[to] = candidate;
                        changed = true;
                    }
                }
        }
        static bool Better((BridgeId Root, long Cost, Link? Via, BridgeId Sender, PortId SenderPort, PortId Receiver) a,
            (BridgeId Root, long Cost, Link? Via, BridgeId Sender, PortId SenderPort, PortId Receiver) b)
        {
            var c = a.Root.CompareTo(b.Root);
            if (c != 0) return c < 0;
            if (a.Cost != b.Cost) return a.Cost < b.Cost;
            c = a.Sender.CompareTo(b.Sender);
            if (c != 0) return c < 0;
            c = a.SenderPort.CompareTo(b.SenderPort);
            if (c != 0) return c < 0;
            return a.Receiver.CompareTo(b.Receiver) < 0;
        }

        foreach (var sw in switches)
        {
            var me = best[sw.Id];
            var rows = new List<PortStatus>();
            var followers = new List<(Link Member, Link Representative)>();
            for (var i = 0; i < numbered[sw.Id].Length; i++)
            {
                var link = numbered[sw.Id][i];
                var representative = Representative(sw.Id, link);
                if (representative != link) { followers.Add((link, representative)); continue; }
                var alias = Bundle(sw.Id, link) is { } bundle && bundle.Active.Contains(link) ? $"Po{bundle.Group}" : $"Gi1/0/{i + 1}";
                var pid = Pid(sw.Id, link);
                var cost = PortCost(sw.Id, link);
                StpRole role;
                bool edge = false;
                if (!Up(link)) role = StpRole.Disabled;
                else if (!Trunked(link)) { role = StpRole.Designated; edge = true; }
                else if (link == me.Via) role = StpRole.Root;
                else
                {
                    // Point-to-point segment: the end offering the better (root, cost, bridge, port) vector is designated.
                    var peer = link.Other(sw.Id);
                    var them = best[peer];
                    var mine = (me.Root, me.Cost, ids[sw.Id], pid);
                    var theirs = (them.Root, them.Cost, ids[peer], Pid(peer, link));
                    role = Compare(mine, theirs) < 0 ? StpRole.Designated : StpRole.Alternate;
                }
                var status = new PortStatus(link, alias, pid, cost, role, edge);
                rows.Add(status);
                ports[(sw.Id, link.Id)] = status;
            }
            // Other bundled members share the port-channel's role and do not get their own row.
            foreach (var (member, representative) in followers) ports[(sw.Id, member.Id)] = ports[(sw.Id, representative.Id)];
            bridges[sw.Id] = new BridgeStatus(sw, ids[sw.Id], me.Root, me.Cost, rows.FirstOrDefault(r => r.Role == StpRole.Root), rows);
        }
        static int Compare((BridgeId Root, long Cost, BridgeId Bridge, PortId Port) a, (BridgeId Root, long Cost, BridgeId Bridge, PortId Port) b)
        {
            var c = a.Root.CompareTo(b.Root);
            if (c != 0) return c;
            if (a.Cost != b.Cost) return a.Cost.CompareTo(b.Cost);
            c = a.Bridge.CompareTo(b.Bridge);
            return c != 0 ? c : a.Port.CompareTo(b.Port);
        }
    }

    public BridgeStatus? Bridge(Device sw) => bridges.GetValueOrDefault(sw.Id);
    /// <summary>True when this switch end of the cable forwards frames. Non-switch ends never run spanning tree.</summary>
    public bool Forwards(Device sw, Link cable) =>
        sw.Kind != DeviceKind.Switch || ports.TryGetValue((sw.Id, cable.Id), out var port) && port.Forwarding;
}
