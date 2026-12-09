namespace Eits.Core;

/// <summary>Pages of the simulated Add Roles and Features Wizard, in Windows Server order.</summary>
public enum AddRolesPage { BeforeYouBegin, InstallationType, ServerSelection, ServerRoles, Features, DnsServer, DhcpServer, AdDs, Confirmation, Results }

/// <summary>A role row on Server Roles. Only simulated roles can be selected; the others are shown for realism.</summary>
public sealed record AddRolesRole(string Name, SimulatedRole? Role, string Description);

public enum SimulatedRole { ActiveDirectory, Dhcp, Dns, FileAndStorage }

/// <summary>One line on the Results page.</summary>
public sealed record AddRolesResult(string Role, bool Succeeded, string Detail);

/// <summary>
/// Draft state for the Add Roles and Features Wizard. Every page only edits this draft; the lab changes
/// only in <see cref="Install"/>, which calls the same <see cref="WindowsServices"/> paths as the server console.
/// Cancel is simply discarding the wizard.
/// </summary>
public sealed class AddRolesWizard
{
    public static readonly IReadOnlyList<AddRolesRole> Roles =
    [
        new("Active Directory Certificate Services", null, "Not simulated in EITS."),
        new("Active Directory Domain Services", SimulatedRole.ActiveDirectory,
            "Active Directory Domain Services (AD DS) stores information about users, computers and other devices on the network. In EITS, installing it promotes this server to a domain controller for a new lab domain and enables DNS."),
        new("Active Directory Federation Services", null, "Not simulated in EITS."),
        new("DHCP Server", SimulatedRole.Dhcp,
            "Dynamic Host Configuration Protocol (DHCP) Server lets you centrally configure, manage and provide temporary IP addresses to client computers. In EITS, installing it creates the first IPv4 scope."),
        new("DNS Server", SimulatedRole.Dns,
            "Domain Name System (DNS) Server provides name resolution for TCP/IP networks. DNS Server is easier to manage when it is installed on the same server as Active Directory Domain Services."),
        new("Fax Server", null, "Not simulated in EITS."),
        new("File and Storage Services", SimulatedRole.FileAndStorage,
            "File and Storage Services includes the file shares this simulated server always has. It is already installed."),
        new("Hyper-V", null, "Not simulated in EITS."),
        new("Network Policy and Access Services", null, "Not simulated in EITS."),
        new("Print and Document Services", null, "Not simulated in EITS."),
        new("Remote Access", null, "Not simulated in EITS."),
        new("Remote Desktop Services", null, "Not simulated in EITS."),
        new("Web Server (IIS)", null, "Not simulated in EITS."),
        new("Windows Server Update Services", null, "Not simulated in EITS."),
    ];

    readonly LabState lab;
    readonly Device server;
    readonly HashSet<SimulatedRole> selected = [];

    public AddRolesWizard(LabState lab, Device server)
    {
        ArgumentNullException.ThrowIfNull(lab);
        ArgumentNullException.ThrowIfNull(server);
        if (server.Kind != DeviceKind.Server || !lab.Devices.Contains(server))
            throw new ArgumentException("Select a server in this lab.", nameof(server));
        this.lab = lab; this.server = server;
    }

    public Device Server => server;
    public AddRolesPage Page { get; private set; } = AddRolesPage.BeforeYouBegin;
    public bool Installed { get; private set; }
    public IReadOnlyList<AddRolesResult> Results { get; private set; } = [];
    /// <summary>Set when Install refuses before touching the lab. The wizard stays on Confirmation.</summary>
    public string? BlockedReason { get; private set; }

    // Role-page drafts. They host the inputs that used to sit in the dashboard's Add roles panel and DHCP form.
    public string DomainName { get; set; } = "";
    public string ScopeStart { get; set; } = "";
    public string ScopeEnd { get; set; } = "";
    public string ScopePrefix { get; set; } = "";
    public string ScopeGateway { get; set; } = "";
    public string ScopeDns { get; set; } = "";

