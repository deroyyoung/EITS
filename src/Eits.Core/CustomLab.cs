using System.Text.Json.Serialization;

namespace Eits.Core;

// New kinds are appended: the desktop Lab Builder maps its goal-type list to this enum by index.
/// <summary>Lab Builder goal kinds. Append only: files store the name, and an older EITS refuses a name it doesn't know.
/// <see cref="OspfAdjacency"/>, <see cref="ReachIPv4AfterReload"/> and <see cref="OspfPassiveToward"/> are read-only checks
/// specified in docs/developer/capstone-goal-checks.md.</summary>
public enum GoalKind { ReachIPv4, ReachIPv6, DomainMembership, ResolveName, OspfAdjacency, ReachIPv4AfterReload, OspfPassiveToward }

/// <summary>Lab Builder authoring steps, in the order the stepper shows them.</summary>
public enum LabBuilderStep { Brief, Goals, Hints, Review }
/// <summary>A Lab Builder goal. <see cref="Name"/> is the DNS name for <see cref="GoalKind.ResolveName"/> and null for every other kind;
/// it is left out of the file when null, so labs without a DNS goal save exactly as before.</summary>
public sealed record LabGoal(GoalKind Kind, Guid Source, Guid Target,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Name = null);
public sealed record CustomLab(string Title, string Ticket, List<LabGoal> Goals, List<string> Hints);

public static class LabBuilder
{
    public const int MaxGoals=12, MaxHints=5;
    public static bool Valid(CustomLab? c) => c is null ||
        TextOk(c.Title,96,false) && TextOk(c.Ticket,2000,true) && c.Goals is { Count:>0 and <=MaxGoals } &&
        c.Goals.All(g=>g is not null && Enum.IsDefined(g.Kind) && g.Source!=Guid.Empty && g.Target!=Guid.Empty && g.Source!=g.Target && NameOk(g)) &&
        NoDuplicateGoals(c.Goals) && c.Hints is {Count:<=MaxHints} && c.Hints.All(h=>TextOk(h,240,false));
    public const int MaxDnsName=253;
    // DNS lookups match names without case (OrdinalIgnoreCase), so two goals that differ only by name case are one check.
    static bool NoDuplicateGoals(List<LabGoal> goals) => goals.GroupBy(g=>(g.Kind,g.Source,g.Target))
        .All(same=>same.Select(g=>g.Name??"").Distinct(StringComparer.OrdinalIgnoreCase).Count()==same.Count());
    static bool NameOk(LabGoal g) => g.Kind==GoalKind.ResolveName
        ? g.Name is { Length: > 0 and <= MaxDnsName } name && name.All(c=>!char.IsControl(c)&&!char.IsWhiteSpace(c)) && Uri.CheckHostName(name)==UriHostNameType.Dns
        : g.Name is null;
    static bool TextOk(string? text,int max,bool multiline) =>
        !string.IsNullOrWhiteSpace(text) && text.Length<=max &&
        text.All(c=>!char.IsControl(c)||multiline && c is '\r' or '\n' or '\t');

    public static void Check(LabState lab,CustomLab c)
    {
        if(c is null || !Valid(c))throw new InvalidOperationException("Enter a title, ticket and at least one distinct, valid goal. Shorten any long hints.");
        foreach(var g in c.Goals)
        {
            var a=lab.Devices.FirstOrDefault(d=>d.Id==g.Source);
            var b=lab.Devices.FirstOrDefault(d=>d.Id==g.Target);
            if(a is null || b is null || a.Kind==DeviceKind.Switch || b.Kind==DeviceKind.Switch ||
                g.Kind==GoalKind.DomainMembership && (a.Kind is not (DeviceKind.Computer or DeviceKind.Server) || b.Kind!=DeviceKind.Server) ||
                g.Kind==GoalKind.ResolveName && a.Kind is not (DeviceKind.Computer or DeviceKind.Server) ||
                g.Kind==GoalKind.OspfAdjacency && (a.Kind!=DeviceKind.Router || b.Kind!=DeviceKind.Router) ||
                g.Kind==GoalKind.OspfPassiveToward && (a.Kind!=DeviceKind.Router || b.Kind is not (DeviceKind.Computer or DeviceKind.Server)))
                throw new InvalidOperationException("Select compatible devices that are still in the topology.");
        }
    }
    public static void Apply(LabState lab, CustomLab c)
    {
        Check(lab,c);
        lab.CustomExercise=c with { Goals=[..c.Goals], Hints=[..c.Hints] };
        lab.Touch();
    }

