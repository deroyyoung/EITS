using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Eits.Core;

namespace Eits.Desktop;

public partial class ServerWindow : Window
{
    readonly LabState lab;
    readonly Device server;
    ServerManagerPage dashboardPage = ServerManagerPage.Dashboard;
    readonly List<ServerManagerPage> dashboardHistory = [];
    int dashboardHistoryIndex = -1;
    Func<Window>? createDirectory,createGroupPolicy;
    readonly LabShell shell;
    readonly WindowsServices services;
    readonly TerminalHistory history=new();

    public ServerWindow(LabState lab,Device server)
    {
        if(server.Kind!=DeviceKind.Server || !lab.Devices.Contains(server))
            throw new ArgumentException("Select a server in this lab.",nameof(server));
        this.lab=lab;this.server=server;
        shell=new(lab);
        services=new(lab);
        InitializeComponent();
        Title=Heading.Text=$"{server.Name}  •  Server desktop";
        Prompt.Text=$"PS {server.Name}>";
        Transcript.Text="Simulated console. Type help for supported commands; no host commands can run.";
        Feedback.Text=server.Online?"Changes apply to the current lab. Save the lab to keep them.":
            "Power on the simulated server from Start to make changes.";
        Refresh(true);
    }

    /// <summary>Register the lab-only AD management window once the directory UI is available.</summary>
    public void SetDirectoryLauncher(Func<Window> launcher)
    {
        ArgumentNullException.ThrowIfNull(launcher);
        createDirectory=launcher;
        StartDirectory.Visibility=Visibility.Visible;
        StartDirectory.IsEnabled=server.Online;
    }

    /// <summary>Register the lab-only Group Policy window once it is available.</summary>
    public void SetGroupPolicyLauncher(Func<Window> launcher)
    {
        ArgumentNullException.ThrowIfNull(launcher);
        createGroupPolicy=launcher;
        StartGroupPolicy.Visibility=Visibility.Visible;
        StartGroupPolicy.IsEnabled=server.Online;
    }

