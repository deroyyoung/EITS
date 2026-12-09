using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Eits.Core;

namespace Eits.Desktop;

/// <summary>
/// Standalone Add Roles and Features Wizard (approved mockup S06). Pages edit an <see cref="AddRolesWizard"/> draft;
/// only Install touches the lab, through the same <see cref="WindowsServices"/> calls as before. Cancel at any page
/// closes the wizard and changes nothing.
/// </summary>
public partial class AddRolesWizardWindow : Window
{
    readonly AddRolesWizard wizard;
    readonly WindowsServices services;
    readonly Dictionary<SimulatedRole,CheckBox> roleBoxes=[];
    const double NarrowWidth=640;

    public AddRolesWizardWindow(LabState lab,Device server,WindowsServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        wizard=new AddRolesWizard(lab,server);
        this.services=services;
        InitializeComponent();
        var fqdn=server.Server.Directory is {} d?$"{server.Name}.{d.Name}":server.Name;
        DestinationServer.Text=fqdn;
        ServerPoolRow.Text=$"{fqdn}   ·   {(server.Network.IPv4.Length>0?server.Network.IPv4:"No IPv4 address")}   ·   Microsoft Windows Server 2022 (simulated)   ·   {(server.Online?"Online":"Offline")}";
        BuildRoles();
        WizardScopeStart.TextChanged+=(_,_)=>wizard.ScopeStart=WizardScopeStart.Text;
        WizardScopeEnd.TextChanged+=(_,_)=>wizard.ScopeEnd=WizardScopeEnd.Text;
        WizardScopePrefix.TextChanged+=(_,_)=>wizard.ScopePrefix=WizardScopePrefix.Text;
        WizardScopeGateway.TextChanged+=(_,_)=>wizard.ScopeGateway=WizardScopeGateway.Text;
        WizardScopeDns.TextChanged+=(_,_)=>wizard.ScopeDns=WizardScopeDns.Text;
        WizardDomainName.TextChanged+=(_,_)=>wizard.DomainName=WizardDomainName.Text;
        ShowPage();
        Loaded+=(_,_)=>{ApplyWidth(ActualWidth);FocusPage();};
    }

    /// <summary>The results of Install, or empty when the wizard was cancelled.</summary>
    public IReadOnlyList<AddRolesResult> Results=>wizard.Results;

    void BuildRoles()
    {
        foreach(var row in AddRolesWizard.Roles)
        {
            var installed=row.Role is {} r && wizard.IsInstalled(r);
            var box=new CheckBox
            {
                Content=installed?$"{row.Name} (Installed)":row.Name,
                IsChecked=installed,
                IsEnabled=wizard.CanSelect(row.Role),
                Margin=new Thickness(0,3,0,3),
            };
            if(!box.IsEnabled)
            {
                box.ToolTip=row.Description;
                ToolTipService.SetShowOnDisabled(box,true);
            }
            AutomationProperties.SetHelpText(box,row.Description);
            box.GotKeyboardFocus+=(_,_)=>RoleDescription.Text=row.Description;
            box.MouseEnter+=(_,_)=>RoleDescription.Text=row.Description;
            if(row.Role is {} role && box.IsEnabled)
            {
                roleBoxes[role]=box;
                box.Checked+=(_,_)=>{wizard.Select(role,true);RoleDescription.Text=row.Description;ShowPage(false);};
                box.Unchecked+=(_,_)=>{wizard.Select(role,false);ShowPage(false);};
            }
            RoleList.Children.Add(box);
        }
        RoleDescription.Text=AddRolesWizard.Roles.First(x=>x.Role==SimulatedRole.Dns).Description;
    }

    static string Heading(AddRolesPage page)=>page switch
    {
        AddRolesPage.BeforeYouBegin=>"Before you begin",
        AddRolesPage.InstallationType=>"Select installation type",
        AddRolesPage.ServerSelection=>"Select destination server",
        AddRolesPage.ServerRoles=>"Select server roles",
        AddRolesPage.Features=>"Select features",
        AddRolesPage.DnsServer=>"DNS Server",
        AddRolesPage.DhcpServer=>"DHCP Server",
        AddRolesPage.AdDs=>"Active Directory Domain Services",
        AddRolesPage.Confirmation=>"Confirm installation selections",
        _=>"Installation progress",
    };

