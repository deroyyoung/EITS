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

    void RefreshDriveSession()
    {
        OpenDrives.IsEnabled=DrivesTab.IsEnabled=Ready;
        DesktopSession.Text=WorkstationAccounts.Identity(pc);
        DriveSession.Text=pc.Domain.Length==0?"Not joined to a simulated domain.":pc.Domain;
        DomainOption.IsEnabled=pc.Domain.Length>0;
        if(!DomainOption.IsEnabled && AccountType.SelectedIndex==1)AccountType.SelectedIndex=0;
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
            var name=DriveUser.Text.Trim();
            if(AccountType.SelectedIndex==1)windows.SignIn(pc,DomainUser(name),DrivePassword.Password);
            else WorkstationAccounts.SignInLocal(pc,name,DrivePassword.Password);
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
        DriveUser.Clear(); DrivePassword.Clear(); LoginFeedback.Text="";
        ResetApps(); RefreshStatus();
        DriveUser.Focus();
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
        // Use WPF's exposed automation patterns, not SelectedIndex, to exercise the joined-PC account picker.
        if(!IsVisible||!DomainOption.IsEnabled||AccountType.SelectedIndex!=0)
            throw new InvalidOperationException("The visible joined PC did not start with both account types available.");
        var picker=UIElementAutomationPeer.CreatePeerForElement(AccountType);
        if(picker?.GetPattern(PatternInterface.ExpandCollapse) is not IExpandCollapseProvider popup)
            throw new InvalidOperationException("The account picker does not expose Expand/Collapse.");
        popup.Expand();
        AccountType.UpdateLayout();
        if(!AccountType.IsDropDownOpen||popup.ExpandCollapseState!=ExpandCollapseState.Expanded)
            throw new InvalidOperationException("The joined-PC account picker did not open.");
        var domainChoice=picker.GetChildren()?.SingleOrDefault(peer=>peer.GetName()=="Domain account");
        if(domainChoice?.GetPattern(PatternInterface.SelectionItem) is not ISelectionItemProvider choice)
            throw new InvalidOperationException("Domain account is not selectable through WPF automation.");
        choice.Select();
        popup.Collapse();
        if(!choice.IsSelected||!ReferenceEquals(AccountType.SelectedItem,DomainOption)||
           !LoginHint.Text.Contains(pc.Domain,StringComparison.Ordinal))
            throw new InvalidOperationException("Selecting Domain account did not update the sign-in screen.");
        void SignIn(string user,string password){DriveUser.Text=user;DrivePassword.Password=password;Click(DriveSignIn);}
        if(LockScreen.Visibility!=Visibility.Visible||OpenDrives.IsEnabled||TestDrive.IsEnabled)
            throw new InvalidOperationException("A signed-out PC exposed File Explorer.");
        SignIn(SalesDriveLab.AccountingUser,SalesDriveLab.LabPassword);
        Click(OpenDrives);
        if(pc.SignedIn!=SalesDriveLab.AccountingUser||DriveList.Items.Count!=0||TestDrive.IsEnabled)
            throw new InvalidOperationException("Accounting saw a Sales-only drive.");
        DriveSignOutClick(this,new RoutedEventArgs());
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
