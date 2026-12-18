using System.Net.Sockets;

namespace Eits.Core;

/// <summary>
/// The DHCP assignment a client remembers for a timed scope: which address it was given, by whom and until when. It is kept
/// on the client, not only in the server's lease table, so a lease that expired stays expired even after the server hands the
/// address to someone else, the scope is removed, or the lab is saved and reopened.
/// </summary>
public sealed record DhcpClientLease(string Address, Guid Server, string Scope, DateTimeOffset Obtained, DateTimeOffset Expires);

public enum DhcpLeaseState { Bound, Renewing, Rebinding, Expired }

/// <param name="Renew">T1, half the lease: when a real client would first try to renew with its server.</param>
/// <param name="Rebind">T2, seven eighths of the lease: when a real client would ask any server.</param>
public sealed record DhcpLeaseStatus(string Address, string Server, DhcpLeaseState State,
    DateTimeOffset Obtained, DateTimeOffset Renew, DateTimeOffset Rebind, DateTimeOffset Expires);

/// <summary>
/// Lease lifetimes on the lab clock (<see cref="LabState.Clock"/>), never the host clock. A lease applies only while the
/// adapter still holds exactly the leased IPv4 address, so a statically configured address is unaffected. Everything here
/// only reads the lab: expiry is worked out when asked, and renewal stays manual (<c>ipconfig /renew</c>).
/// </summary>
public static class DhcpLeases
{
    public const int MinMinutes = 2;
    public const int MaxMinutes = 10_080;
    public static bool ValidMinutes(int? minutes) => minutes is null or (>= MinMinutes and <= MaxMinutes);

    /// <summary>The timed lease that governs this device's current IPv4 address, if any.</summary>
    public static DhcpClientLease? Current(Device device) =>
        device.DhcpLease is { } lease && device.Network.IPv4.Length != 0 &&
        string.Equals(lease.Address, device.Network.IPv4, StringComparison.Ordinal) ? lease : null;

    /// <summary>True when the device's current IPv4 address came from a timed lease that has run out (expiry is inclusive).</summary>
    public static bool Expired(LabState lab, Device device) =>
        Current(device) is { } lease && lab.Clock.Now >= lease.Expires;

    public static DhcpLeaseStatus? Status(LabState lab, Device device)
    {
        if (Current(device) is not { } lease) return null;
        var length = lease.Expires - lease.Obtained;
        var renew = lease.Obtained + length / 2;
        var rebind = lease.Obtained + length * 7 / 8;
        var now = lab.Clock.Now;
        var state = now >= lease.Expires ? DhcpLeaseState.Expired : now >= rebind ? DhcpLeaseState.Rebinding :
            now >= renew ? DhcpLeaseState.Renewing : DhcpLeaseState.Bound;
        return new(lease.Address, ServerName(lab, lease), state, lease.Obtained, renew, rebind, lease.Expires);
    }

    internal static string ExpiredMessage(LabState lab, Device device) =>
        Current(device) is { } lease
            ? $"{device.Name} has no usable IPv4 address: its DHCP lease on {lease.Address} from {ServerName(lab, lease)} expired at {NetworkTime.Format(lease.Expires)}. Run ipconfig /renew."
            : $"{device.Name} has no usable IPv4 address or route.";

    static string ServerName(LabState lab, DhcpClientLease lease) =>
        lab.Devices.FirstOrDefault(d => d.Id == lease.Server)?.Name ?? "a DHCP server no longer in the lab";

    internal static bool Valid(DhcpClientLease? lease, DateTimeOffset labTime) => lease is null ||
        lease.Address is not null && IpMath.Parse(lease.Address, out var ip) && ip.AddressFamily == AddressFamily.InterNetwork &&
        lease.Scope is not null && IpMath.Parse(lease.Scope, out var scope) && scope.AddressFamily == AddressFamily.InterNetwork &&
        lease.Server != Guid.Empty && LabClock.Valid(lease.Obtained) && LabClock.Valid(lease.Expires) &&
        lease.Obtained <= lease.Expires && lease.Expires - lease.Obtained <= TimeSpan.FromMinutes(MaxMinutes) &&
        lease.Obtained <= labTime;
}
