using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace Eits.Core;

/// <summary>
/// The lab's own reference time. It starts at a fixed date in a new lab, is saved with the lab, and never copies the host's
/// date or time. It stands still unless a <see cref="Timer"/> is attached: the desktop can attach
/// <see cref="TimeProvider.System"/> so it runs while the lab is open, and tests attach their own.
/// </summary>
public sealed class LabClock
{
    public static readonly DateTimeOffset Epoch = new(2026, 1, 5, 9, 0, 0, TimeSpan.Zero);
    public static readonly DateTimeOffset Earliest = new(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);
    public static readonly DateTimeOffset Latest = new(2099, 12, 31, 23, 59, 59, TimeSpan.Zero);
    DateTimeOffset start = Epoch;
    TimeProvider timer = Stopped.Instance;
    long anchor;

    public static bool Valid(DateTimeOffset time) => time >= Earliest && time <= Latest;
    /// <summary>Supplies elapsed time only; its date and time of day are never read.</summary>
    public TimeProvider Timer
    {
        get => timer;
        set { ArgumentNullException.ThrowIfNull(value); Commit(); timer = value; anchor = value.GetTimestamp(); }
    }
    public DateTimeOffset Now
    {
        get
        {
            var elapsed = timer.GetElapsedTime(anchor);
            return elapsed <= TimeSpan.Zero ? start : elapsed >= Latest - start ? Latest : start + elapsed;
        }
    }
    /// <summary>The time last committed: what a lab file stores.</summary>
    internal DateTimeOffset Saved => start;
    internal void Commit() { start = Now; anchor = timer.GetTimestamp(); }
    /// <summary>Moves lab time forward, for example to run a lease down in a test. It never reads or changes the host clock.</summary>
    public void Advance(TimeSpan by)
    {
        if (by < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(by), "Lab time only moves forward.");
        var now = Now;
        start = by >= Latest - now ? Latest : now + by; anchor = timer.GetTimestamp();
    }
    sealed class Stopped : TimeProvider
    {
        public static readonly Stopped Instance = new();
        public override long GetTimestamp() => 0;
    }
    internal void Reset(DateTimeOffset time)
    {
        if (!Valid(time)) throw new InvalidDataException("Lab time must be between 2000 and 2099.");
        start = time.ToUniversalTime(); anchor = timer.GetTimestamp();
    }
}

/// <summary>Saved NTP settings on a lab router: the servers it polls and an optional local master stratum.</summary>
public sealed class NtpSettings
{
    public const int MaxServers = 4;
    public const int DefaultMasterStratum = 8;
    public List<string> Servers { get; set; } = [];
    public int? Master { get; set; }
    internal NtpSettings Clone() => new() { Servers = [.. Servers], Master = Master };
}

/// <summary>
/// Simulated device clocks and NTP (RFC 5905) on lab routers. A router starts with the lab time, not synchronized.
/// <c>clock set</c> moves its own clock. <c>ntp master</c> makes it serve its own clock at the configured stratum, and
/// <c>ntp server</c> makes it poll another router. A client synchronizes to the reachable server with the lowest stratum, one
/// stratum below it, and a router never synchronizes above stratum 15. Simplifications: synchronization is immediate, with no
/// polling interval, delay, offset filtering or authentication; time is UTC only; polls use the simulated path, so routes,
/// cables, port security and firewall rules for NTP apply, but they are evaluated without learning ARP entries.
/// </summary>
public sealed class NetworkTime(LabState lab)
{
    public const string LocalReference = "127.127.1.1";
    public const int Unsynchronized = 16;
    public static readonly DateTimeOffset EarliestSet = new(1993, 1, 1, 0, 0, 0, TimeSpan.Zero);
    public static readonly DateTimeOffset LatestSet = new(2035, 12, 31, 23, 59, 59, TimeSpan.Zero);
    public sealed record Peer(string Address, bool Selected, int Stratum, string ReferenceClock, string Note);
    public sealed record Status(bool Synchronized, int Stratum, string Reference, IReadOnlyList<Peer> Peers);
    sealed record Node(Device Device, int Stratum, string Reference, Guid Source);

