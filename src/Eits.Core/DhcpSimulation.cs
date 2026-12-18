using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;

namespace Eits.Core;

public sealed record DhcpLeaseResult(string Address,bool Relayed,IReadOnlyList<string> Trace);

/// <summary>How the adapter address was recorded. DHCP only when a scope lease matches the current address. Anything else, including a missing lease, is unknown. Static addressing is not inferred.</summary>
public enum Ipv4AddressSource { Unknown, Dhcp, Static }

public sealed partial class WindowsServices
{
    const int MaxScopes=32;
    const int MaxScopeExclusions=128;
    const string InvalidExclusions="Use up to 128 non-overlapping IPv4 exclusions within the scope pool; each range must start at or before its end.";
    static bool TryNumber(string? value,out uint number)
    {
        number=0;
        if(value is null || !IpMath.Parse(value,out var ip) || ip.AddressFamily!=AddressFamily.InterNetwork)return false;
        number=BinaryPrimitives.ReadUInt32BigEndian(ip.GetAddressBytes());
        return true;
    }
    static uint Number(string ip) => TryNumber(ip,out var n)?n:
        throw new InvalidOperationException("Expected IPv4 address.");
    static string Dotted(uint ip) => $"{ip>>24}.{(ip>>16)&255}.{(ip>>8)&255}.{ip&255}";
    static uint Mask(int prefix) => uint.MaxValue << (32-prefix);
    static bool Covers(DhcpScope s,uint ip) => (Number(s.Start)&Mask(s.Prefix))==(ip&Mask(s.Prefix));
    static bool InPool(DhcpScope s,string ip) =>
        TryNumber(ip,out var n) && n>=Number(s.Start) && n<=Number(s.End);
    static bool Overlaps(DhcpScope a,DhcpScope b) =>
        (Number(a.Start)&Mask(Math.Min(a.Prefix,b.Prefix)))==(Number(b.Start)&Mask(Math.Min(a.Prefix,b.Prefix)));
    static bool Endpoint(Device d) => d.Kind is DeviceKind.Computer or DeviceKind.Printer or DeviceKind.Server;

    static bool ValidExclusions(DhcpScope scope,IReadOnlyList<DhcpExclusion> exclusions)
    {
        if(exclusions.Count>MaxScopeExclusions)return false;
        var first=Number(scope.Start);var last=Number(scope.End);
        var ranges=new List<(uint Start,uint End)>(exclusions.Count);
        foreach(var range in exclusions)
        {
            if(range is null || !TryNumber(range.Start,out var a) || !TryNumber(range.End,out var b) ||
               a<first || b>last || a>b)return false;
            ranges.Add((a,b));
        }
        ranges.Sort((a,b)=>a.Start.CompareTo(b.Start));
        for(var i=1;i<ranges.Count;i++)
            if(ranges[i].Start<=ranges[i-1].End)return false;
        return true;
    }

    static bool ValidScope(DhcpScope? s,bool allowLegacyGateway=false)
    {
        if(s is null || s.Prefix is <1 or >30 || !TryNumber(s.Start,out var a) || !TryNumber(s.End,out var b) ||
           a>b || b-a>=4096 || s.Gateway is null || s.Dns is null || s.Leases is null || s.Leases.Count>4096 ||
           s.Reservations?.Count>128)return false;
        var mask=Mask(s.Prefix);var network=a&mask;var broadcast=network|~mask;
        if((b&mask)!=network || a==network || b==broadcast)return false;
        if(s.Gateway.Length!=0 && (!TryNumber(s.Gateway,out var gateway) || (gateway&mask)!=network || (!allowLegacyGateway && (gateway==network || gateway==broadcast))) ||
           s.Dns.Length!=0 && !TryNumber(s.Dns,out _))return false;
        if(s.Leases.Any(x=>x.Key==Guid.Empty || x.Value is null || !InPool(s,x.Value)) ||
           s.Leases.Values.Distinct(StringComparer.Ordinal).Count()!=s.Leases.Count)return false;
        if(s.Exclusions is { } exclusions && !ValidExclusions(s,exclusions))return false;
        // Lease times belong to a timed scope and to clients it has leased to.
        if(!DhcpLeases.ValidMinutes(s.LeaseMinutes) || s.LeaseExpires is { } expires && (s.LeaseMinutes is null ||
           expires.Any(x=>!s.Leases.ContainsKey(x.Key) || !LabClock.Valid(x.Value))))return false;
        if(s.Reservations is not { } reservations)return true;
        return reservations.All(x=>x.Key!=Guid.Empty && x.Value is not null && InPool(s,x.Value) &&
               x.Value!=s.Gateway && x.Value!=s.Dns && !s.Leases.Any(y=>y.Key!=x.Key && y.Value==x.Value)) &&
               reservations.Values.Distinct(StringComparer.Ordinal).Count()==reservations.Count;
    }

