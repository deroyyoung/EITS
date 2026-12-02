using Eits.Core;
using System.Windows;
using System.Windows.Controls;

namespace Eits.Desktop;

public partial class GroupPolicyWindow : Window
{
    const string DriveKey = "MappedDrive";
    readonly LabState lab;
    readonly Device server;
    readonly WindowsServices services;
    string? editing;
    bool ready;

    public GroupPolicyWindow(LabState lab, Device server)
    {
        this.lab = lab;
        this.server = server;
        services = new(lab);
        InitializeComponent();
        ready = true;
        RefreshLinks();
        ResetEditor();
        RefreshClients();
    }

    DirectoryDomain Controller()
    {
        if (!lab.Devices.Contains(server)) throw new InvalidOperationException("This server is no longer in the lab.");
        return services.DomainOn(server);
    }

    static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    void RefreshLinks(string? selected = null)
    {
        try
        {
            var directory = Controller();
            DomainLabel.Text = $"{server.Name}  •  {directory.Name}  •  Simulated domain controller";
            var policies = directory.Policies.OrderBy(p => p.Ou).ThenBy(p => p.Name).ToArray();
            PolicyList.ItemsSource = policies;
            PolicyList.SelectedItem = policies.FirstOrDefault(p => selected is not null && Same(p.Name, selected));
            var previousOu = LinkOu.SelectedItem as string;
            LinkOu.ItemsSource = directory.Ous.OrderBy(ou => ou).ToArray();
            LinkOu.SelectedItem = previousOu;
            if (LinkOu.SelectedIndex < 0) LinkOu.SelectedIndex = 0;
            SaveMapping.IsEnabled = NewMapping.IsEnabled = true;
            PolicyStatus.Text = policies.Length == 0 ? "No policies are linked yet." :
                "Only mapped-drive settings can be edited here. Other linked settings are shown read-only.";
        }
        catch (InvalidOperationException ex)
        {
            DomainLabel.Text = $"{server.Name}  •  Group Policy unavailable";
            PolicyList.ItemsSource = null;
            LinkOu.ItemsSource = null;
            SaveMapping.IsEnabled = NewMapping.IsEnabled = false;
            PolicyStatus.Text = ex.Message;
        }
        EditMapping.IsEnabled = IsEditable(PolicyList.SelectedItem as Policy);
    }

    static bool IsEditable(Policy? policy) => policy is not null && Same(policy.Key, DriveKey);

    void PolicySelected(object sender, SelectionChangedEventArgs e)
    {
        if (ready) EditMapping.IsEnabled = IsEditable(PolicyList.SelectedItem as Policy);
    }

    void ResetEditor()
    {
        editing = null;
        EditorHeading.Text = "Create drive mapping";
        PolicyName.IsReadOnly = false;
        PolicyName.Clear();
        DriveLetter.Clear();
        SharePath.Clear();
        LinkOu.SelectedIndex = 0;
        EditorStatus.Text = "";
    }

    void NewClicked(object sender, RoutedEventArgs e)
    {
        ResetEditor();
        EditorTab.IsSelected = true;
        PolicyName.Focus();
    }

    void EditClicked(object sender, RoutedEventArgs e)
    {
        if (PolicyList.SelectedItem is not Policy policy || !IsEditable(policy)) return;
        ResetEditor();
        editing = policy.Name;
        EditorHeading.Text = "Edit linked drive mapping";
        PolicyName.Text = policy.Name;
        PolicyName.IsReadOnly = true;
        LinkOu.SelectedItem = policy.Ou;
        var split = policy.Value.IndexOf(' ');
        if (split > 0)
        {
            DriveLetter.Text = policy.Value[..split];
            SharePath.Text = policy.Value[(split + 1)..].Trim();
        }
        EditorTab.IsSelected = true;
        DriveLetter.Focus();
    }

    void ResetClicked(object sender, RoutedEventArgs e) => ResetEditor();

    void SaveClicked(object sender, RoutedEventArgs e)
    {
        try
        {
            var directory = Controller();
            var name = PolicyName.Text.Trim();
            if (LinkOu.SelectedItem is not string ou)
                throw new InvalidOperationException("Choose an existing OU.");
            var existing = directory.Policies.FirstOrDefault(p => Same(p.Name, name));
            if (editing is null && existing is not null)
                throw new InvalidOperationException("That policy name already exists. Choose another name or edit the linked mapping.");
            if (editing is not null && (!Same(editing, name) || !IsEditable(existing)))
                throw new InvalidOperationException("The linked mapping changed. Select it again.");
            services.SetDriveMapping(server, name, ou, DriveLetter.Text.Trim(), SharePath.Text.Trim());
            RefreshLinks(name);
            RefreshResults();
            editing = name;
            EditorHeading.Text = "Edit linked drive mapping";
            PolicyName.IsReadOnly = true;
            EditorStatus.Text = $"Saved {name}, linked to {ou}.";
        }
        catch (InvalidOperationException ex)
        {
            EditorStatus.Text = ex.Message;
        }
    }

