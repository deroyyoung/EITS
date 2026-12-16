using System.Net;
using System.Net.Sockets;

namespace Eits.Core;

public sealed class RouterConsole
{
    enum Mode { User, Privileged, Configuration, Interface, Router, AccessList }
    sealed record PortBinding(string Alias, Link Cable, int? Vlan = null);
    public sealed record InterfaceInfo(string Alias,string Peer,string IPv4,int Prefix,bool Enabled,bool LinkUp);
    public sealed record Reply(bool Succeeded,string Text);
    readonly StartupConfiguration startup;
    readonly LabState lab;
    readonly Device router;
    readonly PortBinding[] ports;
    Mode mode;
    PortBinding? selected;
    string? editing;

    public RouterConsole(LabState lab,Device router)
    {
        if(router.Kind != DeviceKind.Router || !lab.Devices.Contains(router))
            throw new ArgumentException("Select a router in this lab.",nameof(router));
        this.lab=lab;this.router=router;
        startup=new(lab,router);
        ports=lab.Links.Where(l=>l.Has(router.Id)).Select((l,i)=>new PortBinding($"Gi0/{i}",l)).ToArray();
    }

    public string Prompt=>router.Name+(mode switch {
        Mode.User=>">",Mode.Privileged=>"#",Mode.Configuration=>"(config)#",Mode.Router=>"(config-router)#",Mode.AccessList=>"(config-ext-nacl)#",_=>"(config-if)#"
    });
    public string Help=>mode switch
    {
        Mode.User => "enable | show ip interface brief | show ip interface <Gi0/n[.VLAN]> | show ip route | show ip ospf [neighbor | interface [brief]] | show ip nat translations | show access-lists [<name>] | show vrrp | show vrrp brief | show clock | show ntp status | show ntp associations | ?",
        Mode.Privileged => "configure terminal | disable | show ip interface brief | show ip interface <Gi0/n[.VLAN]> | show ip route | show ip ospf [neighbor | interface [brief]] | show ip nat translations | show access-lists [<name>] | show vrrp | show vrrp brief | " +
             "clear access-list counters [<name>] | show clock | show ntp status | show ntp associations | show logging | clock set <hh:mm:ss> <day> <month> <year> | show running-config | show startup-config | show archive config differences | copy running-config startup-config | reload | ?",
        Mode.Configuration => "interface <Gi0/n[.VLAN]> | no interface <Gi0/n.VLAN> | ip route <destination> <mask> <next-hop> | no ip route <destination> <mask> <next-hop> | router ospf <1-65535> | no router ospf <1-65535> | " +
             "ip nat inside source static <local> <global> | no ip nat inside source static <local> <global> | ip access-list extended <name> | no ip access-list extended <name> | " +
             "ntp server <IPv4> | no ntp server <IPv4> | ntp master [1-15] | no ntp master | logging host <IPv4> | no logging host <IPv4> | logging trap <0-7|level> | no logging trap | " +
             "snmp-server community <string> ro | no snmp-server community <string> | snmp-server contact|location <text> | no snmp-server contact|location | exit | end | ?",
        Mode.Router => "network <address> <wildcard> area 0 | no network <address> <wildcard> area 0 | router-id <A.B.C.D> | no router-id | passive-interface <Gi0/n[.VLAN]> | no passive-interface <Gi0/n[.VLAN]> | interface <Gi0/n[.VLAN]> | exit | end | ?",
        Mode.AccessList => "[<sequence>] permit|deny ip <source> <destination> | no <sequence> | exit | end | ? " +
             "(source and destination: any, host A.B.C.D, A.B.C.D/len or A.B.C.D <wildcard>)",
        _ => (selected?.Vlan is int vlan ? $"encapsulation dot1q {vlan} | " : "") +
             "ip address <IPv4> <mask> | ip helper-address <IPv4> | no ip helper-address <IPv4> | no ip address | ip ospf cost <1-65535> | ip ospf hello-interval <1-65535> | ip ospf dead-interval <1-65535> | no ip ospf cost|hello-interval|dead-interval | " +
             "ip nat inside | ip nat outside | no ip nat inside|outside | ip access-group <name> in|out | no ip access-group [<name>] in|out | vrrp <1-255> ip <IPv4> | vrrp <1-255> priority <1-254> | vrrp <1-255> preempt | no vrrp <1-255> preempt | no vrrp <1-255> | shutdown | no shutdown | exit | end | ?"
    };

    /// <summary>Command shapes accepted in the current mode, for contextual <c>?</c> help. Keep in step with <see cref="Execute"/>.</summary>
    IEnumerable<string> Syntax()
    {
        const string port="<Gi0/n[.VLAN]>";
        string[] shows=["show access-lists","show access-lists <name>","show ip interface brief","show ip interface "+port,"show ip route",
            "show ip ospf","show ip ospf neighbor","show ip ospf interface","show ip ospf interface brief","show ip nat translations",
            "show vrrp","show vrrp brief","show clock","show ntp status","show ntp associations"];
        // Commands that move between configuration sub-modes from any of them.
        string[] moves=["interface "+port,"ip access-list extended <name>","no ip access-list extended <name>",
            "router ospf <1-65535>","no router ospf <1-65535>","exit","end"];
        switch(mode)
        {
            case Mode.User: return [..shows,"enable"];
            case Mode.Privileged: return [..shows,"configure terminal","disable","exit","show running-config","show startup-config","show archive config differences","show logging",
                "copy running-config startup-config","reload","reload confirm","clear access-list counters","clear access-list counters <name>",
                "clock set <hh:mm:ss> <day> <month> <year>"];
            case Mode.Configuration: return [..moves,"no interface <Gi0/n.VLAN>","ip route <destination> <mask> <next-hop>","no ip route <destination> <mask> <next-hop>",
                "ip nat inside source static <local> <global>","no ip nat inside source static <local> <global>",
                "ip nat inside source list <name> interface "+port+" overload","no ip nat inside source list <name> interface "+port+" overload",
                "ntp server <IPv4>","no ntp server <IPv4>","ntp master","ntp master <1-15>","no ntp master",
                "logging host <IPv4>","no logging host <IPv4>","logging trap <0-7|level>","no logging trap",
                "snmp-server community <string>","snmp-server community <string> ro","no snmp-server community <string>","no snmp-server community <string> ro",
                "snmp-server contact <text...>","snmp-server location <text...>","no snmp-server contact","no snmp-server location",
                // The no forms ignore any old text typed after them.
                "no snmp-server contact <text...>","no snmp-server location <text...>"];
            case Mode.Router: return [..moves,"network <address> <wildcard> area 0","no network <address> <wildcard> area 0",
                "router-id <A.B.C.D>","no router-id","passive-interface "+port,"no passive-interface "+port];
            case Mode.AccessList:
                string[] ends=["any","host <A.B.C.D>","<A.B.C.D/len>","<A.B.C.D> <wildcard>"];
                var all=from s in ends from d in ends select $"permit|deny ip|tcp|udp {s} {d}";
                var ports=from s in ends from d in ends select $"permit|deny tcp|udp {s} {d} eq <port-or-name>";
                var entries=all.Concat(ports);
                return [..moves,..entries,..entries.Select(e=>"<sequence> "+e),"no <sequence>"];
            default:
                IEnumerable<string> commands=[..moves,"ip address <IPv4> <mask>","no ip address","ip helper-address <IPv4>","no ip helper-address <IPv4>",
                    "ip ospf cost|hello-interval|dead-interval <1-65535>","no ip ospf cost|hello-interval|dead-interval",
                    "ip nat inside|outside","no ip nat inside|outside","ip access-group <name> in|out","no ip access-group <name> in|out","no ip access-group in|out",
                    "vrrp <1-255> ip <IPv4>","vrrp <1-255> priority <1-254>","vrrp <1-255> preempt","no vrrp <1-255> preempt","no vrrp <1-255>",
                    "shutdown","no shutdown"];
                return selected?.Vlan is int vlan ? [..commands,$"encapsulation dot1q <{vlan}>"] : commands;
        }
    }