    FrameworkElement PagePanel(AddRolesPage page)=>page switch
    {
        AddRolesPage.BeforeYouBegin=>BeforeYouBeginPage,
        AddRolesPage.InstallationType=>InstallationTypePage,
        AddRolesPage.ServerSelection=>ServerSelectionPage,
        AddRolesPage.ServerRoles=>ServerRolesPage,
        AddRolesPage.Features=>FeaturesPage,
        AddRolesPage.DnsServer=>DnsServerPage,
        AddRolesPage.DhcpServer=>DhcpServerPage,
        AddRolesPage.AdDs=>AdDsPage,
        AddRolesPage.Confirmation=>ConfirmationPage,
        _=>ResultsPage,
    };

    void ShowPage(bool clearProblem=true)
    {
        foreach(var page in Enum.GetValues<AddRolesPage>())
            PagePanel(page).Visibility=page==wizard.Page?Visibility.Visible:Visibility.Collapsed;
        PageHeading.Text=Heading(wizard.Page);
        var pages=wizard.Pages;
        var index=pages.IndexOf(wizard.Page);
        StepCounter.Text=$"Step {index+1} of {pages.Count} · {AddRolesWizard.Title(wizard.Page)}";
        StepList.Children.Clear();
        for(var i=0;i<pages.Count;i++)
        {
            var page=pages[i];
            var current=page==wizard.Page;
            var link=new Button
            {
                Content=AddRolesWizard.Title(page),
                Style=(Style)FindResource("StepLink"),
                IsEnabled=!wizard.Installed && i<index || current,
                FontWeight=current?FontWeights.SemiBold:FontWeights.Normal,
                BorderBrush=(System.Windows.Media.Brush)FindResource("Accent"),
                BorderThickness=new Thickness(current?3:0,0,0,0),
                Tag=page,
            };
            if(current)link.Foreground=(System.Windows.Media.Brush)FindResource("Text");
            AutomationProperties.SetName(link,$"{AddRolesWizard.Title(page)}{(current?" (current page)":i<index?" (completed)":"")}");
            link.Click+=(_,_)=>{if(link.Tag is AddRolesPage target && target!=wizard.Page){wizard.GoTo(target);ShowPage();FocusPage();}};
            StepList.Children.Add(link);
        }
        if(wizard.Page==AddRolesPage.Confirmation)
            ConfirmationList.Text=string.Join(Environment.NewLine,wizard.Summary())+Environment.NewLine+Environment.NewLine+
                $"Destination: {DestinationServer.Text}";
        if(wizard.Page==AddRolesPage.Results)
        {
            var ok=wizard.Results.Count>0&&wizard.Results.All(r=>r.Succeeded);
            ResultsSummary.Text=ok?$"Installation succeeded on {DestinationServer.Text}.":"Installation did not complete. Roles marked failed were not installed.";
            ResultsList.Text=string.Join(Environment.NewLine+Environment.NewLine,
                wizard.Results.Select(r=>$"{r.Role}{Environment.NewLine}{(r.Succeeded?"":"Failed: ")}{r.Detail}"));
        }
        PreviousButton.IsEnabled=wizard.CanGoBack;
        NextButton.IsEnabled=wizard.CanGoNext;
        InstallButton.IsEnabled=wizard.CanInstall;
        CancelButton.Content=wizard.Installed?"Close":"Cancel";
        AutomationProperties.SetName(CancelButton,wizard.Installed?"Close":"Cancel");
        if(clearProblem)SetProblem(null);
    }

    void SetProblem(string? problem)
    {
        WizardProblem.Text=problem??"";
        WizardProblem.Visibility=problem is null?Visibility.Collapsed:Visibility.Visible;
    }

    /// <summary>Put keyboard focus on the first useful control of the page, or on the main button.</summary>
    void FocusPage()
    {
        Control? target=wizard.Page switch
        {
            AddRolesPage.InstallationType=>RoleBasedInstall,
            AddRolesPage.ServerSelection=>ServerPoolChoice,
            AddRolesPage.ServerRoles=>roleBoxes.Values.FirstOrDefault(),
            AddRolesPage.DhcpServer=>WizardScopeStart,
            AddRolesPage.AdDs=>WizardDomainName,
            AddRolesPage.Results=>CancelButton,
            AddRolesPage.Confirmation=>InstallButton.IsEnabled?InstallButton:CancelButton,
            _=>null,
        };
        target??=NextButton.IsEnabled?NextButton:CancelButton;
        target.Focus();
    }

