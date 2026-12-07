using System.Windows;
using System.Windows.Controls;
using Eits.Core;

namespace Eits.Desktop;

public partial class PcWindow
{
    readonly WindowsServices windows;
    bool domainSignIn;

    void RefreshDriveSession()
    {
        OpenDrives.IsEnabled=DrivesTab.IsEnabled=Ready;
        DesktopSession.Text=WorkstationAccounts.Identity(pc);
        DriveSession.Text=pc.Domain.Length==0?"Not joined to a simulated domain.":pc.Domain;
        DomainOption.IsEnabled=pc.Domain.Length>0;
        DomainOption.Visibility=DomainOption.IsEnabled?Visibility.Visible:Visibility.Collapsed;
        if(!DomainOption.IsEnabled)domainSignIn=false;
        UpdateLoginHint();
        RefreshDrives.IsEnabled=Ready&&pc.SignedIn.Length>0;
        ApplyDns.IsEnabled=Ready;
        if(SettingsAddress is not null)
        {
            string Show(string value)=>value.Length>0?value:"not set";
            SettingsAddress.Text=Show(pc.Network.IPv4);
            SettingsMask.Text=pc.Network.IPv4.Length==0?"not set":IpMath.IPv4Mask(pc.Network.Prefix4);
            SettingsGateway.Text=Show(pc.Network.Gateway4);
            SettingsRights.Text=WindowsRights.CanChangeClientDns(lab,pc)
                ? "This sign-in can change the DNS server. IPv4 address and gateway stay on the topology."
                : "This sign-in can read these settings. DNS changes need an administrator, and a refused change is not saved.";
        }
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
            if(domainSignIn)windows.SignIn(pc,DomainUser(name),DrivePassword.Password);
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
        domainSignIn=false;
        CredentialPanel.Visibility=Visibility.Collapsed;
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
        Click(DomainOption);
        if(!domainSignIn||DriveUser.IsReadOnly)
            throw new InvalidOperationException("Other user did not open a domain sign-in.");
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
        Click(OpenDrives);
        if(DrivePassword.Password.Length!=0||DriveList.SelectedItem is not MappedDrive {Letter:'S'} drive||drive.Path!=SalesDriveLab.SharePath)
            throw new InvalidOperationException("The Sales drive did not appear after desktop sign-in.");
        Click(TestDrive);
        if(!DriveFeedback.Text.Contains("Read access granted",StringComparison.Ordinal))
            throw new InvalidOperationException("The workstation drive did not verify lab SMB read access.");
    }
}
