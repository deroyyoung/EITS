namespace Eits.Core;

/// <summary>The smallest graded lab. It teaches the basic loop: add a device, cable it, configure it, run a command, Grade.</summary>
public static class FirstStepsLab
{
    public const string Id = "first-steps-01";
    public const string Pc1Ip = "10.77.1.10";
    public const string Pc2Ip = "10.77.1.20";
    public const int Prefix = 24;
    public const string Brief = """
        FIRST STEPS 01  //  Connect two PCs and ping
        Welcome! PC01 and the switch SW01 are already on the canvas and cabled together. PC01 has the address 10.77.1.10 with prefix 24.
        Your job is to add a second PC to the same network and prove the two can talk.
        1. Add a computer. In the DEVICES rail on the left, click Computer. It appears on the canvas as PC02.
        2. Cable it to the switch. Click Connect cable, click PC02, then click SW01. Click Connect cable again to turn cable mode off.
        3. Give it an address. Click PC02, open the Configure tab on the right, set IPv4 address to 10.77.1.20 and IPv4 prefix or mask to 24, leave the gateway blank, and click Apply device configuration.
        4. Test it. Click PC01, open the Console tab, type this command and click Run:
        `ping 10.77.1.20`
        Expected:
        ``PASS  PC02 replied from 10.77.1.20.``
        5. Click Grade at the top right. All four objectives should say PASS.
        Stuck? Select a device and read the Configure tab, or open Help → Tutorials > "First steps: add a PC and ping it". Nothing here can harm anything. Help → Start Here, or Start Here on the Devices rail, reopens this lab and asks first if you have unsaved work.
        Next: try the Routing lab.
        """;

    public static LabState Create(bool solved=false)
    {
        var lab=new LabState{Name="First Steps",Exercise=Id};
        var pc=lab.Add(DeviceKind.Computer,75,142);
        var sw=lab.Add(DeviceKind.Switch,300,142);
        lab.Connect(pc,sw);
        pc.Network.IPv4=Pc1Ip;pc.Network.Prefix4=Prefix;
        if(solved)
        {
            var second=lab.Add(DeviceKind.Computer,525,142);
            lab.Connect(second,sw);
            second.Network.IPv4=Pc2Ip;second.Network.Prefix4=Prefix;
            var packet=new NetworkEngine(lab).Send(pc,Pc2Ip,learnArp:true);
            lab.Log(pc.Name,packet.ToString());
        }
        return lab;
    }

    public static IReadOnlyList<GradeItem> Grade(LabState lab)
    {
        var sw=lab.Find("SW01");var first=lab.Find("PC01");var second=lab.Find("PC02");
        static bool Pc(Device? d)=>d is {Kind:DeviceKind.Computer,Online:true};
        bool Cabled(Device? d)=>Pc(d)&&sw is {Kind:DeviceKind.Switch,Online:true}&&
            lab.Links.Any(l=>l.Has(d!.Id)&&l.Has(sw.Id)&&l.Enabled&&l.PortA.Enabled&&l.PortB.Enabled);
        bool Addressed=second is not null&&second.Network is {IPv4:Pc2Ip,Prefix4:Prefix};
        bool Reaches=Pc(first)&&Pc(second)&&Addressed&&first!.Network.IPv4==Pc1Ip&&
            new NetworkEngine(lab).Send(first,Pc2Ip) is {Success:true} p&&p.ResponderId==second!.Id;
        // A ping typed in the Console or sent from Packet trace is logged under the source's name.
        // Only a successful reply from PC02's address counts; a PASS to another host must not complete the lab.
        // Match the whole "replied from <address>." suffix so 10.77.1.200 (or .201...) is not read as 10.77.1.20.
        bool Pinged=first is not null&&lab.Events.Any(e=>e.Source==first.Name&&
            e.Message.StartsWith("PASS",StringComparison.Ordinal)&&
            e.Message.Contains($"replied from {Pc2Ip}.",StringComparison.Ordinal));
        return [
            new("A second computer, PC02, is on the canvas",Pc(second)),
            new("PC02 is cabled to the switch SW01",Cabled(second)&&Cabled(first)),
            new($"PC02 has the address {Pc2Ip} with prefix {Prefix}",Addressed),
            new("PC01 can ping PC02 (run ping in the Console, then Grade)",Reaches&&Pinged)
        ];
    }
}
