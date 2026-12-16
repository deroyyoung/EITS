using System.Net.Sockets;
using System.Text.Json.Serialization;

namespace Eits.Core;

public sealed record DeviceConfig(string Hostname, List<ConfigPort> Ports, List<StaticRoute> Routes,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? BridgePriority = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] OspfProcess? Ospf = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<NatStatic>? NatStatics = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<AccessList>? AccessLists = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? DhcpSnooping = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<int>? SnoopingVlans = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] NtpSettings? Ntp = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SyslogSettings? Logging = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SnmpSettings? Snmp = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] NatOverload? NatOverload = null);
public sealed record ConfigPort(Guid LinkId, bool Enabled, int AccessVlan, List<int> TaggedVlans, Addressing Network,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<VlanSubinterface>? Subinterfaces = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? StpCost = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? StpPriority = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? ChannelGroup = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ChannelMode? ChannelMode = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? SecurePort = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? SecureMaximum = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SecurityViolation? SecureViolation = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] List<string>? SecureMacs = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] OspfInterface? Ospf = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] NatRole? Nat = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? SnoopingTrust = null);

/// <summary>Lab-only device startup configuration. Copies administrative settings, not live topology or sessions.</summary>
/// <summary>A reload the simulator refuses, as a real device would, leaving the running config unchanged: no saved config,
/// an invalid one, a saved hostname now used by another device, or saved channel groups that no longer fit. It is an
/// <see cref="InvalidOperationException"/>, so the consoles show its message as before; callers that must tell a refusal
/// apart from a bug catch this type only.</summary>
public sealed class StartupReloadRefusedException(string message):InvalidOperationException(message);

public sealed class StartupConfiguration(LabState lab,Device device)
{
    const int MaxPorts=512;
    const int MaxRoutes=1024;
    bool Router=>device.Kind==DeviceKind.Router;
    static bool Eligible(DeviceKind kind)=>kind is DeviceKind.Switch or DeviceKind.Router;
    Link[] Links()=>lab.Links.Where(l=>l.Has(device.Id)).ToArray();
    void RequireDevice()
    {
        if(!Eligible(device.Kind)||!lab.Devices.Contains(device)||!device.Online)
            throw new InvalidOperationException("Select an online lab router or switch.");
    }
    static List<VlanSubinterface>? CloneSubinterfaces(List<VlanSubinterface>? source) =>
        source?.Select(s=>new VlanSubinterface {Vlan=s.Vlan,Enabled=s.Enabled,Network=s.Network.Copy(),Ospf=s.Ospf?.Clone(),Nat=s.Nat}).ToList();