    internal static bool ValidScopes(ServerRoles roles)
    {
        var scopes=roles.DhcpScopes.Take(MaxScopes+1).ToArray();
        return scopes.Length<=MaxScopes && scopes.All(s=>ValidScope(s,allowLegacyGateway:ReferenceEquals(s,roles.Scope))) &&
               !scopes.Where((a,i)=>scopes.Take(i).Any(b=>Overlaps(a,b))).Any();
    }

    public void SetScope(Device server,string start,string end,int prefix,string gateway,string dns) =>
        SaveScope(server,start,end,prefix,gateway,dns,null,matchExisting:true);

    public void AddScope(Device server,string start,string end,int prefix,string gateway,string dns) =>
        SaveScope(server,start,end,prefix,gateway,dns,null,matchExisting:false);

    public void EditScope(Device server,DhcpScope selected,string start,string end,int prefix,string gateway,string dns) =>
        SaveScope(server,start,end,prefix,gateway,dns,selected,matchExisting:false);

    void SaveScope(Device server,string start,string end,int prefix,string gateway,string dns,DhcpScope? selected,bool matchExisting)
    {
        Server(server); GuardDirectory(server);
        Need(lab.Devices.Contains(server),"Select a server in this lab.");
        var serverIp=Number(server.Network.IPv4);
        var scope=new DhcpScope {Start=start,End=end,Prefix=prefix,Gateway=gateway,Dns=dns};
        Need(ValidScope(scope),"Invalid DHCP scope: use one usable IPv4 subnet, a /1–/30 prefix and at most 4,096 addresses. The gateway must be a usable address in that subnet.");
        var roles=server.Server;
        bool local=Covers(scope,serverIp);
        Need(selected is null || roles.DhcpScopes.Contains(selected),"The selected DHCP scope no longer exists.");
        var current=selected ?? (matchExisting
            ? local?roles.Scope:roles.AdditionalScopes?.FirstOrDefault(s=>s.Prefix==prefix && Covers(s,Number(start)))
            : null);
        Need(!local || roles.Scope is null || roles.Scope==current,"This server already has a local scope. Select it to edit it.");
        Need(!roles.DhcpScopes.Any(s=>s!=current&&Overlaps(s,scope)),"DHCP scope overlaps another configured subnet.");
        Need(current is not null || roles.DhcpScopes.Count()<MaxScopes,"This server already has the maximum of 32 scopes.");
        if(current is not null)
        {
            // Do not silently drop exclusions while changing the pool boundaries.
            if(current.Exclusions is { Count:>0 } exclusions)
            {
                Need(ValidExclusions(scope,exclusions),"The edited pool would leave existing exclusions outside the scope. Adjust the exclusions first.");
                scope.Exclusions=[..exclusions];
            }
            scope.LeaseMinutes=current.LeaseMinutes;
            // Scope edits require client renewal, matching the existing DHCP lab.
            if(current.Reservations is { } reservations)
            {
                var kept=reservations.Where(x=>InPool(scope,x.Value)&&x.Value!=gateway&&x.Value!=dns).ToDictionary(x=>x.Key,x=>x.Value);
                if(kept.Count>0)scope.Reservations=kept;
            }
        }
        if(current is not null && roles.Scope==current)roles.Scope=null;
        if(current is not null && roles.AdditionalScopes is { } existing && existing.IndexOf(current) is var index && index>=0)
        {
            if(local)existing.RemoveAt(index);
            else existing[index]=scope;
        }
        else if(!local)(roles.AdditionalScopes??=[]).Add(scope);
        if(local)roles.Scope=scope;
        if(roles.AdditionalScopes is {Count:0})roles.AdditionalScopes=null;
        lab.Log(server.Name,$"Enabled DHCP scope {start}–{end}/{prefix}.");
    }

