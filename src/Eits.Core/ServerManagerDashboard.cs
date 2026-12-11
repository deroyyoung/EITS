namespace Eits.Core;

/// <summary>Pages of the simulated Server Manager dashboard. These are views of this server, not new lab features.</summary>
public enum ServerManagerPage { Dashboard, LocalServer, AllServers }

/// <summary>One left-navigation entry. <see cref="RoleKey"/> is set for an installed role and null for the fixed pages.</summary>
public sealed record ServerManagerNavItem(string Title, string? RoleKey);

/// <summary>One row in Roles and Server Groups. Events, services, BPA and performance are not simulated.</summary>
public sealed record ServerManagerRoleRow(string Name, string RoleKey);

/// <summary>
/// What the Server Manager dashboard may show. It reads roles already on the server.
/// It does not invent health, events, BPA results or remote servers.
/// </summary>
public static class ServerManagerDashboard
{
    public const string NotSimulated = "Not simulated";
    public const string ServerGroup = "All Servers";

    public static readonly string[] QuickStart =
    [
        "Configure this local server",
        "Add roles and features",
        "Add other servers to manage",
        "Create a server group",
        "Connect this server to cloud services",
    ];

    /// <summary>Quick Start commands that have no simulated action. Clicking them must not change the lab or call a cloud service.</summary>
    public static readonly string[] NotSimulatedQuickStart =
    [
        "Add other servers to manage",
        "Create a server group",
        "Connect this server to cloud services",
    ];

    public static string Breadcrumb(ServerManagerPage page) => page switch
    {
        ServerManagerPage.LocalServer => "Server Manager  ▸  Local Server",
        ServerManagerPage.AllServers => "Server Manager  ▸  All Servers",
        _ => "Server Manager  ▸  Dashboard",
    };

    public static string Summary(Device server) =>
        $"Roles: {Roles(server).Count}  |  Server groups: 1  |  Servers total: 1";

    /// <summary>Real lab-log lines for this server that belong to the role. Zero means the dashboard must not show an event count.</summary>
    public static int RoleEvents(LabState lab, Device server, string roleKey) =>
        lab.Events.Count(e => e.Source == server.Name && MatchesRole(roleKey, e.Message));

    /// <summary>
    /// A role log line states an error or critical failure. Ordinary records such as "Created domain" or "DHCP scope"
    /// are not alerts. <see cref="LabEvent"/> has no severity field, so the words in the message are the evidence.
    /// </summary>
    public static bool RoleHasSevereEvent(LabState lab, Device server, string roleKey) =>
        lab.Events.Any(e => e.Source == server.Name && MatchesRole(roleKey, e.Message) && IsSevere(e.Message));

    static bool IsSevere(string message) =>
        message.Contains("error", StringComparison.OrdinalIgnoreCase)
        || message.Contains("critical", StringComparison.OrdinalIgnoreCase);

    static bool MatchesRole(string roleKey, string message) => roleKey switch
    {
        "ad" => message.StartsWith("Created domain ", StringComparison.Ordinal)
            || message.StartsWith("Created OU ", StringComparison.Ordinal)
            || message.StartsWith("Created user ", StringComparison.Ordinal)
            || message.StartsWith("Created group ", StringComparison.Ordinal)
            || message.StartsWith("Added ", StringComparison.Ordinal)
            || message.StartsWith("Linked policy ", StringComparison.Ordinal),
        "dns" => message.StartsWith("Enabled DNS", StringComparison.Ordinal)
            || message.StartsWith("DNS ", StringComparison.Ordinal)
            || message.Contains("enabled DNS", StringComparison.Ordinal),
        "dhcp" => message.Contains("DHCP scope", StringComparison.Ordinal),
        "files" => message.StartsWith("Created share ", StringComparison.Ordinal)
            || message.StartsWith("NTFS ", StringComparison.Ordinal)
            || message.StartsWith("Share ", StringComparison.Ordinal)
            || message.StartsWith("Allowed ", StringComparison.Ordinal)
            || message.StartsWith("Denied ", StringComparison.Ordinal),
        _ => false,
    };

    public static string TileTitle(string roleKey) => roleKey switch
    {
        "ad" => "AD DS",
        "dns" => "DNS",
        "dhcp" => "DHCP",
        "files" => "File and Storage Services",
        _ => roleKey,
    };

    public static bool IsInstalled(Device server, string roleKey) => roleKey switch
    {
        "ad" => server.Server.Directory is not null,
        "dns" => server.Server.DnsEnabled,
        "dhcp" => server.Server.Scope is not null || server.Server.DhcpScopes.Any(),
        "files" => true,
        _ => false,
    };

    public static IReadOnlyList<ServerManagerRoleRow> Roles(Device server)
    {
        var rows = new List<ServerManagerRoleRow>();
        if (IsInstalled(server, "ad")) rows.Add(new(TileTitle("ad"), "ad"));
        if (IsInstalled(server, "dhcp")) rows.Add(new(TileTitle("dhcp"), "dhcp"));
        if (IsInstalled(server, "dns")) rows.Add(new(TileTitle("dns"), "dns"));
        rows.Add(new(TileTitle("files"), "files"));
        return rows;
    }

    public static IReadOnlyList<ServerManagerNavItem> Navigation(Device server)
    {
        var items = new List<ServerManagerNavItem>
        {
            new("Dashboard", null),
            new("Local Server", null),
            new("All Servers", null),
        };
        items.AddRange(Roles(server).Select(role => new ServerManagerNavItem(role.Name, role.RoleKey)));
        return items;
    }
}
