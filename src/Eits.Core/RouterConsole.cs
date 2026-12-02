using System.Net;
using System.Net.Sockets;

namespace Eits.Core;

public sealed class RouterConsole
{
    enum Mode { User, Privileged, Configuration, Interface }
    sealed record PortBinding(string Alias, Link Cable);
    public sealed record InterfaceInfo(string Alias,string Peer,string IPv4,int Prefix,bool Enabled,bool LinkUp);
    public sealed record Reply(bool Succeeded,string Text);
    readonly StartupConfiguration startup;
    readonly LabState lab;
    readonly Device router;
    readonly PortBinding[] ports;
    Mode mode;
    PortBinding? selected;

    public RouterConsole(LabState lab,Device router)
    {
        if(router.Kind != DeviceKind.Router || !lab.Devices.Contains(router))
            throw new ArgumentException("Select a router in this lab.",nameof(router));
        this.lab=lab;this.router=router;
        startup=new(lab,router);
        ports=lab.Links.Where(l=>l.Has(router.Id)).Select((l,i)=>new PortBinding($"Gi0/{i}",l)).ToArray();
    }

    public string Prompt=>router.Name+(mode switch {
        Mode.User=>">",Mode.Privileged=>"#",Mode.Configuration=>"(config)#",_=>"(config-if)#"
    });
    public string Help=>mode switch
    {
        Mode.User => "enable | show ip interface brief | show ip route | ?",
        Mode.Privileged => "configure terminal | disable | show ip interface brief | show ip route | show running-config | show startup-config | copy running-config startup-config | reload | ?",
        Mode.Configuration => "interface <Gi0/n> | ip route <destination> <mask> <next-hop> | no ip route <destination> <mask> <next-hop> | exit | end | ?",
        _ => "ip address <IPv4> <mask> | no ip address | shutdown | no shutdown | exit | end | ?"
    };

    InterfaceInfo Describe(PortBinding port)
    {
        var local=port.Cable.At(router.Id);
        var peer=lab.Get(port.Cable.Other(router.Id));
        return new(port.Alias,peer.Name,local.Network.IPv4,local.Network.Prefix4,local.Enabled,
            router.Online && peer.Online && port.Cable.Enabled && local.Enabled && port.Cable.At(peer.Id).Enabled);
    }
    public IReadOnlyList<InterfaceInfo> Interfaces()=>ports.Where(p=>lab.Links.Contains(p.Cable)).Select(Describe).ToArray();

    PortBinding FindPort(string alias)
    {
        const string full="gigabitethernet";
        if(alias.StartsWith(full,StringComparison.OrdinalIgnoreCase)) alias="Gi"+alias[full.Length..];
        return ports.FirstOrDefault(p=>p.Alias.Equals(alias,StringComparison.OrdinalIgnoreCase)&&lab.Links.Contains(p.Cable))
            ?? throw new InvalidOperationException("Interface not found. Connect a cable and use show ip interface brief to see available interfaces.");
    }
    void RequireOnline()
    {
        if(!router.Online || !lab.Devices.Contains(router)) throw new InvalidOperationException("Power on the router in the lab first.");
    }
    static IPAddress IPv4(string value)
    {
        if(!IpMath.Parse(value,out var ip)||ip.AddressFamily!=AddressFamily.InterNetwork)
            throw new InvalidOperationException("Enter a valid dotted IPv4 address.");
        return ip;
    }
    static int Prefix(string mask)
    {
        var bytes=IPv4(mask).GetAddressBytes();int prefix=0;bool zero=false;
        foreach(var b in bytes)
            for(var bit=7;bit>=0;bit--)
                if((b&(1<<bit))==0)zero=true;
                else if(zero)throw new InvalidOperationException("Use a contiguous subnet mask, such as 255.255.255.0.");
                else prefix++;
        return prefix;
    }
    void Update(PortBinding port,string? address=null,int? prefix=null,bool? enabled=null)
    {
        RequireOnline();
        if(!lab.Links.Contains(port.Cable))throw new InvalidOperationException("This interface is no longer connected.");
        var local=port.Cable.At(router.Id);
        bool changed=(address!=null&&local.Network.IPv4!=address)||(prefix!=null&&local.Network.Prefix4!=prefix)||(enabled!=null&&local.Enabled!=enabled);
        if(!changed)return;
        if(address!=null)local.Network.IPv4=address;
        if(prefix.HasValue)local.Network.Prefix4=prefix.Value;
        if(enabled.HasValue)local.Enabled=enabled.Value;
        lab.Log(router.Name,$"{port.Alias}: {(local.Network.IPv4==""?"no IPv4 address":$"{local.Network.IPv4}/{local.Network.Prefix4}")}; {(local.Enabled?"enabled":"administratively down")}.");
    }
    public void ConfigureInterface(string alias,string address,int prefix,bool enabled)
    {
        if(prefix is <0 or >32)throw new InvalidOperationException("IPv4 prefix must be 0–32.");
        Update(FindPort(alias),address.Length==0?"":IPv4(address).ToString(),prefix,enabled);
    }

