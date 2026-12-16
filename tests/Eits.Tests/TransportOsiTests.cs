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

        // Healthy TCP/80: only the network path and transport behavior are verified.
        var ok = transport.ConnectTcp(pc, "10.20.1.10", 80);
        Eq(7, ok.Osi.Layers.Count);
        T(ok.Osi.Layers.Take(4).All(l => l.Status == "OK"), ok.Osi.Format());
        T(ok.Osi.Layers.Skip(4).All(l => l.Status == "SKIP"), ok.Osi.Format());
        T(ok.Osi.Layers[6].Summary.Contains("listener was reachable") &&
          ok.Osi.Layers[6].Summary.Contains("no application request was tested"), ok.Osi.Format());

        var ping = transport.InspectOsi(pc, "10.20.1.10");
        Eq("OK", ping.Layers[2].Status);
        T(ping.Layers[2].Protocol.Contains("ICMP"), ping.Format());
        T(ping.Layers.Skip(3).All(l => l.Status == "SKIP"), ping.Format());

        var unknown = transport.InspectOsi(pc, "not-a-lab-device");
        Eq("FAIL", unknown.Layers[2].Status);
        T(unknown.Layers.Skip(3).All(l => l.Status == "SKIP"), unknown.Format());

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

    public static void PatOverloadSharesSingleOutsideIpAcrossMultipleInsidePcsAndReloads()
    {
        var lab = new LabState { Name = "PAT Overload Lab" };
        var pc1 = lab.Add(DeviceKind.Computer, 60, 80);
        pc1.Name = "PC1";
        pc1.Network = new() { IPv4 = "10.10.1.10", Prefix4 = 24, Gateway4 = "10.10.1.1" };

        var pc2 = lab.Add(DeviceKind.Computer, 60, 220);
        pc2.Name = "PC2";
        pc2.Network = new() { IPv4 = "10.10.1.20", Prefix4 = 24, Gateway4 = "10.10.1.1" };

        var sw = lab.Add(DeviceKind.Switch, 200, 150);
        var r1 = lab.Add(DeviceKind.Router, 360, 150);
        r1.Name = "R1";

        var srv = lab.Add(DeviceKind.Server, 540, 150);
        srv.Name = "EXT_SRV";
        // Notice: EXT_SRV has NO route back to private 10.10.1.0/24 — only connected 203.0.113.0/24!
        srv.Network = new() { IPv4 = "203.0.113.10", Prefix4 = 24 };
        srv.Server.WebHome = new WebPage("Public", "Outside server");
        srv.Server.DnsEnabled = true;

        lab.Connect(pc1, sw);
        lab.Connect(pc2, sw);
        var inside = lab.Connect(sw, r1);
        inside.At(r1.Id).Network = new() { IPv4 = "10.10.1.1", Prefix4 = 24 };
        var outside = lab.Connect(r1, srv);
        outside.At(r1.Id).Network = new() { IPv4 = "203.0.113.1", Prefix4 = 24 };

        var transport = new TransportEngine(lab);
        // Without PAT, EXT_SRV cannot route replies back to 10.10.1.10 -> TimedOut on return path.
        var beforePat = transport.ConnectTcp(pc1, "203.0.113.10", 80);
        T(!beforePat.Success && beforePat.Outcome == TransportOutcome.TimedOut, beforePat.Message);

        // Configure PAT overload via Cisco-style CLI.
        var cli = new RouterConsole(lab, r1);
        cli.Execute("enable");
        cli.Execute("configure terminal");
        cli.Execute("ip access-list extended NAT_LAN");
        cli.Execute("permit ip 10.10.1.0 0.0.0.255 any");
        cli.Execute("exit");
        cli.Execute("interface Gi0/0");
        cli.Execute("ip nat inside");
        cli.Execute("interface Gi0/1");
        cli.Execute("ip nat outside");
        cli.Execute("exit");
        var patReply = cli.Execute("ip nat inside source list NAT_LAN interface Gi0/1 overload");
        T(patReply.Succeeded && patReply.Text.Contains("PAT overload set"), patReply.Text);
        cli.Execute("end");
        cli.Execute("copy running-config startup-config");

        // Both PC1 and PC2 share 203.0.113.1 via distinct translated ports.
        var http1 = transport.ConnectTcp(pc1, "203.0.113.10", 80, learnArp: true);
        var http2 = transport.ConnectTcp(pc2, "203.0.113.10", 80, learnArp: true);
        var dns1 = transport.SendUdp(pc1, "203.0.113.10", 53, learnArp: true);

        T(http1.Success && http1.Outcome == TransportOutcome.Established, $"PC1 PAT TCP/80 failed: {http1.Message}");
        T(http2.Success && http2.Outcome == TransportOutcome.Established, $"PC2 PAT TCP/80 failed: {http2.Message}");
        T(dns1.Success && dns1.Outcome == TransportOutcome.Delivered, $"PC1 PAT UDP/53 failed: {dns1.Message}");
        T(http1.Trace.Any(l => l.Contains("PAT inside source 10.10.1.10:") && l.Contains("203.0.113.1:")), string.Join("\n", http1.Trace));
        T(http1.Trace.Any(l => l.Contains("PAT outside destination 203.0.113.1:") && l.Contains("10.10.1.10:")), string.Join("\n", http1.Trace));
        var patPort1 = Nat.PatPort(System.Net.IPAddress.Parse("10.10.1.10"), http1.SourcePort, TransportProtocol.Tcp);
        var patPort2 = Nat.PatPort(System.Net.IPAddress.Parse("10.10.1.20"), http2.SourcePort, TransportProtocol.Tcp);
        T(patPort1 != patPort2, "Distinct inside PCs should receive distinct translated PAT ports.");
        var finAck = http1.Segments.Last(s => s.Direction == "IN" && s.Flags == "FIN, ACK");
        Eq(patPort1, finAck.DestinationPort, "Server FIN, ACK under PAT must target the translated outside port.");

        // Deterministic collision probing: if another inside host already holds the hashed outside port, probe linearly without clobbering.
        var collidingTable = new Dictionary<(Guid RouterId, TransportProtocol Protocol, string GlobalIp, int GlobalPort), PatSession>
        {
            [(r1.Id, TransportProtocol.Tcp, "203.0.113.1", patPort1)] =
                new PatSession(r1.Id, TransportProtocol.Tcp, "10.10.1.99", 55000, "203.0.113.1", patPort1)
        };
        var probed = Nat.AllocatePatPort(r1.Id, System.Net.IPAddress.Parse("10.10.1.10"), http1.SourcePort, TransportProtocol.Tcp, "203.0.113.1", collidingTable);
        T(probed != patPort1 && probed is >= 10000 and <= 65535, $"Expected collision probe away from {patPort1}, got {probed}.");

        var showNat = cli.Execute("show ip nat translations").Text;
        T(showNat.Contains("PAT overload: list NAT_LAN"), showNat);
        var showRun = cli.Execute("show running-config").Text;
        T(showRun.Contains("ip nat inside source list NAT_LAN interface Gi0/1 overload"), showRun);

        // Save, reopen, and reload preserve PAT overload.
        var reopened = Persistence.Decode(Persistence.Encode(lab));
        var r1Re = reopened.Find("R1")!;
        var cli2 = new RouterConsole(reopened, r1Re);
        cli2.Execute("enable");
        cli2.Execute("reload confirm");
        T(r1Re.NatOverload is { AccessList: "NAT_LAN", OutsideInterface: "Gi0/1" }, "PAT overload lost on reload.");
    }

    public static void AsymmetricRoutingThroughTwoStatefulFirewallsDropsReturnTraffic()
    {
        var lab = new LabState { Name = "Asymmetric Stateful Lab" };
        var pc = lab.Add(DeviceKind.Computer, 60, 160);
        pc.Name = "PC1";
        pc.Network = new() { IPv4 = "10.10.1.10", Prefix4 = 24, Gateway4 = "10.10.1.1" };

        var r1 = lab.Add(DeviceKind.Router, 200, 160);
        r1.Name = "R1";
        var fw1 = lab.Add(DeviceKind.Firewall, 360, 80);
        fw1.Name = "FW1";
        fw1.StatefulFirewall = true;
        fw1.Rules.Add(new FirewallRule("10.10.1.0/24", "10.20.1.10/32", null, true, TransportProtocol.Tcp, 80));

        var fw2 = lab.Add(DeviceKind.Firewall, 360, 240);
        fw2.Name = "FW2";
        fw2.StatefulFirewall = true;
        fw2.Rules.Add(new FirewallRule("10.10.1.0/24", "10.20.1.10/32", null, true, TransportProtocol.Tcp, 80));

        var r2 = lab.Add(DeviceKind.Router, 520, 160);
        r2.Name = "R2";
        var srv = lab.Add(DeviceKind.Server, 660, 160);
        srv.Name = "SRV1";
        srv.Network = new() { IPv4 = "10.20.1.10", Prefix4 = 24, Gateway4 = "10.20.1.1" };
        srv.Server.WebHome = new WebPage("App", "Stateful test");

        lab.Connect(pc, r1).At(r1.Id).Network = new() { IPv4 = "10.10.1.1", Prefix4 = 24 };
        var c1 = lab.Connect(r1, fw1);
        c1.At(r1.Id).Network = new() { IPv4 = "10.0.1.1", Prefix4 = 30 };
        c1.At(fw1.Id).Network = new() { IPv4 = "10.0.1.2", Prefix4 = 30 };
        var c2 = lab.Connect(fw1, r2);
        c2.At(fw1.Id).Network = new() { IPv4 = "10.0.2.1", Prefix4 = 30 };
        c2.At(r2.Id).Network = new() { IPv4 = "10.0.2.2", Prefix4 = 30 };

        var c3 = lab.Connect(r1, fw2);
        c3.At(r1.Id).Network = new() { IPv4 = "10.0.3.1", Prefix4 = 30 };
        c3.At(fw2.Id).Network = new() { IPv4 = "10.0.3.2", Prefix4 = 30 };
        var c4 = lab.Connect(fw2, r2);
        c4.At(fw2.Id).Network = new() { IPv4 = "10.0.4.1", Prefix4 = 30 };
        c4.At(r2.Id).Network = new() { IPv4 = "10.0.4.2", Prefix4 = 30 };
        lab.Connect(r2, srv).At(r2.Id).Network = new() { IPv4 = "10.20.1.1", Prefix4 = 24 };

        // Outbound goes through FW1; return goes through FW2 (asymmetric!).
        r1.Routes.Add(new("10.20.1.0/24", "10.0.1.2"));
        fw1.Routes.Add(new("10.20.1.0/24", "10.0.2.2"));
        fw1.Routes.Add(new("10.10.1.0/24", "10.0.1.1"));
        fw2.Routes.Add(new("10.20.1.0/24", "10.0.4.2"));
        fw2.Routes.Add(new("10.10.1.0/24", "10.0.3.1"));
        r2.Routes.Add(new("10.10.1.0/24", "10.0.4.1"));

        var transport = new TransportEngine(lab);
        var asym = transport.ConnectTcp(pc, "10.20.1.10", 80);
        T(!asym.Success && asym.Outcome == TransportOutcome.TimedOut && asym.Message.Contains("FW2 blocked"), asym.Message);

        // Fix return path on R2 to route back symmetrically through FW1 -> succeeds!
        r2.Routes.Clear();
        r2.Routes.Add(new("10.10.1.0/24", "10.0.2.1"));
        var sym = transport.ConnectTcp(pc, "10.20.1.10", 80);
        T(sym.Success && sym.Outcome == TransportOutcome.Established, sym.Message);
    }

    public static void UnmappedTcpUdpPortsDoNotMatchIcmpRulesAndOutcomesAreDeterministic()
    {
        // Unmapped TCP/UDP ports map to null (never Traffic.Icmp); well-known simulated ports still map.
        Eq<Traffic?>(null, TransportEngine.TrafficFor(TransportProtocol.Tcp, 443));
        Eq<Traffic?>(null, TransportEngine.TrafficFor(TransportProtocol.Tcp, 8080));
        Eq<Traffic?>(null, TransportEngine.TrafficFor(TransportProtocol.Udp, 5000));
        Eq<Traffic?>(Traffic.Http, TransportEngine.TrafficFor(TransportProtocol.Tcp, 80));
        Eq<Traffic?>(Traffic.Dns, TransportEngine.TrafficFor(TransportProtocol.Udp, 53));

        var (lab, pc, fw, srv) = BuildRoutedFirewallLab();
        var net = new NetworkEngine(lab);
        var transport = new TransportEngine(lab);

        // Legacy ICMP-only allow rule must permit ICMP, yet MUST block unmapped TCP/UDP ports (TimedOut).
        fw.Rules.Add(new FirewallRule("*", "*", Traffic.Icmp, true));
        var icmp = net.Send(pc, "10.20.1.10", Traffic.Icmp);
        T(icmp.Success, $"Legacy ICMP rule should permit ping: {icmp.Message}");

        var tcp443First = transport.ConnectTcp(pc, "10.20.1.10", 443);
        var tcp443Second = transport.ConnectTcp(pc, "10.20.1.10", 443);
        T(!tcp443First.Success && tcp443First.Outcome == TransportOutcome.TimedOut, $"TCP/443 must not match ICMP-only rule: {tcp443First.Message}");
        Eq(TcpState.TimedOut, tcp443First.FinalState);
        T(!tcp443First.Message.Contains("Icmp", StringComparison.OrdinalIgnoreCase), $"Unmapped TCP/443 error should not label traffic as Icmp: {tcp443First.Message}");
        Eq(tcp443First.Outcome, tcp443Second.Outcome);
        Eq(tcp443First.SourcePort, tcp443Second.SourcePort);
        Eq(tcp443First.Segments.Count, tcp443Second.Segments.Count);

        var udp5000First = transport.SendUdp(pc, "10.20.1.10", 5000);
        var udp5000Second = transport.SendUdp(pc, "10.20.1.10", 5000);
        T(!udp5000First.Success && udp5000First.Outcome == TransportOutcome.TimedOut, $"UDP/5000 must not match ICMP-only rule: {udp5000First.Message}");
        Eq(TcpState.Stateless, udp5000First.FinalState);
        T(!udp5000First.Message.Contains("Icmp", StringComparison.OrdinalIgnoreCase), $"Unmapped UDP/5000 error should not label traffic as Icmp: {udp5000First.Message}");
        Eq(udp5000First.Outcome, udp5000Second.Outcome);
        Eq(udp5000First.SourcePort, udp5000Second.SourcePort);

        // With an explicit allow-all rule, closed ports are deterministically Refused (not TimedOut).
        fw.Rules.Clear();
        fw.Rules.Add(new FirewallRule("*", "*", null, true));

        var tcpRefused1 = transport.ConnectTcp(pc, "10.20.1.10", 443);
        var tcpRefused2 = transport.ConnectTcp(pc, "10.20.1.10", 443);
        Eq(TransportOutcome.Refused, tcpRefused1.Outcome);
        Eq(TcpState.Refused, tcpRefused1.FinalState);
        Eq(tcpRefused1.Outcome, tcpRefused2.Outcome);
        Eq(tcpRefused1.SourcePort, tcpRefused2.SourcePort);
        Eq(string.Join("|", tcpRefused1.Segments.Select(s => s.Flags)), string.Join("|", tcpRefused2.Segments.Select(s => s.Flags)));
        T(tcpRefused1.Segments.Any(s => s.Flags == "RST, ACK"), "Expected RST, ACK on refused TCP/443.");

        var udpRefused1 = transport.SendUdp(pc, "10.20.1.10", 5000);
        var udpRefused2 = transport.SendUdp(pc, "10.20.1.10", 5000);
        Eq(TransportOutcome.Refused, udpRefused1.Outcome);
        Eq(TcpState.Stateless, udpRefused1.FinalState);
        Eq(udpRefused1.Outcome, udpRefused2.Outcome);
        Eq(udpRefused1.SourcePort, udpRefused2.SourcePort);
        Eq(string.Join("|", udpRefused1.Segments.Select(s => s.Flags)), string.Join("|", udpRefused2.Segments.Select(s => s.Flags)));
        T(udpRefused1.Segments.Any(s => s.Flags == "ICMP Port Unreachable"), "Expected ICMP Port Unreachable on refused UDP/5000.");

        // One-way forward allow on closed TCP/443 blocks the RST, ACK on the return path -> deterministic TimedOut.
        fw.Rules.Clear();
        fw.Rules.Add(new FirewallRule("10.10.1.0/24", "10.20.1.10/32", null, true, TransportProtocol.Tcp, 443));
        var rstLost1 = transport.ConnectTcp(pc, "10.20.1.10", 443);
        var rstLost2 = transport.ConnectTcp(pc, "10.20.1.10", 443);
        Eq(TransportOutcome.TimedOut, rstLost1.Outcome);
        Eq(rstLost1.Outcome, rstLost2.Outcome);
        Eq(rstLost1.SourcePort, rstLost2.SourcePort);
        T(rstLost1.Segments.Any(s => s.Flags == "RST, ACK"), "Server should generate RST, ACK before return path drops it.");

        // Offline server -> deterministic TimedOut.
        fw.Rules.Clear();
        fw.Rules.Add(new FirewallRule("*", "*", null, true));
        srv.Online = false;
        var offline1 = transport.ConnectTcp(pc, "10.20.1.10", 80);
        var offline2 = transport.ConnectTcp(pc, "10.20.1.10", 80);
        Eq(TransportOutcome.TimedOut, offline1.Outcome);
        Eq(offline1.Outcome, offline2.Outcome);
        Eq(offline1.SourcePort, offline2.SourcePort);

        // Grouped Console Help from #212 keeps TRANSPORT & OSI commands readable and within width limit.
        T(LabShell.Help.Contains("TRANSPORT & OSI", StringComparison.Ordinal), "Missing TRANSPORT & OSI help heading.");
        T(LabShell.Help.Contains("netstat [-ano]", StringComparison.Ordinal), "Missing netstat in Console Help.");
        T(LabShell.Help.Contains("tnc <IP|device> -port", StringComparison.Ordinal), "Missing tnc in Console Help.");
        T(LabShell.Help.Contains("osi <IP|device>", StringComparison.Ordinal), "Missing osi in Console Help.");
    }

    public static void RouterAclDestinationPortAndFirewallPersistenceValidation()
    {
        // Router extended ACL `eq <port>` matches destination port ONLY (IOS semantics):
        // an inbound ACL on the server-facing interface with `permit tcp any any eq 80` must NOT match return SYN,ACK (src=80, dst=ephemeral).
        var lab = new LabState { Name = "ACL Direction Lab" };
        var pc = lab.Add(DeviceKind.Computer, 60, 100);
        pc.Name = "PC1";
        pc.Network = new() { IPv4 = "10.10.1.10", Prefix4 = 24, Gateway4 = "10.10.1.1" };
        var r1 = lab.Add(DeviceKind.Router, 220, 100);
        r1.Name = "R1";
        var srv = lab.Add(DeviceKind.Server, 380, 100);
        srv.Name = "SRV1";
        srv.Network = new() { IPv4 = "10.20.1.10", Prefix4 = 24, Gateway4 = "10.20.1.1" };
        srv.Server.WebHome = new WebPage("App", "ACL test");

        lab.Connect(pc, r1).At(r1.Id).Network = new() { IPv4 = "10.10.1.1", Prefix4 = 24 };
        lab.Connect(r1, srv).At(r1.Id).Network = new() { IPv4 = "10.20.1.1", Prefix4 = 24 };

        var cli = new RouterConsole(lab, r1);
        cli.Execute("enable");
        cli.Execute("configure terminal");
        cli.Execute("ip access-list extended SRV_IN");
        cli.Execute("permit tcp any any eq 80");
        cli.Execute("exit");
        cli.Execute("interface Gi0/1");
        cli.Execute("ip access-group SRV_IN in");
        cli.Execute("end");

        var transport = new TransportEngine(lab);
        var blockedReturn = transport.ConnectTcp(pc, "10.20.1.10", 80, learnArp: true);
        T(!blockedReturn.Success && blockedReturn.Outcome == TransportOutcome.TimedOut && blockedReturn.Message.Contains("SRV_IN"),
            $"Return traffic with src=80, dst=ephemeral must NOT match `eq 80`: {blockedReturn.Message}");

        // Permitting return TCP without destination port restriction allows the handshake to complete.
        cli.Execute("configure terminal");
        cli.Execute("ip access-list extended SRV_IN");
        cli.Execute("permit tcp host 10.20.1.10 10.10.1.0 0.0.0.255");
        cli.Execute("end");
        var ok = transport.ConnectTcp(pc, "10.20.1.10", 80, learnArp: true);
        T(ok.Success && ok.Outcome == TransportOutcome.Established, $"Expected TCP/80 to succeed once return TCP is permitted: {ok.Message}");

        // Persistence must reject FirewallRule with Port but null Transport, and malformed TransportProtocol enum strings.
        var (fwLab, _, fw, _) = BuildRoutedFirewallLab();
        fw.Rules.Add(new FirewallRule("*", "*", null, true, TransportProtocol.Tcp, 80));
        var validJson = Persistence.Encode(fwLab);
        Persistence.Decode(validJson);

        fw.Rules[0] = new FirewallRule("*", "*", null, true, null, 80);
        bool portWithoutTransportRejected = false;
        try { Persistence.Decode(Persistence.Encode(fwLab)); }
        catch (InvalidDataException) { portWithoutTransportRejected = true; }
        T(portWithoutTransportRejected, "Expected Persistence.Decode to reject FirewallRule with Port but no Transport.");

        foreach (var badProto in new[] { "\"Transport\": \"Tcp, Udp\"", "\"Transport\": \"7\"", "\"Transport\": \"sctp\"" })
        {
            var mutated = validJson.Replace("\"Transport\": \"Tcp\"", badProto, StringComparison.Ordinal);
            bool badEnumRejected = false;
            try { Persistence.Decode(mutated); }
            catch (Exception ex) when (ex is System.Text.Json.JsonException or InvalidDataException) { badEnumRejected = true; }
            T(badEnumRejected, $"Expected Persistence.Decode to reject malformed {badProto}.");
        }
    }
}