    /// <summary>Replace the selected scope's dynamic exclusions without removing its existing leases or reservations.</summary>
    public void SetScopeExclusions(Device server,DhcpScope scope,IReadOnlyList<DhcpExclusion> exclusions)
    {
        Server(server); GuardDirectory(server);
        Need(lab.Devices.Contains(server)&&server.Server.DhcpScopes.Contains(scope),"Select an existing DHCP scope.");
        Need(ValidExclusions(scope,exclusions),InvalidExclusions);
        scope.Exclusions=exclusions.Count==0?null:
            exclusions.OrderBy(range=>Number(range.Start))
                .Select(range=>new DhcpExclusion(Dotted(Number(range.Start)),Dotted(Number(range.End)))).ToList();
        lab.Log(server.Name,$"Set {exclusions.Count} DHCP exclusion range(s) for scope {scope.Start}–{scope.End}.");
    }

    /// <summary>Sets how long new and renewed leases from this scope last on the lab clock; null means they never expire.
    /// Existing leases keep their expiry until the client renews, as on Windows Server.</summary>
    public void SetLeaseDuration(Device server,DhcpScope scope,int? minutes)
    {
        Server(server); GuardDirectory(server);
        Need(lab.Devices.Contains(server)&&server.Server.DhcpScopes.Contains(scope),"Select an existing DHCP scope.");
        Need(DhcpLeases.ValidMinutes(minutes),$"Use a lease of {DhcpLeases.MinMinutes}–{DhcpLeases.MaxMinutes} minutes, or none for leases that never expire.");
        scope.LeaseMinutes=minutes;
        if(minutes is null)scope.LeaseExpires=null;
        lab.Log(server.Name,minutes is int m?$"DHCP scope {scope.Start}–{scope.End} leases now last {m} minute(s).":
            $"DHCP scope {scope.Start}–{scope.End} leases no longer expire.");
    }

    public void RemoveScope(Device server,string start)
    {
        Server(server); GuardDirectory(server);
        Need(lab.Devices.Contains(server),"Select a server in this lab.");
        var roles=server.Server;
        var scope=roles.DhcpScopes.SingleOrDefault(s=>s.Start==start)
            ??throw new InvalidOperationException("No DHCP scope has that first address.");
        if(roles.Scope==scope)roles.Scope=null;
        else
        {
            roles.AdditionalScopes!.Remove(scope);
            if(roles.AdditionalScopes.Count==0)roles.AdditionalScopes=null;
        }
        lab.Log(server.Name,$"Removed DHCP scope {scope.Start}–{scope.End}/{scope.Prefix}.");
    }

    public void ReserveAddress(Device server,Device client,string address)
    {
        Server(server); GuardDirectory(server);
        Need(lab.Devices.Contains(server)&&lab.Devices.Contains(client)&&Endpoint(client)&&server!=client,
             "Select a different endpoint in this lab.");
        var scope=server.Server.DhcpScopes.SingleOrDefault(s=>InPool(s,address))
            ??throw new InvalidOperationException("Reservation is not in a configured DHCP pool.");
        Need(address!=scope.Gateway&&address!=scope.Dns&&address!=server.Network.IPv4&&
            !(scope.Reservations?.Any(x=>x.Key!=client.Id&&x.Value==address)??false)&&
            !scope.Leases.Any(x=>x.Key!=client.Id&&x.Value==address),"Address is already allocated or reserved.");
        Need(scope.Reservations is null || scope.Reservations.ContainsKey(client.Id) || scope.Reservations.Count<128,
            "This scope already has the maximum of 128 reservations.");
        (scope.Reservations??=[])[client.Id]=address;
        lab.Log(server.Name,$"Reserved {address} for lab client {client.Name}.");
    }

    public string Renew(Device client)=>AcquireLease(client).Address;