    VlanSubinterface? Subinterface(PortBinding b) =>
        b.Cable.At(router.Id).Subinterfaces?.FirstOrDefault(s=>s.Vlan==b.Vlan);
    IEnumerable<PortBinding> CurrentPorts()
    {
        foreach(var b in ports.Where(b=>lab.Links.Contains(b.Cable)))
        {
            yield return b;
            if(b.Cable.At(router.Id).Subinterfaces is { } children)
                foreach(var sub in children.OrderBy(s=>s.Vlan))
                    yield return new($"{b.Alias}.{sub.Vlan}",b.Cable,sub.Vlan);
        }
    }
    Addressing Address(PortBinding b) =>
        b.Vlan is null ? b.Cable.At(router.Id).Network : Subinterface(b)?.Network ??
        throw new InvalidOperationException("Configure encapsulation dot1q before addressing the subinterface.");
    InterfaceInfo Describe(PortBinding port)
    {
        var local=port.Cable.At(router.Id);
        var peer=lab.Get(port.Cable.Other(router.Id));
        bool enabled=port.Vlan is null ? local.Enabled : Subinterface(port)?.Enabled == true;
        var network=Address(port);
        return new(port.Alias,peer.Name,network.IPv4,network.Prefix4,enabled,
            router.Online && peer.Online && port.Cable.Enabled && local.Enabled && enabled && port.Cable.At(peer.Id).Enabled &&
            !new PortSecurity(lab).CableDown(port.Cable));
    }
    public IReadOnlyList<InterfaceInfo> Interfaces()=>CurrentPorts().Select(Describe).ToArray();

