using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Eits.Core;

namespace Eits.Desktop;

public partial class PcWindow : Window
{
    const string ClientHelp = """
        ipconfig /all             Show addresses, gateway and DNS
        ipconfig /renew           Request a simulated DHCP lease
        ping <IP|device>          Test reachability in the topology
        tracert <IP|device>       Explain the simulated packet path
        nslookup <name>           Query the PC's configured lab DNS server
        whoami                    Show the current simulated user
        join <domain> [OU]        Join a simulated domain
        signin <user> <password>  Use invented lab credentials only
        signout                   End the lab session
        gpresult /r               Show applied simulated policies
        net use \\SERVER\SHARE    Check simulated share access
        clear                     Clear this terminal
        """;
    readonly Device pc;
    readonly LabShell shell;
    readonly WebSimulation web;
    readonly MailSimulation mail;

    public PcWindow(LabState lab,Device pc)
    {
        if(pc.Kind!=DeviceKind.Computer||lab.Devices.All(d=>!ReferenceEquals(d,pc)))
            throw new ArgumentException("Select a PC from this lab.",nameof(pc));
        this.pc=pc; shell=new(lab); web=new(lab); mail=new(lab);
        InitializeComponent();
        Title=Heading.Text=$"{pc.Name} • Desktop";
        Prompt.Text=$"{pc.Name}>";
        Transcript.Text="Simulated PC terminal. Type help for commands. No Windows shell or live network access.";
        RefreshStatus();
    }

    void RefreshStatus()
    {
        PowerStatus.Text=pc.Online?"Powered on • offline simulation":"Powered off • offline simulation";
        OpenTerminal.IsEnabled=Terminal.IsEnabled=OpenBrowser.IsEnabled=Browser.IsEnabled=OpenMail.IsEnabled=MailTab.IsEnabled=pc.Online;
        static string Present(string value)=>value.Length>0?value:"Not configured";
        NetworkStatus.Text=pc.Online
            ? $"IPv4  {Present(pc.Network.IPv4)}\nIPv6  {Present(pc.Network.IPv6)}\nDNS   {Present(pc.Network.Dns)}"
            : "Power this PC on in the topology inspector to use its desktop apps.";
    }
    void OpenTerminalClick(object sender,RoutedEventArgs e)
    {
        if(!pc.Online)return;
        Apps.SelectedItem=Terminal;
        Command.Focus();
    }
    void OpenBrowserClick(object sender,RoutedEventArgs e)
    {
        if(!pc.Online)return;
        Apps.SelectedItem=Browser;
        Location.Focus();
    }
    void LocationKey(object sender,KeyEventArgs e)
    {
        if(e.Key==Key.Enter){GoClick(sender,e);e.Handled=true;}
    }
    void GoClick(object sender,RoutedEventArgs e)
    {
        if(!pc.Online)return;
        var result=web.Open(pc,Location.Text);
        BrowserStatus.Text=result.Detail;
        PageTitle.Text=result.Page?.Title??"";
        PageBody.Text=result.Page?.Body??(result.Packet is {Success:false} p?string.Join(Environment.NewLine,p.Trace):"");
        PageImage.Source=null;
        PageImage.Visibility=PageImageStatus.Visibility=Visibility.Collapsed;
        PageImageStatus.Text="";
        var imageReply=result.HasImage?web.OpenPageImage(pc,result):result;
        if(imageReply.Image is { } image)
        {
            PageImage.Source=WebImageImporter.ForDisplay(image);
            PageImage.Visibility=Visibility.Visible;
        }
        else if(result.HasImage)
        {
            PageImageStatus.Text=$"Image unavailable: {imageReply.Detail}";
            PageImageStatus.Visibility=Visibility.Visible;
        }
        Location.Focus();
    }
    void OpenMailClick(object sender,RoutedEventArgs e)
    {
        if(!pc.Online)return;
        Apps.SelectedItem=MailTab;
        MailHost.Focus();
    }
    void SendMailClick(object sender,RoutedEventArgs e)
    {
        if(!pc.Online)return;
        try
        {
            var recipient=mail.Send(pc,MailHost.Text,MailTo.Text,MailSubject.Text.Trim(),MailBody.Text);
            MailStatus.Text=$"Delivered to {recipient} inside this lab.";
            MailSubject.Clear();MailBody.Clear();
        }
        catch(InvalidOperationException ex){MailStatus.Text=ex.Message;}
    }
    void ReadMailClick(object sender,RoutedEventArgs e)
    {
        if(!pc.Online)return;
        MailOutput.Clear();
        try
        {
            var inbox=mail.Read(pc,MailHost.Text);
            MailStatus.Text=$"{inbox.Address} • {inbox.Messages.Count} message(s)";
            MailOutput.Text=string.Join(Environment.NewLine+Environment.NewLine,inbox.Messages.Select(m=>
                $"From: {m.From}{Environment.NewLine}Subject: {m.Subject}{Environment.NewLine}{m.Body}"));
        }
        catch(InvalidOperationException ex){MailStatus.Text=ex.Message;}
    }
    void CommandKey(object sender,KeyEventArgs e)
    {
        if(e.Key==Key.Enter){RunClick(sender,e);e.Handled=true;}
    }
    void HelpClick(object sender,RoutedEventArgs e)=>Run("help");
    void RunClick(object sender,RoutedEventArgs e)
    {
        var line=Command.Text.Trim(); Command.Clear(); Run(line);
    }
    void Run(string line)
    {
        if(!pc.Online||line.Length==0)return;
        if(line.Equals("clear",StringComparison.OrdinalIgnoreCase))Transcript.Clear();
        else
        {
            var output=line.Equals("help",StringComparison.OrdinalIgnoreCase)||line=="?"?ClientHelp:shell.Run(pc,line);
            if(Transcript.Text.Length>20000)Transcript.Text=Transcript.Text[^10000..];
            var echo=LabShell.IsSecret(line)?"[credential command hidden]":line;
            Transcript.AppendText($"\n{Prompt.Text} {echo}\n{output}\n");
            Transcript.ScrollToEnd();
        }
        RefreshStatus(); Command.Focus();
    }