    /// <summary>DHCP only when a scope lease still holds this device's current IPv4. A missing lease is not evidence of a static address, including after the DHCP server is removed and the client keeps the address. Static is not inferred.</summary>
    public static Ipv4AddressSource Ipv4Source(LabState lab, Device device)
    {
        var address=device.Network.IPv4;
        if(address.Length==0)return Ipv4AddressSource.Unknown;
        foreach(var scope in lab.Devices.Where(d=>d.Kind==DeviceKind.Server).SelectMany(d=>d.Server.DhcpScopes))
            if(scope.Leases.TryGetValue(device.Id,out var leased)&&leased==address)return Ipv4AddressSource.Dhcp;
        return Ipv4AddressSource.Unknown;
    }

    public DhcpLeaseResult AcquireLease(Device client)
    {
        Need(Endpoint(client)&&client.Online&&lab.Devices.Contains(client),"Select an online endpoint.");
        var node=net.Interfaces(client).Single();
        var neighbors=net.Neighbors(node).ToArray();
        var trace=new List<string> {$"{client.Name}: DHCPDISCOVER broadcast on the local segment."};
        var options=new List<(Device Server,DhcpScope Scope,bool Relayed,IReadOnlyList<NetworkEngine.FrameStep> Path)>();
        var errors=new List<string>();
        var snooping=new DhcpSnooping(lab);
        // A snooping switch drops a server's offer that enters it on an untrusted port, so that server never offers.
        // The reply's own path is used: an EtherChannel picks its member from the sender's MAC, not the client's.
        // A reply that cannot reach the client at all is no offer either, so nothing is leased or learned.
        bool Snooped(NetworkEngine.Interface sender)
        {
            var reply=net.Neighbors(sender).FirstOrDefault(n=>n.Interface.Device==client&&n.Interface.Cable==node.Cable);
            if(reply is null)
            {
                var lost=$"{sender.Device.Name}: the DHCP reply cannot reach {client.Name} on the local segment.";
                trace.Add(lost);errors.Add(lost);
                return true;
            }
            if(snooping.DropOnReply(sender.Device,reply.Path) is not { } dropped)return false;
            trace.Add(dropped);errors.Add(dropped);
            return true;
        }
        void Offer(Device srv,NetworkEngine.Interface anchor,IReadOnlyList<NetworkEngine.FrameStep> path)
        {
            if(!TryNumber(anchor.Address.IPv4,out var anchorIp))
            {
                errors.Add($"{anchor.Device.Name}: DHCP interface has no usable IPv4 address.");
                return;
            }
            // Only a relay can reach a server without scopes (local offers come only from servers with scopes). Say that the
            // destination answered but runs no DHCP service, rather than that a scope is missing for this subnet.
            if(!srv.Server.DhcpScopes.Any())
            {
                errors.Add($"{srv.Name} ({srv.Network.IPv4}) answered the relay, but it runs no DHCP service: it has no DHCP scopes.");
                return;
            }
            if(!ValidScopes(srv.Server))
            {
                errors.Add($"{srv.Name}: invalid DHCP scope configuration.");
                return;
            }
            var scope=srv.Server.DhcpScopes.SingleOrDefault(s=>Covers(s,anchorIp));
            if(scope is null)
            {
                errors.Add($"{srv.Name}: no matching DHCP scope for {anchor.Address.IPv4}.");
                return;
            }
            if(!options.Any(x=>x.Server==srv&&x.Scope==scope))options.Add((srv,scope,anchor.Device!=srv,path));
        }
        foreach(var h in neighbors.Where(n=>n.Interface.Device.Kind==DeviceKind.Server&&n.Interface.Device.Server.DhcpScopes.Any()))
            if(!Snooped(h.Interface))Offer(h.Interface.Device,h.Interface,h.Path);

        foreach(var h in neighbors.Where(n=>n.Interface.Device.Kind==DeviceKind.Router&&n.Interface.Address.DhcpHelper is not null))
        {
            var relay=h.Interface;
            var helper=relay.Address.DhcpHelper!;
            var name=$"{relay.Device.Name} {net.AdapterName(relay)}";
            trace.AddRange(h.Path.Select(p=>p.Label));
            if(!Addressing.ValidDhcpHelper(helper))
            {
                errors.Add($"{name}: invalid IPv4 DHCP helper.");
                continue;
            }
            trace.Add($"{name}: relay forwards to {helper} (giaddr {relay.Address.IPv4}).");
            var route=net.DhcpRelay(relay,IPAddress.Parse(helper));
            trace.AddRange(route.Trace);
            if(route.Server is not { } server)errors.Add($"{name} to {helper}: {route.Error}");
            else if(!Snooped(relay))Offer(server,relay,h.Path);
        }
        Need(options.Count!=0,errors.Count==0?"No DHCP offer on this VLAN. Configure a local scope or a helper on the client-facing router interface.":
            "No DHCP offer: "+string.Join(" ",errors.Take(4)));
        Need(options.Count==1,"Multiple DHCP offers on this segment; remove the duplicate DHCP server or helper.");
        var (srv,scope,relayed,offerPath)=options[0];
        var now=lab.Clock.Now;
        // An expired lease no longer holds its address, so the server may offer it to another client.
        bool Lapsed(Guid holder)=>scope.LeaseExpires?.TryGetValue(holder,out var expires)==true&&now>=expires;
        var taken=neighbors.Select(h=>h.Interface.Address.IPv4).Concat(
            scope.Leases.Where(x=>x.Key!=client.Id&&!Lapsed(x.Key)).Select(x=>x.Value)).Concat(
            scope.Reservations?.Where(x=>x.Key!=client.Id).Select(x=>x.Value)??Enumerable.Empty<string>())
            .Append(scope.Gateway).Append(scope.Dns).Append(srv.Network.IPv4).ToHashSet(StringComparer.Ordinal);
        string? free=scope.Reservations?.GetValueOrDefault(client.Id);
        if(free is not null)
            Need(!taken.Contains(free)&&InPool(scope,free),"Reserved DHCP address is unavailable on this segment.");
        else
        {
            var excluded=scope.Exclusions?.Select(r=>(First:Number(r.Start),Last:Number(r.End))).ToArray()??[];
            bool DynamicAvailable(uint ip)=>!excluded.Any(r=>ip>=r.First&&ip<=r.Last)&&!taken.Contains(Dotted(ip));
            free=scope.Leases.GetValueOrDefault(client.Id);
            if(free is null || !TryNumber(free,out var leased) || !InPool(scope,free) || !DynamicAvailable(leased))
            {
                var first=Number(scope.Start);var last=Number(scope.End);
                free=Enumerable.Range(0,(int)(last-first)+1).Select(i=>first+(uint)i)
                    .Where(DynamicAvailable).Select(Dotted).FirstOrDefault();
            }
        }
        Need(free is not null,$"{srv.Name}: DHCP pool {scope.Start}–{scope.End} is exhausted.");
        foreach(var stale in scope.Leases.Where(x=>x.Key!=client.Id&&x.Value==free).Select(x=>x.Key).ToArray())
        {
            scope.Leases.Remove(stale);scope.LeaseExpires?.Remove(stale);
            var holder=lab.Devices.FirstOrDefault(d=>d.Id==stale)?.Name??"a removed client";
            trace.Add($"{srv.Name}: the lease on {free} for {holder} had expired; reassigning it.");
            lab.Log(srv.Name,$"DHCP reassigned expired lease {free} from {holder} to {client.Name}.");
        }
        scope.Leases[client.Id]=free!;
        if(scope.LeaseMinutes is int minutes)
        {
            var expires=TimeSpan.FromMinutes(minutes) >= LabClock.Latest-now ? LabClock.Latest : now.AddMinutes(minutes);
            (scope.LeaseExpires??=[])[client.Id]=expires;
            client.DhcpLease=new(free!,srv.Id,scope.Start,now,expires);
        }
        else
        {
            scope.LeaseExpires?.Remove(client.Id);
            client.DhcpLease=null;
        }
        if(scope.LeaseExpires is {Count:0})scope.LeaseExpires=null;
        client.Network.IPv4=free!;client.Network.Prefix4=scope.Prefix;
        client.Network.Gateway4=scope.Gateway;client.Network.Dns=scope.Dns;
        snooping.Learn(offerPath,node,free!);
        trace.Add($"{srv.Name}: offer → request → ACK {free}/{scope.Prefix} from scope {scope.Start}–{scope.End}.");
        lab.Log(client.Name,$"DHCP discover → offer → request → ACK: {free}/{scope.Prefix} from {srv.Name}.");
        return new(free!,relayed,trace);
    }
}
