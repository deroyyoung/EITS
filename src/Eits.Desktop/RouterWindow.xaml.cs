using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Eits.Core;

namespace Eits.Desktop;

public partial class RouterWindow : Window
{
    readonly LabState lab;
    readonly Device device;
    readonly RouterConsole console;
    readonly ChangeSnapshotStore snapshots;
    readonly TerminalHistory consoleHistory=new();
    readonly bool online;
    public RouterWindow(LabState lab,Device device,ChangeSnapshotStore? snapshots=null)
    {
        this.lab=lab;this.device=device;console=new(lab,device);this.snapshots=snapshots??new ChangeSnapshotStore();online=device.Online;
        InitializeComponent();
        Title=DeviceHeading.Text=$"{device.Name} • Router";
        DeviceStatus.Text=online?"Online • offline simulation":"Powered off • offline simulation";
        Transcript.Text="Simulated router console. Type ? for commands in the current mode.";
        Prompt.Text=console.Prompt;
        RefreshInterfaces();
        RefreshSnapshots();
    }

    void RefreshInterfaces()
    {
        var alias=(PortList.SelectedItem as RouterConsole.InterfaceInfo)?.Alias;
        var ports=console.Interfaces();
        PortList.ItemsSource=ports;
        PortList.SelectedItem=ports.FirstOrDefault(p=>p.Alias==alias)??ports.FirstOrDefault();
        ShowSelected();
        RouteGrid.ItemsSource=console.Routes();
    }
    void PortChanged(object sender,SelectionChangedEventArgs e)=>ShowSelected();
    void ShowSelected()
    {
        var port=PortList.SelectedItem as RouterConsole.InterfaceInfo;
        PortEditor.Visibility=port is null?Visibility.Collapsed:Visibility.Visible;
        PortEditor.IsEnabled=online;
        PortDetails.Text=port is null?"Connect a cable in the topology to add an interface.":
            $"{port.Alias} → {port.Peer} • {(port.LinkUp?"Link up":port.Enabled?"Link down":"Administratively down")}";
        Address.Text=port?.IPv4??"";
        Prefix.Text=port?.Prefix.ToString(CultureInfo.InvariantCulture)??"";
        EnabledPort.IsChecked=port?.Enabled??false;
    }
    void ApplyClick(object sender,RoutedEventArgs e)
    {
        if(PortList.SelectedItem is not RouterConsole.InterfaceInfo port)return;
        if(!IpMath.TryIPv4Prefix(Prefix.Text.Trim(),out var prefix))
        { Feedback.Text="Enter an IPv4 prefix (0–32) or contiguous dotted-decimal mask.";return; }
        try
        {
            console.ConfigureInterface(port.Alias,Address.Text.Trim(),prefix,EnabledPort.IsChecked==true);
            Feedback.Text=$"{port.Alias} configuration applied.";RefreshInterfaces();
        }
        catch(InvalidOperationException ex){Feedback.Text=ex.Message;}
    }
    void CommandKey(object sender,KeyEventArgs e)
    {
        if(e.Key==Key.Enter){RunClick(sender,e);e.Handled=true;}
        else if(HandleHistoryKey(e.Key,Keyboard.Modifiers))e.Handled=true;
    }
    bool HandleHistoryKey(Key key,ModifierKeys modifiers)
    {
        if(modifiers!=ModifierKeys.None)return false;
        switch(key)
        {
            case Key.Up:Command.Text=consoleHistory.Previous(Command.Text);break;
            case Key.Down:Command.Text=consoleHistory.Next(Command.Text);break;
            case Key.Escape when Command.Text.Length>0:
                Command.Clear();consoleHistory.ResetNavigation();break;
            default:return false;
        }
        Command.CaretIndex=Command.Text.Length;
        return true;
    }
    void HelpClick(object sender,RoutedEventArgs e)=>Run("?");
    void RunClick(object sender,RoutedEventArgs e)
    {
        var line=Command.Text.Trim();Command.Clear();
        if(line.Length>0)consoleHistory.Record(line);
        Run(line);
    }
    void Run(string line)
    {
        if(line.Length==0)return;
        var before=lab.Revision;
        var prompt=console.Prompt;
        var result=console.Execute(line);
        if(Transcript.Text.Length>16000)Transcript.Text=Transcript.Text[^8000..];
        Transcript.AppendText($"\n{prompt} {(LabShell.IsSecret(line)?"[credential command hidden]":line)}"+(result.Text.Length==0?"":$"\n{(result.Succeeded?"":"% ")}{result.Text}"));
        Transcript.ScrollToEnd();
        Prompt.Text=console.Prompt;
        Feedback.Text=result.Succeeded?"":result.Text;
        if(lab.Revision!=before)RefreshInterfaces();
        Command.Focus();
    }
    void RefreshSnapshots(bool showComparison=true)
    {
        var pair=snapshots.Get(device.Id);
        CompareSnapshotsButton.IsEnabled=pair.CanCompare;
        ClearSnapshotsButton.IsEnabled=pair.Before is not null||pair.After is not null;
        SnapshotStatus.Text=$"Pre-check: {(pair.Before is null?"not captured":"captured")}   •   Post-check: {(pair.After is null?"not captured":"captured")}";
        if(pair.CanCompare&&showComparison)
            SnapshotReport.Text=snapshots.Compare(device.Id);
        else if(pair.After is not null)
            SnapshotReport.Text=ChangeSnapshot.Format(pair.After)+"\n\nCapture Pre-check to compare before and after.";
        else if(pair.Before is not null)
            SnapshotReport.Text=ChangeSnapshot.Format(pair.Before)+"\n\nMake your change, then capture Post-check to compare.";
        else
            SnapshotReport.Text="Commands recorded for this router:\n"+string.Join("\n",ChangeSnapshot.Commands(device.Kind).Select(c=>"  • "+c))+"\n\nCapture Pre-check before making a change.";
    }
    void CapturePreCheckClick(object sender,RoutedEventArgs e)
    {
        snapshots.CaptureBefore(lab,device);
        RefreshSnapshots(showComparison:false);
        Feedback.Text="Pre-check snapshot captured (read-only).";
    }
    void CapturePostCheckClick(object sender,RoutedEventArgs e)
    {
        snapshots.CaptureAfter(lab,device);
        RefreshSnapshots(showComparison:true);
        Feedback.Text=snapshots.Get(device.Id).CanCompare?"Post-check captured and compared (read-only).":"Post-check snapshot captured (read-only).";
    }
    void CompareSnapshotsClick(object sender,RoutedEventArgs e)
    {
        if(!snapshots.Get(device.Id).CanCompare)return;
        SnapshotReport.Text=snapshots.Compare(device.Id);
        Feedback.Text="Compared Pre-check and Post-check snapshots (read-only).";
    }
    void ClearSnapshotsClick(object sender,RoutedEventArgs e)
    {
        snapshots.Remove(device.Id);
        RefreshSnapshots(showComparison:false);
        Feedback.Text="Cleared snapshots for this router.";
    }
    // The App.xaml Window style does not reach Window subclasses, so without its own Background this window was
    // white while the heading, status and footer text kept the light theme colors. Same fix as SwitchWindow.
    void SmokeContrast()
    {
        MainWindow.SmokeWorkspaceContrast(this);
        var background=((SolidColorBrush)Background).Color;
        Feedback.Text="Contrast check";
        foreach(var text in new[]{DeviceHeading,DeviceStatus,Feedback})
        {
            if(text.Foreground is not SolidColorBrush {Color:var c})
                throw new InvalidOperationException($"Router {text.Name} text has no solid color.");
            var ratio=ColorContrast.Ratio(c.R,c.G,c.B,background.R,background.G,background.B);
            if(ratio<ColorContrast.MinimumText)
                throw new InvalidOperationException($"Router {text.Name} text contrast is {ratio:0.0}:1, below {ColorContrast.MinimumText}:1.");
        }
        Feedback.Text="";
    }
    internal void Smoke()
    {
        SmokeContrast();
        static void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(PortList.Items.Count!=2)throw new InvalidOperationException("Router window did not list the two lab interfaces.");
        WorkspaceTabs.SelectedItem=RoutesTab;
        if(!RouteGrid.Items.OfType<RouterConsole.RouteInfo>().Any(r=>r.Destination=="2001:db8:10::/64"))
            throw new InvalidOperationException("Routing table did not show the connected IPv6 subnet.");
        WorkspaceTabs.SelectedItem=SnapshotsTab;
        var revBeforePre=lab.Revision;
        Click(CapturePreCheckButton);
        if(lab.Revision!=revBeforePre||CompareSnapshotsButton.IsEnabled||!ClearSnapshotsButton.IsEnabled)
            throw new InvalidOperationException("Router Pre-check snapshot mutated the lab or did not update controls.");
        WorkspaceTabs.SelectedItem=InterfaceTab;
        var originalAddress=Address.Text;
        Address.Text="10.77.10.2";
        Click(ApplyInterface);
        WorkspaceTabs.SelectedItem=CliTab;
        Command.Text="show ip interface brief";Click(RunButton);
        if(!Transcript.Text.Contains("10.77.10.2/24",StringComparison.Ordinal))
            throw new InvalidOperationException("Router CLI did not see the IPv4 address applied from Interfaces.");
        foreach(var line in new[]{"enable","configure terminal","interface Gi0/0","ip address "+originalAddress+" 255.255.255.0","shutdown"})
        { Command.Text=line;Click(RunButton); }
        Command.Text="signin placeholder history-secret-sentinel";Click(RunButton);
        Command.Text="unfinished draft";
        if(HandleHistoryKey(Key.Up,ModifierKeys.Shift) ||
           !HandleHistoryKey(Key.Up,ModifierKeys.None) || Command.Text!="shutdown" ||
           !HandleHistoryKey(Key.Down,ModifierKeys.None) || Command.Text!="unfinished draft" ||
           Transcript.Text.Contains("history-secret-sentinel",StringComparison.Ordinal))
            throw new InvalidOperationException("Router console history did not recall commands safely and restore the draft.");
        WorkspaceTabs.SelectedItem=SnapshotsTab;
        var revBeforePost=lab.Revision;
        Click(CapturePostCheckButton);
        if(lab.Revision!=revBeforePost||!CompareSnapshotsButton.IsEnabled||!SnapshotReport.Text.Contains(" - ",StringComparison.Ordinal)||!SnapshotReport.Text.Contains(" + ",StringComparison.Ordinal))
            throw new InvalidOperationException("Router Post-check comparison did not report the interface shutdown diff read-only.");
        Click(ClearSnapshotsButton);
        if(CompareSnapshotsButton.IsEnabled||ClearSnapshotsButton.IsEnabled)
            throw new InvalidOperationException("Router Clear snapshots did not reset the pair.");
        WorkspaceTabs.SelectedItem=RoutesTab;
        if(RouteGrid.Items.OfType<RouterConsole.RouteInfo>().Any(r=>r.Destination=="2001:db8:10::/64"))
            throw new InvalidOperationException("Routing table retained a connected route after its port was shut down.");
        WorkspaceTabs.SelectedItem=InterfaceTab;
        if(Address.Text!=originalAddress || EnabledPort.IsChecked!=false || !PortDetails.Text.Contains("Administratively down",StringComparison.Ordinal))
            throw new InvalidOperationException("Router Interfaces did not refresh after the CLI changed its shared settings.");
    }
}