    void RefreshClients()
    {
        // A client must be a PC joined to the domain displayed in this window.
        var previous = ClientPicker.SelectedItem as Device;
        var clients = server.Online && server.Server.Directory is { } directory
            ? lab.Devices.Where(d => d.Kind == DeviceKind.Computer && Same(d.Domain, directory.Name)
                                   && directory.Computers.Any(c => c.Id == d.Id)).OrderBy(d => d.Name).ToArray()
            : [];
        ClientPicker.ItemsSource = clients;
        ClientPicker.SelectedItem = previous is not null && clients.Contains(previous) ? previous : clients.FirstOrDefault();
        RefreshResults();
    }

    void ClientChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ready) RefreshResults();
    }

    void ResultsClicked(object sender, RoutedEventArgs e) => RefreshClients();

    void RefreshResults()
    {
        AppliedList.ItemsSource = null;
        MappingsList.ItemsSource = null;
        if (ClientPicker.SelectedItem is not Device client)
        {
            ClientStatus.Text = "No joined lab PC is available for this domain.";
            return;
        }
        var account = string.IsNullOrEmpty(client.SignedIn) ? "no domain user signed in" : client.SignedIn;
        ClientStatus.Text = $"{client.Name}  •  {client.Domain}  •  {account}";
        try
        {
            var directory = Controller();
            if (!client.Online) throw new InvalidOperationException("The selected PC is offline.");
            var policies = services.AppliedPolicies(client);
            var computerOu = directory.Computers.FirstOrDefault(c => c.Id == client.Id)?.Ou;
            var userOu = directory.Users.FirstOrDefault(u => Same(u.Name, client.SignedIn))?.Ou;
            string Detail(Policy p)
            {
                if (!policies.Contains(p))
                    return $"Skipped • neither current OU matches {p.Ou}";
                bool computerMatch = computerOu is not null && Same(computerOu, p.Ou);
                bool userMatch = userOu is not null && Same(userOu, p.Ou);
                return computerMatch && userMatch ? "Applied • computer and user OU" :
                    computerMatch ? "Applied • computer OU" : userMatch ? "Applied • user OU" : "Applied";
            }
            AppliedList.ItemsSource = directory.Policies.Count == 0 ? ["No policy links are configured."] :
                directory.Policies.Select(p => $"{p.Name}  •  {Detail(p)}").ToArray();
            if (string.IsNullOrEmpty(client.SignedIn))
            {
                MappingsList.ItemsSource = new[] { "Sign in on the simulated PC to see effective drive mappings." };
                return;
            }
            var mappings = services.MappedDrives(client);
            MappingsList.ItemsSource = mappings.Count == 0 ? ["No drives are mapped for this session."] :
                mappings.Select(d => d.ToString()).ToArray();
        }
        catch (InvalidOperationException ex)
        {
            ClientStatus.Text += $"  •  {ex.Message}";
        }
    }

    // Call from the application's --smoke path on Windows (STA).
    internal static void RunUiSmoke()
    {
        var lab = SalesDriveLab.Create(solved: true);
        var server = lab.Find("SRV01") ?? throw new InvalidOperationException("Missing test server.");
        var pc = lab.Find("PC01") ?? throw new InvalidOperationException("Missing test PC.");
        var window = new GroupPolicyWindow(lab, server);
        try
        {
            if (window.PolicyList.Items.Count != 1 || window.MappingsList.Items.Count != 1 ||
                !window.MappingsList.Items[0].ToString()!.Contains("S:"))
                throw new InvalidOperationException("Group Policy did not display the Sales policy and effective drive.");
            window.PolicyList.SelectedIndex = 0;
            window.EditClicked(window, new RoutedEventArgs());
            window.DriveLetter.Text = "T:";
            window.SaveClicked(window, new RoutedEventArgs());
            if (!window.EditorStatus.Text.StartsWith("Saved", StringComparison.Ordinal) ||
                new WindowsServices(lab).MappedDrives(pc).Single().Letter != 'T')
                throw new InvalidOperationException("Editing the linked drive policy did not affect the selected PC.");
            window.ResetEditor();
            window.PolicyName.Text = "SalesDrive";
            window.LinkOu.SelectedItem = "Accounting";
            window.DriveLetter.Text = "U:";
            window.SharePath.Text = SalesDriveLab.SharePath;
            window.SaveClicked(window, new RoutedEventArgs());
            if (!window.EditorStatus.Text.Contains("already exists", StringComparison.Ordinal) ||
                new WindowsServices(lab).MappedDrives(pc).Single().Letter != 'T')
                throw new InvalidOperationException("Creating a duplicate policy replaced the existing mapping.");
            new WindowsServices(lab).SignIn(pc, SalesDriveLab.AccountingUser, SalesDriveLab.LabPassword);
            window.RefreshClients();
            if (!window.AppliedList.Items[0].ToString()!.Contains("Skipped", StringComparison.Ordinal) ||
                !window.MappingsList.Items[0].ToString()!.Contains("No drives", StringComparison.Ordinal))
                throw new InvalidOperationException("An Accounting session did not explain the skipped Sales policy.");
        }
        finally { window.Close(); }
    }
}