    /// <summary>Installed on the lab server now, so the role row shows checked and cannot be cleared.</summary>
    public bool IsInstalled(SimulatedRole role) => role switch
    {
        SimulatedRole.ActiveDirectory => server.Server.Directory is not null,
        SimulatedRole.Dns => server.Server.DnsEnabled,
        SimulatedRole.Dhcp => server.Server.Scope is not null || server.Server.DhcpScopes.Any(),
        SimulatedRole.FileAndStorage => true,
        _ => false,
    };
    public bool CanSelect(SimulatedRole? role) => role is { } r && r != SimulatedRole.FileAndStorage && !IsInstalled(r);
    public bool IsSelected(SimulatedRole role) => selected.Contains(role);
    public void Select(SimulatedRole role, bool on)
    {
        if (Installed || !CanSelect(role)) return;
        if (on) selected.Add(role); else selected.Remove(role);
    }
    public IEnumerable<SimulatedRole> SelectedRoles => InstallOrder.Where(selected.Contains);

    static readonly SimulatedRole[] InstallOrder = [SimulatedRole.ActiveDirectory, SimulatedRole.Dns, SimulatedRole.Dhcp];

    /// <summary>The pages this run shows; role pages appear only for selected roles, as in Windows Server.</summary>
    public List<AddRolesPage> Pages
    {
        get
        {
            var pages = new List<AddRolesPage> { AddRolesPage.BeforeYouBegin, AddRolesPage.InstallationType, AddRolesPage.ServerSelection, AddRolesPage.ServerRoles, AddRolesPage.Features };
            if (selected.Contains(SimulatedRole.Dns)) pages.Add(AddRolesPage.DnsServer);
            if (selected.Contains(SimulatedRole.Dhcp)) pages.Add(AddRolesPage.DhcpServer);
            if (selected.Contains(SimulatedRole.ActiveDirectory)) pages.Add(AddRolesPage.AdDs);
            pages.Add(AddRolesPage.Confirmation);
            pages.Add(AddRolesPage.Results);
            return pages;
        }
    }

    public static string Title(AddRolesPage page) => page switch
    {
        AddRolesPage.BeforeYouBegin => "Before You Begin",
        AddRolesPage.InstallationType => "Installation Type",
        AddRolesPage.ServerSelection => "Server Selection",
        AddRolesPage.ServerRoles => "Server Roles",
        AddRolesPage.Features => "Features",
        AddRolesPage.DnsServer => "DNS Server",
        AddRolesPage.DhcpServer => "DHCP Server",
        AddRolesPage.AdDs => "AD DS",
        AddRolesPage.Confirmation => "Confirmation",
        _ => "Results",
    };

    public bool CanGoBack => !Installed && Pages.IndexOf(Page) > 0;
    public bool CanGoNext => !Installed && Page < AddRolesPage.Confirmation;
    public bool CanInstall => !Installed && Page == AddRolesPage.Confirmation && selected.Count > 0 && server.Online;

    /// <summary>Why Next is refused on this page, or null when the page is complete. Never changes the lab.</summary>
    public string? Problem()
    {
        switch (Page)
        {
            case AddRolesPage.ServerSelection when !server.Online:
                return "The destination server is offline. Power it on to add roles.";
            case AddRolesPage.ServerRoles when selected.Count == 0:
                return "Select one or more roles that are not installed yet.";
            case AddRolesPage.DhcpServer when ScopeStart.Trim().Length == 0 || ScopeEnd.Trim().Length == 0:
                return "Enter the first and last IPv4 address of the scope.";
            case AddRolesPage.DhcpServer when !IpMath.TryIPv4Prefix(ScopePrefix.Trim(), out _):
                return "Enter the scope IPv4 prefix or a contiguous dotted-decimal mask.";
            case AddRolesPage.AdDs when DomainName.Trim().Length == 0:
                return "Enter the root domain name, such as corp.test.";
            default:
                return null;
        }
    }

    /// <summary>Move to the next page and return null, or stay and return the reason.</summary>
    public string? Next()
    {
        if (!CanGoNext) return null;
        if (Problem() is { } problem) return problem;
        var pages = Pages;
        Page = pages[pages.IndexOf(Page) + 1];
        return null;
    }

    public void Previous()
    {
        if (!CanGoBack) return;
        var pages = Pages;
        Page = pages[pages.IndexOf(Page) - 1];
    }

