using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Eits.Core;
namespace Eits.Desktop;

public partial class PcWindow
{
    bool Ready => pc.Online && WorkstationAccounts.IsSignedIn(pc);
    WorkstationFiles Files => new(lab,pc);
    string? copySource;
    void OpenApp(TabItem item)
    {
        if(!Ready)return;
        StartPanel.Visibility=Visibility.Collapsed;
        Apps.SelectedItem=item;
    }
    void StartClick(object sender,RoutedEventArgs e)
    {
        if(Ready)StartPanel.Visibility=StartPanel.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
    }
    void NotSimulatedClick(object sender,RoutedEventArgs e)
    {
        var what=(sender as FrameworkElement)?.Tag as string ?? "That item";
        TaskbarNote.Text=what+" is not simulated.";
    }
    void StartSearchChanged(object sender,TextChangedEventArgs e)
    {
        StartSearchHint.Visibility=StartSearch.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
        if(StartSearch.Text.Length>0)TaskbarNote.Text="Search is not simulated. Nothing was opened.";
    }
    void MinimizeAppClick(object sender,RoutedEventArgs e) => Apps.SelectedIndex=0;
    void CloseAppClick(object sender,RoutedEventArgs e)
    {
        if(Apps.SelectedItem==Terminal)Command.Clear();
        if(Apps.SelectedItem==MailTab){MailTo.Clear();MailSubject.Clear();MailBody.Clear();}
        if(Apps.SelectedItem==DrivesTab){ExplorerNewName.Clear();copySource=null;}
        Apps.SelectedIndex=0;
    }
    void OpenSettingsClick(object sender,RoutedEventArgs e)
    {
        if(!Ready)return;
        OpenApp(SettingsTab);
        ShowNetworkConnections();
    }
    void FocusNetworkControl(Control control)
    {
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input,new Action(()=>{
            if(Apps.SelectedItem==SettingsTab && control.IsVisible)control.Focus();
        }));
    }
    void ShowNetworkConnections()
    {
        NetworkConnections.Visibility=Visibility.Visible;
        EthernetProperties.Visibility=Ipv4Dialog.Visibility=Visibility.Collapsed;
        FocusNetworkControl(Ethernet0);
    }
    void EthernetPropertiesClick(object sender,RoutedEventArgs e)
    {
        Ipv4Dialog.Visibility=Visibility.Collapsed;
        EthernetProperties.Visibility=Visibility.Visible;
        EthernetNote.Text="";
        FocusNetworkControl(Ipv4Properties);
    }
    void Ipv4PropertiesClick(object sender,RoutedEventArgs e)
    {
        RefreshDriveSession();
        SettingsDns.Text=pc.Network.Dns;
        SettingsFeedback.Text="";
        ShowIpv4Source();
        Ipv4Dialog.Visibility=Visibility.Visible;
        FocusNetworkControl(SettingsDns);
    }
    void ShowIpv4Source()
    {
        var source=WindowsServices.Ipv4Source(lab,pc);
        Ipv4Automatic.IsChecked=source==Ipv4AddressSource.Dhcp;
        Ipv4Static.IsChecked=source==Ipv4AddressSource.Static;
        var recorded=source!=Ipv4AddressSource.Unknown;
        Ipv4AddressLabel.Text=recorded?"IP address":"IP address (read-only)";
        Ipv4MaskLabel.Text=recorded?"Subnet mask":"Subnet mask (read-only)";
        Ipv4GatewayLabel.Text=recorded?"Default gateway":"Default gateway (read-only)";
        Ipv4SourceNote.Text=source switch
        {
            Ipv4AddressSource.Dhcp=>"This address matches a DHCP lease. The address, mask, and gateway stay read-only.",
            Ipv4AddressSource.Static=>"This address was set on the device. The address, mask, and gateway stay read-only.",
            _=>"Read-only. This lab does not record whether the address came from DHCP or was set on the device."
        };
    }
    void ConnectionNotSimulatedClick(object sender,RoutedEventArgs e)
    {
        var what=(sender as FrameworkElement)?.Tag as string ?? "That item";
        ConnectionsNote.Text=what+" is not simulated.";
    }
    void AdapterNotSimulatedClick(object sender,RoutedEventArgs e)
    {
        var what=(sender as FrameworkElement)?.Tag as string ?? "That item";
        var note=what+" is not simulated.";
        if(Ipv4Dialog.Visibility==Visibility.Visible)SettingsFeedback.Text=note;
        else EthernetNote.Text=note;
    }
    void CloseEthernetClick(object sender,RoutedEventArgs e)=>ShowNetworkConnections();
    void CancelIpv4Click(object sender,RoutedEventArgs e)
    {
        SettingsDns.Text=pc.Network.Dns;
        SettingsFeedback.Text="";
        EthernetProperties.Visibility=Visibility.Visible;
        Ipv4Dialog.Visibility=Visibility.Collapsed;
        FocusNetworkControl(Ipv4Properties);
    }
    void NetworkSettingsKey(object sender,KeyEventArgs e)
    {
        if(e.Key!=Key.Escape)return;
        if(Ipv4Dialog.Visibility==Visibility.Visible)CancelIpv4Click(sender,e);
        else if(EthernetProperties.Visibility==Visibility.Visible)CloseEthernetClick(sender,e);
        else return;
        e.Handled=true;
    }
    void ApplyDnsClick(object sender,RoutedEventArgs e)
    {
        try
        {
            WorkstationAccounts.SetDns(lab,pc,SettingsDns.Text.Trim());
            SettingsDns.Text=pc.Network.Dns;
            RefreshStatus();
            SettingsFeedback.Text="Saved in this simulated PC.";
        }
        catch(InvalidOperationException ex){SettingsFeedback.Text=ex.Message;}
    }

    void HighlightApp()
    {
        if(OpenTerminal is null)return;
        OpenBrowser.Tag=Apps.SelectedItem==Browser?"Active":null;
        OpenTerminal.Tag=Apps.SelectedItem==Terminal?"Active":null;
        OpenMail.Tag=Apps.SelectedItem==MailTab?"Active":null;
        OpenDrives.Tag=Apps.SelectedItem==DrivesTab?"Active":null;
    }
    void StudentTileClick(object sender,RoutedEventArgs e)=>ChooseTile(PcSignInTile.Student);
    void AdministratorTileClick(object sender,RoutedEventArgs e)=>ChooseTile(PcSignInTile.Administrator);
    void OtherUserTileClick(object sender,RoutedEventArgs e)=>ChooseTile(PcSignInTile.OtherUser);
    /// <summary>Opens the credential form for a tile. A local tile fills in its account; Other user types a lab domain account.</summary>
    void ChooseTile(PcSignInTile tile)
    {
        if(!pc.Online||!PcSignIn.Tiles(pc).Contains(tile))return;
        signInTile=tile;
        var local=PcSignIn.LocalAccount(tile);
        DriveUser.Text=local??"";
        DriveUser.IsReadOnly=local is not null;
        DriveUser.Focusable=DriveUser.IsTabStop=local is null;
        DrivePassword.Clear();LoginFeedback.Text="";
        CredentialPanel.Visibility=Visibility.Visible;
        UpdateLoginHint();
        if(local is null)DriveUser.Focus();else DrivePassword.Focus();
    }
    /// <summary>Back to the tiles, with focus on the tile that was chosen.</summary>
    void ShowTiles(bool focus=true)
    {
        var chosen=signInTile switch{PcSignInTile.Administrator=>AdministratorTile,PcSignInTile.OtherUser=>DomainOption,_=>StudentTile};
        signInTile=null;
        CredentialPanel.Visibility=Visibility.Collapsed;
        DriveUser.Clear();DrivePassword.Clear();
        UpdateLoginHint();
        if(focus)(chosen.IsVisible&&chosen.IsEnabled?chosen:StudentTile).Focus();
    }
    void UpdateLoginHint()
    {
        if(LoginHint is null||DriveSignIn is null)return;
        LoginHint.Text=PcSignIn.Hint(pc,signInTile);
        DriveSignIn.IsEnabled=DriveUser.IsEnabled=DrivePassword.IsEnabled=pc.Online;
        StudentTile.IsEnabled=AdministratorTile.IsEnabled=pc.Online;
        DomainOption.IsEnabled=pc.Online&&PcSignIn.Tiles(pc).Contains(PcSignInTile.OtherUser);
    }
    void UserKey(object sender,KeyEventArgs e)
    {
        if(e.Key==Key.Enter){DrivePassword.Focus();e.Handled=true;}
        else if(e.Key==Key.Escape){ShowTiles();e.Handled=true;}
    }
    void LoginKey(object sender,KeyEventArgs e)
    {
        if(e.Key==Key.Escape){ShowTiles();e.Handled=true;return;}
        if(e.Key!=Key.Enter)return;
        DriveSignInClick(sender,e); e.Handled=true;
    }
    void UpdatePrompt() => Prompt.Text=$"{pc.WorkingFolder}>";
    void ResetApps()
    {
        CloseDnsApproval();
        Apps.SelectedIndex=0;StartPanel.Visibility=Visibility.Collapsed;
        history=new(); Command.Clear();
        Transcript.Text="EITS Simulated Command Prompt"+Environment.NewLine+
            "Type help for supported lab commands. No host shell or live network access.";
        Location.Clear(); loadedAddress=""; PageTitle.Text=PageBody.Text=PageImageStatus.Text="";
        PageImage.Source=null;PageImage.Visibility=PageImageStatus.Visibility=Visibility.Collapsed;
        BrowserStatus.Text="Enter a lab host or HTTP address. No internet access.";
        MailHost.Clear();MailTo.Clear();MailSubject.Clear();MailBody.Clear();MailOutput.Clear();
        MailStatus.Text="Mail stays inside the lab. A server administrator must assign this PC a mailbox.";
        ExplorerNewName.Clear();ExplorerAddress.Clear(); ExplorerFolders.ItemsSource=null;ExplorerEntries.ItemsSource=null;
        DriveList.ItemsSource=null;DriveFeedback.Text="";MappedSection.IsExpanded=false;copySource=null;
        SettingsDns.Clear();SettingsFeedback.Text="";
    }
    void RefreshExplorer()
    {
        if(!Ready)return;
        ExplorerAddress.Text=pc.WorkingFolder;
        ExplorerFolders.ItemsSource=Files.Folders();
        ExplorerFolders.SelectedItem=pc.WorkingFolder;
        ExplorerEntries.ItemsSource=Files.List();
        UpdatePrompt();
    }
    void FileAction(Action action)
    {
        if(!Ready)return;
        try { action(); RefreshExplorer(); }
        catch(InvalidOperationException ex){DriveFeedback.Text=ex.Message;}
    }
    void ExplorerAddressKey(object sender,KeyEventArgs e)
    {
        if(e.Key==Key.Enter){ExplorerGoClick(sender,e);e.Handled=true;}
    }
    void ExplorerGoClick(object sender,RoutedEventArgs e) => FileAction(()=>{ Files.ChangeDirectory(ExplorerAddress.Text.Trim());DriveFeedback.Text=""; });
    void ExplorerUpClick(object sender,RoutedEventArgs e) => FileAction(()=>{Files.ChangeDirectory("..");DriveFeedback.Text="";});
    void ExplorerFolderOpen(object sender,MouseButtonEventArgs e)
    {
        if(ExplorerFolders.SelectedItem is string path)FileAction(()=>{Files.ChangeDirectory(path);DriveFeedback.Text="";});
    }
    string NewPath()
    {
        var name=ExplorerNewName.Text.Trim();
        if(name.Length==0 || name.IndexOfAny(['\\','/',':'])>=0)throw new InvalidOperationException("Enter one new file or folder name.");
        return name;
    }
    void ExplorerMkdirClick(object sender,RoutedEventArgs e) => FileAction(()=>{Files.Mkdir(NewPath()); ExplorerNewName.Clear(); DriveFeedback.Text="Folder created.";});
    void ExplorerTouchClick(object sender,RoutedEventArgs e) => FileAction(()=>{Files.Touch(NewPath()); ExplorerNewName.Clear(); DriveFeedback.Text="File ready.";});
    void ExplorerCopyClick(object sender,RoutedEventArgs e) => FileAction(()=>{
        if(ExplorerEntries.SelectedItem is not LabFile {IsFolder:false} entry)throw new InvalidOperationException("Select a simulated file to copy.");
        copySource=entry.Path;DriveFeedback.Text=$"Copied {entry.Name}. Navigate to the destination and choose Paste.";
    });
    void ExplorerPasteClick(object sender,RoutedEventArgs e) => FileAction(()=>{
        if(copySource is null)throw new InvalidOperationException("Copy a simulated file first.");
        Files.Copy(copySource,ExplorerNewName.Text.Trim().Length>0?NewPath():".");
        ExplorerNewName.Clear();DriveFeedback.Text="File copied.";
    });
    void ExplorerEntryOpen(object sender,MouseButtonEventArgs e)=>OpenExplorerEntry();
    void ExplorerOpenClick(object sender,RoutedEventArgs e)=>OpenExplorerEntry();
    void OpenExplorerEntry()
    {
        if(!Ready||ExplorerEntries.SelectedItem is not LabFile f)return;
        if(f.IsFolder){FileAction(()=>{Files.ChangeDirectory(f.Path);DriveFeedback.Text="";}); return;}
        var edit=new TextBox{Text=Files.Read(f.Path),MaxLength=4096,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(10)};
        var save=new Button{Content="Save simulated file",Margin=new Thickness(10),HorizontalAlignment=HorizontalAlignment.Right};
        var panel=new DockPanel();DockPanel.SetDock(save,Dock.Bottom);panel.Children.Add(save);panel.Children.Add(edit);
        var viewer=new Window{Title=f.Name+" • Simulated text",Owner=this,ShowInTaskbar=false,Content=panel,
            Width=435,Height=310,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        save.Click+=(_,_)=>{try{Files.Write(f.Path,edit.Text);viewer.Close();DriveFeedback.Text="Saved in this simulated PC.";}
            catch(InvalidOperationException ex){viewer.Title=ex.Message;}};
        viewer.ShowDialog();
    }

    // Minimize smoke: sign in, open the terminal and run one command so there is a session to keep.
    internal void SmokeRunCommand(string line)
    {
        static void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(!Ready)SmokeLocalSignIn();
        Click(StartButton);Click(OpenTerminal);
        Command.Text=line;Click(RunButton);
    }
    internal string SmokeTranscript()=>Transcript.Text;
    void SmokeLocalSignIn()
    {
        if(PcLoginUserLabel.Text!="Lab username"||PcLoginPasswordLabel.Text!="Lab password"||
           System.Windows.Automation.AutomationProperties.GetLabeledBy(DriveUser)!=PcLoginUserLabel||
           System.Windows.Automation.AutomationProperties.GetLabeledBy(DrivePassword)!=PcLoginPasswordLabel)
            throw new InvalidOperationException("The PC sign-in inputs do not have associated visible labels.");
        SmokeTileKeyboard();
        DrivePassword.Password=WorkstationAccounts.PracticePassword;
        DriveSignIn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(!Ready||LockScreen.Visibility!=Visibility.Collapsed||DrivePassword.Password.Length!=0)
            throw new InvalidOperationException("Local PC desktop login did not succeed.");
    }
    /// <summary>Checks the tiles and their keyboard flow, then leaves Student chosen with an empty password.</summary>
    void SmokeTileKeyboard()
    {
        static void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        void Press(UIElement target,Key key)
        {
            if(PresentationSource.FromVisual(target) is not { } source)return;
            target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,source,0,key){RoutedEvent=Keyboard.KeyDownEvent});
        }
        var joined=PcSignIn.Tiles(pc).Contains(PcSignInTile.OtherUser);
        if(CredentialPanel.Visibility!=Visibility.Collapsed||StudentTile.Visibility!=Visibility.Visible||AdministratorTile.Visibility!=Visibility.Visible||
           (DomainOption.Visibility==Visibility.Visible)!=joined||DomainOption.IsEnabled!=joined)
            throw new InvalidOperationException("The PC sign-in tiles do not match whether the PC is joined.");
        foreach(var(tile,name)in new[]{(StudentTile,"Student"),(AdministratorTile,"Administrator"),(DomainOption,"Other user")})
            if(System.Windows.Automation.AutomationProperties.GetName(tile)!=name)
                throw new InvalidOperationException($"The {name} tile has no accessible name.");
        Click(AdministratorTile);
        if(signInTile!=PcSignInTile.Administrator||DriveUser.Text!="administrator"||!DriveUser.IsReadOnly||DriveUser.IsTabStop||
           CredentialPanel.Visibility!=Visibility.Visible)
            throw new InvalidOperationException("The Administrator tile did not choose the local administrator.");
        if(IsVisible&&IsActive)
        {
            if(!DrivePassword.IsKeyboardFocused)throw new InvalidOperationException("A local tile did not move focus to the password.");
            DrivePassword.Password="wrong-lab-password";
            Press(DrivePassword,Key.Enter);
            if(Ready||DrivePassword.Password.Length!=0||LoginFeedback.Text.Length==0||LoginFeedback.Text.Contains("wrong-lab-password",StringComparison.Ordinal))
                throw new InvalidOperationException("Enter with a wrong password did not show an error and keep the PC locked.");
            Press(DrivePassword,Key.Escape);
            if(signInTile is not null||CredentialPanel.Visibility!=Visibility.Collapsed||!AdministratorTile.IsKeyboardFocused)
                throw new InvalidOperationException("Escape did not return to the chosen tile.");
            if(joined)
            {
                Click(DomainOption);
                if(!DriveUser.IsKeyboardFocused||DriveUser.IsReadOnly)throw new InvalidOperationException("Other user did not focus an editable username.");
                Press(DriveUser,Key.Enter);
                if(!DrivePassword.IsKeyboardFocused)throw new InvalidOperationException("Enter in the username did not move to the password.");
                Press(DrivePassword,Key.Escape);
                if(!DomainOption.IsKeyboardFocused)throw new InvalidOperationException("Escape did not return to Other user.");
            }
        }
        else ShowTiles();
        Click(DomainOption);
        if(joined!=(signInTile==PcSignInTile.OtherUser))
            throw new InvalidOperationException("Other user did not match whether the PC is joined.");
        Click(StudentTile);
        if(signInTile!=PcSignInTile.Student||DriveUser.Text!="student"||DrivePassword.Password.Length!=0)
            throw new InvalidOperationException("The Student tile did not choose the local student account.");
    }
}
