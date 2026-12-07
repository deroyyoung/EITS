using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Input;
using Eits.Core;

namespace Eits.Desktop;

/// <summary>Lab-only switch workspace. Ports, CLI and VLAN views edit the same lab port settings; nothing leaves the simulator.</summary>
public partial class SwitchWindow : Window
{
    readonly LabState lab;
    readonly SwitchConsole console;
    readonly bool online;
    public SwitchWindow(LabState lab,Device device)
    {
        this.lab=lab;console=new(lab,device);online=device.Online;
        InitializeComponent();
        Title=DeviceHeading.Text=$"{device.Name} • Switch";
        DeviceStatus.Text=online?"Online • offline simulation":"Powered off • offline simulation";
        Transcript.Text="Simulated switch console. Type ? for commands in the current mode.";
        Prompt.Text=console.Prompt;
        Refresh();
    }

    void Refresh()
    {
        var alias=(PortList.SelectedItem as SwitchConsole.PortInfo)?.Alias;
        var ports=console.Ports();
        PortList.ItemsSource=ports;
        PortList.SelectedItem=ports.FirstOrDefault(p=>p.Alias==alias)??ports.FirstOrDefault();
        ShowSelected();
        VlanGrid.ItemsSource=console.Vlans();
    }
    void PortChanged(object sender,SelectionChangedEventArgs e)=>ShowSelected();
    void ModeChanged(object sender,RoutedEventArgs e)=>TrunkVlans.IsEnabled=TrunkMode.IsChecked==true;
    void ShowSelected()
    {
        var port=PortList.SelectedItem as SwitchConsole.PortInfo;
        PortEditor.Visibility=port is null?Visibility.Collapsed:Visibility.Visible;
        PortEditor.IsEnabled=online;
        PortDetails.Text=port is null?"Connect a cable in the topology to add a switch port.":$"{port.Alias} → {port.Peer} • {port.Status}";
        PortSummary.Text=port is null?"":port.Trunk?$"Trunk carrying VLANs {port.Vlans}":$"Access port in VLAN {port.AccessVlan}";
        AccessVlan.Text=port?.AccessVlan.ToString(CultureInfo.InvariantCulture)??"";
        TrunkVlans.Text=port is {Trunk:true}?port.Vlans:"";
        AccessMode.IsChecked=port is not {Trunk:true};
        TrunkMode.IsChecked=port is {Trunk:true};
        TrunkVlans.IsEnabled=port is {Trunk:true};
        EnabledPort.IsChecked=port?.Enabled??false;
    }
    void ApplyClick(object sender,RoutedEventArgs e)
    {
        if(PortList.SelectedItem is not SwitchConsole.PortInfo port)return;
        try
        {
            if(!int.TryParse(AccessVlan.Text.Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out var access)||access is <1 or >4094)
                throw new InvalidOperationException("Enter an access VLAN from 1 to 4094.");
            IReadOnlyList<int> trunk=[];
            if(TrunkMode.IsChecked==true)
            {
                if(TrunkVlans.Text.Trim().Length==0)throw new InvalidOperationException("A trunk must carry at least one VLAN. Enter VLANs such as 10,20 or choose Access.");
                trunk=SwitchConsole.ParseList(TrunkVlans.Text.Trim());
            }
            console.ConfigurePort(port.Alias,EnabledPort.IsChecked==true,access,trunk);
            Feedback.Text=$"{port.Alias} configuration applied.";Refresh();
        }
        catch(InvalidOperationException ex){Feedback.Text=ex.Message;}
    }
    void CommandKey(object sender,KeyEventArgs e){if(e.Key==Key.Enter){RunClick(sender,e);e.Handled=true;}}
    void HelpClick(object sender,RoutedEventArgs e)=>Run("?");
    void RunClick(object sender,RoutedEventArgs e)
    {
        var line=Command.Text.Trim();Command.Clear();
        Run(line);
    }
    void Run(string line)
    {
        if(line.Length==0)return;
        var before=lab.Revision;
        var prompt=console.Prompt;
        var result=console.Execute(line);
        if(Transcript.Text.Length>16000)Transcript.Text=Transcript.Text[^8000..];
        Transcript.AppendText($"\n{prompt} {line}"+(result.Text.Length==0?"":$"\n{(result.Succeeded?"":"% ")}{result.Text}"));
        Transcript.ScrollToEnd();
        Prompt.Text=console.Prompt;
        Feedback.Text=result.Succeeded?"":result.Text;
        if(lab.Revision!=before)Refresh();
        Command.Focus();
    }

