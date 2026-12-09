using System.Text.Json.Serialization;

namespace Eits.Core;

// New kinds are appended: the desktop Lab Builder maps its goal-type list to this enum by index.
public enum GoalKind { ReachIPv4, ReachIPv6, DomainMembership, ResolveName }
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
                g.Kind==GoalKind.ResolveName && a.Kind is not (DeviceKind.Computer or DeviceKind.Server))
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
            if(g.Kind==GoalKind.ResolveName)
                pass=a is not null && b is not null && Resolves(lab,net,a,g.Name!,b);
            else if(a is not null && b is not null && a.Online && b.Online)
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
}
