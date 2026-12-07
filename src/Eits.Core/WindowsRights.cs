namespace Eits.Core;

/// <summary>
/// Who the signed-in lab session is allowed to be. An unsigned server console stays the local
/// administrator, which is how labs are built. An interactive sign-in narrows that console to the account.
/// </summary>
public enum SessionTier { None, Standard, Administrator, DelegatedDns }

public static class WindowsRights
{
    public const string DomainAdmins = "Domain Admins";
    public const string DnsAdmins = "Dns Admins";

    public static SessionTier TierOf(LabState lab, Device actor)
    {
        if (actor.SignedIn.Length > 0)
        {
            var domain = lab.Devices.Select(d => d.Server.Directory).FirstOrDefault(d =>
                d is not null && d.Name.Equals(actor.Domain, StringComparison.OrdinalIgnoreCase));
            if (domain is null) return SessionTier.Standard;
            if (Member(domain, actor.SignedIn, DomainAdmins)) return SessionTier.Administrator;
            if (Member(domain, actor.SignedIn, DnsAdmins)) return SessionTier.DelegatedDns;
            return SessionTier.Standard;
        }
        return actor.LocalRole switch
        {
            LocalPcRole.Administrator => SessionTier.Administrator,
            LocalPcRole.Standard => SessionTier.Standard,
            _ => SessionTier.None
        };
    }

    public static bool CanChangeClientDns(LabState lab, Device actor) =>
        TierOf(lab, actor) is SessionTier.Administrator or SessionTier.DelegatedDns;

    public static bool CanChangeServerDns(LabState lab, Device actor) =>
        actor.SignedIn.Length == 0 || CanChangeClientDns(lab, actor);

    public static bool CanAdministerDirectory(LabState lab, Device actor) =>
        actor.SignedIn.Length == 0 || TierOf(lab, actor) == SessionTier.Administrator;

    public static void RequireClientDns(LabState lab, Device actor)
    {
        if (!CanChangeClientDns(lab, actor))
            throw new InvalidOperationException("Only an administrator or a Dns Admins member can change this PC's DNS settings.");
    }

    public static void RequireServerDns(LabState lab, Device actor)
    {
        if (!CanChangeServerDns(lab, actor))
            throw new InvalidOperationException("DNS changes require a Domain Admins or Dns Admins sign-in. Nothing was changed.");
    }

    public static void RequireDirectoryAdmin(LabState lab, Device actor)
    {
        if (!CanAdministerDirectory(lab, actor))
            throw new InvalidOperationException("Directory changes require a Domain Admins sign-in. Nothing was changed.");
    }

    static bool Member(DirectoryDomain domain, string user, string group) =>
        domain.Groups.Any(g => g.Name.Equals(group, StringComparison.OrdinalIgnoreCase) &&
            g.Users.Contains(user, StringComparer.OrdinalIgnoreCase));
}