    public static LabState LearnerCopy(LabState lab,CustomLab c,bool guided)
    {
        Check(lab,c);
        if(Grade(lab,c).All(g=>g.Pass))
            throw new InvalidOperationException("All goals already pass. Introduce a fault in the starter topology, then export it.");
        // No author/solution snapshot, ticket queue, or event history is part of the export.
        var clean=new LabState { Name=c.Title, Devices=lab.Devices, Links=lab.Links,
            CustomExercise=c with { Goals=[..c.Goals], Hints=guided?[..c.Hints]:[] } };
        return Persistence.Decode(Persistence.Encode(clean));
    }
    public static string Describe(LabState lab,LabGoal goal)
    {
        string Name(Guid id)=>lab.Devices.FirstOrDefault(d=>d.Id==id)?.Name??"(missing device)";
        return goal.Kind switch {
            GoalKind.ReachIPv4=>$"{Name(goal.Source)} reaches {Name(goal.Target)} over IPv4",
            GoalKind.ReachIPv6=>$"{Name(goal.Source)} reaches {Name(goal.Target)} over IPv6",
            GoalKind.ResolveName=>$"{Name(goal.Source)} resolves {goal.Name} to {Name(goal.Target)}",
            GoalKind.OspfAdjacency=>$"{Name(goal.Source)} has a FULL OSPF neighbor {Name(goal.Target)}",
            GoalKind.ReachIPv4AfterReload=>$"{Name(goal.Source)} reaches {Name(goal.Target)} over IPv4 after saved configs reload",
            GoalKind.OspfPassiveToward=>$"{Name(goal.Source)} keeps OSPF passive toward {Name(goal.Target)}",
            _=>$"{Name(goal.Source)} is joined to the domain on {Name(goal.Target)}"
        };
    }
    /// <summary>The same lines as <see cref="Grade"/>, run on a copy so a VRRP election stays inside the preview.
    /// The copy starts with the open lab's remembered masters, so a no-preempt master still wins, and the open lab's
    /// <see cref="LabState.VrrpMasters"/> is left as it was.</summary>
    public static IReadOnlyList<GradeItem> Preview(LabState lab,CustomLab draft)
    {
        ArgumentNullException.ThrowIfNull(lab);
        ArgumentNullException.ThrowIfNull(draft);
        var copy=Persistence.Decode(Persistence.Encode(lab));
        foreach(var (key,masters) in lab.VrrpMasters)
            copy.VrrpMasters[key]=[..masters];
        return Grade(copy,draft);
    }
    public static IReadOnlyList<GradeItem> Grade(LabState lab,CustomLab c)
    {
        var net=new NetworkEngine(lab);
        return c.Goals.Select(g=>{
            var a=lab.Devices.FirstOrDefault(d=>d.Id==g.Source);
            var b=lab.Devices.FirstOrDefault(d=>d.Id==g.Target);
            bool pass=false;
            if(g.Kind==GoalKind.ResolveName)
                pass=a is not null && b is not null && Resolves(lab,net,a,g.Name!,b);
            else if(g.Kind==GoalKind.OspfPassiveToward)
                pass=a is not null && b is not null && PassiveToward(lab,net,a,b);
            else if(g.Kind==GoalKind.ReachIPv4AfterReload)
                pass=a is not null && b is not null && ReachesAfterReload(lab,a.Id,b.Id);
            else if(a is not null && b is not null && a.Online && b.Online)
            {
                if(g.Kind==GoalKind.OspfAdjacency)
                    pass=Adjacent(lab,a,b);
                else if(g.Kind==GoalKind.DomainMembership)
                    pass=b.Server.Directory is {} domain && a.Domain.Equals(domain.Name,StringComparison.OrdinalIgnoreCase) &&
                        domain.Computers.Any(d=>d.Id==a.Id);
                else
                    pass=Reaches(net,a,b,g.Kind==GoalKind.ReachIPv6);
            }
            return new GradeItem(Describe(lab,g),pass);
        }).ToArray();
    }
    static bool Reaches(NetworkEngine net,Device a,Device b,bool ipv6) =>
        net.Interfaces(b).Select(i=>i.Address.Ip(ipv6)).Where(ip=>IpMath.Parse(ip,out _)).
            Any(ip=>net.Send(a,ip) is {Success:true} reply && reply.ResponderId==b.Id);

