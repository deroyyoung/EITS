namespace Eits.Core;

public record GradeItem(string Label,bool Pass);
public static class Exercises
{
    public const string Office = "office-01";
    public const string Routing = "routing-01";
    public const string ClientConnectivity = "connectivity-01";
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
            5. Link SalesDrive to Sales, key DriveMap, value S. Verify with gpresult.
            6. Create Sales share. Allow SalesStaff Read on both the Share and NTFS ACLs.
            7. From PC01, net use \\SRV01\Sales and run Grade.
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
            4. From PC01, ping 10.77.20.10 and 2001:db8:20::10. Read the packet path, then grade.
            """,
        ClientConnectivity => $"""
            CONNECTIVITY 01  //  Restore IP addressing and DNS
            PC01, SRV01 and PRN01 are on the same switch. PRN01 uses {ClientServiceIp}/24.
            1. Select PC01. Inspect its configuration with ipconfig /all, then use ipconfig /renew.
            2. Ping {ClientServiceIp}. If that works, use nslookup {ClientServiceName} to test DNS separately.
            3. SRV01 hosts DHCP and DNS at {ClientServerIp}. Check the DNS address advertised by DHCP.
               Keep the pool {ClientPoolStart}–{ClientPoolEnd} /24. This LAN has no default gateway.
               In the Console, use dhcp scope <start> <end> <prefix> - <dns> on SRV01, or use Server tools.
            4. Renew PC01 again, retest the name, and click Grade for separate lease, IP and DNS checks.
            """,
        _ => "Free build. Load a practice lab from the toolbar to get objectives and automated grading."
    };
    public static LabState Create(string id,bool solved=false) => id switch
    {
        Office=>OfficeLab(solved), Routing=>RoutingLab(solved), ClientConnectivity=>ClientConnectivityLab(solved), _=>new LabState()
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

    public static IReadOnlyList<GradeItem> Grade(LabState l)
    {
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
            new("SalesDrive policy applies from Sales",pc is not null && Check(()=>svc.AppliedPolicies(pc).Any(p=>p is {Name:"SalesDrive",Ou:"Sales",Key:"DriveMap",Value:"S"}))),
            new("SalesStaff has effective read access to Sales",pc is not null&&srv is not null&&srv.Server.Shares.Any(sh=>sh.Name=="Sales"&&sh.ShareAcl.Any(a=>a is {Principal:"SalesStaff",Right:Access.Read,Allow:true})&&sh.NtfsAcl.Any(a=>a is {Principal:"SalesStaff",Right:Access.Read,Allow:true}))&&Check(()=>svc.AccessShare(pc,srv,"Sales",Access.Read,record:false)))
        ];
    }
}