    void StartClick(object sender,RoutedEventArgs e)
    {
        StartMenu.PlacementTarget=StartButton;
        StartMenu.IsOpen=true;
    }
    // A UAC approval lasts for the desktop session that gave it; a new sign-in asks again.
    readonly ElevationGrant toolConsent=new();
    Guid pendingSession;
    Action? pendingPrivileged;
    void ServerManagerClick(object sender,RoutedEventArgs e)=>OpenTool(OverviewTab);
    // Manage > Add Roles and Features (S06). The wizard edits a draft; only its Install runs the existing role paths.
    void AddRolesFeaturesClick(object sender,RoutedEventArgs e)
    {
        if(!server.Online)return;
        StartMenu.IsOpen=false;
        var wizard=new AddRolesWizardWindow(lab,server,services){Owner=this};
        var area=SystemParameters.WorkArea;
        wizard.Width=Math.Max(wizard.MinWidth,Math.Min(wizard.Width,area.Width-28));
        wizard.Height=Math.Max(wizard.MinHeight,Math.Min(wizard.Height,area.Height-28));
        wizard.ShowDialog();
        AfterAddRoles(wizard.Results);
        AddRolesFeatures.Focus();
    }
    void AfterAddRoles(IReadOnlyList<AddRolesResult> results)
    {
        Refresh();
        if(results.Count==0)return;
        var failed=results.FirstOrDefault(r=>!r.Succeeded);
        Feedback.Text=failed is null?"Add Roles and Features: installation succeeded.":$"{failed.Role}: {failed.Detail}";
        if(failed is null||!WindowsRights.IsRefusal(failed.Detail))return;
        AccessDeniedTitle.Text=WindowsRights.AccessDeniedTitle;
        AccessDeniedDetail.Text=failed.Detail;
        AccessDenied.Visibility=Visibility.Visible;
    }
    void ShowDesktopClick(object sender,RoutedEventArgs e)
    {
        WorkspaceTabs.Visibility=Visibility.Collapsed;
        DesktopSurface.Visibility=Visibility.Visible;
        DesktopManager.Focus();
    }
    void OpenToolClick(object sender,RoutedEventArgs e)
    {
        if(sender is not MenuItem {Tag:string action})return;
        var tab=action switch
        {
            "dns"=>DnsTab,"dhcp"=>DhcpTab,"files"=>FileSharesTab,"policy"=>DrivePolicyTab,
            "console"=>ConsoleTab,"events"=>EventTab,_=>null
        };
        if(tab is not null)OpenTool(tab);
    }
    void OpenTool(TabItem tab)=>RequireConsent(tab==OverviewTab?"Server Manager":"Server tool",()=>ShowTool(tab));
    void ShowTool(TabItem tab)
    {
        StartMenu.IsOpen=false;
        DesktopSurface.Visibility=Visibility.Collapsed;
        WorkspaceTabs.Visibility=Visibility.Visible;
        WorkspaceTabs.SelectedItem=tab;
        if(tab==OverviewTab)ShowManagerPage(ServerManagerPage.Dashboard);
        if(tab==EventTab)RefreshServerEvents();
        if(tab==ConsoleTab && server.Online)Command.Focus();
        else tab.Focus();
    }
    void ShowDashboardClick(object sender,RoutedEventArgs e)=>ShowManagerPage(ServerManagerPage.Dashboard);
    void ShowLocalServerClick(object sender,RoutedEventArgs e)=>ShowManagerPage(ServerManagerPage.LocalServer);
    void ShowAllServersClick(object sender,RoutedEventArgs e)=>ShowManagerPage(ServerManagerPage.AllServers);
    void ShowManagerPage(ServerManagerPage page,bool record=true)
    {
        if(record && (dashboardHistoryIndex<0 || dashboardHistory[dashboardHistoryIndex]!=page))
        {
            if(dashboardHistoryIndex>=0 && dashboardHistoryIndex<dashboardHistory.Count-1)
                dashboardHistory.RemoveRange(dashboardHistoryIndex+1,dashboardHistory.Count-dashboardHistoryIndex-1);
            dashboardHistory.Add(page);
            dashboardHistoryIndex=dashboardHistory.Count-1;
        }
        dashboardPage=page;
        DashboardPage.Visibility=page==ServerManagerPage.Dashboard?Visibility.Visible:Visibility.Collapsed;
        LocalServerPage.Visibility=page==ServerManagerPage.LocalServer?Visibility.Visible:Visibility.Collapsed;
        AllServersPage.Visibility=page==ServerManagerPage.AllServers?Visibility.Visible:Visibility.Collapsed;
        DashboardBreadcrumb.Text=ServerManagerDashboard.Breadcrumb(page);
        MarkNav(NavDashboard,page==ServerManagerPage.Dashboard);
        MarkNav(NavLocalServer,page==ServerManagerPage.LocalServer);
        MarkNav(NavAllServers,page==ServerManagerPage.AllServers);
        NavBack.IsEnabled=dashboardHistoryIndex>0;
        NavForward.IsEnabled=dashboardHistoryIndex>=0 && dashboardHistoryIndex<dashboardHistory.Count-1;
    }
    void MarkNav(Button button,bool current)
    {
        button.FontWeight=current?FontWeights.SemiBold:FontWeights.Normal;
        button.Background=(System.Windows.Media.Brush)FindResource(current?"SmNavOn":"SmNav");
    }
    void DashboardBackClick(object sender,RoutedEventArgs e)
    {
        if(dashboardHistoryIndex<=0)return;
        ShowManagerPage(dashboardHistory[--dashboardHistoryIndex],record:false);
    }
    void DashboardForwardClick(object sender,RoutedEventArgs e)
    {
        if(dashboardHistoryIndex>=dashboardHistory.Count-1)return;
        ShowManagerPage(dashboardHistory[++dashboardHistoryIndex],record:false);
    }
    void RefreshDashboardClick(object sender,RoutedEventArgs e)=>Refresh(true);
    void DashboardFlagClick(object sender,RoutedEventArgs e)=>
        Feedback.Text="No notifications. The post-install task flag is not simulated. Nothing was changed.";
    void DashboardHelpClick(object sender,RoutedEventArgs e)=>
        Feedback.Text="Server Manager help stays inside EITS. This menu does not open a website. Nothing was changed.";
    void ShowQuickStartClick(object sender,RoutedEventArgs e)
    {
        QuickStartList.Visibility=Visibility.Visible;
        WelcomeNote.Visibility=Visibility.Collapsed;
    }
    void ShowWhatsNewClick(object sender,RoutedEventArgs e)=>ShowWelcomeNote("What's new is not simulated. EITS does not open Microsoft documentation.");
    void ShowLearnMoreClick(object sender,RoutedEventArgs e)=>ShowWelcomeNote("Learn more is not simulated. EITS does not open a website.");
    void ShowWelcomeNote(string text)
    {
        WelcomeNote.Text=text;
        WelcomeNote.Visibility=Visibility.Visible;
        QuickStartList.Visibility=Visibility.Collapsed;
    }
    void HideWelcomeClick(object sender,RoutedEventArgs e)
    {
        WelcomePanel.Visibility=Visibility.Collapsed;
        ShowWelcome.Visibility=Visibility.Visible;
    }
    void ShowWelcomeClick(object sender,RoutedEventArgs e)
    {
        WelcomePanel.Visibility=Visibility.Visible;
        ShowWelcome.Visibility=Visibility.Collapsed;
    }
    void OpenRoleEventsClick(object sender,RoutedEventArgs e)
    {
        if(sender is not Button {Tag:string key})return;
        if(ServerManagerDashboard.RoleEvents(lab,server,key)==0)
        {
            Feedback.Text="Events for this role are not simulated. Nothing was changed.";
            return;
        }
        OpenTool(EventTab);
    }
    void NotSimulatedQuickStartClick(object sender,RoutedEventArgs e)
    {
        var task=(sender as FrameworkElement)?.Tag as string ?? "That task";
        Feedback.Text=$"{task} is not simulated. EITS manages only this server and does not call a cloud service. Nothing was changed.";
    }
    void PaintEvents(Button button,string key)
    {
        var count=ServerManagerDashboard.RoleEvents(lab,server,key);
        var severe=count>0&&ServerManagerDashboard.RoleHasSevereEvent(lab,server,key);
        button.Content=count>0?$"Events  {count}":"Events  Not simulated";
        button.FontWeight=severe?FontWeights.SemiBold:FontWeights.Normal;
        button.Foreground=(System.Windows.Media.Brush)FindResource(severe?"SmAlert":count>0?"SmInk":"SmMutedInk");
    }
    void FillToolsMenu()
    {
        DashboardTools.Items.Clear();
        void Add(string header,string? tag,RoutedEventHandler click)
        {
            var item=new MenuItem{Header=header,Tag=tag};
            item.Click+=click;
            DashboardTools.Items.Add(item);
        }
        Add("DNS Manager","dns",OpenToolClick);
        Add("DHCP Manager","dhcp",OpenToolClick);
        Add("File Shares","files",OpenToolClick);
        if(createDirectory is not null)Add("Active Directory Users and Computers",null,OpenDirectoryClick);
        if(createGroupPolicy is not null)Add("Group Policy Management",null,OpenGroupPolicyClick);
        Add("Event Viewer","events",OpenToolClick);
    }
    void RoleNavClick(object sender,RoutedEventArgs e)
    {
        if(sender is not Button {Tag:string key})return;
        switch(key)
        {
            case "dns":OpenTool(DnsTab);break;
            case "dhcp":OpenTool(DhcpTab);break;
            case "files":OpenTool(FileSharesTab);break;
            case "ad":OpenDirectoryClick(sender,e);break;
        }
    }
    void RequireConsent(string program, Action open)
    {
        if(toolConsent.Covers(server)){open();return;}
        pendingPrivileged=open;
        pendingSession=server.DesktopSessionId;
        UacProgram.Text=program;
        UacError.Text="";
        UacUser.Text="";
        UacPassword.Password="";
        var admin=WindowsRights.TierOf(lab,server)==SessionTier.Administrator;
        UacConsent.Visibility=admin?Visibility.Visible:Visibility.Collapsed;
        UacCredentials.Visibility=admin?Visibility.Collapsed:Visibility.Visible;
        UacDetails.Visibility=Visibility.Collapsed;
        UacDomain.Text=ServerLogonName.PromptDomainLabel(server);
        UacPrompt.Visibility=Visibility.Visible;
    }
    void UacYesClick(object sender,RoutedEventArgs e)
    {
        UacPrompt.Visibility=Visibility.Collapsed;
        var open=pendingPrivileged;
        pendingPrivileged=null;
        // The prompt belongs to the session that opened it. If someone signed in or out meanwhile, do nothing.
        if(server.DesktopSessionId!=pendingSession)return;
        toolConsent.Grant(server);
        open?.Invoke();
    }
    void UacDetailsClick(object sender,RoutedEventArgs e)=>
        UacDetails.Visibility=UacDetails.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
    void UacNoClick(object sender,RoutedEventArgs e)
    {
        pendingPrivileged=null;
        UacPassword.Password="";
        UacPrompt.Visibility=Visibility.Collapsed;
    }
    void UacSubmitClick(object sender,RoutedEventArgs e)
    {
        var session=server.DesktopSessionId;
        var signed=server.SignedIn;
        var role=server.LocalRole;
        if(!services.ConfirmsAdministrator(server,UacUser.Text,UacPassword.Password)
            ||server.DesktopSessionId!=session||server.SignedIn!=signed||server.LocalRole!=role)
        {
            UacError.Text=WindowsServices.IncorrectSignIn;
            UacPassword.Password="";
            return;
        }
        UacPassword.Password="";
        UacYesClick(sender,e);
    }
    void OpenDirectoryClick(object sender,RoutedEventArgs e)=>OpenManagementWindow(createDirectory);
    void OpenGroupPolicyClick(object sender,RoutedEventArgs e)=>OpenManagementWindow(createGroupPolicy);
    void OpenManagementWindow(Func<Window>? create)
    {
        if(!server.Online || create is null)return;
        RequireConsent("Management tool", () => ShowManagementWindow(create));
    }
    void ShowManagementWindow(Func<Window> create)
    {
        StartMenu.IsOpen=false;
        var window=create();
        window.Owner=this;
        var area=SystemParameters.WorkArea;
        window.Width=Math.Max(window.MinWidth,Math.Min(double.IsNaN(window.Width)?area.Width-28:window.Width,area.Width-28));
        window.Height=Math.Max(window.MinHeight,Math.Min(double.IsNaN(window.Height)?area.Height-28:window.Height,area.Height-28));
        window.ShowDialog();
        Refresh();
    }

