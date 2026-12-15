using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace Eits.Core;

public enum TransportProtocol { Tcp, Udp }

public sealed record TransportFilter(TransportProtocol Protocol, int SourcePort, int DestinationPort);

public enum OsiLayer
{
    Physical = 1,
    DataLink = 2,
    Network = 3,
    Transport = 4,
    Session = 5,
    Presentation = 6,
    Application = 7
}

public sealed record OsiLayerDetail(OsiLayer Layer, string Name, string Protocol, string Status, string Summary)
{
    public override string ToString() => $"L{(int)Layer} {Name,-12} [{Status,-4}] {Protocol,-18} {Summary}";
}

public sealed record OsiBreakdown(IReadOnlyList<OsiLayerDetail> Layers)
{
    public string Format() => string.Join(Environment.NewLine, Layers.Select(l => l.ToString()));
}

public enum TransportOutcome { Established, Delivered, Refused, TimedOut, Failed }

public enum TcpState { Closed, SynSent, Established, FinWait, Refused, TimedOut, Stateless }

public sealed record TransportSegment(
    string Direction,
    TransportProtocol Protocol,
    string SourceAddress,
    int SourcePort,
    string DestinationAddress,
    int DestinationPort,
    string Flags,
    string Summary)
{
    public override string ToString() =>
        $"{Direction,-8} {Protocol.ToString().ToUpperInvariant()} {SourceAddress}:{SourcePort} → {DestinationAddress}:{DestinationPort} [{Flags}]  {Summary}";
}

public sealed record ServiceListener(
    TransportProtocol Transport,
    int Port,
    string Service,
    Traffic Traffic,
    string LocalAddress)
{
    public override string ToString() =>
        $"{Transport.ToString().ToUpperInvariant(),-5} {(LocalAddress.Length == 0 ? "0.0.0.0" : LocalAddress) + ":" + Port,-24} LISTENING   {Service}";
}

public sealed record TransportResult(
    bool Success,
    TransportOutcome Outcome,
    TcpState FinalState,
    string Message,
    IReadOnlyList<string> Trace,
    IReadOnlyList<PacketStep> Steps,
    IReadOnlyList<TransportSegment> Segments,
    OsiBreakdown Osi)
{
    public Guid? ResponderId { get; init; }
    public int SourcePort { get; init; }
    public int DestinationPort { get; init; }
    public TransportProtocol Protocol { get; init; }
    public override string ToString() => $"{(Success ? "PASS" : "FAIL")}  [{Outcome}]  {Message}";
}

/// <summary>
/// Reusable offline TCP/UDP transport and OSI 7-layer model simulator (#41).
/// Operates purely on <see cref="LabState"/> via <see cref="NetworkEngine"/>;
/// never opens host sockets or sends real network traffic.
/// </summary>
public sealed class TransportEngine(LabState lab)
{
    public const int EphemeralMin = 49152;
    public const int EphemeralMax = 65535;
    readonly NetworkEngine net = new(lab);

    /// <summary>Maps a well-known transport/port pair to its simulated <see cref="Traffic"/> category, or null for unmapped TCP/UDP ports (never falling back to ICMP).</summary>
    public static Traffic? TrafficFor(TransportProtocol protocol, int port) => (protocol, port) switch
    {
        (_, 53) => Traffic.Dns,
        (TransportProtocol.Udp, 67 or 68) => Traffic.Dhcp,
        (TransportProtocol.Tcp, 80) => Traffic.Http,
        (TransportProtocol.Tcp, 25) => Traffic.Smtp,
        (TransportProtocol.Tcp, 110) => Traffic.Pop3,
        (TransportProtocol.Tcp, 88 or 389) => Traffic.Directory,
        (TransportProtocol.Tcp, 445) => Traffic.Smb,
        (TransportProtocol.Udp, 123) => Traffic.Ntp,
        (TransportProtocol.Udp, 161) => Traffic.Snmp,
        (TransportProtocol.Udp, 514) => Traffic.Syslog,
        _ => null
    };

