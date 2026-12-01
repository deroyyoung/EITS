namespace Eits.Core;

public sealed record WebPage(string Title, string Body)
{
    internal bool Valid() => !string.IsNullOrWhiteSpace(Title) && Title.Length <= 80 &&
        !string.IsNullOrWhiteSpace(Body) && Body.Length <= 256;
}
public enum WebOutcome { InvalidAddress, Offline, DnsFailed, NetworkFailed, ServiceOff, NotFound, Ok }
public sealed record WebResult(WebOutcome Outcome, string Detail, WebPage? Page = null, PacketResult? Packet = null)
{
    public bool HasImage { get; init; }
    public WebImage? Image { get; init; }
    internal string? ResolvedAddress { get; init; }
}

/// <summary>One text home page and optional raster image per server. No host network access.</summary>
public sealed class WebSimulation(LabState lab)
{
    public const string ImagePath="/image";

    void RequireOnlineServer(Device server)
    {
        if(server.Kind!=DeviceKind.Server || !server.Online || !lab.Devices.Contains(server))
            throw new InvalidOperationException("Select an online simulated server.");
    }

    public void Configure(Device server, WebPage? page)
    {
        RequireOnlineServer(server);
        if(page is not null && !page.Valid())
            throw new InvalidOperationException("Enter a page title of 1–80 characters and text of 1–256 characters.");
        server.Server.WebHome=page;
        if(page is null)server.Server.WebImage=null;
        lab.Log(server.Name,page is null?"Stopped simulated HTTP.":"Published the simulated HTTP home page.");
    }

    public void ConfigureImage(Device server,WebImage? image)
    {
        RequireOnlineServer(server);
        if(server.Server.WebHome is null)throw new InvalidOperationException("Publish a home page first.");
        if(image is not null&&!image.Valid())throw new InvalidOperationException("Invalid or oversized raster image.");
        var otherBytes=lab.Devices.Where(d=>d!=server).Sum(d=>(long)(d.Server.WebImage?.Bgra.Length??0));
        if(image is not null&&otherBytes+image.Bgra.Length>WebImage.MaxLabBytes)
            throw new InvalidOperationException("This lab can hold up to 2 MiB of decoded image pixels.");
        server.Server.WebImage=image is null?null:image with {Bgra=(byte[])image.Bgra.Clone()};
        lab.Log(server.Name,image is null?"Removed the simulated web image.":"Published the simulated web image.");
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
        if(IpMath.Parse(host,out var literal))return TryAddress(client,literal.ToString(),uri.AbsolutePath);

        string[] addresses;
        try
        {
            addresses=new WindowsServices(lab).Resolve(client,host)
                .Select(r=>IpMath.Parse(r.Address,out var ip)?ip.ToString():null).OfType<string>()
                .Distinct(StringComparer.Ordinal).ToArray();
        }
        catch(InvalidOperationException ex){return new(WebOutcome.DnsFailed,$"DNS: {ex.Message}");}
        if(addresses.Length==0)return new(WebOutcome.DnsFailed,$"DNS: no usable lab record for {host}.");

        WebResult? networkFailure=null, serviceOff=null;
        // Keep the first HTTP response, including 404; unreachable addresses and stopped services
        // are not responses. Bound attempts because DNS records can also come from saved labs.
        const int maxAttempts=16;
        foreach(var addressCandidate in addresses.Take(maxAttempts))
        {
            var result=TryAddress(client,addressCandidate,uri.AbsolutePath);
            if(result.Outcome is WebOutcome.Ok or WebOutcome.NotFound)return result;
            if(result.Outcome==WebOutcome.ServiceOff)serviceOff??=result;
            else networkFailure=result;
        }
        var failure=(serviceOff??networkFailure)!;
        return addresses.Length<=maxAttempts?failure:failure with
        {
            Detail=$"{failure.Detail} Tried {maxAttempts} of {addresses.Length} unique DNS addresses."
        };
    }
    public WebResult OpenPageImage(Device client,WebResult page)
    {
        if(client.Kind!=DeviceKind.Computer || !client.Online || !lab.Devices.Contains(client))
            return new(WebOutcome.Offline,"Use the browser on an online simulated PC.");
        if(page is not {Outcome:WebOutcome.Ok,Page:not null,ResolvedAddress:{ } address,Packet.ResponderId:Guid serverId})
            return new(WebOutcome.NotFound,"No loaded home page to request an image from.");
        // The image is a second HTTP request to the home page's actual responder, not another DNS candidate.
        return TryAddress(client,address,ImagePath,serverId);
    }

    WebResult TryAddress(Device client,string address,string path,Guid? expectedResponder=null)
    {
        var packet=new NetworkEngine(lab).Send(client,address,Traffic.Http);
        if(!packet.Success)return new(WebOutcome.NetworkFailed,$"Network: {packet.Message}",Packet:packet);
        if(expectedResponder is Guid expected && packet.ResponderId!=expected)
            return new(WebOutcome.NetworkFailed,"The original page server no longer answers at this address.",Packet:packet);
        var server=packet.ResponderId is Guid id?lab.Get(id):null;
        if(server is not {Kind:DeviceKind.Server, Server.WebHome: { } home})
            return new(WebOutcome.ServiceOff,$"HTTP service not running at {address}.",Packet:packet);
        string success=$"HTTP 200 OK • {server.Name} ({address})";
        if(path==ImagePath && server.Server.WebImage is { } image && image.Valid())
            return new(WebOutcome.Ok,success,Packet:packet) {Image=image};
        if(path!="/")
            return new(WebOutcome.NotFound,$"HTTP 404 — {server.Name} has no resource at {path}.",Packet:packet);
        return new(WebOutcome.Ok,success,home,packet) {HasImage=server.Server.WebImage is not null,ResolvedAddress=address};
    }
}
