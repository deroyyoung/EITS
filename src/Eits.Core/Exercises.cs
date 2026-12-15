namespace Eits.Core;

public record GradeItem(string Label,bool Pass);
public static class Exercises
{
    /// <summary>The lab that opens on a first run (new users). Change only this line to change that lab.</summary>
    public const string StartupLab = FirstStepsLab.Id;
    /// <summary>The practice lab suggested after First Steps.</summary>
    public const string NextAfterFirstSteps = Routing;

    /// <summary>
    /// Sales onboarding accepts either the original key/value policy (DriveMap = S)
    /// or a Drive Policy / Group Policy Management mapping of S: on the same policy and OU.
    /// </summary>
    public static bool SalesDriveObjective(Policy policy) =>
        policy.Name.Equals("SalesDrive",StringComparison.OrdinalIgnoreCase) &&
        policy.Ou.Equals("Sales",StringComparison.OrdinalIgnoreCase) &&
        (policy.Key.Equals("DriveMap",StringComparison.OrdinalIgnoreCase) && policy.Value.Equals("S",StringComparison.OrdinalIgnoreCase) ||
         policy.Key.Equals("MappedDrive",StringComparison.OrdinalIgnoreCase) &&
         MappedDrive.TryParse(policy.Value,out var drive) && drive.Letter=='S');
    /// <summary>First run opens StartupLab; later launches open a blank lab. First Steps is not reopened automatically.</summary>
    public static LabState OpenAtLaunch(bool firstRun)=>firstRun?Create(StartupLab):new LabState();
    public const string Office = "office-01";
    public const string Routing = "routing-01";
    public const string ClientConnectivity = "connectivity-01";
    public const string ServiceDesk = "services-01";
    public const string ServiceDeskServerIp = "10.77.42.10";
    public const string ServiceDeskHost = "helpdesk.corp.test";
    public const string ServiceDeskMailSubject = "Lab check-in";
    const string ServiceDeskClients = "10.77.41.0/24";
    const string ServiceDeskServer = ServiceDeskServerIp+"/32";
    const string ClientServerIp = "10.77.30.10";
    const string ClientServiceIp = "10.77.30.20";
    const string ClientServiceName = "print.corp.test";
    const string ClientPoolStart = "10.77.30.100";
    const string ClientPoolEnd = "10.77.30.119";
    public static string Brief(string id) => id switch {
        Office => """
            OFFICE 01  //  Onboard a Sales employee
            Select SRV01 and use the Server tools or Console. Select PC01 for client actions.
            1. Promote SRV01 to a domain controller for corp.test. Its IPv4 is 10.77.10.10.
            2. Create Sales OU, user sales1 in Sales, and SalesStaff group. Add sales1 to it.
            3. Create DHCP scope 10.77.10.100–10.77.10.119 /24, no gateway, DNS 10.77.10.10.
            4. Renew PC01's lease, join corp.test, and sign in as sales1.
            5. Link SalesDrive to Sales, key DriveMap, value S. Verify on PC01 with:
            `gpresult /r`
            6. Create Sales share. Allow SalesStaff Read on both the Share and NTFS ACLs.
            7. From PC01, map the share, then click Grade:
            `net use \\SRV01\Sales`
            Use any made-up lab password of at least six characters.
            """,
        Routing => """
            ROUTING 01  //  Repair the branch link
            PC01 is Staff (10.77.10.10 /24; 2001:db8:10::10 /64).
            SRV01 is Servers (10.77.20.10 /24; 2001:db8:20::10 /64).
            RTR01 has one interface in each subnet, using .1 and ::1.
            1. Restore the disabled cable between RTR01 and SW02.
            2. Set PC01's IPv4 gateway to 10.77.10.1 and its IPv6 gateway to 2001:db8:10::1.
            3. Set SRV01's IPv4 gateway to 10.77.20.1 and its IPv6 gateway to 2001:db8:20::1.
            4. From PC01, run both pings, then read the packet path and grade:
            `ping 10.77.20.10`
            `ping 2001:db8:20::10`
            """,
        ClientConnectivity => $"""
            CONNECTIVITY 01  //  Restore IP addressing and DNS
            PC01, SRV01 and PRN01 are on the same switch. PRN01 uses {ClientServiceIp}/24.
            1. Select PC01. Inspect its configuration, then renew its lease:
            `ipconfig /all`
            `ipconfig /renew`
            2. Ping the printer. If that works, test DNS separately:
            `ping {ClientServiceIp}`
            `nslookup {ClientServiceName}`
            3. SRV01 hosts DHCP and DNS at {ClientServerIp}. Check the DNS address advertised by DHCP.
               Keep the pool {ClientPoolStart}–{ClientPoolEnd} /24. This LAN has no default gateway.
               In the Console, use `dhcp scope <start> <end> <prefix> - <dns>` on SRV01, or use Server tools.
            4. Renew PC01 again, retest the name, and click Grade for separate lease, IP and DNS checks.
            """,
        ServiceDesk => $"""
            SERVICES 01  //  Bring a help desk online
            PC01 (Alice) and PC02 (Bob) are on one side of FW01. SRV01 hosts lab DNS and mail at {ServiceDeskServerIp} on the other. Addresses, routes and both mailboxes are already configured.
            1. From PC01's Terminal, run this. If it fails, look at FW01's rules for Dns.
            `nslookup {ServiceDeskHost}`
            2. On SRV01, publish an HTTP home page. From PC01's Web Browser, open http://{ServiceDeskHost}/. If DNS works but the page fails, check Http separately.
            3. In PC01's Email app, use {ServiceDeskHost} as the mail server. Send bob@corp.test a message titled {ServiceDeskMailSubject}. If delivery fails, check Smtp.
            4. On PC02, use the same mail server and Refresh inbox. If sending worked but the inbox won't refresh, check Pop3.
            5. Click Grade. Ping from the clients to SRV01 should still be blocked by FW01.

            Firewall hint: rules are stateless. For each needed protocol, allow {ServiceDeskClients} → {ServiceDeskServer} and the reverse. Do not add an allow-all rule.
            """,
        BranchOutage.Id => BranchOutage.Brief,
        DnsOutage.First or DnsOutage.Alternate => DnsOutage.Brief,
        SalesDriveLab.Id => SalesDriveLab.Brief,
        FirstStepsLab.Id => FirstStepsLab.Brief,
        TransportOsiLab.Id => TransportOsiLab.Brief,
        _ => "Free build. Load a practice lab from the toolbar to get objectives and automated grading."
    };
    public static LabState Create(string id,bool solved=false) => id switch
    {
        Office=>OfficeLab(solved), Routing=>RoutingLab(solved), ClientConnectivity=>ClientConnectivityLab(solved), ServiceDesk=>ServiceDeskLab(solved), BranchOutage.Id=>BranchOutage.Create(solved), SalesDriveLab.Id=>SalesDriveLab.Create(solved), FirstStepsLab.Id=>FirstStepsLab.Create(solved), TransportOsiLab.Id=>TransportOsiLab.Create(solved), DnsOutage.First or DnsOutage.Alternate=>DnsOutage.Create(id,solved), _=>new LabState()
    };
    static LabState OfficeLab(bool solved)
    {
        var l = new LabState { Name = solved ? "Sales office walkthrough" : "Sales onboarding", Exercise=Office };
        var pc=l.Add(DeviceKind.Computer,75,142); var sw=l.Add(DeviceKind.Switch,300,220); var srv=l.Add(DeviceKind.Server,535,143);
        l.Connect(pc,sw); l.Connect(srv,sw); srv.Network.IPv4="10.77.10.10";
        if (!solved) return l;
        var service = new WindowsServices(l);
        service.CreateDomain(srv,"corp.test"); service.AddOu(srv,"Sales");
        service.AddUser(srv,"sales1","Sales","Demo-Sales-1"); service.AddGroup(srv,"SalesStaff"); service.AddMember(srv,"SalesStaff","sales1");
        service.SetPolicy(srv,"SalesDrive","Sales","DriveMap","S");
        service.Share(srv,"Sales"); service.SetAcl(srv,"Sales",false,"SalesStaff",Access.Read,true); service.SetAcl(srv,"Sales",true,"SalesStaff",Access.Read,true);
        service.SetScope(srv,"10.77.10.100","10.77.10.119",24,"","10.77.10.10");
        service.Renew(pc); service.Join(pc,"corp.test"); service.SignIn(pc,"sales1","Demo-Sales-1");
        return l;
    }
    static LabState RoutingLab(bool solved)
    {
        var l = new LabState { Name="Branch routing",Exercise=Routing };
        var pc=l.Add(DeviceKind.Computer,45,245); var left=l.Add(DeviceKind.Switch,225,245); var r=l.Add(DeviceKind.Router,415,112);
        var right=l.Add(DeviceKind.Switch,605,245); var srv=l.Add(DeviceKind.Server,785,245);
        l.Connect(pc,left).At(left.Id).AccessVlan=10; l.Connect(right,srv).At(right.Id).AccessVlan=20;
        var uplink=l.Connect(left,r); var downlink=l.Connect(r,right); downlink.Enabled=solved;
        uplink.At(left.Id).AccessVlan=10; downlink.At(right.Id).AccessVlan=20;
        uplink.At(r.Id).Network=new() {IPv4="10.77.10.1",IPv6="2001:db8:10::1"};
        downlink.At(r.Id).Network=new() {IPv4="10.77.20.1",IPv6="2001:db8:20::1"};
        pc.Network=new(){IPv4="10.77.10.10",IPv6="2001:db8:10::10",Gateway4=solved?"10.77.10.1":"",Gateway6=solved?"2001:db8:10::1":""};
        srv.Network=new(){IPv4="10.77.20.10",IPv6="2001:db8:20::10",Gateway4=solved?"10.77.20.1":"",Gateway6=solved?"2001:db8:20::1":""};
        return l;
    }
    static LabState ClientConnectivityLab(bool solved)
    {
        var lab = new LabState { Name = "DNS and DHCP troubleshooting", Exercise = ClientConnectivity };
        var client = lab.Add(DeviceKind.Computer,75,143);
        var sw = lab.Add(DeviceKind.Switch,290,215);
        var server = lab.Add(DeviceKind.Server,510,95);
        var printer = lab.Add(DeviceKind.Printer,510,285);
        lab.Connect(client,sw); lab.Connect(server,sw); lab.Connect(printer,sw);
        server.Network.IPv4 = ClientServerIp;
        printer.Network.IPv4 = ClientServiceIp;
        var services = new WindowsServices(lab);
        services.DnsEnable(server);
        services.DnsAdd(server,ClientServiceName,ClientServiceIp);
        services.SetScope(server,ClientPoolStart,ClientPoolEnd,24,"",solved ? ClientServerIp : "10.77.30.11");
        if (solved) services.Renew(client);
        return lab;
    }