    /// <summary>Human-readable service name for a well-known port, or a generic label for custom ports.</summary>
    public static string ServiceName(TransportProtocol protocol, int port) => (protocol, port) switch
    {
        (_, 53) => "DNS",
        (TransportProtocol.Udp, 67) => "DHCP",
        (TransportProtocol.Tcp, 25) => "SMTP",
        (TransportProtocol.Tcp, 80) => "HTTP",
        (TransportProtocol.Tcp, 88) => "Kerberos (AD)",
        (TransportProtocol.Tcp, 110) => "POP3",
        (TransportProtocol.Udp, 123) => "NTP",
        (TransportProtocol.Udp, 161) => "SNMP",
        (TransportProtocol.Tcp, 389) => "LDAP (AD)",
        (TransportProtocol.Tcp, 445) => "SMB",
        (TransportProtocol.Udp, 514) => "Syslog",
        _ => $"{protocol.ToString().ToUpperInvariant()}/{port}"
    };

    /// <summary>Returns all currently active TCP/UDP listeners derived from the device's live simulated roles.</summary>
    public IReadOnlyList<ServiceListener> Listeners(Device device)
    {
        if (!device.Online || !lab.Devices.Contains(device)) return [];
        var primary = net.Interfaces(device)
            .SelectMany(i => new[] { i.Address.IPv4, i.Address.IPv6 })
            .FirstOrDefault(ip => !string.IsNullOrWhiteSpace(ip)) ?? "";
        var list = new List<ServiceListener>();
        if (device.Kind == DeviceKind.Server)
        {
            if (device.Server.DnsEnabled)
            {
                list.Add(new(TransportProtocol.Udp, 53, "DNS", Traffic.Dns, primary));
                list.Add(new(TransportProtocol.Tcp, 53, "DNS", Traffic.Dns, primary));
            }
            if (device.Server.DhcpScopes.Any())
                list.Add(new(TransportProtocol.Udp, 67, "DHCP", Traffic.Dhcp, primary));
            if (device.Server.Directory is not null)
            {
                list.Add(new(TransportProtocol.Tcp, 88, "Kerberos (AD)", Traffic.Directory, primary));
                list.Add(new(TransportProtocol.Tcp, 389, "LDAP (AD)", Traffic.Directory, primary));
            }
            if (device.Server.Shares.Count > 0)
                list.Add(new(TransportProtocol.Tcp, 445, "SMB", Traffic.Smb, primary));
            if (device.Server.WebHome is not null)
                list.Add(new(TransportProtocol.Tcp, 80, "HTTP", Traffic.Http, primary));
            if (device.Server.Mail is { Enabled: true })
            {
                list.Add(new(TransportProtocol.Tcp, 25, "SMTP", Traffic.Smtp, primary));
                list.Add(new(TransportProtocol.Tcp, 110, "POP3", Traffic.Pop3, primary));
            }
            // Any online server can receive Syslog datagrams on UDP/514.
            list.Add(new(TransportProtocol.Udp, 514, "Syslog", Traffic.Syslog, primary));
        }
        else if (device.Kind == DeviceKind.Router)
        {
            if (device.Ntp is not null)
                list.Add(new(TransportProtocol.Udp, 123, "NTP", Traffic.Ntp, primary));
            if (device.Snmp is { Communities.Count: > 0 })
                list.Add(new(TransportProtocol.Udp, 161, "SNMP", Traffic.Snmp, primary));
        }
        return list.OrderBy(l => l.Transport).ThenBy(l => l.Port).ToArray();
    }

    public bool IsListening(Device device, TransportProtocol protocol, int port) =>
        Listeners(device).Any(l => l.Transport == protocol && l.Port == port);

    /// <summary>Deterministic ephemeral source port in 49152–65535 for reproducible tests and traces.</summary>
    public static int EphemeralPort(Device source, IPAddress destination, TransportProtocol protocol, int destinationPort)
    {
        var input = $"{source.Id:N}|{destination}|{protocol}|{destinationPort}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        int offset = ((hash[0] << 8) | hash[1]) % (EphemeralMax - EphemeralMin + 1);
        return EphemeralMin + offset;
    }

    /// <summary>Simulates a full TCP connection lifecycle: SYN → SYN-ACK → ACK → FIN → FIN-ACK → ACK.</summary>
    public TransportResult ConnectTcp(Device source, string target, int port, bool learnArp = false) =>
        RunTransport(source, target, TransportProtocol.Tcp, port, learnArp);