    /// <summary>The source router has a FULL OSPF neighbor whose router is the target. The simulator lists only FULL
    /// adjacencies (see <see cref="Ospf"/>), and a neighbor on another router doesn't count.</summary>
    static bool Adjacent(LabState lab,Device source,Device target) =>
        source.Kind==DeviceKind.Router && target.Kind==DeviceKind.Router &&
        new Ospf(lab).For(source).Neighbors.Any(n=>n.Remote.Router.Id==target.Id);

    /// <summary>The source router runs OSPF, and every OSPF interface on a subnet holding one of the target host's IPv4
    /// addresses is passive (and there is at least one). The host need not be online: this reads the router's design.</summary>
    static bool PassiveToward(LabState lab,NetworkEngine net,Device router,Device host)
    {
        if(router.Kind!=DeviceKind.Router || !router.Online || host.Kind is not (DeviceKind.Computer or DeviceKind.Server))return false;
        var status=new Ospf(lab).For(router);
        if(!status.Configured)return false;
        var addresses=net.Adapters(host).Select(i=>IpMath.Parse(i.Address.IPv4,out var ip)?ip:null)
            .OfType<System.Net.IPAddress>().Where(ip=>ip.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork).ToArray();
        var toward=status.Interfaces.Where(i=>addresses.Any(ip=>IpMath.Cidr(i.Network,out var n,out var bits)&&IpMath.Matches(ip,n,bits))).ToArray();
        return toward.Length>0 && toward.All(i=>i.Passive);
    }

    /// <summary>On a copy of the lab, every device with a saved startup-config reloads it, then the IPv4 reachability check
    /// runs. A device that was never saved keeps its running state. The open lab is never changed.</summary>
    static bool ReachesAfterReload(LabState lab,Guid source,Guid target)
    {
        var copy=Persistence.Decode(Persistence.Encode(lab));
        // A device that is off doesn't reboot, so it keeps its state. A reload the simulator refuses (for example a saved
        // hostname now used by another device) means the saved configs don't come back as one working network: TODO, not an
        // error. Anything else is a bug and still surfaces.
        foreach(var d in copy.Devices.Where(d=>d.StartupConfig is not null&&d.Online).ToArray())
            try{new StartupConfiguration(copy,d).Reload();}
            catch(StartupReloadRefusedException){return false;}
        var a=copy.Devices.FirstOrDefault(d=>d.Id==source);
        var b=copy.Devices.FirstOrDefault(d=>d.Id==target);
        return a is not null && b is not null && a.Online && b.Online && Reaches(new NetworkEngine(copy),a,b,false);
    }

