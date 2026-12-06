using System.Net;
using System.Net.Sockets;
using System.Text.Json.Serialization;

namespace Eits.Core;

/// <summary>A router's saved OSPF process: single-area OSPFv2 for IPv4, always area 0.</summary>
public sealed class OspfProcess
{
    public const int MaxNetworks = 64;
    public int ProcessId { get; set; } = 1;
    /// <summary>Configured router ID; null means the highest IPv4 address on an interface that is up.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RouterId { get; set; }
    /// <summary>network statements, stored with the address already masked by the wildcard.</summary>
    public List<OspfNetwork> Networks { get; set; } = [];
    internal OspfProcess Clone() => new() { ProcessId = ProcessId, RouterId = RouterId, Networks = [.. Networks] };
    internal static bool Valid(OspfProcess? p) => p is null ||
        p.ProcessId is >= 1 and <= 65535 && (p.RouterId is null || Ospf.ValidRouterId(p.RouterId)) &&
        p.Networks is { Count: <= MaxNetworks } && p.Networks.All(n => n is not null && Ospf.TryNetwork(n.Address, n.Wildcard, out var canonical) && canonical == n) &&
        p.Networks.Distinct().Count() == p.Networks.Count;
}
/// <summary>An OSPF network statement in area 0: interfaces whose address matches Address under Wildcard run OSPF.</summary>
public sealed record OspfNetwork(string Address, string Wildcard);
/// <summary>Per-interface OSPF settings on a router port or subinterface. Null fields use the defaults.</summary>
public sealed class OspfInterface
{
    public const int DefaultCost = 1, DefaultHello = 10;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? Cost { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? Hello { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? Dead { get; set; }
    /// <summary>true for passive-interface: the network is advertised, but no hellos are sent and no neighbors form.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public bool? Passive { get; set; }
    internal bool Empty => Cost is null && Hello is null && Dead is null && Passive is null;
    internal OspfInterface Clone() => new() { Cost = Cost, Hello = Hello, Dead = Dead, Passive = Passive };
    internal static bool Valid(OspfInterface? o) => o is null || !o.Empty &&
        o.Cost is null or (>= 1 and <= 65535) && o.Hello is null or (>= 1 and <= 65535) && o.Dead is null or (>= 1 and <= 65535) && o.Passive is null or true;
}

/// <summary>
/// Lab-only single-area OSPFv2. Neighbors, the shortest-path tree and OSPF routes are computed on demand from the current
/// lab, like spanning tree, so checks and graders never change state. Two routers become FULL neighbors when OSPF runs on
/// both interfaces, neither is passive, simulated frames reach each other in both directions (so VLANs, spanning tree,
/// port-channels and port security all matter), and their subnet, hello and dead intervals match and router IDs differ.
/// There are no hello packets, timers, DR/BDR election, LSA flooding or areas other than 0. No real traffic is sent.
/// </summary>
public sealed class Ospf(LabState lab)
{
    public const int Distance = 110;
    public sealed record InterfaceState(Device Router, NetworkEngine.Interface Iface, string Alias, IPAddress Address, int Prefix,
        int Cost, int Hello, int Dead, bool Passive, bool Up)
    {
        internal (Guid, Guid?, int?) Key => (Router.Id, Iface.Cable?.Id, Iface.Vlan);
        public string Network => $"{IpMath.FirstAddress(Address, Prefix)}/{Prefix}";
    }
    public sealed record Neighbor(InterfaceState Local, InterfaceState Remote, IPAddress RouterId);
    public sealed record Route(string Network, NetworkEngine.Interface Output, string Alias, IPAddress NextHop, int Metric);
    public sealed record Status(bool Configured, int ProcessId, IPAddress? RouterId, bool RouterIdConfigured,
        IReadOnlyList<InterfaceState> Interfaces, IReadOnlyList<Neighbor> Neighbors, IReadOnlyList<Route> Routes,
        IReadOnlyDictionary<InterfaceState, List<string>> Problems);

    public static bool ValidRouterId(string text) =>
        IpMath.Parse(text, out var ip) && ip.AddressFamily == AddressFamily.InterNetwork && !ip.Equals(IPAddress.Any);
    static uint Value(IPAddress ip) { var b = ip.GetAddressBytes(); return (uint)(b[0] << 24 | b[1] << 16 | b[2] << 8 | b[3]); }
    static IPAddress Ip(uint v) => new([(byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v]);
    /// <summary>Parses a network statement and masks its address with the wildcard, as IOS stores it.</summary>
    public static bool TryNetwork(string address, string wildcard, out OspfNetwork network)
    {
        network = new("", "");
        if (!IpMath.Parse(address, out var a) || a.AddressFamily != AddressFamily.InterNetwork ||
            !IpMath.Parse(wildcard, out var w) || w.AddressFamily != AddressFamily.InterNetwork) return false;
        network = new(Ip(Value(a) & ~Value(w)).ToString(), w.ToString());
        return true;
    }
    internal static bool Covers(OspfNetwork n, IPAddress ip)
    {
        var w = Value(IPAddress.Parse(n.Wildcard));
        return (Value(ip) & ~w) == Value(IPAddress.Parse(n.Address));
    }

    readonly NetworkEngine engine = new(lab);
    readonly Dictionary<Guid, (IPAddress? Id, List<InterfaceState> Interfaces)> routers = [];
    List<Neighbor>? adjacencies;
    readonly Dictionary<InterfaceState, List<string>> problems = [];

    (IPAddress? Id, List<InterfaceState> Interfaces) Router(Device r)
    {
        if (routers.TryGetValue(r.Id, out var known)) return known;
        var result = ((IPAddress?)null, new List<InterfaceState>());
        if (r.Kind == DeviceKind.Router && r.Online && r.Ospf is { } process && lab.Devices.Contains(r))
        {
            // Up means what the router workspace shows: an err-disabled switch port at the far end takes the cable down.
            var security = new PortSecurity(lab);
            var up = engine.Interfaces(r).Where(i => i.Cable is null || !security.CableDown(i.Cable)).ToHashSet();
            IPAddress? highest = null;
            foreach (var iface in engine.Adapters(r))
            {
                if (!IpMath.Parse(iface.Address.IPv4, out var ip) || ip.AddressFamily != AddressFamily.InterNetwork) continue;
                bool isUp = up.Contains(iface);
                if (isUp && (highest is null || Value(ip) > Value(highest))) highest = ip;
                if (!process.Networks.Any(n => Covers(n, ip))) continue;
                var settings = Settings(r, iface);
                int hello = settings?.Hello ?? OspfInterface.DefaultHello;
                result.Item2.Add(new(r, iface, engine.AdapterName(iface), ip, iface.Address.Prefix4, settings?.Cost ?? OspfInterface.DefaultCost,
                    hello, settings?.Dead ?? hello * 4, settings?.Passive == true, isUp));
            }
            result.Item1 = process.RouterId is { } configured ? IPAddress.Parse(configured) : highest;
        }
        routers[r.Id] = result;
        return result;
    }
    static OspfInterface? Settings(Device r, NetworkEngine.Interface iface)
    {
        var port = iface.Cable!.At(r.Id);
        return iface.Vlan is int vlan ? port.Subinterfaces?.FirstOrDefault(s => s.Vlan == vlan)?.Ospf : port.Ospf;
    }

    List<string> Problems(InterfaceState s) => problems.TryGetValue(s, out var list) ? list : problems[s] = [];
    /// <summary>FULL adjacencies, each listed once from each end, plus why reachable OSPF routers did not become neighbors.</summary>
    IReadOnlyList<Neighbor> Adjacencies()
    {
        if (adjacencies is not null) return adjacencies;
        adjacencies = [];
        var speaking = lab.Devices.Where(d => d.Kind == DeviceKind.Router).Select(d => (Device: d, State: Router(d)))
            .Where(x => x.State.Id is not null).SelectMany(x => x.State.Interfaces.Where(i => i.Up && !i.Passive)).ToList();
        var byKey = speaking.ToDictionary(s => s.Key);
        // Which OSPF interfaces each one's simulated frames reach.
        var reach = speaking.ToDictionary(s => s, s => engine.Neighbors(s.Iface).Select(h => h.Interface)
            .Select(i => byKey.GetValueOrDefault((i.Device.Id, i.Cable?.Id, i.Vlan))).OfType<InterfaceState>().Where(o => o.Router != s.Router).ToHashSet());
        foreach (var local in speaking)
            foreach (var remote in reach[local].OrderBy(r => Value(r.Address)))
            {
                if (!reach[remote].Contains(local))
                {
                    Problems(local).Add($"{remote.Router.Name} ({remote.Address}) receives this router's hellos, but its hellos do not arrive here.");
                    continue;
                }
                var localId = Router(local.Router).Id!; var remoteId = Router(remote.Router).Id!;
                if (local.Prefix != remote.Prefix || !IpMath.Matches(remote.Address, local.Address, local.Prefix))
                    Problems(local).Add($"{remote.Router.Name} ({remote.Address}/{remote.Prefix}) is on a different subnet or mask than {local.Address}/{local.Prefix}.");
                else if (local.Hello != remote.Hello || local.Dead != remote.Dead)
                    Problems(local).Add($"{remote.Router.Name} ({remote.Address}) uses hello {remote.Hello}, dead {remote.Dead}; this interface uses hello {local.Hello}, dead {local.Dead}. They must match.");
                else if (localId.Equals(remoteId))
                    Problems(local).Add($"{remote.Router.Name} ({remote.Address}) has the same router ID, {remoteId}. Router IDs must be unique.");
                else adjacencies.Add(new(local, remote, remoteId));
            }
        return adjacencies;
    }

    /// <summary>The OSPF view from one router: its interfaces, neighbors and the routes its shortest-path tree gives.</summary>
    public Status For(Device router)
    {
        var (id, interfaces) = Router(router);
        if (router.Ospf is not { } process) return new(false, 0, null, false, [], [], [], new Dictionary<InterfaceState, List<string>>());
        if (id is null) return new(true, process.ProcessId, null, false, interfaces, [], [], new Dictionary<InterfaceState, List<string>>());
        var all = Adjacencies();
        var mine = all.Where(a => a.Local.Router == router).ToArray();
        return new(true, process.ProcessId, id, process.RouterId is not null, interfaces, mine, Routes(router, all),
            interfaces.Where(problems.ContainsKey).ToDictionary(i => i, i => problems[i]));
    }

    List<Route> Routes(Device source, IReadOnlyList<Neighbor> all)
    {
        // Dijkstra over routers. Each edge costs the outgoing interface's cost; ties keep the path found first, in router-ID order.
        var dist = new Dictionary<Guid, int> { [source.Id] = 0 };
        var first = new Dictionary<Guid, Neighbor>();
        var done = new HashSet<Guid>();
        var edges = all.ToLookup(a => a.Local.Router.Id);
        while (true)
        {
            var next = dist.Where(d => !done.Contains(d.Key)).OrderBy(d => d.Value).ThenBy(d => Value(Router(lab.Get(d.Key)).Id!)).Select(d => (Guid?)d.Key).FirstOrDefault();
            if (next is not Guid at) break;
            done.Add(at);
            foreach (var edge in edges[at].OrderBy(e => Value(e.RouterId)).ThenBy(e => Value(e.Remote.Address)))
            {
                var to = edge.Remote.Router.Id;
                var cost = dist[at] + edge.Local.Cost;
                if (done.Contains(to) || dist.TryGetValue(to, out var known) && known <= cost) continue;
                dist[to] = cost;
                first[to] = at == source.Id ? edge : first[at];
            }
        }
        var connected = Router(source).Interfaces.Where(i => i.Up).Select(i => i.Network)
            .Concat(engine.Interfaces(source).Where(i => IpMath.Parse(i.Address.IPv4, out var ip) && ip.AddressFamily == AddressFamily.InterNetwork)
                .Select(i => $"{IpMath.FirstAddress(IPAddress.Parse(i.Address.IPv4), i.Address.Prefix4)}/{i.Address.Prefix4}")).ToHashSet();
        var best = new Dictionary<string, Route>();
        foreach (var (router, cost) in dist.Where(d => d.Key != source.Id).OrderBy(d => d.Value).ThenBy(d => Value(Router(lab.Get(d.Key)).Id!)))
            foreach (var advertised in Router(lab.Get(router)).Interfaces.Where(i => i.Up))
            {
                var network = advertised.Network;
                var metric = cost + advertised.Cost;
                if (connected.Contains(network) || best.TryGetValue(network, out var known) && known.Metric <= metric) continue;
                var hop = first[router];
                best[network] = new(network, hop.Local.Iface, hop.Local.Alias, hop.Remote.Address, metric);
            }
        return [.. best.Values.OrderBy(r => Value(IPAddress.Parse(r.Network.Split('/')[0]))).ThenBy(r => int.Parse(r.Network.Split('/')[1]))];
    }
}
