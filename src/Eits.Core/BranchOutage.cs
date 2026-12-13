namespace Eits.Core;

/// <summary>A fictional service incident that uses only existing simulated features.</summary>
public static class BranchOutage
{
    public const string Id="branch-outage-01", Portal="support.corp.test", PortalIp="10.66.20.10";
    const string Users="10.66.10.0/24", PortalCidr=PortalIp+"/32", Gateway="10.66.10.1";
    const string Start="10.66.10.100", End="10.66.10.119";
    public const string Brief="""
        INCIDENT INC-1042  //  Branch switch cutover
        Priority: P2 • 08:12 Monday • Sales is unable to open the internal support portal.
        PC01 (Sales) is on the replaced access switch SW01. PC02 (Operations) still works on SW02.
        PC03 is a guest workstation. Do not give it access to the corporate portal.

        CHANGE RECORD CHG-204
        Staff VLAN 10 and guest VLAN 30 must cross the SW01–SW02 trunk.
        Staff DHCP is on SRV01, VLAN 10. The approved pool is 10.66.10.100–119 /24 with gateway 10.66.10.1.
        The approved DNS server and portal (support.corp.test) are both on SRV02 at 10.66.20.10.
        Existing edge permissions and static routes should stay in place.

        INVESTIGATE
        Compare PC01 and working PC02. Capture evidence before changing anything. On PC01, try:
        `ipconfig /all`
        `ipconfig /renew`
        When PC01 gets a lease, compare access to the portal by IP and by name. Use the router CLI route display or packet trace if you need to verify the path.
        Retest PC02 and prove that PC03 still cannot reach the portal. Use Grade to verify recovery.
        Handoff: record impact, two root causes, what you changed, and the before/after checks. Save a separate copy of the repaired lab.
        """;

    public static LabState Create(bool solved)
    {
        var lab=new LabState{Name="Branch outage after switch cutover",Exercise=Id};
        var sales=lab.Add(DeviceKind.Computer,38,90);
        var operations=lab.Add(DeviceKind.Computer,235,335);
        var guest=lab.Add(DeviceKind.Computer,38,280);
        var access=lab.Add(DeviceKind.Switch,212,175);
        var distribution=lab.Add(DeviceKind.Switch,402,175);
        var router=lab.Add(DeviceKind.Router,577,82);
        var firewall=lab.Add(DeviceKind.Firewall,742,175);
        var dhcp=lab.Add(DeviceKind.Server,410,338);
        var hq=lab.Add(DeviceKind.Server,909,175);
        void Access(Device host,Device sw,int vlan)=>lab.Connect(host,sw).At(sw.Id).AccessVlan=vlan;
        Access(sales,access,10);Access(guest,access,30);
        Access(operations,distribution,10);Access(dhcp,distribution,10);
        var trunk=lab.Connect(access,distribution);
        trunk.At(access.Id).TaggedVlans=solved?[10,30]:[30];
        trunk.At(distribution.Id).TaggedVlans=[10,30];

        var userPort=lab.Connect(distribution,router);
        userPort.At(distribution.Id).AccessVlan=10;userPort.At(router.Id).Network.IPv4=Gateway;
        var guestPort=lab.Connect(distribution,firewall);
        guestPort.At(distribution.Id).AccessVlan=30;guestPort.At(firewall.Id).Network.IPv4="10.66.30.1";
        var transit=lab.Connect(router,firewall);
        transit.At(router.Id).Network=new(){IPv4="172.20.10.1",Prefix4=30};
        transit.At(firewall.Id).Network=new(){IPv4="172.20.10.2",Prefix4=30};
        lab.Connect(firewall,hq).At(firewall.Id).Network.IPv4="10.66.20.1";
        router.Routes.Add(new("10.66.20.0/24","172.20.10.2"));
        firewall.Routes.Add(new(Users,"172.20.10.1"));
        foreach(var protocol in new[]{Traffic.Dns,Traffic.Http})
        {
            firewall.Rules.Add(new(Users,PortalCidr,protocol,true));
            firewall.Rules.Add(new(PortalCidr,Users,protocol,true));
        }

        operations.Network=new(){IPv4="10.66.10.15",Gateway4=Gateway,Dns=PortalIp};
        dhcp.Network=new(){IPv4="10.66.10.5",Gateway4=Gateway};
        guest.Network=new(){IPv4="10.66.30.21",Gateway4="10.66.30.1"};
        hq.Network=new(){IPv4=PortalIp,Gateway4="10.66.20.1"};
        var svc=new WindowsServices(lab);
        svc.SetScope(dhcp,Start,End,24,Gateway,solved?PortalIp:"10.66.20.99");
        svc.DnsEnable(hq);svc.DnsAdd(hq,Portal,PortalIp);
        new WebSimulation(lab).Configure(hq,new("Branch support","Service desk is open."));
        if(solved)svc.Renew(sales);
        return lab;
    }

