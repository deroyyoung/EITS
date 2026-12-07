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
            // A promoted DC hosts the directory but CreateDomain does not set Device.Domain (only Join does, and a DC cannot join).
            var domain = actor.Server.Directory ?? lab.Devices.Select(d => d.Server.Directory).FirstOrDefault(d =>
                d is not null && actor.Domain.Length > 0 && d.Name.Equals(actor.Domain, StringComparison.OrdinalIgnoreCase));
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

    /// <summary>Adapter DNS on a PC. Dns Admins manage the DNS server role, not a workstation's adapter.</summary>
    public static bool CanChangeClientDns(LabState lab, Device actor) =>
        TierOf(lab, actor) == SessionTier.Administrator;

    public static bool CanChangeServerDns(LabState lab, Device actor) =>
        actor.SignedIn.Length == 0 || TierOf(lab, actor) is SessionTier.Administrator or SessionTier.DelegatedDns;

    public static bool CanAdministerDirectory(LabState lab, Device actor) =>
        actor.SignedIn.Length == 0 || TierOf(lab, actor) == SessionTier.Administrator;

    public static void RequireClientDns(LabState lab, Device actor)
    {
        if (!CanChangeClientDns(lab, actor))
            throw new InvalidOperationException("Only an administrator can change this PC's DNS settings.");
    }

    public const string AccessDeniedTitle = "Access is denied";
    public const string ServerDnsRefusal = "DNS changes require a Domain Admins or Dns Admins sign-in. Nothing was changed.";
    public const string DirectoryRefusal = "Directory changes require a Domain Admins sign-in. Nothing was changed.";

    public static bool IsRefusal(string? message) =>
        message == ServerDnsRefusal || message == DirectoryRefusal;

    public static void RequireServerDns(LabState lab, Device actor)
    {
        if (!CanChangeServerDns(lab, actor))
            throw new InvalidOperationException(ServerDnsRefusal);
    }

    public static void RequireDirectoryAdmin(LabState lab, Device actor)
    {
        if (!CanAdministerDirectory(lab, actor))
            throw new InvalidOperationException(DirectoryRefusal);
    }

    static bool Member(DirectoryDomain domain, string user, string group) =>
        domain.Groups.Any(g => g.Name.Equals(group, StringComparison.OrdinalIgnoreCase) &&
            g.Users.Contains(user, StringComparer.OrdinalIgnoreCase));
}
