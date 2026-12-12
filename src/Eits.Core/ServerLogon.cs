namespace Eits.Core;

/// <summary>How the server Other user box reads a name. It does not check a password.</summary>
public readonly record struct ServerLogonName(bool IsDomain, string Account, string SignInTo)
{
    public static ServerLogonName Parse(string? typed, Device server)
    {
        if (server.Kind != DeviceKind.Server)
            throw new InvalidOperationException("Sign in on the simulated server.");
        var text = (typed ?? "").Trim();
        var directory = server.Server.Directory;
        // A member server joined to a domain defaults to that domain, as a domain controller does.
        var joined = directory is not null || server.Domain.Length > 0;
        var netbios = directory is not null ? NetBios(directory) : NetBios(server.Domain);
        if (text.Length == 0)
            return new(joined, "", joined ? netbios : server.Name);
        if (text.StartsWith(@".\", StringComparison.Ordinal))
            return new(false, text[2..].Trim(), server.Name);
        var slash = text.IndexOf('\\');
        if (slash > 0)
        {
            var realm = text[..slash].Trim();
            var account = text[(slash + 1)..].Trim();
            var local = realm == "." || realm.Equals(server.Name, StringComparison.OrdinalIgnoreCase);
            return new(!local, account, local ? server.Name : realm);
        }
        var at = text.LastIndexOf('@');
        if (at > 0)
            return new(true, text[..at].Trim(), text[(at + 1)..].Trim());
        return joined ? new(true, text, netbios) : new(false, text, server.Name);
    }

    /// <summary>Domain named on the simulated credential prompt. A domain controller uses the directory it hosts. A joined member server uses the domain it joined. An unjoined server has none.</summary>
    public static string PromptDomain(Device server)
    {
        if (server.Kind != DeviceKind.Server)
            throw new InvalidOperationException("Sign in on the simulated server.");
        if (server.Server.Directory?.Name is { Length: > 0 } hosted) return hosted;
        return server.Domain;
    }

    public static string PromptDomainLabel(Device server)
    {
        var domain = PromptDomain(server);
        return domain.Length > 0 ? "Domain: " + domain : "Domain: this simulated server";
    }

    public static string NetBios(DirectoryDomain? directory) => NetBios(directory?.Name);

    public static string NetBios(string? domain)
    {
        if (string.IsNullOrEmpty(domain)) return "";
        var dot = domain.IndexOf('.');
        var label = dot > 0 ? domain[..dot] : domain;
        return label.ToUpperInvariant();
    }

    /// <summary>Whether a typed domain realm names <paramref name="domain"/>: a UPN suffix must be the DNS name; DOMAIN\user may use the NetBIOS or DNS name.</summary>
    public bool NamesDomain(string typed, string domain) =>
        typed.Contains('@')
            ? SignInTo.Equals(domain, StringComparison.OrdinalIgnoreCase)
            : SignInTo.Equals(NetBios(domain), StringComparison.OrdinalIgnoreCase)
              || SignInTo.Equals(domain, StringComparison.OrdinalIgnoreCase);
}
