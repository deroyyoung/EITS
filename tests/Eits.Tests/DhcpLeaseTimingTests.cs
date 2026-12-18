using Eits.Core;

// DHCP lease lifetimes on the lab clock (#220): expiry stays with the client, survives reissue and save/reopen,
// and leaves statically configured and untimed (legacy) addresses alone.
static class DhcpLeaseTimingTests
{
    static void Check(bool pass, string message)
    {
        if (!pass) throw new Exception(message);
    }

    static void Rejects(string json, string why)
    {
        try { Persistence.Decode(json); }
        catch (InvalidDataException) { return; }
        throw new Exception($"Accepted {why}.");
    }

    // PC01 and PC02 on SW01 with SRV01 serving its own subnet.
    static (LabState Lab, Device First, Device Second, Device Server, Link FirstCable, Device Switch) Direct(int? minutes)
    {
        var lab = new LabState();
        var sw = lab.Add(DeviceKind.Switch, 100, 100);
        var first = lab.Add(DeviceKind.Computer, 0, 0);
        var second = lab.Add(DeviceKind.Computer, 0, 200);
        var server = lab.Add(DeviceKind.Server, 200, 100);
        server.Network.IPv4 = "10.20.0.10"; server.Network.Prefix4 = 24;
        var firstCable = lab.Connect(first, sw); lab.Connect(second, sw); lab.Connect(server, sw);
        var svc = new WindowsServices(lab);
        svc.SetScope(server, "10.20.0.100", "10.20.0.110", 24, "10.20.0.1", "");
        if (minutes is not null) svc.SetLeaseDuration(server, server.Server.Scope!, minutes);
        return (lab, first, second, server, firstCable, sw);
    }

    // PC01 and PC02 on SW01 behind R01, which relays to SRV01 on another subnet.
    static (LabState Lab, Device First, Device Second, Device Server, Link FirstCable, Device Router) Relayed()
    {
        var lab = new LabState();
        var sw = lab.Add(DeviceKind.Switch, 100, 100);
        var first = lab.Add(DeviceKind.Computer, 0, 0);
        var second = lab.Add(DeviceKind.Computer, 0, 200);
        var router = lab.Add(DeviceKind.Router, 200, 100);
        var server = lab.Add(DeviceKind.Server, 300, 100);
        var firstCable = lab.Connect(first, sw); lab.Connect(second, sw);
        lab.Connect(sw, router).At(router.Id).Network = new() { IPv4 = "10.21.10.1", DhcpHelper = "10.21.30.10" };
        lab.Connect(router, server).At(router.Id).Network.IPv4 = "10.21.30.1";
        server.Network.IPv4 = "10.21.30.10"; server.Network.Gateway4 = "10.21.30.1";
        var svc = new WindowsServices(lab);
        svc.SetScope(server, "10.21.10.100", "10.21.10.110", 24, "10.21.10.1", "");
        svc.SetLeaseDuration(server, server.Server.DhcpScopes.Single(), 60);
        return (lab, first, second, server, firstCable, router);
    }

    static string Renew(LabState lab, Device client) => new LabShell(lab).Run(client, "ipconfig /renew");

