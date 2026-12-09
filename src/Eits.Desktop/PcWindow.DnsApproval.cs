using System.Windows;
using System.Windows.Input;
using Eits.Core;

namespace Eits.Desktop;

public partial class PcWindow
{
    (Guid Session, string Address)? pendingDnsApproval;

    void RequestDnsApprovalClick(object sender,RoutedEventArgs e)
    {
        if(!Ready||pc.DesktopSessionId==Guid.Empty||WindowsRights.CanChangeClientDns(lab,pc)||
            Apps.SelectedItem!=SettingsTab||Ipv4Dialog.Visibility!=Visibility.Visible||pendingDnsApproval is not null)return;
        var address=SettingsDns.Text.Trim();
        pendingDnsApproval=(pc.DesktopSessionId,address);
        PendingDnsSummary.Text=address.Length==0?"Requested change: clear the preferred DNS server.":
            $"Requested change: set the preferred DNS server to {address}.";
        PcDnsAdminUser.Text=@".\Administrator";
        PcDnsAdminPassword.Clear();
        DnsApprovalError.Text="";
        Apps.IsEnabled=Taskbar.IsEnabled=false;
        PcDnsApproval.Visibility=Visibility.Visible;
        FocusDnsApprovalPassword();
    }

    void FocusDnsApprovalPassword()
    {
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input,new Action(()=>{
            if(PcDnsAdminPassword.IsVisible)PcDnsAdminPassword.Focus();
        }));
    }

    void CloseDnsApproval()
    {
        pendingDnsApproval=null;
        PcDnsAdminPassword.Clear();
        PcDnsAdminUser.Clear();
        DnsApprovalError.Text="";
        PendingDnsSummary.Text="";
        PcDnsApproval.Visibility=Visibility.Collapsed;
        Apps.IsEnabled=Taskbar.IsEnabled=Ready;
    }

    void ConfirmDnsApprovalClick(object sender,RoutedEventArgs e)
    {
        if(pendingDnsApproval is not { } request)return;
        try
        {
            WorkstationAccounts.SetDnsWithLocalApproval(lab,pc,request.Session,PcDnsAdminUser.Text,
                PcDnsAdminPassword.Password,request.Address);
        }
        catch(InvalidOperationException ex) when(ex.Message==WindowsServices.IncorrectSignIn)
        {
            DnsApprovalError.Text=ex.Message;
            FocusDnsApprovalPassword();
            return;
        }
        catch(InvalidOperationException ex)
        {
            CloseDnsApproval();
            SettingsFeedback.Text=ex.Message;
            FocusNetworkControl(SettingsDns);
            return;
        }
        finally { PcDnsAdminPassword.Clear(); }

        CloseDnsApproval();
        SettingsDns.Text=pc.Network.Dns;
        RefreshStatus();
        SettingsFeedback.Text="DNS saved with local administrator approval. Still signed in as "+WorkstationAccounts.Identity(pc)+".";
        FocusNetworkControl(SettingsDns);
    }

    void CancelDnsApprovalClick(object sender,RoutedEventArgs e)
    {
        if(pendingDnsApproval is null)return;
        CloseDnsApproval();
        SettingsDns.Text=pc.Network.Dns;
        SettingsFeedback.Text="Administrator approval was cancelled. DNS was not changed.";
        FocusNetworkControl(RequestDnsApproval);
    }

    void DnsApprovalKey(object sender,KeyEventArgs e)
    {
        if(e.Key==Key.Escape)CancelDnsApprovalClick(sender,e);
        else if(e.Key==Key.Enter && ReferenceEquals(e.OriginalSource,PcDnsAdminPassword))
            ConfirmDnsApprovalClick(sender,e);
        else return;
        e.Handled=true;
    }

    void SmokeDnsApproval(string original)
    {
        static void Click(System.Windows.Controls.Button button)
            =>button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        var session=pc.DesktopSessionId;
        const string desired="10.9.9.53";
        const string stagedLater="10.9.9.54";
        var events=lab.Events.Count;
        SettingsDns.Text=desired; Click(RequestDnsApproval);
        if(PcDnsApproval.Visibility!=Visibility.Visible||Apps.IsEnabled||Taskbar.IsEnabled||
            !PendingDnsSummary.Text.Contains(desired,StringComparison.Ordinal))
            throw new InvalidOperationException("The DNS approval did not isolate and describe the requested change.");
        static bool Uses(System.Windows.Media.Brush brush, byte r, byte g, byte b)
            =>brush is System.Windows.Media.SolidColorBrush solid&&solid.Color==System.Windows.Media.Color.FromRgb(r,g,b);
        if(!Uses(PcDnsApprovalCard.Background,245,248,253)||!Uses(DnsApprovalTitle.Foreground,21,41,66)||
           !Uses(PendingDnsSummary.Foreground,21,41,66)||
           DnsApprovalNo.Content is not System.Windows.Controls.TextBlock no||!Uses(no.Foreground,21,41,66)||
           DnsApprovalYes.Content is not System.Windows.Controls.TextBlock yes||!Uses(yes.Foreground,255,255,255))
            throw new InvalidOperationException("DNS approval text or a button label lost contrast against its background.");
        Click(DnsApprovalNo);
        if(PcDnsApproval.Visibility!=Visibility.Collapsed||!Apps.IsEnabled||!Taskbar.IsEnabled||
            pc.Network.Dns!=original||SettingsDns.Text!=original||pc.DesktopSessionId!=session||lab.Events.Count!=events)
            throw new InvalidOperationException("Cancelling DNS approval did not restore the unchanged lab and UI.");
        SettingsDns.Text=desired; Click(RequestDnsApproval);
        PcDnsAdminPassword.Password="not-a-valid-lab-password"; Click(DnsApprovalYes);
        if(PcDnsApproval.Visibility!=Visibility.Visible||pc.Network.Dns!=original||pc.DesktopSessionId!=session||
            lab.Events.Count!=events||PcDnsAdminPassword.Password.Length!=0||DnsApprovalError.Text!=WindowsServices.IncorrectSignIn)
            throw new InvalidOperationException("A wrong DNS approval password was not cleanly refused.");
        SettingsDns.Text=stagedLater; // The dialog can approve only the captured value.
        PcDnsAdminPassword.Password=WorkstationAccounts.PracticePassword; Click(DnsApprovalYes);
        if(PcDnsApproval.Visibility!=Visibility.Collapsed||PcDnsAdminPassword.Password.Length!=0||
            pc.Network.Dns!=desired||SettingsDns.Text!=desired||pc.DesktopSessionId!=session||
            pc.LocalRole!=LocalPcRole.Standard||pc.SignedIn.Length!=0||ApplyDns.IsEnabled||
            WindowsRights.CanChangeClientDns(lab,pc)||!SettingsFeedback.Text.Contains("Still signed in",StringComparison.Ordinal))
            throw new InvalidOperationException("DNS approval did not write exactly one staged change without elevation.");
        var approvedEvents=lab.Events.Count;
        Click(DnsApprovalYes); // No saved permission to reuse.
        if(lab.Events.Count!=approvedEvents||pc.Network.Dns!=desired)
            throw new InvalidOperationException("A finished approval could be submitted again.");
        WorkstationAccounts.SetDnsWithLocalApproval(lab,pc,session,@".\Administrator",WorkstationAccounts.PracticePassword,original);
        RefreshStatus();
    }
}