    /// <summary>Jump back to an earlier page from the step list. Later pages cannot be skipped to.</summary>
    public void GoTo(AddRolesPage page)
    {
        var pages = Pages;
        if (!Installed && pages.Contains(page) && pages.IndexOf(page) < pages.IndexOf(Page)) Page = page;
    }

    /// <summary>What Confirmation will install, one line per role.</summary>
    public IEnumerable<string> Summary()
    {
        foreach (var role in SelectedRoles)
            yield return role switch
            {
                SimulatedRole.ActiveDirectory => $"Active Directory Domain Services: promote {server.Name} to a domain controller for new lab domain {DomainName.Trim()} (also enables DNS)",
                SimulatedRole.Dns => "DNS Server",
                _ => $"DHCP Server: IPv4 scope {ScopeStart.Trim()} – {ScopeEnd.Trim()}/{ScopePrefix.Trim()}"
                     + (ScopeGateway.Trim().Length > 0 ? $", gateway {ScopeGateway.Trim()}" : "")
                     + (ScopeDns.Trim().Length > 0 ? $", DNS {ScopeDns.Trim()}" : ""),
            };
    }

    /// <summary>
    /// Install the selected roles through the existing role paths: <see cref="WindowsServices.CreateDomain"/>,
    /// <see cref="WindowsServices.DnsEnable"/> and <see cref="WindowsServices.AddScope"/>. Their rights checks and
    /// validation run first on a copy of the lab. If any selected role would be refused, Install stays on
    /// Confirmation, sets <see cref="BlockedReason"/>, and does not change this lab.
    /// </summary>
    public IReadOnlyList<AddRolesResult> Install(WindowsServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (!CanInstall) return Results;
        if (RehearsalProblem() is { } problem)
        {
            BlockedReason = problem;
            return [];
        }
        BlockedReason = null;
        var results = SelectedRoles.Select(role => Apply(services, server, role)).ToList();
        Installed = true;
        Results = results;
        Page = AddRolesPage.Results;
        return results;
    }

    /// <summary>Why this install must not start, or null when every selected role would succeed. Does not change <see cref="lab"/>.</summary>
    string? RehearsalProblem()
    {
        var copy = Persistence.Decode(Persistence.Encode(lab));
        // Sign-in is runtime state. The rehearsal has to see the same session the real install would.
        foreach (var device in lab.Devices)
            copy.Get(device.Id).SignedIn = device.SignedIn;
        try
        {
            var rehearsal = new WindowsServices(copy);
            var target = copy.Get(server.Id);
            foreach (var role in SelectedRoles)
                Apply(rehearsal, target, role);
            return null;
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException)
        {
            return e.Message.Contains("Nothing was changed", StringComparison.Ordinal)
                ? "Installation did not start. " + e.Message
                : "Installation did not start. " + e.Message + " Nothing was changed.";
        }
    }

    AddRolesResult Apply(WindowsServices services, Device target, SimulatedRole role)
    {
        var name = Roles.First(r => r.Role == role).Name;
        switch (role)
        {
            case SimulatedRole.ActiveDirectory:
                services.CreateDomain(target, DomainName.Trim());
                return new(name, true, $"Installation succeeded. {target.Name} is now a domain controller for {target.Server.Directory!.Name}.");
            case SimulatedRole.Dns:
                if (target.Server.DnsEnabled)
                    return new(name, true, "Installation succeeded. DNS was already enabled by AD DS.");
                services.DnsEnable(target);
                return new(name, true, "Installation succeeded. DNS enabled.");
            case SimulatedRole.Dhcp:
                if (!IpMath.TryIPv4Prefix(ScopePrefix.Trim(), out var prefix))
                    throw new InvalidOperationException("Enter the scope IPv4 prefix or a contiguous dotted-decimal mask.");
                services.AddScope(target, ScopeStart.Trim(), ScopeEnd.Trim(), prefix, ScopeGateway.Trim(), ScopeDns.Trim());
                return new(name, true, "Installation succeeded. IPv4 scope applied.");
            default:
                throw new InvalidOperationException($"{name} is not installed by this wizard.");
        }
    }
}