    string ShowInterfaces()
    {
        var rows=Interfaces();
        return rows.Count==0 ? "No interfaces. Connect a cable to the router first." :
            $"{"Interface",-12}{"IPv4 address",-23}{"Status",-24}Peer\n"+string.Join("\n",rows.Select(i=>
                $"{i.Alias,-12}{(i.IPv4.Length==0?"unassigned":$"{i.IPv4}/{i.Prefix}"),-23}{(i.LinkUp?"up/up":i.Enabled?"down/down":"administratively down"),-24}{i.Peer}"));
    }
    public sealed record RouteInfo(string Family,string Kind,string Destination,string NextHop,string Interface,string Status);
    public IReadOnlyList<RouteInfo> Routes()
    {
        var active=ports.Where(p=>lab.Links.Contains(p.Cable)&&Describe(p).LinkUp).ToArray();
        var rows=new List<RouteInfo>();
        foreach(bool v6 in new[]{false,true})
        {
            var family=v6?AddressFamily.InterNetworkV6:AddressFamily.InterNetwork;
            string label=v6?"IPv6":"IPv4";
            var addressed=active.Select(p=>(p,p.Cable.At(router.Id).Network))
                .Where(x=>IpMath.Parse(x.Network.Ip(v6),out var ip)&&ip.AddressFamily==family).ToArray();
            foreach(var (port,address) in addressed)
            {
                int prefix=address.Prefix(v6);
                if(prefix<0||prefix>(v6?128:32)||!IpMath.Parse(address.Ip(v6),out var ip))continue;
                rows.Add(new(label,"Connected",$"{IpMath.FirstAddress(ip,prefix)}/{prefix}","",port.Alias,"Eligible"));
                if(IpMath.Parse(address.Gateway(v6),out var gateway)&&!gateway.Equals(ip)&&IpMath.Matches(gateway,ip,prefix))
                    rows.Add(new(label,"Gateway",v6?"::/0":"0.0.0.0/0",gateway.ToString(),port.Alias,"Eligible"));
            }
            foreach(var route in router.Routes)
            {
                if(!IpMath.Cidr(route.Network,out var net,out var bits)||net.AddressFamily!=family)continue;
                var matching=IpMath.Parse(route.NextHop,out var hop)?addressed
                    .Where(x=>IpMath.Parse(x.Network.Ip(v6),out var ip)&&!ip.Equals(hop)&&IpMath.Matches(hop,ip,x.Network.Prefix(v6)))
                    .OrderByDescending(x=>x.Network.Prefix(v6)).Select(x=>x.p.Alias).FirstOrDefault():null;
                rows.Add(new(label,"Static",$"{IpMath.FirstAddress(net,bits)}/{bits}",route.NextHop,matching??"",
                    matching is null?"Inactive: no on-link next hop":"Eligible"));
            }
        }
        return rows;
    }
    string ShowRoutes()
    {
        var rows=Routes().Where(r=>r.Family=="IPv4").Select(r=>r.Kind=="Connected"
            ? $"C  {r.Destination} via {r.Interface}"
            : $"{(r.Kind=="Gateway"?"G":"S")}  {r.Destination} via {r.NextHop}"+
              (r.Status=="Eligible"?"":" (inactive: no on-link next hop)")).ToArray();
        return rows.Length==0?"No IPv4 routes.":"IPv4 routes (C = connected, S = static, G = gateway)\n"+string.Join("\n",rows);
    }
    string Route(string destination,string mask,string next,bool remove)
    {
        var ip=IPv4(destination);var bits=Prefix(mask);var hop=IPv4(next);
        if(hop.Equals(IPAddress.Any) || hop.Equals(IPAddress.Broadcast))
            throw new InvalidOperationException("Use a unicast next hop.");
        bool SameNetwork(StaticRoute r)=>IpMath.Cidr(r.Network,out var n,out int p)&&p==bits&&IpMath.FirstAddress(n,p).Equals(IpMath.FirstAddress(ip,bits));
        var canonical=$"{IpMath.FirstAddress(ip,bits)}/{bits}";
        if (remove)
        {
            if(router.Routes.RemoveAll(r=>SameNetwork(r)&&IpMath.Parse(r.NextHop,out var old)&&old.Equals(hop))==0)
                throw new InvalidOperationException("No matching static route.");
            lab.Log(router.Name,$"Removed IPv4 route {canonical} via {hop}.");
            return "Static route removed.";
        }
        if(router.Routes.Any(r=>r.Network==canonical && r.NextHop==hop.ToString()) && router.Routes.Count(SameNetwork)==1) return "Static route set.";
        router.Routes.RemoveAll(r=>SameNetwork(r));
        router.Routes.Add(new(canonical,hop.ToString()));
        lab.Log(router.Name,$"Set IPv4 route {canonical} via {hop}.");
        return "Static route set.";
    }