    void NextClick(object sender,RoutedEventArgs e)
    {
        if(!wizard.CanGoNext)return;
        var problem=wizard.Next();
        if(problem is not null){SetProblem(problem);return;}
        ShowPage();FocusPage();
    }
    void PreviousClick(object sender,RoutedEventArgs e)
    {
        if(!wizard.CanGoBack)return;
        wizard.Previous();ShowPage();FocusPage();
    }
    void InstallClick(object sender,RoutedEventArgs e)
    {
        if(!wizard.CanInstall)return;
        wizard.Install(services);
        if(wizard.BlockedReason is { } blocked)
        {
            ShowPage(clearProblem:false);
            SetProblem(blocked);
            return;
        }
        ShowPage();FocusPage();
    }
    void CancelClick(object sender,RoutedEventArgs e)=>Close();

    void WizardKey(object sender,KeyEventArgs e)
    {
        if(e.Key==Key.Escape){CancelClick(sender,e);e.Handled=true;return;}
        // Enter on a focused button, check box or radio button keeps its own meaning; elsewhere it is the default action.
        if(e.Key!=Key.Enter||Keyboard.Modifiers!=ModifierKeys.None||e.OriginalSource is ButtonBase)return;
        if(wizard.Installed)CancelClick(sender,e);
        else if(wizard.CanInstall)InstallClick(sender,e);
        else NextClick(sender,e);
        e.Handled=true;
    }

    void WizardSizeChanged(object sender,SizeChangedEventArgs e)=>ApplyWidth(e.NewSize.Width);

    /// <summary>In a narrow window the step list folds into a step counter and the role description moves below the list.</summary>
    void ApplyWidth(double width)
    {
        var narrow=width<NarrowWidth;
        StepColumn.Width=narrow?new GridLength(0):new GridLength(190);
        StepScroller.Visibility=narrow?Visibility.Collapsed:Visibility.Visible;
        StepCounter.Visibility=narrow?Visibility.Visible:Visibility.Collapsed;
        Grid.SetColumn(DestinationPanel,narrow?0:1);
        Grid.SetRow(DestinationPanel,narrow?1:0);
        DestinationPanel.HorizontalAlignment=narrow?HorizontalAlignment.Left:HorizontalAlignment.Right;
        DestinationPanel.Margin=narrow?new Thickness(0,6,0,0):new Thickness(12,2,0,0);
        foreach(var child in DestinationPanel.Children.OfType<FrameworkElement>())
            child.HorizontalAlignment=DestinationPanel.HorizontalAlignment;
        RoleDescriptionColumn.Width=narrow?new GridLength(0):new GridLength(1,GridUnitType.Star);
        Grid.SetColumn(RoleDescriptionPanel,narrow?0:1);
        Grid.SetRow(RoleDescriptionPanel,narrow?2:1);
        RoleDescriptionPanel.Margin=narrow?new Thickness(0,12,0,0):new Thickness(14,0,0,0);
    }

    internal bool IsNarrowLayout=>StepScroller.Visibility==Visibility.Collapsed;

