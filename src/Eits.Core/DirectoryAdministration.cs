using System.Security.Cryptography;

namespace Eits.Core;

public sealed record DirectoryProfile(string DisplayName, string Description, string Email, string Office);
public sealed record DirectoryAccountInfo(string Name, string Ou, bool Enabled, DirectoryProfile? Profile, IReadOnlyList<string> Groups);
public sealed record DeletedDirectoryUser(Guid Id, DirectoryUser Account, List<string> Groups, DateTimeOffset DeletedAt);
public sealed record DeletedAccountInfo(Guid Id, string Name, string LastKnownOu, DateTimeOffset DeletedAt);

public sealed partial class WindowsServices
{
    const int MaxDeletedAccounts=128;

    DirectoryDomain ManagedDirectory(Device server)
    {
        Need(lab.Devices.Contains(server),"Select a domain controller in this lab.");
        return DomainOn(server);
    }

    static string HashLabPassword(string password)
    {
        Need(password.Length is >= 6 and <= 128, "Use a made-up lab password of 6–128 characters.");
        var salt=RandomNumberGenerator.GetBytes(16);
        var hash=Rfc2898DeriveBytes.Pbkdf2(password,salt,120_000,HashAlgorithmName.SHA256,32);
        return Convert.ToHexString(salt)+":"+Convert.ToHexString(hash);
    }

    static int AccountIndex(DirectoryDomain domain,string name)
    {
        var index=domain.Users.FindIndex(u=>Eq(u.Name,name));
        Need(index>=0,"Lab user not found.");
        return index;
    }

    static string[] Memberships(DirectoryDomain domain,string name) =>
        domain.Groups.Where(g=>g.Users.Contains(name,StringComparer.OrdinalIgnoreCase))
            .Select(g=>g.Name).Order(StringComparer.OrdinalIgnoreCase).ToArray();

    public DirectoryAccountInfo GetAccountInfo(Device server,string name)
    {
        var d=ManagedDirectory(server);
        var u=d.Users[AccountIndex(d,name)];
        return new(u.Name,u.Ou,u.Enabled,u.Profile,Memberships(d,u.Name));
    }

    public void SetAccountProfile(Device server,string name,DirectoryProfile profile)
    {
        var d=ManagedDirectory(server);GuardDirectory(server);int i=AccountIndex(d,name);
        Need(ValidProfile(profile),"Lab properties are too long or contain unsupported characters.");
        d.Users[i]=d.Users[i] with {Profile=profile};
        lab.Log(server.Name,$"Updated the lab profile for {d.Users[i].Name}.");
    }

    public void ResetAccountPassword(Device server,string name,string password)
    {
        var d=ManagedDirectory(server);GuardDirectory(server);int i=AccountIndex(d,name);
        var u=d.Users[i];
        d.Users[i]=u with { Password=HashLabPassword(password) };
        lab.Log(server.Name,$"Reset the password for lab account {u.Name}.");
    }

    public void SetAccountEnabled(Device server,string name,bool enabled)
    {
        var d=ManagedDirectory(server);GuardDirectory(server);int i=AccountIndex(d,name);
        var u=d.Users[i];
        if(u.Enabled==enabled)return;
        d.Users[i]=u with {Enabled=enabled};
        if(!enabled)EndSessions(d,u.Name);
        lab.Log(server.Name,$"{(enabled?"Enabled":"Disabled")} lab account {u.Name}.");
    }

    public IReadOnlyList<DeletedAccountInfo> GetDeletedAccounts(Device server)
    {
        var d=ManagedDirectory(server);
        return d.DeletedUsers?.Select(x=>new DeletedAccountInfo(x.Id,x.Account.Name,x.Account.Ou,x.DeletedAt))
            .OrderByDescending(x=>x.DeletedAt).ToArray() ?? [];
    }