    public static bool Valid(DeviceKind kind, NtpSettings? ntp) => ntp is null ||
        kind == DeviceKind.Router && ntp.Servers is { Count: <= NtpSettings.MaxServers } servers &&
        (servers.Count > 0 || ntp.Master is not null) && ntp.Master is null or (>= 1 and <= 15) &&
        servers.All(s => s is not null && ValidServer(s) == s) && servers.Distinct().Count() == servers.Count;
    /// <summary>The canonical text for a unicast IPv4 NTP server, or null.</summary>
    internal static string? ValidServer(string text) =>
        IpMath.Parse(text, out var ip) && ip.AddressFamily == AddressFamily.InterNetwork && Addressing.ValidDhcpHelper(ip.ToString())
            ? ip.ToString() : null;

    public DateTimeOffset Clock(Device device) => Clock(device, Solve());
    DateTimeOffset Clock(Device device, IReadOnlyDictionary<Guid, Node> solved)
    {
        var source = solved.TryGetValue(device.Id, out var node) && node.Stratum < Unsynchronized ? node.Source : device.Id;
        var time = lab.Clock.Now + Offset(source);
        return time < EarliestSet ? EarliestSet : time;
    }

    // A clock set by hand lasts until the router reloads or is powered off and on again.
    TimeSpan Offset(Guid id) => lab.ClockOffsets.TryGetValue(id, out var set) &&
        lab.Devices.FirstOrDefault(d => d.Id == id) is { } device && device.Boots == set.Boot ? set.Offset : TimeSpan.Zero;

    public Status Describe(Device device)
    {
        var solved = Solve(out var answers);
        var me = solved.GetValueOrDefault(device.Id);
        var peers = new List<Peer>();
        foreach (var address in device.Ntp?.Servers ?? [])
        {
            var (server, note) = answers.GetValueOrDefault((device.Id, address));
            var peer = server is null ? null : solved.GetValueOrDefault(server.Id);
            bool usable = peer is not null && peer.Stratum < 15;
            peers.Add(new(address, me is not null && me.Reference == address && me.Stratum < Unsynchronized,
                peer?.Stratum ?? Unsynchronized,
                peer is null || peer.Stratum >= Unsynchronized ? ".INIT." : peer.Reference,
                server is null ? note : peer is null ? $"{server.Name} does not run NTP." :
                peer.Stratum >= Unsynchronized ? $"{server.Name} is not synchronized." :
                usable ? "" : $"{server.Name} is at stratum 15, the highest a server can be."));
        }
        return me is null || me.Stratum >= Unsynchronized
            ? new(false, Unsynchronized, "", peers)
            : new(true, me.Stratum, me.Reference, peers);
    }

    IReadOnlyDictionary<Guid, Node> Solve() => Solve(out _);
    // Masters start at their own stratum; each round lets a client take one stratum below the best server it reaches.
    // Strata only fall, so 16 rounds settle every chain, and a loop with no master stays unsynchronized.
    IReadOnlyDictionary<Guid, Node> Solve(out Dictionary<(Guid, string), (Device? Server, string Note)> answers)
    {
        var net = new NetworkEngine(lab);
        var nodes = lab.Devices.Where(d => d.Online && d.Ntp is not null && Valid(d.Kind, d.Ntp)).ToDictionary(d => d.Id,
            d => d.Ntp!.Master is { } m ? new Node(d, m, LocalReference, d.Id) : new Node(d, Unsynchronized, "", d.Id));
        answers = [];
        foreach (var node in nodes.Values)
            foreach (var address in node.Device.Ntp!.Servers)
            {
                var reply = net.Send(node.Device, address, Traffic.Ntp);
                var server = reply.Success && reply.ResponderId is { } id ? lab.Devices.FirstOrDefault(d => d.Id == id) : null;
                answers[(node.Device.Id, address)] = server == node.Device ? (null, $"{address} is this router's own address.") :
                    server is null ? (null, reply.Message) : (server, "");
            }
        for (int round = 0; round < Unsynchronized; round++)
        {
            bool changed = false;
            foreach (var node in nodes.Values.ToArray())
                foreach (var address in node.Device.Ntp!.Servers)
                    if (answers[(node.Device.Id, address)].Server is { } server && nodes.TryGetValue(server.Id, out var peer) &&
                        peer.Stratum < 15 && peer.Stratum + 1 < nodes[node.Device.Id].Stratum)
                    {
                        nodes[node.Device.Id] = node with { Stratum = peer.Stratum + 1, Reference = address, Source = peer.Source };
                        changed = true;
                    }
            if (!changed) break;
        }
        return nodes;
    }

