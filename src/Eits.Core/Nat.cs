using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace Eits.Core;

/// <summary>Which side of a router's address translation an interface is on.</summary>
public enum NatRole { Inside, Outside }
/// <summary>A static 1:1 mapping: the inside host's address <see cref="Local"/> appears outside as <see cref="Global"/>.</summary>
public sealed record NatStatic(string Local, string Global);
/// <summary>PAT / NAT overload configuration: inside sources permitted by <see cref="AccessList"/> share <see cref="OutsideInterface"/>'s IPv4 via translated ports.</summary>
public sealed record NatOverload(string AccessList, string OutsideInterface);
/// <summary>Per-exchange simulated PAT translation recorded while a TCP/UDP flow crosses a router.</summary>
public sealed record PatSession(Guid RouterId, TransportProtocol Protocol, string InsideLocal, int InsidePort, string InsideGlobal, int GlobalPort);

/// <summary>
/// Lab-only static 1:1 NAT and PAT (NAT overload) for IPv4 (RFC 2663 §4.1.1 and RFC 3022 §2.1).
/// Static 1:1 translates addresses in both directions and answers ARP for static globals in the outside subnet.
/// PAT overload translates inside TCP/UDP source IP:port to the outside interface IP with a deterministic port and
/// reverses the translation on the return path.
/// </summary>
public static class Nat
{
    public const int MaxStatics = 256;

    internal static bool ValidAddress(string? text) =>
        text is not null && IpMath.Parse(text, out var ip) && ip.AddressFamily == AddressFamily.InterNetwork &&
        ip.GetAddressBytes()[0] is > 0 and < 224 && !IPAddress.IsLoopback(ip) && !ip.Equals(IPAddress.Broadcast);
    internal static bool Valid(List<NatStatic>? statics) => statics is null ||
        statics.Count is > 0 and <= MaxStatics && statics.All(s => s is not null && ValidAddress(s.Local) && ValidAddress(s.Global) && s.Local != s.Global) &&
        statics.Select(s => s.Local).Distinct().Count() == statics.Count && statics.Select(s => s.Global).Distinct().Count() == statics.Count &&
        !statics.Any(s => statics.Any(o => o.Local == s.Global));
    internal static bool ValidRole(NatRole? role) => role is null || Enum.IsDefined(role.Value);
    internal static bool ValidOverload(NatOverload? overload) => overload is null ||
        RouterAcl.ValidName(overload.AccessList) && !string.IsNullOrWhiteSpace(overload.OutsideInterface) && overload.OutsideInterface.Length <= 32;

    /// <summary>The NAT role of a router interface (a port or VLAN subinterface), or null.</summary>
    public static NatRole? Role(NetworkEngine.Interface iface)
    {
        if (iface.Device.Kind != DeviceKind.Router || iface.Cable is null) return null;
        var port = iface.Cable.At(iface.Device.Id);
        return iface.Vlan is int vlan ? port.Subinterfaces?.FirstOrDefault(s => s.Vlan == vlan)?.Nat : port.Nat;
    }
    /// <summary>Inside-to-outside: the global address to use as the source, or null when no static entry applies.</summary>
    internal static IPAddress? Source(NetworkEngine.Interface ingress, NetworkEngine.Interface egress, IPAddress origin) =>
        Role(ingress) == NatRole.Inside && Role(egress) == NatRole.Outside &&
        ingress.Device.NatStatics?.FirstOrDefault(s => s.Local == origin.ToString()) is { } entry ? IPAddress.Parse(entry.Global) : null;
    /// <summary>Outside-to-inside: the inside local address for a destination that is a static global, or null.</summary>
    internal static IPAddress? Destination(NetworkEngine.Interface ingress, IPAddress target) =>
        Role(ingress) == NatRole.Outside &&
        ingress.Device.NatStatics?.FirstOrDefault(s => s.Global == target.ToString()) is { } entry ? IPAddress.Parse(entry.Local) : null;
    /// <summary>Whether this outside interface answers ARP for <paramref name="address"/> as a static global in its subnet.</summary>
    internal static bool AnswersArp(NetworkEngine.Interface iface, IPAddress address) =>
        Role(iface) == NatRole.Outside && address.AddressFamily == AddressFamily.InterNetwork &&
        iface.Device.NatStatics?.Any(s => s.Global == address.ToString()) == true &&
        IpMath.Parse(iface.Address.IPv4, out var own) && own.AddressFamily == AddressFamily.InterNetwork &&
        !own.Equals(address) && IpMath.Matches(address, own, iface.Address.Prefix4);

    /// <summary>Checks whether <paramref name="origin"/> is permitted by the named ACL for PAT overload.</summary>
    internal static bool OverloadMatches(Device router, string aclName, IPAddress origin)
    {
        if (origin.AddressFamily != AddressFamily.InterNetwork) return false;
        if (RouterAcl.Find(router, aclName) is not { Entries.Count: > 0 } list) return false;
        var hit = list.Entries.FirstOrDefault(e =>
            IpMath.Cidr(e.Source, out var net, out var bits) && IpMath.Matches(origin, net, bits));
        return hit?.Permit == true;
    }

    /// <summary>Deterministic translated outside port (10000–65535) for a PAT flow.</summary>
    public static int PatPort(IPAddress insideIp, int insidePort, TransportProtocol protocol)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"pat|{insideIp}|{insidePort}|{protocol}"));
        return 10000 + (((hash[0] << 8) | hash[1]) % 55536);
    }

    /// <summary>Allocates a deterministic translated outside port (10000–65535), linearly probing if another active inside flow already holds the hashed port.</summary>
    public static int AllocatePatPort(
        Guid routerId,
        IPAddress insideIp,
        int insidePort,
        TransportProtocol protocol,
        string outsideIp,
        IReadOnlyDictionary<(Guid RouterId, TransportProtocol Protocol, string GlobalIp, int GlobalPort), PatSession> active)
    {
        int start = PatPort(insideIp, insidePort, protocol);
        string inside = insideIp.ToString();
        for (int offset = 0; offset < 55536; offset++)
        {
            int candidate = 10000 + ((start - 10000 + offset) % 55536);
            if (!active.TryGetValue((routerId, protocol, outsideIp, candidate), out var existing) ||
                (existing.InsideLocal == inside && existing.InsidePort == insidePort))
                return candidate;
        }
        throw new InvalidOperationException("PAT outside port table is exhausted.");
    }
}
