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
        NetworkConnections.Visibility=Ipv4Dialog.Visibility=Visibility.Collapsed;
        EthernetProperties.Visibility=Visibility.Visible;
        FocusNetworkControl(Ipv4Properties);
    }
    void Ipv4PropertiesClick(object sender,RoutedEventArgs e)
    {
        RefreshDriveSession();
        SettingsDns.Text=pc.Network.Dns;
        SettingsFeedback.Text="";
        EthernetProperties.Visibility=Visibility.Collapsed;
        Ipv4Dialog.Visibility=Visibility.Visible;
        FocusNetworkControl(SettingsDns);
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
    void AccountTypeChanged(object sender,SelectionChangedEventArgs e)
    {
        if(DrivePassword is null || LoginHint is null || LoginFeedback is null)return;
        DrivePassword.Clear();LoginFeedback.Text="";
        UpdateLoginHint();
    }
    void UpdateLoginHint()
    {
        LoginHint.Text=!pc.Online?"Power on this PC from the topology first.":
            AccountType.SelectedIndex==1?$"Use a lab account in {pc.Domain}.":
            $"Practice accounts: student or administrator. Password: {WorkstationAccounts.PracticePassword}";
        DriveSignIn.IsEnabled=DriveUser.IsEnabled=DrivePassword.IsEnabled=AccountType.IsEnabled=pc.Online;
    }
    void LoginKey(object sender,KeyEventArgs e)
    {
        if(e.Key!=Key.Enter)return;
        DriveSignInClick(sender,e); e.Handled=true;
    }
    string DomainUser(string name)
    {
        int n=name.IndexOfAny(['\\','@']);
        if(n<0)return name;
        if(name[n]=='@' && name[(n+1)..].Equals(pc.Domain,StringComparison.OrdinalIgnoreCase))return name[..n];
        if(name[n]=='\\' && (name[..n].Equals(pc.Domain,StringComparison.OrdinalIgnoreCase)||
            name[..n].Equals(pc.Domain.Split('.')[0],StringComparison.OrdinalIgnoreCase)))return name[(n+1)..];
        throw new InvalidOperationException("Use an account from this lab domain.");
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
        AccountType.SelectedIndex=0;DriveUser.Text="student";DrivePassword.Password=WorkstationAccounts.PracticePassword;
        DriveSignIn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(!Ready||LockScreen.Visibility!=Visibility.Collapsed||DrivePassword.Password.Length!=0)
            throw new InvalidOperationException("Local PC desktop login did not succeed.");
    }
}
