using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Eits.Core;

namespace Eits.Desktop;

public partial class ServerWindow : Window
{
    readonly Device server;
    readonly LabShell shell;
    readonly WindowsServices services;
    readonly TerminalHistory history=new();

    public ServerWindow(LabState lab,Device server)
    {
        if(server.Kind!=DeviceKind.Server || !lab.Devices.Contains(server))
            throw new ArgumentException("Select a server in this lab.",nameof(server));
        this.server=server;
        shell=new(lab);
        services=new(lab);
        InitializeComponent();
        Title=Heading.Text=$"{server.Name}  •  Server workspace";
        Prompt.Text=$"PS {server.Name}>";
        Transcript.Text="Simulated console. Type help for supported commands; no host commands can run.";
        Feedback.Text=server.Online?"Changes apply to the current lab. Save the lab to keep them.":
            "Power this server on in the topology inspector to make changes.";
        Refresh(true);
    }

    static string Display(string value)=>string.IsNullOrEmpty(value)?"—":value;
    static string Address(string value,int prefix)=>string.IsNullOrEmpty(value)?"—":$"{value}/{prefix}";
    void Refresh(bool scopeFields=false)
    {
        var roles=server.Server; var net=server.Network; var scope=roles.Scope;
        Power.Text=$"{(server.Online?"POWERED ON":"POWERED OFF")}  •  Server 2022 administration simulation";
        Overview.Text=$"""
            IPv4   {Address(net.IPv4,net.Prefix4)}   · Gateway {Display(net.Gateway4)}
            IPv6   {Address(net.IPv6,net.Prefix6)}   · Gateway {Display(net.Gateway6)}
            Configured DNS   {Display(net.Dns)}

            Active Directory    {roles.Directory?.Name??"Not configured"}
            Group Policy        {roles.Directory?.Policies.Count??0} configured
            DNS                 {(roles.DnsEnabled?$"Configured · {roles.Records.Count} record(s)":"Not configured")}
            DHCP                {(scope is null?"Not configured":$"Configured · {scope.Leases.Count} lease(s)")}
            File sharing        {roles.Shares.Count} share(s)
            Web                 {(roles.WebHome is null?"Not published":roles.WebHome.Title)}
            Mail                {(roles.Mail is null?"Not configured":$"{roles.Mail.Domain} · {(roles.Mail.Enabled?"Enabled":"Stopped")}")}
            """;
        DnsStatus.Text=roles.DnsEnabled?$"DNS configured · {roles.Records.Count} record(s)":"DNS not configured";
        DnsRecords.Text=roles.Records.Count==0?"No DNS records.":string.Join(Environment.NewLine,
            roles.Records.Select(r=>$"{r.Name}   →   {r.Address}"));
        DhcpStatus.Text=scope is null?"No IPv4 scope configured":
            $"Scope {scope.Start} – {scope.End}/{scope.Prefix} · {scope.Leases.Count} lease(s)";
        if(scopeFields)
        {
            FirstAddress.Text=scope?.Start??"";
            LastAddress.Text=scope?.End??"";
            ScopePrefix.Text=(scope?.Prefix??24).ToString(CultureInfo.InvariantCulture);
            ScopeGateway.Text=scope?.Gateway??"";
            ScopeDns.Text=scope?.Dns??"";
        }
        RefreshFileTools();
        EnableDns.IsEnabled=server.Online&&!roles.DnsEnabled;
        AddRecord.IsEnabled=server.Online&&roles.DnsEnabled;
        ApplyScope.IsEnabled=RunButton.IsEnabled=Command.IsEnabled=server.Online;
    }

    void Apply(Action action,string success,bool reloadScope=false)
    {
        if(!server.Online)return;
        try{action();Feedback.Text=success;Refresh(reloadScope);}
        catch(Exception e) when(e is InvalidOperationException or ArgumentException){Feedback.Text=e.Message;}
    }
    void EnableDnsClick(object sender,RoutedEventArgs e)
    {
        if(!server.Server.DnsEnabled)Apply(()=>services.DnsEnable(server),"DNS enabled.");
    }
    void AddRecordClick(object sender,RoutedEventArgs e)=>
        Apply(()=>services.DnsAdd(server,RecordName.Text.Trim(),RecordAddress.Text.Trim()),"DNS record added.");
    void ApplyScopeClick(object sender,RoutedEventArgs e)
    {
        if(!server.Online)return;
        if(!int.TryParse(ScopePrefix.Text.Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out var prefix))
        {
            Feedback.Text="Enter the scope prefix as a number.";return;
        }
        var start=FirstAddress.Text.Trim();var end=LastAddress.Text.Trim();
        var gateway=ScopeGateway.Text.Trim();var dns=ScopeDns.Text.Trim();
        if(server.Server.Scope is { } scope &&
           (scope.Start,scope.End,scope.Prefix,scope.Gateway,scope.Dns)==(start,end,prefix,gateway,dns))
        {
            Feedback.Text="The scope is already configured with these settings.";return;
        }
        Apply(()=>services.SetScope(server,start,end,prefix,gateway,dns),"IPv4 scope applied.",true);
    }