    DeviceConfig Capture()
    {
        var ports=Links().Select(l=>{
            var p=l.At(device.Id);
            return new ConfigPort(l.Id,p.Enabled,p.AccessVlan,[..p.TaggedVlans],p.Network.Copy(),CloneSubinterfaces(p.Subinterfaces),
                Router?null:p.StpCost,Router?null:p.StpPriority)
                {ChannelGroup=Router?null:p.ChannelGroup,ChannelMode=Router?null:p.ChannelMode,
                 SecurePort=Router?null:p.SecurePort,SecureMaximum=Router?null:p.SecureMaximum,SecureViolation=Router?null:p.SecureViolation,
                 SecureMacs=Router||p.SecureMacs is null?null:[..p.SecureMacs],Ospf=Router?p.Ospf?.Clone():null,Nat=Router?p.Nat:null,SnoopingTrust=Router?null:p.SnoopingTrust};
        }).ToList();
        return new DeviceConfig(device.Name,ports,Router?[..device.Routes]:[],Router?null:device.BridgePriority,Router?device.Ospf?.Clone():null,
            Router&&device.NatStatics is { } nat?[..nat]:null,Router?RouterAcl.Clone(device.AccessLists):null,
            Router?null:device.DhcpSnooping,Router||device.SnoopingVlans is null?null:[..device.SnoopingVlans],Router?device.Ntp?.Clone():null,Router?device.Logging?.Clone():null,Router?device.Snmp?.Clone():null,Router?device.NatOverload:null);
    }
    DeviceConfig RequireSaved()
    {
        RequireDevice();
        return device.StartupConfig??throw new InvalidOperationException("No startup-config. Run copy running-config startup-config first.");
    }
    public string CopyRunning()
    {
        RequireDevice();
        var snapshot=Capture();
        if(!Valid(device.Kind,snapshot))
            throw new InvalidOperationException("Running config could not be saved: invalid device, port, or route settings.");
        device.StartupConfig=snapshot;
        lab.Log(device.Name,"Copied running-config to startup-config.");
        return "Startup-config saved. Save the lab file to retain it across EITS sessions.";
    }
    public string Reload()
    {
        DeviceConfig saved;
        try{saved=RequireSaved();}
        catch(InvalidOperationException e){throw new StartupReloadRefusedException(e.Message);}
        if(!Valid(device.Kind,saved))
            throw new StartupReloadRefusedException("Invalid startup-config. Running config was not changed.");
        if(lab.Devices.Any(d=>d!=device&&d.Name.Equals(saved.Hostname,StringComparison.OrdinalIgnoreCase)))
            throw new StartupReloadRefusedException($"Startup hostname {saved.Hostname} is already in use. Running config was not changed.");

        // Clone everything before applying. A cable removed since saving is not
        // recreated. A new cable never inherits settings from a reused CLI alias.
        var links=Links();
        var snapshots=saved.Ports.ToDictionary(p=>p.LinkId);
        var changes=links.Where(l=>snapshots.ContainsKey(l.Id)).Select(l=>{
            var s=snapshots[l.Id];
            return (Port:l.At(device.Id), Config:s, Tags:s.TaggedVlans.ToList(), Net:s.Network.Copy(), Subinterfaces:CloneSubinterfaces(s.Subinterfaces));
        }).ToArray();
        var routes=Router?saved.Routes.ToList():null;
        // Restored groups must still fit beside new cables configured since saving: one mode per group, at most 8 members.
        var restored=changes.ToDictionary(c=>c.Port,c=>(c.Config.ChannelGroup,c.Config.ChannelMode));
        if(!Router && !EtherChannel.ValidPorts(links.Select(l=>restored.TryGetValue(l.At(device.Id),out var r)?r:(l.At(device.Id).ChannelGroup,l.At(device.Id).ChannelMode)),true))
            throw new StartupReloadRefusedException("Startup-config channel groups conflict with ports added since it was saved. Running config was not changed.");
        device.Name=saved.Hostname;
        foreach(var change in changes)
        {
            change.Port.Enabled=change.Config.Enabled;
            change.Port.AccessVlan=change.Config.AccessVlan;
            change.Port.TaggedVlans=change.Tags;
            change.Port.Network=change.Net;
            change.Port.Subinterfaces=change.Subinterfaces;
            if(Router){change.Port.Ospf=change.Config.Ospf?.Clone();change.Port.Nat=change.Config.Nat;}
            if(!Router){change.Port.StpCost=change.Config.StpCost;change.Port.StpPriority=change.Config.StpPriority;
                change.Port.ChannelGroup=change.Config.ChannelGroup;change.Port.ChannelMode=change.Config.ChannelMode;
                change.Port.SecurePort=change.Config.SecurePort;change.Port.SecureMaximum=change.Config.SecureMaximum;
                change.Port.SecureViolation=change.Config.SecureViolation;change.Port.SecureMacs=change.Config.SecureMacs is { } macs?[..macs]:null;
                change.Port.SnoopingTrust=change.Config.SnoopingTrust;}
        }
        if(routes is not null)
        {
            device.Routes=routes;
            device.Ospf=saved.Ospf?.Clone();
            device.NatStatics=saved.NatStatics is { } nat?[..nat]:null;
            device.NatOverload=saved.NatOverload;
            device.AccessLists=RouterAcl.Clone(saved.AccessLists);
            device.Ntp=saved.Ntp?.Clone();
            device.Logging=saved.Logging?.Clone();
            device.Snmp=saved.Snmp?.Clone();
            new NetworkTime(lab).Restart(device);
            new Syslog(lab).Restart(device);
            new Snmp(lab).Restart(device);
            // A reboot starts every access list counter from zero.
            new RouterAcl(lab).ClearCounters(device);
        }
        else
        {
            device.BridgePriority=saved.BridgePriority;
            device.DhcpSnooping=saved.DhcpSnooping;
            device.SnoopingVlans=saved.SnoopingVlans is { } vlans?[..vlans]:null;
            // A reboot starts with an empty binding table; clients rebuild it when they renew.
            new DhcpSnooping(lab).Clear(device);
        }
        lab.LearnedArp.ClearDevice(device.Id);
        // A reload drops learned secure MACs, violation counts and err-disabled ports, as a real reboot does.
        foreach(var key in lab.SecureStates.Keys.Where(k=>k.Switch==device.Id).ToArray())lab.SecureStates.Remove(key);
        int missing=saved.Ports.Count-changes.Length, added=links.Length-changes.Length;
        lab.Log(device.Name,$"Reloaded simulated startup-config. Restored {changes.Length} port(s); skipped {missing} removed, left {added} new unchanged.");
        return $"Reloaded startup-config. Restored {changes.Length} port(s); skipped {missing} removed; left {added} new unchanged.";
    }
    public string Show(bool saved)
    {
        var cfg=saved?RequireSaved():Capture();
        var links=Links();
        var aliases=links.Select((l,i)=>(l.Id,Alias:Router?$"Gi0/{i}":$"Gi1/0/{i+1}")).ToDictionary(l=>l.Id,l=>l.Alias);
        var lines=new List<string>{$"hostname {cfg.Hostname}","!"};
        if(cfg.BridgePriority is { } bridge){lines.Add($"spanning-tree priority {bridge}");lines.Add("!");}
        foreach(var list in cfg.AccessLists??[])
        {
            lines.Add($"ip access-list extended {list.Name}");
            lines.AddRange(list.Entries.Select(e=>" "+RouterAcl.Show(e)));
            lines.Add("!");
        }
        AddSnooping(lines,cfg.DhcpSnooping,cfg.SnoopingVlans);
        foreach(var p in cfg.Ports)
        {
            lines.Add(aliases.TryGetValue(p.LinkId,out var alias)?$"interface {alias}":$"! Removed cable {p.LinkId}");
            if(!Router)
            {
                if(p.TaggedVlans.Count>0) { lines.Add(" switchport mode trunk");lines.Add($" switchport trunk allowed vlan {string.Join(",",p.TaggedVlans)}"); }
                else { lines.Add(" switchport mode access");lines.Add($" switchport access vlan {p.AccessVlan}"); }
                if(p.StpCost is { } cost)lines.Add($" spanning-tree cost {cost}");
                if(p.StpPriority is { } priority)lines.Add($" spanning-tree port-priority {priority}");
                if(p.ChannelGroup is { } group)lines.Add($" channel-group {group} mode {p.ChannelMode.ToString()!.ToLowerInvariant()}");
                AddSecurity(lines,p.SecurePort,p.SecureMaximum,p.SecureViolation,p.SecureMacs);
                if(p.SnoopingTrust==true)lines.Add(" ip dhcp snooping trust");
            }
            AddAddress(lines,p.Network);
            AddOspf(lines,p.Ospf);
            if(p.Nat is { } role)lines.Add($" ip nat {role.ToString().ToLowerInvariant()}");
            lines.Add(p.Enabled?" no shutdown":" shutdown");
            lines.Add("!");
            if(p.Subinterfaces is { } subs)
                foreach(var sub in subs.OrderBy(s=>s.Vlan))
                {
                    lines.Add(alias is null ? $"! Removed subinterface VLAN {sub.Vlan}" : $"interface {alias}.{sub.Vlan}");
                    lines.Add($" encapsulation dot1q {sub.Vlan}");
                    AddAddress(lines,sub.Network);
                    AddOspf(lines,sub.Ospf);
                    if(sub.Nat is { } subRole)lines.Add($" ip nat {subRole.ToString().ToLowerInvariant()}");
                    lines.Add(sub.Enabled?" no shutdown":" shutdown");
                    lines.Add("!");
                }
        }
        if(cfg.Ospf is { } ospf)
        {
            lines.Add($"router ospf {ospf.ProcessId}");
            if(ospf.RouterId is { } id)lines.Add($" router-id {id}");
            foreach(var p in cfg.Ports)
            {
                var alias=aliases.GetValueOrDefault(p.LinkId);
                if(alias is null)continue;
                if(p.Ospf?.Passive==true)lines.Add($" passive-interface {alias}");
                foreach(var sub in (p.Subinterfaces??[]).Where(s=>s.Ospf?.Passive==true).OrderBy(s=>s.Vlan))lines.Add($" passive-interface {alias}.{sub.Vlan}");
            }
            foreach(var n in ospf.Networks)lines.Add($" network {n.Address} {n.Wildcard} area 0");
            lines.Add("!");
        }
        foreach(var n in cfg.NatStatics??[])lines.Add($"ip nat inside source static {n.Local} {n.Global}");
        if(cfg.NatOverload is { } ov)lines.Add($"ip nat inside source list {ov.AccessList} interface {ov.OutsideInterface} overload");
        foreach(var r in cfg.Routes)
            lines.Add($"{(r.Network.Contains(':')?"ipv6":"ip")} route {r.Network} {r.NextHop}");
        if(cfg.Ntp is { } ntp)
        {
            if(ntp.Master is { } stratum)lines.Add(stratum==NtpSettings.DefaultMasterStratum?"ntp master":$"ntp master {stratum}");
            lines.AddRange(ntp.Servers.Select(s=>$"ntp server {s}"));
        }
        if(cfg.Logging is { } logging)
        {
            if(logging.Trap is { } trap)lines.Add($"logging trap {Syslog.LevelName(trap)}");
            lines.AddRange(logging.Hosts.Select(h=>$"logging host {h}"));
        }
        if(cfg.Snmp is { } snmp)
        {
            lines.AddRange(snmp.Communities.Select(c=>$"snmp-server community {c} RO"));
            if(snmp.Contact is { } contact)lines.Add($"snmp-server contact {contact}");
            if(snmp.Location is { } location)lines.Add($"snmp-server location {location}");
        }
        lines.Add("end");
        return string.Join("\n",lines);
    }
    /// <summary>
    /// Read-only text comparison of the saved startup-config with the running settings, in the contextual style of IOS
    /// <c>show archive config differences</c>: each changed top-level line or interface block is listed, with <c>+</c> for
    /// lines only in running-config and <c>-</c> for lines only in startup-config. Both sides use the
    /// <c>show startup-config</c> text. It is not an exact reload preview: reload skips saved ports whose cable is gone and
    /// leaves ports on new cables unchanged, so when the cabling has changed a closing note says so. Nothing is saved,
    /// logged or changed.
    /// </summary>
    public string Differences()
    {
        var config=RequireSaved();
        var current=Links().Select(l=>l.Id).ToHashSet();
        int removedCables=config.Ports.Count(p=>!current.Contains(p.LinkId));
        int newCables=current.Count(id=>config.Ports.All(p=>p.LinkId!=id));
        var saved=Blocks(Show(true));
        var running=Blocks(Show(false));
        var lines=new List<string>();
        foreach(var (header,children) in running)
        {
            var old=saved.FirstOrDefault(b=>b.Header==header);
            if(old.Header is null)
            {
                lines.Add("+"+header);
                lines.AddRange(children.Select(c=>" +"+c.TrimStart()));
                continue;
            }
            var removed=Without(old.Children,children);
            var added=Without(children,old.Children);
            if(removed.Count==0&&added.Count==0)continue;
            lines.Add(header);
            lines.AddRange(removed.Select(c=>" -"+c.TrimStart()));
            lines.AddRange(added.Select(c=>" +"+c.TrimStart()));
        }
        foreach(var (header,children) in saved.Where(b=>running.All(r=>r.Header!=b.Header)))
        {
            lines.Add("-"+header);
            lines.AddRange(children.Select(c=>" -"+c.TrimStart()));
        }
        if(lines.Count==0)return "No differences. The running-config matches the startup-config.";
        var text="Contextual Config Diffs (+ only in running-config, - only in startup-config):\n"+string.Join("\n",lines);
        if(removedCables+newCables>0)
            text+=$"\nNote: this compares saved and running text; it is not a reload preview. The cabling has changed since saving: "+
                $"reload skips {(removedCables==1?"1 saved port whose cable was":$"{removedCables} saved ports whose cables were")} removed "+
                $"and leaves {(newCables==1?"1 port on a new cable":$"{newCables} ports on new cables")} unchanged.";
        return text;
    }
    /// <summary>Top-level lines with their indented children; "!" separators and "end" are dropped.</summary>
    static List<(string Header,List<string> Children)> Blocks(string config)
    {
        var blocks=new List<(string Header,List<string> Children)>();
        foreach(var line in config.Split('\n'))
        {
            if(line is "!" or "end"||line.Length==0)continue;
            if(line.StartsWith(' ')&&blocks.Count>0)blocks[^1].Children.Add(line);
            else blocks.Add((line.StartsWith("! Removed cable ",StringComparison.Ordinal)?"! Saved port on a removed cable":line,[]));
        }
        return blocks;
    }
    /// <summary>Lines of <paramref name="from"/> not matched one-for-one in <paramref name="other"/>, in order.</summary>
    static List<string> Without(List<string> from,List<string> other)
    {
        var left=other.ToList();var result=new List<string>();
        foreach(var line in from)if(!left.Remove(line))result.Add(line);
        return result;
    }
    /// <summary>Port-security lines in IOS order, shared with show running-config.</summary>
    internal static void AddSecurity(List<string> lines,bool? enabled,int? maximum,SecurityViolation? violation,List<string>? macs)
    {
        if(enabled==true)lines.Add(" switchport port-security");
        if(maximum is { } max)lines.Add($" switchport port-security maximum {max}");
        if(violation is { } mode)lines.Add($" switchport port-security violation {PortSecurity.Name(mode)}");
        foreach(var mac in macs??[])lines.Add($" switchport port-security mac-address {PortSecurity.Dotted(mac)}");
    }
    static void AddOspf(List<string> lines,OspfInterface? ospf)
    {
        if(ospf?.Cost is { } cost)lines.Add($" ip ospf cost {cost}");
        if(ospf?.Hello is { } hello)lines.Add($" ip ospf hello-interval {hello}");
        if(ospf?.Dead is { } dead)lines.Add($" ip ospf dead-interval {dead}");
    }
    /// <summary>Global DHCP snooping lines in IOS order, shared with show running-config.</summary>
    internal static void AddSnooping(List<string> lines,bool? enabled,List<int>? vlans)
    {
        if(vlans is {Count:>0})lines.Add($"ip dhcp snooping vlan {SwitchConsole.Format(vlans)}");
        if(enabled==true)lines.Add("ip dhcp snooping");
        if(vlans is {Count:>0}||enabled==true)lines.Add("!");
    }
    static void AddAddress(List<string> lines,Addressing network)
    {
        if(network.IPv4.Length>0)lines.Add($" ip address {network.IPv4}/{network.Prefix4}");
        if(network.Gateway4.Length>0)lines.Add($" ip gateway {network.Gateway4}");
        if(network.IPv6.Length>0)lines.Add($" ipv6 address {network.IPv6}/{network.Prefix6}");
        if(network.Gateway6.Length>0)lines.Add($" ipv6 gateway {network.Gateway6}");
        if(network.Dns.Length>0)lines.Add($" dns server {network.Dns}");
        if(network.DhcpHelper is { } helper)lines.Add($" ip helper-address {helper}");
        if(network.AclIn is { } aclIn)lines.Add($" ip access-group {aclIn} in");
        if(network.AclOut is { } aclOut)lines.Add($" ip access-group {aclOut} out");
        foreach(var g in network.Vrrp??[])
        {
            lines.Add($" vrrp {g.Group} ip {g.Address}");
            if(g.Priority!=100)lines.Add($" vrrp {g.Group} priority {g.Priority}");
            if(!g.Preempt)lines.Add($" no vrrp {g.Group} preempt");
        }
    }
    internal static bool Valid(DeviceKind kind,DeviceConfig? cfg)
    {
        if(cfg is null)return true;
        return Eligible(kind) && !string.IsNullOrWhiteSpace(cfg.Hostname) && cfg.Hostname.Length<=64 &&
            !cfg.Hostname.Any(char.IsControl) && cfg.Ports is {Count:<=MaxPorts} && cfg.Routes is {Count:<=MaxRoutes} &&
            (kind==DeviceKind.Router || cfg.Routes.Count==0) &&
            SpanningTree.ValidBridgePriority(cfg.BridgePriority) && (kind==DeviceKind.Switch || cfg.BridgePriority is null) &&
            OspfProcess.Valid(cfg.Ospf) && (kind==DeviceKind.Router || cfg.Ospf is null) &&
            Nat.Valid(cfg.NatStatics) && (kind==DeviceKind.Router || cfg.NatStatics is null) &&
            Nat.ValidOverload(cfg.NatOverload) && (kind==DeviceKind.Router || cfg.NatOverload is null) &&
            RouterAcl.Valid(cfg.AccessLists,kind==DeviceKind.Router) &&
            DhcpSnooping.Valid(cfg.DhcpSnooping,cfg.SnoopingVlans,kind==DeviceKind.Switch) &&
            NetworkTime.Valid(kind,cfg.Ntp) && Syslog.Valid(kind,cfg.Logging) && Snmp.Valid(kind,cfg.Snmp) &&
            cfg.Ports.All(p=>p is not null && p.LinkId!=Guid.Empty && p.AccessVlan is >=1 and <=4094 &&
                p.TaggedVlans is {Count:<=4094} && p.TaggedVlans.All(v=>v is >=1 and <=4094) && ValidAddress(p.Network) && (kind==DeviceKind.Router || p.Network.DhcpHelper is null && p.Network.Vrrp is null && RouterAcl.Unbound(p.Network)) && ValidSubinterfaces(kind,p.Subinterfaces) &&
                SpanningTree.ValidPortCost(p.StpCost) && SpanningTree.ValidPortPriority(p.StpPriority) &&
                (kind==DeviceKind.Switch || p.StpCost is null && p.StpPriority is null) &&
                OspfInterface.Valid(p.Ospf) && (kind==DeviceKind.Router || p.Ospf is null) &&
                Nat.ValidRole(p.Nat) && (kind==DeviceKind.Router || p.Nat is null) &&
                p.TaggedVlans is not null && PortSecurity.Valid(p.SecurePort,p.SecureMaximum,p.SecureViolation,p.SecureMacs,p.TaggedVlans.Count>0,p.ChannelGroup,kind==DeviceKind.Switch) &&
                DhcpSnooping.ValidTrust(p.SnoopingTrust,kind==DeviceKind.Switch)) &&
            cfg.Ports.Select(p=>p.LinkId).Distinct().Count()==cfg.Ports.Count &&
            EtherChannel.ValidPorts(cfg.Ports.Select(p=>(p.ChannelGroup,p.ChannelMode)),kind==DeviceKind.Switch) &&
            cfg.Routes.All(r=>r is not null && r.Network is not null && r.NextHop is not null &&
                IpMath.Cidr(r.Network,out var net,out _) && IpMath.Parse(r.NextHop,out var hop) && hop.AddressFamily==net.AddressFamily);
    }
    static bool ValidSubinterfaces(DeviceKind kind,List<VlanSubinterface>? subs) =>
        subs is null || kind==DeviceKind.Router && subs.Count<=VlanSubinterface.MaxPerPort &&
        subs.All(s=>s is not null && s.Vlan is >=1 and <=4094 && ValidAddress(s.Network) && OspfInterface.Valid(s.Ospf) && Nat.ValidRole(s.Nat)) &&
        subs.Select(s=>s.Vlan).Distinct().Count()==subs.Count;
    static bool ValidAddress(Addressing? a)
    {
        static bool Optional(string? s,AddressFamily family)=>s is not null &&
            (s.Length==0||IpMath.Parse(s,out var parsed)&&parsed.AddressFamily==family);
        return a is not null && a.Prefix4 is >=0 and <=32 && a.Prefix6 is >=0 and <=128 &&
            Optional(a.IPv4,AddressFamily.InterNetwork) && Optional(a.Gateway4,AddressFamily.InterNetwork) &&
            Optional(a.IPv6,AddressFamily.InterNetworkV6) && Optional(a.Gateway6,AddressFamily.InterNetworkV6) &&
            a.Dns is not null && (a.Dns.Length==0||IpMath.Parse(a.Dns,out _)) && Addressing.ValidDhcpHelper(a.DhcpHelper) && RouterAcl.ValidBinding(a) && Vrrp.Valid(a.Vrrp);
    }
}
