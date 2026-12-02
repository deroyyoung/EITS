namespace Eits.Core;

/// <summary>One ticket with alternating, fresh starter configurations. All traffic stays in the lab.</summary>
public static class DnsOutage
{
    public const string First="dns-outage-01a", Alternate="dns-outage-01b";
    public const string Portal="portal.example.test", PortalIp="10.44.20.10";
    const string ClientCidr="10.44.10.10/32", PortalCidr=PortalIp+"/32";
    public const string Brief=$"""
        INCIDENT INC-1058  //  Portal unavailable by name
        Staff workstation PC01 cannot open {Portal}, but the same portal opens at {PortalIp}.
        The approved DNS service and portal both run on SRV01 at {PortalIp}. Restore name
        resolution and named web access without breaking direct web access or opening unrelated traffic.
        Use Grade to verify your repair.

        Start another DNS variant from the Practice Lab when you are ready to try the same ticket again.
        """;

    public static string Next(string current)=>current==First?Alternate:First;
    public static bool IsVariant(string id)=>id is First or Alternate;

    public static LabState Create(string id,bool solved=false)
    {
        if(!IsVariant(id))throw new ArgumentException("Unknown DNS outage variant.",nameof(id));
        var lab=new LabState{Name="Portal DNS outage",Exercise=id};
        var client=lab.Add(DeviceKind.Computer,65,160);
        var fw=lab.Add(DeviceKind.Firewall,310,160);
        var server=lab.Add(DeviceKind.Server,560,160);
        client.Network=new(){IPv4="10.44.10.10",Gateway4="10.44.10.1",
            Dns=!solved&&id==First?"10.44.20.99":PortalIp};
        server.Network=new(){IPv4=PortalIp,Gateway4="10.44.20.1"};
        lab.Connect(client,fw).At(fw.Id).Network.IPv4=client.Network.Gateway4;
        lab.Connect(fw,server).At(fw.Id).Network.IPv4=server.Network.Gateway4;
        foreach(var traffic in new[]{Traffic.Http,Traffic.Dns})
        {
            if(!solved&&id==Alternate&&traffic==Traffic.Dns)continue;
            fw.Rules.Add(new(ClientCidr,PortalCidr,traffic,true));
            fw.Rules.Add(new(PortalCidr,ClientCidr,traffic,true));
        }
        var windows=new WindowsServices(lab);
        windows.DnsEnable(server); windows.DnsAdd(server,Portal,PortalIp);
        new WebSimulation(lab).Configure(server,new("Staff portal","Internal staff resources."));
        lab.Events.Clear();
        return lab;
    }

    public static IReadOnlyList<GradeItem> Grade(LabState lab)
    {
        var client=lab.Find("PC01"); var server=lab.Find("SRV01"); var fw=lab.Find("FW01");
        var web=new WebSimulation(lab); var network=new NetworkEngine(lab);
        bool UsesExpectedPath(PacketResult? packet)=>server is {Kind:DeviceKind.Server,Online:true}
            && fw is {Kind:DeviceKind.Firewall,Online:true} && packet is {Success:true}
            && packet.ResponderId==server.Id
            && packet.Steps.Any(s=>s.Stage==PacketStage.Forward&&s.DeviceId==fw.Id);
        bool Open(string address)=>client is {Kind:DeviceKind.Computer,Online:true}
            && web.Open(client,address) is {Outcome:WebOutcome.Ok,Packet:{ } packet} && UsesExpectedPath(packet);
        bool Resolve()
        {
            if(client is not {Kind:DeviceKind.Computer,Online:true} || client.Network.Dns!=PortalIp
                || !UsesExpectedPath(network.Send(client,PortalIp,Traffic.Dns)))return false;
            try {return new WindowsServices(lab).Resolve(client,Portal).Any(r=>r.Address==PortalIp);}
            catch(InvalidOperationException){return false;}
        }
        bool Isolated()=>client is {Kind:DeviceKind.Computer,Online:true} && fw is {Kind:DeviceKind.Firewall,Online:true}
            && network.Send(client,PortalIp,Traffic.Icmp).Steps.LastOrDefault() is {Stage:PacketStage.Failed} blocked
            && blocked.DeviceId==fw.Id && blocked.Description.StartsWith(fw.Name+" blocked Icmp",StringComparison.Ordinal);
        return [
            new("PC01 can still open the portal directly by IP",Open(PortalIp)),
            new("PC01 resolves the portal using the approved DNS service",Resolve()),
            new("PC01 can open the portal by name",Open(Portal)),
            new("FW01 still blocks unneeded ICMP traffic to the portal",Isolated())
        ];
    }
}