    /// <summary>Simulates a connectionless UDP exchange (request/reply, or one-way for UDP/514 Syslog).</summary>
    public TransportResult SendUdp(Device source, string target, int port, bool learnArp = false) =>
        RunTransport(source, target, TransportProtocol.Udp, port, learnArp);

    /// <summary>Builds an OSI Layer 1–7 walkthrough for ICMP (when protocol is null) or TCP/UDP on a port.</summary>
    public OsiBreakdown InspectOsi(Device source, string target, TransportProtocol? protocol = null, int? port = null, bool learnArp = false)
    {
        if (protocol is { } proto && port is int p)
            return RunTransport(source, target, proto, p, learnArp).Osi;

        var packet = net.Send(source, target, Traffic.Icmp, learnArp);
        var iface = net.Interfaces(source).FirstOrDefault();
        return BuildOsiBreakdown(
            source: source,
            sourceIface: iface,
            originIp: iface?.Address.IPv4 ?? "",
            targetIp: target,
            protocol: null,
            sourcePort: null,
            destPort: null,
            service: "ICMP Echo",
            steps: packet.Steps,
            outcome: packet.Success ? TransportOutcome.Delivered : TransportOutcome.Failed,
            tcpState: TcpState.Stateless,
            failureMessage: packet.Success ? null : packet.Message,
            failedAtL1: !source.Online || iface?.Cable is null,
            failedAtL2: !packet.Success && (packet.Message.Contains("ARP", StringComparison.OrdinalIgnoreCase) || packet.Message.Contains("Neighbor Discovery", StringComparison.OrdinalIgnoreCase) || packet.Message.Contains("port security", StringComparison.OrdinalIgnoreCase)),
            failedAtL3: !packet.Success && (packet.Message.Contains("route", StringComparison.OrdinalIgnoreCase) || packet.Message.Contains("blocked", StringComparison.OrdinalIgnoreCase) || packet.Message.Contains("ACL", StringComparison.OrdinalIgnoreCase) || packet.Message.Contains("denied", StringComparison.OrdinalIgnoreCase) || packet.Message.Contains("Hop limit", StringComparison.OrdinalIgnoreCase) || packet.Message.Contains("loop", StringComparison.OrdinalIgnoreCase)));
    }