    public static void LeaseLifecycle()
    {
        var (lab, pc, _, server, _, _) = Direct(60);
        var net = new NetworkEngine(lab);
        Check(Renew(lab, pc).StartsWith("DHCP lease: 10.20.0.100", StringComparison.Ordinal), "First lease failed.");
        var obtained = lab.Clock.Now;
        Check(pc.DhcpLease is { Address: "10.20.0.100" } lease && lease.Server == server.Id && lease.Expires == obtained.AddMinutes(60),
            "The client did not remember its timed lease.");
        Check(server.Server.Scope!.LeaseExpires![pc.Id] == obtained.AddMinutes(60), "The server did not record the lease expiry.");
        DhcpLeaseState State() => DhcpLeases.Status(lab, pc)!.State;
        Check(State() == DhcpLeaseState.Bound && net.Send(pc, "10.20.0.10").Success, "A fresh lease should be usable.");
        lab.Clock.Advance(TimeSpan.FromMinutes(30));
        Check(State() == DhcpLeaseState.Renewing, "T1 is half the lease.");
        lab.Clock.Advance(TimeSpan.FromMinutes(22.5));
        Check(State() == DhcpLeaseState.Rebinding, "T2 is seven eighths of the lease.");
        lab.Clock.Advance(TimeSpan.FromMinutes(7.5) - TimeSpan.FromTicks(1));
        Check(State() == DhcpLeaseState.Rebinding && net.Send(pc, "10.20.0.10").Success, "The lease must still work just before expiry.");
        lab.Clock.Advance(TimeSpan.FromTicks(1));
        Check(State() == DhcpLeaseState.Expired, "Expiry is inclusive.");
        var before = Persistence.Encode(lab);
        var failed = net.Send(pc, "10.20.0.10");
        Check(!failed.Success && failed.Message.Contains("DHCP lease on 10.20.0.100 from SRV01 expired", StringComparison.Ordinal) &&
            failed.Message.Contains("ipconfig /renew", StringComparison.Ordinal), failed.Message);
        Check(new LabShell(lab).Run(pc, "ipconfig /all").Contains("Expired: 10.20.0.100 is no longer usable", StringComparison.Ordinal),
            "ipconfig /all did not explain the expired lease.");
        Check(pc.Network.IPv4 == "10.20.0.100" && Persistence.Encode(lab) == before,
            "Reading or using an expired lease must not change the lab.");
        // Renewing after expiry with no competitor gets the same address back.
        Check(Renew(lab, pc).StartsWith("DHCP lease: 10.20.0.100", StringComparison.Ordinal) && State() == DhcpLeaseState.Bound &&
            net.Send(pc, "10.20.0.10").Success, "Renewal after expiry should restore the same free address.");
        Check(pc.DhcpLease!.Expires == lab.Clock.Now.AddMinutes(60), "Renewal must start a new lease period.");
        // A new duration applies at the next renewal; existing leases keep their expiry.
        var expires = pc.DhcpLease.Expires;
        new WindowsServices(lab).SetLeaseDuration(server, server.Server.Scope!, 5);
        Check(pc.DhcpLease.Expires == expires, "Changing the duration rewrote an existing lease.");
        Renew(lab, pc);
        Check(pc.DhcpLease.Expires == lab.Clock.Now.AddMinutes(5), "The new duration did not apply at renewal.");
        var shell = new LabShell(lab);
        Check(shell.Run(server, "get-dhcpserverv4scope").EndsWith("; lease 5 min", StringComparison.Ordinal), "The scope did not show its lease length.");
        foreach (var bad in new int?[] { 0, 1, 10_081 })
            try { new WindowsServices(lab).SetLeaseDuration(server, server.Server.Scope!, bad); throw new Exception($"Accepted {bad} minutes."); }
            catch (InvalidOperationException) { }
        try { lab.Clock.Advance(TimeSpan.FromMinutes(-1)); throw new Exception("Lab time moved backward."); }
        catch (ArgumentOutOfRangeException) { }
    }