    void RefreshEventsClick(object sender,RoutedEventArgs e)=>RefreshServerEvents();
    void RefreshServerEvents()
    {
        var events=lab.Events.Where(item=>item.Source.Equals(server.Name,StringComparison.OrdinalIgnoreCase)).Reverse().ToArray();
        ServerEvents.Text=events.Length==0?"No events recorded for this server.":string.Join(Environment.NewLine,events.Select(item=>item.ToString()));
    }
    void ChangePowerClick(object sender,RoutedEventArgs e)
    {
        if(server.Online && MessageBox.Show(this,$"Shut down {server.Name} inside this lab? Its simulated services will go offline.",
                "Shut down simulated server",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)
            return;
        SetServerPower(!server.Online);
    }
    void SetServerPower(bool online)
    {
        if(server.Online==online)return;
        server.Online=online;
        Feedback.Text=online?"Simulated server is powered on.":"Simulated server is off. Start → Power on will bring it back.";
        lab.Log(server.Name,Feedback.Text);
        Refresh();
        if(WorkspaceTabs.SelectedItem==EventTab)RefreshServerEvents();
    }

    static string Display(string value)=>string.IsNullOrEmpty(value)?"—":value;
    static string Address(string value,int prefix)=>string.IsNullOrEmpty(value)?"—":$"{value}/{prefix}";
    sealed record ScopeRow(DhcpScope Scope)
    {
        public override string ToString()=>$"{Scope.Start} – {Scope.End}/{Scope.Prefix} · {Scope.Leases.Count} lease(s)";
    }
    bool refreshingScopeList;
    void LoadScopeFields(DhcpScope? scope)
    {
        FirstAddress.Text=scope?.Start??"";
        LastAddress.Text=scope?.End??"";
        ScopePrefix.Text=(scope?.Prefix??24).ToString(CultureInfo.InvariantCulture);
        ScopeGateway.Text=scope?.Gateway??"";
        ScopeDns.Text=scope?.Dns??"";
        ScopeExclusions.Text=string.Join(Environment.NewLine,scope?.Exclusions?.Select(range=>
            range.Start==range.End?range.Start:$"{range.Start} - {range.End}")??[]);
        SaveExclusions.IsEnabled=ScopeExclusions.IsEnabled=server.Online&&scope is not null;
    }
    void ScopeSelected(object sender,SelectionChangedEventArgs e)
    {
        if(refreshingScopeList)return;
        var scope=(ScopeList.SelectedItem as ScopeRow)?.Scope;
        LoadScopeFields(scope);
        LeaseList.Text=WindowsServices.LeaseReport(lab,scope);
    }
    void NewScopeClick(object sender,RoutedEventArgs e)
    {
        ScopeList.SelectedIndex=-1;
        LoadScopeFields(null);
        FirstAddress.Focus();
    }
    void RefreshScopeRows(bool fields,string? preferred=null)
    {
        var previously=preferred??(ScopeList.SelectedItem as ScopeRow)?.Scope.Start;
        var rows=server.Server.DhcpScopes.Select(s=>new ScopeRow(s)).ToArray();
        refreshingScopeList=true;
        ScopeList.ItemsSource=rows;
        ScopeList.SelectedItem=rows.FirstOrDefault(r=>r.Scope.Start==previously)
            ??(fields?rows.FirstOrDefault():null);
        refreshingScopeList=false;
        if(fields)LoadScopeFields((ScopeList.SelectedItem as ScopeRow)?.Scope);
        LeaseList.Text=WindowsServices.LeaseReport(lab,(ScopeList.SelectedItem as ScopeRow)?.Scope);
    }
    void Refresh(bool scopeFields=false)
    {
        var roles=server.Server; var net=server.Network; var scopes=roles.DhcpScopes.ToArray();
        var scope=roles.Scope??scopes.FirstOrDefault();
        int leases=scopes.Sum(s=>s.Leases.Count);
        Power.Text=$"{(server.Online?"POWERED ON":"POWERED OFF")}  •  Server 2022 administration simulation";
        Overview.Text=$"""
            IPv4   {Address(net.IPv4,net.Prefix4)}   · Gateway {Display(net.Gateway4)}
            IPv6   {Address(net.IPv6,net.Prefix6)}   · Gateway {Display(net.Gateway6)}
            Configured DNS   {Display(net.Dns)}

            Active Directory    {roles.Directory?.Name??"Not configured"}
            Group Policy        {roles.Directory?.Policies.Count??0} configured
            DNS                 {(roles.DnsEnabled?$"Configured · {roles.Records.Count} record(s)":"Not configured")}
            DHCP                {(scope is null?"Not configured":$"Configured · {scopes.Length} scope(s) · {leases} lease(s)")}
            File sharing        {roles.Shares.Count} share(s)
            Web                 {(roles.WebHome is null?"Not published":roles.WebHome.Title)}
            Mail                {(roles.Mail is null?"Not configured":$"{roles.Mail.Domain} · {(roles.Mail.Enabled?"Enabled":"Stopped")}")}
            """;
        string Role(string? status)=>status is null?"Not configured":$"{(server.Online?"Configured":"Configured · Offline")} · {status}";
        DirectoryRole.Text=Role(roles.Directory?.Name);
        DnsRole.Text=Role(roles.DnsEnabled?$"{roles.Records.Count} record(s)":null);
        DhcpRole.Text=Role(scope is null?null:$"{scopes.Length} scope(s) · {leases} lease(s)");
        SharesRole.Text=Role(roles.Shares.Count>0?$"{roles.Shares.Count} share(s)":null);
        DirectoryRoleHost.Visibility=ServerManagerDashboard.IsInstalled(server,"ad")?Visibility.Visible:Visibility.Collapsed;
        DnsRoleHost.Visibility=ServerManagerDashboard.IsInstalled(server,"dns")?Visibility.Visible:Visibility.Collapsed;
        DhcpRoleHost.Visibility=ServerManagerDashboard.IsInstalled(server,"dhcp")?Visibility.Visible:Visibility.Collapsed;
        ServerGroupTitle.Text=ServerManagerDashboard.ServerGroup;
        ServerGroupDetail.Text=$"{server.Name} · {(server.Online?"Online":"Offline")} · Manageability: {ServerManagerDashboard.NotSimulated}";
        RolesSummary.Text=ServerManagerDashboard.Summary(server);
        AllServersList.Text=$"{server.Name}{Environment.NewLine}{(server.Online?"Online":"Offline")}{Environment.NewLine}Manageability, events and performance: {ServerManagerDashboard.NotSimulated}";
        DashboardBreadcrumb.Text=ServerManagerDashboard.Breadcrumb(dashboardPage);
        PaintEvents(DirectoryEvents,"ad");
        PaintEvents(DnsEvents,"dns");
        PaintEvents(DhcpEvents,"dhcp");
        PaintEvents(SharesEvents,"files");
        FillToolsMenu();
        DashboardRoleNav.Children.Clear();
        foreach(var role in ServerManagerDashboard.Roles(server))
        {
            var link=new Button
            {
                Content=role.RoleKey=="files"?role.Name+"  ▸":role.Name,
                Tag=role.RoleKey,
                Style=(Style)FindResource("SmNavButton"),
            };
            AutomationProperties.SetName(link,role.Name);
            link.Click+=RoleNavClick;
            DashboardRoleNav.Children.Add(link);
        }
        PowerMenu.Header=server.Online?"Shut _down simulated server":"_Power on simulated server";
        StartDirectory.IsEnabled=server.Online && createDirectory is not null;
        StartGroupPolicy.IsEnabled=server.Online && createGroupPolicy is not null;
        AddRolesFeatures.IsEnabled=server.Online;
        var dnsRight=server.SignedIn.Length==0?"The lab console is in its default administrator session.":
            WindowsRights.CanChangeServerDns(lab,server)?"This sign-in can edit DNS.":
            "This sign-in cannot edit DNS. A refused change is not saved.";
        var dnsAddress=server.Network.IPv4.Length>0?$"{server.Network.IPv4}/{server.Network.Prefix4}":"not set";
        DnsStatus.Text=(roles.DnsEnabled?$"DNS configured · {roles.Records.Count} record(s)":"DNS not configured")+
            Environment.NewLine+$"IPv4: {dnsAddress}. {dnsRight}";
        DnsRecords.Text=roles.Records.Count==0?"No DNS records.":string.Join(Environment.NewLine,
            roles.Records.Select(r=>$"{r.Name}   →   {r.Address}"));
        DhcpStatus.Text=scope is null?"No IPv4 scope configured":
            $"Scope {scope.Start} – {scope.End}/{scope.Prefix} · {scope.Leases.Count} lease(s)";
        RefreshScopeRows(scopeFields);
        RefreshFileTools();
        EnableDns.IsEnabled=server.Online&&!roles.DnsEnabled;
        var dnsAvailable=server.Online&&roles.DnsEnabled;
        NewHost.IsEnabled=AddRecord.IsEnabled=dnsAvailable;
        if(!dnsAvailable&&NewHostDialog.Visibility==Visibility.Visible)
            CloseNewHost(false);
        ApplyScope.IsEnabled=RunButton.IsEnabled=Command.IsEnabled=server.Online;
        SaveExclusions.IsEnabled=ScopeExclusions.IsEnabled=server.Online&&ScopeList.SelectedItem is ScopeRow;
    }

    void Apply(Action action,string success,bool reloadScope=false)
    {
        if(!server.Online)return;
        try{action();Feedback.Text=success;Refresh(reloadScope);}
        catch(Exception e) when(e is InvalidOperationException or ArgumentException)
        {
            Feedback.Text=e.Message;
            if(!WindowsRights.IsRefusal(e.Message))return;
            AccessDeniedTitle.Text=WindowsRights.AccessDeniedTitle;
            AccessDeniedDetail.Text=e.Message;
            AccessDenied.Visibility=Visibility.Visible;
        }
    }
    void AccessDeniedCloseClick(object sender,RoutedEventArgs e)=>AccessDenied.Visibility=Visibility.Collapsed;
    void EnableDnsClick(object sender,RoutedEventArgs e)
    {
        if(!server.Server.DnsEnabled)Apply(()=>services.DnsEnable(server),"DNS enabled.");
    }
    void NewHostClick(object sender,RoutedEventArgs e)
    {
        if(!NewHost.IsEnabled||NewHostDialog.Visibility==Visibility.Visible)return;
        RecordName.Clear();RecordAddress.Clear();RecordType.SelectedIndex=0;
        NewHostFeedback.Text="";
        DnsManagerContent.IsEnabled=false;
        NewHostDialog.Visibility=Visibility.Visible;
        RecordName.Focus();
    }
    void CloseNewHost(bool restoreFocus)
    {
        NewHostDialog.Visibility=Visibility.Collapsed;
        NewHostFeedback.Text="";
        DnsManagerContent.IsEnabled=true;
        if(restoreFocus)NewHost.Focus();
    }
    void NewHostCancelClick(object sender,RoutedEventArgs e)=>CloseNewHost(true);
    void NewHostKey(object sender,KeyEventArgs e)
    {
        if(e.Key!=Key.Escape||RecordType.IsDropDownOpen)return;
        CloseNewHost(true);e.Handled=true;
    }
    void AddRecordClick(object sender,RoutedEventArgs e)
    {
        if(!AddRecord.IsEnabled||NewHostDialog.Visibility!=Visibility.Visible)return;
        var kind=(RecordType.SelectedItem as ComboBoxItem)?.Content as string ?? "A";
        var address=RecordAddress.Text.Trim();
        if(!WindowsServices.HostAddressMatches(kind,address))
        {
            NewHostFeedback.Text=kind=="AAAA"?"An AAAA record needs an IPv6 address.":"An A record needs an IPv4 address.";
            RecordAddress.Focus();
            return;
        }
        var saved=false;
        Apply(()=>{
            services.DnsAdd(server,RecordName.Text.Trim(),address);
            saved=true;
        },"DNS record added.");
        if(saved)CloseNewHost(true);
        else if(AccessDenied.Visibility==Visibility.Visible)CloseNewHost(false);
        else NewHostFeedback.Text=Feedback.Text;
    }
    void ApplyScopeClick(object sender,RoutedEventArgs e)
    {
        if(!server.Online)return;
        if(!IpMath.TryIPv4Prefix(ScopePrefix.Text.Trim(),out var prefix))
        {
            Feedback.Text="Enter the scope IPv4 prefix or a contiguous dotted-decimal mask.";return;
        }
        var start=FirstAddress.Text.Trim();var end=LastAddress.Text.Trim();
        var gateway=ScopeGateway.Text.Trim();var dns=ScopeDns.Text.Trim();
        var selected=(ScopeList.SelectedItem as ScopeRow)?.Scope;
        if(selected is not null && (selected.Start,selected.End,selected.Prefix,selected.Gateway,selected.Dns)==(start,end,prefix,gateway,dns))
        {
            Feedback.Text="The scope is already configured with these settings.";return;
        }
        Apply(()=>{
            if(selected is null)services.AddScope(server,start,end,prefix,gateway,dns);
            else services.EditScope(server,selected,start,end,prefix,gateway,dns);
            RefreshScopeRows(true,start);
        },"IPv4 scope applied.",true);
    }

    void SaveExclusionsClick(object sender,RoutedEventArgs e)
    {
        if(!server.Online||ScopeList.SelectedItem is not ScopeRow row)return;
        Apply(()=>{
            var ranges=new List<DhcpExclusion>();
            foreach(var line in ScopeExclusions.Text.Split('\n',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries))
            {
                var parts=line.Split('-',StringSplitOptions.TrimEntries);
                if(parts.Length>2||parts.Any(string.IsNullOrEmpty))
                    throw new InvalidOperationException("Use one IPv4 address or start - end range per line.");
                ranges.Add(new(parts[0],parts[^1]));
            }
            services.SetScopeExclusions(server,row.Scope,ranges);
        },"DHCP exclusions saved.",true);
    }

    void CommandKey(object sender,KeyEventArgs e)
    {
        if(e.Key==Key.Enter){RunClick(sender,e);e.Handled=true;return;}
        e.Handled=TryRecall(e.Key,Keyboard.Modifiers);
    }
    bool TryRecall(Key key,ModifierKeys modifiers)
    {
        if(modifiers!=ModifierKeys.None || key is not (Key.Up or Key.Down))return false;
        var text=key==Key.Up?history.Previous(Command.Text):history.Next(Command.Text);
        Command.Text=text;
        Command.CaretIndex=text.Length;
        return true;
    }
    void HelpClick(object sender,RoutedEventArgs e)=>Append(LabShell.Help);
    void RunClick(object sender,RoutedEventArgs e)
    {
        if(!server.Online)return;
        var line=Command.Text.Trim();Command.Clear();
        history.Record(line);
        if(line.Length==0)return;
        var previousScopes=server.Server.DhcpScopes.ToArray();
        var output=shell.Run(server,line);
        var echo=LabShell.IsSecret(line)?"[credential command hidden]":line;
        Append($"{Prompt.Text} {echo}{Environment.NewLine}{output}");
        // Updating roles should not overwrite an unrelated unsaved DHCP form.
        Refresh(!previousScopes.SequenceEqual(server.Server.DhcpScopes));
        Command.Focus();
    }
    void Append(string text)
    {
        if(Transcript.Text.Length>20000)Transcript.Text=Transcript.Text[^10000..];
        Transcript.AppendText(Environment.NewLine+text);Transcript.ScrollToEnd();
    }

    // Host button only. EITS does not register a Ctrl+Alt+Del hook on the real Windows desktop.
    void SendSecureAttentionClick(object sender,RoutedEventArgs e)
    {
        LockPrompt.Visibility=Visibility.Collapsed;
        ServerSignIn.Visibility=Visibility.Visible;
        RefreshSignInHint();
        ServerUser.Focus();
    }
    void ServerUserChanged(object sender,TextChangedEventArgs e)=>RefreshSignInHint();
    void RefreshSignInHint()
    {
        var parsed=ServerLogonName.Parse(ServerUser.Text,server);
        var target=parsed.SignInTo.Length==0?server.Name:parsed.SignInTo;
        ServerSignInTo.Text="Sign in to: "+target;
    }
    void AdministratorTileClick(object sender,RoutedEventArgs e)
    {
        ServerUser.Text=@".\Administrator";
        ServerPassword.Password="";
        ServerSignInError.Text="";
        ServerPassword.Focus();
    }
    void OtherUserTileClick(object sender,RoutedEventArgs e)
    {
        ServerUser.Text="";
        ServerPassword.Password="";
        ServerSignInError.Text="";
        ServerUser.Focus();
    }
    void ServerSignInClick(object sender,RoutedEventArgs e)
    {
        try
        {
            services.SignInConsole(server,ServerUser.Text,ServerPassword.Password);
            ServerPassword.Password="";
            ServerLock.Visibility=Visibility.Collapsed;
            Refresh(true);
            if(WindowsRights.TierOf(lab,server)==SessionTier.Administrator)
                OpenTool(OverviewTab);
        }
        catch(InvalidOperationException ex)
        {
            ServerSignInError.Text=ex.Message;
            ServerPassword.Password="";
        }
    }
    // A window opens locked even when the server already has a session. A wrong password from that lock screen,
    // for a local or a domain name, must clear the password box and keep the existing session exactly as it was.
    internal void SmokeWrongPasswordKeepsSession(string domainUser)
    {
        static void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var session=server.DesktopSessionId;var signedIn=server.SignedIn;var role=server.LocalRole;
        if(session==Guid.Empty||ServerLock.Visibility!=Visibility.Visible)
            throw new InvalidOperationException("The wrong-password smoke needs a locked server with a session.");
        Click(SendSecureAttention);
        foreach(var (tile,user) in new[]{(OtherUserTile,domainUser),(AdministratorTile,@".\Administrator")})
        {
            Click(tile);
            if(tile==OtherUserTile)ServerUser.Text=domainUser;
            if(ServerUser.Text!=user)throw new InvalidOperationException($"The sign-in screen did not select {user}.");
            ServerPassword.Password="not-the-password";
            Click(ServerSignInButton);
            if(ServerPassword.Password.Length!=0||ServerSignInError.Text!=WindowsServices.IncorrectSignIn
                ||ServerLock.Visibility!=Visibility.Visible||ServerSignIn.Visibility!=Visibility.Visible)
                throw new InvalidOperationException($"A wrong password for {user} left the password box filled or left the sign-in screen.");
            if(server.DesktopSessionId!=session||server.SignedIn!=signedIn||server.LocalRole!=role)
                throw new InvalidOperationException($"A wrong password for {user} changed the existing server session.");
        }
    }
    internal void SmokeElevationPerSession(string adminUser,string adminPassword,string standardUser,string standardPassword)
    {
        static void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        static void Pick(MenuItem item)=>item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        static void Fail(string message)=>throw new InvalidOperationException(message);
        // A Domain Admins sign-in offers Server Manager with Yes/No, and one Yes covers this session's tools.
        Click(SendSecureAttention);Click(OtherUserTile);
        ServerUser.Text=adminUser;ServerPassword.Password=adminPassword;Click(ServerSignInButton);
        if(ServerLock.Visibility!=Visibility.Collapsed||UacPrompt.Visibility!=Visibility.Visible
            ||UacProgram.Text!="Server Manager"||UacConsent.Visibility!=Visibility.Visible)
            Fail("A Domain Admins sign-in did not offer Server Manager with a Yes/No prompt.");
        Click(UacYes);
        if(WorkspaceTabs.Visibility!=Visibility.Visible||WorkspaceTabs.SelectedItem!=OverviewTab)
            Fail("Approving the Domain Admins prompt did not open Server Manager.");
        Pick(StartDns);
        if(UacPrompt.Visibility==Visibility.Visible||WorkspaceTabs.SelectedItem!=DnsTab)
            Fail("A second tool asked again in the same approved session.");
        // A standard user's new session asks again, for administrator credentials, and refuses the user's own.
        services.SignInConsole(server,standardUser,standardPassword);Refresh(true);
        var session=server.DesktopSessionId;var signedIn=server.SignedIn;
        Pick(StartManager);
        if(UacPrompt.Visibility!=Visibility.Visible||UacCredentials.Visibility!=Visibility.Visible||UacConsent.Visibility!=Visibility.Collapsed)
            Fail("After a standard sign-in, Server Manager did not ask for administrator credentials.");
        if(!UacNotice.Text.StartsWith("Simulation only",StringComparison.Ordinal)||!UacNotice.Text.Contains("real computer",StringComparison.Ordinal))
            Fail("The credential prompt did not say it is a lab-only simulation.");
        UacUser.Text=standardUser;UacPassword.Password=standardPassword;Click(UacSubmit);
        if(UacError.Text!=WindowsServices.IncorrectSignIn||UacPassword.Password.Length!=0||UacPrompt.Visibility!=Visibility.Visible
            ||server.DesktopSessionId!=session||server.SignedIn!=signedIn)
            Fail("A standard user's own credentials passed the server UAC prompt or changed the session.");
        UacUser.Text=adminUser;UacPassword.Password=adminPassword;Click(UacSubmit);
        if(UacPrompt.Visibility!=Visibility.Collapsed||WorkspaceTabs.SelectedItem!=OverviewTab
            ||server.DesktopSessionId!=session||server.SignedIn!=signedIn)
            Fail("Administrator credentials did not open Server Manager for the standard session, or changed it.");
        // Signing out ends the approval: the next session is asked again.
        WorkstationAccounts.SignOut(server);
        services.SignInConsole(server,standardUser,standardPassword);Refresh(true);
        Pick(StartManager);
        if(UacPrompt.Visibility!=Visibility.Visible||UacCredentials.Visibility!=Visibility.Visible)
            Fail("An approval survived sign-out.");
        Click(UacNo);
        if(UacPrompt.Visibility!=Visibility.Collapsed||UacPassword.Password.Length!=0)
            Fail("Declining the server UAC prompt left it open or kept the password.");
    }
    internal void Smoke()
    {
        static void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(ServerLock.Visibility!=Visibility.Visible||SendSecureAttention.Content as string!="Send Ctrl+Alt+Del")
            throw new InvalidOperationException("The server lock screen did not offer Send Ctrl+Alt+Del.");
        Click(SendSecureAttention);
        if(ServerSignIn.Visibility!=Visibility.Visible||LockPrompt.Visibility!=Visibility.Collapsed)
            throw new InvalidOperationException("Send Ctrl+Alt+Del did not open server sign-in.");
        Click(AdministratorTile);
        if(ServerUser.Text!=@".\Administrator"||!ServerSignInTo.Text.EndsWith(server.Name,StringComparison.Ordinal))
            throw new InvalidOperationException("The Administrator tile did not select the local account.");
        ServerPassword.Password="not-the-password";
        Click(ServerSignInButton);
        if(ServerLock.Visibility!=Visibility.Visible||ServerSignIn.Visibility!=Visibility.Visible
            ||ServerSignInError.Text!=WindowsServices.IncorrectSignIn||ServerPassword.Password.Length!=0
            ||server.LocalRole!=LocalPcRole.None||server.SignedIn.Length!=0||server.DesktopSessionId!=Guid.Empty)
            throw new InvalidOperationException("A wrong server password changed the session or left the sign-in screen.");
        ServerPassword.Password=WorkstationAccounts.PracticePassword;
        Click(ServerSignInButton);
        if(ServerLock.Visibility!=Visibility.Collapsed||server.LocalRole!=LocalPcRole.Administrator||server.SignedIn.Length!=0)
            throw new InvalidOperationException("Local administrator sign-in did not open the server desktop.");
        if(UacPrompt.Visibility!=Visibility.Visible||UacProgram.Text!="Server Manager")
            throw new InvalidOperationException("An administrator sign-in did not offer Server Manager.");
        Click(UacNo);
        if(WorkspaceTabs.Visibility!=Visibility.Collapsed||DesktopSurface.Visibility!=Visibility.Visible)
            throw new InvalidOperationException("Declining the automatic Server Manager prompt left the dashboard open.");
        if(!Overview.Text.Contains(server.Network.IPv4,StringComparison.Ordinal) || !Overview.Text.Contains("Active Directory",StringComparison.Ordinal))
            throw new InvalidOperationException("Server dashboard is missing addressing and roles.");
        if(DesktopSurface.Visibility!=Visibility.Visible || WorkspaceTabs.Visibility!=Visibility.Collapsed)
            throw new InvalidOperationException("The server workspace did not start on the simulated desktop.");
        Click(StartButton);
        if(!StartMenu.IsOpen)
            throw new InvalidOperationException("Server Start did not open the launcher.");
        StartMenu.ApplyTemplate();
        if(StartMenu.Template.FindName("StartMenuSurface",StartMenu) is not Border surface ||
           surface.Background is not System.Windows.Media.SolidColorBrush background ||
           background.Color != System.Windows.Media.Color.FromRgb(0x14,0x2B,0x4C) ||
           surface.Child is not ScrollViewer { Content: ItemsPresenter })
            throw new InvalidOperationException("Server Start did not use the full-width dark menu surface.");
        var session=server.DesktopSessionId;
        var beforeRecords=server.Server.Records.Count;
        StartManager.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        if(UacPrompt.Visibility!=Visibility.Visible||UacProgram.Text!="Server Manager"||UacConsent.Visibility!=Visibility.Visible
            ||!UacNotice.Text.StartsWith("Simulation only",StringComparison.Ordinal))
            throw new InvalidOperationException("Server Manager did not ask for simulated administrator consent.");
        Click(UacNo);
        if(UacPrompt.Visibility!=Visibility.Collapsed||WorkspaceTabs.Visibility!=Visibility.Collapsed
            ||server.DesktopSessionId!=session||server.Server.Records.Count!=beforeRecords)
            throw new InvalidOperationException("Declining UAC opened Server Manager or changed the lab.");
        StartManager.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Click(UacYes);
        if(StartMenu.IsOpen || WorkspaceTabs.SelectedItem!=OverviewTab || WorkspaceTabs.Visibility!=Visibility.Visible
            ||server.DesktopSessionId!=session)
            throw new InvalidOperationException("Start did not open the Server Manager dashboard.");
        SmokeDashboardChrome();
        StartDns.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        if(WorkspaceTabs.SelectedItem!=DnsTab)
            throw new InvalidOperationException("Start did not open DNS Manager.");
        Click(EnableDns);
        Click(NewHost);
        if(NewHostDialog.Visibility!=Visibility.Visible)
            throw new InvalidOperationException("New Host did not open.");
        RecordType.SelectedIndex=1;
        RecordName.Text="workspace.corp.test";RecordAddress.Text=server.Network.IPv4;
        var hosts=server.Server.Records.Count;
        Click(AddRecord);
        if(server.Server.Records.Count!=hosts||!NewHostFeedback.Text.Contains("AAAA",StringComparison.Ordinal))
            throw new InvalidOperationException("An AAAA host accepted an IPv4 address.");
        RecordType.SelectedIndex=0;Click(AddRecord);
        if(NewHostDialog.Visibility!=Visibility.Collapsed||!server.Server.Records.Any(r=>r.Name=="workspace.corp.test"&&r.Address==server.Network.IPv4))
            throw new InvalidOperationException("DNS Manager did not add the A record and close New Host.");
        Click(NewHost);
        RecordName.Text="cancelled.corp.test";RecordAddress.Text="2001:db8::1";RecordType.SelectedIndex=1;
        Click(CancelNewHost);
        if(NewHostDialog.Visibility!=Visibility.Collapsed||server.Server.Records.Count!=hosts+1)
            throw new InvalidOperationException("Cancelling New Host changed the DNS records.");
        Click(NewHost);
        if(RecordName.Text.Length!=0||RecordAddress.Text.Length!=0||RecordType.SelectedIndex!=0)
            throw new InvalidOperationException("New Host kept a cancelled draft.");
        RecordName.Text="ipv6.corp.test";RecordAddress.Text="2001:db8::1";RecordType.SelectedIndex=1;
        Click(AddRecord);
        if(NewHostDialog.Visibility!=Visibility.Collapsed||!server.Server.Records.Any(r=>r.Name=="ipv6.corp.test"&&r.Address=="2001:db8::1"))
            throw new InvalidOperationException("DNS Manager did not add the AAAA record.");
        WorkspaceTabs.SelectedItem=ConsoleTab;
        Command.Text="Get-DnsServerResourceRecord";Click(RunButton);
        if(!Transcript.Text.Contains("workspace.corp.test",StringComparison.Ordinal) || !DnsRecords.Text.Contains("workspace.corp.test",StringComparison.Ordinal))
            throw new InvalidOperationException("The server console could not read the DNS record added through the form.");
        Command.Text="user add alice Users never-print-this";Click(RunButton);
        if(Transcript.Text.Contains("never-print-this",StringComparison.Ordinal) ||
           !Transcript.Text.Contains("[credential command hidden]",StringComparison.Ordinal))
            throw new InvalidOperationException("The server console exposed a lab credential.");
        void Recall(Key key,string expected)
        {
            var source=PresentationSource.FromVisual(this)
                ?? throw new InvalidOperationException("Server workspace has no input source.");
            var args=new KeyEventArgs(Keyboard.PrimaryDevice,source,0,key){RoutedEvent=Keyboard.PreviewKeyDownEvent};
            Command.RaiseEvent(args);
            if(!args.Handled || Command.Text!=expected || Command.CaretIndex!=expected.Length)
                throw new InvalidOperationException($"Server history failed to handle {key} safely.");
        }
        Command.Text="Get-DnsServer";
        Recall(Key.Up,"Get-DnsServerResourceRecord");
        Recall(Key.Down,"Get-DnsServer");
        Command.Text="  SiGnIn sample \"never-recall-draft\"";
        Recall(Key.Up,"Get-DnsServerResourceRecord");
        Recall(Key.Down,"");
        if(TryRecall(Key.Up,ModifierKeys.Shift))
            throw new InvalidOperationException("Server history captured modified arrow keys.");
        FirstAddress.Text="10.77.30.100";LastAddress.Text="10.77.30.120";ScopePrefix.Text="24";ScopeDns.Text=server.Network.IPv4;
        Click(ApplyScope);
        if(server.Server.Scope is not {Start:"10.77.30.100",End:"10.77.30.120"} ||
           !Overview.Text.Contains("Configured · 1 scope(s) · 0 lease(s)",StringComparison.Ordinal))
            throw new InvalidOperationException("The new DHCP scope did not appear in the overview.");
        if(LeaseList.Text!="No address leases in this scope.")
            throw new InvalidOperationException("A new scope did not open with an empty lease list.");
        ScopeExclusions.Text="10.77.30.100 - 10.77.30.101";
        Click(SaveExclusions);
        if(server.Server.Scope?.Exclusions?.Single() is not {Start:"10.77.30.100",End:"10.77.30.101"})
            throw new InvalidOperationException("The selected DHCP scope didn’t save its exclusions.");
        var client=lab.Add(DeviceKind.Computer,10,10);
        services.ReserveAddress(server,client,"10.77.30.110");
        Refresh(true);
        if(!LeaseList.Text.Contains("10.77.30.110",StringComparison.Ordinal)||!LeaseList.Text.Contains(client.Name,StringComparison.Ordinal)
            ||!LeaseList.Text.Contains("reservation",StringComparison.Ordinal))
            throw new InvalidOperationException("Address leases did not show the reservation.");
        NewScopeClick(this,new RoutedEventArgs());
        FirstAddress.Text="10.77.31.100";LastAddress.Text="10.77.31.120";ScopePrefix.Text="24";
        ScopeGateway.Text="10.77.31.1";ScopeDns.Text=server.Network.IPv4;
        Click(ApplyScope);
        if(ScopeList.Items.Count!=2 || ScopeList.SelectedItem is not ScopeRow {Scope.Start:"10.77.31.100"})
            throw new InvalidOperationException("The remote DHCP scope did not appear or select in the server UI.");
        if(LeaseList.Text!="No address leases in this scope.")
            throw new InvalidOperationException("The new remote scope showed another scope's leases.");
        ScopeList.SelectedIndex=0;
        if(FirstAddress.Text!="10.77.30.100" || ScopeExclusions.Text!="10.77.30.100 - 10.77.30.101")
            throw new InvalidOperationException("Selecting the local DHCP scope did not load its edit fields and exclusions.");
        if(!LeaseList.Text.Contains("10.77.30.110",StringComparison.Ordinal))
            throw new InvalidOperationException("Selecting the local DHCP scope did not show its leases.");
        ScopeList.SelectedIndex=1;
        if(LeaseList.Text!="No address leases in this scope." || ScopeExclusions.Text.Length!=0)
            throw new InvalidOperationException("Switching scopes kept the previous scope's leases or exclusions.");
        ScopeList.SelectedIndex=0;

        if(!DnsRole.Text.Contains("Configured") || !DhcpRole.Text.Contains("Configured"))
            throw new InvalidOperationException("Server Manager role cards did not reflect the configured services.");
        StartEvents.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        if(WorkspaceTabs.SelectedItem!=EventTab ||
           !ServerEvents.Text.Contains("workspace.corp.test",StringComparison.Ordinal))
            throw new InvalidOperationException("Event Viewer did not show the DNS management event.");
        SetServerPower(false);
        if(server.Online || AddRecord.IsEnabled || !DnsRole.Text.Contains("Offline") ||
           !ServerEvents.Text.Contains("Simulated server is off",StringComparison.Ordinal))
            throw new InvalidOperationException("The lab-only shutdown did not update service status or disable editing.");
        SetServerPower(true);
        if(!server.Online || !AddRecord.IsEnabled)
            throw new InvalidOperationException("Simulated power on did not re-enable server management.");
        var applied=server.Server.Scope;
        ScopePrefix.Text="99";Click(ApplyScope);
        if(!ReferenceEquals(applied,server.Server.Scope))
            throw new InvalidOperationException("The DHCP form accepted an invalid prefix.");
        // S06: Manage > Add Roles and Features. Cancel or Esc on any page leaves the lab as it was;
        // Install promotes through the same CreateDomain path the old Promote server button used.
        WorkspaceTabs.SelectedItem=OverviewTab;
        if(!AddRolesFeatures.IsEnabled||AddRolesFeatures.Content as string!="Add _Roles and Features")
            throw new InvalidOperationException("Server Manager did not offer Manage > Add Roles and Features.");
        var beforeWizard=Persistence.Encode(lab);
        foreach(var (stop,escape) in new[]{(AddRolesPage.BeforeYouBegin,true),(AddRolesPage.ServerRoles,false),
                    (AddRolesPage.AdDs,true),(AddRolesPage.Confirmation,true),(AddRolesPage.Confirmation,false)})
        {
            RunAddRolesWizard(w=>w.SmokeCancelAt(stop,"corp.test",escape));
            if(Persistence.Encode(lab)!=beforeWizard||server.Server.Directory is not null)
                throw new InvalidOperationException($"Cancelling Add Roles and Features on {stop} changed the lab.");
        }
        RunAddRolesWizard(w=>w.SmokeInstall("corp.test"));
        SmokeFreshServerDnsAndDhcp();
        if(server.Server.Directory?.Name!="corp.test" || !AddRolesFeatures.IsEnabled ||
            !DirectoryRole.Text.Contains("corp.test",StringComparison.OrdinalIgnoreCase)||
            !Feedback.Text.Contains("installation succeeded",StringComparison.Ordinal))
            throw new InvalidOperationException("Add Roles and Features did not promote the simulated domain controller.");
        services.AddUser(server,"std1","Users","Standard-1!");
        var records=server.Server.Records.Count;
        var signedIn=server.SignedIn;
        try
        {
            server.SignedIn="std1";Refresh();
            if(!DnsStatus.Text.Contains(server.Network.IPv4,StringComparison.Ordinal)||
               !DnsStatus.Text.Contains("cannot edit DNS",StringComparison.Ordinal))
                throw new InvalidOperationException("Server DNS did not show the IPv4 address and the current permission.");
            WorkspaceTabs.SelectedItem=DnsTab;
            Click(NewHost);
            RecordName.Text="denied.corp.test";RecordAddress.Text="10.77.30.50";
            Click(AddRecord);
            if(server.Server.Records.Count!=records||Feedback.Text!=WindowsRights.ServerDnsRefusal
               ||AccessDenied.Visibility!=Visibility.Visible||AccessDeniedTitle.Text!=WindowsRights.AccessDeniedTitle
               ||AccessDeniedDetail.Text!=WindowsRights.ServerDnsRefusal)
                throw new InvalidOperationException("A standard sign-in added a DNS record or hid the refusal.");
            Click(AccessDeniedClose);
            if(AccessDenied.Visibility!=Visibility.Collapsed||server.Server.Records.Count!=records)
                throw new InvalidOperationException("Closing Access denied changed the DNS records.");
            Command.Text="dns add denied-console.corp.test 10.77.30.51";Click(RunButton);
            if(server.Server.Records.Count!=records||!Transcript.Text.Contains(WindowsRights.ServerDnsRefusal,StringComparison.Ordinal))
                throw new InvalidOperationException("The server console did not refuse the same DNS change.");
        }
        finally{server.SignedIn=signedIn;Refresh();}
    }

    void SmokeFreshServerDnsAndDhcp()
    {
        var fresh=lab.Add(DeviceKind.Server,80,80);
        fresh.Network.IPv4="10.8.0.10";fresh.Network.Prefix4=24;
        if(fresh.Server.Scope is not null||fresh.Server.DnsEnabled||fresh.Server.Directory is not null||fresh.Server.DhcpScopes.Any())
            throw new InvalidOperationException("The fresh server already had a role.");
        var desk=new ServerWindow(lab,fresh);
        try
        {
            desk.Show();
            var before=Persistence.Encode(lab);
            desk.RunAddRolesWizard(w=>w.SmokeRejectInvalidScopeBeforeInstall("fresh.test"));
            if(Persistence.Encode(lab)!=before||fresh.Server.Directory is not null||fresh.Server.DnsEnabled||fresh.Server.Scope is not null)
                throw new InvalidOperationException("A blocked multi-role install changed the fresh server.");
            desk.RunAddRolesWizard(w=>w.SmokeInstallDnsAndDhcp("10.8.0.50","10.8.0.80","24"));
            if(!fresh.Server.DnsEnabled||fresh.Server.Directory is not null||fresh.Server.Scope?.Start!="10.8.0.50"||fresh.Server.Scope.End!="10.8.0.80")
                throw new InvalidOperationException("DNS and DHCP did not install on a server that had no scope.");
        }
        finally{desk.Close();}
    }

    void SmokeDashboardChrome()
    {
        static void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(DashboardBreadcrumb.Text!=ServerManagerDashboard.Breadcrumb(ServerManagerPage.Dashboard)
           ||DashboardPage.Visibility!=Visibility.Visible)
            throw new InvalidOperationException("Server Manager did not open on the Dashboard breadcrumb.");
        var roles=DashboardRoleNav.Children.OfType<Button>().Select(AutomationProperties.GetName).ToArray();
        if(roles.Length!=1||roles[0]!="File and Storage Services"||!((DashboardRoleNav.Children[0] as Button)?.Content as string)!.Contains('▸'))
            throw new InvalidOperationException("A server with no extra roles showed more than File and Storage Services.");
        if(SharesEvents.Content as string!="Events  Not simulated"||(SharesEvents.Foreground as System.Windows.Media.SolidColorBrush)?.Color==((System.Windows.Media.SolidColorBrush)FindResource("SmAlert")).Color)
            throw new InvalidOperationException("File and Storage Services showed a fabricated event count.");
        if(!RolesSummary.Text.Contains("Roles: 1",StringComparison.Ordinal)||!RolesSummary.Text.Contains("Servers total: 1",StringComparison.Ordinal))
            throw new InvalidOperationException("The role summary did not count this server.");
        var tools=DashboardTools.Items.OfType<MenuItem>().Select(i=>i.Header as string).ToArray();
        if(tools.Contains("DNS Manager")==false||tools.Any(t=>t!.Contains("cloud",StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Tools did not list only the simulated consoles.");
        var before=Persistence.Encode(lab);
        Click(AddOtherServers);
        Click(CreateServerGroup);
        Click(ConnectCloud);
        if(Persistence.Encode(lab)!=before)
            throw new InvalidOperationException("A Quick Start item that is not simulated changed the lab.");
        if(!Feedback.Text.Contains("Not simulated",StringComparison.OrdinalIgnoreCase)
           ||!Feedback.Text.Contains("Nothing was changed",StringComparison.Ordinal))
            throw new InvalidOperationException("A Quick Start item that is not simulated did not say so.");
        Click(NavLocalServer);
        if(DashboardBreadcrumb.Text!=ServerManagerDashboard.Breadcrumb(ServerManagerPage.LocalServer)
           ||LocalServerPage.Visibility!=Visibility.Visible||!Overview.Text.Contains(server.Network.IPv4,StringComparison.Ordinal))
            throw new InvalidOperationException("Local Server did not show this server's properties.");
        Click(NavAllServers);
        if(!AllServersList.Text.Contains(server.Name,StringComparison.Ordinal)||!AllServersList.Text.Contains(ServerManagerDashboard.NotSimulated,StringComparison.Ordinal))
            throw new InvalidOperationException("All Servers invented servers or a health score.");
        Click(NavDashboard);
        if(DashboardPage.Visibility!=Visibility.Visible||!DashboardBreadcrumb.Text.Contains("Dashboard",StringComparison.Ordinal))
            throw new InvalidOperationException("Dashboard navigation did not return to the dashboard.");
    }

    internal void RunAddRolesWizard(Action<AddRolesWizardWindow> drive)
    {
        bool done=false;Exception? failure=null;
        var pending=Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,new Action(()=>{
            if(OwnedWindows.OfType<AddRolesWizardWindow>().SingleOrDefault() is not {} wizard)return;
            try{drive(wizard);done=true;}
            catch(Exception e){failure=e;}
            finally{if(wizard.IsVisible)wizard.Close();}
        }));
        AddRolesFeatures.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(!done){pending.Abort();throw new InvalidOperationException("Add Roles and Features did not pass the server smoke.",failure);}
    }

    internal void SmokeManagementLinks()
    {
        services.AddUser(server,"smoke-user","Users","SimulatedOnly!");
        if(StartDirectory.Visibility!=Visibility.Visible || StartGroupPolicy.Visibility!=Visibility.Visible)
            throw new InvalidOperationException("Server Start did not expose both management tools.");
        Verify<DirectoryWindow>(StartDirectory,w=>{MainWindow.SmokeWorkspaceContrast(w);w.Smoke();});
        Verify<GroupPolicyWindow>(StartGroupPolicy,w=>MainWindow.SmokeWorkspaceContrast(w,"LinkOu","ClientPicker"));
        GroupPolicyWindow.RunUiSmoke();

        void Verify<T>(MenuItem command,Action<T> check) where T:Window
        {
            bool found=false;Exception? failure=null;
            var pending=Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,new Action(()=>{
                if(OwnedWindows.OfType<T>().SingleOrDefault() is not {} child)return;
                try{check(child);found=true;}
                catch(Exception e){failure=e;}
                finally{child.Close();}
            }));
            command.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            if(!found){pending.Abort();throw new InvalidOperationException("Server Start could not open "+typeof(T).Name+".",failure);}
        }
    }

}
