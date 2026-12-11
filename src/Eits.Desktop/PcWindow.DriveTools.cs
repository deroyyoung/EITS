using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using Eits.Core;

namespace Eits.Desktop;

public partial class PcWindow
{
    readonly WindowsServices windows;
    PcSignInTile? signInTile;

    void RefreshDriveSession()
    {
        OpenDrives.IsEnabled=DrivesTab.IsEnabled=Ready;
        DesktopSession.Text=StartUser.Text=WorkstationAccounts.Identity(pc);
        DriveSession.Text=pc.Domain.Length==0?"Not joined to a simulated domain.":pc.Domain;
        var joined=PcSignIn.Tiles(pc).Contains(PcSignInTile.OtherUser);
        DomainOption.Visibility=joined?Visibility.Visible:Visibility.Collapsed;
        if(!joined && signInTile==PcSignInTile.OtherUser)ShowTiles(focus:false);
        UpdateLoginHint();
        RefreshDrives.IsEnabled=Ready&&pc.SignedIn.Length>0;
        var canChangeDns=WindowsRights.CanChangeClientDns(lab,pc);
        ApplyDns.IsEnabled=Ready&&canChangeDns;
        RequestDnsApproval.Visibility=Ready&&!canChangeDns?Visibility.Visible:Visibility.Collapsed;
        RequestDnsApproval.IsEnabled=pc.DesktopSessionId!=Guid.Empty;
        static string Present(string value)=>value.Length>0?value:"not set";
        SettingsAddress.Text=Present(pc.Network.IPv4);
        SettingsMask.Text=pc.Network.IPv4.Length==0?"not set":IpMath.IPv4Mask(pc.Network.Prefix4);
        SettingsGateway.Text=Present(pc.Network.Gateway4);
        SettingsRights.Text=canChangeDns
            ? "This sign-in can change DNS. The address, mask, and gateway are read-only here."
            : "Only a local lab administrator or a Domain Admins sign-in can change DNS.";
        UpdateDriveSelection();
    }

    void OpenDrivesClick(object sender,RoutedEventArgs e)
    {
        if(!Ready)return;
        OpenApp(DrivesTab);
        RefreshExplorer(); LoadDrives();
    }
    void DriveSelectionChanged(object sender,SelectionChangedEventArgs e)=>
        UpdateDriveSelection();
    void UpdateDriveSelection()=>TestDrive.IsEnabled=pc.Online&&pc.SignedIn.Length>0&&DriveList.SelectedItem is MappedDrive;

    void DriveSignInClick(object sender,RoutedEventArgs e)
    {
        if(!DriveSignIn.IsEnabled||Ready)return;
        try
        {
            if(signInTile is not { } tile){LoginFeedback.Text="Choose a user tile first.";return;}
            PcSignIn.SignIn(windows,pc,tile,DriveUser.Text,DrivePassword.Password);
            signInTile=null;
            CredentialPanel.Visibility=Visibility.Collapsed;
            LoginFeedback.Text="";
            ResetApps(); RefreshStatus(); UpdatePrompt();
        }
        catch(InvalidOperationException ex){LoginFeedback.Text=ex.Message;}
        finally{DrivePassword.Clear();}
    }
    void DriveSignOutClick(object sender,RoutedEventArgs e)
    {
        if(!Ready)return;
        WorkstationAccounts.SignOut(pc);
        LoginFeedback.Text="";
        ShowTiles(focus:false);
        ResetApps(); RefreshStatus();
        StudentTile.Focus();
    }
    void RefreshDrivesClick(object sender,RoutedEventArgs e)=>LoadDrives();
    void LoadDrives()
    {
        var previous=(DriveList.SelectedItem as MappedDrive)?.Letter;
        DriveList.ItemsSource=null;
        UpdateDriveSelection();
        if(!pc.Online||pc.SignedIn.Length==0)
        {
            DriveFeedback.Text="Sign in to see drive mappings for this account.";
            return;
        }
        try
        {
            var mapped=windows.MappedDrives(pc);
            DriveList.ItemsSource=mapped;
            DriveList.SelectedItem=mapped.FirstOrDefault(d=>d.Letter==previous)??mapped.FirstOrDefault();
            DriveFeedback.Text=mapped.Count==0?"No drives are mapped for this account.":"Select a drive to test read access inside the lab.";
        }
        catch(InvalidOperationException ex){DriveFeedback.Text=ex.Message;}
    }
    void TestDriveClick(object sender,RoutedEventArgs e)
    {
        if(!TestDrive.IsEnabled||DriveList.SelectedItem is not MappedDrive selected)return;
        try
        {
            var current=windows.MappedDrives(pc).FirstOrDefault(d=>d.Letter==selected.Letter);
            if(current!=selected){LoadDrives();DriveFeedback.Text="Drive mappings changed. Try the updated list.";return;}
            bool ok=windows.OpenMappedDrive(pc,selected.Letter);
            DriveFeedback.Text=ok?$"{selected.Letter}:  Read access granted to {selected.Path}.":
                $"{selected.Letter}:  Access denied. Check both Share and NTFS permissions.";
        }
        catch(InvalidOperationException ex){DriveFeedback.Text=ex.Message;}
    }

