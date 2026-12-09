using System.Globalization;
using System.Net;

namespace Eits.Core;

/// <summary>Saved Syslog settings on a lab router: collector addresses and the trap severity level.</summary>
public sealed class SyslogSettings
{
    public const int MaxHosts = 4;
    public const int DefaultTrap = 6;
    public List<string> Hosts { get; set; } = [];
    /// <summary>Highest severity number sent to collectors (0 emergencies to 7 debugging); null means informational (6).</summary>
    public int? Trap { get; set; }
    internal SyslogSettings Clone() => new() { Hosts = [.. Hosts], Trap = Trap };
}

/// <summary>A message a lab Syslog collector received. <see cref="Time"/> is the sending router's clock.</summary>
public sealed record SyslogMessage(DateTimeOffset Time, bool Synchronized, Guid Collector, string Host, string Address,
    int Severity, string Facility, string Mnemonic, string Text)
{
    public override string ToString() => $"{Syslog.Stamp(Time, Synchronized)}  {Host} ({Address})  {Syslog.Body(this)}";
}

/// <summary>
/// Router Syslog (RFC 5424 severities, IOS message format). Routers keep a local buffer of their messages and send those
/// at or below the trap level to each <c>logging host</c> as a one-way UDP datagram: only the forward path has to work,
/// and routes, cables, port security and firewall rules for <c>Syslog</c> apply. Any online lab server is a collector.
/// Messages are stamped with the router's own clock, so a router that NTP has not synchronized sends times marked with
/// <c>*</c>. Simplifications: messages come from console configuration, interface shutdown and no shutdown, clock set and
/// reload only, not from cable or power changes made on the canvas; no facility, source-interface, rate limit or TCP/TLS
/// transport; nothing is retransmitted.
/// </summary>
public sealed class Syslog(LabState lab)
{
    /// <summary>Messages kept across all collectors in a lab, oldest dropped first, to bound the lab file size.</summary>
    public const int MaxCollected = 300;
    public const int BufferLines = 50;
    static readonly string[] Levels = ["emergencies", "alerts", "critical", "errors", "warnings", "notifications", "informational", "debugging"];
    public static string LevelName(int severity) => Levels[severity];

    internal sealed class Runtime(int boot)
    {
        public int Boot { get; } = boot;
        public List<string> Buffer { get; } = [];
        public Dictionary<string, (int Logged, int Dropped, string LastError)> Hosts { get; } = [];
    }

    public static bool Valid(DeviceKind kind, SyslogSettings? settings) => settings is null ||
        kind == DeviceKind.Router && settings.Hosts is { Count: <= SyslogSettings.MaxHosts } hosts &&
        (hosts.Count > 0 || settings.Trap is not null) && settings.Trap is null or (>= 0 and <= 7) &&
        hosts.All(h => h is not null && NetworkTime.ValidServer(h) == h) && hosts.Distinct().Count() == hosts.Count;

    internal static bool ValidMessages(LabState lab) => lab.Syslog is null || lab.Syslog.Count <= MaxCollected &&
        lab.Syslog.All(m => m is not null && m.Severity is >= 0 and <= 7 && m.Time >= NetworkTime.EarliestSet && m.Time.Year <= 9000 &&
            // A collector deleted from the canvas leaves its messages behind; they are simply never listed.
            m.Collector != Guid.Empty &&
            Text(m.Host, 64) && Text(m.Text, 512) && m.Address is not null && (m.Address.Length == 0 || IpMath.Parse(m.Address, out _)) &&
            Text(m.Facility, 32) && Text(m.Mnemonic, 32) &&
            m.Facility.All(c => char.IsAsciiLetterOrDigit(c) || c == '_') && m.Mnemonic.All(c => char.IsAsciiLetterOrDigit(c) || c == '_'));
    static bool Text(string? s, int max) => s is { Length: > 0 } && s.Length <= max && !s.Any(char.IsControl);