    TransportResult RunTransport(Device source, string target, TransportProtocol protocol, int port, bool learnArp)
    {
        var trace = new List<string>();
        var steps = new List<PacketStep>();
        var segments = new List<TransportSegment>();

        if (port is < 1 or > 65535)
        {
            var msg = $"Port {port} is out of range (1–65535).";
            steps.Add(new(PacketStage.Failed, source.Id, null, msg));
            var osi = BuildOsiBreakdown(source, null, "", target, protocol, null, port, ServiceName(protocol, port), steps, TransportOutcome.Failed, TcpState.Closed, msg, failedAtL4: true);
            return new(false, TransportOutcome.Failed, TcpState.Closed, msg, trace, steps, segments, osi)
            {
                Protocol = protocol,
                DestinationPort = port
            };
        }

        if (!source.Online)
        {
            var msg = $"{source.Name} is offline.";
            steps.Add(new(PacketStage.Failed, source.Id, null, msg));
            var osi = BuildOsiBreakdown(source, null, "", target, protocol, null, port, ServiceName(protocol, port), steps, TransportOutcome.Failed, TcpState.Closed, msg, failedAtL1: true);
            return new(false, TransportOutcome.Failed, TcpState.Closed, msg, trace, steps, segments, osi)
            {
                Protocol = protocol,
                DestinationPort = port
            };
        }

        if (!IpMath.Parse(target, out var destination))
        {
            var named = lab.Find(target);
            if (named is null)
            {
                var msg = $"Unknown destination '{target}'. Use an IP address or topology device name.";
                steps.Add(new(PacketStage.Failed, source.Id, null, msg));
                var osi = BuildOsiBreakdown(source, net.Interfaces(source).FirstOrDefault(), "", target, protocol, null, port, ServiceName(protocol, port), steps, TransportOutcome.Failed, TcpState.Closed, msg, failedAtL3: true);
                return new(false, TransportOutcome.Failed, TcpState.Closed, msg, trace, steps, segments, osi)
                {
                    Protocol = protocol,
                    DestinationPort = port
                };
            }
            destination = net.Interfaces(named)
                .SelectMany(i => new[] { i.Address.IPv4, i.Address.IPv6 })
                .Select(t => IpMath.Parse(t, out var ip) ? ip : null)
                .FirstOrDefault(ip => ip is not null) ?? IPAddress.None;
            if (destination.Equals(IPAddress.None))
            {
                var msg = $"{named.Name} has no address.";
                steps.Add(new(PacketStage.Failed, named.Id, null, msg));
                var osi = BuildOsiBreakdown(source, net.Interfaces(source).FirstOrDefault(), "", target, protocol, null, port, ServiceName(protocol, port), steps, TransportOutcome.Failed, TcpState.Closed, msg, failedAtL3: true);
                return new(false, TransportOutcome.Failed, TcpState.Closed, msg, trace, steps, segments, osi)
                {
                    Protocol = protocol,
                    DestinationPort = port
                };
            }
        }

        bool v6 = destination.AddressFamily == AddressFamily.InterNetworkV6;
        var initial = net.Select(source, destination, v6);
        if (initial is null || !IpMath.Parse(initial.Value.output.Address.Ip(v6), out var origin))
        {
            var msg = $"{source.Name} has no usable IPv{(v6 ? 6 : 4)} address or route.";
            steps.Add(new(PacketStage.Failed, source.Id, null, msg));
            var osi = BuildOsiBreakdown(source, net.Interfaces(source).FirstOrDefault(), "", destination.ToString(), protocol, null, port, ServiceName(protocol, port), steps, TransportOutcome.Failed, TcpState.Closed, msg, failedAtL1: net.Interfaces(source).FirstOrDefault()?.Cable is null, failedAtL3: true);
            return new(false, TransportOutcome.Failed, TcpState.Closed, msg, trace, steps, segments, osi)
            {
                Protocol = protocol,
                DestinationPort = port
            };
        }

        var sourceIface = initial.Value.output;
        int srcPort = EphemeralPort(source, destination, protocol, port);
        var traffic = TrafficFor(protocol, port);
        var service = ServiceName(protocol, port);
        var outFilter = new TransportFilter(protocol, srcPort, port);

        // Local loopback delivery (same device).
        if (origin.Equals(destination))
        {
            bool listening = IsListening(source, protocol, port);
            if (!listening)
            {
                var msg = protocol == TransportProtocol.Tcp
                    ? $"Connection refused by {source.Name} on TCP/{port} (RST, ACK): no service is listening."
                    : $"UDP/{port} port unreachable on {source.Name}: no service is listening.";
                steps.Add(new(PacketStage.Failed, source.Id, null, msg));
                var osiRefused = BuildOsiBreakdown(source, sourceIface, origin.ToString(), destination.ToString(), protocol, srcPort, port, service, steps, TransportOutcome.Refused, protocol == TransportProtocol.Tcp ? TcpState.Refused : TcpState.Stateless, msg, failedAtL4: true);
                return new(false, TransportOutcome.Refused, protocol == TransportProtocol.Tcp ? TcpState.Refused : TcpState.Stateless, msg, trace, steps, segments, osiRefused)
                {
                    ResponderId = source.Id,
                    SourcePort = srcPort,
                    DestinationPort = port,
                    Protocol = protocol
                };
            }
            trace.Add($"{source.Name}: local stack {protocol.ToString().ToUpperInvariant()} {origin}:{srcPort} → {destination}:{port} ({service})");
            steps.Add(new(PacketStage.Delivered, source.Id, null, trace[^1]));
            var outcome = protocol == TransportProtocol.Tcp ? TransportOutcome.Established : TransportOutcome.Delivered;
            var state = protocol == TransportProtocol.Tcp ? TcpState.Closed : TcpState.Stateless;
            var osiLocal = BuildOsiBreakdown(source, sourceIface, origin.ToString(), destination.ToString(), protocol, srcPort, port, service, steps, outcome, state, null);
            return new(true, outcome, state, $"{source.Name} answered locally on {protocol.ToString().ToUpperInvariant()}/{port} ({service}).", trace, steps, segments, osiLocal)
            {
                ResponderId = source.Id,
                SourcePort = srcPort,
                DestinationPort = port,
                Protocol = protocol
            };
        }

        // Step 1: Outbound segment (TCP SYN or UDP datagram).
        var statefulSessions = new HashSet<(Guid FirewallId, TransportProtocol Protocol, string Source, int SourcePort, string Destination, int DestinationPort)>();
        var patSessions = new Dictionary<(Guid RouterId, TransportProtocol Protocol, string GlobalIp, int GlobalPort), PatSession>();
        string outFlags = protocol == TransportProtocol.Tcp ? "SYN" : "UDP";
        var synSeg = new TransportSegment("OUT", protocol, origin.ToString(), srcPort, destination.ToString(), port, outFlags,
            protocol == TransportProtocol.Tcp ? "Initiate TCP 3-way handshake" : $"Send UDP datagram ({service})");
        segments.Add(synSeg);
        trace.Add($"{source.Name}  {origin}:{srcPort} → {destination}:{port}  {protocol.ToString().ToUpperInvariant()} [{outFlags}] ({service})");
        steps.Add(new(PacketStage.Origin, source.Id, null, trace[^1]));

        var outbound = net.Walk(source, origin, destination, traffic, trace, steps, learnArp, transport: outFilter, statefulSessions: statefulSessions, patSessions: patSessions);
        if (outbound.node is null)
        {
            var msg = $"Timed out ({protocol.ToString().ToUpperInvariant()}/{port}): {outbound.error}";
            steps.Add(new(PacketStage.Failed, outbound.failedAt, null, msg));
            bool l2Fail = outbound.error.Contains("ARP", StringComparison.OrdinalIgnoreCase)
                || outbound.error.Contains("Neighbor Discovery", StringComparison.OrdinalIgnoreCase)
                || outbound.error.Contains("port security", StringComparison.OrdinalIgnoreCase);
            bool fwPortBlocked = outbound.error.Contains("blocked", StringComparison.OrdinalIgnoreCase);
            var osiOutFail = BuildOsiBreakdown(
                source, sourceIface, origin.ToString(), destination.ToString(), protocol, srcPort, port, service, steps,
                TransportOutcome.TimedOut, protocol == TransportProtocol.Tcp ? TcpState.TimedOut : TcpState.Stateless, msg,
                failedAtL2: l2Fail, failedAtL3: !l2Fail && !fwPortBlocked, failedAtL4: fwPortBlocked);
            return new(false, TransportOutcome.TimedOut, protocol == TransportProtocol.Tcp ? TcpState.TimedOut : TcpState.Stateless, msg, trace, steps, segments, osiOutFail)
            {
                SourcePort = srcPort,
                DestinationPort = port,
                Protocol = protocol
            };
        }

        var responder = outbound.node;
        bool isListening = IsListening(responder, protocol, port);
        // If PAT translated the source IP:port on the way out, the responder replies to the translated port.
        var patSeen = patSessions.Values.LastOrDefault(s => s.Protocol == protocol && s.InsideGlobal == outbound.origin.ToString());
        int replyDstPort = patSeen?.GlobalPort ?? srcPort;
        var replyFilter = new TransportFilter(protocol, port, replyDstPort);

        // Step 2: Destination listener check.
        if (!isListening)
        {
            string rstFlags = protocol == TransportProtocol.Tcp ? "RST, ACK" : "ICMP Port Unreachable";
            var rstSeg = new TransportSegment("IN", protocol, outbound.target.ToString(), port, outbound.origin.ToString(), replyDstPort, rstFlags,
                $"No {protocol.ToString().ToUpperInvariant()} listener on port {port}");
            segments.Add(rstSeg);
            trace.Add($"{responder.Name}: no {protocol.ToString().ToUpperInvariant()} service listening on port {port}; sending {rstFlags}");
            steps.Add(new(PacketStage.Reply, responder.Id, null, trace[^1]));

            var rstBack = net.Walk(responder, outbound.target, outbound.origin, traffic, trace, steps, learnArp, transport: replyFilter, statefulSessions: statefulSessions, patSessions: patSessions);
            if (rstBack.node != source)
            {
                var msg = $"Timed out: {responder.Name} has no listener on {protocol.ToString().ToUpperInvariant()}/{port}, and the {rstFlags} reply could not return ({(string.IsNullOrEmpty(rstBack.error) ? "return path mismatch" : rstBack.error)}).";
                steps.Add(new(PacketStage.Failed, rstBack.failedAt ?? responder.Id, null, msg));
                var osiRstLost = BuildOsiBreakdown(source, sourceIface, origin.ToString(), destination.ToString(), protocol, srcPort, port, service, steps, TransportOutcome.TimedOut, protocol == TransportProtocol.Tcp ? TcpState.TimedOut : TcpState.Stateless, msg, failedAtL3: true, failedAtL4: true);
                return new(false, TransportOutcome.TimedOut, protocol == TransportProtocol.Tcp ? TcpState.TimedOut : TcpState.Stateless, msg, trace, steps, segments, osiRstLost)
                {
                    ResponderId = responder.Id,
                    SourcePort = srcPort,
                    DestinationPort = port,
                    Protocol = protocol
                };
            }

            var refusedMsg = protocol == TransportProtocol.Tcp
                ? $"Connection refused by {responder.Name} on TCP/{port} (RST, ACK): no service is listening."
                : $"UDP/{port} port unreachable on {responder.Name}: no service is listening.";
            steps.Add(new(PacketStage.Failed, responder.Id, null, refusedMsg));
            var osiRefused = BuildOsiBreakdown(source, sourceIface, origin.ToString(), destination.ToString(), protocol, srcPort, port, service, steps, TransportOutcome.Refused, protocol == TransportProtocol.Tcp ? TcpState.Refused : TcpState.Stateless, refusedMsg, failedAtL4: true);
            return new(false, TransportOutcome.Refused, protocol == TransportProtocol.Tcp ? TcpState.Refused : TcpState.Stateless, refusedMsg, trace, steps, segments, osiRefused)
            {
                ResponderId = responder.Id,
                SourcePort = srcPort,
                DestinationPort = port,
                Protocol = protocol
            };
        }

        // One-way UDP (Syslog UDP/514) succeeds once delivered to the listener.
        if (protocol == TransportProtocol.Udp && port == 514)
        {
            trace.Add($"{responder.Name}: accepted one-way UDP/514 (Syslog) datagram.");
            steps.Add(new(PacketStage.Delivered, responder.Id, null, trace[^1]));
            var osiOneWay = BuildOsiBreakdown(source, sourceIface, origin.ToString(), destination.ToString(), protocol, srcPort, port, service, steps, TransportOutcome.Delivered, TcpState.Stateless, null);
            return new(true, TransportOutcome.Delivered, TcpState.Stateless, $"{responder.Name} accepted UDP/514 ({service}) datagram (one-way).", trace, steps, segments, osiOneWay)
            {
                ResponderId = responder.Id,
                SourcePort = srcPort,
                DestinationPort = port,
                Protocol = protocol
            };
        }

        // Step 3: Return path (TCP SYN-ACK or UDP reply).
        string replyFlags = protocol == TransportProtocol.Tcp ? "SYN, ACK" : "UDP";
        var replySeg = new TransportSegment("IN", protocol, outbound.target.ToString(), port, outbound.origin.ToString(), replyDstPort, replyFlags,
            protocol == TransportProtocol.Tcp ? $"{responder.Name} accepts handshake on {service}" : $"{responder.Name} sends UDP reply ({service})");
        segments.Add(replySeg);
        trace.Add($"Reply [{replyFlags}]  {outbound.target}:{port} → {outbound.origin}:{replyDstPort}");
        steps.Add(new(PacketStage.Reply, responder.Id, null, $"{responder.Name} sends {replyFlags} to {outbound.origin}:{replyDstPort}."));

        var inbound = net.Walk(responder, outbound.target, outbound.origin, traffic, trace, steps, learnArp, transport: replyFilter, statefulSessions: statefulSessions, patSessions: patSessions);
        if (inbound.node != source)
        {
            var reason = string.IsNullOrEmpty(inbound.error)
                ? $"the {replyFlags} to {outbound.origin} reached {inbound.node?.Name ?? "another device"} instead of {source.Name}"
                : inbound.error;
            var msg = $"Timed out on return path ({replyFlags} lost): {reason}";
            steps.Add(new(PacketStage.Failed, inbound.failedAt ?? inbound.node?.Id, null, msg));
            var osiRetFail = BuildOsiBreakdown(source, sourceIface, origin.ToString(), destination.ToString(), protocol, srcPort, port, service, steps, TransportOutcome.TimedOut, protocol == TransportProtocol.Tcp ? TcpState.TimedOut : TcpState.Stateless, msg, failedAtL3: !reason.Contains("blocked", StringComparison.OrdinalIgnoreCase), failedAtL4: reason.Contains("blocked", StringComparison.OrdinalIgnoreCase));
            return new(false, TransportOutcome.TimedOut, protocol == TransportProtocol.Tcp ? TcpState.TimedOut : TcpState.Stateless, msg, trace, steps, segments, osiRetFail)
            {
                ResponderId = responder.Id,
                SourcePort = srcPort,
                DestinationPort = port,
                Protocol = protocol
            };
        }

        if (protocol == TransportProtocol.Udp)
        {
            steps.Add(new(PacketStage.Delivered, source.Id, null, $"UDP/{port} reply delivered to {source.Name}:{srcPort}."));
            var osiUdpOk = BuildOsiBreakdown(source, sourceIface, origin.ToString(), destination.ToString(), protocol, srcPort, port, service, steps, TransportOutcome.Delivered, TcpState.Stateless, null);
            return new(true, TransportOutcome.Delivered, TcpState.Stateless, $"{responder.Name} replied on UDP/{port} ({service}).", trace, steps, segments, osiUdpOk)
            {
                ResponderId = responder.Id,
                SourcePort = srcPort,
                DestinationPort = port,
                Protocol = protocol
            };
        }

        // Step 4: TCP final ACK (ESTABLISHED) + graceful close (FIN → FIN, ACK → ACK).
        var ackSeg = new TransportSegment("OUT", TransportProtocol.Tcp, origin.ToString(), srcPort, destination.ToString(), port, "ACK", "Handshake complete (ESTABLISHED)");
        var finSeg = new TransportSegment("OUT", TransportProtocol.Tcp, origin.ToString(), srcPort, destination.ToString(), port, "FIN, ACK", "Client initiates graceful close");
        var finAckSeg = new TransportSegment("IN", TransportProtocol.Tcp, outbound.target.ToString(), port, outbound.origin.ToString(), replyDstPort, "FIN, ACK", $"{responder.Name} acknowledges close");
        var finalAck = new TransportSegment("OUT", TransportProtocol.Tcp, origin.ToString(), srcPort, destination.ToString(), port, "ACK", "Connection closed cleanly (CLOSED)");
        segments.Add(ackSeg);
        segments.Add(finSeg);
        segments.Add(finAckSeg);
        segments.Add(finalAck);

        trace.Add($"{source.Name}  {origin}:{srcPort} → {destination}:{port}  TCP [ACK] (ESTABLISHED)");
        trace.Add($"{source.Name} ↔ {responder.Name}  TCP graceful close [FIN, ACK → FIN, ACK → ACK] (CLOSED)");
        steps.Add(new(PacketStage.Delivered, source.Id, null, $"TCP/{port} ({service}) established and closed cleanly with {responder.Name}."));

        var osiTcpOk = BuildOsiBreakdown(source, sourceIface, origin.ToString(), destination.ToString(), protocol, srcPort, port, service, steps, TransportOutcome.Established, TcpState.Closed, null);
        return new(true, TransportOutcome.Established, TcpState.Closed, $"{responder.Name} accepted TCP/{port} ({service}): SYN → SYN-ACK → ACK established and closed cleanly.", trace, steps, segments, osiTcpOk)
        {
            ResponderId = responder.Id,
            SourcePort = srcPort,
            DestinationPort = port,
            Protocol = protocol
        };
    }