    // Uses the same WPF button events as the visible terminal.
    internal void Smoke()
    {
        static void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        void Execute(string line){Command.Text=line;Click(RunButton);}
        Click(OpenTerminal);
        if(Apps.SelectedItem!=Terminal)throw new InvalidOperationException("PC desktop did not open Terminal.");
        Click(HelpButton);
        if(!Transcript.Text.Contains("Query the PC's configured lab DNS server",StringComparison.Ordinal))
            throw new InvalidOperationException("PC Terminal did not show its contextual help.");
        Execute("ipconfig /renew");
        if(!pc.Network.IPv4.StartsWith("10.77.30.",StringComparison.Ordinal)||
           !NetworkStatus.Text.Contains(pc.Network.IPv4,StringComparison.Ordinal))
            throw new InvalidOperationException("PC Terminal did not update the live PC lease and desktop status.");
        Execute("ping 10.77.30.20");
        if(!Transcript.Text.Contains("PASS  PRN01 replied from 10.77.30.20.",StringComparison.Ordinal))
            throw new InvalidOperationException("PC Terminal did not reach the printer on the simulated network.");
        Execute("signin sample fake-password-for-smoke");
        if(!Transcript.Text.Contains("[credential command hidden]",StringComparison.Ordinal)||
           Transcript.Text.Contains("fake-password-for-smoke",StringComparison.Ordinal))
            throw new InvalidOperationException("PC Terminal echoed a practice password.");
        Execute("clear");
        if(Transcript.Text.Length!=0)throw new InvalidOperationException("PC Terminal clear did not clear the output.");
    }

    internal void SmokeBrowser(string target)
    {
        static void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Click(OpenBrowser);
        if(Apps.SelectedItem!=Browser)throw new InvalidOperationException("PC desktop did not open the browser.");
        Location.Text=target;Click(GoButton);
        if(!BrowserStatus.Text.StartsWith("HTTP 200",StringComparison.Ordinal)||PageTitle.Text!="Lab portal"||PageBody.Text!="Hello from SRV01.")
            throw new InvalidOperationException("Browser did not render the simulated server's page.");
        Location.Text=target+"/missing";Click(GoButton);
        if(!BrowserStatus.Text.StartsWith("HTTP 404",StringComparison.Ordinal)||PageTitle.Text.Length!=0||PageBody.Text.Length!=0||PageImage.Source is not null)
            throw new InvalidOperationException("Browser did not clear the prior page and render its HTTP error.");
    }

    internal void SmokeWebImage(string target)
    {
        void Navigate(string address)
        {
            Location.Text=address;
            GoButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        Navigate(target);
        if(PageImage.Source is not System.Windows.Media.Imaging.BitmapSource {PixelWidth:2,PixelHeight:1} ||
           PageImage.Visibility!=Visibility.Visible || PageTitle.Text!="Lab portal")
            throw new InvalidOperationException("Browser did not render the served image on the home page.");
        Navigate(target+WebSimulation.ImagePath);
        if(PageImage.Source is null || PageTitle.Text.Length!=0 || !BrowserStatus.Text.StartsWith("HTTP 200",StringComparison.Ordinal))
            throw new InvalidOperationException("Browser did not open the direct image response.");
        Navigate(target+"/missing");
        if(PageImage.Source is not null||PageImage.Visibility!=Visibility.Collapsed)
            throw new InvalidOperationException("Browser did not clear the image after navigating away.");
    }

    internal void SmokeMail(PcWindow recipient,string host,string subject="Smoke message")
    {
        static void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Click(OpenMail); Click(recipient.OpenMail);
        if(Apps.SelectedItem!=MailTab||recipient.Apps.SelectedItem!=recipient.MailTab)
            throw new InvalidOperationException("PC desktop did not open Email.");
        MailHost.Text=recipient.MailHost.Text=host;
        MailTo.Text="bob@corp.test";MailSubject.Text=subject;MailBody.Text="Sent inside this lab.";
        Click(SendMail);
        if(!MailStatus.Text.StartsWith("Delivered",StringComparison.Ordinal)||MailBody.Text.Length!=0)
            throw new InvalidOperationException("Lab mail compose did not send and clear.");
        Click(recipient.ReadMail);
        if(recipient.MailStatus.Text!="bob@corp.test • 1 message(s)" ||
           !recipient.MailOutput.Text.Contains("alice@corp.test",StringComparison.Ordinal)||
           !recipient.MailOutput.Text.Contains("Sent inside this lab.",StringComparison.Ordinal))
            throw new InvalidOperationException("Lab mail recipient inbox did not display the message.");
        Click(ReadMail);
        if(MailStatus.Text!="alice@corp.test • 0 message(s)" || MailOutput.Text.Length!=0)
            throw new InvalidOperationException("Lab mail did not successfully read Alice's empty inbox.");
    }

    internal void SmokePoweredOff()
    {
        if(OpenTerminal.IsEnabled||Terminal.IsEnabled||OpenBrowser.IsEnabled||Browser.IsEnabled||OpenMail.IsEnabled||MailTab.IsEnabled)throw new InvalidOperationException("Powered-off PC exposes apps.");
        var before=Transcript.Text;
        Command.Text="ipconfig /renew"; RunButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(Transcript.Text!=before||pc.Network.IPv4.Length!=0)
            throw new InvalidOperationException("Powered-off PC accepted a DHCP command.");
    }
}
