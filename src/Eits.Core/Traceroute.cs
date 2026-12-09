using System.Net;
using System.Net.Sockets;

namespace Eits.Core;

/// <summary>
/// Windows-style <c>tracert</c> over the simulated topology. Like the real command, it sends ICMP echo probes with a TTL of
/// 1, 2, 3 and so on. Each router where a probe's TTL runs out answers with ICMP time exceeded from the interface that
/// received it, and the destination answers with an echo reply. A line shows an address only when that answer can route
/// back to the source. A router with no route, or no ARP reply for its next hop, reports the destination unreachable,
/// and that ends the trace. Probes dropped silently, by a firewall or a host that does not forward, time out until the hop
/// limit. Round-trip times are not simulated: every answer shows &lt;1 ms. Names are not reverse-resolved, so hops show
/// addresses, as <c>tracert -d</c> does.
/// </summary>
public sealed class Traceroute(LabState lab)
{
    public const int DefaultMaxHops = 30;
    // Routers send ICMP answers with a full TTL, so a reply is not cut short where a probe would be.
    const int ReplyTtl = 255;
    const string Answered = "    <1 ms    <1 ms    <1 ms  ";
    const string TimedOut = "     *        *        *     Request timed out.";

    public IReadOnlyList<string> Run(Device source, string target, int maxHops = DefaultMaxHops)
    {
        if (maxHops is < 1 or > 255) throw new InvalidOperationException("The maximum hop count must be between 1 and 255.");
        var net = new NetworkEngine(lab);
        var lines = new List<string>();
        var notes = new List<string>();
        if (!source.Online) return [$"{source.Name} is offline."];
        Device? named = null;
        if (!IpMath.Parse(target, out var destination))
        {
            named = lab.Find(target);
            if (named is null) return [$"Unable to resolve target system name {target}."];
            destination = net.Interfaces(named).SelectMany(i => new[] { i.Address.IPv4, i.Address.IPv6 })
                .Select(t => IpMath.Parse(t, out var ip) ? ip : null).FirstOrDefault(ip => ip is not null) ?? IPAddress.None;
            if (destination.Equals(IPAddress.None)) return [$"Unable to resolve target system name {target}.", $"EITS: {named.Name} has no address."];
        }
        bool v6 = destination.AddressFamily == AddressFamily.InterNetworkV6;
        if (named is null) lines.Add($"Tracing route to {destination} over a maximum of {maxHops} hops");
        else { lines.Add($"Tracing route to {named.Name} [{destination}]"); lines.Add($"over a maximum of {maxHops} hops:"); }
        lines.Add("");
        var initial = net.Select(source, destination, v6);
        if (initial is null || !IpMath.Parse(initial.Value.output.Address.Ip(v6), out var origin))
        {
            lines.Add("Unable to contact IP driver. Error code 1231.");
            return [.. lines, "", "EITS notes:", $"  {source.Name} has no usable IPv{(v6 ? 6 : 4)} address or route, so no probe was sent."];
        }
        int hop = 0;
        bool Full() => hop >= maxHops;
        // The answer from `from` (sourced from `address`) must route back to the source to be shown. It is addressed to the
        // source as that hop saw it, which static NAT may have translated; the NAT router translates it back on the way.
        string? Back(Device from, IPAddress address, IPAddress replyTo)
        {
            var (node, error, _, _, _) = net.Walk(from, address, replyTo, Traffic.Icmp, [], [], true, hopLimit: ReplyTtl);
            return node == source ? null : string.IsNullOrEmpty(error) ? "the reply reached a different device." : error;
        }
        void Line(string text) { hop++; lines.Add($"{hop,3}{text}"); }
        void TimeOutToLimit(string why)
        {
            if (Full()) return;
            notes.Add($"Hop {hop + 1}{(maxHops > hop + 1 ? $" to {maxHops}" : "")}: no answer. {why}");
            while (!Full()) Line(TimedOut);
        }
        if (origin.Equals(destination))
        {
            Line(Answered + destination);
            notes.Add($"Hop 1: {destination} is {source.Name}'s own address, so its local stack answered.");
            return Done();
        }

        var arrivals = new List<NetworkEngine.Interface>();
        var sources = new List<IPAddress>();
        // The last probe has a TTL of maxHops, so the walk stops where that probe would expire: nothing past it learns ARP
        // entries or port security addresses from the trace.
        var (reached, failure, failedAt, seenFrom, seenTo) = net.Walk(source, origin, destination, Traffic.Icmp, [], [], true, arrivals, maxHops, sources);
        IPAddress SourceAt(NetworkEngine.Interface arrival) => sources[arrivals.IndexOf(arrival)];
        var looping = reached is null && failure.StartsWith("Routing loop at ", StringComparison.Ordinal) && arrivals.Count > 0;
        // A router that keeps a packet circling is reached again: the hops after its first visit repeat until the TTL runs out.
        var path = looping ? arrivals.Take(arrivals.Count - 1).ToList() : arrivals;
        // The cycle starts with the revisit, then repeats the hops that followed the first visit.
        var cycle = looping ? arrivals.Skip(arrivals.Count - 1)
            .Concat(arrivals.Skip(arrivals.FindIndex(a => a.Device == arrivals[^1].Device) + 1).SkipLast(1)).ToList() : [];

        bool Probe(NetworkEngine.Interface arrival, bool last)
        {
            var device = arrival.Device;
            IpMath.Parse(Real(arrival).Ip(v6), out var address);
            if (last && reached is not null)
            {
                var echo = Back(reached, seenTo, seenFrom);
                if (echo is null)
                {
                    Line(Answered + destination);
                    notes.Add($"Hop {hop}: {reached.Name} is the destination and answered with an echo reply.");
                }
                else TimeOutToLimit($"The probes reach {reached.Name}, but its echo reply does not get back: {echo}");
                return false;
            }
            // An outbound access list acts after routing, so a probe whose TTL runs out at this router still gets time exceeded;
            // only probes that would leave through the denied interface are dropped. An inbound list drops the probe on arrival.
            if (last && failedAt == device.Id && !looping && Silent(device, failure) && !failure.Contains(" out: access list ", StringComparison.Ordinal))
            {
                TimeOutToLimit($"{failure} Probes that get this far are dropped without an answer.");
                return false;
            }
            var exceeded = Back(device, address!, SourceAt(arrival));
            if (exceeded is null)
            {
                Line(Answered + address);
                notes.Add($"Hop {hop}: {device.Name} received the probe on {net.AdapterName(arrival)} ({address}); the TTL ran out there, so it returned ICMP time exceeded.");
            }
            else
            {
                Line(TimedOut);
                notes.Add($"Hop {hop}: {device.Name} received the probe, but its time exceeded reply does not get back: {exceeded}");
            }
            return !Full();
        }

        bool going = true;
        for (int i = 0; i < path.Count && going && !Full(); i++)
            going = Probe(path[i], !looping && i == path.Count - 1);
        if (!going || Full()) return Done();

        if (looping)
        {
            notes.Add($"Routing loop: {string.Join(" → ", cycle.Select(a => a.Device.Name))} keep forwarding the probe to each other until its TTL runs out.");
            for (int i = 0; !Full(); i++) Probe(cycle[i % cycle.Count], false);
            return Done();
        }

        // The walk stopped at the last device reached, or at the source itself.
        var stopped = failedAt is { } id ? lab.Devices.FirstOrDefault(d => d.Id == id) : null;
        if (stopped is not null && (stopped == source || arrivals.Count > 0 && arrivals[^1].Device == stopped) && !Silent(stopped, failure))
        {
            var reporter = stopped == source ? origin : IpMath.Parse(Real(arrivals[^1]).Ip(v6), out var ingress) ? ingress : origin;
            var kind = net.Select(stopped, destination, v6) is null ? "net" : "host";
            var report = stopped == source ? null : Back(stopped, reporter, SourceAt(arrivals[^1]));
            if (report is null)
            {
                hop++;
                lines.Add($"{hop,3}  {reporter}  reports: Destination {kind} unreachable.");
                notes.Add($"Hop {hop}: {failure} {(stopped == source ? "Its own stack" : stopped.Name)} reported Destination {kind} unreachable.");
                return Done();
            }
            TimeOutToLimit($"{failure} Its Destination {kind} unreachable report does not get back: {report}");
        }
        else TimeOutToLimit(failure);
        return Done();

        IReadOnlyList<string> Done() => [.. lines, "", "Trace complete.", "", "EITS notes:", .. notes.Select(n => "  " + n),
            "  Round-trip times are not simulated: every answer shows <1 ms."];
    }

    // A probe for a VRRP virtual gateway arrives on the master's virtual address, but a router sources time exceeded and
    // unreachable messages from its own interface address, so the trace shows which router is master.
    static Addressing Real(NetworkEngine.Interface arrival)
    {
        if (arrival.Vrid is null || arrival.Cable is null) return arrival.Address;
        var port = arrival.Cable.At(arrival.Device.Id);
        return arrival.Vlan is int vlan && port.Subinterfaces?.FirstOrDefault(x => x.Vlan == vlan) is { } sub ? sub.Network : port.Network;
    }
    // Firewalls and router access lists drop denied traffic silently, and a host that does not route drops transit packets
    // without answering. (IOS would send an administratively prohibited unreachable for an ACL deny; EITS does not model it.)
    static bool Silent(Device device, string failure) =>
        failure.StartsWith($"{device.Name} blocked ", StringComparison.Ordinal) ||
        failure.StartsWith($"{device.Name} ", StringComparison.Ordinal) && failure.Contains(": access list ", StringComparison.Ordinal) ||
        failure.StartsWith($"{device.Name} cannot forward packets", StringComparison.Ordinal);
}