    void CommandKey(object sender,KeyEventArgs e)
    {
        if(e.Key==Key.Enter){RunClick(sender,e);e.Handled=true;return;}
        e.Handled=TryRecall(e.Key,Keyboard.Modifiers);
    }
    bool TryRecall(Key key,ModifierKeys modifiers)
    {
        if(modifiers!=ModifierKeys.None || key is not (Key.Up or Key.Down))return false;
        var text=key==Key.Up?history.Previous(Command.Text):history.Next(Command.Text);
        Command.Text=text;
        Command.CaretIndex=text.Length;
        return true;
    }
    void HelpClick(object sender,RoutedEventArgs e)=>Append(LabShell.Help);
    void RunClick(object sender,RoutedEventArgs e)
    {
        if(!server.Online)return;
        var line=Command.Text.Trim();Command.Clear();
        history.Record(line);
        if(line.Length==0)return;
        var previousScope=server.Server.Scope;
        var output=shell.Run(server,line);
        var echo=LabShell.IsSecret(line)?"[credential command hidden]":line;
        Append($"{Prompt.Text} {echo}{Environment.NewLine}{output}");
        // Updating roles should not overwrite an unrelated unsaved DHCP form.
        Refresh(!ReferenceEquals(previousScope,server.Server.Scope));
        Command.Focus();
    }
    void Append(string text)
    {
        if(Transcript.Text.Length>20000)Transcript.Text=Transcript.Text[^10000..];
        Transcript.AppendText(Environment.NewLine+text);Transcript.ScrollToEnd();
    }

    internal void Smoke()
    {
        static void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(!Overview.Text.Contains(server.Network.IPv4,StringComparison.Ordinal) || !Overview.Text.Contains("Active Directory",StringComparison.Ordinal))
            throw new InvalidOperationException("Server dashboard is missing addressing and roles.");
        Click(EnableDns);
        RecordName.Text="workspace.corp.test";RecordAddress.Text=server.Network.IPv4;Click(AddRecord);
        WorkspaceTabs.SelectedItem=ConsoleTab;
        Command.Text="Get-DnsServerResourceRecord";Click(RunButton);
        if(!Transcript.Text.Contains("workspace.corp.test",StringComparison.Ordinal) || !DnsRecords.Text.Contains("workspace.corp.test",StringComparison.Ordinal))
            throw new InvalidOperationException("The server console could not read the DNS record added through the form.");
        Command.Text="user add alice Users never-print-this";Click(RunButton);
        if(Transcript.Text.Contains("never-print-this",StringComparison.Ordinal) ||
           !Transcript.Text.Contains("[credential command hidden]",StringComparison.Ordinal))
            throw new InvalidOperationException("The server console exposed a lab credential.");
        void Recall(Key key,string expected)
        {
            var source=PresentationSource.FromVisual(this)
                ?? throw new InvalidOperationException("Server workspace has no input source.");
            var args=new KeyEventArgs(Keyboard.PrimaryDevice,source,0,key){RoutedEvent=Keyboard.PreviewKeyDownEvent};
            Command.RaiseEvent(args);
            if(!args.Handled || Command.Text!=expected || Command.CaretIndex!=expected.Length)
                throw new InvalidOperationException($"Server history failed to handle {key} safely.");
        }
        Command.Text="Get-DnsServer";
        Recall(Key.Up,"Get-DnsServerResourceRecord");
        Recall(Key.Down,"Get-DnsServer");
        Command.Text="  SiGnIn sample \"never-recall-draft\"";
        Recall(Key.Up,"Get-DnsServerResourceRecord");
        Recall(Key.Down,"");
        if(TryRecall(Key.Up,ModifierKeys.Shift))
            throw new InvalidOperationException("Server history captured modified arrow keys.");
        FirstAddress.Text="10.77.30.100";LastAddress.Text="10.77.30.120";ScopePrefix.Text="24";ScopeDns.Text=server.Network.IPv4;
        Click(ApplyScope);
        if(server.Server.Scope is not {Start:"10.77.30.100",End:"10.77.30.120"} ||
           !Overview.Text.Contains("Configured · 0 lease(s)",StringComparison.Ordinal))
            throw new InvalidOperationException("The new DHCP scope did not appear in the overview.");
        var applied=server.Server.Scope;
        ScopePrefix.Text="99";Click(ApplyScope);
        if(!ReferenceEquals(applied,server.Server.Scope))
            throw new InvalidOperationException("The DHCP form accepted an invalid prefix.");
    }
}
