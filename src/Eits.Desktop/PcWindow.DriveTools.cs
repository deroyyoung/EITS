using System.Windows;
using System.Windows.Controls;
using Eits.Core;

namespace Eits.Desktop;

public partial class PcWindow
{
    readonly WindowsServices windows;

    void RefreshDriveSession()
    {
        OpenDrives.IsEnabled=DrivesTab.IsEnabled=pc.Online;
        string summary=!pc.Online?"Power on this workstation to open its apps.":
            pc.Domain.Length==0?"Not joined to a lab domain.":
            pc.SignedIn.Length==0?$"{pc.Domain}  ·  Signed out":$"{pc.Domain}  ·  Signed in as {pc.SignedIn}";
        DesktopSession.Text=DriveSession.Text=summary;
        DriveSignIn.IsEnabled=DriveUser.IsEnabled=DrivePassword.IsEnabled=pc.Online&&pc.Domain.Length>0;
        DriveSignOut.IsEnabled=RefreshDrives.IsEnabled=pc.Online&&pc.SignedIn.Length>0;
        UpdateDriveSelection();
    }

    void OpenDrivesClick(object sender,RoutedEventArgs e)
    {
        if(pc.Online) Apps.SelectedItem=DrivesTab;
    }
    void DriveSelectionChanged(object sender,SelectionChangedEventArgs e)=>
        UpdateDriveSelection();
    void UpdateDriveSelection()=>TestDrive.IsEnabled=pc.Online&&pc.SignedIn.Length>0&&DriveList.SelectedItem is MappedDrive;

    void DriveSignInClick(object sender,RoutedEventArgs e)
    {
        if(!DriveSignIn.IsEnabled)return;
        try
        {
            windows.SignIn(pc,DriveUser.Text.Trim(),DrivePassword.Password);
            RefreshStatus();
            LoadDrives();
        }
        catch(InvalidOperationException ex){DriveFeedback.Text=ex.Message;}
        finally{DrivePassword.Clear();}
    }
    void DriveSignOutClick(object sender,RoutedEventArgs e)
    {
        if(!DriveSignOut.IsEnabled)return;
        pc.SignedIn="";
        DrivePassword.Clear();
        RefreshStatus();
        LoadDrives();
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
        void SignIn(string user,string password){DriveUser.Text=user;DrivePassword.Password=password;Click(DriveSignIn);}
        Click(OpenDrives);
        if(Apps.SelectedItem!=DrivesTab||DriveList.Items.Count!=0||TestDrive.IsEnabled)
            throw new InvalidOperationException("The workstation did not open a signed-out drive view.");
        SignIn(SalesDriveLab.AccountingUser,SalesDriveLab.LabPassword);
        if(pc.SignedIn!=SalesDriveLab.AccountingUser||DriveList.Items.Count!=0||TestDrive.IsEnabled)
            throw new InvalidOperationException("Accounting saw a Sales-only drive.");
        Click(DriveSignOut);
        SignIn(SalesDriveLab.SalesUser,"wrong-lab-password");
        if(pc.SignedIn.Length!=0||DrivePassword.Password.Length!=0||DriveFeedback.Text.Contains("wrong-lab-password",StringComparison.Ordinal))
            throw new InvalidOperationException("The workstation accepted or exposed a bad password.");
        SignIn(SalesDriveLab.SalesUser,SalesDriveLab.LabPassword);
        if(DrivePassword.Password.Length!=0||DriveList.SelectedItem is not MappedDrive {Letter:'S'} drive||drive.Path!=SalesDriveLab.SharePath)
            throw new InvalidOperationException("The Sales drive did not appear after desktop sign-in.");
        Click(TestDrive);
        if(!DriveFeedback.Text.Contains("Read access granted",StringComparison.Ordinal))
            throw new InvalidOperationException("The workstation drive did not verify lab SMB read access.");
    }
}