    static LabState ServiceDeskLab(bool solved)
    {
        var l=new LabState{Name="Help desk services",Exercise=ServiceDesk};
        var alice=l.Add(DeviceKind.Computer,48,106);
        var bob=l.Add(DeviceKind.Computer,48,262);
        var sw=l.Add(DeviceKind.Switch,225,184);
        var fw=l.Add(DeviceKind.Firewall,405,184);
        var server=l.Add(DeviceKind.Server,590,184);
        l.Connect(alice,sw);l.Connect(bob,sw);
        l.Connect(sw,fw).At(fw.Id).Network.IPv4="10.77.41.1";
        l.Connect(fw,server).At(fw.Id).Network.IPv4="10.77.42.1";
        alice.Network=new(){IPv4="10.77.41.10",Gateway4="10.77.41.1",Dns=ServiceDeskServerIp};
        bob.Network=new(){IPv4="10.77.41.11",Gateway4="10.77.41.1",Dns=ServiceDeskServerIp};
        server.Network=new(){IPv4=ServiceDeskServerIp,Gateway4="10.77.42.1"};
        var windows=new WindowsServices(l);
        windows.DnsEnable(server);windows.DnsAdd(server,ServiceDeskHost,ServiceDeskServerIp);
        var mail=new MailSimulation(l);
        mail.Configure(server,"corp.test",true);
        mail.AddMailbox(server,alice,"alice");mail.AddMailbox(server,bob,"bob");
        if(solved)
        {
            foreach(var protocol in new[]{Traffic.Dns,Traffic.Http,Traffic.Smtp,Traffic.Pop3})
            {
                fw.Rules.Add(new(ServiceDeskClients,ServiceDeskServer,protocol,true));
                fw.Rules.Add(new(ServiceDeskServer,ServiceDeskClients,protocol,true));
            }
            new WebSimulation(l).Configure(server,new("Help desk","Help desk is online."));
            mail.Send(alice,ServiceDeskHost,"bob@corp.test",ServiceDeskMailSubject,"Lab mail is online.");
        }
        return l;
    }

