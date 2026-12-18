using System.Net;
using System.Net.Sockets;

namespace Eits.Core;

public enum PacketStage { Origin, Resolution, Switch, Receive, Forward, Reply, Delivered, Failed }
public record PacketStep(PacketStage Stage, Guid? DeviceId, Guid? CableId, string Description, int? Vlan = null);
public record PacketResult(bool Success, string Message, IReadOnlyList<string> Trace)
{
    public long? SimulatedElapsedMs { get; init; }
    public Guid? ResponderId { get; init; }
    public IReadOnlyList<PacketStep> Steps { get; init; } = [];
    public override string ToString() => $"{(Success ? "PASS" : "FAIL")}  {Message}";
}
public sealed class NetworkEngine(LabState lab)
{
    /// <param name="Vrid">Set on the virtual interface a VRRP master answers with for that group's virtual address.</param>
    public record Interface(Device Device, Link? Cable, Addressing Address, int? Vlan = null, int? Vrid = null);
    /// <param name="Vlan">For a switch: the VLAN the frame is in there. Null for the end device.</param>
    public record FrameStep(Guid DeviceId, Guid CableId, string Label, int? Vlan = null);
    public record L2Hop(Interface Interface, IReadOnlyList<FrameStep> Path);
    /// <param name="virtualToo">Also list the VRRP virtual addresses this router currently answers for as master.</param>
    public IEnumerable<Interface> Interfaces(Device d, bool virtualToo = false) => d.Kind == DeviceKind.Switch ? [] :
        // A gateway's interface on a cable that port security has err-disabled is down: no connected route or OSPF use.
        d.IsGateway ? lab.Links.Where(l => l.Has(d.Id) && Active(l) && !new PortSecurity(lab).CableDown(l)).SelectMany(l => PortInterfaces(d,l,virtualToo:virtualToo))
        : [new Interface(d, lab.Links.FirstOrDefault(l => l.Has(d.Id)), HostAddress(d))];
    // A host whose DHCP lease has expired no longer uses that IPv4 address: it neither sends from it nor answers ARP for it,
    // whatever its ARP cache or the server's lease table says. Its IPv6 settings are unaffected.
    Addressing HostAddress(Device d) => DhcpLeases.Expired(lab, d) ? d.Network with { IPv4 = "", Gateway4 = "" } : d.Network;
    IEnumerable<Interface> PortInterfaces(Device d, Link wire, bool includeDown=false, bool virtualToo=false)
    {
        var port = wire.At(d.Id);
        yield return new(d, wire, d.IsGateway ? port.Network : HostAddress(d));
        if (virtualToo && d.Kind == DeviceKind.Router)
            foreach (var g in new Vrrp(lab).Mastered(d,wire,null,port.Network))
                yield return new(d,wire,VirtualAddress(g.Address,port.Network),null,g.Group);
        if (d.Kind == DeviceKind.Router && port.Subinterfaces is { } subinterfaces)
            foreach (var sub in subinterfaces.Where(s=>includeDown||s.Enabled))
            {
                yield return new(d,wire,sub.Network,sub.Vlan);
                if (virtualToo && sub.Enabled)
                    foreach (var g in new Vrrp(lab).Mastered(d,wire,sub.Vlan,sub.Network))
                        yield return new(d,wire,VirtualAddress(g.Address,sub.Network),sub.Vlan,g.Group);
            }
    }
    // A VRRP address has its own IPv4 identity, but uses the same access lists as its actual ingress/egress port.
    static Addressing VirtualAddress(string ip,Addressing port) =>
        new() {IPv4=ip,Prefix4=port.Prefix4,AclIn=port.AclIn,AclOut=port.AclOut};
    // A VRRP owner answers for its own address with the virtual MAC, so prefer the virtual interface when both share an address.
    // A master's physical address differs from the virtual one, so both stay: each answers ARP for its own address.
    static IEnumerable<L2Hop> OnePerPort(IEnumerable<L2Hop> hops) =>
        hops.GroupBy(h => (h.Interface.Device.Id, h.Interface.Cable?.Id, h.Interface.Vlan, h.Interface.Address.IPv4, h.Interface.Address.IPv6))
            .Select(g => g.OrderBy(h => h.Interface.Vrid is null).First());
    public IEnumerable<Interface> Adapters(Device d) => d.Kind == DeviceKind.Switch ? [] :
        d.IsGateway ? lab.Links.Where(l=>l.Has(d.Id)).SelectMany(l=>PortInterfaces(d,l,true)) :
        Interfaces(d);

