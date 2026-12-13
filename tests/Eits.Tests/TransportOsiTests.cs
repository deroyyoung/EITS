using Eits.Core;

static class TransportOsiTests
{
    static void T(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    static void Eq<TValue>(TValue expected, TValue actual, string? message = null)
    {
        if (!EqualityComparer<TValue>.Default.Equals(expected, actual))
            throw new Exception(message ?? $"Expected {expected}, got {actual}.");
    }

    static (LabState lab, Device pc, Device fw, Device srv) BuildRoutedFirewallLab()
    {
        var lab = new LabState { Name = "Transport Lab" };
        var pc = lab.Add(DeviceKind.Computer, 100, 100);
        pc.Name = "PC1";
        pc.Network.IPv4 = "10.10.1.10";
        pc.Network.Prefix4 = 24;
        pc.Network.Gateway4 = "10.10.1.1";

        var fw = lab.Add(DeviceKind.Firewall, 300, 100);
        fw.Name = "FW1";

        var srv = lab.Add(DeviceKind.Server, 500, 100);
        srv.Name = "SRV1";
        srv.Network.IPv4 = "10.20.1.10";
        srv.Network.Prefix4 = 24;
        srv.Network.Gateway4 = "10.20.1.1";
        srv.Server.WebHome = new WebPage("Intranet", "Welcome to EITS");
        srv.Server.DnsEnabled = true;

        var left = lab.Connect(pc, fw);
        left.At(fw.Id).Network.IPv4 = "10.10.1.1";
        left.At(fw.Id).Network.Prefix4 = 24;

        var right = lab.Connect(fw, srv);
        right.At(fw.Id).Network.IPv4 = "10.20.1.1";
        right.At(fw.Id).Network.Prefix4 = 24;

        return (lab, pc, fw, srv);
    }

    public static void TcpHandshakeRefusedAndClose()
    {
        var (lab, pc, fw, srv) = BuildRoutedFirewallLab();
        fw.Rules.Add(new FirewallRule("*", "*", null, true));

        var transport = new TransportEngine(lab);
        var res = transport.ConnectTcp(pc, "10.20.1.10", 80, learnArp: true);

        T(res.Success, $"Expected TCP/80 to succeed, got: {res.Message}");
        Eq(TransportOutcome.Established, res.Outcome);
        Eq(TcpState.Closed, res.FinalState);
        Eq(srv.Id, res.ResponderId);
        T(res.SourcePort is >= TransportEngine.EphemeralMin and <= TransportEngine.EphemeralMax, "Ephemeral port out of range.");
        Eq(80, res.DestinationPort);
        // Full lifecycle: SYN -> SYN, ACK -> ACK -> FIN, ACK -> FIN, ACK -> ACK.
        Eq(6, res.Segments.Count, "Expected 6 TCP segments (3-way handshake + graceful close).");
        Eq("SYN", res.Segments[0].Flags);
        Eq("SYN, ACK", res.Segments[1].Flags);
        Eq("ACK", res.Segments[2].Flags);
        Eq("FIN, ACK", res.Segments[3].Flags);
        Eq("FIN, ACK", res.Segments[4].Flags);
        Eq("ACK", res.Segments[5].Flags);

        // Deterministic ephemeral port across repeated calls.
        var res2 = transport.ConnectTcp(pc, "10.20.1.10", 80);
        Eq(res.SourcePort, res2.SourcePort, "Ephemeral source port should be deterministic.");

        // Reachable host with no listener on TCP/443 -> Refused (RST, ACK).
        var refused = transport.ConnectTcp(pc, "10.20.1.10", 443);
        T(!refused.Success, "Expected TCP/443 with no listener to fail.");
        Eq(TransportOutcome.Refused, refused.Outcome);
        Eq(TcpState.Refused, refused.FinalState);
        T(refused.Message.Contains("refused", StringComparison.OrdinalIgnoreCase), refused.Message);
        T(refused.Segments.Any(s => s.Flags == "RST, ACK"), "Expected RST, ACK segment on refused port.");
    }

    public static void FirewallDistinguishesTransportAndPortAndReturnPath()
    {
        var (lab, pc, fw, srv) = BuildRoutedFirewallLab();
        // Allow TCP/80 in both directions; allow UDP/53 in both directions; block everything else (including TCP/53 and TCP/443).
        fw.Rules.Add(new FirewallRule("10.10.1.0/24", "10.20.1.10/32", null, true, TransportProtocol.Tcp, 80));
        fw.Rules.Add(new FirewallRule("10.20.1.10/32", "10.10.1.0/24", null, true, TransportProtocol.Tcp, 80));
        fw.Rules.Add(new FirewallRule("10.10.1.0/24", "10.20.1.10/32", null, true, TransportProtocol.Udp, 53));
        fw.Rules.Add(new FirewallRule("10.20.1.10/32", "10.10.1.0/24", null, true, TransportProtocol.Udp, 53));

        var transport = new TransportEngine(lab);

        // TCP/80 passes.
        var http = transport.ConnectTcp(pc, "10.20.1.10", 80);
        T(http.Success && http.Outcome == TransportOutcome.Established, $"TCP/80 should succeed: {http.Message}");

        // UDP/53 passes, while TCP/53 (same port, different transport) is blocked and times out!
        var dnsUdp = transport.SendUdp(pc, "10.20.1.10", 53);
        T(dnsUdp.Success && dnsUdp.Outcome == TransportOutcome.Delivered, $"UDP/53 should succeed: {dnsUdp.Message}");

        var dnsTcp = transport.ConnectTcp(pc, "10.20.1.10", 53);
        T(!dnsTcp.Success && dnsTcp.Outcome == TransportOutcome.TimedOut, $"TCP/53 should time out when only UDP/53 is allowed: {dnsTcp.Message}");
        T(dnsTcp.Message.Contains("blocked", StringComparison.OrdinalIgnoreCase), dnsTcp.Message);

        // Asymmetric return path: remove reverse rule for TCP/80 -> SYN reaches server, SYN-ACK blocked -> TimedOut!
        fw.Rules.RemoveAt(1);
        var asym = transport.ConnectTcp(pc, "10.20.1.10", 80);
        T(!asym.Success && asym.Outcome == TransportOutcome.TimedOut, $"Expected return-path timeout: {asym.Message}");
        T(asym.Message.Contains("return path", StringComparison.OrdinalIgnoreCase), asym.Message);
        T(asym.Segments.Any(s => s.Flags == "SYN, ACK"), "Server should have generated SYN, ACK before return path dropped it.");

        // Save/reopen preserves Transport and Port on FirewallRule, and rejects invalid ports.
        var json = Persistence.Encode(lab);
        var reopened = Persistence.Decode(json);
        var fwReopened = reopened.Find("FW1")!;
        Eq(TransportProtocol.Tcp, fwReopened.Rules[0].Transport);
        Eq(80, fwReopened.Rules[0].Port);

        var badJson = json.Replace("\"Port\": 80", "\"Port\": 70000");
        bool rejected = false;
        try { Persistence.Decode(badJson); }
        catch (InvalidDataException) { rejected = true; }
        T(rejected, "Expected Persistence.Decode to reject out-of-range firewall port 70000.");
    }

    public static void UdpExchangeOneWayAndPortUnreachable()
    {
        var (lab, pc, fw, srv) = BuildRoutedFirewallLab();
        fw.Rules.Add(new FirewallRule("*", "*", null, true));
        var transport = new TransportEngine(lab);

        // UDP/53 listening -> Delivered with reply.
        var dns = transport.SendUdp(pc, "10.20.1.10", 53);
        T(dns.Success && dns.Outcome == TransportOutcome.Delivered, dns.Message);
        Eq(TcpState.Stateless, dns.FinalState);
        Eq(2, dns.Segments.Count);

        // UDP/514 Syslog -> one-way Delivered without requiring return path.
        fw.Rules.Clear();
        fw.Rules.Add(new FirewallRule("10.10.1.0/24", "10.20.1.10/32", null, true, TransportProtocol.Udp, 514));
        var syslog = transport.SendUdp(pc, "10.20.1.10", 514);
        T(syslog.Success && syslog.Outcome == TransportOutcome.Delivered, $"One-way UDP/514 should succeed: {syslog.Message}");
        Eq(1, syslog.Segments.Count);

        // UDP/161 not listening on server -> Refused (ICMP Port Unreachable) when return path allows it.
        fw.Rules.Add(new FirewallRule("*", "*", null, true));
        var snmp = transport.SendUdp(pc, "10.20.1.10", 161);
        T(!snmp.Success && snmp.Outcome == TransportOutcome.Refused, $"Expected UDP/161 refused: {snmp.Message}");
        T(snmp.Segments.Any(s => s.Flags == "ICMP Port Unreachable"), "Expected ICMP Port Unreachable segment.");
    }

    public static void OsiSevenLayerBreakdownPinpointsFailureLayer()
    {
        var (lab, pc, fw, srv) = BuildRoutedFirewallLab();
        fw.Rules.Add(new FirewallRule("*", "*", null, true));
        var transport = new TransportEngine(lab);

        // Healthy TCP/80: all 7 layers OK.
        var ok = transport.ConnectTcp(pc, "10.20.1.10", 80);
        Eq(7, ok.Osi.Layers.Count);
        T(ok.Osi.Layers.All(l => l.Status == "OK"), $"Expected all 7 OSI layers OK:\n{ok.Osi.Format()}");

        // Refused port (TCP/443): L1-L3 OK, L4 FAIL, L5-L7 SKIP.
        var l4Fail = transport.ConnectTcp(pc, "10.20.1.10", 443);
        Eq("OK", l4Fail.Osi.Layers[0].Status);
        Eq("OK", l4Fail.Osi.Layers[1].Status);
        Eq("OK", l4Fail.Osi.Layers[2].Status);
        Eq("FAIL", l4Fail.Osi.Layers[3].Status);
        Eq("SKIP", l4Fail.Osi.Layers[6].Status);

        // Powered-off client: L1 FAIL, L2-L7 SKIP.
        pc.Online = false;
        var l1Fail = transport.ConnectTcp(pc, "10.20.1.10", 80);
        Eq("FAIL", l1Fail.Osi.Layers[0].Status);
        Eq("SKIP", l1Fail.Osi.Layers[1].Status);
    }

    public static void ConsoleCommandsNetstatTncAndOsi()
    {
        var (lab, pc, fw, srv) = BuildRoutedFirewallLab();
        fw.Rules.Add(new FirewallRule("*", "*", null, true));
        var shell = new LabShell(lab);

        var netstat = shell.Run(srv, "netstat -ano");
        T(netstat.Contains("TCP") && netstat.Contains(":80") && netstat.Contains("HTTP"), netstat);
        T(netstat.Contains("UDP") && netstat.Contains(":53") && netstat.Contains("DNS"), netstat);

        var tnc = shell.Run(pc, "tnc 10.20.1.10 -port 80");
        T(tnc.Contains("PASS") && tnc.Contains("SYN, ACK") && tnc.Contains("L4 Transport"), tnc);

        var tncUdp = shell.Run(pc, "test-netconnection 10.20.1.10 -port 53 -udp");
        T(tncUdp.Contains("PASS") && tncUdp.Contains("UDP") && tncUdp.Contains("L7 Application"), tncUdp);

        var osi = shell.Run(pc, "osi 10.20.1.10 tcp 80");
        T(osi.Contains("L1 Physical") && osi.Contains("L7 Application"), osi);
    }

    public static void RouterExtendedAclMatchesTcpUdpAndPort()
    {
        var lab = new LabState { Name = "Router ACL Transport Lab" };
        var pc = lab.Add(DeviceKind.Computer, 100, 100);
        pc.Name = "PC1";
        pc.Network.IPv4 = "10.10.1.10";
        pc.Network.Prefix4 = 24;
        pc.Network.Gateway4 = "10.10.1.1";

        var r1 = lab.Add(DeviceKind.Router, 300, 100);
        r1.Name = "R1";

        var srv = lab.Add(DeviceKind.Server, 500, 100);
        srv.Name = "SRV1";
        srv.Network.IPv4 = "10.20.1.10";
        srv.Network.Prefix4 = 24;
        srv.Network.Gateway4 = "10.20.1.1";
        srv.Server.WebHome = new WebPage("Intranet", "Welcome");
        srv.Server.DnsEnabled = true;

        var left = lab.Connect(pc, r1);
        left.At(r1.Id).Network.IPv4 = "10.10.1.1";
        left.At(r1.Id).Network.Prefix4 = 24;

        var right = lab.Connect(r1, srv);
        right.At(r1.Id).Network.IPv4 = "10.20.1.1";
        right.At(r1.Id).Network.Prefix4 = 24;

        var cli = new RouterConsole(lab, r1);
        cli.Execute("enable");
        cli.Execute("configure terminal");
        cli.Execute("ip access-list extended WEB_DNS_ONLY");
        var addHttp = cli.Execute("permit tcp 10.10.1.0 0.0.0.255 host 10.20.1.10 eq www");
        T(addHttp.Text.Contains("10 permit tcp 10.10.1.0 0.0.0.255 host 10.20.1.10 eq 80"), addHttp.Text);
        var addDns = cli.Execute("permit udp any host 10.20.1.10 eq dns");
        T(addDns.Text.Contains("20 permit udp any host 10.20.1.10 eq 53"), addDns.Text);
        cli.Execute("exit");
        cli.Execute("interface Gi0/0");
        cli.Execute("ip access-group WEB_DNS_ONLY in");
        cli.Execute("end");
        cli.Execute("copy running-config startup-config");

        var transport = new TransportEngine(lab);
        // TCP/80 permitted by line 10.
        var http = transport.ConnectTcp(pc, "10.20.1.10", 80, learnArp: true);
        T(http.Success && http.Outcome == TransportOutcome.Established, $"Expected TCP/80 permitted: {http.Message}");

        // UDP/53 permitted by line 20.
        var dnsUdp = transport.SendUdp(pc, "10.20.1.10", 53, learnArp: true);
        T(dnsUdp.Success && dnsUdp.Outcome == TransportOutcome.Delivered, $"Expected UDP/53 permitted: {dnsUdp.Message}");

        // TCP/53 (wrong transport) and TCP/443 (wrong port) hit implicit deny and time out.
        var dnsTcp = transport.ConnectTcp(pc, "10.20.1.10", 53, learnArp: true);
        T(!dnsTcp.Success && dnsTcp.Outcome == TransportOutcome.TimedOut && dnsTcp.Message.Contains("WEB_DNS_ONLY"), dnsTcp.Message);

        var https = transport.ConnectTcp(pc, "10.20.1.10", 443, learnArp: true);
        T(!https.Success && https.Outcome == TransportOutcome.TimedOut && https.Message.Contains("WEB_DNS_ONLY"), https.Message);

        var show = cli.Execute("show access-lists WEB_DNS_ONLY").Text;
        T(show.Contains("10 permit tcp 10.10.1.0 0.0.0.255 host 10.20.1.10 eq 80") && show.Contains("match"), show);

        // Save, reopen, and reload preserve tcp/udp and eq port entries.
        var reopened = Persistence.Decode(Persistence.Encode(lab));
        var r1Reopened = reopened.Find("R1")!;
        var cli2 = new RouterConsole(reopened, r1Reopened);
        cli2.Execute("enable");
        cli2.Execute("reload");
        var showAfterReload = cli2.Execute("show access-lists WEB_DNS_ONLY").Text;
        T(showAfterReload.Contains("10 permit tcp 10.10.1.0 0.0.0.255 host 10.20.1.10 eq 80"), showAfterReload);
        T(showAfterReload.Contains("20 permit udp any host 10.20.1.10 eq 53"), showAfterReload);
    }

    public static void StatefulFirewallAllowsEstablishedReturnTrafficAndPersists()
    {
        var (lab, pc, fw, srv) = BuildRoutedFirewallLab();
        // Outbound rule ONLY (no reverse rule): stateless fails on return path, stateful succeeds!
        fw.Rules.Add(new FirewallRule("10.10.1.0/24", "10.20.1.10/32", null, true, TransportProtocol.Tcp, 80));
        fw.Rules.Add(new FirewallRule("10.10.1.0/24", "10.20.1.10/32", null, true, TransportProtocol.Tcp, 443));

        var transport = new TransportEngine(lab);
        var stateless = transport.ConnectTcp(pc, "10.20.1.10", 80);
        T(!stateless.Success && stateless.Outcome == TransportOutcome.TimedOut, $"Stateless firewall should block return SYN-ACK: {stateless.Message}");

        fw.StatefulFirewall = true;
        var stateful = transport.ConnectTcp(pc, "10.20.1.10", 80);
        T(stateful.Success && stateful.Outcome == TransportOutcome.Established, $"Stateful firewall should allow established return traffic: {stateful.Message}");
        T(stateful.Trace.Any(line => line.Contains("established return", StringComparison.OrdinalIgnoreCase)), string.Join("\n", stateful.Trace));

        // Outbound TCP/443 permitted, no listener on SRV1 -> RST, ACK returns cleanly through stateful session -> Refused.
        var refused = transport.ConnectTcp(pc, "10.20.1.10", 443);
        T(!refused.Success && refused.Outcome == TransportOutcome.Refused, $"Expected Refused via stateful RST return: {refused.Message}");

        // Save/reopen preserves StatefulFirewall, and setting it on a non-firewall device is rejected.
        var json = Persistence.Encode(lab);
        var reopened = Persistence.Decode(json);
        Eq(true, reopened.Find("FW1")!.StatefulFirewall);

        pc.StatefulFirewall = true;
        bool rejected = false;
        try { Persistence.Decode(Persistence.Encode(lab)); }
        catch (InvalidDataException) { rejected = true; }
        T(rejected, "Expected Persistence.Decode to reject StatefulFirewall on a Computer.");
    }

    public static void TransportOsiGuidedLabWalkthroughAndGrading()
    {
        var lab = Exercises.Create(TransportOsiLab.Id);
        var initial = Exercises.Grade(lab);
        Eq(4, initial.Count);
        T(initial[0].Pass, "DNS should pass initially.");
        T(!initial[1].Pass, "HTTP should fail initially.");
        T(!initial[2].Pass, "SMTP should fail initially.");
        T(initial[3].Pass, "Least privilege should pass initially.");

        // Step 1: Repair RTR01 LAN_IN ACL for TCP/80 and TCP/25.
        var rtr = lab.Find("RTR01")!;
        var cli = new RouterConsole(lab, rtr);
        cli.Execute("enable");
        cli.Execute("configure terminal");
        cli.Execute("ip access-list extended LAN_IN");
        cli.Execute("permit tcp 10.77.50.0 0.0.0.255 host 10.77.70.10 eq www");
        cli.Execute("permit tcp 10.77.50.0 0.0.0.255 host 10.77.70.10 eq smtp");
        cli.Execute("end");

        var pc = lab.Find("PC01")!;
        var transport = new TransportEngine(lab);
        // TCP/80 now succeeds, while TCP/25 transitions from TimedOut to Refused because SRV01 Mail is off!
        var smtpRefused = transport.ConnectTcp(pc, TransportOsiLab.ServerIp, 25);
        Eq(TransportOutcome.Refused, smtpRefused.Outcome, $"Expected TCP/25 Refused before enabling Mail, got: {smtpRefused.Message}");

        var mid = Exercises.Grade(lab);
        Eq(3, mid.Count(g => g.Pass), "Expected 3/4 passing after router ACL repair.");

        // Step 2: Enable Mail on SRV01 -> 4/4 pass and survive save/reopen.
        lab.Find("SRV01")!.Server.Mail!.Enabled = true;
        var done = Exercises.Grade(lab);
        T(done.All(g => g.Pass), "Expected 4/4 passing after enabling Mail.");

        var reopened = Persistence.Decode(Persistence.Encode(lab));
        T(Exercises.Grade(reopened).All(g => g.Pass), "Expected 4/4 passing after save/reopen.");

        var solved = Exercises.Create(TransportOsiLab.Id, solved: true);
        T(Exercises.Grade(solved).All(g => g.Pass), "Expected solved factory to grade 4/4.");
    }
}
