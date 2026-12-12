using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Eits.Core;

namespace Eits.Desktop;

public partial class PcWindow : Window
{
    const string ClientHelp = """
        hostname                  Display this simulated PC name
        ipconfig /all             Show IP settings and physical addresses
        getmac                    Show simulated adapter MAC addresses
        arp -a                    Show learned IPv4 neighbors
        ipconfig /renew           Request a simulated DHCP lease
        ping <IP|device>          Test reachability in the topology
        tracert <IP|device>       Explain the simulated packet path
        nslookup <name> [server]  Query the PC's configured lab DNS server, or specify one
        whoami                    Show the current simulated user
        join <domain> [OU]        Join a simulated domain
        signin-local <user> <pw>  Local student or administrator
        signin <user> <password>  Domain account on a joined PC
        signout                   End the lab session
        gpresult /r               Show applied simulated policies
        net use \\SERVER\SHARE    Check simulated share access
        pwd, ls, cd, mkdir, touch, cp, cat   Work with simulated files
        dnsclient <address|->    Update lab DNS as local administrator
        cls or clear              Clear this terminal
        """;
    readonly Device pc;
    readonly LabState lab;
    readonly LabShell shell;
    TerminalHistory history=new();
    string loadedAddress="";
    internal sealed record Session(int Tab,Guid SessionId,TerminalHistory History,string Transcript,string Command,
        string Address,string LoadedAddress,string MailHost,string MailTo,string Subject,string Body,
        string Inbox,string MailStatus);
    readonly WebSimulation web;
    readonly MailSimulation mail;

    public PcWindow(LabState lab,Device pc)
    {
        if(pc.Kind!=DeviceKind.Computer||lab.Devices.All(d=>!ReferenceEquals(d,pc)))
            throw new ArgumentException("Select a PC from this lab.",nameof(pc));
        this.lab=lab; this.pc=pc; shell=new(lab); web=new(lab); mail=new(lab); windows=new(lab);
        InitializeComponent();
        // The sign-in inputs live inside SignInStage.Body, so an ElementName binding is not resolved
        // until the template applies. Set the label association directly on the real elements.
        System.Windows.Automation.AutomationProperties.SetLabeledBy(DriveUser, PcLoginUserLabel);
        System.Windows.Automation.AutomationProperties.SetLabeledBy(DrivePassword, PcLoginPasswordLabel);
        Title=Heading.Text=$"{pc.Name} • Desktop";
        Prompt.Text=$"{pc.Name} C:\\>";
        Transcript.Text="EITS Simulated Command Prompt"+Environment.NewLine+
            "Type help for supported lab commands. No host shell or live network access.";
        RefreshStatus();
    }