    public string AdapterName(Interface iface)
    {
        if(!iface.Device.IsGateway)return "Ethernet";
        var index=lab.Links.Where(l=>l.Has(iface.Device.Id)).ToList().IndexOf(iface.Cable!);
        return $"Gi0/{index}"+(iface.Vlan is int vlan?$".{vlan}":"");
    }

    public IReadOnlyList<ArpRow> ArpEntries(Device d)
    {
        if(!d.Online || !lab.Devices.Contains(d))return [];
        var rows=new List<ArpRow>();
        foreach(var iface in Interfaces(d))
        {
            if(!IpMath.Parse(iface.Address.IPv4,out var local)||local.AddressFamily!=AddressFamily.InterNetwork)continue;
            var remembered=lab.LearnedArp.Entries(iface).ToArray();
            if(remembered.Length==0)continue;
            var reachable=OnePerPort(Neighbors(iface)).Select(n=>n.Interface).ToArray();
            var current=reachable
                .Where(n=>IpMath.Parse(n.Address.IPv4,out var ip)&&ip.AddressFamily==AddressFamily.InterNetwork)
                .ToLookup(n=>n.Address.IPv4,StringComparer.Ordinal);
            foreach(var (ip,entry) in remembered)
            {
                // A static NAT global is answered by the NAT router's outside interface, as Walk resolves it.
                var peers=current[ip].Concat(reachable.Where(n=>Nat.AnswersArp(n,IPAddress.Parse(ip)))).Take(2).ToArray();
                if(entry.LocalAddress==local.ToString() && IpMath.Matches(IPAddress.Parse(ip),local,iface.Address.Prefix4)
                    && peers.Length==1 && entry.Peer==ArpCache.Identity(peers[0]))
                    rows.Add(new(AdapterName(iface),local.ToString(),ip,entry.Mac));
            }
        }
        return rows.OrderBy(r=>r.Adapter,StringComparer.Ordinal).ThenBy(r=>r.Address,StringComparer.Ordinal).ToArray();
    }
    bool Active(Link l) => l.Enabled && l.PortA.Enabled && l.PortB.Enabled && lab.Get(l.A).Online && lab.Get(l.B).Online;
    // VLAN tags exist only on trunk wires; access ports classify incoming untagged traffic.
    /// <param name="commit">Lets port security learn addresses and record violations; otherwise it only reads its state.</param>
    /// <param name="blocked">Collects why port security dropped frames, so a failed lookup can say so.</param>
    /// <param name="virtualToo">Also yield VRRP virtual interfaces; the election itself walks with this off.</param>
    public IEnumerable<L2Hop> Neighbors(Interface origin, bool commit = false, List<string>? blocked = null, bool virtualToo = true)
    {
        var start = origin.Cable;
        if (start is null || !Active(start)) yield break;
        // Switch ports that spanning tree holds in discarding neither accept nor send frames, in any VLAN.
        var stp = new SpanningTree(lab);
        // A port-channel is one logical link: suspended members carry nothing, and each sender's frames
        // leave a switch on just one bundled member, picked from the sender's MAC.
        var channels = new EtherChannel(lab);
        var sourceMac = AdapterMac.Of(origin);
        // A secured access port admits only its secure MACs; an err-disabled port carries nothing.
        var security = new PortSecurity(lab);
        var seen = new HashSet<(Guid, int)>();
        var found = new HashSet<(Guid, Guid, int?, int?)>();
        var queue = new Queue<(Guid from, Link wire, int? tag, FrameStep[] path)>();
        queue.Enqueue((origin.Device.Id, start, origin.Vlan, []));
        while (queue.TryDequeue(out var frame))
        {
            var next = lab.Get(frame.wire.Other(frame.from));
            var port = frame.wire.At(next.Id);
            if (next.Kind != DeviceKind.Switch)
            {
                if (next != origin.Device)
                {
                    foreach (var iface in PortInterfaces(next,frame.wire,virtualToo:virtualToo).Where(i=>i.Vlan==frame.tag))
                        if (found.Add((next.Id,frame.wire.Id,frame.tag,iface.Vrid)))
                            yield return new L2Hop(iface,[..frame.path,new(next.Id,frame.wire.Id,
                                (iface.Vlan is int tag ? $"{next.Name} [802.1Q VLAN {tag}]" : next.Name)+(iface.Vrid is int vrid ? $" [VRRP {vrid} master]" : ""))]);
                }
                continue;
            }
            // Spanning tree treats an err-disabled port as down; let port security report why instead.
            if (!security.ErrDisabled(next, frame.wire) && (!stp.Forwards(next, frame.wire) || !channels.Forwards(next, frame.wire))) continue;
            if (!security.Admit(next, frame.wire, sourceMac, commit, out var refused))
            {
                if (refused is not null && blocked is not null && !blocked.Contains(refused)) blocked.Add(refused);
                continue;
            }
            int vlan;
            if (port.TaggedVlans.Count > 0)
            {
                if (frame.tag is not int tag || !port.TaggedVlans.Contains(tag)) continue;
                vlan = tag;
            }
            else
            {
                if (frame.tag is not null) continue;
                vlan = port.AccessVlan;
            }
            if (!seen.Add((next.Id, vlan))) continue;
            var label = port.ChannelGroup is int group ? $"{next.Name} [VLAN {vlan}, Po{group}]" : $"{next.Name} [VLAN {vlan}]";
            var path = frame.path.Append(new FrameStep(next.Id,frame.wire.Id,label,vlan)).ToArray();
            foreach (var wire in lab.Links.Where(l => l != frame.wire && l.Has(next.Id) && Active(l)))
            {
                // A cable with an err-disabled switch port at either end is down; say why rather than dropping the frame silently.
                var far = lab.Get(wire.Other(next.Id));
                if ((security.ErrDisabled(next, wire) ? next : security.ErrDisabled(far, wire) ? far : null) is { } disabled)
                {
                    security.Admit(disabled, wire, sourceMac, false, out var down);
                    if (down is not null && blocked is not null && !blocked.Contains(down)) blocked.Add(down);
                    continue;
                }
                if (!stp.Forwards(next, wire)) continue;
                var bundle = wire.At(next.Id).ChannelGroup;
                if (bundle is not null && (bundle == port.ChannelGroup || channels.Egress(next, wire, sourceMac) != wire)) continue;
                var outgoing = wire.At(next.Id);
                if (outgoing.TaggedVlans.Count > 0 && outgoing.TaggedVlans.Contains(vlan))
                    queue.Enqueue((next.Id, wire, vlan, path));
                else if (outgoing.TaggedVlans.Count == 0 && outgoing.AccessVlan == vlan)
                    queue.Enqueue((next.Id, wire, null, path));
            }
        }
    }
    // OSPF routes for the current operation, computed at most once per send.
    Ospf? ospf;
    Ospf.Route[] OspfRoutes(Device router)
    {
        if (router.Kind != DeviceKind.Router || router.Ospf is null) return [];
        ospf ??= new Ospf(lab);
        return [.. ospf.For(router).Routes];
    }
    public PacketResult Send(Device source, string target, Traffic traffic = Traffic.Icmp, bool learnArp = false, uint? linkTimingSeed = null)
    {
        ospf = null;
        var timing = linkTimingSeed is uint seed ? new LinkTimingProbe(lab, seed) : null;
        var trace = new List<string>();
        var steps = new List<PacketStep>();
        PacketResult Fail(string message,Guid? deviceId)
        {
            steps.Add(new(PacketStage.Failed,deviceId,null,message));
            return new(false,message,trace) {Steps=steps.AsReadOnly(),SimulatedElapsedMs=timing?.ElapsedMs};
        }
        if (!source.Online) return Fail($"{source.Name} is offline.",source.Id);
        if (!IpMath.Parse(target, out var destination))
        {
            var named = lab.Find(target);
            if (named is null) return Fail($"Unknown destination '{target}'. Use an IP address or topology device name.",source.Id);
            destination = Interfaces(named).SelectMany(i => new[] { i.Address.IPv4, i.Address.IPv6 })
                .Select(t => IpMath.Parse(t, out var ip) ? ip : null).FirstOrDefault(ip => ip is not null) ?? IPAddress.None;
            if (destination.Equals(IPAddress.None)) return Fail($"{named.Name} has no address.",named.Id);
        }
        bool v6 = destination.AddressFamily == AddressFamily.InterNetworkV6;
        var initial = Select(source, destination, v6);
        if (initial is null || !IpMath.Parse(initial.Value.output.Address.Ip(v6), out var origin))
            return Fail(!v6 && DhcpLeases.Expired(lab, source) ? DhcpLeases.ExpiredMessage(lab, source) : $"{source.Name} has no usable IPv{(v6 ? 6 : 4)} address or route.",source.Id);
        if (origin.Equals(destination)) return new(true, "Local destination.", [$"{source.Name}: local stack"]) {ResponderId=source.Id, SimulatedElapsedMs=timing?.ElapsedMs, Steps=[new(PacketStage.Delivered,source.Id,null,"Local stack: no frame sent.") ]};
        trace.Add($"{source.Name}  {origin} → {destination}  {traffic}");
        steps.Add(new(PacketStage.Origin,source.Id,null,trace[^1]));
        var outbound = Walk(source, origin, destination, traffic, trace, steps, learnArp, timing: timing);
        if (outbound.node is null) return Fail(outbound.error,outbound.failedAt);
        trace.Add("Reply");
        steps.Add(new(PacketStage.Reply,outbound.node.Id,null,$"{outbound.node.Name} starts the reply."));
        // The reply answers the addresses the responder saw, which NAT may have translated on the way.
        var inbound = Walk(outbound.node, outbound.target, outbound.origin, traffic, trace, steps, learnArp, timing: timing);
        if (inbound.node != source)
            return Fail($"Reply failed: {(string.IsNullOrEmpty(inbound.error) ? $"the reply to {outbound.origin} reached {inbound.node?.Name ?? "another device"} instead of {source.Name}" : inbound.error)}",inbound.failedAt ?? inbound.node?.Id);
        steps.Add(new(PacketStage.Delivered,source.Id,null,$"Reply delivered to {source.Name}."));
        return new(true,$"{outbound.node.Name} replied from {destination}.",trace) {ResponderId=outbound.node.Id, Steps=steps.AsReadOnly(), SimulatedElapsedMs=timing?.ElapsedMs};
    }
    /// <summary>One-way datagram, such as Syslog over UDP: only the forward path has to work, and no ARP is learned.</summary>
    internal (Device? Node, string Error, string Origin) Deliver(Device source, IPAddress target, Traffic traffic)
    {
        if (!source.Online) return (null, $"{source.Name} is offline.", "");
        bool v6 = target.AddressFamily == AddressFamily.InterNetworkV6;
        var initial = Select(source, target, v6);
        if (initial is null || !IpMath.Parse(initial.Value.output.Address.Ip(v6), out var origin))
            return (null, !v6 && DhcpLeases.Expired(lab, source) ? DhcpLeases.ExpiredMessage(lab, source) : $"{source.Name} has no usable IPv{(v6 ? 6 : 4)} address or route.", "");
        if (origin.Equals(target)) return (source, "", origin.ToString());
        // The collector records the source it sees, which static NAT may have translated on the way.
        var (node, error, _, seen, _) = Walk(source, origin, target, traffic, [], [], false);
        return (node, error, node is null ? origin.ToString() : seen.ToString());
    }
    // Unlike a client's initial broadcast, helper traffic is routed. The relay's
    // client-facing IP is the modeled giaddr and the return address for the server.
    internal (Device? Server,string Error,IReadOnlyList<string> Trace) DhcpRelay(Interface relay,IPAddress target)
    {
        var trace=new List<string>();
        ospf=null;
        if(!IpMath.Parse(relay.Address.IPv4,out var giaddr) || giaddr.AddressFamily!=AddressFamily.InterNetwork)
            return (null,"The helper interface needs an IPv4 address.",trace);
        var (peer,error,_,_,_)=Walk(relay.Device,giaddr,target,Traffic.Dhcp,trace,[],false);
        if(peer is null)return (null,error,trace);
        if(peer.Kind!=DeviceKind.Server || peer.Network.IPv4!=target.ToString())
            return (null,"Helper destination is not a simulated DHCP server.",trace);
        trace.Add($"DHCP reply from {peer.Name} to relay {giaddr}.");
        var replySteps=new List<PacketStep>();
        var (reply,replyError,_,_,_)=Walk(peer,target,giaddr,Traffic.Dhcp,trace,replySteps,false);
        if(reply!=relay.Device)
            return (null,"DHCP reply failed: "+(reply is null?replyError:"reply reached a different device."),trace);
        // Each switch step records the port the server's reply entered by, so snooping can check it is trusted.
        var snooping=new DhcpSnooping(lab);
        foreach(var step in replySteps.Where(s=>s.Stage==PacketStage.Switch&&s.DeviceId is not null&&s.CableId is not null&&s.Vlan is not null))
            if(snooping.Drop(lab.Get(step.DeviceId!.Value),step.CableId!.Value,step.Vlan!.Value,peer.Name) is { } dropped)
            {
                trace.Add(dropped);
                return (null,dropped,trace);
            }
        return (peer,"",trace);
    }
    /// <param name="arrivals">Collects the interface each layer 3 hop received the packet on, for traceroute.</param>
    /// <param name="hopLimit">The packet's TTL: how many layer 3 hops it may take. It stops where the TTL runs out, so nothing past that point learns from it.</param>
    /// <param name="arrivalSources">Collects the packet's source address as each hop received it; NAT may have translated it on the way.</param>
    internal (Device? node, string error, Guid? failedAt, IPAddress origin, IPAddress target) Walk(Device start, IPAddress origin, IPAddress target, Traffic? protocol, List<string> trace, List<PacketStep> steps, bool learnArp, List<Interface>? arrivals = null, int hopLimit = 24, List<IPAddress>? arrivalSources = null, TransportFilter? transport = null, HashSet<(Guid FirewallId, TransportProtocol Protocol, string Source, int SourcePort, string Destination, int DestinationPort)>? statefulSessions = null, Dictionary<(Guid RouterId, TransportProtocol Protocol, string GlobalIp, int GlobalPort), PatSession>? patSessions = null, LinkTimingProbe? timing = null)
    {
        var current = start;
        var visited = new HashSet<Guid>();
        Interface? ingress = null;
        bool v6 = target.AddressFamily == AddressFamily.InterNetworkV6;
        string resolution = v6 ? "Neighbor Discovery" : "ARP";
        // Router access lists only count matches for committed console traffic, like port security learning.
        var acl = new RouterAcl(lab);
        for (int hop = 0; hop < hopLimit; hop++)
        {
            if (!visited.Add(current.Id)) return (null, $"Routing loop at {current.Name}.",current.Id,origin,target);
            var selection = Select(current, target, v6);
            if (selection is not { } route) return (null, $"{current.Name} has no route to {target}.",current.Id,origin,target);
            // Static NAT or PAT overload, inside to outside: source is translated after routing (RFC 3022 §2.1).
            if (!v6 && ingress is not null && Nat.Source(ingress, route.output, origin) is { } global)
            {
                trace.Add($"{current.Name}: NAT inside source {origin} → {global}");
                steps.Add(new(PacketStage.Forward,current.Id,null,trace[^1]));
                origin = global;
            }
            else if (!v6 && ingress is not null && transport is { } patOut && patSessions is not null &&
                Nat.Role(ingress) == NatRole.Inside && Nat.Role(route.output) == NatRole.Outside &&
                current.NatOverload is { } overload &&
                AdapterName(route.output).Equals(overload.OutsideInterface, StringComparison.OrdinalIgnoreCase) &&
                Nat.OverloadMatches(current, overload.AccessList, origin) &&
                IpMath.Parse(route.output.Address.IPv4, out var outsideIp) && outsideIp.AddressFamily == AddressFamily.InterNetwork)
            {
                int globalPort = Nat.AllocatePatPort(current.Id, origin, patOut.SourcePort, patOut.Protocol, outsideIp.ToString(), patSessions);
                patSessions[(current.Id, patOut.Protocol, outsideIp.ToString(), globalPort)] =
                    new PatSession(current.Id, patOut.Protocol, origin.ToString(), patOut.SourcePort, outsideIp.ToString(), globalPort);
                trace.Add($"{current.Name}: PAT inside source {origin}:{patOut.SourcePort} → {outsideIp}:{globalPort}");
                steps.Add(new(PacketStage.Forward,current.Id,null,trace[^1]));
                origin = outsideIp;
                transport = patOut with { SourcePort = globalPort };
            }
            // An outbound list filters traffic the router forwards, not traffic it sends itself. As on IOS it runs after
            // inside-to-outside NAT, so it sees the translated (global) source.
            if (hop > 0 && acl.Check(route.output, AdapterName(route.output), false, origin, target, learnArp, trace, transport) is { } outDenied)
                return (null, outDenied, current.Id, origin, target);
            steps.Add(new(PacketStage.Resolution,current.Id,route.output.Cable?.Id,$"{current.Name}: {resolution} for {route.next}."));
            var blocked = new List<string>();
            // A NAT router's outside interface also answers ARP for its static global addresses in that subnet.
            var candidates = OnePerPort(Neighbors(route.output, learnArp, blocked).Where(n => IpMath.Parse(n.Interface.Address.Ip(v6), out var address) && address.Equals(route.next) ||
                !v6 && Nat.AnswersArp(n.Interface, route.next))).Take(2).ToArray();
            if (candidates.Length != 1)
            {
                if(learnArp&&!v6)lab.LearnedArp.Forget(route.output,route.next.ToString());
                return (null, $"{current.Name}: {resolution} for {route.next} {(candidates.Length == 0 ? "got no reply" : "found duplicate addresses")}." +
                    (candidates.Length == 0 && blocked.Count > 0 ? " " + string.Join(" ", blocked) : "") +
                    (candidates.Length == 0 && !v6 ? VrrpDown(route.next.ToString()) : ""),current.Id,origin,target);
            }
            var next = candidates[0];
            if(learnArp&&!v6)lab.LearnedArp.Learn(route.output,route.next.ToString(),next.Interface);
            trace.Add($"{resolution} {route.next}: {string.Join(" → ", next.Path.Select(h=>h.Label))}");
            current = next.Interface.Device;
            ingress = next.Interface;
            arrivals?.Add(next.Interface);
            arrivalSources?.Add(origin);
            foreach (var stage in next.Path)
            {
                var description = stage.Label;
                if (timing?.Cross(stage.CableId) is { } sample)
                {
                    if (sample.Dropped)
                    {
                        var from = lab.Get(lab.Links.First(l => l.Id == stage.CableId).Other(stage.DeviceId));
                        var error = $"{from.Name} → {lab.Get(stage.DeviceId).Name}: configured link loss dropped the packet at +{sample.ElapsedMs} ms (not an ACL or routing failure).";
                        trace.Add(error);
                        steps.Add(new(PacketStage.Failed,from.Id,stage.CableId,error,stage.Vlan));
                        return (null,error,from.Id,origin,target);
                    }
                    description = $"{description}: simulated link delay {sample.DelayMs} ms (+{sample.ElapsedMs} ms elapsed)";
                    trace.Add(description);
                }
                steps.Add(new(stage.DeviceId == current.Id ? PacketStage.Receive : PacketStage.Switch,stage.DeviceId,stage.CableId,description,stage.Vlan));
            }
            // An inbound list filters traffic to the router itself as well as traffic through it. As on IOS it runs before
            // outside-to-inside NAT, so it sees the global destination; the source is as the packet arrived.
            if (acl.Check(next.Interface, AdapterName(next.Interface), true, origin, target, learnArp, trace, transport) is { } inDenied)
                return (null, inDenied, current.Id, origin, target);
            // Static NAT or PAT return, outside to inside: readdress destination before routing.
            bool patUntranslated = false;
            if (!v6 && transport is { } patIn && patSessions is not null && Nat.Role(ingress) == NatRole.Outside &&
                patSessions.TryGetValue((current.Id, patIn.Protocol, target.ToString(), patIn.DestinationPort), out var patMatch))
            {
                trace.Add($"{current.Name}: PAT outside destination {target}:{patIn.DestinationPort} → {patMatch.InsideLocal}:{patMatch.InsidePort}");
                steps.Add(new(PacketStage.Forward,current.Id,null,trace[^1]));
                target = IPAddress.Parse(patMatch.InsideLocal);
                transport = patIn with { DestinationPort = patMatch.InsidePort };
                patUntranslated = true;
            }
            else if (!v6 && !Adapters(current).Any(i => i.Address.IPv4 == target.ToString()) && Nat.Destination(ingress, target) is { } local)
            {
                trace.Add($"{current.Name}: NAT destination {target} → {local}");
                steps.Add(new(PacketStage.Forward,current.Id,null,trace[^1]));
                target = local;
            }
            // A gateway owns every address on its active ports, not only the one facing the sender.
            bool delivered = !patUntranslated && (route.next.Equals(target) && !Nat.AnswersArp(next.Interface, route.next) || Interfaces(current, virtualToo: true).Any(i => IpMath.Parse(i.Address.Ip(v6), out var own) && own.Equals(target)));
            if (!delivered && !current.IsGateway) return (null, $"{current.Name} cannot forward packets.",current.Id,origin,target);
            // Firewall rules filter traffic to the firewall itself as well as traffic through it.
            if (current.Kind == DeviceKind.Firewall)
            {
                var label = transport is { } t
                    ? (protocol is { } p ? $"{t.Protocol.ToString().ToUpperInvariant()}/{t.DestinationPort} ({p})" : $"{t.Protocol.ToString().ToUpperInvariant()}/{t.DestinationPort}")
                    : protocol?.ToString() ?? "Unknown";
                if (current.StatefulFirewall == true && transport is { } st && statefulSessions is not null &&
                    statefulSessions.Contains((current.Id, st.Protocol, origin.ToString(), st.SourcePort, target.ToString(), st.DestinationPort)))
                {
                    trace.Add($"{current.Name}: allowed established return {label} (stateful session)");
                }
                else
                {
                    var rule = current.Rules.FirstOrDefault(r =>
                        (r.Protocol is null || (protocol is not null && r.Protocol == protocol)) &&
                        (r.Transport is null || (transport is { } tf && r.Transport == tf.Protocol)) &&
                        (r.Port is null || (transport is { } tp && (r.Port == tp.DestinationPort || r.Port == tp.SourcePort))) &&
                        MatchRule(r.Source, origin) && MatchRule(r.Destination, target));
                    if (rule?.Allow != true) return (null, $"{current.Name} blocked {label} ({(rule is null ? "default deny" : "matched deny")}).",current.Id,origin,target);
                    trace.Add($"{current.Name}: allowed {label}");
                    if (current.StatefulFirewall == true && transport is { } outTf && statefulSessions is not null)
                        statefulSessions.Add((current.Id, outTf.Protocol, target.ToString(), outTf.DestinationPort, origin.ToString(), outTf.SourcePort));
                }
            }
            if (delivered) return (current, "", null, origin, target);
            steps.Add(new(PacketStage.Forward,current.Id,null,$"{current.Name}: routing toward {target}."));
        }
        return (null, "Hop limit exceeded.",current.Id,origin,target);
    }
    /// <summary>Explains a gateway that is a VRRP virtual address with no router on this LAN left to answer for it.</summary>
    string VrrpDown(string address)
    {
        var groups = lab.Links.SelectMany(l => new[] { l.PortA, l.PortB }).SelectMany(p => (p.Network.Vrrp ?? []).Concat((p.Subinterfaces ?? []).SelectMany(s => s.Network.Vrrp ?? [])))
            .Where(g => g.Address == address).Select(g => g.Group).Distinct().Order().ToArray();
        return groups.Length == 0 ? "" : $" VRRP group {groups[0]} ({address}) has no router available to answer: no router configured for it is up on this LAN.";
    }
    static bool MatchRule(string pattern, IPAddress address) => pattern == "*" ||
        (IpMath.Cidr(pattern, out var net, out var bits) && IpMath.Matches(address, net, bits));
    internal (Interface output, IPAddress next)? Select(Device source, IPAddress target, bool v6)
    {
        var interfaces = Interfaces(source).Where(i => IpMath.Parse(i.Address.Ip(v6), out var ip) && ip.AddressFamily == target.AddressFamily).ToArray();
        var candidates = new List<(Interface output, IPAddress next, int bits, bool connected, int distance)>();
        foreach (var i in interfaces)
        {
            IpMath.Parse(i.Address.Ip(v6), out var ip);
            if (IpMath.Matches(target, ip, i.Address.Prefix(v6))) candidates.Add((i, target, i.Address.Prefix(v6), true, 0));
            if (IpMath.Parse(i.Address.Gateway(v6), out var gateway) && IpMath.Matches(gateway, ip, i.Address.Prefix(v6)) && !gateway.Equals(ip))
                candidates.Add((i, gateway, 0, false, 1));
        }
        if (source.IsGateway)
        foreach (var route in source.Routes)
        {
            if (!IpMath.Cidr(route.Network, out var net, out int bits) || !IpMath.Matches(target, net, bits) || !IpMath.Parse(route.NextHop, out var next)) continue;
            var eligible = interfaces.Where(i => IpMath.Parse(i.Address.Ip(v6), out var ip) && !ip.Equals(next) && IpMath.Matches(next, ip, i.Address.Prefix(v6)))
                .OrderByDescending(i => i.Address.Prefix(v6)).FirstOrDefault();
            if (eligible is not null) candidates.Add((eligible, next, bits, false, 1));
        }
        // OSPF routes lose to connected and static routes for the same prefix length (administrative distance 110).
        if (!v6)
            foreach (var route in OspfRoutes(source))
                if (IpMath.Cidr(route.Network, out var net, out int bits) && IpMath.Matches(target, net, bits))
                    candidates.Add((route.Output, route.NextHop, bits, false, Ospf.Distance));
        if (candidates.Count == 0) return null;
        var best = candidates.OrderByDescending(c => c.bits).ThenBy(c => c.distance).First();
        return (best.output, best.next);
    }
}
