using System.Net;
using System.Net.Sockets;

namespace Eits.Core;

public sealed class RouterConsole
{
    enum Mode { User, Privileged, Configuration, Interface, AccessList }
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
        Mode.User=>">",Mode.Privileged=>"#",Mode.Configuration=>"(config)#",Mode.AccessList=>"(config-ext-nacl)#",_=>"(config-if)#"
    });
    public string Help=>mode switch
    {
        Mode.User => "enable | show ip interface brief | show ip interface <Gi0/n[.VLAN]> | show ip route | show access-lists [<name>] | ?",
        Mode.Privileged => "configure terminal | disable | show ip interface brief | show ip interface <Gi0/n[.VLAN]> | show ip route | show access-lists [<name>] | " +
             "clear access-list counters [<name>] | show running-config | show startup-config | copy running-config startup-config | reload | ?",
        Mode.Configuration => "interface <Gi0/n[.VLAN]> | no interface <Gi0/n.VLAN> | ip route <destination> <mask> <next-hop> | no ip route <destination> <mask> <next-hop> | " +
             "ip access-list extended <name> | no ip access-list extended <name> | exit | end | ?",
        Mode.AccessList => "[<sequence>] permit|deny ip <source> <destination> | no <sequence> | exit | end | ? " +
             "(source and destination: any, host A.B.C.D, A.B.C.D/len or A.B.C.D <wildcard>)",
        _ => (selected?.Vlan is int vlan ? $"encapsulation dot1q {vlan} | " : "") +
             "ip address <IPv4> <mask> | ip helper-address <IPv4> | no ip helper-address <IPv4> | no ip address | " +
             "ip access-group <name> in|out | no ip access-group [<name>] in|out | shutdown | no shutdown | exit | end | ?"
    };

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
            !new PortSecurity(lab).ErrDisabled(peer, port.Cable));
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
        if(at>=tokens.Length || tokens[at]!="ip")
            throw new InvalidOperationException("Only the ip protocol keyword is simulated, as in permit ip <source> <destination>. Protocol and port matching are not simulated yet.");
        at++;
        var source=RouterAcl.ParseAddress(tokens,ref at);
        var destination=RouterAcl.ParseAddress(tokens,ref at);
        if(at!=tokens.Length)throw new InvalidOperationException("Unexpected text after the destination. Options such as log are not simulated.");
        var list=Editing();
        if(list.Entries.Count>=RouterAcl.MaxEntries)
            throw new InvalidOperationException($"An access list can hold up to {RouterAcl.MaxEntries} entries in this lab.");
        if(list.Entries.FirstOrDefault(e=>e.Permit==permit&&e.Source==source&&e.Destination==destination) is { } same)
            throw new InvalidOperationException($"This entry already exists as line {same.Sequence}.");
        long next=sequence ?? (list.Entries.Count==0?RouterAcl.Step:(long)list.Entries[^1].Sequence+RouterAcl.Step);
        if(next>RouterAcl.MaxSequence)throw new InvalidOperationException("No sequence number is left after the last line. Type one, such as 15 permit ip any any.");
        if(list.Entries.Any(e=>e.Sequence==next))
            throw new InvalidOperationException($"Sequence number {next} is already in use. Remove it with no {next} first.");
        var entry=new AclEntry((int)next,permit,source,destination);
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

    public Reply Execute(string line)
    {
        try
        {
            if(line.Length>256)throw new InvalidOperationException("Use a command up to 256 characters.");
            var raw=line.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
            var tokens=raw.Select(s=>s.ToLowerInvariant()).ToArray();
            if(tokens.Length==0)return new(true,"");
            if(tokens is ["?"] or ["help"])return new(true,Help);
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
                case ["end"] when mode is Mode.Interface or Mode.Configuration or Mode.AccessList: mode=Mode.Privileged;selected=null;editing=null;result="";break;
                case ["exit"] when mode!=Mode.User:
                    mode=mode switch {Mode.Interface or Mode.AccessList=>Mode.Configuration,Mode.Configuration=>Mode.Privileged,_=>Mode.User};
                    selected=null;editing=null;result="";break;
                case ["show","access-lists"] when mode is Mode.User or Mode.Privileged: result=ShowLists(null);break;
                case ["show","access-lists",_] when mode is Mode.User or Mode.Privileged: result=ShowLists(raw[2]);break;
                case ["show","ip","interface",var shown] when shown!="brief" && mode is Mode.User or Mode.Privileged: result=ShowInterface(shown);break;
                case ["clear","access-list","counters"] when mode==Mode.Privileged: result=ClearCounters(null);break;
                case ["clear","access-list","counters",_] when mode==Mode.Privileged: result=ClearCounters(raw[3]);break;
                case ["ip","access-list","extended",_] when mode is Mode.Configuration or Mode.AccessList: selected=null;result=EnterList(raw[3]);break;
                case ["no","ip","access-list","extended",_] when mode is Mode.Configuration or Mode.AccessList:
                    result=DeleteList(raw[4]);if(mode==Mode.AccessList&&RouterAcl.Find(router,editing!) is null){mode=Mode.Configuration;editing=null;}break;
                case ["no",var number] when mode==Mode.AccessList: result=RemoveEntry(number);break;
                case ["ip","access-group",_,var direction] when mode==Mode.Interface: result=Bind(raw[2],direction,false);break;
                case ["no","ip","access-group",_,var direction] when mode==Mode.Interface: result=Bind(raw[3],direction,true);break;
                case ["no","ip","access-group",var direction] when mode==Mode.Interface: result=Bind(null,direction,true);break;
                case ["show","ip","interface","brief"] when mode is Mode.User or Mode.Privileged: result=ShowInterfaces();break;
                case ["show","startup-config"] when mode==Mode.Privileged: result=startup.Show(true);break;
                case ["copy","running-config","startup-config"] when mode==Mode.Privileged: result=startup.CopyRunning();break;
                case ["reload"] when mode==Mode.Privileged:
                    result="Reload discards unsaved running settings. To restore startup-config, type reload confirm.";break;
                case ["reload","confirm"] when mode==Mode.Privileged:
                    result=startup.Reload();mode=Mode.User;selected=null;break;
                case ["show","running-config"] when mode==Mode.Privileged: result=startup.Show(false);break;
                case ["show","ip","route"] when mode is Mode.User or Mode.Privileged: result=ShowRoutes();break;
                case ["interface",var alias] when mode is Mode.Configuration or Mode.Interface or Mode.AccessList:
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
                case ["ip","route",var dest,var netmask,var next] when mode==Mode.Configuration: result=Route(dest,netmask,next,false);break;
                case ["no","ip","route",var dest,var netmask,var next] when mode==Mode.Configuration: result=Route(dest,netmask,next,true);break;
                default: throw new InvalidOperationException("Unsupported command in this mode. Type ? for help.");
            }
            return new(true,result);
        }
        catch(InvalidOperationException e){return new(false,e.Message);}
    }
}
