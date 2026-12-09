using System.Security.Cryptography;

namespace Eits.Core;

public record ArpRow(string Adapter,string AdapterIPv4,string Address,string PhysicalAddress);

public static class AdapterMac
{
    public static string Of(NetworkEngine.Interface iface)
    {
        if(iface.Vrid is int group)return Vrrp.VirtualMac(group);
        Span<byte> identity=stackalloc byte[32];
        iface.Device.Id.TryWriteBytes(identity[..16]);
        // Endpoints keep their factory MAC when recabled. Routed ports use the
        // cable-backed port identity; all logical VLANs share its physical MAC.
        var port=iface.Device.IsGateway?iface.Cable?.Id??Guid.Empty:Guid.Empty;
        port.TryWriteBytes(identity[16..]);
        Span<byte> hash=stackalloc byte[32];
        SHA256.HashData(identity,hash);
        hash[0]=(byte)((hash[0]&0xfc)|0x02);
        var hex=Convert.ToHexString(hash[..6]);
        return string.Join("-",Enumerable.Range(0,6).Select(i=>hex.Substring(i*2,2)));
    }
}

internal sealed class ArpCache
{
    internal record struct AdapterId(Guid Device,Guid? Cable,int? Vlan);
    internal record Entry(AdapterId Peer,string LocalAddress,string Mac);
    const int Limit=8192;
    readonly Dictionary<(AdapterId Adapter,string Address),Entry> cache=[];
    // A VRRP virtual router has one identity whichever router is master, so hosts' entries stay valid across a failover.
    internal static AdapterId Identity(NetworkEngine.Interface iface) => iface.Vrid is int group ?
        new(Vrrp.VirtualId(group,iface.Address.IPv4),null,null) : new(iface.Device.Id,iface.Cable?.Id,iface.Vlan);

    internal void Learn(NetworkEngine.Interface local,string ipv4,NetworkEngine.Interface neighbor)
    {
        var key=(Identity(local),ipv4);
        if(cache.Count>=Limit&&!cache.ContainsKey(key))cache.Remove(cache.Keys.First());
        cache[key]=new(Identity(neighbor),local.Address.IPv4,AdapterMac.Of(neighbor));
    }
    // Simulated reboot drops this device's learned rows, not its peers' caches.
    internal void ClearDevice(Guid device)
    {
        foreach(var key in cache.Keys.Where(k=>k.Adapter.Device==device).ToArray())cache.Remove(key);
    }
    internal void Forget(NetworkEngine.Interface iface,string ipv4)=>cache.Remove((Identity(iface),ipv4));
    internal IEnumerable<(string Address,Entry Entry)> Entries(NetworkEngine.Interface iface)
    {
        var adapter=Identity(iface);
        return cache.Where(kv=>kv.Key.Adapter==adapter).Select(kv=>(kv.Key.Address,kv.Value));
    }
}
