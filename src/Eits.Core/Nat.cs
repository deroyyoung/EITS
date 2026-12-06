using System.Net;
using System.Net.Sockets;

namespace Eits.Core;

/// <summary>Which side of a router's address translation an interface is on.</summary>
public enum NatRole { Inside, Outside }
/// <summary>A static 1:1 mapping: the inside host's address <see cref="Local"/> appears outside as <see cref="Global"/>.</summary>
public sealed record NatStatic(string Local, string Global);

/// <summary>
/// Lab-only static 1:1 NAT for IPv4 (Basic NAT, RFC 2663 §4.1.1 and RFC 3022 §2.1). A packet that enters an inside
/// interface and leaves an outside interface has its source address translated from Local to Global after routing; a
/// packet that enters an outside interface addressed to Global has its destination translated to Local before routing,
/// so replies and outside-initiated traffic reach the inside host. The router also answers ARP for a Global address
/// that lies in an outside interface's subnet, as IOS does for static entries. Mappings are configuration, so there is
/// no translation table to age, no port translation (PAT), and nothing changes when a check or grader sends traffic.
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
}
