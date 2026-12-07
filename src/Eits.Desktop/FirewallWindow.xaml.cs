using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Eits.Core;

namespace Eits.Desktop;

public partial class FirewallWindow : Window
{
    readonly LabState lab;
    readonly Device firewall;
    readonly NetworkEngine network;
    static readonly Traffic[] Protocols=Enum.GetValues<Traffic>();

    public FirewallWindow(LabState lab,Device firewall)
    {
        if(firewall.Kind!=DeviceKind.Firewall||!lab.Devices.Contains(firewall))
            throw new ArgumentException("Select a firewall in this lab.",nameof(firewall));
        this.lab=lab;this.firewall=firewall;network=new(lab);
        InitializeComponent();
        Title=Heading.Text=$"{firewall.Name}  •  Firewall workspace";
        Power.Text=$"{(firewall.Online?"POWERED ON":"POWERED OFF")}  •  Offline packet simulation";
        RuleProtocol.ItemsSource=Protocols.Select(p=>p.ToString()).Prepend("Any (*)").ToArray();
        RuleProtocol.SelectedIndex=0;
        TraceProtocol.ItemsSource=Protocols;
        TraceProtocol.SelectedItem=Traffic.Icmp;
        var nodes=lab.Devices.Where(d=>d.Kind!=DeviceKind.Switch).ToArray();
        TraceSource.ItemsSource=nodes;TraceTarget.ItemsSource=nodes;
        Interfaces.Text=InterfaceSummary();
        Feedback.Text=firewall.Online?"Rules change the loaded lab. Save the lab to keep them.":
            "This firewall is powered off. Power it on in the inspector to edit rules.";
        RefreshRules(-1);
    }

    string InterfaceSummary()
    {
        var links=lab.Links.Where(l=>l.Has(firewall.Id)).ToArray();
        static string Address(string value,int prefix)=>value.Length==0?"—":$"{value}/{prefix}";
        return links.Length==0?"No cables are attached.":string.Join(Environment.NewLine,links.Select((link,i)=>{
            var peer=lab.Get(link.Other(firewall.Id));var local=link.At(firewall.Id);var far=link.At(peer.Id);
            var up=firewall.Online&&peer.Online&&link.Enabled&&local.Enabled&&far.Enabled;
            return $"Port {i+1}  •  {peer.Name}  •  Link {(up?"UP":"DOWN")}"+Environment.NewLine+
                $"   IPv4 {Address(local.Network.IPv4,local.Network.Prefix4)}   IPv6 {Address(local.Network.IPv6,local.Network.Prefix6)}"+Environment.NewLine+
                $"   Local admin {(local.Enabled?"up":"down")}   Peer admin {(far.Enabled?"up":"down")}   Cable {(link.Enabled?"enabled":"disabled")}";
        }));
    }

    void RefreshRules(int selected)
    {
        Rules.ItemsSource=firewall.Rules.Select((r,i)=>
            $"{i+1}.  {(r.Allow?"Allow":"Deny")} {r.Protocol?.ToString()??"Any"}   {r.Source} → {r.Destination}").ToArray();
        Rules.SelectedIndex=selected;
        RuleControls();
    }
    void RuleSelected(object sender,SelectionChangedEventArgs e)
    {
        if(Rules.SelectedIndex>=0&&Rules.SelectedIndex<firewall.Rules.Count)
        {
            var rule=firewall.Rules[Rules.SelectedIndex];
            RuleSource.Text=rule.Source;RuleTarget.Text=rule.Destination;
            RuleProtocol.SelectedIndex=rule.Protocol is Traffic p?Array.IndexOf(Protocols,p)+1:0;
            RuleAction.SelectedIndex=rule.Allow?2:1;
        }
        RuleControls();
    }
    void RuleControls()
    {
        var selected=Rules.SelectedIndex;
        AppendRule.IsEnabled=RuleSource.IsEnabled=RuleTarget.IsEnabled=RuleProtocol.IsEnabled=RuleAction.IsEnabled=firewall.Online;
        ReplaceRule.IsEnabled=RemoveRule.IsEnabled=firewall.Online&&selected>=0;
        MoveUp.IsEnabled=firewall.Online&&selected>0;
        MoveDown.IsEnabled=firewall.Online&&selected>=0&&selected<firewall.Rules.Count-1;
    }

