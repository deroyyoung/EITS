namespace Eits.Core;

public sealed record WebPage(string Title, string Body)
{
    internal bool Valid() => !string.IsNullOrWhiteSpace(Title) && Title.Length <= 80 &&
        !string.IsNullOrWhiteSpace(Body) && Body.Length <= 256;
}
public enum WebOutcome { InvalidAddress, Offline, DnsFailed, NetworkFailed, ServiceOff, NotFound, Ok }
public sealed record WebResult(WebOutcome Outcome, string Detail, WebPage? Page = null, PacketResult? Packet = null);

/// <summary>One plain-text lab site per server. No browser engine, sockets, or system DNS.</summary>
public sealed class WebSimulation(LabState lab)
{
    public void Configure(Device server, WebPage? page)
    {
        if(server.Kind!=DeviceKind.Server || !server.Online || !lab.Devices.Contains(server))
            throw new InvalidOperationException("Select an online simulated server.");
        if(page is not null && !page.Valid())
            throw new InvalidOperationException("Enter a page title of 1–80 characters and text of 1–256 characters.");
        server.Server.WebHome=page;
        lab.Log(server.Name,page is null?"Stopped simulated HTTP.":"Published the simulated HTTP home page.");
    }

    public WebResult Open(Device client, string input)
    {
        if(client.Kind!=DeviceKind.Computer || !client.Online || !lab.Devices.Contains(client))
            return new(WebOutcome.Offline,"Use the browser on an online simulated PC.");
        var address=input.Trim();
        if(address.Length==0 || address.Length>512 || address.Any(char.IsWhiteSpace) || address.Contains('\\') ||
           !Uri.TryCreate(address.Contains("://",StringComparison.Ordinal)?address:"http://"+address,UriKind.Absolute,out var uri) ||
           uri.Scheme!=Uri.UriSchemeHttp || uri.Port!=80 || uri.UserInfo.Length!=0 ||
           uri.HostNameType is not (UriHostNameType.Dns or UriHostNameType.IPv4 or UriHostNameType.IPv6))
            return new(WebOutcome.InvalidAddress,"Enter a lab host or HTTP address on port 80. HTTPS is not simulated.");

        var host=uri.Host.Trim('[',']');
        if(!IpMath.Parse(host,out _))
        {
            try
            {
                var record=new WindowsServices(lab).Resolve(client,host).FirstOrDefault();
                if(record is null || !IpMath.Parse(record.Address,out _))
                    return new(WebOutcome.DnsFailed,$"DNS: no usable lab record for {host}.");
                host=record.Address;
            }
            catch(InvalidOperationException ex){return new(WebOutcome.DnsFailed,$"DNS: {ex.Message}");}
        }
        var packet=new NetworkEngine(lab).Send(client,host,Traffic.Http);
        if(!packet.Success)return new(WebOutcome.NetworkFailed,$"Network: {packet.Message}",Packet:packet);
        var server=packet.ResponderId is Guid id?lab.Get(id):null;
        if(server is not {Kind:DeviceKind.Server, Server.WebHome: { } home})
            return new(WebOutcome.ServiceOff,$"HTTP service not running at {host}.",Packet:packet);
        if(uri.AbsolutePath!="/")
            return new(WebOutcome.NotFound,$"HTTP 404 — {server.Name} only serves the home page (/).",Packet:packet);
        return new(WebOutcome.Ok,$"HTTP 200 OK • {server.Name} ({host})",home,packet);
    }
}