    /// <summary>True when the client's simulated DNS lookup returns at least one record for the name and every record points at
    /// an address configured on the target (any adapter, including down ports). The target need not be online: a DNS answer
    /// does not involve it. Lookup failures (no DNS server, unreachable server, no record) are a TODO, never an exception.</summary>
    static bool Resolves(LabState lab,NetworkEngine net,Device client,string name,Device target)
    {
        if(client.Kind is not (DeviceKind.Computer or DeviceKind.Server) || !client.Online)return false;
        DnsRecord[] records;
        try{records=new WindowsServices(lab).Resolve(client,name);}
        catch(InvalidOperationException){return false;}
        var owned=net.Adapters(target).SelectMany(i=>new[]{i.Address.IPv4,i.Address.IPv6})
            .Select(text=>IpMath.Parse(text,out var ip)?ip:null).OfType<System.Net.IPAddress>().ToHashSet();
        return records.Length>0 && records.All(r=>IpMath.Parse(r.Address,out var ip) && owned.Contains(ip));
    }

    /// <summary>Authoring steps in wizard order. <see cref="StepReady"/> does not grade and does not change the lab.</summary>
    public static readonly LabBuilderStep[] Steps = [LabBuilderStep.Brief, LabBuilderStep.Goals, LabBuilderStep.Hints, LabBuilderStep.Review];

    public static string StepTitle(LabBuilderStep step) => step switch
    {
        LabBuilderStep.Brief => "Brief",
        LabBuilderStep.Goals => "Goals",
        LabBuilderStep.Hints => "Hints",
        LabBuilderStep.Review => "Review",
        _ => throw new ArgumentOutOfRangeException(nameof(step)),
    };

    // Asks Valid about a title, ticket or hint list only. Never graded, saved or shown.
    static readonly LabGoal StepProbe = new(GoalKind.ReachIPv4,
        Guid.Parse("11111111-1111-1111-1111-111111111111"),
        Guid.Parse("22222222-2222-2222-2222-222222222222"));

    /// <summary>Whether this step's own fields would be accepted. Goals must name devices still in the topology.
    /// Passing here is not a grade: a ready goal can still be TODO.</summary>
    public static bool StepReady(LabBuilderStep step, LabState lab, string? title, string? ticket, IReadOnlyList<LabGoal>? goals, IReadOnlyList<string>? hints)
    {
        ArgumentNullException.ThrowIfNull(lab);
        title ??= "";
        ticket ??= "";
        goals ??= [];
        hints ??= [];
        return step switch
        {
            LabBuilderStep.Brief => Valid(new(title, ticket, [StepProbe], [])),
            LabBuilderStep.Goals => GoalsReady(lab, goals),
            LabBuilderStep.Hints => Valid(new("Title", "Ticket", [StepProbe], hints.ToList())),
            LabBuilderStep.Review => ReviewReady(lab, title, ticket, goals, hints),
            _ => false,
        };
    }

    /// <summary>The message Next shows when <see cref="StepReady"/> is false, or null when the step can advance.</summary>
    public static string? StepProblem(LabBuilderStep step, LabState lab, string? title, string? ticket, IReadOnlyList<LabGoal>? goals, IReadOnlyList<string>? hints)
    {
        if (StepReady(step, lab, title, ticket, goals, hints)) return null;
        return step switch
        {
            LabBuilderStep.Brief => "Enter a learner title and a help-desk ticket.",
            LabBuilderStep.Goals => "Add at least one distinct goal that uses devices still in the topology.",
            LabBuilderStep.Hints => "Enter up to five hints, one per line. Keep each hint on one line and under 240 characters.",
            _ => "Enter a title, ticket and at least one distinct, valid goal. Shorten any long hints.",
        };
    }

    static bool GoalsReady(LabState lab, IReadOnlyList<LabGoal> goals)
    {
        if (goals.Count is 0 or > MaxGoals) return false;
        try
        {
            Check(lab, new("Goal", "Validate this option.", goals.ToList(), []));
            return true;
        }
        catch (InvalidOperationException) { return false; }
    }

    static bool ReviewReady(LabState lab, string title, string ticket, IReadOnlyList<LabGoal> goals, IReadOnlyList<string> hints)
    {
        try
        {
            Check(lab, new(title, ticket, goals.ToList(), hints.ToList()));
            return true;
        }
        catch (InvalidOperationException) { return false; }
    }
}
