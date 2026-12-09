using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Eits.Core;

namespace Eits.Desktop;

public partial class ServerWindow
{
    string? selectedPermissionShare;

    void RefreshFileTools()
    {
        var shares=server.Server.Shares;
        static string Rights(IEnumerable<Ace> entries)=>string.Join(", ",entries.Select(a=>
            $"{a.Principal}: {(a.Allow?"Allow":"Deny")} {a.Right}").DefaultIfEmpty("no permissions"));
        ShareInventory.Text=shares.Count==0?"No shares configured.":string.Join(Environment.NewLine,
            shares.Select(s=>$"{s.Name}  ·  Share: {Rights(s.ShareAcl)}  |  NTFS: {Rights(s.NtfsAcl)}"));
        var domain=server.Server.Directory;
        string[] policies = domain?.Policies.Where(p=>p.Key.Equals("MappedDrive",StringComparison.OrdinalIgnoreCase))
            .Select(p=>$"{p.Name}  ·  {p.Ou}  ·  {p.Value}").ToArray() ?? [];
        PolicyInventory.Text=domain is null?"Configure Active Directory first. Drive policy is set on the domain controller.":
            $"Available OUs: {string.Join(", ",domain.Ous)}{Environment.NewLine}"+
            (policies.Length==0?"No drive mapping policies configured.":string.Join(Environment.NewLine,policies));
        OpenShareDialog.IsEnabled=CreateShare.IsEnabled=SaveShareRead.IsEnabled=SaveNtfsRead.IsEnabled=server.Online;
        OpenPermissionDialog.IsEnabled=server.Online && shares.Count>0;
        if(!server.Online && (ShareDialog.Visibility==Visibility.Visible || PermissionDialog.Visibility==Visibility.Visible))
            CloseFileDialog(null);
        DrivePolicyEditor.IsEnabled=server.Online && domain is not null;
    }

    void OpenShareDialogClick(object sender,RoutedEventArgs e)
    {
        if(!OpenShareDialog.IsEnabled || !ShareManagerContent.IsEnabled)return;
        ShareName.Clear();ShareCreateFeedback.Text="";
        ShareManagerContent.IsEnabled=false;
        ShareDialog.Visibility=Visibility.Visible;
        ShareName.Focus();
    }
    void CloseFileDialog(Button? restoreFocus)
    {
        ShareDialog.Visibility=PermissionDialog.Visibility=Visibility.Collapsed;
        ShareCreateFeedback.Text=SharePermissionFeedback.Text="";
        ShareManagerContent.IsEnabled=true;
        restoreFocus?.Focus();
    }
    void CloseShareDialogClick(object sender,RoutedEventArgs e)=>CloseFileDialog(OpenShareDialog);
    void OpenPermissionDialogClick(object sender,RoutedEventArgs e)
    {
        if(!OpenPermissionDialog.IsEnabled || !ShareManagerContent.IsEnabled)return;
        var names=server.Server.Shares.Select(share=>share.Name).OrderBy(name=>name,StringComparer.OrdinalIgnoreCase).ToArray();
        PermissionShare.ItemsSource=names;
        PermissionShare.SelectedItem=names.Contains(selectedPermissionShare,StringComparer.OrdinalIgnoreCase)
            ?names.First(name=>name.Equals(selectedPermissionShare,StringComparison.OrdinalIgnoreCase)):names[0];
        SharePrincipal.Clear();AllowRead.IsChecked=true;SharePermissionFeedback.Text="";
        ShareManagerContent.IsEnabled=false;
        PermissionDialog.Visibility=Visibility.Visible;
        PermissionShare.Focus();
    }
    void ClosePermissionDialogClick(object sender,RoutedEventArgs e)=>CloseFileDialog(OpenPermissionDialog);
    void ShareDialogKey(object sender,KeyEventArgs e)
    {
        if(e.Key!=Key.Escape || PermissionShare.IsDropDownOpen)return;
        CloseFileDialog(ShareDialog.Visibility==Visibility.Visible?OpenShareDialog:OpenPermissionDialog);
        e.Handled=true;
    }
    void CreateShareClick(object sender,RoutedEventArgs e)
    {
        if(!CreateShare.IsEnabled || ShareDialog.Visibility!=Visibility.Visible)return;
        var name=ShareName.Text.Trim();
        var before=server.Server.Shares.Count;
        Apply(()=>services.Share(server,name),"Share created. Access is denied until permissions are added.");
        if(server.Server.Shares.Count>before)
        {
            selectedPermissionShare=name;
            CloseFileDialog(OpenShareDialog);
        }
        else ShowFileDialogFeedback(ShareCreateFeedback);
    }
    void SaveShareReadClick(object sender,RoutedEventArgs e)=>SetReadPermission(false);
    void SaveNtfsReadClick(object sender,RoutedEventArgs e)=>SetReadPermission(true);
    void SetReadPermission(bool ntfs)
    {
        if(!server.Online || PermissionDialog.Visibility!=Visibility.Visible || PermissionShare.SelectedItem is not string share)return;
        selectedPermissionShare=share;
        Apply(()=>services.SetAcl(server,share,ntfs,SharePrincipal.Text.Trim(),Eits.Core.Access.Read,AllowRead.IsChecked==true),
            ntfs?"NTFS Read permission saved.":"Share Read permission saved.");
        ShowFileDialogFeedback(SharePermissionFeedback);
    }
    void ShowFileDialogFeedback(TextBlock label)
    {
        if(AccessDenied.Visibility==Visibility.Visible)
        {
            CloseFileDialog(null);
            AccessDeniedClose.Focus();
        }
        else label.Text=Feedback.Text;
    }
    void SaveDrivePolicyClick(object sender,RoutedEventArgs e)=>
        Apply(()=>services.SetDriveMapping(server,DrivePolicyName.Text.Trim(),DrivePolicyOu.Text.Trim(),DriveLetter.Text.Trim(),DrivePath.Text.Trim()),
            "Drive policy saved. Refresh drives on the signed-in workstation.");