    internal Session CaptureSession()
    {
        history.ResetNavigation();
        return new(Apps.SelectedIndex,pc.DesktopSessionId,history,Transcript.Text,LabShell.IsSecret(Command.Text)?"":Command.Text,
            Location.Text,loadedAddress,MailHost.Text,MailTo.Text,MailSubject.Text,MailBody.Text,
            MailOutput.Text,MailStatus.Text);
    }
    internal void RestoreSession(Session state)
    {
        if(!Ready || state.SessionId!=pc.DesktopSessionId)return;
        history=state.History;
        Transcript.Text=state.Transcript;
        Transcript.ScrollToEnd();
        Recall(state.Command);
        if(pc.Online && state.LoadedAddress.Length>0)
        {
            Location.Text=state.LoadedAddress;
            GoClick(this,new RoutedEventArgs());
        }
        Location.Text=state.Address;
        MailHost.Text=state.MailHost;MailTo.Text=state.MailTo;
        MailSubject.Text=state.Subject;MailBody.Text=state.Body;
        if(pc.Online)
        {
            UpdatePrompt();
            MailOutput.Text=state.Inbox;MailStatus.Text=state.MailStatus;
            Apps.SelectedIndex=state.Tab;

        }
    }
    void RefreshStatus()
    {
        PowerStatus.Text=pc.Online?"Powered on • offline simulation":"Powered off • offline simulation";
        OpenTerminal.IsEnabled=Terminal.IsEnabled=OpenBrowser.IsEnabled=Browser.IsEnabled=OpenMail.IsEnabled=MailTab.IsEnabled=Ready;
        Taskbar.Visibility=Ready?Visibility.Visible:Visibility.Collapsed;
        LockScreen.Visibility=Ready?Visibility.Collapsed:Visibility.Visible;
        Apps.IsEnabled=Ready&&pendingDnsApproval is null;
        Taskbar.IsEnabled=Apps.IsEnabled;
        SettingsTab.IsEnabled=Ready;
        RefreshDriveSession();
        static string Present(string value)=>value.Length>0?value:"Not configured";
        NetworkStatus.Text=pc.Online
            ? $"IPv4  {Present(pc.Network.IPv4)}\nIPv6  {Present(pc.Network.IPv6)}\nDNS   {Present(pc.Network.Dns)}"
            : "Power this PC on in the topology inspector to use its desktop apps.";
    }
    void OpenTerminalClick(object sender,RoutedEventArgs e)
    {
        if(!Ready)return;
        OpenApp(Terminal);
        Command.Focus();
    }
    void OpenBrowserClick(object sender,RoutedEventArgs e)
    {
        if(!Ready)return;
        OpenApp(Browser);
        Location.Focus();
    }
    void LocationKey(object sender,KeyEventArgs e)
    {
        if(e.Key==Key.Enter){GoClick(sender,e);e.Handled=true;}
    }
    void GoClick(object sender,RoutedEventArgs e)
    {
        if(!Ready)return;
        loadedAddress=Location.Text;
        var result=web.Open(pc,loadedAddress);
        BrowserStatus.Text=result.Detail;
        PageTitle.Text=result.Page?.Title??"";
        PageBody.Text=result.Page?.Body??(result.Packet is {Success:false} p?string.Join(Environment.NewLine,p.Trace):"");
        PageImage.Source=null;
        PageImage.Visibility=PageImageStatus.Visibility=Visibility.Collapsed;
        PageImageStatus.Text="";
        var imageReply=result.HasImage?web.OpenPageImage(pc,result):result;
        if(imageReply.Image is { } image)
        {
            PageImage.Source=WebImageImporter.ForDisplay(image);
            PageImage.Visibility=Visibility.Visible;
        }
        else if(result.HasImage)
        {
            PageImageStatus.Text=$"Image unavailable: {imageReply.Detail}";
            PageImageStatus.Visibility=Visibility.Visible;
        }
        Location.Focus();
    }
    void OpenMailClick(object sender,RoutedEventArgs e)
    {
        if(!Ready)return;
        OpenApp(MailTab);
        MailHost.Focus();
    }
    void SendMailClick(object sender,RoutedEventArgs e)
    {
        if(!Ready)return;
        try
        {
            var recipient=mail.Send(pc,MailHost.Text,MailTo.Text,MailSubject.Text.Trim(),MailBody.Text);
            MailStatus.Text=$"Delivered to {recipient} inside this lab.";
            MailSubject.Clear();MailBody.Clear();
        }
        catch(InvalidOperationException ex){MailStatus.Text=ex.Message;}
    }
    void ReadMailClick(object sender,RoutedEventArgs e)
    {
        if(!Ready)return;
        MailOutput.Clear();
        try
        {
            var inbox=mail.Read(pc,MailHost.Text);
            MailStatus.Text=$"{inbox.Address} • {inbox.Messages.Count} message(s)";
            MailOutput.Text=string.Join(Environment.NewLine+Environment.NewLine,inbox.Messages.Select(m=>
                $"From: {m.From}{Environment.NewLine}Subject: {m.Subject}{Environment.NewLine}{m.Body}"));
        }
        catch(InvalidOperationException ex){MailStatus.Text=ex.Message;}
    }
    void TerminalSelected(object sender,SelectionChangedEventArgs e)
    {
        if(!ReferenceEquals(e.OriginalSource,Apps))return;
        HighlightApp();
        if(DriveList is not null && Apps.SelectedItem==DrivesTab){RefreshExplorer();LoadDrives();return;}
        if(Terminal is null || Apps.SelectedItem!=Terminal)return;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input,new Action(()=>{
            if(IsVisible && Apps.SelectedItem==Terminal && pc.Online)Command.Focus();
        }));
    }
    void CommandKey(object sender,KeyEventArgs e)
    {
        switch(e.Key)
        {
            case Key.Enter:
                RunClick(sender,e);break;
            case Key.Up when Keyboard.Modifiers==ModifierKeys.None:
                Recall(history.Previous(Command.Text));break;
            case Key.Down when Keyboard.Modifiers==ModifierKeys.None:
                Recall(history.Next(Command.Text));break;
            case Key.Escape when Command.Text.Length>0:
                Command.Clear();history.ResetNavigation();break;
            case Key.L when Keyboard.Modifiers==ModifierKeys.Control:
                Transcript.Clear();break;
            default:return; // WPF handles editing, selection, and clipboard shortcuts.
        }
        e.Handled=true;
    }
    void Recall(string text)
    {
        Command.Text=text;
        Command.CaretIndex=text.Length;
    }
    void HelpClick(object sender,RoutedEventArgs e)=>Run("help");
    void RunClick(object sender,RoutedEventArgs e)
    {
        var line=Command.Text.Trim(); Command.Clear(); Run(line);
    }
    void Run(string line)
    {
        if(!Ready||line.Length==0)return;
        var oldSession=pc.DesktopSessionId;
        history.Record(line);
        if(line.Equals("clear",StringComparison.OrdinalIgnoreCase)||line.Equals("cls",StringComparison.OrdinalIgnoreCase))
            Transcript.Clear();
        else
        {
            var output=line.Equals("help",StringComparison.OrdinalIgnoreCase)||line=="?"?ClientHelp:
                line.Equals("hostname",StringComparison.OrdinalIgnoreCase)?pc.Name:shell.Run(pc,line);
            if(Transcript.Text.Length>20000)Transcript.Text=Transcript.Text[^10000..];
            var echo=LabShell.IsSecret(line)?"[credential command hidden]":line;
            var nl=Environment.NewLine;
            Transcript.AppendText($"{nl}{Prompt.Text} {echo}{nl}{output}{nl}");
            Transcript.ScrollToEnd();
        }
        if(oldSession!=pc.DesktopSessionId) ResetApps();
        RefreshStatus();
        if(Ready){UpdatePrompt();Command.Focus();}
    }

    // Uses the same WPF button events as the visible terminal.
    internal void Smoke()
    {
        static void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        void Execute(string line){Command.Text=line;Click(RunButton);}
        if(Ready || LockScreen.Visibility!=Visibility.Visible)throw new InvalidOperationException("Expected PC sign-in screen.");
        SmokeLocalSignIn();
        Click(StartButton);
        if(StartPanel.Visibility!=Visibility.Visible)throw new InvalidOperationException("Start did not open.");
        if(!StartUser.Text.Contains(pc.SignedIn,StringComparison.Ordinal))
            throw new InvalidOperationException("Start did not show the signed-in lab account.");
        Click(TaskbarSearch);
        if(!TaskbarNote.Text.Contains("not simulated",StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("An unwired Start or taskbar item did not say it is not simulated.");
        Click(OpenTerminal);
        if(Apps.SelectedItem!=Terminal || StartPanel.Visibility!=Visibility.Collapsed)throw new InvalidOperationException("PC desktop did not open Terminal.");
        Click(HelpButton);
        if(!Transcript.Text.Contains("Query the PC's configured lab DNS server",StringComparison.Ordinal))
            throw new InvalidOperationException("PC Terminal did not show its contextual help.");
        Execute("whoami");
        if(!Transcript.Text.Contains(pc.Name+@"\student",StringComparison.Ordinal))
            throw new InvalidOperationException("Local sign-in did not report the standard account.");
        if(DomainOption.IsEnabled)
            throw new InvalidOperationException("Domain sign-in was offered on a PC that is not joined.");
        Execute("ipconfig /renew");
        if(!pc.Network.IPv4.StartsWith("10.77.30.",StringComparison.Ordinal)||
           !NetworkStatus.Text.Contains(pc.Network.IPv4,StringComparison.Ordinal))
            throw new InvalidOperationException("PC Terminal did not update the live PC lease and desktop status.");
        Click(OpenSettings);
        if(Apps.SelectedItem!=SettingsTab||NetworkConnections.Visibility!=Visibility.Visible)
            throw new InvalidOperationException("Control Panel did not open Network Connections.");
        Click(Ethernet0);
        if(EthernetProperties.Visibility!=Visibility.Visible)
            throw new InvalidOperationException("Ethernet0 did not open its properties.");
        Click(Ipv4Properties);
        var expectedGateway=pc.Network.Gateway4.Length==0?"not set":pc.Network.Gateway4;
        if(Ipv4Dialog.Visibility!=Visibility.Visible||SettingsAddress.Text!=pc.Network.IPv4||
            SettingsMask.Text!=IpMath.IPv4Mask(pc.Network.Prefix4)||SettingsGateway.Text!=expectedGateway||
            !SettingsAddress.IsReadOnly||!SettingsMask.IsReadOnly||!SettingsGateway.IsReadOnly||
            WindowsServices.Ipv4Source(lab,pc)!=Ipv4AddressSource.Dhcp||
            Ipv4Automatic.IsChecked!=true||Ipv4Static.IsChecked==true)
            throw new InvalidOperationException("IPv4 properties did not select automatic addressing for the DHCP lease.");
        var leasedAddress=pc.Network.IPv4;var leasedPrefix=pc.Network.Prefix4;var leasedGateway=pc.Network.Gateway4;
        pc.Network.IPv4="192.0.2.10";pc.Network.Prefix4=24;pc.Network.Gateway4="192.0.2.1";
        Click(CancelIpv4);Click(Ipv4Properties);
        if(WindowsServices.Ipv4Source(lab,pc)!=Ipv4AddressSource.Unknown||Ipv4Static.IsChecked==true||Ipv4Automatic.IsChecked==true||
            SettingsAddress.Text!="192.0.2.10"||SettingsMask.Text!=IpMath.IPv4Mask(24)||SettingsGateway.Text!="192.0.2.1"||
            !SettingsAddress.IsReadOnly||!SettingsMask.IsReadOnly||!SettingsGateway.IsReadOnly||
            !Ipv4AddressLabel.Text.Contains("read-only",StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("An address with no DHCP lease was labeled static or became editable.");
        pc.Network.IPv4="";
        Click(CancelIpv4);Click(Ipv4Properties);
        if(WindowsServices.Ipv4Source(lab,pc)!=Ipv4AddressSource.Unknown||Ipv4Automatic.IsChecked==true||Ipv4Static.IsChecked==true||
            !Ipv4AddressLabel.Text.Contains("read-only",StringComparison.OrdinalIgnoreCase)||
            !Ipv4MaskLabel.Text.Contains("read-only",StringComparison.OrdinalIgnoreCase)||
            !Ipv4GatewayLabel.Text.Contains("read-only",StringComparison.OrdinalIgnoreCase)||
            !SettingsAddress.IsReadOnly)
            throw new InvalidOperationException("An unrecorded address source selected a radio or dropped the read-only label.");
        pc.Network.IPv4=leasedAddress;pc.Network.Prefix4=leasedPrefix;pc.Network.Gateway4=leasedGateway;
        Click(CancelIpv4);Click(Ipv4Properties);
        if(WindowsServices.Ipv4Source(lab,pc)!=Ipv4AddressSource.Dhcp||Ipv4Automatic.IsChecked!=true||Ipv4Static.IsChecked==true)
            throw new InvalidOperationException("Restoring the DHCP lease did not select automatic addressing.");
        var dns=pc.Network.Dns;
        SettingsDns.Text="10.8.8.8";
        Click(CancelIpv4);
        if(pc.Network.Dns!=dns||Ipv4Dialog.Visibility!=Visibility.Collapsed||
            EthernetProperties.Visibility!=Visibility.Visible)
            throw new InvalidOperationException("Cancel did not discard the DNS draft and return to Ethernet properties.");
        Click(Ipv4Properties);
        if(SettingsDns.Text!=dns)throw new InvalidOperationException("IPv4 properties reopened with a cancelled DNS draft.");
        SettingsDns.Text="10.9.9.9";
        if(ApplyDns.IsEnabled)
            throw new InvalidOperationException("A standard account could click DNS Apply.");
        Click(ApplyDns); // Exercise the handler directly as well as the disabled UI.
        if(pc.Network.Dns!=dns||!SettingsFeedback.Text.Contains("administrator",StringComparison.Ordinal))
            throw new InvalidOperationException("A standard account changed DNS or hid the refusal.");
        SmokeDnsApproval(dns);
        Click(OpenTerminal);
        Execute("ping 10.77.30.20");
        if(!Transcript.Text.Contains("PASS  PRN01 replied from 10.77.30.20.",StringComparison.Ordinal))
            throw new InvalidOperationException("PC Terminal did not reach the printer on the simulated network.");
        Execute("signin sample fake-password-for-smoke");
        if(!Transcript.Text.Contains("[credential command hidden]",StringComparison.Ordinal)||
           Transcript.Text.Contains("fake-password-for-smoke",StringComparison.Ordinal))
            throw new InvalidOperationException("PC Terminal echoed a practice password.");
        Execute("hostname");
        if(!Transcript.Text.EndsWith(Environment.NewLine+pc.Name+Environment.NewLine,StringComparison.Ordinal) ||
           history.Previous("")!="hostname" || history.Previous("")!="ping 10.77.30.20")
            throw new InvalidOperationException("PC Terminal failed to report hostname or recalled a credential command.");
        Command.Text="signin sample never-retain-draft";
        var state=CaptureSession();
        if(state.Command.Length!=0)throw new InvalidOperationException("Closing the PC retained a credential draft.");
        Command.Text="nslookup ";
        state=CaptureSession();
        var reopened=new PcWindow(lab,pc);
        try
        {
            reopened.RestoreSession(state);
            if(reopened.Apps.SelectedItem!=reopened.Terminal || reopened.Command.Text!="nslookup " ||
               reopened.Transcript.Text!=Transcript.Text || reopened.history.Previous("")!="hostname")
                throw new InvalidOperationException("Reopening the PC did not restore the terminal session.");
        }
        finally{reopened.Close();}
        Execute("cls");
        if(Transcript.Text.Length!=0)throw new InvalidOperationException("PC Terminal cls did not clear the output.");
        Execute("mkdir SmokeNotes");
        Click(OpenDrives);
        if(!ExplorerEntries.Items.Cast<LabFile>().Any(f=>f.Name=="SmokeNotes"&&f.IsFolder))
            throw new InvalidOperationException("File Explorer did not show a folder created in Terminal.");
        ExplorerNewName.Text="proof.txt";Click(ExplorerTouch);
        Files.Write("proof.txt","Created in File Explorer.");
        Click(OpenTerminal);Execute("cat proof.txt");
        if(!Transcript.Text.Contains("Created in File Explorer.",StringComparison.Ordinal))
            throw new InvalidOperationException("Terminal did not read the file created in File Explorer.");
        OpenSettingsClick(this,new RoutedEventArgs());
        Click(Ethernet0); Click(Ipv4Properties);
        if(ApplyDns.IsEnabled)throw new InvalidOperationException("A standard local account could change DNS.");

        WorkstationAccounts.SignOut(pc);
        WorkstationAccounts.SignInLocal(pc,"administrator",WorkstationAccounts.PracticePassword);
        RefreshStatus();
        Click(OpenSettings); Click(Ethernet0); Click(Ipv4Properties);
        const string changedDns="10.9.9.53";
        SettingsDns.Text=changedDns;
        if(!ApplyDns.IsEnabled)throw new InvalidOperationException("The local administrator could not select DNS OK.");
        Click(ApplyDns);
        if(pc.Network.Dns!=changedDns || !NetworkStatus.Text.Contains(changedDns,StringComparison.Ordinal))
            throw new InvalidOperationException("Local administrator DNS did not save and refresh the desktop.");
        SettingsDns.Text="not-an-ip";
        Click(ApplyDns);
        if(pc.Network.Dns!=changedDns || !SettingsFeedback.Text.Contains("valid IP address",StringComparison.Ordinal))
            throw new InvalidOperationException("An invalid DNS address changed the current configuration.");
        WorkstationAccounts.SetDns(lab,pc,dns);
        WorkstationAccounts.SignInLocal(pc,"student",WorkstationAccounts.PracticePassword);
        RefreshStatus();
    }

    // Apply in Settings follows Core's client DNS rights for domain sign-ins, not only the local role.
    internal void SmokeDnsRights(string domainAdmin,string standard,string delegated,string address)
    {
        var signedIn=pc.SignedIn;
        try
        {
            foreach(var (user,allowed) in new[]{(standard,false),(delegated,false),(domainAdmin,true)})
            {
                pc.SignedIn=user;RefreshStatus();OpenSettingsClick(this,new RoutedEventArgs());
                Ethernet0.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Ipv4Properties.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if(Ipv4Dialog.Visibility!=Visibility.Visible||ApplyDns.IsEnabled!=allowed)
                    throw new InvalidOperationException($"DNS Apply was {(ApplyDns.IsEnabled?"enabled":"disabled")} for {user}; expected {(allowed?"enabled":"disabled")}.");
                var previous=pc.Network.Dns;
                SettingsDns.Text=address;ApplyDns.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if(!allowed)
                {
                    if(pc.Network.Dns!=previous||!SettingsFeedback.Text.Contains("administrator",StringComparison.Ordinal))
                        throw new InvalidOperationException($"DNS Apply failed to refuse {user}.");
                }
                else if(pc.Network.Dns!=address)
                    throw new InvalidOperationException($"DNS Apply did not save for Domain Admin {user}: {SettingsFeedback.Text}");
            }
        }
        finally { pc.SignedIn=signedIn;RefreshStatus(); }
    }

    internal void SmokeBrowser(string target)
    {
        static void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Click(OpenBrowser);
        if(Apps.SelectedItem!=Browser)throw new InvalidOperationException("PC desktop did not open the browser.");
        Location.Text=target;Click(GoButton);
        if(!BrowserStatus.Text.StartsWith("HTTP 200",StringComparison.Ordinal)||PageTitle.Text!="Lab portal"||PageBody.Text!="Hello from SRV01.")
            throw new InvalidOperationException("Browser did not render the simulated server's page.");
        Location.Text=target+"/missing";Click(GoButton);
        if(!BrowserStatus.Text.StartsWith("HTTP 404",StringComparison.Ordinal)||PageTitle.Text.Length!=0||PageBody.Text.Length!=0||PageImage.Source is not null)
            throw new InvalidOperationException("Browser did not clear the prior page and render its HTTP error.");
    }

    internal void SmokeWebImage(string target)
    {
        void Navigate(string address)
        {
            Location.Text=address;
            GoButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        Navigate(target);
        if(PageImage.Source is not System.Windows.Media.Imaging.BitmapSource {PixelWidth:2,PixelHeight:1} ||
           PageImage.Visibility!=Visibility.Visible || PageTitle.Text!="Lab portal")
            throw new InvalidOperationException("Browser did not render the served image on the home page.");
        Navigate(target+WebSimulation.ImagePath);
        if(PageImage.Source is null || PageTitle.Text.Length!=0 || !BrowserStatus.Text.StartsWith("HTTP 200",StringComparison.Ordinal))
            throw new InvalidOperationException("Browser did not open the direct image response.");
        Navigate(target+"/missing");
        if(PageImage.Source is not null||PageImage.Visibility!=Visibility.Collapsed)
            throw new InvalidOperationException("Browser did not clear the image after navigating away.");
    }

    internal void SmokeMail(PcWindow recipient,string host,string subject="Smoke message")
    {
        static void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(!Ready)SmokeLocalSignIn();
        if(!recipient.Ready)recipient.SmokeLocalSignIn();
        Click(OpenMail); Click(recipient.OpenMail);
        if(Apps.SelectedItem!=MailTab||recipient.Apps.SelectedItem!=recipient.MailTab)
            throw new InvalidOperationException("PC desktop did not open Email.");
        MailHost.Text=recipient.MailHost.Text=host;
        MailTo.Text="bob@corp.test";MailSubject.Text=subject;MailBody.Text="Sent inside this lab.";
        Click(SendMail);
        if(!MailStatus.Text.StartsWith("Delivered",StringComparison.Ordinal)||MailBody.Text.Length!=0)
            throw new InvalidOperationException("Lab mail compose did not send and clear.");
        Click(recipient.ReadMail);
        if(recipient.MailStatus.Text!="bob@corp.test • 1 message(s)" ||
           !recipient.MailOutput.Text.Contains("alice@corp.test",StringComparison.Ordinal)||
           !recipient.MailOutput.Text.Contains("Sent inside this lab.",StringComparison.Ordinal))
            throw new InvalidOperationException("Lab mail recipient inbox did not display the message.");
        Click(ReadMail);
        if(MailStatus.Text!="alice@corp.test • 0 message(s)" || MailOutput.Text.Length!=0)
            throw new InvalidOperationException("Lab mail did not successfully read Alice's empty inbox.");
    }

    internal void SmokePoweredOff()
    {
        if(OpenTerminal.IsEnabled||Terminal.IsEnabled||OpenBrowser.IsEnabled||Browser.IsEnabled||OpenMail.IsEnabled||MailTab.IsEnabled||OpenDrives.IsEnabled||DrivesTab.IsEnabled)throw new InvalidOperationException("Powered-off PC exposes apps.");
        var before=Transcript.Text;
        Command.Text="ipconfig /renew"; RunButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(Transcript.Text!=before||pc.Network.IPv4.Length!=0)
            throw new InvalidOperationException("Powered-off PC accepted a DHCP command.");
    }
}