    public Reply Execute(string line)
    {
        try
        {
            if(line.Length>256)throw new InvalidOperationException("Use a command up to 256 characters.");
            var tokens=line.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries).Select(s=>s.ToLowerInvariant()).ToArray();
            if(tokens.Length==0)return new(true,"");
            if(tokens is ["?"] or ["help"])return new(true,Help);
            RequireOnline();
            string result;
            switch(tokens)
            {
                case ["enable"] when mode==Mode.User: mode=Mode.Privileged;result="";break;
                case ["disable"] when mode==Mode.Privileged: mode=Mode.User;result="";break;
                case ["configure", "terminal"] when mode==Mode.Privileged: mode=Mode.Configuration;result="";break;
                case ["end"] when mode is Mode.Interface or Mode.Configuration: mode=Mode.Privileged;selected=null;result="";break;
                case ["exit"] when mode!=Mode.User:
                    mode=mode switch {Mode.Interface=>Mode.Configuration,Mode.Configuration=>Mode.Privileged,_=>Mode.User};selected=null;result="";break;
                case ["show","ip","interface","brief"] when mode is Mode.User or Mode.Privileged: result=ShowInterfaces();break;
                case ["show","startup-config"] when mode==Mode.Privileged: result=startup.Show(true);break;
                case ["copy","running-config","startup-config"] when mode==Mode.Privileged: result=startup.CopyRunning();break;
                case ["reload"] when mode==Mode.Privileged:
                    result="Reload discards unsaved running settings. To restore startup-config, type reload confirm.";break;
                case ["reload","confirm"] when mode==Mode.Privileged:
                    result=startup.Reload();mode=Mode.User;selected=null;break;
                case ["show","running-config"] when mode==Mode.Privileged: result=startup.Show(false);break;
                case ["show","ip","route"] when mode is Mode.User or Mode.Privileged: result=ShowRoutes();break;
                case ["interface",var alias] when mode is Mode.Configuration or Mode.Interface:
                    selected=FindPort(alias);mode=Mode.Interface;result="";break;
                case ["ip","address",var address,var mask] when mode==Mode.Interface:
                    Update(selected!,IPv4(address).ToString(),Prefix(mask));result="IPv4 address set.";break;
                case ["no","ip","address"] when mode==Mode.Interface:
                    Update(selected!,"");result="IPv4 address cleared.";break;
                case ["shutdown"] when mode==Mode.Interface: Update(selected!,enabled:false);result="Interface disabled.";break;
                case ["no","shutdown"] when mode==Mode.Interface: Update(selected!,enabled:true);result="Interface enabled.";break;
                case ["ip","route",var dest,var netmask,var next] when mode==Mode.Configuration: result=Route(dest,netmask,next,false);break;
                case ["no","ip","route",var dest,var netmask,var next] when mode==Mode.Configuration: result=Route(dest,netmask,next,true);break;
                default: throw new InvalidOperationException("Unsupported command in this mode. Type ? for help.");
            }
            return new(true,result);
        }
        catch(InvalidOperationException e){return new(false,e.Message);}
    }
}
