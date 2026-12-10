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
    ];

    /// <summary>Quick Start commands that have no simulated action. Clicking them must not change the lab.</summary>
    public static readonly string[] NotSimulatedQuickStart =
    [
        "Add other servers to manage",
        "Create a server group",
    ];

    public static string Breadcrumb(ServerManagerPage page) => page switch
    {
        ServerManagerPage.LocalServer => "Server Manager  ›  Local Server",
        ServerManagerPage.AllServers => "Server Manager  ›  All Servers",
        _ => "Server Manager  ›  Dashboard",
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
        if (IsInstalled(server, "ad")) rows.Add(new("Active Directory Domain Services", "ad"));
        if (IsInstalled(server, "dns")) rows.Add(new("DNS Server", "dns"));
        if (IsInstalled(server, "dhcp")) rows.Add(new("DHCP Server", "dhcp"));
        rows.Add(new("File and Storage Services", "files"));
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
