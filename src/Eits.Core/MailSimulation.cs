namespace Eits.Core;

public sealed record LabMessage(string From,string Subject,string Body)
{
    public const int MaxSubject=80, MaxBody=512;
    internal bool Valid(string domain) => From is not null && From.EndsWith("@"+domain,StringComparison.OrdinalIgnoreCase) &&
        MailRole.ValidUser(From[..^(domain.Length+1)]) && ValidContent(Subject,Body);
    internal static bool ValidContent(string? subject,string? body) =>
        !string.IsNullOrWhiteSpace(subject) && subject.Length<=MaxSubject && !subject.Any(char.IsControl) &&
        !string.IsNullOrWhiteSpace(body) && body.Length<=MaxBody;
}
public sealed class LabMailbox
{
    public Guid PcId { get; init; }
    public string User { get; init; } = "";
    public List<LabMessage> Inbox { get; init; } = [];
}
public sealed class MailRole
{
    public const int MaxMailboxes=32, MaxInbox=20;
    public string Domain { get; init; } = "";
    public bool Enabled { get; set; }
    public List<LabMailbox> Mailboxes { get; init; } = [];
    internal static bool ValidDomain(string? domain) => domain is {Length:>=6 and <=63} &&
        domain.EndsWith(".test",StringComparison.OrdinalIgnoreCase) &&
        domain.Split('.').All(label=>label.Length>0 && char.IsAsciiLetterOrDigit(label[0]) &&
            char.IsAsciiLetterOrDigit(label[^1]) && label.All(c=>char.IsAsciiLetterOrDigit(c)||c=='-'));
    internal static bool ValidUser(string? user) => user is {Length:>=1 and <=32} &&
        user.All(c=>char.IsAsciiLetterOrDigit(c)||c is '-' or '_');
    internal bool Valid() => ValidDomain(Domain) && Mailboxes is {Count:<=MaxMailboxes}
        && Mailboxes.All(b=>b is not null && b.PcId!=Guid.Empty && ValidUser(b.User) && b.Inbox is {Count:<=MaxInbox}
            && b.Inbox.All(m=>m is not null && m.Valid(Domain)))
        && Mailboxes.Select(b=>b.PcId).Distinct().Count()==Mailboxes.Count
        && Mailboxes.Select(b=>b.User).Distinct(StringComparer.OrdinalIgnoreCase).Count()==Mailboxes.Count;
    internal string Address(LabMailbox box) => box.User+"@"+Domain;
}
public sealed record MailInbox(string Address,IReadOnlyList<LabMessage> Messages);

/// <summary>Lab-only SMTP submission and POP3-style inbox reads. Never connects to a real mail service.</summary>
public sealed class MailSimulation(LabState lab)
{
    static void Need(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
    static bool Eq(string a,string b)=>a.Equals(b,StringComparison.OrdinalIgnoreCase);

    public void Configure(Device server,string domain,bool enabled)
    {
        Need(server.Kind==DeviceKind.Server && server.Online && lab.Devices.Contains(server),"Select an online lab server.");
        Need(MailRole.ValidDomain(domain),"Use a lab mail domain ending in .test (for example, corp.test).");
        var role=server.Server.Mail;
        Need(role is null || Eq(role.Domain,domain),"The mail domain is fixed once configured for this server.");
        role??=new(){Domain=domain.ToLowerInvariant()};
        role.Enabled=enabled;
        server.Server.Mail=role;
        lab.Log(server.Name,enabled?"Started simulated mail.":"Stopped simulated mail.");
    }
    public void AddMailbox(Device server,Device pc,string user)
    {
        Need(server.Kind==DeviceKind.Server && server.Online && lab.Devices.Contains(server),"Select an online lab server.");
        Need(pc.Kind==DeviceKind.Computer && lab.Devices.Contains(pc),"Select a PC in this lab.");
        Need(MailRole.ValidUser(user),"Use 1–32 letters, digits, hyphens or underscores for the mailbox name.");
        var role=server.Server.Mail??throw new InvalidOperationException("Configure the mail role first.");
        Need(role.Mailboxes.Count<MailRole.MaxMailboxes,"This server has reached its mailbox limit.");
        Need(role.Mailboxes.All(b=>b.PcId!=pc.Id && !Eq(b.User,user)),"This PC or mailbox name already has a mailbox on this server.");
        role.Mailboxes.Add(new(){PcId=pc.Id,User=user.ToLowerInvariant()});
        lab.Log(server.Name,$"Assigned a lab mailbox to {pc.Name}.");
    }
    (MailRole Role,LabMailbox Box) Connect(Device pc,string host,Traffic protocol)
    {
        Need(pc.Kind==DeviceKind.Computer && pc.Online && lab.Devices.Contains(pc),"Use mail on an online lab PC.");
        host=host.Trim();
        string[] addresses;
        if(IpMath.Parse(host,out var literal))addresses=[literal.ToString()];
        else
        {
            Need(host.Length<=253 && Uri.CheckHostName(host)==UriHostNameType.Dns,
                "Enter the mail server's IP address or lab DNS name.");
            try
            {
                addresses=new WindowsServices(lab).Resolve(pc,host)
                    .Select(r=>IpMath.Parse(r.Address,out var ip)?ip.ToString():null).OfType<string>()
                    .Distinct(StringComparer.Ordinal).Take(16).ToArray();
            }
            catch(InvalidOperationException ex){throw new InvalidOperationException("DNS: "+ex.Message,ex);}
            Need(addresses.Length>0,"DNS: no usable lab record for the mail server.");
        }
        var engine=new NetworkEngine(lab);
        string? failure=null;bool reached=false, roleOn=false;
        foreach(var address in addresses)
        {
            var p=engine.Send(pc,address,protocol);
            if(!p.Success){failure=p.Message;continue;}
            reached=true;
            var server=p.ResponderId is Guid id?lab.Get(id):null;
            if(server is not {Kind:DeviceKind.Server,Server.Mail: {Enabled:true} role})continue;
            roleOn=true;
            var box=role.Mailboxes.FirstOrDefault(b=>b.PcId==pc.Id);
            if(box is not null)return (role,box);
        }
        throw new InvalidOperationException(roleOn?"No mailbox is assigned to this PC on the reached mail server.":
            reached?"The simulated mail service is not running at this address.":$"{protocol} network: {failure}");
    }
    public string Send(Device pc,string host,string to,string subject,string body)
    {
        Need(LabMessage.ValidContent(subject,body),"Enter a subject (up to 80 characters) and message text (up to 512).");
        var (role,sender)=Connect(pc,host,Traffic.Smtp);
        var recipient=role.Mailboxes.FirstOrDefault(b=>Eq(role.Address(b),to.Trim()))
            ??throw new InvalidOperationException("Unknown recipient on this lab mail server. Mail does not relay outside the lab.");
        if(recipient.Inbox.Count>=MailRole.MaxInbox)recipient.Inbox.RemoveAt(0);
        recipient.Inbox.Add(new(role.Address(sender),subject,body));
        lab.Log(pc.Name,"Delivered a simulated email.");
        return role.Address(recipient);
    }
    public MailInbox Read(Device pc,string host)
    {
        var (role,box)=Connect(pc,host,Traffic.Pop3);
        return new(role.Address(box),box.Inbox.AsEnumerable().Reverse().ToArray());
    }
}