    // ---- Desktop smoke (S06). Drives the real controls; WPF automation, not a visual check. ----
    static void Click(ButtonBase button)=>button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    void Press(UIElement target,Key key)=>
        target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(this),0,key){RoutedEvent=Keyboard.PreviewKeyDownEvent});
    static void Fail(string message)=>throw new InvalidOperationException("Add Roles and Features: "+message);
    CheckBox RoleBox(SimulatedRole role)=>roleBoxes.TryGetValue(role,out var box)&&box is not null?box:throw new InvalidOperationException("Add Roles and Features: "+role+" could not be selected.");

    void SmokeStart()
    {
        MainWindow.SmokeWorkspaceContrast(this);
        if(wizard.Page!=AddRolesPage.BeforeYouBegin||PreviousButton.IsEnabled||InstallButton.IsEnabled||!NextButton.IsEnabled
           ||PageHeading.Text!="Before you begin"||StepList.Children.Count!=wizard.Pages.Count)
            Fail("the wizard did not open on Before You Begin with only Next and Cancel.");
        if(!DestinationServer.Text.StartsWith(wizard.Server.Name,StringComparison.Ordinal))
            Fail("the destination server header does not name this server.");
    }

    void SmokeDrive(AddRolesPage stop,string domain)
    {
        for(var guard=0;wizard.Page!=stop;guard++)
        {
            if(guard>20)Fail("the wizard did not reach "+stop+".");
            if(wizard.Page==AddRolesPage.ServerRoles&&!wizard.SelectedRoles.Any())
            {
                Click(NextButton);
                if(wizard.Page!=AddRolesPage.ServerRoles||WizardProblem.Visibility!=Visibility.Visible)
                    Fail("Next on Server Roles with no role selected did not stay and explain.");
                var disabled=RoleList.Children.OfType<CheckBox>().Count(b=>!b.IsEnabled);
                if(disabled<AddRolesWizard.Roles.Count(r=>r.Role is null)+1)
                    Fail("roles that are not simulated or already installed could be selected.");
                if(!roleBoxes.TryGetValue(SimulatedRole.ActiveDirectory,out var adds))Fail("AD DS could not be selected.");
                if(!roleBoxes.Values.First().IsKeyboardFocused)Fail("Server Roles did not focus the first selectable role.");
                adds!.IsChecked=true;
                if(!wizard.Pages.Contains(AddRolesPage.AdDs)||!RoleDescription.Text.Contains("Active Directory",StringComparison.Ordinal))
                    Fail("selecting AD DS did not add its page and description.");
                continue;
            }
            if(wizard.Page==AddRolesPage.AdDs&&WizardDomainName.Text!=domain)
            {
                if(!WizardDomainName.IsKeyboardFocused)Fail("the AD DS page did not focus the domain name.");
                Press(WizardDomainName,Key.Enter);
                if(wizard.Page!=AddRolesPage.AdDs||WizardProblem.Visibility!=Visibility.Visible)
                    Fail("Enter with no domain name left the AD DS page.");
                WizardDomainName.Text=domain;
                Press(WizardDomainName,Key.Enter);
                continue;
            }
            Click(NextButton);
        }
    }

    /// <summary>Walk to <paramref name="stop"/>, then leave with Cancel or Esc. The caller checks the lab is unchanged.</summary>
    internal void SmokeCancelAt(AddRolesPage stop,string domain,bool escape)
    {
        SmokeStart();
        SmokeDrive(stop,domain);
        if(stop==AddRolesPage.Confirmation)
        {
            if(!InstallButton.IsEnabled||NextButton.IsEnabled||!ConfirmationList.Text.Contains(domain,StringComparison.Ordinal))
                Fail("Confirmation did not offer Install with the selected role.");
            Click(PreviousButton);
            if(wizard.Page!=AddRolesPage.AdDs||WizardDomainName.Text!=domain)Fail("Previous did not return to AD DS with the draft kept.");
            Click(NextButton);
            if(wizard.Page!=AddRolesPage.Confirmation)Fail("Next did not return to Confirmation.");
            var back=StepList.Children.OfType<Button>().First(b=>Equals(b.Tag,AddRolesPage.ServerRoles));
            Click(back);
            if(wizard.Page!=AddRolesPage.ServerRoles)Fail("the step list did not go back to Server Roles.");
        }
        if(escape)Press(this,Key.Escape);else Click(CancelButton);
        if(IsVisible)Fail((escape?"Esc":"Cancel")+" did not close the wizard.");
        if(Results.Count!=0)Fail("cancelling reported an installation.");
    }

    /// <summary>Install AD DS through the wizard and close it from Results. Also checks the narrow layout.</summary>
    internal void SmokeInstall(string domain)
    {
        SmokeStart();
        SmokeDrive(AddRolesPage.Confirmation,domain);
        var wide=Width;
        Width=MinWidth+20;UpdateLayout();
        if(!IsNarrowLayout||StepCounter.Visibility!=Visibility.Visible||!StepCounter.Text.Contains("Confirmation",StringComparison.Ordinal))
            Fail("a narrow window did not fold the step list into a step counter.");
        var root=(FrameworkElement)Content;
        foreach(var button in new[]{PreviousButton,NextButton,InstallButton,CancelButton})
        {
            var corner=button.TranslatePoint(new Point(button.ActualWidth,button.ActualHeight),root);
            if(button.ActualWidth<=0||corner.X>root.ActualWidth+0.5||corner.Y>root.ActualHeight+0.5)
                Fail($"{AutomationProperties.GetName(button)} is clipped in a narrow window.");
        }
        Width=wide;UpdateLayout();
        if(IsNarrowLayout)Fail("the step list did not come back in a wide window.");
        if(!InstallButton.IsKeyboardFocused)Fail("Confirmation did not focus Install.");
        Click(InstallButton);
        if(wizard.Page!=AddRolesPage.Results||!ResultsSummary.Text.StartsWith("Installation succeeded",StringComparison.Ordinal)
           ||!Equals(CancelButton.Content,"Close")||PreviousButton.IsEnabled||NextButton.IsEnabled||InstallButton.IsEnabled)
            Fail("Install did not finish on Results with only Close.");
        if(StepList.Children.OfType<Button>().Any(b=>b.IsEnabled&&!Equals(b.Tag,AddRolesPage.Results)))
            Fail("the step list still allowed going back after Install.");
        Press(ResultsList,Key.Enter);
        if(IsVisible)Fail("Enter on Results did not close the wizard.");
    }

    void DriveTo(AddRolesPage stop)
    {
        for(var guard=0;wizard.Page!=stop;guard++)
        {
            if(guard>20)Fail("the wizard did not reach "+stop+".");
            Click(NextButton);
        }
    }

    /// <summary>AD DS plus DHCP, with a scope the DHCP page accepts and AddScope refuses. Install must stay on Confirmation.</summary>
    internal void SmokeRejectInvalidScopeBeforeInstall(string domain)
    {
        SmokeStart();
        DriveTo(AddRolesPage.ServerRoles);
        RoleBox(SimulatedRole.ActiveDirectory).IsChecked=true;
        RoleBox(SimulatedRole.Dhcp).IsChecked=true;
        DriveTo(AddRolesPage.DhcpServer);
        if(!WizardScopeStart.IsKeyboardFocused)Fail("the DHCP page did not focus the first address.");
        WizardScopeStart.Text="10.8.0.200";WizardScopeEnd.Text="10.8.0.100";WizardScopePrefix.Text="24";
        Click(NextButton);
        if(wizard.Page!=AddRolesPage.AdDs)Fail("the DHCP page blocked a filled-in range that is only invalid as a scope.");
        WizardDomainName.Text=domain;
        Click(NextButton);
        if(wizard.Page!=AddRolesPage.Confirmation||!ConfirmationList.Text.Contains(domain,StringComparison.Ordinal))
            Fail("Confirmation did not list the multi-role selection.");
        Click(InstallButton);
        if(wizard.Installed||wizard.Page!=AddRolesPage.Confirmation||wizard.Results.Count!=0
           ||WizardProblem.Visibility!=Visibility.Visible||!WizardProblem.Text.Contains("did not start",StringComparison.Ordinal)
           ||!WizardProblem.Text.Contains("Invalid DHCP scope",StringComparison.Ordinal))
            Fail("Install with an invalid DHCP scope did not stay on Confirmation and explain that nothing started.");
        Click(CancelButton);
        if(IsVisible)Fail("Cancel did not close the wizard after a blocked install.");
    }

    /// <summary>DNS and DHCP only, on a server that has no scope yet.</summary>
    internal void SmokeInstallDnsAndDhcp(string start,string end,string prefix)
    {
        SmokeStart();
        DriveTo(AddRolesPage.ServerRoles);
        Click(NextButton);
        if(wizard.Page!=AddRolesPage.ServerRoles||WizardProblem.Visibility!=Visibility.Visible)
            Fail("Next on Server Roles with no role selected did not stay and explain.");
        if(RoleBox(SimulatedRole.ActiveDirectory).IsChecked==true)Fail("AD DS was selected on the DNS and DHCP install.");
        RoleBox(SimulatedRole.Dns).IsChecked=true;
        RoleBox(SimulatedRole.Dhcp).IsChecked=true;
        if(wizard.Pages.Contains(AddRolesPage.AdDs))Fail("selecting DNS and DHCP added the AD DS page.");
        DriveTo(AddRolesPage.DhcpServer);
        WizardScopeStart.Text=start;WizardScopeEnd.Text=end;WizardScopePrefix.Text=prefix;
        Press(WizardScopePrefix,Key.Enter);
        if(wizard.Page!=AddRolesPage.Confirmation||!ConfirmationList.Text.Contains(start,StringComparison.Ordinal))
            Fail("Enter on the DHCP page did not reach Confirmation with the scope.");
        if(!InstallButton.IsKeyboardFocused)Fail("Confirmation did not focus Install.");
        Click(InstallButton);
        if(wizard.Page!=AddRolesPage.Results||wizard.Results.Count!=2||wizard.Results.Any(r=>!r.Succeeded)
           ||!ResultsList.Text.Contains("DNS",StringComparison.Ordinal)||!ResultsList.Text.Contains("scope",StringComparison.OrdinalIgnoreCase))
            Fail("DNS and DHCP did not both succeed on Results.");
        Press(ResultsList,Key.Enter);
        if(IsVisible)Fail("Enter on Results did not close the wizard.");
    }
}