    static IReadOnlyList<GradeItem> GradeServiceDesk(LabState l)
    {
        var alice=l.Find("PC01");var bob=l.Find("PC02");var server=l.Find("SRV01");var fw=l.Find("FW01");
        var net=new NetworkEngine(l);var dns=new WindowsServices(l);var web=new WebSimulation(l);var mail=new MailSimulation(l);
        bool Check(Func<bool> f){try{return f();}catch(InvalidOperationException){return false;}}
        bool ViaFirewall(PacketResult? packet)=>fw is {Kind:DeviceKind.Firewall,Online:true} &&
            packet is {Success:true} && server is {Kind:DeviceKind.Server,Online:true} && packet.ResponderId==server.Id &&
            packet.Steps.Any(s=>s.Stage==PacketStage.Forward&&s.DeviceId==fw.Id);
        bool CanReach(Device pc,Traffic traffic)=>ViaFirewall(net.Send(pc,ServiceDeskServerIp,traffic));
        bool Resolve(Device pc)=>CanReach(pc,Traffic.Dns) && pc.Network.Dns==ServiceDeskServerIp &&
            Check(()=>dns.Resolve(pc,ServiceDeskHost).Any(r=>r.Address==ServiceDeskServerIp));
        bool BlocksPing(Device pc)=>fw is {Kind:DeviceKind.Firewall,Online:true} &&
            net.Send(pc,ServiceDeskServerIp).Steps.LastOrDefault() is {Stage:PacketStage.Failed} fail &&
            fail.DeviceId==fw.Id && fail.Description.StartsWith(fw.Name+" blocked Icmp",StringComparison.Ordinal);
        bool ReadBob(bool expectMessage) => bob is {Kind:DeviceKind.Computer} && CanReach(bob,Traffic.Pop3) && Resolve(bob) && Check(()=>{
            var inbox=mail.Read(bob,ServiceDeskServerIp);
            return inbox.Address=="bob@corp.test" && (!expectMessage || inbox.Messages.Any(m=>
                m.From=="alice@corp.test"&&m.Subject==ServiceDeskMailSubject));
        });
        return [
            new("DNS: both PCs resolve the help desk through FW01",alice is {Kind:DeviceKind.Computer}&&bob is {Kind:DeviceKind.Computer}&&Resolve(alice)&&Resolve(bob)),
            new("HTTP: PC01 opens SRV01's named home page",alice is {Kind:DeviceKind.Computer} &&
                web.Open(alice,ServiceDeskHost) is {Outcome:WebOutcome.Ok,Packet: { } packet} && ViaFirewall(packet)),
            new("SMTP: PC01 can reach SRV01's running mail role through FW01",alice is {Kind:DeviceKind.Computer} &&
                CanReach(alice,Traffic.Smtp) && server?.Server.Mail is {Enabled:true,Domain:"corp.test"} role &&
                role.Mailboxes.Any(b=>b.PcId==alice.Id&&b.User=="alice") && bob is {Kind:DeviceKind.Computer} &&
                role.Mailboxes.Any(b=>b.PcId==bob.Id&&b.User=="bob")),
            new("POP3: PC02 can refresh Bob's inbox through FW01",ReadBob(false)),
            new("Delivery: Bob received Alice's "+ServiceDeskMailSubject+" message",ReadBob(true)),
            new("Firewall: FW01 blocks client pings to the server",alice is {Kind:DeviceKind.Computer}&&bob is {Kind:DeviceKind.Computer}&&BlocksPing(alice)&&BlocksPing(bob))
        ];
    }

