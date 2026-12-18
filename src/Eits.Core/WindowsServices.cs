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
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<DhcpScope>? AdditionalScopes { get; set; }
    [JsonIgnore]
    public IEnumerable<DhcpScope> DhcpScopes =>
        (Scope is null ? Enumerable.Empty<DhcpScope>() : new[]{Scope}).Concat(AdditionalScopes??[]);
    public List<FileShare> Shares { get; set; } = [];
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WebPage? WebHome { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WebImage? WebImage { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public MailRole? Mail { get; set; }
    internal bool Valid() => Records is not null && Records.All(r => r is not null && r.Name is not null && r.Address is not null)
        && Shares is not null && Shares.All(s => s is not null && s.Name is not null && AclValid(s.ShareAcl) && AclValid(s.NtfsAcl))
        && WindowsServices.ValidScopes(this)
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
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<Guid,string>? Reservations { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<DhcpExclusion>? Exclusions { get; set; }
    /// <summary>Lease length in lab minutes; null keeps the original behavior, where leases never expire.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? LeaseMinutes { get; set; }
    /// <summary>When each client's lease in <see cref="Leases"/> runs out on the lab clock; only for a timed scope.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<Guid,DateTimeOffset>? LeaseExpires { get; set; }
}
public sealed record DhcpExclusion(string Start,string End);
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

public sealed partial class WindowsServices
{
    readonly LabState lab;
    readonly NetworkEngine net;
    public WindowsServices(LabState lab)
    {
        this.lab=lab;
        net=new(lab);
    }
    static bool Eq(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);
    static void Need(bool ok, string reason) { if (!ok) throw new InvalidOperationException(reason); }
    static void Name(string text) => Need(text.Length is > 0 and <= 64 &&
        text.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or ' '), "Use a short name with letters, numbers, spaces, periods, hyphens or underscores.");
    void Server(Device s) => Need(s.Kind == DeviceKind.Server && s.Online, "Select an online Windows Server.");
    void GuardDns(Device s) => WindowsRights.RequireServerDns(lab, s);
    void GuardDirectory(Device s) => WindowsRights.RequireDirectoryAdmin(lab, s);
    public DirectoryDomain DomainOn(Device s)
    {
        Server(s);
        return s.Server.Directory ?? throw new InvalidOperationException("This server is not a domain controller.");
    }
    public DirectoryDomain CreateDomain(Device s, string domain)
    {
        Server(s); GuardDirectory(s);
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
        var d = DomainOn(s); GuardDirectory(s); Name(name);
        Need(!d.Ous.Contains(name, StringComparer.OrdinalIgnoreCase), "OU already exists.");
        d.Ous.Add(name); lab.Log(s.Name, $"Created OU {name}.");
    }
    public void AddUser(Device s, string name, string ou, string password)
    {
        var d = DomainOn(s); GuardDirectory(s); Name(name); CheckOu(d, ou);
        Need(!d.Users.Any(u=>Eq(u.Name,name)), "User already exists.");
        d.Users.Add(new(name,ou,HashLabPassword(password)));
        lab.Log(s.Name, $"Created user {name} in {ou}.");
    }
    public void AddGroup(Device s, string name)
    {
        var d = DomainOn(s); GuardDirectory(s); Name(name);
        Need(!d.Groups.Any(u=>Eq(u.Name,name)), "Group already exists.");
        d.Groups.Add(new(name, []));
        lab.Log(s.Name, $"Created group {name}.");
    }
    public void AddMember(Device s, string group, string user)
    {
        var d = DomainOn(s); GuardDirectory(s);
        var g = d.Groups.SingleOrDefault(x=>Eq(x.Name,group)) ?? throw new InvalidOperationException("Group not found.");
        Need(d.Users.Any(u=>Eq(u.Name,user)), "User not found.");
        if (!g.Users.Contains(user,StringComparer.OrdinalIgnoreCase)) { g.Users.Add(user); lab.Log(s.Name,$"Added {user} to {group}."); }
    }
    public void DnsEnable(Device s)
    {
        Server(s); GuardDns(s); s.Server.DnsEnabled = true; lab.Log(s.Name,"Enabled DNS.");
    }
    public static bool HostAddressMatches(string kind, string address)
    {
        if (!IpMath.Parse(address, out var ip)) return false;
        if (kind.Equals("AAAA", StringComparison.OrdinalIgnoreCase))
            return ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6;
        return kind.Equals("A", StringComparison.OrdinalIgnoreCase) && ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork;
    }
    /// <summary>Address leases for one DHCP scope, sorted by address. A reservation is listed once, as active when its client holds that address (as the Windows DHCP console marks it).</summary>
    public static string LeaseReport(LabState lab, DhcpScope? scope)
    {
        if (scope is null) return "Select a scope to see its address leases.";
        var reserved = scope.Reservations ?? [];
        var rows = new List<(string Address, string Line)>();
        foreach (var (id, address) in scope.Leases)
            if (!(reserved.TryGetValue(id, out var r) && r == address))
                rows.Add((address, $"{address}  {ClientName(lab, id)}  lease"));
        foreach (var (id, address) in reserved)
        {
            var active = scope.Leases.TryGetValue(id, out var held) && held == address;
            rows.Add((address, $"{address}  {ClientName(lab, id)}  reservation ({(active ? "active" : "inactive")})"));
        }
        return rows.Count == 0 ? "No address leases in this scope." : string.Join(Environment.NewLine,
            rows.OrderBy(x => AddressOrder(x.Address)).ThenBy(x => x.Line, StringComparer.Ordinal).Select(x => x.Line));
    }
    static ulong AddressOrder(string address) =>
        System.Net.IPAddress.TryParse(address, out var ip) && ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork
            ? System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(ip.GetAddressBytes()) : ulong.MaxValue;
    static string ClientName(LabState lab, Guid id) => lab.Devices.FirstOrDefault(d => d.Id == id)?.Name ?? "unknown client";
    public void DnsAdd(Device s, string host, string ip)
    {
        Server(s); GuardDns(s);
        Need(s.Server.DnsEnabled, "Enable DNS first.");
        Need(Uri.CheckHostName(host) == UriHostNameType.Dns && IpMath.Parse(ip,out _), "Enter a DNS name and valid IPv4/IPv6 address.");
        if (!s.Server.Records.Any(r=>Eq(r.Name,host) && r.Address == ip)) s.Server.Records.Add(new(host,ip));
        lab.Log(s.Name,$"DNS {host} → {ip}.");
    }
    /// <summary>
    /// The DNS server a client queries: its configured server, or <paramref name="at"/> when one is named (<c>nslookup name server</c>).
    /// Each way of failing has its own message, so a learner can tell a wrong address from a stopped or unreachable server.
    /// </summary>
    Device DnsServer(Device client, string? at = null)
    {
        var named = at is not null;
        Need(IpMath.Parse(at ?? client.Network.Dns, out var ip),
            named ? "Enter the DNS server as an IPv4 or IPv6 address." : "Configure the client DNS server address.");
        var holders = lab.Devices.Where(d => new[] { d.Network.IPv4, d.Network.IPv6 }.Any(a => IpMath.Parse(a, out var match) && match.Equals(ip))).ToArray();
        var candidates = holders.Where(d => d.Kind == DeviceKind.Server && d.Online && d.Server.DnsEnabled).ToArray();
        if (candidates.Length == 0 && holders.Length > 0)
        {
            var holder = holders[0];
            Need(holder.Online, $"{holder.Name} has the DNS server address {ip} but is powered off.");
            Need(false, $"{holder.Name} has the DNS server address {ip} but is not running DNS.");
        }
        Need(candidates.Length < 2, $"{string.Join(" and ", candidates.Select(d => d.Name))} both run DNS at {ip}. Give each server its own address.");
        Need(candidates.Length == 1, "No unique simulated DNS server at that address.");
        Need(net.Send(client, ip.ToString(), Traffic.Dns).Success, named ? $"DNS server {ip} is unreachable." : "The configured DNS server is unreachable.");
        return candidates[0];
    }
    public DnsRecord[] Resolve(Device client, string name) => Lookup(client, name).Records;

    /// <summary>The server that answered and its records for <paramref name="name"/>. No records means the server answered authoritatively that the name does not exist.</summary>
    public sealed record DnsAnswer(Device Server, string ServerAddress, DnsRecord[] Records);

    /// <summary>Looks up a host name on the client's DNS server, or on <paramref name="server"/> when given. Reverse lookups are not simulated.</summary>
    public DnsAnswer Lookup(Device client, string name, string? server = null)
    {
        Need(!IpMath.Parse(name, out _), "Reverse lookups (PTR records) are not simulated. Enter a DNS name.");
        Need(Uri.CheckHostName(name) == UriHostNameType.Dns, "Enter a DNS name, such as print.corp.test.");
        var s = DnsServer(client, server);
        IpMath.Parse(server ?? client.Network.Dns, out var address);
        return new(s, address.ToString(), s.Server.Records.Where(r => Eq(r.Name, name)).ToArray());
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
    public void SignIn(Device client, string name, string password) => DomainSignIn(client, name, password, "Incorrect or disabled lab account.");
    void DomainSignIn(Device client, string name, string password, string rejected)
    {
        // An unsuccessful credential check leaves the existing session unchanged.
        var d = JoinedController(client);
        var user = d.Users.FirstOrDefault(u=>Eq(u.Name,name));
        var verified = PasswordMatches(user, password);
        if (!verified) lab.Log(client.Name,"Rejected simulated sign-in.");
        Need(verified,rejected);
        WorkstationAccounts.SignOut(client);
        client.SignedIn = user!.Name;
        client.DesktopSessionId = Guid.NewGuid();
        lab.Log(client.Name,$"Signed in as {user.Name}.");
    }
    /// <summary>The directory of the domain this device is joined to, reached over the simulated network through its DNS server.</summary>
    DirectoryDomain JoinedController(Device client)
    {
        Need(client.Domain.Length > 0, "Join a domain first.");
        var dc = DnsServer(client); var d = DomainOn(dc);
        Need(Eq(d.Name, client.Domain) && d.Computers.Any(c=>c.Id==client.Id) && net.Send(client,client.Network.Dns,Traffic.Directory).Success,
            "Cannot reach a controller for this joined domain.");
        return d;
    }
    /// <summary>Shown when server console credentials are rejected. The session is left unchanged.</summary>
    public const string IncorrectSignIn = "The user name or password is incorrect.";
    /// <summary>Server console sign-in. A domain controller checks its own directory and does not send traffic. A joined member server asks its domain controller, like a workstation. A local name is only the built-in administrator.</summary>
    public void SignInConsole(Device server, string typed, string password)
    {
        Need(server.Kind == DeviceKind.Server && server.Online && lab.Devices.Contains(server), "Power on this simulated server to sign in.");
        var name = ServerLogonName.Parse(typed, server);
        if (!name.IsDomain)
        {
            if (!name.Account.Equals("administrator", StringComparison.OrdinalIgnoreCase) || password != WorkstationAccounts.PracticePassword)
            {
                RejectConsole(server);
                return;
            }
            WorkstationAccounts.SignOut(server);
            server.LocalRole = LocalPcRole.Administrator;
            server.DesktopSessionId = Guid.NewGuid();
            lab.Log(server.Name, $"Signed in as {server.Name}\\administrator.");
            return;
        }
        if (server.Server.Directory is not { } directory)
        {
            if (server.Domain.Length == 0 || !name.NamesDomain(typed, server.Domain))
            {
                RejectConsole(server);
                return;
            }
            DomainSignIn(server, name.Account, password, IncorrectSignIn);
            return;
        }
        var realmOk = name.NamesDomain(typed, directory.Name);
        var user = directory.Users.FirstOrDefault(u => Eq(u.Name, name.Account));
        if (!realmOk || !PasswordMatches(user, password))
        {
            RejectConsole(server);
            return;
        }
        WorkstationAccounts.SignOut(server);
        server.SignedIn = user!.Name;
        server.DesktopSessionId = Guid.NewGuid();
        lab.Log(server.Name, $"Signed in as {user.Name}.");
    }
    void RejectConsole(Device server)
    {
        lab.Log(server.Name, "Rejected simulated sign-in.");
        throw new InvalidOperationException(IncorrectSignIn);
    }
    /// <summary>Checks an administrator password for a simulated UAC prompt. It does not sign anyone in.</summary>
    public bool ConfirmsAdministrator(Device server, string typed, string password)
    {
        if (server.Kind != DeviceKind.Server || !lab.Devices.Contains(server)) return false;
        var name = ServerLogonName.Parse(typed ?? "", server);
        var ok = false;
        if (!name.IsDomain)
            ok = name.Account.Equals("administrator", StringComparison.OrdinalIgnoreCase) && password == WorkstationAccounts.PracticePassword;
        else if (server.Server.Directory is { } directory)
        {
            var typedUpn = (typed ?? "").Contains('@');
            var realmOk = typedUpn
                ? name.SignInTo.Equals(directory.Name, StringComparison.OrdinalIgnoreCase)
                : name.SignInTo.Equals(ServerLogonName.NetBios(directory), StringComparison.OrdinalIgnoreCase)
                  || name.SignInTo.Equals(directory.Name, StringComparison.OrdinalIgnoreCase);
            ok = realmOk && IsDomainAdmin(directory, name.Account, password);
        }
        else if (server.Domain.Length > 0 && name.NamesDomain(typed ?? "", server.Domain))
        {
            // A joined member server checks Domain Admins credentials with its controller, like its console sign-in.
            DirectoryDomain? joined = null;
            try { joined = JoinedController(server); } catch (InvalidOperationException) { }
            ok = joined is not null && IsDomainAdmin(joined, name.Account, password);
        }
        if (!ok) lab.Log(server.Name, "Rejected simulated elevation.");
        return ok;
    }
    static bool IsDomainAdmin(DirectoryDomain directory, string account, string password)
    {
        var user = directory.Users.FirstOrDefault(u => Eq(u.Name, account));
        return PasswordMatches(user, password) && directory.Groups.Any(g =>
            g.Name.Equals(WindowsRights.DomainAdmins, StringComparison.OrdinalIgnoreCase) &&
            g.Users.Contains(user!.Name, StringComparer.OrdinalIgnoreCase));
    }
    static bool PasswordMatches(DirectoryUser? user, string password)
    {
        if (user?.Enabled != true || password.Length is 0 or > 128) return false;
        var split = user.Password.Split(':');
        if (split.Length != 2 || split[0].Length != 32 || split[1].Length != 64) return false;
        try
        {
            var calculated = Rfc2898DeriveBytes.Pbkdf2(password, Convert.FromHexString(split[0]), 120_000, HashAlgorithmName.SHA256, 32);
            return CryptographicOperations.FixedTimeEquals(calculated, Convert.FromHexString(split[1]));
        }
        catch (FormatException) { return false; }
    }
    public void SetPolicy(Device s,string name,string ou,string key,string value)
    {
        var d = DomainOn(s); GuardDirectory(s); Name(name); CheckOu(d,ou); Name(key);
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
        Server(s); GuardDirectory(s); Name(name);
        Need(!s.Server.Shares.Any(x=>Eq(x.Name,name)), "Share already exists.");
        s.Server.Shares.Add(new(name));
        lab.Log(s.Name,$"Created share {name}, denied by default.");
    }
    public void SetAcl(Device s,string share,bool ntfs,string principal, Access right,bool allow)
    {
        Server(s); GuardDirectory(s); Name(principal);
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
}
