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
        var netbios = NetBios(directory);
        if (text.Length == 0)
            return new(directory is not null, "", directory is null ? server.Name : netbios);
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
        return directory is null ? new(false, text, server.Name) : new(true, text, netbios);
    }

    public static string NetBios(DirectoryDomain? directory)
    {
        if (directory is null || directory.Name.Length == 0) return "";
        var dot = directory.Name.IndexOf('.');
        var label = dot > 0 ? directory.Name[..dot] : directory.Name;
        return label.ToUpperInvariant();
    }
}
