using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json.Serialization;

namespace Eits.Core;

public sealed class ServerRoles
{
    public DirectoryDomain? Directory { get; set; }
    public bool DnsEnabled { get; set; }
    public List<DnsRecord> Records { get; set; } = [];
    public DhcpScope? Scope { get; set; }
    public List<FileShare> Shares { get; set; } = [];
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WebPage? WebHome { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WebImage? WebImage { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public MailRole? Mail { get; set; }
    internal bool Valid() => Records is not null && Records.All(r => r is not null && r.Name is not null && r.Address is not null)
        && Shares is not null && Shares.All(s => s is not null && s.Name is not null && AclValid(s.ShareAcl) && AclValid(s.NtfsAcl))
        && (Scope is null || Scope.Start is not null && Scope.End is not null && Scope.Gateway is not null && Scope.Dns is not null && Scope.Leases is not null && Scope.Leases.Values.All(v => v is not null))
        && (Directory is null || Directory.Valid()) && (WebHome is null || WebHome.Valid()) && (WebImage is null || WebHome is not null && WebImage.Valid()) && (Mail is null || Mail.Valid());
    static bool AclValid(List<Ace>? a) => a is not null && a.All(x => x is not null && x.Principal is not null);
}
public record DnsRecord(string Name, string Address);
public sealed class DhcpScope
{
    public string Start { get; set; } = "";
    public string End { get; set; } = "";
    public int Prefix { get; set; } = 24;
    public string Gateway { get; set; } = "";
    public string Dns { get; set; } = "";
    public Dictionary<Guid, string> Leases { get; set; } = [];
}
public sealed class DirectoryDomain
{
    public string Name { get; set; } = "";
    public List<string> Ous { get; set; } = [];
    public List<DirectoryUser> Users { get; set; } = [];
    public List<DirectoryGroup> Groups { get; set; } = [];
    public List<DirectoryComputer> Computers { get; set; } = [];
    public List<Policy> Policies { get; set; } = [];
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<DeletedDirectoryUser>? DeletedUsers { get; set; }
    internal bool Valid() => Name is not null && Ous is not null && Ous.All(x=>x is not null)
        && Users is not null && Users.All(x=>x is not null && x.Name is not null && x.Ou is not null && x.Password is not null)
        && Groups is not null && Groups.All(x=>x is not null && x.Name is not null && x.Users is not null && x.Users.All(u=>u is not null))
        && Computers is not null && Computers.All(x=>x is not null && x.Name is not null && x.Ou is not null)
        && Policies is not null && Policies.All(x=>x is not null && x.Name is not null && x.Ou is not null && x.Key is not null && x.Value is not null)
        && WindowsServices.ValidDirectoryExtras(this);
}
public record DirectoryUser(string Name, string Ou, string Password, bool Enabled = true)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DirectoryProfile? Profile { get; init; }
}
public record DirectoryGroup(string Name, List<string> Users);
public record DirectoryComputer(Guid Id, string Name, string Ou);
public record Policy(string Name, string Ou, string Key, string Value);
public enum Access { Read, Write }
public record Ace(string Principal, [property: JsonRequired] Access Right, bool Allow);
public record FileShare(string Name)
{
    public List<Ace> ShareAcl { get; init; } = [];
    public List<Ace> NtfsAcl { get; init; } = [];
}

public sealed partial class WindowsServices(LabState lab)
{
    readonly NetworkEngine net = new(lab);
    static bool Eq(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);
    static void Need(bool ok, string reason) { if (!ok) throw new InvalidOperationException(reason); }
    static void Name(string text) => Need(text.Length is > 0 and <= 64 &&
        text.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or ' '), "Use a short name with letters, numbers, spaces, periods, hyphens or underscores.");
    void Server(Device s) => Need(s.Kind == DeviceKind.Server && s.Online, "Select an online Windows Server.");
    public DirectoryDomain DomainOn(Device s)
    {
        Server(s);
        return s.Server.Directory ?? throw new InvalidOperationException("This server is not a domain controller.");
    }
    public DirectoryDomain CreateDomain(Device s, string domain)
    {
        Server(s);
        Need(domain.Contains('.') && Uri.CheckHostName(domain) == UriHostNameType.Dns, "Enter a DNS domain name, such as corp.test.");
        Need(s.Server.Directory is null && !lab.Devices.Any(d => Eq(d.Server.Directory?.Name ?? "", domain)), "That domain already exists or this server already hosts one.");
        Need(IpMath.Parse(s.Network.IPv4, out _) || IpMath.Parse(s.Network.IPv6, out _), "Configure the server IP first.");
        var d = new DirectoryDomain { Name = domain.ToLowerInvariant(), Ous = ["Computers", "Users"] };
        s.Server.Directory = d;
        s.Server.DnsEnabled = true;
        foreach (var address in new[] { s.Network.IPv4, s.Network.IPv6 }.Where(x=>IpMath.Parse(x,out _)))
        {
            s.Server.Records.Add(new(domain, address));
            s.Server.Records.Add(new($"{s.Name}.{domain}", address));
        }
        lab.Log(s.Name, $"Created domain {domain}; enabled DNS.");
        return d;
    }
    public void AddOu(Device s, string name)
    {
        var d = DomainOn(s); Name(name);
        Need(!d.Ous.Contains(name, StringComparer.OrdinalIgnoreCase), "OU already exists.");
        d.Ous.Add(name); lab.Log(s.Name, $"Created OU {name}.");
    }
    public void AddUser(Device s, string name, string ou, string password)
    {
        var d = DomainOn(s); Name(name); CheckOu(d, ou);
        Need(!d.Users.Any(u=>Eq(u.Name,name)), "User already exists.");
        d.Users.Add(new(name,ou,HashLabPassword(password)));
        lab.Log(s.Name, $"Created user {name} in {ou}.");
    }
    public void AddGroup(Device s, string name)
    {
        var d = DomainOn(s); Name(name);
        Need(!d.Groups.Any(u=>Eq(u.Name,name)), "Group already exists.");
        d.Groups.Add(new(name, []));
        lab.Log(s.Name, $"Created group {name}.");
    }
    public void AddMember(Device s, string group, string user)
    {
        var d = DomainOn(s);
        var g = d.Groups.SingleOrDefault(x=>Eq(x.Name,group)) ?? throw new InvalidOperationException("Group not found.");
        Need(d.Users.Any(u=>Eq(u.Name,user)), "User not found.");
        if (!g.Users.Contains(user,StringComparer.OrdinalIgnoreCase)) { g.Users.Add(user); lab.Log(s.Name,$"Added {user} to {group}."); }
    }
    public void DnsEnable(Device s)
    {
        Server(s); s.Server.DnsEnabled = true; lab.Log(s.Name,"Enabled DNS.");
    }
    public void DnsAdd(Device s, string host, string ip)
    {
        Server(s);
        Need(s.Server.DnsEnabled, "Enable DNS first.");
        Need(Uri.CheckHostName(host) == UriHostNameType.Dns && IpMath.Parse(ip,out _), "Enter a DNS name and valid IPv4/IPv6 address.");
        if (!s.Server.Records.Any(r=>Eq(r.Name,host) && r.Address == ip)) s.Server.Records.Add(new(host,ip));
        lab.Log(s.Name,$"DNS {host} → {ip}.");
    }
    Device DnsServer(Device client)
    {
        Need(IpMath.Parse(client.Network.Dns,out var ip), "Configure the client DNS server address.");
        var candidates = lab.Devices.Where(d => d.Kind == DeviceKind.Server && d.Online && d.Server.DnsEnabled &&
            new[] { d.Network.IPv4,d.Network.IPv6 }.Any(a=>IpMath.Parse(a,out var match)&&match.Equals(ip))).Take(2).ToArray();
        Need(candidates.Length == 1, "No unique simulated DNS server at that address.");
        Need(net.Send(client,ip.ToString(),Traffic.Dns).Success, "The configured DNS server is unreachable.");
        return candidates[0];
    }
    public DnsRecord[] Resolve(Device client, string name)
    {
        var s = DnsServer(client);
        return s.Server.Records.Where(r=>Eq(r.Name,name)).ToArray();
    }
    public void Join(Device client, string domain, string ou = "Computers")
    {
        Need(client.Kind is DeviceKind.Computer or DeviceKind.Server && client.Online && client.Server.Directory is null, "Select an online workstation or member server.");
        Need(client.Domain.Length == 0 || Eq(client.Domain,domain), "This machine is already joined to a different domain.");
        var dc = DnsServer(client);
        var d = DomainOn(dc);
        Need(Eq(d.Name,domain) && dc.Server.Records.Any(r=>Eq(r.Name,domain)), "DNS did not locate a controller for the requested domain.");
        Need(net.Send(client,client.Network.Dns,Traffic.Directory).Success,"Directory traffic cannot reach the domain controller.");
        CheckOu(d,ou);
        d.Computers.RemoveAll(m=>m.Id == client.Id);
        d.Computers.Add(new(client.Id,client.Name,ou));
        client.Domain = d.Name; WorkstationAccounts.SignOut(client);
        lab.Log(client.Name,$"Joined {d.Name} in {ou}.");
    }
    static void CheckOu(DirectoryDomain d, string ou) => Need(d.Ous.Contains(ou,StringComparer.OrdinalIgnoreCase), "OU not found.");
    public void SignIn(Device client, string name, string password)
    {
        // An unsuccessful credential check leaves the existing session unchanged.
        Need(client.Domain.Length > 0, "Join a domain first.");
        var dc = DnsServer(client); var d = DomainOn(dc);
        Need(Eq(d.Name, client.Domain) && d.Computers.Any(c=>c.Id==client.Id) && net.Send(client,client.Network.Dns,Traffic.Directory).Success,
            "Cannot reach a controller for this joined domain.");
        var user = d.Users.FirstOrDefault(u=>Eq(u.Name,name));
        bool verified = false;
        if (user?.Enabled == true && password.Length <= 128)
        {
            var split = user.Password.Split(':');
            if (split.Length == 2 && split[0].Length == 32 && split[1].Length == 64)
            {
                try
                {
                    var calculated = Rfc2898DeriveBytes.Pbkdf2(password,Convert.FromHexString(split[0]),120_000,HashAlgorithmName.SHA256,32);
                    verified = CryptographicOperations.FixedTimeEquals(calculated,Convert.FromHexString(split[1]));
                }
                catch (FormatException) { }
            }
        }
        if (!verified) lab.Log(client.Name,"Rejected simulated sign-in.");
        Need(verified,"Incorrect or disabled lab account.");
        WorkstationAccounts.SignOut(client);
        client.SignedIn = user!.Name;
        client.DesktopSessionId = Guid.NewGuid();
        lab.Log(client.Name,$"Signed in as {user.Name}.");
    }
    public void SetPolicy(Device s,string name,string ou,string key,string value)
    {
        var d = DomainOn(s); Name(name); CheckOu(d,ou); Name(key);
        d.Policies.RemoveAll(p=>Eq(p.Name,name));
        d.Policies.Add(new(name,ou,key,value));
        lab.Log(s.Name,$"Linked policy {name} to {ou}.");
    }
    public Policy[] AppliedPolicies(Device client)
    {
        Need(client.Domain.Length > 0, "Join a domain first.");
        var d = DomainOn(DnsServer(client));
        Need(Eq(d.Name,client.Domain) && net.Send(client,client.Network.Dns,Traffic.Directory).Success,"Domain policy server is unreachable.");
        var computer = d.Computers.FirstOrDefault(c=>c.Id==client.Id);
        var user = d.Users.FirstOrDefault(u=>Eq(u.Name,client.SignedIn));
        return d.Policies.Where(p=>Eq(p.Ou,computer?.Ou??"") || Eq(p.Ou,user?.Ou??"")).ToArray();
    }
    // A mapping is policy for the current lab session, not proof of share access.
    const string MappedDriveKey = "MappedDrive";
    public void SetDriveMapping(Device controller, string policy, string ou, string letter, string path)
    {
        if (letter.Length == 1) letter += ":";
        Need(MappedDrive.TryParse($"{letter} {path}",out var drive),
            @"Enter a drive letter (S:) and a lab share such as \\SRV01\Sales.");
        SetPolicy(controller,policy,ou,MappedDriveKey,$"{drive.Letter}: {drive.Path}");
    }
    public IReadOnlyList<MappedDrive> MappedDrives(Device client)
    {
        Need(client.Online && client.SignedIn.Length > 0, "Sign in to the simulated domain first.");
        var policies = AppliedPolicies(client);
        var drives = new List<MappedDrive>();
        foreach(var p in policies.Where(p=>Eq(p.Key,MappedDriveKey)))
        {
            Need(MappedDrive.TryParse(p.Value,out var drive), $"Drive policy {p.Name} has an invalid path.");
            var existing=drives.Find(x=>x.Letter==drive.Letter);
            Need(existing is null || Eq(existing.Path,drive.Path),
                $"More than one share is assigned to {drive.Letter}:. Fix the conflicting policies.");
            if(existing is null) drives.Add(drive);
        }
        return drives.OrderBy(d=>d.Letter).ToArray();
    }
    public bool OpenMappedDrive(Device client, char letter, bool record=true)
    {
        var mapping=MappedDrives(client).SingleOrDefault(d=>d.Letter==char.ToUpperInvariant(letter))
            ?? throw new InvalidOperationException("That drive is not mapped for this lab session.");
        var target=lab.Find(mapping.Server)
            ?? throw new InvalidOperationException("Mapped-drive server was not found in the lab.");
        return AccessShare(client,target,mapping.Share,Access.Read,record);
    }
    public void Share(Device s,string name)
    {
        Server(s); Name(name);
        Need(!s.Server.Shares.Any(x=>Eq(x.Name,name)), "Share already exists.");
        s.Server.Shares.Add(new(name));
        lab.Log(s.Name,$"Created share {name}, denied by default.");
    }
    public void SetAcl(Device s,string share,bool ntfs,string principal, Access right,bool allow)
    {
        Server(s); Name(principal);
        var sh = s.Server.Shares.FirstOrDefault(x=>Eq(x.Name,share)) ?? throw new InvalidOperationException("Share not found.");
        var acl = ntfs ? sh.NtfsAcl : sh.ShareAcl;
        acl.RemoveAll(a=>Eq(a.Principal,principal) && a.Right == right);
        acl.Add(new(principal,right,allow));
        lab.Log(s.Name,$"{(ntfs ? "NTFS" : "Share")} {share}: {principal} {(allow ? "Allow" : "Deny")} {right}.");
    }
    public bool AccessShare(Device client, Device server,string share,Access access,bool record=true)
    {
        Server(server);
        Need(client.SignedIn.Length > 0 && Eq(client.Domain,server.Server.Directory?.Name ?? server.Domain),"Sign in to the same simulated domain first.");
        Need(net.Send(client,server.Name,Traffic.Smb).Success, "SMB server is unreachable.");
        var d = DomainOn(DnsServer(client));
        Need(d.Users.Any(u=>Eq(u.Name,client.SignedIn) && u.Enabled) && Eq(d.Name,client.Domain), "The session account is not valid.");
        var sh = server.Server.Shares.FirstOrDefault(x=>Eq(x.Name,share)) ?? throw new InvalidOperationException("Share not found.");
        var principals = d.Groups.Where(g=>g.Users.Contains(client.SignedIn,StringComparer.OrdinalIgnoreCase)).Select(g=>g.Name)
            .Append(client.SignedIn).Append("Everyone").ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool Grants(List<Ace> acl)
        {
            var a = acl.Where(x=>principals.Contains(x.Principal) && (x.Right==access || x.Allow && x.Right==Access.Write && access==Access.Read)).ToArray();
            return a.Length > 0 && a.All(x=>x.Allow);
        }
        bool result = Grants(sh.ShareAcl) && Grants(sh.NtfsAcl);
        if(record) lab.Log(server.Name,$"{(result ? "Allowed" : "Denied")} {access} to {share} for {client.SignedIn}.");
        return result;
    }
    static uint Number(string ip)
    {
        Need(IpMath.Parse(ip,out var address) && address.AddressFamily == AddressFamily.InterNetwork,"Expected IPv4 address.");
        return System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(address.GetAddressBytes());
    }
    static string Dotted(uint ip) => $"{ip>>24}.{(ip>>16)&255}.{(ip>>8)&255}.{ip&255}";
    public void SetScope(Device s,string start,string end,int prefix,string gateway,string dns)
    {
        Server(s);
        var a = Number(start); var b = Number(end);
        Need(prefix is >= 1 and <= 30 && a<=b && b-a < 4096,"Invalid scope: use a /1–/30 prefix and at most 4,096 addresses.");
        var mask = uint.MaxValue << (32-prefix); var network = a & mask;
        Need((b&mask)==network && a!=network && b!=(network|~mask), "The DHCP pool must be in one subnet and exclude network/broadcast addresses.");
        Need((Number(s.Network.IPv4)&mask)==network,"The server must be in the DHCP subnet.");
        if (gateway != "") Need((Number(gateway)&mask)==network,"The DHCP gateway must be in the scope subnet.");
        if (dns != "") _ = Number(dns);
        s.Server.Scope = new() { Start=start, End=end, Prefix=prefix, Gateway=gateway, Dns=dns };
        lab.Log(s.Name,$"Enabled DHCP scope {start}–{end}/{prefix}.");
    }
    public string Renew(Device client)
    {
        Need(client.Kind is DeviceKind.Computer or DeviceKind.Printer or DeviceKind.Server && client.Online, "Select an online endpoint.");
        var node = net.Interfaces(client).Single();
        var eligible = net.Neighbors(node).Select(h=>h.Interface.Device).Where(s=>s.Kind == DeviceKind.Server && s.Server.Scope is not null).Distinct().Take(2).ToArray();
        Need(eligible.Length == 1, eligible.Length == 0 ? "No DHCP offer on this VLAN (no relay is simulated)." : "Multiple DHCP servers on this VLAN.");
        var srv = eligible[0]; var scope = srv.Server.Scope!;
        var taken = net.Neighbors(node).Select(h=>h.Interface.Address.IPv4).Concat(scope.Leases.Where(x=>x.Key!=client.Id).Select(x=>x.Value)).Append(scope.Gateway).Append(scope.Dns).ToHashSet();
        uint start = Number(scope.Start); uint end = Number(scope.End);
        Need(start<=end && end-start<4096 && scope.Prefix is >=1 and <=30,"Invalid DHCP scope.");
        string? free = scope.Leases.GetValueOrDefault(client.Id);
        if (free is null || taken.Contains(free) || !IpMath.Parse(free,out var ip) || ip.AddressFamily != AddressFamily.InterNetwork || Number(free)<start || Number(free)>end)
            free = Enumerable.Range(0,(int)(end-start)+1).Select(i=>Dotted(start+(uint)i)).FirstOrDefault(a=>!taken.Contains(a));
        Need(free is not null,"DHCP pool exhausted.");
        scope.Leases[client.Id] = free!;
        client.Network.IPv4 = free!; client.Network.Prefix4 = scope.Prefix;
        client.Network.Gateway4 = scope.Gateway; client.Network.Dns = scope.Dns;
        lab.Log(client.Name,$"DHCP discover → offer → request → ACK: {free}/{scope.Prefix} from {srv.Name}.");
        return free!;
    }
}