    OsiBreakdown BuildOsiBreakdown(
        Device source,
        NetworkEngine.Interface? sourceIface,
        string originIp,
        string targetIp,
        TransportProtocol? protocol,
        int? sourcePort,
        int? destPort,
        string service,
        IReadOnlyList<PacketStep> steps,
        TransportOutcome outcome,
        TcpState tcpState,
        string? failureMessage,
        bool failedAtL1 = false,
        bool failedAtL2 = false,
        bool failedAtL3 = false,
        bool failedAtL4 = false)
    {
        var vlans = steps.Where(s => s.Vlan is not null).Select(s => s.Vlan!.Value).Distinct().Order().ToArray();
        var l1Ok = !failedAtL1 && source.Online && (sourceIface?.Cable is not null || originIp == targetIp);
        var l2Ok = l1Ok && !failedAtL2;
        var l3Ok = l2Ok && !failedAtL3;
        var l4Ok = l3Ok && !failedAtL4 && outcome is TransportOutcome.Established or TransportOutcome.Delivered;

        string l1Summary = !source.Online
            ? $"{source.Name} is powered off."
            : sourceIface?.Cable is null && originIp != targetIp
                ? $"{source.Name} has no active Ethernet cable."
                : $"{source.Name} {net.AdapterName(sourceIface!)} link UP (Ethernet).";

        string l2Summary = !l1Ok
            ? "Skipped (Layer 1 down)."
            : failedAtL2
                ? failureMessage ?? "ARP / Layer 2 forwarding failed."
                : $"MAC {AdapterMac.Of(sourceIface!)} {(vlans.Length > 0 ? $"• VLAN {string.Join(",", vlans)} " : "")}• ARP/L2 framing OK.";

        string l3Summary = !l2Ok
            ? "Skipped (Layer 2 failed)."
            : failedAtL3
                ? failureMessage ?? "Routing or Layer 3 filtering failed."
                : $"{(originIp.Length == 0 ? source.Name : originIp)} → {targetIp} • IP routing & forwarding OK.";

        string l4Proto = protocol is { } p ? p.ToString().ToUpperInvariant() : "ICMP";
        string l4Summary = !l3Ok
            ? "Skipped (Layer 3 failed)."
            : failedAtL4
                ? failureMessage ?? "Transport refused or blocked."
                : protocol is TransportProtocol.Tcp
                    ? $"TCP {sourcePort} → {destPort} • SYN / SYN-ACK / ACK + FIN close."
                    : protocol is TransportProtocol.Udp
                        ? $"UDP {sourcePort} → {destPort} • connectionless datagram."
                        : "ICMP echo request/reply (no transport port).";

        string l5Summary = !l4Ok
            ? $"Not established ({outcome})."
            : protocol is TransportProtocol.Tcp
                ? $"TCP session established then {tcpState.ToString().ToUpperInvariant()}."
                : "Connectionless / stateless exchange.";

        string l6Summary = !l4Ok
            ? "No payload decoded."
            : $"Simulated {service} message encoding (lab-only, offline).";

        string l7Summary = !l4Ok
            ? $"Service {service} not reached."
            : $"Target {service} service answered cleanly.";

        return new OsiBreakdown(
        [
            new(OsiLayer.Physical,     "Physical",     "Ethernet",  l1Ok ? "OK" : "FAIL", l1Summary),
            new(OsiLayer.DataLink,     "Data Link",    vlans.Length > 0 ? "802.3 / 802.1Q" : "802.3 / ARP", l2Ok ? "OK" : (l1Ok ? "FAIL" : "SKIP"), l2Summary),
            new(OsiLayer.Network,      "Network",      targetIp.Contains(':') ? "IPv6" : "IPv4", l3Ok ? "OK" : (l2Ok ? "FAIL" : "SKIP"), l3Summary),
            new(OsiLayer.Transport,    "Transport",    l4Proto,     l4Ok ? "OK" : (l3Ok ? "FAIL" : "SKIP"), l4Summary),
            new(OsiLayer.Session,      "Session",      protocol == TransportProtocol.Tcp ? "TCP State" : "Stateless", l4Ok ? "OK" : "SKIP", l5Summary),
            new(OsiLayer.Presentation, "Presentation", "Lab Payload", l4Ok ? "OK" : "SKIP", l6Summary),
            new(OsiLayer.Application,  "Application",  service,     l4Ok ? "OK" : "SKIP", l7Summary),
        ]);
    }
}
