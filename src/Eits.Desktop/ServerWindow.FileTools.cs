using System.Windows;
using System.Windows.Controls;
using Eits.Core;

namespace Eits.Desktop;

public partial class ServerWindow
{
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
        CreateShare.IsEnabled=SaveShareRead.IsEnabled=SaveNtfsRead.IsEnabled=server.Online;
        DrivePolicyEditor.IsEnabled=server.Online && domain is not null;
    }

    void OpenShareDialogClick(object sender,RoutedEventArgs e)=>ShareDialog.Visibility=Visibility.Visible;
    void CloseShareDialogClick(object sender,RoutedEventArgs e)=>ShareDialog.Visibility=Visibility.Collapsed;
    void OpenPermissionDialogClick(object sender,RoutedEventArgs e)=>PermissionDialog.Visibility=Visibility.Visible;
    void ClosePermissionDialogClick(object sender,RoutedEventArgs e)=>PermissionDialog.Visibility=Visibility.Collapsed;
    void CreateShareClick(object sender,RoutedEventArgs e)
    {
        var before=server.Server.Shares.Count;
        Apply(()=>services.Share(server,ShareName.Text.Trim()),"Share created. Access is denied until permissions are added.");
        if(server.Server.Shares.Count>before)ShareDialog.Visibility=Visibility.Collapsed;
    }
    void SaveShareReadClick(object sender,RoutedEventArgs e)=>SetReadPermission(false);
    void SaveNtfsReadClick(object sender,RoutedEventArgs e)=>SetReadPermission(true);
    void SetReadPermission(bool ntfs)=>
        Apply(()=>services.SetAcl(server,ShareName.Text.Trim(),ntfs,SharePrincipal.Text.Trim(),Eits.Core.Access.Read,AllowRead.IsChecked==true),
            ntfs?"NTFS Read permission saved.":"Share Read permission saved.");
    void SaveDrivePolicyClick(object sender,RoutedEventArgs e)=>
        Apply(()=>services.SetDriveMapping(server,DrivePolicyName.Text.Trim(),DrivePolicyOu.Text.Trim(),DriveLetter.Text.Trim(),DrivePath.Text.Trim()),
            "Drive policy saved. Refresh drives on the signed-in workstation.");

    internal void SmokeSalesShare()
    {
        static void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        WorkspaceTabs.SelectedItem=FileSharesTab;
        Click(OpenShareDialog);
        if(ShareDialog.Visibility!=Visibility.Visible)
            throw new InvalidOperationException("New share did not open.");
        ShareName.Text="Sales"; Click(CreateShare);
        if(ShareDialog.Visibility!=Visibility.Collapsed)
            throw new InvalidOperationException("Creating a share left the dialog open.");
        Click(OpenPermissionDialog);
        SharePrincipal.Text="SalesStaff";Click(SaveShareRead);Click(SaveNtfsRead);
        if(PermissionDialog.Visibility!=Visibility.Visible)
            throw new InvalidOperationException("Share and NTFS permissions did not stay open.");
        if(!ShareInventory.Text.Contains("Share: SalesStaff: Allow Read  |  NTFS: SalesStaff: Allow Read",StringComparison.Ordinal))
            throw new InvalidOperationException("The server workspace did not show both saved read permissions.");
        WorkspaceTabs.SelectedItem=DrivePolicyTab;
        DrivePolicyName.Text="SalesDrive";DrivePolicyOu.Text="Sales";DriveLetter.Text="S:";DrivePath.Text=SalesDriveLab.SharePath;
        Click(SaveDrivePolicy);
        if(!PolicyInventory.Text.Contains("SalesDrive  ·  Sales  ·  S: "+SalesDriveLab.SharePath,StringComparison.Ordinal))
            throw new InvalidOperationException("The server workspace did not show the saved Sales drive policy.");
    }
}