    static bool TryPrefix(string entry,out string canonical)
    {
        canonical=entry.Trim();
        if(canonical=="*")return true;
        if(!IpMath.Cidr(canonical,out var network,out var bits))return false;
        canonical=$"{IpMath.FirstAddress(network,bits)}/{bits}";
        return true;
    }
    bool TryRule(out FirewallRule rule)
    {
        rule=null!;
        if(!firewall.Online)return false;
        if(!TryPrefix(RuleSource.Text,out var source)||!TryPrefix(RuleTarget.Text,out var destination))
        {Feedback.Text="Enter an IPv4/IPv6 CIDR or * in both address fields.";return false;}
        if(RuleAction.SelectedIndex is not(1 or 2)||RuleProtocol.SelectedIndex<0)
        {Feedback.Text="Choose the rule's action and protocol.";return false;}
        var index=RuleProtocol.SelectedIndex;
        rule=new(source,destination,index==0?null:Protocols[index-1],RuleAction.SelectedIndex==2);
        return true;
    }
    void Changed(string message,int selected)
    {
        lab.Log(firewall.Name,message);
        TraceOutput.Clear();
        RefreshRules(selected);
        Feedback.Text=message;
    }
    void AppendClick(object sender,RoutedEventArgs e)
    {
        if(!TryRule(out var rule))return;
        firewall.Rules.Add(rule);Changed("Appended firewall rule.",firewall.Rules.Count-1);
    }
    void ReplaceClick(object sender,RoutedEventArgs e)
    {
        var index=Rules.SelectedIndex;
        if(index<0||index>=firewall.Rules.Count||!TryRule(out var rule))return;
        if(firewall.Rules[index]==rule){Feedback.Text="Rule unchanged.";return;}
        firewall.Rules[index]=rule;Changed("Updated firewall rule.",index);
    }
    void RemoveRuleClick(object sender,RoutedEventArgs e)
    {
        var index=Rules.SelectedIndex;
        if(!firewall.Online||index<0||index>=firewall.Rules.Count)return;
        firewall.Rules.RemoveAt(index);Changed("Removed firewall rule.",Math.Min(index,firewall.Rules.Count-1));
    }
    void MoveUpClick(object sender,RoutedEventArgs e)=>Move(-1);
    void MoveDownClick(object sender,RoutedEventArgs e)=>Move(1);
    void Move(int offset)
    {
        var from=Rules.SelectedIndex;var to=from+offset;
        if(!firewall.Online||from<0||from>=firewall.Rules.Count||to<0||to>=firewall.Rules.Count)return;
        (firewall.Rules[from],firewall.Rules[to])=(firewall.Rules[to],firewall.Rules[from]);
        Changed("Reordered firewall rules.",to);
    }

    void TraceClick(object sender,RoutedEventArgs e)
    {
        if(TraceSource.SelectedItem is not Device source||TraceTarget.SelectedItem is not Device target||
           TraceProtocol.SelectedItem is not Traffic protocol||source==target)
        {TraceOutput.Text="Choose two different devices and a protocol.";return;}
        var packet=network.Send(source,target.Name,protocol);
        var note=packet.Steps.Any(step=>step.DeviceId==firewall.Id && step.Stage==PacketStage.Receive)
            ?$"The test reached {firewall.Name} on the simulated path."
            :$"The test did not arrive at {firewall.Name}.";
        TraceOutput.Text=string.Join(Environment.NewLine,new[]{packet.ToString(),note}.Concat(packet.Trace));
        TraceOutput.ScrollToHome();
    }