    // The case Dot asked for: unplug the expired PC, give its address away, reconnect it.
    static void ReissueWhileUnplugged(LabState lab, Device stale, Device other, Link staleCable, Device peer, string peerIp, string leased, string next)
    {
        var net = new NetworkEngine(lab);
        Check(Renew(lab, stale).StartsWith($"DHCP lease: {leased}", StringComparison.Ordinal), "The first client did not get a lease.");
        // Warm both ARP caches with an ordinary ping each way.
        Check(new LabShell(lab).Run(stale, $"ping {peerIp}").StartsWith("PASS", StringComparison.Ordinal) &&
              new LabShell(lab).Run(peer, $"ping {leased}").StartsWith("PASS", StringComparison.Ordinal), "The fresh lease should reach its peer.");
        lab.Clock.Advance(TimeSpan.FromMinutes(61));
        staleCable.Enabled = false;
        Check(Renew(lab, other).StartsWith($"DHCP lease: {leased}", StringComparison.Ordinal), "The expired address was not reissued.");
        Check(lab.Events.Any(e => e.Message.Contains($"reassigned expired lease {leased} from {stale.Name}", StringComparison.Ordinal)),
            "Reissuing the expired lease was not logged.");
        staleCable.Enabled = true;
        // The server's table now names the new client; the reconnected PC still knows its own lease ran out.
        Check(stale.Network.IPv4 == leased && DhcpLeases.Expired(lab, stale), "The reconnected client looked valid again.");
        var outbound = net.Send(stale, peerIp);
        Check(!outbound.Success && outbound.Message.Contains("expired", StringComparison.Ordinal), "An expired client could still send: " + outbound.Message);
        var inbound = net.Send(peer, leased, learnArp: true);
        Check(inbound.Success && inbound.ResponderId == other.Id, "Traffic to the reissued address must reach only its new holder.");
        Check(!new LabShell(lab).Run(peer, $"ping {leased}").Contains("duplicate", StringComparison.OrdinalIgnoreCase), "The expired client still answered ARP.");
        // It stays unusable after save/reopen, and the file round-trips exactly.
        var saved = Persistence.Encode(lab);
        Check(saved.Contains("\"LabTime\"", StringComparison.Ordinal) && saved.Contains("\"DhcpLease\"", StringComparison.Ordinal), "Lease state was not saved.");
        var reopened = Persistence.Decode(saved);
        Check(Persistence.Encode(reopened) == saved, "Save/reopen changed the lab.");
        var again = reopened.Get(stale.Id);
        Check(!new NetworkEngine(reopened).Send(again, peerIp).Success && DhcpLeases.Expired(reopened, again), "Reopening revived the expired lease.");
        // Renewing is the fix: it gets the next free address and works again.
        Check(Renew(lab, stale).StartsWith($"DHCP lease: {next}", StringComparison.Ordinal) && net.Send(stale, peerIp).Success &&
            net.Send(peer, next).ResponderId == stale.Id, "Renewal did not restore the expired client.");
    }

    public static void ExpiredClientCannotReturnDirect()
    {
        var (lab, first, second, server, cable, _) = Direct(60);
        ReissueWhileUnplugged(lab, first, second, cable, server, "10.20.0.10", "10.20.0.100", "10.20.0.101");
    }

    public static void ExpiredClientCannotReturnRelayed()
    {
        var (lab, first, second, server, cable, router) = Relayed();
        ReissueWhileUnplugged(lab, first, second, cable, router, "10.21.10.1", "10.21.10.100", "10.21.10.101");
        Check(new NetworkEngine(lab).Send(first, "10.21.30.10").Success, "The renewed relayed client should reach the server.");
    }

    public static void StaticAndLegacyUnaffected()
    {
        // An untimed scope saves exactly as before and never expires.
        var (legacy, pc, _, _, _, _) = Direct(null);
        Renew(legacy, pc);
        var file = Persistence.Encode(legacy);
        Check(pc.DhcpLease is null && !file.Contains("LeaseMinutes") && !file.Contains("LeaseExpires") && !file.Contains("DhcpLease") &&
            !file.Contains("\"LabTime\""), "An untimed scope wrote lease timing.");
        legacy.Clock.Advance(TimeSpan.FromDays(3650));
        Check(new NetworkEngine(legacy).Send(pc, "10.20.0.10").Success && DhcpLeases.Status(legacy, pc) is null, "An untimed lease expired.");

        // A static address replacing an expired lease is unaffected, and so is IPv6 on an expired client.
        var (lab, first, second, server, _, _) = Direct(60);
        Renew(lab, first); Renew(lab, second);
        first.Network.IPv6 = "fd20::100"; server.Network.IPv6 = "fd20::10";
        lab.Clock.Advance(TimeSpan.FromMinutes(60));
        var net = new NetworkEngine(lab);
        Check(!net.Send(first, "10.20.0.10").Success && net.Send(first, "fd20::10").Success, "Expiry should affect IPv4 only.");
        second.Network.IPv4 = "10.20.0.50";
        Check(net.Send(second, "10.20.0.10").Success && DhcpLeases.Status(lab, second) is null && !DhcpLeases.Expired(lab, second),
            "A static address was treated as an expired lease.");
        // Removing the scope does not revive an expired client.
        new WindowsServices(lab).RemoveScope(server, "10.20.0.100");
        Check(!net.Send(first, "10.20.0.10").Success, "Removing the scope revived the expired client.");
    }

