namespace Eits.Core;

/// <summary>
/// Guided 1.1 practice lab: diagnose and repair Layer 4 (TCP/UDP) and Layer 7 (service listener) faults
/// using netstat, tnc, osi, router extended ACLs, and a stateful firewall. Offline only.
/// </summary>
public static class TransportOsiLab
{
    public const string Id = "transport-osi-01";
    public const string ClientIp = "10.77.50.10";
    public const string ServerIp = "10.77.70.10";
    const string ClientNet = "10.77.50.0/24";
    const string ServerHost = ServerIp + "/32";

    public const string Brief = $"""
        TRANSPORT & OSI 01  //  Timed out vs. refused
        PC01 ({ClientIp}/24) reaches SRV01 ({ServerIp}/24) through RTR01 and stateful firewall FW01.
        1. From PC01, run:
           tnc {ServerIp} -port 53 -udp   (the DNS listener replies; this is not a DNS lookup)
           tnc {ServerIp} -port 80        (times out because RTR01's LAN_IN ACL blocks it)
           osi {ServerIp} tcp 80          (inspect the diagnostic; it does not send an HTTP request)
        2. On RTR01, update extended access list LAN_IN to permit TCP/80 (www) and TCP/25 (smtp) from {ClientNet} to host {ServerIp}.
        3. From PC01, rerun the TCP/80 probe (established), then run tnc {ServerIp} -port 25 (refused because Mail is off).
        4. On SRV01, run netstat -ano to check which services are listening. Enable the lab Mail service so TCP/25 listens, then probe again from PC01.
        5. Keep TCP/443 and ICMP blocked (do not use permit ip any any). Click Grade to verify.
        """;

    public static LabState Create(bool solved = false)
    {
        var lab = new LabState { Name = "Transport and OSI troubleshooting", Exercise = Id };
        var pc = lab.Add(DeviceKind.Computer, 60, 160);
        var router = lab.Add(DeviceKind.Router, 260, 160);
        var fw = lab.Add(DeviceKind.Firewall, 460, 160);
        var srv = lab.Add(DeviceKind.Server, 660, 160);

        pc.Network = new() { IPv4 = ClientIp, Prefix4 = 24, Gateway4 = "10.77.50.1", Dns = ServerIp };
        srv.Network = new() { IPv4 = ServerIp, Prefix4 = 24, Gateway4 = "10.77.70.1" };

        var l1 = lab.Connect(pc, router);
        l1.At(router.Id).Network = new() { IPv4 = "10.77.50.1", Prefix4 = 24, AclIn = "LAN_IN" };

        var l2 = lab.Connect(router, fw);
        l2.At(router.Id).Network = new() { IPv4 = "10.77.60.1", Prefix4 = 30 };
        l2.At(fw.Id).Network = new() { IPv4 = "10.77.60.2", Prefix4 = 30 };

        var l3 = lab.Connect(fw, srv);
        l3.At(fw.Id).Network = new() { IPv4 = "10.77.70.1", Prefix4 = 24 };

        router.Routes.Add(new("10.77.70.0/24", "10.77.60.2"));
        fw.Routes.Add(new("10.77.50.0/24", "10.77.60.1"));

        // Stateful firewall: outbound rules automatically allow established return traffic.
        fw.StatefulFirewall = true;
        fw.Rules.Add(new(ClientNet, ServerHost, null, true, TransportProtocol.Udp, 53));
        fw.Rules.Add(new(ClientNet, ServerHost, null, true, TransportProtocol.Tcp, 80));
        fw.Rules.Add(new(ClientNet, ServerHost, null, true, TransportProtocol.Tcp, 25));

        var acl = new AccessList
        {
            Name = "LAN_IN",
            Entries = [new AclEntry(10, true, ClientNet, ServerHost, TransportProtocol.Udp, 53)]
        };
        if (solved)
        {
            acl.Entries.Add(new AclEntry(20, true, ClientNet, ServerHost, TransportProtocol.Tcp, 80));
            acl.Entries.Add(new AclEntry(30, true, ClientNet, ServerHost, TransportProtocol.Tcp, 25));
        }
        router.AccessLists = [acl];

        var svc = new WindowsServices(lab);
        svc.DnsEnable(srv);
        svc.DnsAdd(srv, "intranet.corp.test", ServerIp);
        new WebSimulation(lab).Configure(srv, new("Corp Intranet", "Transport and OSI practice portal."));
        srv.Server.Mail = new MailRole { Domain = "corp.test", Enabled = solved };

        lab.Events.Clear();
        return lab;
    }

    public static IReadOnlyList<GradeItem> Grade(LabState lab)
    {
        var pc = lab.Find("PC01");
        var router = lab.Find("RTR01");
        var fw = lab.Find("FW01");
        var srv = lab.Find("SRV01");
        var transport = new TransportEngine(lab);
        var net = new NetworkEngine(lab);

        bool ViaPath(IReadOnlyList<PacketStep> steps) =>
            router is { Kind: DeviceKind.Router, Online: true }
            && fw is { Kind: DeviceKind.Firewall, Online: true }
            && srv is { Kind: DeviceKind.Server, Online: true }
            && steps.Any(s => s.Stage == PacketStage.Forward && s.DeviceId == router.Id)
            && steps.Any(s => s.Stage == PacketStage.Forward && s.DeviceId == fw.Id);

        bool dnsOk = pc is { Kind: DeviceKind.Computer, Online: true }
            && transport.SendUdp(pc, ServerIp, 53) is { Success: true, Outcome: TransportOutcome.Delivered } u
            && u.ResponderId == srv?.Id && ViaPath(u.Steps);

        bool httpOk = pc is { Kind: DeviceKind.Computer, Online: true }
            && transport.ConnectTcp(pc, ServerIp, 80) is { Success: true, Outcome: TransportOutcome.Established } h
            && h.ResponderId == srv?.Id && ViaPath(h.Steps);

        bool smtpOk = pc is { Kind: DeviceKind.Computer, Online: true }
            && transport.ConnectTcp(pc, ServerIp, 25) is { Success: true, Outcome: TransportOutcome.Established } m
            && m.ResponderId == srv?.Id && ViaPath(m.Steps);

        bool leastPriv = pc is { Kind: DeviceKind.Computer, Online: true }
            && transport.ConnectTcp(pc, ServerIp, 443) is { Success: false, Outcome: TransportOutcome.TimedOut }
            && !net.Send(pc, ServerIp, Traffic.Icmp).Success;

        return
        [
            new("UDP/53 DNS reaches SRV01 through RTR01 and stateful FW01", dnsOk),
            new("TCP/80 HTTP completes 3-way handshake through RTR01 and FW01", httpOk),
            new("TCP/25 SMTP listens on SRV01 and completes 3-way handshake", smtpOk),
            new("Least privilege: TCP/443 and ICMP remain blocked", leastPriv)
        ];
    }
}