    public static IReadOnlyList<GradeItem> Grade(LabState l)
    {
        if(l.CustomExercise is { } custom)return LabBuilder.Grade(l,custom);
        if(l.Exercise==BranchOutage.Id)return BranchOutage.Grade(l);
        if(DnsOutage.IsVariant(l.Exercise))return DnsOutage.Grade(l);
        if(l.Exercise==SalesDriveLab.Id)return SalesDriveLab.Grade(l);
        if(l.Exercise==FirstStepsLab.Id)return FirstStepsLab.Grade(l);
        if(l.Exercise==TransportOsiLab.Id)return TransportOsiLab.Grade(l);
        if(l.Exercise==ServiceDesk)return GradeServiceDesk(l);
        var pc=l.Find("PC01"); var srv=l.Find("SRV01"); var n=new NetworkEngine(l); var svc=new WindowsServices(l);
        bool Check(Func<bool> f) { try {return f();} catch (InvalidOperationException) {return false;} }
        if (l.Exercise==Routing) return [
            new("Router-to-server-switch cable enabled", l.Find("RTR01") is { } r && l.Find("SW02") is { } sw && l.Links.Any(x=>x.Has(r.Id)&&x.Has(sw.Id)&&x.Enabled&&x.PortA.Enabled&&x.PortB.Enabled)),
            new("PC01 reaches SRV01 over IPv4",pc is not null && srv?.Network.IPv4=="10.77.20.10" && n.Send(pc,"10.77.20.10").Success),
            new("PC01 reaches SRV01 over IPv6",pc is not null && srv?.Network.IPv6=="2001:db8:20::10" && n.Send(pc,"2001:db8:20::10").Success)];
        if (l.Exercise==ClientConnectivity)
        {
            var printer = l.Find("PRN01");
            var clientScope = srv?.Server.Scope;
            return [
                new("DHCP lease: PC01 holds an address from SRV01's expected /24 pool with no default gateway",
                    pc is not null && clientScope is { Start:ClientPoolStart, End:ClientPoolEnd, Prefix:24, Gateway:"" }
                    && pc.Network.Prefix4 == clientScope.Prefix && pc.Network.Gateway4 == ""
                    && clientScope.Leases.TryGetValue(pc.Id,out var lease) && lease == pc.Network.IPv4
                    && IpMath.Parse(lease,out var leaseIp) && leaseIp.GetAddressBytes() is [10,77,30,>=100 and <=119]),
                new("IP reachability: PC01 can ping PRN01 at " + ClientServiceIp,
                    pc is not null && printer is { Kind:DeviceKind.Printer } && printer.Network.IPv4 == ClientServiceIp
                    && n.Send(pc,ClientServiceIp).Success),
                new("DNS: DHCP advertises SRV01 and PC01 resolves " + ClientServiceName + " to " + ClientServiceIp,
                    pc is not null && clientScope?.Dns == ClientServerIp && pc.Network.Dns == ClientServerIp
                    && Check(()=>svc.Resolve(pc,ClientServiceName).Any(r=>r.Address==ClientServiceIp)))
            ];
        }
        if (l.Exercise!=Office) return [];
        var d=srv?.Server.Directory; var scope=srv?.Server.Scope;
        return [
            new("corp.test domain controller and DNS",d?.Name=="corp.test"&&srv?.Server.DnsEnabled==true),
            new("Sales OU, user and group membership",d?.Ous.Contains("Sales")==true && d.Users.Any(u=>u.Name=="sales1"&&u.Ou=="Sales") && d.Groups.Any(g=>g.Name=="SalesStaff"&&g.Users.Contains("sales1"))),
            new("PC01 received the expected DHCP scope",pc is not null && scope is { Start:"10.77.10.100",End:"10.77.10.119",Prefix:24,Dns:"10.77.10.10",Gateway:"" } && pc.Network.IPv4!="" && scope.Leases.GetValueOrDefault(pc.Id)==pc.Network.IPv4 && pc.Network.Dns==scope.Dns),
            new("PC01 joined corp.test and signed in as sales1",pc?.Domain=="corp.test"&&pc.SignedIn=="sales1"&&d?.Computers.Any(c=>c.Id==pc.Id)==true),
            new("SalesDrive policy applies from Sales",pc is not null && Check(()=>svc.AppliedPolicies(pc).Any(SalesDriveObjective))),
            new("SalesStaff has effective read access to Sales",pc is not null&&srv is not null&&srv.Server.Shares.Any(sh=>sh.Name=="Sales"&&sh.ShareAcl.Any(a=>a is {Principal:"SalesStaff",Right:Access.Read,Allow:true})&&sh.NtfsAcl.Any(a=>a is {Principal:"SalesStaff",Right:Access.Read,Allow:true}))&&Check(()=>svc.AccessShare(pc,srv,"Sales",Access.Read,record:false)))
        ];
    }
}