    /// <summary>A severity number or IOS level name, as <c>logging trap</c> takes.</summary>
    public static int ParseLevel(string text)
    {
        if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n is >= 0 and <= 7) return n;
        var i = Array.IndexOf(Levels, text.ToLowerInvariant());
        return i >= 0 ? i : throw new InvalidOperationException("Use a level from 0 to 7, or a name such as warnings or informational.");
    }

    public static string Stamp(DateTimeOffset time, bool synchronized) =>
        (synchronized ? "" : "*") + time.UtcDateTime.ToString("MMM d HH:mm:ss.fff", CultureInfo.InvariantCulture);
    public static string Body(SyslogMessage m) => $"%{m.Facility}-{m.Severity}-{m.Mnemonic}: {m.Text}";

    // A power cycle empties the local buffer and counters, as a reload does.
    Runtime State(Device router) => lab.SyslogStates.TryGetValue(router.Id, out var s) && s.Boot == router.Boots ? s :
        lab.SyslogStates[router.Id] = new(router.Boots);

    /// <summary>Logs a message on the router and sends it to each collector when its severity is at or below the trap level.</summary>
    internal void Emit(Device router, string facility, int severity, string mnemonic, string text)
    {
        if (!router.Online) return;
        var time = new NetworkTime(lab);
        bool synchronized = time.Describe(router).Synchronized;
        // Older labs may hold device names with control characters; a saved message must stay valid, so they become '?'.
        var sender = new string(router.Name.Select(c => char.IsControl(c) ? '?' : c).ToArray());
        var message = new SyslogMessage(time.Clock(router), synchronized, Guid.Empty, sender, "", severity, facility, mnemonic, text);
        var state = State(router);
        state.Buffer.Add($"{Stamp(message.Time, synchronized)}: {Body(message)}");
        if (state.Buffer.Count > BufferLines) state.Buffer.RemoveRange(0, state.Buffer.Count - BufferLines);
        if (router.Logging is not { } settings || severity > (settings.Trap ?? SyslogSettings.DefaultTrap)) return;
        var net = new NetworkEngine(lab);
        bool collected = false;
        foreach (var host in settings.Hosts)
        {
            var counts = state.Hosts.GetValueOrDefault(host);
            var (node, error, origin) = net.Deliver(router, IPAddress.Parse(host), Traffic.Syslog);
            if (node is { Kind: DeviceKind.Server } server && server.Online)
            {
                var list = lab.Syslog ??= [];
                list.Add(message with { Collector = server.Id, Address = origin });
                if (list.Count > MaxCollected) list.RemoveRange(0, list.Count - MaxCollected);
                state.Hosts[host] = (counts.Logged + 1, counts.Dropped, counts.LastError);
                collected = true;
            }
            else state.Hosts[host] = (counts.Logged, counts.Dropped + 1,
                node is null ? error : node == router ? $"{host} is this router's own address." : $"{node.Name} does not run a Syslog collector.");
        }
        if (collected) lab.Touch();
    }

    /// <summary>Messages a lab server has collected, oldest first.</summary>
    public IReadOnlyList<SyslogMessage> Collected(Device server) =>
        lab.Syslog?.Where(m => m.Collector == server.Id).ToArray() ?? [];

    /// <summary>A reload or power cycle empties the router's local buffer and its counters.</summary>
    internal void Restart(Device router) => lab.SyslogStates.Remove(router.Id);

    public string Show(Device router)
    {
        var state = State(router);
        var settings = router.Logging;
        int trap = settings?.Trap ?? SyslogSettings.DefaultTrap;
        var lines = new List<string> { "Syslog logging: enabled",
            $"    Trap logging: level {Levels[trap]}, {state.Hosts.Values.Sum(h => h.Logged)} message lines logged" };
        foreach (var host in settings?.Hosts ?? [])
        {
            var h = state.Hosts.GetValueOrDefault(host);
            lines.Add($"        Logging to {host} (udp port 514), {h.Logged} message lines logged, {h.Dropped} message lines dropped");
            if (h.Dropped > 0) lines.Add($"        EITS: last drop: {h.LastError}");
        }
        lines.Add($"    Buffer logging: level debugging, {state.Buffer.Count} messages logged");
        lines.Add("");
        lines.Add($"Log Buffer ({BufferLines} lines):");
        lines.AddRange(state.Buffer);
        return string.Join("\n", lines);
    }
}