    public static void SnoopingDropsExpiredBinding()
    {
        var (lab, pc, _, server, _, sw) = Direct(60);
        sw.DhcpSnooping = true; sw.SnoopingVlans = [1];
        lab.Links.Single(l => l.Has(sw.Id) && l.Has(server.Id)).At(sw.Id).SnoopingTrust = true;
        Renew(lab, pc);
        var snooping = new DhcpSnooping(lab);
        Check(snooping.Bindings(sw).Any(b => b.Address == "10.20.0.100"), "Snooping did not learn the lease.");
        lab.Clock.Advance(TimeSpan.FromMinutes(59));
        Check(snooping.Bindings(sw).Any(b => b.Address == "10.20.0.100"), "Snooping dropped a live lease.");
        lab.Clock.Advance(TimeSpan.FromMinutes(1));
        Check(!snooping.Bindings(sw).Any(b => b.Address == "10.20.0.100"), "Snooping kept an expired lease.");
        Renew(lab, pc);
        Check(snooping.Bindings(sw).Any(b => b.Address == "10.20.0.100"), "Renewal did not relearn the binding.");
    }

    public static void TamperedTimingRejected()
    {
        var (lab, pc, _, server, _, _) = Direct(60);
        Renew(lab, pc);
        lab.Clock.Advance(TimeSpan.FromMinutes(10));
        var good = Persistence.Encode(lab);
        Persistence.Decode(good);
        var lease = pc.DhcpLease!;
        string With(Action change, Action undo) { change(); try { return Persistence.Encode(lab); } finally { undo(); } }
        Rejects(With(() => pc.DhcpLease = lease with { Obtained = lab.Clock.Now.AddMinutes(1), Expires = lab.Clock.Now.AddMinutes(61) }, () => pc.DhcpLease = lease)
            .Replace($"\"LabTime\": \"{lab.LabTime:O}\"", $"\"LabTime\": \"{lab.LabTime.AddMinutes(-10):O}\""), "a lease obtained after the lab time");
        Rejects(With(() => pc.DhcpLease = lease with { Expires = lease.Obtained.AddMinutes(-1) }, () => pc.DhcpLease = lease), "a lease that ends before it starts");
        Rejects(With(() => pc.DhcpLease = lease with { Expires = lease.Obtained.AddMinutes(DhcpLeases.MaxMinutes + 1) }, () => pc.DhcpLease = lease), "an over-long lease");
        Rejects(With(() => pc.DhcpLease = lease with { Address = "fd20::1" }, () => pc.DhcpLease = lease), "an IPv6 lease address");
        Rejects(With(() => server.DhcpLease = lease, () => server.DhcpLease = null).Replace("\"Kind\": \"Server\"", "\"Kind\": \"Router\""), "a lease on a router");
        var scope = server.Server.Scope!;
        Rejects(With(() => scope.LeaseMinutes = 1, () => scope.LeaseMinutes = 60), "a one-minute scope");
        Rejects(With(() => scope.LeaseExpires![Guid.NewGuid()] = lease.Expires, () => scope.LeaseExpires = new() { [pc.Id] = lease.Expires }), "an expiry with no lease");
        Rejects(With(() => scope.LeaseMinutes = null, () => scope.LeaseMinutes = 60), "lease expiries on an untimed scope");
        Check(Persistence.Encode(lab) == good, "The tamper checks changed the lab.");
    }
}