    /// <summary>Sets a router's own clock, as <c>clock set</c> does. An NTP-synchronized router keeps following its server.</summary>
    public string Set(Device device, DateTimeOffset time)
    {
        if (time < EarliestSet || time > LatestSet) throw new InvalidOperationException("Use a date from 1993 to 2035.");
        lab.ClockOffsets[device.Id] = (time - lab.Clock.Now, device.Boots);
        lab.Log(device.Name, $"Clock set to {Format(time)}.");
        return Describe(device).Synchronized
            ? $"Clock set. NTP keeps this router synchronized, so show clock still follows {Describe(device).Reference}."
            : "Clock set.";
    }
    /// <summary>A reload starts the router's clock from the lab time again; a power cycle does too, through <see cref="Device.Online"/>.</summary>
    internal void Restart(Device device) => lab.ClockOffsets.Remove(device.Id);

    public string ShowClock(Device device) => (Describe(device).Synchronized ? "" : "*") + Format(Clock(device));
    public string ShowStatus(Device device)
    {
        var s = Describe(device);
        return s.Synchronized ? $"Clock is synchronized, stratum {s.Stratum}, reference is {s.Reference}"
            : $"Clock is unsynchronized, stratum {Unsynchronized}, no reference clock";
    }
    public string ShowAssociations(Device device)
    {
        var s = Describe(device);
        if (s.Peers.Count == 0) return "No NTP servers are configured.";
        var lines = new List<string> { $"  {"address",-18}{"ref clock",-18}st" };
        lines.AddRange(s.Peers.Select(p => $"{(p.Selected ? '*' : ' ')}~{p.Address,-18}{p.ReferenceClock,-18}{p.Stratum}"));
        lines.Add(" * sys.peer, ~ configured");
        lines.AddRange(s.Peers.Where(p => p.Note.Length > 0).Select(p => $"EITS: {p.Address}: {p.Note}"));
        return string.Join("\n", lines);
    }

    public static string Format(DateTimeOffset time) =>
        time.UtcDateTime.ToString("HH:mm:ss.fff 'UTC' ddd MMM d yyyy", CultureInfo.InvariantCulture);

    static readonly string[] Months = CultureInfo.InvariantCulture.DateTimeFormat.MonthNames[..12];
    /// <summary>Parses <c>clock set hh:mm:ss day month year</c> or <c>hh:mm:ss month day year</c>, as IOS accepts.</summary>
    public static DateTimeOffset ParseSet(string clock, string first, string second, string year)
    {
        const string Usage = "Use clock set hh:mm:ss day month year, such as clock set 14:30:00 5 January 2026.";
        static int Month(string text) => text.Length < 3 ? 0 :
            Array.FindIndex(Months, m => m.StartsWith(text, StringComparison.OrdinalIgnoreCase)) + 1;
        static bool Number(string text, out int value) =>
            int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
        var parts = clock.Split(':');
        if (parts.Length != 3 || !Number(parts[0], out var h) || !Number(parts[1], out var m) || !Number(parts[2], out var sec) ||
            h > 23 || m > 59 || sec > 59 || !Number(year, out var y) || y is < 1993 or > 2035)
            throw new InvalidOperationException(Usage);
        var (day, month) = Number(first, out var d1) ? (d1, Month(second)) : Number(second, out var d2) ? (d2, Month(first)) : (0, 0);
        if (month == 0 || day < 1 || day > DateTime.DaysInMonth(y, month)) throw new InvalidOperationException(Usage);
        return new DateTimeOffset(y, month, day, h, m, sec, TimeSpan.Zero);
    }
}