    PortBinding FindPort(string alias)
    {
        const string full="gigabitethernet";
        if(alias.StartsWith(full,StringComparison.OrdinalIgnoreCase)) alias="Gi"+alias[full.Length..];
        var parts=alias.Split('.');
        var physical=ports.FirstOrDefault(p=>p.Alias.Equals(parts[0],StringComparison.OrdinalIgnoreCase) && lab.Links.Contains(p.Cable))
            ?? throw new InvalidOperationException("Interface not found. Connect a cable and use show ip interface brief to see available interfaces.");
        if(parts.Length==1)return physical;
        if(parts.Length!=2 || !ParseVlan(parts[1],out var vlan))
            throw new InvalidOperationException("Use a subinterface such as Gi0/0.10, with a VLAN from 1 to 4094.");
        return new($"{physical.Alias}.{vlan}",physical.Cable,vlan);
    }
    static bool ParseVlan(string text,out int vlan) =>
        int.TryParse(text,System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out vlan) && vlan is >=1 and <=4094;
    void Encapsulate(PortBinding b,string tag)
    {
        if(!lab.Links.Contains(b.Cable))throw new InvalidOperationException("This interface is no longer connected.");
        if(b.Vlan is not int vlan || !ParseVlan(tag,out var tagVlan) || tagVlan!=vlan)
            throw new InvalidOperationException("Use dot1q on a subinterface with the same VLAN as its suffix.");
        var p=b.Cable.At(router.Id);
        if(Subinterface(b) is not null)return;
        if(p.Subinterfaces?.Count>=VlanSubinterface.MaxPerPort)
            throw new InvalidOperationException("A router port supports up to 128 VLAN subinterfaces.");
        (p.Subinterfaces??=[]).Add(new() {Vlan=vlan});
        lab.Log(router.Name,$"Configured {b.Alias} for 802.1Q VLAN {vlan}.");
    }
    void RemoveSubinterface(PortBinding b)
    {
        var p=b.Cable.At(router.Id);
        if(b.Vlan is not int vlan || p.Subinterfaces is not { } items || items.RemoveAll(s=>s.Vlan==vlan)==0)
            throw new InvalidOperationException("Select an existing VLAN subinterface to remove.");
        if(items.Count==0)p.Subinterfaces=null;
        lab.Log(router.Name,$"Removed {b.Alias}.");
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
    static int Prefix(string mask) => IpMath.TryIPv4Prefix(mask,out var prefix)?prefix:
        throw new InvalidOperationException("Use a prefix from 0 to 32 or a contiguous subnet mask, such as 255.255.255.0.");
    void Update(PortBinding port,string? address=null,int? prefix=null,bool? enabled=null)
    {
        RequireOnline();
        if(!lab.Links.Contains(port.Cable))throw new InvalidOperationException("This interface is no longer connected.");
        var local=port.Cable.At(router.Id);
        var sub=Subinterface(port);
        var network=Address(port);
        bool wasEnabled=sub?.Enabled??local.Enabled;
        bool changed=(address!=null&&network.IPv4!=address)||(prefix!=null&&network.Prefix4!=prefix)||(enabled!=null&&wasEnabled!=enabled);
        if(!changed)return;
        if(address!=null)network.IPv4=address;
        if(prefix.HasValue)network.Prefix4=prefix.Value;
        if(enabled.HasValue)
        {
            if(sub is not null)sub.Enabled=enabled.Value;
            else local.Enabled=enabled.Value;
        }
        lab.Log(router.Name,$"{port.Alias}: {(network.IPv4==""?"no IPv4 address":$"{network.IPv4}/{network.Prefix4}")}; {((enabled??wasEnabled)?"enabled":"administratively down")}.");
        if(enabled is { } on && on!=wasEnabled)
        {
            var name="GigabitEthernet"+port.Alias[2..];
            if(!on)new Syslog(lab).Emit(router,"LINK",5,"CHANGED",$"Interface {name}, changed state to administratively down");
            else new Syslog(lab).Emit(router,"LINK",3,"UPDOWN",$"Interface {name}, changed state to {(Describe(port).LinkUp?"up":"down")}");
        }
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
    public sealed record RouteInfo(string Family,string Kind,string Destination,string NextHop,string Interface,string Status)
    {
        /// <summary>OSPF path cost; null for other routes.</summary>
        public int? Metric { get; init; }
    }
    public IReadOnlyList<RouteInfo> Routes()
    {
        var active=CurrentPorts().Where(p=>Describe(p).LinkUp).ToArray();
        var rows=new List<RouteInfo>();
        foreach(bool v6 in new[]{false,true})
        {
            var family=v6?AddressFamily.InterNetworkV6:AddressFamily.InterNetwork;
            string label=v6?"IPv6":"IPv4";
            var addressed=active.Select(p=>(p,Network:Address(p)))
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
        // OSPF routes appear only where no connected or eligible static route covers the same prefix (distance 110 loses).
        var taken=rows.Where(r=>r.Family=="IPv4"&&r.Status=="Eligible").Select(r=>r.Destination).ToHashSet();
        if(router.Online&&lab.Devices.Contains(router))
            foreach(var route in new Ospf(lab).For(router).Routes.Where(r=>!taken.Contains(r.Network)))
                rows.Add(new("IPv4","OSPF",route.Network,route.NextHop.ToString(),route.Alias,"Eligible"){Metric=route.Metric});
        return rows;
    }
    string ShowRoutes()
    {
        var rows=Routes().Where(r=>r.Family=="IPv4").Select(r=>r.Kind switch
        {
            "Connected"=>$"C  {r.Destination} via {r.Interface}",
            "OSPF"=>$"O  {r.Destination} [{Ospf.Distance}/{r.Metric}] via {r.NextHop}, {r.Interface}",
            _=>$"{(r.Kind=="Gateway"?"G":"S")}  {r.Destination} via {r.NextHop}"+
              (r.Status=="Eligible"?"":" (inactive: no on-link next hop)")
        }).ToArray();
        return rows.Length==0?"No IPv4 routes.":"IPv4 routes (C = connected, S = static, G = gateway, O = OSPF)\n"+string.Join("\n",rows);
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

    OspfProcess Process => router.Ospf ?? throw new InvalidOperationException("OSPF is not configured. Use router ospf <process-id> first.");
    static int Number(string text,string what,int max=65535) =>
        int.TryParse(text,System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out var value) && value>=1 && value<=max ? value :
        throw new InvalidOperationException($"{what} must be a whole number from 1 to {max}.");
    string StartOspf(string text)
    {
        var id=Number(text,"The OSPF process ID");
        if(router.Ospf is { } existing)
        {
            if(existing.ProcessId!=id)throw new InvalidOperationException($"This router already runs OSPF process {existing.ProcessId}. The simulator supports one process; use no router ospf {existing.ProcessId} first.");
            return "";
        }
        router.Ospf=new(){ProcessId=id};
        lab.Log(router.Name,$"Started OSPF process {id}.");
        return $"OSPF process {id} started. Add network statements to choose its interfaces.";
    }
    string StopOspf(string text)
    {
        var id=Number(text,"The OSPF process ID");
        if(router.Ospf?.ProcessId!=id)throw new InvalidOperationException($"OSPF process {id} is not configured.");
        router.Ospf=null;
        // Interface OSPF settings are kept, as on IOS; passive-interface belongs to the process and goes with it.
        foreach(var binding in CurrentPorts())
            if(Settings(binding,false) is { } settings){settings.Passive=null;Tidy(binding);}
        lab.Log(router.Name,$"Removed OSPF process {id}.");
        return "OSPF removed.";
    }
    string RouterId(string? text)
    {
        var process=Process;
        if(text is null)
        {
            process.RouterId=null;
            lab.Log(router.Name,"OSPF router ID returns to the highest interface address.");
            return "Router ID cleared; the highest interface address is used.";
        }
        if(!Ospf.ValidRouterId(text))throw new InvalidOperationException("Enter a router ID in dotted IPv4 form, other than 0.0.0.0, such as 1.1.1.1.");
        process.RouterId=IPAddress.Parse(text).ToString();
        lab.Log(router.Name,$"OSPF router ID {process.RouterId}.");
        return $"Router ID {process.RouterId} set.";
    }
    string Network(string address,string wildcard,string area,bool remove)
    {
        var process=Process;
        if(area is not ("0" or "0.0.0.0"))throw new InvalidOperationException("The simulator runs single-area OSPF: use area 0.");
        if(!Ospf.TryNetwork(address,wildcard,out var network))
            throw new InvalidOperationException("Use network <address> <wildcard-mask> area 0, such as network 10.1.1.0 0.0.0.255 area 0.");
        if(remove)
        {
            if(!process.Networks.Remove(network))throw new InvalidOperationException("No matching network statement.");
            lab.Log(router.Name,$"Removed OSPF network {network.Address} {network.Wildcard} area 0.");
            return "Network statement removed.";
        }
        if(process.Networks.Contains(network))return "Network statement set.";
        if(process.Networks.Count>=OspfProcess.MaxNetworks)throw new InvalidOperationException($"OSPF supports up to {OspfProcess.MaxNetworks} network statements.");
        process.Networks.Add(network);
        lab.Log(router.Name,$"OSPF network {network.Address} {network.Wildcard} area 0.");
        // A subnet mask typed where a wildcard belongs is accepted, as on IOS, but rarely what was meant.
        IpMath.TryIPv4Prefix(network.Wildcard,out var prefix);
        bool looksLikeMask=prefix is >0 and <32 && network.Wildcard.StartsWith("255.",StringComparison.Ordinal);
        return looksLikeMask
            ? $"Network statement set. Note: {network.Wildcard} is read as a wildcard mask: only the bits where it has 0s must match. For a /{prefix} subnet, the wildcard is {Inverse(IpMath.IPv4Mask(prefix))}."
            : "Network statement set.";
    }
    static string Inverse(string mask)=>new IPAddress(IPAddress.Parse(mask).GetAddressBytes().Select(x=>(byte)~x).ToArray()).ToString();
    OspfInterface? Settings(PortBinding b,bool create)
    {
        if(b.Vlan is null)
        {
            var port=b.Cable.At(router.Id);
            return create ? port.Ospf??=new() : port.Ospf;
        }
        var sub=Subinterface(b) ?? (create ? throw new InvalidOperationException("Configure encapsulation dot1q before setting OSPF on the subinterface.") : null);
        return sub is null ? null : create ? sub.Ospf??=new() : sub.Ospf;
    }
    void Tidy(PortBinding b)
    {
        if(b.Vlan is null){var port=b.Cable.At(router.Id);if(port.Ospf?.Empty==true)port.Ospf=null;}
        else if(Subinterface(b) is { } sub && sub.Ospf?.Empty==true)sub.Ospf=null;
    }
    string Passive(PortBinding b,bool passive)
    {
        _=Process;
        if(!lab.Links.Contains(b.Cable))throw new InvalidOperationException("This interface is no longer connected.");
        var settings=Settings(b,passive);
        if(settings is not null)settings.Passive=passive?true:null;
        Tidy(b);
        lab.Log(router.Name,$"{b.Alias}: OSPF {(passive?"passive":"not passive")}.");
        return passive?$"{b.Alias} is passive: its network is advertised, but no neighbors form on it.":$"{b.Alias} is no longer passive.";
    }
    string OspfSetting(PortBinding b,string setting,string? value)
    {
        RequireOnline();
        if(!lab.Links.Contains(b.Cable))throw new InvalidOperationException("This interface is no longer connected.");
        if(setting is not ("cost" or "hello-interval" or "dead-interval"))
            throw new InvalidOperationException("Use ip ospf cost, ip ospf hello-interval or ip ospf dead-interval.");
        int? number=value is null?null:Number(value,setting switch {"cost"=>"OSPF cost","hello-interval"=>"The hello interval",_=>"The dead interval"});
        var settings=Settings(b,number is not null);
        if(settings is not null)
            switch(setting)
            {
                case "cost": settings.Cost=number;break;
                case "hello-interval": settings.Hello=number;break;
                default: settings.Dead=number;break;
            }
        Tidy(b);
        lab.Log(router.Name,$"{b.Alias}: ip ospf {setting} {(number?.ToString(System.Globalization.CultureInfo.InvariantCulture)??"default")}.");
        return number is null?$"OSPF {setting} returns to the default.":$"OSPF {setting} {number} set.";
    }
    string ShowOspf()
    {
        var s=new Ospf(lab).For(router);
        if(!s.Configured)return "OSPF is not configured. Use router ospf <process-id> in global configuration.";
        if(s.RouterId is null)return $"OSPF process {s.ProcessId} has no router ID. Configure router-id, or give an interface that is up an IPv4 address.";
        var running=s.Interfaces.Count(i=>i.Up);
        return $"Routing Process \"ospf {s.ProcessId}\" with ID {s.RouterId} ({(s.RouterIdConfigured?"configured":"highest interface address")})\n"+
            $" Area BACKBONE(0): {running} interface(s) up, {s.Interfaces.Count(i=>i.Up&&i.Passive)} passive; {s.Neighbors.Count} FULL neighbor(s)\n"+
            $" Networks: {(router.Ospf!.Networks.Count==0?"none (add a network statement)":string.Join(", ",router.Ospf.Networks.Select(n=>$"{n.Address} {n.Wildcard}")))}\n"+
            " Single area, point-to-point style adjacencies; no DR/BDR election, timers or LSA flooding are simulated.";
    }
    string ShowOspfNeighbors()
    {
        var s=new Ospf(lab).For(router);
        if(!s.Configured)return "OSPF is not configured.";
        if(s.Neighbors.Count==0)return "No OSPF neighbors."+(s.Problems.Count>0?" Use show ip ospf interface to see why.":"");
        return $"{"Neighbor ID",-16}{"State",-9}{"Address",-16}Interface\n"+string.Join("\n",s.Neighbors.OrderBy(n=>n.Local.Alias,StringComparer.Ordinal).ThenBy(n=>n.Remote.Address.ToString(),StringComparer.Ordinal)
            .Select(n=>$"{n.RouterId,-16}{"FULL",-9}{n.Remote.Address,-16}{n.Local.Alias}"));
    }
    string ShowOspfInterfaces(bool brief)
    {
        var s=new Ospf(lab).For(router);
        if(!s.Configured)return "OSPF is not configured.";
        if(s.Interfaces.Count==0)return "No interfaces run OSPF. Add a network statement that matches an interface address.";
        string State(Ospf.InterfaceState i)=>!i.Up?"DOWN":i.Passive?"PASSIVE":"UP";
        int Count(Ospf.InterfaceState i)=>s.Neighbors.Count(n=>n.Local==i);
        if(brief)
            return $"{"Interface",-12}{"Area",-6}{"IP Address/Mask",-20}{"Cost",-6}{"State",-9}Nbrs\n"+string.Join("\n",s.Interfaces.Select(i=>
                $"{i.Alias,-12}{"0",-6}{$"{i.Address}/{i.Prefix}",-20}{i.Cost,-6}{State(i),-9}{Count(i)}"));
        return string.Join("\n\n",s.Interfaces.Select(i=>
        {
            var lines=new List<string>{$"{i.Alias} is {(i.Up?"up":"down")}, OSPF state {State(i)}",
                $"  Internet address {i.Address}/{i.Prefix}, area 0, cost {i.Cost}",
                $"  Hello {i.Hello}, dead {i.Dead}{(i.Passive?"; passive: no hellos sent":"")}",
                $"  Neighbors: {(Count(i)==0?"none":string.Join(", ",s.Neighbors.Where(n=>n.Local==i).Select(n=>$"{n.RouterId} ({n.Remote.Router.Name})")))}"};
            if(s.Problems.TryGetValue(i,out var problems))lines.AddRange(problems.Select(p=>"  No adjacency: "+p));
            return string.Join("\n",lines);
        }));
    }

    static string Unicast(string text)
    {
        var ip=IPv4(text).ToString();
        return Nat.ValidAddress(ip)?ip:throw new InvalidOperationException("Use a unicast IPv4 address, such as 10.1.0.10 or 203.0.113.10.");
    }
    string NatStatic(string localText,string globalText,bool remove)
    {
        var local=Unicast(localText);var global=Unicast(globalText);
        var list=router.NatStatics??[];
        if(remove)
        {
            if(list.RemoveAll(n=>n.Local==local&&n.Global==global)==0)throw new InvalidOperationException("No matching static NAT entry.");
            router.NatStatics=list.Count==0?null:list;
            lab.Log(router.Name,$"Removed static NAT {local} ↔ {global}.");
            return "Static NAT entry removed.";
        }
        if(list.Any(n=>n.Local==local&&n.Global==global))return "Static NAT entry set.";
        if(local==global)throw new InvalidOperationException("The inside local and inside global addresses must differ.");
        if(list.FirstOrDefault(n=>n.Local==local) is { } usedLocal)
            throw new InvalidOperationException($"{local} is already translated to {usedLocal.Global}. Remove that entry first.");
        if(list.FirstOrDefault(n=>n.Global==global) is { } usedGlobal)
            throw new InvalidOperationException($"{global} is already used for {usedGlobal.Local}. Remove that entry first.");
        if(list.Any(n=>n.Local==global||n.Global==local))
            throw new InvalidOperationException("An address can't be both an inside local and an inside global address.");
        var engine=new NetworkEngine(lab);
        if(engine.Adapters(router).FirstOrDefault(i=>i.Address.IPv4==global) is { } own)
            throw new InvalidOperationException($"{global} is this router's own address on {engine.AdapterName(own)}. Use an unused address in the outside subnet.");
        if(list.Count>=Nat.MaxStatics)throw new InvalidOperationException($"A router supports up to {Nat.MaxStatics} static NAT entries.");
        list.Add(new(local,global));
        router.NatStatics=list;
        lab.Log(router.Name,$"Static NAT {local} ↔ {global}.");
        return "Static NAT entry set. Mark the interfaces with ip nat inside and ip nat outside.";
    }
    string NatSide(PortBinding b,string side,bool remove)
    {
        RequireOnline();
        if(!lab.Links.Contains(b.Cable))throw new InvalidOperationException("This interface is no longer connected.");
        var role=side switch {"inside"=>NatRole.Inside,"outside"=>NatRole.Outside,_=>throw new InvalidOperationException("Use ip nat inside or ip nat outside.")};
        var sub=b.Vlan is null?null:Subinterface(b)??throw new InvalidOperationException("Configure encapsulation dot1q before setting NAT on the subinterface.");
        var port=b.Cable.At(router.Id);
        var current=sub is null?port.Nat:sub.Nat;
        NatRole? next=remove?(current==role?null:throw new InvalidOperationException($"{b.Alias} is not a NAT {side} interface.")):role;
        if(sub is null)port.Nat=next;else sub.Nat=next;
        lab.Log(router.Name,$"{b.Alias}: {(next is null?"no NAT role":$"NAT {side}")}.");
        return next is null?"NAT role removed.":$"{b.Alias} is a NAT {side} interface.";
    }
    string NatOverload(string aclName,string ifaceAlias,bool remove)
    {
        if(!RouterAcl.ValidName(aclName))throw new InvalidOperationException("Use a valid access list name (1–32 letters, digits, _ or -).");
        var binding=FindPort(ifaceAlias);
        if(remove)
        {
            if(router.NatOverload is not { } cur || !cur.AccessList.Equals(aclName,StringComparison.OrdinalIgnoreCase) || !cur.OutsideInterface.Equals(binding.Alias,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("No matching PAT overload entry.");
            router.NatOverload=null;
            lab.Log(router.Name,$"Removed PAT overload list {cur.AccessList} interface {cur.OutsideInterface}.");
            return "PAT overload removed.";
        }
        router.NatOverload=new NatOverload(aclName,binding.Alias);
        lab.Log(router.Name,$"PAT overload list {aclName} interface {binding.Alias}.");
        return $"PAT overload set (list {aclName} → {binding.Alias}). Mark interfaces with ip nat inside and ip nat outside.";
    }
    string ShowNat()
    {
        var entries=router.NatStatics??[];
        string Sides(NatRole role)=>string.Join(", ",CurrentPorts().Where(p=>(p.Vlan is null?p.Cable.At(router.Id).Nat:Subinterface(p)?.Nat)==role).Select(p=>p.Alias)) is { Length: >0 } list?list:"none";
        var lines=new List<string>();
        if(entries.Count==0)lines.Add("No static NAT entries.");
        else
        {
            lines.Add($"{"Pro",-5}{"Inside global",-18}{"Inside local",-18}{"Outside local",-18}Outside global");
            lines.AddRange(entries.Select(n=>$"{"---",-5}{n.Global,-18}{n.Local,-18}{"---",-18}---"));
        }
        if(router.NatOverload is { } ov)
            lines.Add($"PAT overload: list {ov.AccessList} → interface {ov.OutsideInterface}");
        lines.Add($"Inside interfaces: {Sides(NatRole.Inside)}");
        lines.Add($"Outside interfaces: {Sides(NatRole.Outside)}");
        return string.Join("\n",lines);
    }
    AccessList Editing() => RouterAcl.Find(router,editing!) ??
        throw new InvalidOperationException("This access list no longer exists. Type exit.");
    string EnterList(string name)
    {
        if(!RouterAcl.ValidName(name))
            throw new InvalidOperationException("Name the access list with a letter, then up to 31 letters, digits, hyphens or underscores.");
        if(RouterAcl.Find(router,name) is not { } list)
        {
            if((router.AccessLists?.Count??0)>=RouterAcl.MaxLists)
                throw new InvalidOperationException($"A router can hold up to {RouterAcl.MaxLists} access lists in this lab.");
            list=new AccessList {Name=name};
            (router.AccessLists??=[]).Add(list);
            lab.Log(router.Name,$"Created access list {name}.");
        }
        editing=list.Name;mode=Mode.AccessList;
        return "";
    }
    string DeleteList(string name)
    {
        if(RouterAcl.Find(router,name) is not { } list)throw new InvalidOperationException($"Access list {name} is not defined.");
        router.AccessLists!.Remove(list);
        if(router.AccessLists.Count==0)router.AccessLists=null;
        new RouterAcl(lab).ClearCounters(router,list.Name);
        lab.Log(router.Name,$"Deleted access list {list.Name}.");
        var users=CurrentPorts().Where(p=>Address(p) is var a && (Same(a.AclIn,list.Name)||Same(a.AclOut,list.Name)))
            .Select(p=>p.Alias).ToArray();
        return users.Length==0?"Access list deleted.":
            $"Access list deleted. {string.Join(", ",users)} still name it, so they permit all traffic until you remove ip access-group or define it again.";
    }
    static bool Same(string? a,string b)=>a is not null && a.Equals(b,StringComparison.OrdinalIgnoreCase);
    string AddEntry(string[] tokens)
    {
        int at=0;int? sequence=null;
        if(int.TryParse(tokens[0],System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out var typed))
        {
            if(typed<1)throw new InvalidOperationException("Use a sequence number from 1 to 2147483647.");
            sequence=typed;at=1;
        }
        else if(tokens[0].All(char.IsAsciiDigit))throw new InvalidOperationException("Use a sequence number from 1 to 2147483647.");
        if(at>=tokens.Length || tokens[at] is not ("permit" or "deny"))
            throw new InvalidOperationException("Unsupported command in this mode. Type ? for help.");
        bool permit=tokens[at++]=="permit";
        if(at>=tokens.Length)
            throw new InvalidOperationException("Use ip, tcp, or udp as the protocol keyword, as in permit tcp <source> <destination> [eq <port>].");
        TransportProtocol? transport=tokens[at] switch
        {
            "ip" => null,
            "tcp" => TransportProtocol.Tcp,
            "udp" => TransportProtocol.Udp,
            _ => throw new InvalidOperationException("Use ip, tcp, or udp as the protocol keyword, as in permit tcp <source> <destination> [eq <port>].")
        };
        at++;
        var source=RouterAcl.ParseAddress(tokens,ref at);
        var destination=RouterAcl.ParseAddress(tokens,ref at);
        int? port=null;
        if(at<tokens.Length)
        {
            if(transport is not null && tokens[at]=="eq" && at+1<tokens.Length)
            {
                port=RouterAcl.ParsePort(tokens[at+1]);
                at+=2;
            }
            if(at!=tokens.Length)
                throw new InvalidOperationException("Unexpected text after the destination. Only eq <port> (for tcp/udp) is simulated; options such as log are not simulated.");
        }
        var list=Editing();
        if(list.Entries.Count>=RouterAcl.MaxEntries)
            throw new InvalidOperationException($"An access list can hold up to {RouterAcl.MaxEntries} entries in this lab.");
        if(list.Entries.FirstOrDefault(e=>e.Permit==permit&&e.Source==source&&e.Destination==destination&&e.Transport==transport&&e.Port==port) is { } same)
            throw new InvalidOperationException($"This entry already exists as line {same.Sequence}.");
        long next=sequence ?? (list.Entries.Count==0?RouterAcl.Step:(long)list.Entries[^1].Sequence+RouterAcl.Step);
        if(next>RouterAcl.MaxSequence)throw new InvalidOperationException("No sequence number is left after the last line. Type one, such as 15 permit ip any any.");
        if(list.Entries.Any(e=>e.Sequence==next))
            throw new InvalidOperationException($"Sequence number {next} is already in use. Remove it with no {next} first.");
        var entry=new AclEntry((int)next,permit,source,destination,transport,port);
        list.Entries.Add(entry);
        list.Entries.Sort((a,b)=>a.Sequence.CompareTo(b.Sequence));
        lab.Log(router.Name,$"Access list {list.Name}: added {RouterAcl.Show(entry)}.");
        return $"Added {RouterAcl.Show(entry)}.";
    }
    string RemoveEntry(string text)
    {
        var list=Editing();
        if(!int.TryParse(text,System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out var sequence) ||
           list.Entries.FirstOrDefault(e=>e.Sequence==sequence) is not { } entry)
            throw new InvalidOperationException("No entry with that sequence number. Use show access-lists to see them.");
        list.Entries.Remove(entry);
        lab.AclMatches.Remove((router.Id,list.Name.ToUpperInvariant(),sequence));
        lab.Log(router.Name,$"Access list {list.Name}: removed line {sequence}.");
        return $"Removed line {sequence}.";
    }
    string Bind(string? name,string direction,bool remove)
    {
        if(direction is not ("in" or "out"))throw new InvalidOperationException("Apply an access list in or out, as in ip access-group GUEST in.");
        if(!lab.Links.Contains(selected!.Cable))throw new InvalidOperationException("This interface is no longer connected.");
        var a=Address(selected!);
        bool inbound=direction=="in";
        var current=inbound?a.AclIn:a.AclOut;
        if(remove)
        {
            if(current is null || name is not null && !Same(current,name))
                throw new InvalidOperationException(name is null?$"No access list is applied {direction} on this interface.":$"Access list {name} is not applied {direction} on this interface.");
            if(inbound)a.AclIn=null;else a.AclOut=null;
            lab.Log(router.Name,$"{selected!.Alias}: removed {direction}bound access list {current}.");
            return $"Removed {current} {direction}.";
        }
        if(!RouterAcl.ValidName(name))
            throw new InvalidOperationException("Name the access list with a letter, then up to 31 letters, digits, hyphens or underscores.");
        var defined=RouterAcl.Find(router,name!);
        var stored=defined?.Name??name!;
        if(inbound)a.AclIn=stored;else a.AclOut=stored;
        lab.Log(router.Name,$"{selected!.Alias}: access list {stored} applied {direction}.");
        return defined is null?$"Applied {stored} {direction}. It is not defined yet, so this interface permits all traffic until you create it.":
            $"Applied {stored} {direction}.";
    }
    string ShowLists(string? name)
    {
        var acl=new RouterAcl(lab);
        var lists=(router.AccessLists??[]).Where(l=>name is null||Same(l.Name,name)).ToArray();
        if(name is not null && lists.Length==0)throw new InvalidOperationException($"Access list {name} is not defined.");
        if(lists.Length==0)return "No access lists are defined.";
        var lines=new List<string>();
        foreach(var list in lists)
        {
            lines.Add($"Extended IP access list {list.Name}");
            foreach(var e in list.Entries)
                lines.Add($"    {RouterAcl.Show(e)}"+(acl.Matches(router,list,e) is var n and >0?$" ({n} match{(n==1?"":"es")})":""));
            if(list.Entries.Count==0)lines.Add("    (no entries: permits all traffic until an entry is added)");
        }
        return string.Join("\n",lines);
    }
    string ShowInterface(string alias)
    {
        var port=FindPort(alias);
        var info=Describe(port);
        var a=Address(port);
        string Acl(string? bound)=>bound is null?"not set":RouterAcl.Find(router,bound) is not { } l?$"{bound} (not defined, permits all)":
            l.Entries.Count==0?$"{l.Name} (no entries, permits all)":l.Name;
        return string.Join("\n",
            $"{info.Alias} is {(info.LinkUp?"up":info.Enabled?"down":"administratively down")}, line protocol is {(info.LinkUp?"up":"down")}",
            a.IPv4.Length==0?"  Internet address is not set":$"  Internet address is {a.IPv4}/{a.Prefix4}",
            $"  Helper address is {a.DhcpHelper??"not set"}",
            $"  Outgoing access list is {Acl(a.AclOut)}",
            $"  Inbound  access list is {Acl(a.AclIn)}");
    }
    string ClearCounters(string? name)
    {
        if(name is not null && RouterAcl.Find(router,name) is null)throw new InvalidOperationException($"Access list {name} is not defined.");
        new RouterAcl(lab).ClearCounters(router,name);
        lab.Log(router.Name,name is null?"Cleared access list counters.":$"Cleared access list {name} counters.");
        return "Access list counters cleared.";
    }

    static int Group(string text) =>
        int.TryParse(text,System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out var g) && g is >=1 and <=255 ? g :
        throw new InvalidOperationException("Use a VRRP group number from 1 to 255.");
    string SetVrrp(string groupText,Func<VrrpGroup?,Addressing,VrrpGroup?> change,string done)
    {
        RequireOnline();
        if(!lab.Links.Contains(selected!.Cable))throw new InvalidOperationException("This interface is no longer connected.");
        var group=Group(groupText);
        var a=Address(selected!);
        var list=a.Vrrp??[];
        var current=list.FirstOrDefault(g=>g.Group==group);
        var next=change(current,a);
        var updated=list.Where(g=>g.Group!=group).Concat(next is null?[]:[next]).OrderBy(g=>g.Group).ToList();
        if(updated.Count>Vrrp.MaxGroupsPerInterface)
            throw new InvalidOperationException($"An interface can hold up to {Vrrp.MaxGroupsPerInterface} VRRP groups in this lab.");
        a.Vrrp=updated.Count==0?null:updated;
        lab.Log(router.Name,$"{selected!.Alias}: {(next is null?$"removed VRRP group {group}":$"VRRP group {group} {next.Address}, priority {next.Priority}, preempt {(next.Preempt?"on":"off")}")}.");
        return done;
    }
    VrrpGroup VrrpAddress(VrrpGroup? current,Addressing a,int group,string text)
    {
        var vip=IPv4(text);
        if(!IpMath.Parse(a.IPv4,out var own))throw new InvalidOperationException("Give the interface an IPv4 address before adding a VRRP group.");
        var bytes=vip.GetAddressBytes();
        if(bytes[0] is 0 or >=224 || IPAddress.IsLoopback(vip) || !IpMath.Matches(vip,own,a.Prefix4) ||
           a.Prefix4<31 && (vip.Equals(IpMath.FirstAddress(own,a.Prefix4)) || vip.ToString()==Broadcast(own,a.Prefix4)))
            throw new InvalidOperationException($"Use a usable unicast address in this interface's subnet {IpMath.FirstAddress(own,a.Prefix4)}/{a.Prefix4}.");
        if(a.Vrrp?.FirstOrDefault(g=>g.Group!=group&&g.Address==vip.ToString()) is { } other)
            throw new InvalidOperationException($"VRRP group {other.Group} already uses {vip} on this interface.");
        return current is null?new(group,vip.ToString()):current with {Address=vip.ToString()};
    }
    static string Broadcast(IPAddress ip,int prefix)
    {
        var n=System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(IpMath.FirstAddress(ip,prefix).GetAddressBytes())|(prefix==0?uint.MaxValue:~(uint.MaxValue<<(32-prefix)));
        return new IPAddress([(byte)(n>>24),(byte)(n>>16),(byte)(n>>8),(byte)n]).ToString();
    }
    static VrrpGroup Existing(VrrpGroup? current,string group) => current ??
        throw new InvalidOperationException($"Configure vrrp {group} ip <address> on this interface first.");
    string ShowVrrp(bool brief)
    {
        var vrrp=new Vrrp(lab);
        var rows=CurrentPorts().SelectMany(p=>(Address(p).Vrrp??[]).Select(g=>(Port:p,Member:new Vrrp.Member(router,p.Cable,p.Vlan,Address(p),g)))).ToArray();
        if(rows.Length==0)return "No VRRP groups are configured on this router.";
        string MasterAddress(Vrrp.Member m)=>vrrp.Master(m) is { } master?master.Address.IPv4:"none";
        if(brief)
            return $"{"Interface",-12}{"Grp",-5}{"Pri",-5}{"Own",-5}{"Pre",-5}{"State",-8}{"Master addr",-17}Group addr\n"+string.Join("\n",rows.Select(r=>
                $"{r.Port.Alias,-12}{r.Member.Group.Group,-5}{r.Member.Effective,-5}{(r.Member.Owner?"Y":""),-5}{(r.Member.Group.Preempt?"Y":""),-5}{vrrp.State(r.Member),-8}{MasterAddress(r.Member),-17}{r.Member.Group.Address}"));
        return string.Join("\n\n",rows.Select(r=>
        {
            var g=r.Member.Group;var master=vrrp.Master(r.Member);
            return string.Join("\n",
                $"{r.Port.Alias} - Group {g.Group}",
                $"  State is {vrrp.State(r.Member)}",
                $"  Virtual IP address is {g.Address}",
                $"  Virtual MAC address is {Vrrp.VirtualMac(g.Group)}",
                $"  Priority is {r.Member.Effective}{(r.Member.Owner?" (address owner)":"")}",
                $"  Preemption {(g.Preempt||r.Member.Owner?"enabled":"disabled")}",
                master is null?"  Master Router is none: this interface is down":
                    $"  Master Router is {master.Address.IPv4}{(master.Key==r.Member.Key?" (local)":$" ({master.Router.Name})")}, priority is {master.Effective}");
        }));
    }

    string NtpServer(string address,bool remove)
    {
        var server=NetworkTime.ValidServer(address)??throw new InvalidOperationException("Enter a unicast IPv4 NTP server address.");
        var ntp=router.Ntp;
        if(remove)
        {
            if(ntp is null || !ntp.Servers.Remove(server))throw new InvalidOperationException("That NTP server is not configured.");
            if(ntp.Servers.Count==0 && ntp.Master is null)router.Ntp=null;
            lab.Log(router.Name,$"Removed NTP server {server}.");
            return "NTP server removed.";
        }
        if(ntp?.Servers.Contains(server)==true)return "NTP server set.";
        if(ntp?.Servers.Count>=NtpSettings.MaxServers)throw new InvalidOperationException($"A lab router polls up to {NtpSettings.MaxServers} NTP servers.");
        (router.Ntp??=new()).Servers.Add(server);
        lab.Log(router.Name,$"Added NTP server {server}.");
        return "NTP server set.";
    }
    string NtpMaster(string? stratum,bool remove)
    {
        if(remove)
        {
            if(router.Ntp?.Master is null)throw new InvalidOperationException("This router is not an NTP master.");
            router.Ntp.Master=null;
            if(router.Ntp.Servers.Count==0)router.Ntp=null;
            lab.Log(router.Name,"Stopped serving its own clock over NTP.");
            return "NTP master removed.";
        }
        int value=NtpSettings.DefaultMasterStratum;
        if(stratum is not null && (!int.TryParse(stratum,System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out value) || value is <1 or >15))
            throw new InvalidOperationException("Use an NTP master stratum from 1 to 15.");
        (router.Ntp??=new()).Master=value;
        lab.Log(router.Name,$"Serving its own clock over NTP at stratum {value}.");
        return $"NTP master set at stratum {value}.";
    }

    string Logging(string address,bool remove)
    {
        var host=NetworkTime.ValidServer(address)??throw new InvalidOperationException("Enter a unicast IPv4 Syslog collector address.");
        var logging=router.Logging;
        if(remove)
        {
            if(logging is null || !logging.Hosts.Remove(host))throw new InvalidOperationException("That logging host is not configured.");
            if(logging.Hosts.Count==0 && logging.Trap is null)router.Logging=null;
            lab.Log(router.Name,$"Removed logging host {host}.");
            return "Logging host removed.";
        }
        if(logging?.Hosts.Contains(host)==true)return "Logging host set.";
        if(logging?.Hosts.Count>=SyslogSettings.MaxHosts)throw new InvalidOperationException($"A lab router sends to up to {SyslogSettings.MaxHosts} logging hosts.");
        (router.Logging??=new()).Hosts.Add(host);
        lab.Log(router.Name,$"Added logging host {host}.");
        return "Logging host set.";
    }
    string Trap(string? level)
    {
        if(level is null)
        {
            if(router.Logging?.Trap is null)return "Trap level is already informational.";
            router.Logging.Trap=null;
            if(router.Logging.Hosts.Count==0)router.Logging=null;
            lab.Log(router.Name,"Syslog trap level reset to informational.");
            return "Trap level reset to informational.";
        }
        int value=Syslog.ParseLevel(level);
        (router.Logging??=new()).Trap=value;
        lab.Log(router.Name,$"Syslog trap level {Syslog.LevelName(value)}.");
        return $"Trap level set to {Syslog.LevelName(value)}.";
    }
    string Community(string name,bool remove)
    {
        if(!Snmp.ValidCommunity(name))throw new InvalidOperationException("Use a community string of 1 to 32 printable characters without spaces.");
        var snmp=router.Snmp;
        if(remove)
        {
            if(snmp is null || !snmp.Communities.Remove(name))throw new InvalidOperationException("That community string is not configured.");
            Tidy();
            lab.Log(router.Name,"Removed an SNMP community.");
            return "SNMP community removed.";
        }
        if(snmp?.Communities.Contains(name)==true)return "SNMP community set.";
        if(snmp?.Communities.Count>=SnmpSettings.MaxCommunities)throw new InvalidOperationException($"A lab router accepts up to {SnmpSettings.MaxCommunities} community strings.");
        (router.Snmp??=new()).Communities.Add(name);
        // The log never repeats the community string: it is the agent's only credential.
        lab.Log(router.Name,"Added a read-only SNMP community.");
        return "SNMP community set (read-only).";
    }
    string SnmpText(bool location,string? text)
    {
        if(text is not null && !Snmp.ValidText(text))throw new InvalidOperationException($"Use 1 to {SnmpSettings.MaxText} printable characters.");
        var snmp=router.Snmp??=new();
        if(location)snmp.Location=text;else snmp.Contact=text;
        Tidy();
        lab.Log(router.Name,$"SNMP {(location?"location":"contact")} {(text is null?"removed":"set")}.");
        return $"SNMP {(location?"location":"contact")} {(text is null?"removed":"set")}.";
    }
    void Tidy(){if(router.Snmp is {Communities.Count:0,Contact:null,Location:null})router.Snmp=null;}
    void ConfiguredFromConsole()=>new Syslog(lab).Emit(router,"SYS",5,"CONFIG_I","Configured from console by console");

    public Reply Execute(string line)
    {
        try
        {
            if(line.Length>256)throw new InvalidOperationException("Use a command up to 256 characters.");
            var raw=line.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
            var tokens=raw.Select(s=>s.ToLowerInvariant()).ToArray();
            // Community strings, contact and location keep their case; the rest of the command does not.
            string Rest(int from)=>string.Join(' ',raw[from..]);
            if(tokens.Length==0)return new(true,"");
            if(tokens is ["?"] or ["help"])return new(true,Help);
            if(ConsoleHelp.IsRequest(line,Syntax())){var(found,text)=ConsoleHelp.Answer(line,Syntax());return new(found,text);}
            RequireOnline();
            string result;
            // Access list entries have a variable shape, so they are parsed before the fixed commands.
            if(mode==Mode.AccessList && (tokens[0] is "permit" or "deny" || tokens[0].All(char.IsAsciiDigit)))
                return new(true,AddEntry(tokens));
            switch(tokens)
            {
                case ["enable"] when mode==Mode.User: mode=Mode.Privileged;result="";break;
                case ["disable"] when mode==Mode.Privileged: mode=Mode.User;result="";break;
                case ["configure", "terminal"] when mode==Mode.Privileged: mode=Mode.Configuration;result="";break;
                case ["end"] when mode is Mode.Interface or Mode.Configuration or Mode.Router or Mode.AccessList: mode=Mode.Privileged;selected=null;editing=null;result="";ConfiguredFromConsole();break;
                case ["exit"] when mode!=Mode.User:
                    if(mode==Mode.Configuration)ConfiguredFromConsole();
                    mode=mode switch {Mode.Interface or Mode.Router or Mode.AccessList=>Mode.Configuration,Mode.Configuration=>Mode.Privileged,_=>Mode.User};
                    selected=null;editing=null;result="";break;
                case ["show","access-lists"] when mode is Mode.User or Mode.Privileged: result=ShowLists(null);break;
                case ["show","access-lists",_] when mode is Mode.User or Mode.Privileged: result=ShowLists(raw[2]);break;
                case ["show","ip","interface",var shown] when shown!="brief" && mode is Mode.User or Mode.Privileged: result=ShowInterface(shown);break;
                case ["clear","access-list","counters"] when mode==Mode.Privileged: result=ClearCounters(null);break;
                case ["clear","access-list","counters",_] when mode==Mode.Privileged: result=ClearCounters(raw[3]);break;
                case ["ip","access-list","extended",_] when mode is Mode.Configuration or Mode.AccessList or Mode.Router or Mode.Interface: selected=null;result=EnterList(raw[3]);break;
                case ["no","ip","access-list","extended",_] when mode is Mode.Configuration or Mode.AccessList or Mode.Router or Mode.Interface:
                    result=DeleteList(raw[4]);if(mode==Mode.AccessList&&RouterAcl.Find(router,editing!) is null){mode=Mode.Configuration;editing=null;}break;
                case ["no",var number] when mode==Mode.AccessList: result=RemoveEntry(number);break;
                case ["ip","access-group",_,var direction] when mode==Mode.Interface: result=Bind(raw[2],direction,false);break;
                case ["no","ip","access-group",_,var direction] when mode==Mode.Interface: result=Bind(raw[3],direction,true);break;
                case ["no","ip","access-group",var direction] when mode==Mode.Interface: result=Bind(null,direction,true);break;
                case ["show","ip","interface","brief"] when mode is Mode.User or Mode.Privileged: result=ShowInterfaces();break;
                case ["show","startup-config"] when mode==Mode.Privileged: result=startup.Show(true);break;
                case ["show","archive","config","differences"] when mode==Mode.Privileged: result=startup.Differences();break;
                case ["copy","running-config","startup-config"] when mode==Mode.Privileged: result=startup.CopyRunning();break;
                case ["reload"] when mode==Mode.Privileged:
                    result="Reload discards unsaved running settings. To restore startup-config, type reload confirm.";break;
                case ["reload","confirm"] when mode==Mode.Privileged:
                    result=startup.Reload();mode=Mode.User;selected=null;
                    new Syslog(lab).Emit(router,"SYS",5,"RESTART","System restarted --");break;
                case ["show","running-config"] when mode==Mode.Privileged: result=startup.Show(false);break;
                case ["show","ip","route"] when mode is Mode.User or Mode.Privileged: result=ShowRoutes();break;
                case ["show","clock"] when mode is Mode.User or Mode.Privileged: result=new NetworkTime(lab).ShowClock(router);break;
                case ["show","ntp","status"] when mode is Mode.User or Mode.Privileged: result=new NetworkTime(lab).ShowStatus(router);break;
                case ["show","ntp","associations"] when mode is Mode.User or Mode.Privileged: result=new NetworkTime(lab).ShowAssociations(router);break;
                case ["clock","set",var time,var first,var second,var year] when mode==Mode.Privileged:
                    var clocks=new NetworkTime(lab);var before=clocks.Clock(router);
                    result=clocks.Set(router,NetworkTime.ParseSet(time,first,second,year));
                    static string Short(DateTimeOffset t)=>t.UtcDateTime.ToString("HH:mm:ss 'UTC' ddd MMM d yyyy",System.Globalization.CultureInfo.InvariantCulture);
                    new Syslog(lab).Emit(router,"SYS",6,"CLOCKUPDATE",$"System clock has been updated from {Short(before)} to {Short(clocks.Clock(router))}, configured from console by console.");
                    break;
                case ["show","logging"] when mode==Mode.Privileged: result=new Syslog(lab).Show(router);break;
                case ["logging","host",var host] when mode==Mode.Configuration: result=Logging(host,false);break;
                case ["no","logging","host",var host] when mode==Mode.Configuration: result=Logging(host,true);break;
                case ["logging","trap",var level] when mode==Mode.Configuration: result=Trap(level);break;
                case ["no","logging","trap"] when mode==Mode.Configuration: result=Trap(null);break;
                case ["snmp-server","community",_,"ro"] when mode==Mode.Configuration: result=Community(raw[2],false);break;
                case ["snmp-server","community",_] when mode==Mode.Configuration: result=Community(raw[2],false);break;
                case ["snmp-server","community",_,"rw"] when mode==Mode.Configuration:
                    throw new InvalidOperationException("EITS models read-only SNMP. Use snmp-server community <string> ro.");
                case ["no","snmp-server","community",_,..] when mode==Mode.Configuration && tokens.Length<=5: result=Community(raw[3],true);break;
                case ["snmp-server","contact",_,..] when mode==Mode.Configuration: result=SnmpText(false,Rest(2));break;
                case ["snmp-server","location",_,..] when mode==Mode.Configuration: result=SnmpText(true,Rest(2));break;
                case ["no","snmp-server","contact",..] when mode==Mode.Configuration: result=SnmpText(false,null);break;
                case ["no","snmp-server","location",..] when mode==Mode.Configuration: result=SnmpText(true,null);break;
                case ["ntp","server",var server] when mode==Mode.Configuration: result=NtpServer(server,false);break;
                case ["no","ntp","server",var server] when mode==Mode.Configuration: result=NtpServer(server,true);break;
                case ["ntp","master"] when mode==Mode.Configuration: result=NtpMaster(null,false);break;
                case ["ntp","master",var stratum] when mode==Mode.Configuration: result=NtpMaster(stratum,false);break;
                case ["no","ntp","master"] when mode==Mode.Configuration: result=NtpMaster(null,true);break;
                case ["show","vrrp"] when mode is Mode.User or Mode.Privileged: result=ShowVrrp(false);break;
                case ["show","vrrp","brief"] when mode is Mode.User or Mode.Privileged: result=ShowVrrp(true);break;
                case ["vrrp",var g,"ip",var vip] when mode==Mode.Interface:
                    result=SetVrrp(g,(c,a)=>VrrpAddress(c,a,Group(g),vip),"VRRP virtual address set.");break;
                case ["vrrp",var g,"priority",var pri] when mode==Mode.Interface:
                    if(!int.TryParse(pri,System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out var priority)||priority is <1 or >254)
                        throw new InvalidOperationException("Use a VRRP priority from 1 to 254. The address owner always uses 255.");
                    result=SetVrrp(g,(c,_)=>Existing(c,g) with {Priority=priority},"VRRP priority set.");break;
                case ["vrrp",var g,"preempt"] when mode==Mode.Interface:
                    result=SetVrrp(g,(c,_)=>Existing(c,g) with {Preempt=true},"VRRP preemption on.");break;
                case ["no","vrrp",var g,"preempt"] when mode==Mode.Interface:
                    result=SetVrrp(g,(c,_)=>Existing(c,g) with {Preempt=false},"VRRP preemption off.");break;
                case ["no","vrrp",var g] when mode==Mode.Interface:
                    result=SetVrrp(g,(c,_)=>{Existing(c,g);return null;},"VRRP group removed.");break;
                case ["interface",var alias] when mode is Mode.Configuration or Mode.Interface or Mode.Router or Mode.AccessList:
                    selected=FindPort(alias);mode=Mode.Interface;editing=null;result="";break;
                case ["encapsulation","dot1q",var vlan] when mode==Mode.Interface:
                    Encapsulate(selected!,vlan);result="802.1Q VLAN configured.";break;
                case ["no","interface",var child] when mode==Mode.Configuration:
                    RemoveSubinterface(FindPort(child));result="Subinterface removed.";break;
                case ["ip","address",var address,var mask] when mode==Mode.Interface:
                    Update(selected!,IPv4(address).ToString(),Prefix(mask));result="IPv4 address set.";break;
                case ["ip","helper-address",var helper] when mode==Mode.Interface:
                    var helperIp=IPv4(helper).ToString();
                    if(!Addressing.ValidDhcpHelper(helperIp))throw new InvalidOperationException("Enter a unicast IPv4 DHCP server address.");
                    Address(selected!).DhcpHelper=helperIp;
                    lab.Log(router.Name,$"DHCP helper {helperIp} on {selected!.Alias}.");
                    result="DHCP helper set.";break;
                case ["no","ip","helper-address",var oldHelper] when mode==Mode.Interface:
                    var iface=Address(selected!);
                    if(iface.DhcpHelper!=IPv4(oldHelper).ToString())throw new InvalidOperationException("That DHCP helper is not configured on this interface.");
                    iface.DhcpHelper=null;
                    lab.Log(router.Name,$"Removed DHCP helper on {selected!.Alias}.");
                    result="DHCP helper removed.";break;
                case ["no","ip","address"] when mode==Mode.Interface:
                    Update(selected!,"");result="IPv4 address cleared.";break;
                case ["shutdown"] when mode==Mode.Interface: Update(selected!,enabled:false);result="Interface disabled.";break;
                case ["no","shutdown"] when mode==Mode.Interface: Update(selected!,enabled:true);result="Interface enabled.";break;
                case ["show","ip","ospf"] when mode is Mode.User or Mode.Privileged: result=ShowOspf();break;
                case ["show","ip","ospf","neighbor"] when mode is Mode.User or Mode.Privileged: result=ShowOspfNeighbors();break;
                case ["show","ip","ospf","interface"] when mode is Mode.User or Mode.Privileged: result=ShowOspfInterfaces(false);break;
                case ["show","ip","ospf","interface","brief"] when mode is Mode.User or Mode.Privileged: result=ShowOspfInterfaces(true);break;
                case ["router","ospf",var process] when mode is Mode.Configuration or Mode.Router or Mode.Interface or Mode.AccessList: result=StartOspf(process);mode=Mode.Router;selected=null;editing=null;break;
                case ["no","router","ospf",var process] when mode is Mode.Configuration or Mode.Router or Mode.Interface or Mode.AccessList: result=StopOspf(process);mode=Mode.Configuration;selected=null;editing=null;break;
                case ["router-id",var id] when mode==Mode.Router: result=RouterId(id);break;
                case ["no","router-id"] when mode==Mode.Router: result=RouterId(null);break;
                case ["network",var address,var wildcard,"area",var area] when mode==Mode.Router: result=Network(address,wildcard,area,false);break;
                case ["no","network",var address,var wildcard,"area",var area] when mode==Mode.Router: result=Network(address,wildcard,area,true);break;
                case ["passive-interface",var alias] when mode==Mode.Router: result=Passive(FindPort(alias),true);break;
                case ["no","passive-interface",var alias] when mode==Mode.Router: result=Passive(FindPort(alias),false);break;
                case ["ip","ospf","cost",var value] when mode==Mode.Interface: result=OspfSetting(selected!,"cost",value);break;
                case ["ip","ospf","hello-interval",var value] when mode==Mode.Interface: result=OspfSetting(selected!,"hello-interval",value);break;
                case ["ip","ospf","dead-interval",var value] when mode==Mode.Interface: result=OspfSetting(selected!,"dead-interval",value);break;
                case ["no","ip","ospf",var setting] when mode==Mode.Interface: result=OspfSetting(selected!,setting,null);break;
                case ["show","ip","nat","translations"] when mode is Mode.User or Mode.Privileged: result=ShowNat();break;
                case ["ip","nat","inside","source","static",var local,var global] when mode==Mode.Configuration: result=NatStatic(local,global,false);break;
                case ["no","ip","nat","inside","source","static",var local,var global] when mode==Mode.Configuration: result=NatStatic(local,global,true);break;
                case ["ip","nat","inside","source","list",_,"interface",_,"overload"] when mode==Mode.Configuration: result=NatOverload(raw[5],raw[7],false);break;
                case ["no","ip","nat","inside","source","list",_,"interface",_,"overload"] when mode==Mode.Configuration: result=NatOverload(raw[6],raw[8],true);break;
                case ["ip","nat",var side] when mode==Mode.Interface: result=NatSide(selected!,side,false);break;
                case ["no","ip","nat",var side] when mode==Mode.Interface: result=NatSide(selected!,side,true);break;
                case ["ip","route",var dest,var netmask,var next] when mode==Mode.Configuration: result=Route(dest,netmask,next,false);break;
                case ["no","ip","route",var dest,var netmask,var next] when mode==Mode.Configuration: result=Route(dest,netmask,next,true);break;
                default: throw new InvalidOperationException("Unsupported command in this mode. Type ? for help.");
            }
            return new(true,result);
        }
        catch(InvalidOperationException e){return new(false,e.Message);}
    }
}
