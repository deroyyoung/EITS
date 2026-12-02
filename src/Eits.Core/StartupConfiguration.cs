using System.Net.Sockets;

namespace Eits.Core;

public sealed record DeviceConfig(string Hostname, List<ConfigPort> Ports, List<StaticRoute> Routes);
public sealed record ConfigPort(Guid LinkId, bool Enabled, int AccessVlan, List<int> TaggedVlans, Addressing Network);

/// <summary>Lab-only device startup configuration. Copies administrative settings, not live topology or sessions.</summary>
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
    DeviceConfig Capture()
    {
        var ports=Links().Select(l=>{
            var p=l.At(device.Id);
            return new ConfigPort(l.Id,p.Enabled,p.AccessVlan,[..p.TaggedVlans],p.Network with {});
        }).ToList();
        return new DeviceConfig(device.Name,ports,Router?[..device.Routes]:[]);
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
        var saved=RequireSaved();
        if(!Valid(device.Kind,saved))
            throw new InvalidOperationException("Invalid startup-config. Running config was not changed.");
        if(lab.Devices.Any(d=>d!=device&&d.Name.Equals(saved.Hostname,StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException($"Startup hostname {saved.Hostname} is already in use. Running config was not changed.");

        // Clone everything before applying. A cable removed since saving is not
        // recreated. A new cable never inherits settings from a reused CLI alias.
        var links=Links();
        var snapshots=saved.Ports.ToDictionary(p=>p.LinkId);
        var changes=links.Where(l=>snapshots.ContainsKey(l.Id)).Select(l=>{
            var s=snapshots[l.Id];
            return (Port:l.At(device.Id), Config:s, Tags:s.TaggedVlans.ToList(), Net:s.Network with {});
        }).ToArray();
        var routes=Router?saved.Routes.ToList():null;
        device.Name=saved.Hostname;
        foreach(var change in changes)
        {
            change.Port.Enabled=change.Config.Enabled;
            change.Port.AccessVlan=change.Config.AccessVlan;
            change.Port.TaggedVlans=change.Tags;
            change.Port.Network=change.Net;
        }
        if(routes is not null)device.Routes=routes;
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
        foreach(var p in cfg.Ports)
        {
            lines.Add(aliases.TryGetValue(p.LinkId,out var alias)?$"interface {alias}":$"! Removed cable {p.LinkId}");
            if(!Router)
            {
                if(p.TaggedVlans.Count>0) { lines.Add(" switchport mode trunk");lines.Add($" switchport trunk allowed vlan {string.Join(",",p.TaggedVlans)}"); }
                else { lines.Add(" switchport mode access");lines.Add($" switchport access vlan {p.AccessVlan}"); }
            }
            if(p.Network.IPv4.Length>0)lines.Add($" ip address {p.Network.IPv4}/{p.Network.Prefix4}");
            if(p.Network.Gateway4.Length>0)lines.Add($" ip gateway {p.Network.Gateway4}");
            if(p.Network.IPv6.Length>0)lines.Add($" ipv6 address {p.Network.IPv6}/{p.Network.Prefix6}");
            if(p.Network.Gateway6.Length>0)lines.Add($" ipv6 gateway {p.Network.Gateway6}");
            if(p.Network.Dns.Length>0)lines.Add($" dns server {p.Network.Dns}");
            lines.Add(p.Enabled?" no shutdown":" shutdown");
            lines.Add("!");
        }
        foreach(var r in cfg.Routes)
            lines.Add($"{(r.Network.Contains(':')?"ipv6":"ip")} route {r.Network} {r.NextHop}");
        lines.Add("end");
        return string.Join("\n",lines);
    }
    internal static bool Valid(DeviceKind kind,DeviceConfig? cfg)
    {
        if(cfg is null)return true;
        return Eligible(kind) && !string.IsNullOrWhiteSpace(cfg.Hostname) && cfg.Hostname.Length<=64 &&
            !cfg.Hostname.Any(char.IsControl) && cfg.Ports is {Count:<=MaxPorts} && cfg.Routes is {Count:<=MaxRoutes} &&
            (kind==DeviceKind.Router || cfg.Routes.Count==0) &&
            cfg.Ports.All(p=>p is not null && p.LinkId!=Guid.Empty && p.AccessVlan is >=1 and <=4094 &&
                p.TaggedVlans is {Count:<=4094} && p.TaggedVlans.All(v=>v is >=1 and <=4094) && ValidAddress(p.Network)) &&
            cfg.Ports.Select(p=>p.LinkId).Distinct().Count()==cfg.Ports.Count &&
            cfg.Routes.All(r=>r is not null && r.Network is not null && r.NextHop is not null &&
                IpMath.Cidr(r.Network,out var net,out _) && IpMath.Parse(r.NextHop,out var hop) && hop.AddressFamily==net.AddressFamily);
    }
    static bool ValidAddress(Addressing? a)
    {
        static bool Optional(string? s,AddressFamily family)=>s is not null &&
            (s.Length==0||IpMath.Parse(s,out var parsed)&&parsed.AddressFamily==family);
        return a is not null && a.Prefix4 is >=0 and <=32 && a.Prefix6 is >=0 and <=128 &&
            Optional(a.IPv4,AddressFamily.InterNetwork) && Optional(a.Gateway4,AddressFamily.InterNetwork) &&
            Optional(a.IPv6,AddressFamily.InterNetworkV6) && Optional(a.Gateway6,AddressFamily.InterNetworkV6) &&
            a.Dns is not null && (a.Dns.Length==0||IpMath.Parse(a.Dns,out _));
    }
}