    internal void SmokeSalesDrive()
    {
        static void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        // Use WPF's exposed automation pattern, not the click handler, to choose Other user on the joined PC.
        if(!IsVisible||DomainOption.Visibility!=Visibility.Visible||!DomainOption.IsEnabled||signInTile is not null)
            throw new InvalidOperationException("The visible joined PC did not start on the tiles with Other user available.");
        if(UIElementAutomationPeer.CreatePeerForElement(DomainOption)?.GetPattern(PatternInterface.Invoke) is not IInvokeProvider other)
            throw new InvalidOperationException("Other user does not expose Invoke.");
        other.Invoke();
        Dispatcher.Invoke(()=>{},System.Windows.Threading.DispatcherPriority.Background);
        if(signInTile!=PcSignInTile.OtherUser||DriveUser.IsReadOnly||!LoginHint.Text.Contains(pc.Domain,StringComparison.Ordinal))
            throw new InvalidOperationException("Choosing Other user did not open a domain sign-in.");
        void SignIn(string user,string password){DriveUser.Text=user;DrivePassword.Password=password;Click(DriveSignIn);}
        if(LockScreen.Visibility!=Visibility.Visible||OpenDrives.IsEnabled||TestDrive.IsEnabled)
            throw new InvalidOperationException("A signed-out PC exposed File Explorer.");
        SignIn(SalesDriveLab.AccountingUser,SalesDriveLab.LabPassword);
        Click(OpenDrives);
        if(pc.SignedIn!=SalesDriveLab.AccountingUser||DriveList.Items.Count!=0||TestDrive.IsEnabled)
            throw new InvalidOperationException("Accounting saw a Sales-only drive.");
        DriveSignOutClick(this,new RoutedEventArgs());
        if(signInTile is not null||CredentialPanel.Visibility!=Visibility.Collapsed)
            throw new InvalidOperationException("Sign out did not return to the user tiles.");
        Click(DomainOption);
        SignIn(SalesDriveLab.SalesUser,"wrong-lab-password");
        if(pc.SignedIn.Length!=0||DrivePassword.Password.Length!=0||LoginFeedback.Text.Contains("wrong-lab-password",StringComparison.Ordinal))
            throw new InvalidOperationException("The workstation accepted or exposed a bad password.");
        SignIn(SalesDriveLab.SalesUser,SalesDriveLab.LabPassword);
        var expectedIdentity=pc.Domain+@"\"+SalesDriveLab.SalesUser;
        if(!Ready||DesktopSession.Text!=expectedIdentity||WorkstationAccounts.Identity(pc)!=expectedIdentity)
            throw new InvalidOperationException("Domain sign-in did not open the desktop with the selected domain identity.");
        Click(OpenDrives);
        if(DrivePassword.Password.Length!=0||DriveList.SelectedItem is not MappedDrive {Letter:'S'} drive||drive.Path!=SalesDriveLab.SharePath)
            throw new InvalidOperationException("The Sales drive did not appear after desktop sign-in.");
        Click(TestDrive);
        if(!DriveFeedback.Text.Contains("Read access granted",StringComparison.Ordinal))
            throw new InvalidOperationException("The workstation drive did not verify lab SMB read access.");
    }
}