    public static IReadOnlyList<GradeItem> Grade(LabState lab)
    {
        var sales=lab.Find("PC01");var ops=lab.Find("PC02");var guest=lab.Find("PC03");
        var sw1=lab.Find("SW01");var sw2=lab.Find("SW02");
        var dhcp=lab.Find("SRV01");var hq=lab.Find("SRV02");var fw=lab.Find("FW01");
        var net=new NetworkEngine(lab);var web=new WebSimulation(lab);
        var trunk=sw1 is not null&&sw2 is not null?lab.Links.FirstOrDefault(l=>l.Has(sw1.Id)&&l.Has(sw2.Id)):null;
        bool Tagged(Port port)=>port.TaggedVlans.Contains(10)&&port.TaggedVlans.Contains(30);
        bool WorkingPath(WebResult r)=>hq is {Kind:DeviceKind.Server} && fw is {Kind:DeviceKind.Firewall} &&
            r is {Outcome:WebOutcome.Ok,Packet:{ } packet}&&packet.ResponderId==hq.Id &&
            packet.Steps.Any(s=>s.Stage==PacketStage.Forward&&s.DeviceId==fw.Id);
        bool GuestBlocked()=>guest is {Kind:DeviceKind.Computer} && fw is {Kind:DeviceKind.Firewall,Online:true} &&
            net.Send(guest,PortalIp,Traffic.Http).Steps.LastOrDefault() is {Stage:PacketStage.Failed} blocked &&
            blocked.DeviceId==fw.Id && blocked.Description.StartsWith(fw.Name+" blocked Http",StringComparison.Ordinal);
        bool HasLease()=>sales is {Kind:DeviceKind.Computer,Online:true} &&
            dhcp is {Kind:DeviceKind.Server,Online:true,Server.Scope:{Start:Start,End:End,Prefix:24,Gateway:Gateway} scope} &&
            scope.Leases.TryGetValue(sales.Id,out var lease)&&lease==sales.Network.IPv4 &&
            sales.Network.Prefix4==24&&sales.Network.Gateway4==Gateway&&
            IpMath.Parse(lease,out var ip)&&ip.GetAddressBytes() is [10,66,10,>=100 and <=119] &&
            WorkingPath(web.Open(sales,PortalIp));
        bool CanResolve()=>sales is {Kind:DeviceKind.Computer,Online:true}&&sales.Network.Dns==PortalIp&&
            dhcp?.Server.Scope?.Dns==PortalIp&&hq is not null&&net.Send(sales,PortalIp,Traffic.Dns).ResponderId==hq.Id &&
            ResolvePortal();
        bool ResolvePortal()
        {
            try{return new WindowsServices(lab).Resolve(sales!,Portal).Any(r=>r.Address==PortalIp);}
            catch(InvalidOperationException){return false;}
        }
        return [
            new("Operations: PC02 still reaches the named portal through FW01",ops is {Kind:DeviceKind.Computer}&&WorkingPath(web.Open(ops,Portal))),
            new("Guest isolation: FW01 still denies PC03 web access to SRV02",GuestBlocked()),
            new("Switching: both trunk ends carry staff and guest VLANs",sw1 is {Kind:DeviceKind.Switch,Online:true}&&
                sw2 is {Kind:DeviceKind.Switch,Online:true}&&trunk is {Enabled:true,PortA.Enabled:true,PortB.Enabled:true}&&Tagged(trunk.PortA)&&Tagged(trunk.PortB)),
            new("DHCP and routing: PC01 has a valid lease and reaches SRV02 by IP",HasLease()),
            new("DNS: approved scope and active PC01 lease resolve "+Portal,CanResolve()),
            new("Recovery: PC01 opens the named portal through FW01",sales is {Kind:DeviceKind.Computer}&&WorkingPath(web.Open(sales,Portal)))
        ];
    }
}
