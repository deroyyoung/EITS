namespace Eits.Core;

public enum GoalKind { ReachIPv4, ReachIPv6, DomainMembership }
public sealed record LabGoal(GoalKind Kind, Guid Source, Guid Target);
public sealed record CustomLab(string Title, string Ticket, List<LabGoal> Goals, List<string> Hints);

public static class LabBuilder
{
    public const int MaxGoals=12, MaxHints=5;
    public static bool Valid(CustomLab? c) => c is null ||
        TextOk(c.Title,96,false) && TextOk(c.Ticket,2000,true) && c.Goals is { Count:>0 and <=MaxGoals } &&
        c.Goals.All(g=>g is not null && Enum.IsDefined(g.Kind) && g.Source!=Guid.Empty && g.Target!=Guid.Empty && g.Source!=g.Target) &&
        c.Goals.Distinct().Count()==c.Goals.Count && c.Hints is {Count:<=MaxHints} && c.Hints.All(h=>TextOk(h,240,false));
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
                g.Kind==GoalKind.DomainMembership && (a.Kind is not (DeviceKind.Computer or DeviceKind.Server) || b.Kind!=DeviceKind.Server))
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
            _=>$"{Name(goal.Source)} is joined to the domain on {Name(goal.Target)}"
        };
    }
    public static IReadOnlyList<GradeItem> Grade(LabState lab,CustomLab c)
    {
        var net=new NetworkEngine(lab);
        return c.Goals.Select(g=>{
            var a=lab.Devices.FirstOrDefault(d=>d.Id==g.Source);
            var b=lab.Devices.FirstOrDefault(d=>d.Id==g.Target);
            bool pass=false;
            if(a is not null && b is not null && a.Online && b.Online)
            {
                if(g.Kind==GoalKind.DomainMembership)
                    pass=b.Server.Directory is {} domain && a.Domain.Equals(domain.Name,StringComparison.OrdinalIgnoreCase) &&
                        domain.Computers.Any(d=>d.Id==a.Id);
                else
                {
                    bool ipv6=g.Kind==GoalKind.ReachIPv6;
                    pass=net.Interfaces(b).Select(i=>i.Address.Ip(ipv6)).Where(ip=>IpMath.Parse(ip,out _)).
                         Any(ip=>net.Send(a,ip) is {Success:true} reply && reply.ResponderId==b.Id);
                }
            }
            return new GradeItem(Describe(lab,g),pass);
        }).ToArray();
    }
}