    /// <summary>Drives the visible controls against a lab with access ports Gi1/0/1–2 in VLAN 10 and trunk Gi1/0/3 carrying 10,20.</summary>
    // The App.xaml Window style does not reach Window subclasses, so without its own Background this window was
    // white while the heading, status and footer text kept the light theme colors (Dot, Windows VM, #71).
    void SmokeContrast()
    {
        MainWindow.SmokeWorkspaceContrast(this);
        var background=((SolidColorBrush)Background).Color;
        Feedback.Text="Contrast check";
        foreach(var text in new[]{DeviceHeading,DeviceStatus,Feedback})
        {
            if(text.Foreground is not SolidColorBrush {Color:var c})
                throw new InvalidOperationException($"Switch {text.Name} text has no solid color.");
            var ratio=ColorContrast.Ratio(c.R,c.G,c.B,background.R,background.G,background.B);
            if(ratio<ColorContrast.MinimumText)
                throw new InvalidOperationException($"Switch {text.Name} text contrast is {ratio:0.0}:1, below {ColorContrast.MinimumText}:1.");
        }
        Feedback.Text="";
    }
    internal void Smoke()
    {
        static void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        SwitchConsole.PortInfo Port(string alias)=>PortList.Items.OfType<SwitchConsole.PortInfo>().Single(p=>p.Alias==alias);
        void Cli(string line)
        {
            Command.Text=line;Click(RunButton);
            if(Feedback.Text.Length!=0)throw new InvalidOperationException($"Switch CLI rejected '{line}': {Feedback.Text}");
        }
        SmokeContrast();
        if(PortList.Items.Count!=3)throw new InvalidOperationException("Switch window did not list the three lab ports.");
        WorkspaceTabs.SelectedItem=VlansTab;
        if(VlanGrid.Items.OfType<SwitchConsole.VlanInfo>().SingleOrDefault(v=>v.Id==10) is not {AccessPorts:"Gi1/0/1, Gi1/0/2",TrunkPorts:"Gi1/0/3"})
            throw new InvalidOperationException("VLAN table did not show VLAN 10 access ports and its trunk.");
        WorkspaceTabs.SelectedItem=PortsTab;
        PortList.SelectedItem=Port("Gi1/0/3");
        if(TrunkMode.IsChecked!=true||TrunkVlans.Text!="10,20"||!TrunkVlans.IsEnabled)
            throw new InvalidOperationException("Ports tab did not show the trunk and its VLANs.");
        PortList.SelectedItem=Port("Gi1/0/2");
        if(AccessMode.IsChecked!=true||AccessVlan.Text!="10"||TrunkVlans.IsEnabled||!PortDetails.Text.Contains("Connected",StringComparison.Ordinal))
            throw new InvalidOperationException("Ports tab did not show the connected access port.");
        AccessVlan.Text="0";Click(ApplyPort);
        if(!Feedback.Text.StartsWith("Enter an access VLAN",StringComparison.Ordinal)||Port("Gi1/0/2").AccessVlan!=10)
            throw new InvalidOperationException("An invalid access VLAN was not rejected.");
        AccessVlan.Text="20";Click(ApplyPort);
        if(Port("Gi1/0/2").AccessVlan!=20)throw new InvalidOperationException("Ports tab did not apply the access VLAN.");
        WorkspaceTabs.SelectedItem=CliTab;
        Cli("show interfaces status");
        if(!Transcript.Text.Split('\n').Any(l=>l.StartsWith("Gi1/0/2",StringComparison.Ordinal)&&l.Contains(" 20 ",StringComparison.Ordinal)))
            throw new InvalidOperationException("Switch CLI did not see the access VLAN applied from Ports.");
        foreach(var line in new[]{"enable","configure terminal","interface Gi1/0/2","switchport access vlan 10","shutdown","interface Gi1/0/3","switchport trunk allowed vlan remove 20","end"})
            Cli(line);
        if(Prompt.Text!=console.Prompt||!Prompt.Text.EndsWith('#')||Prompt.Text.Contains("(config",StringComparison.Ordinal))
            throw new InvalidOperationException("Switch CLI did not return to privileged mode.");
        WorkspaceTabs.SelectedItem=PortsTab;
        PortList.SelectedItem=Port("Gi1/0/2");
        if(AccessVlan.Text!="10"||EnabledPort.IsChecked!=false||!PortDetails.Text.Contains("Disabled",StringComparison.Ordinal))
            throw new InvalidOperationException("Ports tab did not refresh after the CLI changed shared settings.");
        WorkspaceTabs.SelectedItem=VlansTab;
        if(VlanGrid.Items.OfType<SwitchConsole.VlanInfo>().Any(v=>v.Id==20))
            throw new InvalidOperationException("VLAN table still listed VLAN 20 after the CLI removed it from the trunk.");
    }
}