    static TextBlock? FindLabel(DependencyObject parent,string expected)
    {
        if(parent is TextBlock text && text.Text==expected)return text;
        for(var i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++)
            if(FindLabel(VisualTreeHelper.GetChild(parent,i),expected) is { } label)return label;
        return null;
    }
    static void CheckReadable(TextBlock label,Border surface)
    {
        static double Luminance(Color color)
        {
            static double Linear(byte value)
            {
                var s=value/255.0;
                return s<=0.04045 ? s/12.92 : Math.Pow((s+0.055)/1.055,2.4);
            }
            return 0.2126*Linear(color.R)+0.7152*Linear(color.G)+0.0722*Linear(color.B);
        }
        if(label.Foreground is not SolidColorBrush foreground || surface.Background is not SolidColorBrush background)
            throw new InvalidOperationException("Firewall trace selector does not set contrasting colors.");
        double a=Luminance(foreground.Color),b=Luminance(background.Color);
        if((Math.Max(a,b)+0.05)/(Math.Min(a,b)+0.05)<4.5)
            throw new InvalidOperationException("Firewall trace selector label has insufficient contrast.");
    }
    void SmokeTraceSelectors()
    {
        WorkspaceTabs.SelectedItem=TraceTab;
        UpdateLayout();
        void Check(ComboBox combo,object selected,string label,string? prompt=null)
        {
            combo.ApplyTemplate();
            var toggle=(ToggleButton)combo.Template.FindName("DropDownToggle",combo);
            toggle.ApplyTemplate();
            var surface=(Border)toggle.Template.FindName("SelectionSurface",toggle);
            if(prompt is not null)
            {
                var hint=(TextBlock)combo.Template.FindName("SelectionPrompt",combo);
                if(combo.SelectedIndex!=-1 || !hint.IsVisible || hint.Text!=prompt)
                    throw new InvalidOperationException("Firewall trace selector did not show its initial prompt.");
                CheckReadable(hint,surface);
            }
            combo.SelectedItem=selected;
            UpdateLayout();
            var presenter=(ContentPresenter)combo.Template.FindName("SelectionLabel",combo);
            var selectedLabel=FindLabel(presenter,label) ??
                throw new InvalidOperationException("Firewall trace selector did not render its selected label.");
            if(!selectedLabel.IsVisible)throw new InvalidOperationException("Firewall trace selected label was hidden.");
            CheckReadable(selectedLabel,surface);

            combo.IsDropDownOpen=true;
            try
            {
                Dispatcher.Invoke(()=>{ },DispatcherPriority.ContextIdle);
                var popup=(Popup)combo.Template.FindName("PART_Popup",combo);
                if(!popup.IsOpen || popup.Child is not Border popupSurface)
                    throw new InvalidOperationException("Firewall trace selector popup did not open.");
                popupSurface.UpdateLayout();
                if(combo.ItemContainerGenerator.ContainerFromItem(selected) is not ComboBoxItem option)
                    throw new InvalidOperationException("Firewall trace selector popup did not generate the expected option.");
                var optionLabel=FindLabel(option,label) ??
                    throw new InvalidOperationException("Firewall trace popup option did not render its label.");
                if(!optionLabel.IsVisible || System.Windows.Automation.AutomationProperties.GetName(optionLabel)!=label)
                    throw new InvalidOperationException("Firewall trace popup option was hidden or lacked an accessible label.");
                var optionSurface=(Border)option.Template.FindName("OptionSurface",option);
                CheckReadable(optionLabel,popupSurface);
                CheckReadable(optionLabel,optionSurface);
            }
            finally{combo.IsDropDownOpen=false;}
        }
        Check(TraceSource,lab.Find("PC01")!,"PC01","Select source");
        Check(TraceTarget,lab.Find("SRV01")!,"SRV01","Select destination");
        Check(TraceProtocol,Traffic.Icmp,"Icmp");
    }

    // The App.xaml Window style does not reach Window subclasses, so without its own Background this window was
    // white while the heading, status and footer text kept the light theme colors. Same fix as SwitchWindow.
    void SmokeContrast()
    {
        MainWindow.SmokeWorkspaceContrast(this);
        var background=((SolidColorBrush)Background).Color;
        Feedback.Text="Contrast check";
        foreach(var text in new[]{Heading,Power,Feedback})
        {
            if(text.Foreground is not SolidColorBrush {Color:var c})
                throw new InvalidOperationException($"Firewall {text.Name} text has no solid color.");
            var ratio=ColorContrast.Ratio(c.R,c.G,c.B,background.R,background.G,background.B);
            if(ratio<ColorContrast.MinimumText)
                throw new InvalidOperationException($"Firewall {text.Name} text contrast is {ratio:0.0}:1, below {ColorContrast.MinimumText}:1.");
        }
        Feedback.Text="";
    }
    internal void Smoke()
    {
        SmokeContrast();
        static void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        void TraceExpect(string expected)
        {
            var revision=lab.Revision;
            Click(RunTrace);
            if(!TraceOutput.Text.Contains(expected,StringComparison.Ordinal)||lab.Revision!=revision)
                throw new InvalidOperationException("Firewall trace did not report the expected read-only decision.");
        }
        if(!Interfaces.Text.Contains("Link UP",StringComparison.Ordinal))throw new InvalidOperationException("Firewall interfaces missing.");
        SmokeTraceSelectors();
        TraceExpect("default deny");
        RuleSource.Text="*";RuleTarget.Text="*";RuleAction.SelectedIndex=2;
        RuleProtocol.SelectedIndex=Array.IndexOf(Protocols,Traffic.Icmp)+1;
        Click(AppendRule);TraceExpect("PASS");
        RuleSource.Text="10.77.41.10/24";RuleAction.SelectedIndex=1;Click(AppendRule);
        if(firewall.Rules.Last().Source!="10.77.41.0/24")throw new InvalidOperationException("Firewall prefix did not normalize.");
        TraceExpect("PASS");Click(MoveUp);TraceExpect("matched deny");
        var revision=lab.Revision;RuleTarget.Text="not a prefix";Click(ReplaceRule);
        if(lab.Revision!=revision)throw new InvalidOperationException("Invalid rule changed the lab.");
        RuleTarget.Text="*";RuleProtocol.SelectedIndex=Array.IndexOf(Protocols,Traffic.Dns)+1;Click(ReplaceRule);
        TraceExpect("PASS");Click(MoveDown);Click(RemoveRule);Click(RemoveRule);TraceExpect("default deny");
        if(firewall.Rules.Count!=0)throw new InvalidOperationException("Firewall rule removal did not restore an empty rule list.");
    }
}