    internal void SmokeSalesShare()
    {
        static void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        WorkspaceTabs.SelectedItem=FileSharesTab;
        var before=server.Server.Shares.Count;
        Click(OpenShareDialog);
        if(ShareDialog.Visibility!=Visibility.Visible || ShareManagerContent.IsEnabled)
            throw new InvalidOperationException("New share did not open as a dialog.");
        ShareName.Text="Cancelled";Click(CancelShare);
        if(server.Server.Shares.Count!=before || ShareDialog.Visibility!=Visibility.Collapsed || !ShareManagerContent.IsEnabled)
            throw new InvalidOperationException("Cancelling the share dialog did not restore the original state.");
        Click(OpenShareDialog);
        if(ShareName.Text.Length!=0)
            throw new InvalidOperationException("New share kept a cancelled draft.");
        ShareName.Text="Sales"; Click(CreateShare);
        var sales=server.Server.Shares.Single(share=>share.Name=="Sales");
        if(ShareDialog.Visibility!=Visibility.Collapsed || sales.ShareAcl.Count!=0 || sales.NtfsAcl.Count!=0)
            throw new InvalidOperationException("Creating a share did not close the dialog with empty permission lists.");
        Click(OpenShareDialog);ShareName.Text="Other";Click(CreateShare);
        var other=server.Server.Shares.Single(share=>share.Name=="Other");
        Click(OpenPermissionDialog);
        if(!Equals(PermissionShare.SelectedItem,"Other"))
            throw new InvalidOperationException("Permissions did not start on the newly created share.");
        PermissionShare.SelectedItem="Sales";
        SharePrincipal.Text="SalesStaff";Click(SaveShareRead);
        if(sales.ShareAcl.Count!=1 || sales.NtfsAcl.Count!=0)
            throw new InvalidOperationException("Setting Share permission did not preserve the separate NTFS list.");
        Click(SaveNtfsRead);Click(ClosePermissions);
        if(other.ShareAcl.Count!=0 || other.NtfsAcl.Count!=0
            || !ShareInventory.Text.Contains("Share: SalesStaff: Allow Read  |  NTFS: SalesStaff: Allow Read",StringComparison.Ordinal))
            throw new InvalidOperationException("The controls did not show independent permissions for the selected share.");

        services.AddUser(server,"share-smoke-standard","Sales","SimulatedOnly!");
        var session=server.SignedIn;
        try
        {
            server.SignedIn="share-smoke-standard";Refresh();
            var revision=lab.Revision;
            var count=server.Server.Shares.Count;
            var originalShare=sales.ShareAcl.Single();
            var originalNtfs=sales.NtfsAcl.Single();
            void MustRefuse()
            {
                if(AccessDenied.Visibility!=Visibility.Visible || AccessDeniedTitle.Text!=WindowsRights.AccessDeniedTitle
                    || AccessDeniedDetail.Text!=WindowsRights.DirectoryRefusal || lab.Revision!=revision
                    || server.Server.Shares.Count!=count || sales.ShareAcl.Single()!=originalShare
                    || sales.NtfsAcl.Single()!=originalNtfs || other.ShareAcl.Count!=0 || other.NtfsAcl.Count!=0)
                    throw new InvalidOperationException("A standard sign-in changed file shares or did not show Access is denied.");
                Click(AccessDeniedClose);
            }
            Click(OpenShareDialog);ShareName.Text="Denied";Click(CreateShare);MustRefuse();
            foreach(var button in new[]{SaveShareRead,SaveNtfsRead})
            {
                Click(OpenPermissionDialog);PermissionShare.SelectedItem="Sales";
                SharePrincipal.Text="SalesStaff";AllowRead.IsChecked=false;Click(button);MustRefuse();
            }
        }
        finally{server.SignedIn=session;Refresh();}
        WorkspaceTabs.SelectedItem=DrivePolicyTab;
        DrivePolicyName.Text="SalesDrive";DrivePolicyOu.Text="Sales";DriveLetter.Text="S:";DrivePath.Text=SalesDriveLab.SharePath;
        Click(SaveDrivePolicy);
        if(!PolicyInventory.Text.Contains("SalesDrive  ·  Sales  ·  S: "+SalesDriveLab.SharePath,StringComparison.Ordinal))
            throw new InvalidOperationException("The server workspace did not show the saved Sales drive policy.");
    }
}