    public void DeleteAccount(Device server,string name)
    {
        var d=ManagedDirectory(server);GuardDirectory(server);int i=AccountIndex(d,name);
        var u=d.Users[i];
        Need((d.DeletedUsers?.Count??0)<MaxDeletedAccounts,"The lab's Deleted Objects store is full.");
        var memberships=Memberships(d,u.Name);
        Need(memberships.Length<=128,"Too many group memberships to preserve.");
        (d.DeletedUsers??=[]).Add(new(Guid.NewGuid(),u,[..memberships],DateTimeOffset.UtcNow));
        d.Users.RemoveAt(i);
        foreach(var group in d.Groups)group.Users.RemoveAll(member=>Eq(member,u.Name));
        EndSessions(d,u.Name);
        lab.Log(server.Name,$"Moved lab account {u.Name} to Deleted Objects.");
    }

    public void RestoreAccount(Device server,Guid id,string? destinationOu=null)
    {
        var d=ManagedDirectory(server);GuardDirectory(server);
        var item=d.DeletedUsers?.FirstOrDefault(x=>x.Id==id)??throw new InvalidOperationException("Deleted lab account not found.");
        Need(!d.Users.Any(u=>Eq(u.Name,item.Account.Name)),"That account name is already in use. Rename the active account before restoring.");
        var wantedOu=destinationOu??item.Account.Ou;
        var targetOu=d.Ous.FirstOrDefault(ou=>Eq(ou,wantedOu))??throw new InvalidOperationException("Select an existing OU to restore the lab account.");
        var groups=item.Groups.Select(g=>d.Groups.FirstOrDefault(x=>Eq(x.Name,g))).ToArray();
        Need(groups.All(g=>g is not null),"A recorded group is missing; restore the group before restoring the lab account.");
        d.Users.Add(item.Account with {Ou=targetOu});
        foreach(var group in groups.OfType<DirectoryGroup>())
            if(!group.Users.Contains(item.Account.Name,StringComparer.OrdinalIgnoreCase))group.Users.Add(item.Account.Name);
        d.DeletedUsers!.Remove(item);
        if(d.DeletedUsers.Count==0)d.DeletedUsers=null;
        lab.Log(server.Name,$"Restored lab account {item.Account.Name} to {targetOu}.");
    }

    void EndSessions(DirectoryDomain domain,string name)
    {
        foreach(var device in lab.Devices.Where(d=>Eq(d.Domain,domain.Name) && Eq(d.SignedIn,name)))
            device.SignedIn="";
    }

    static bool ValidProfile(DirectoryProfile? p)
    {
        if(p is null)return false;
        static bool Field(string? s,int max) => s is not null && s.Length<=max && !s.Any(char.IsControl);
        return Field(p.DisplayName,96)&&Field(p.Description,256)&&Field(p.Email,128)&&Field(p.Office,64);
    }
    internal static bool ValidDirectoryExtras(DirectoryDomain d)
    {
        if(d.Users.Any(u=>u.Profile is not null&&!ValidProfile(u.Profile)))return false;
        if(d.DeletedUsers is not { } items)return true;
        if(items.Count>MaxDeletedAccounts)return false;
        var ids=new HashSet<Guid>();
        foreach(var item in items)
        {
            if(item is null || item.Id==Guid.Empty || !ids.Add(item.Id) || item.Account is not { } a ||
               string.IsNullOrWhiteSpace(a.Name) || a.Name.Length>64 || string.IsNullOrWhiteSpace(a.Ou) || a.Ou.Length>64 ||
               a.Password is null || a.Password.Length!=97 || a.Password[32]!=':' ||
               !a.Password[..32].All(Uri.IsHexDigit) || !a.Password[33..].All(Uri.IsHexDigit) ||
               a.Profile is not null&&!ValidProfile(a.Profile) || item.Groups is null || item.Groups.Count>128 ||
               item.Groups.Any(g=>string.IsNullOrWhiteSpace(g)||g.Length>64) ||
               item.Groups.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=item.Groups.Count || item.DeletedAt==default)
                return false;
        }
        return true;
    }
}
