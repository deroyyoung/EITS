namespace Eits.Core;

/// <summary>What a secured switch port does with a frame from a MAC address it may not accept.</summary>
public enum SecurityViolation { Protect, Restrict, Shutdown }

/// <summary>
/// Lab-only switch port security. A secured access port accepts frames only from its configured (static) MAC addresses
/// plus dynamic addresses it learns, up to its maximum. A frame from any other source is a violation: protect drops it,
/// restrict drops it and counts it, and shutdown also err-disables the port so it carries nothing until it is shut down
/// and re-enabled. Settings are saved with the lab; learned addresses, counters and the err-disabled state are runtime
/// state, like a real switch's, and are cleared by saving and reopening the lab. Only committed traffic (a ping from a
/// device console) learns addresses or records violations; checks and graders see the current state without changing it.
/// Everything is simulated: no real frames, MAC tables or network traffic exist.
/// </summary>
public sealed class PortSecurity(LabState lab)
{
    public const int DefaultMaximum = 1;
    public const int MaxAddresses = 64;
    public const SecurityViolation DefaultViolation = SecurityViolation.Shutdown;

    /// <summary>Runtime state of one secured port, keyed by switch and cable.</summary>
    internal sealed class State
    {
        public List<string> Learned { get; } = [];
        public int Violations { get; set; }
        public string? LastSource { get; set; }
        public bool ErrDisabled { get; set; }
    }
    public sealed record Status(string Alias, bool Enabled, int Maximum, SecurityViolation Violation, IReadOnlyList<string> Configured,
        IReadOnlyList<string> Learned, int Violations, string? LastSource, bool ErrDisabled)
    {
        public int Total => Configured.Count + Learned.Count;
    }

    public static bool ValidMaximum(int? value) => value is null or (>= 1 and <= MaxAddresses);
    public static bool ValidViolation(SecurityViolation? value) => value is null || Enum.IsDefined(value.Value);
    /// <summary>
    /// Saved settings are well formed: switch ports only, enabled is true or absent, static addresses are distinct normalized
    /// unicast MACs that fit the maximum, and an enabled port is an access port outside any port-channel.
    /// </summary>
    internal static bool Valid(bool? enabled, int? maximum, SecurityViolation? violation, List<string>? macs, bool trunk, int? channelGroup, bool bridge)
    {
        if (enabled is null && maximum is null && violation is null && macs is null) return true;
        return bridge && enabled is null or true && ValidMaximum(maximum) && ValidViolation(violation) &&
            (macs is null || macs.Count <= (maximum ?? DefaultMaximum) && macs.All(m => m is not null && TryParseMac(m, out var n) && n == m) &&
                macs.Distinct(StringComparer.Ordinal).Count() == macs.Count) &&
            (enabled is null || !trunk && channelGroup is null);
    }

    /// <summary>Parses H.H.H (0201.a2b3.c4d5), dashed or colon-separated MACs into the dashed upper-case form ipconfig shows.</summary>
    public static bool TryParseMac(string text, out string mac)
    {
        mac = "";
        var hex = text.Length switch
        {
            14 when text[4] == '.' && text[9] == '.' => text.Replace(".", ""),
            17 when text.Count(c => c == '-') == 5 || text.Count(c => c == ':') == 5 => text.Replace("-", "").Replace(":", ""),
            _ => null
        };
        if (hex is not { Length: 12 } || !hex.All(Uri.IsHexDigit)) return false;
        hex = hex.ToUpperInvariant();
        // Group (multicast or broadcast) and all-zero addresses never identify a sender.
        if ((Convert.ToByte(hex[..2], 16) & 1) == 1 || hex.All(c => c == '0')) return false;
        mac = string.Join("-", Enumerable.Range(0, 6).Select(i => hex.Substring(i * 2, 2)));
        return true;
    }
    /// <summary>Cisco's dotted form, such as 0201.a2b3.c4d5.</summary>
    public static string Dotted(string mac)
    {
        var hex = mac.Replace("-", "").ToLowerInvariant();
        return $"{hex[..4]}.{hex[4..8]}.{hex[8..]}";
    }
    public static string Name(SecurityViolation violation) => violation.ToString().ToLowerInvariant();

    State? Find(Device sw, Link cable) => lab.SecureStates.GetValueOrDefault((sw.Id, cable.Id));
    State Ensure(Device sw, Link cable)
    {
        if (!lab.SecureStates.TryGetValue((sw.Id, cable.Id), out var state)) lab.SecureStates[(sw.Id, cable.Id)] = state = new();
        return state;
    }
    static string Alias(LabState lab, Device sw, Link cable) =>
        $"Gi1/0/{Array.IndexOf(lab.Links.Where(l => l.Has(sw.Id)).ToArray(), cable) + 1}";

    /// <summary>Whether port security has err-disabled this switch port, so it neither sends nor accepts frames.</summary>
    public bool ErrDisabled(Device sw, Link cable) =>
        sw.Kind == DeviceKind.Switch && cable.At(sw.Id).SecurePort == true && Find(sw, cable)?.ErrDisabled == true;

    /// <summary>Whether port security has err-disabled the switch port at either end, which takes the whole cable down.</summary>
    public bool CableDown(Link cable) =>
        lab.Get(cable.A) is var a && ErrDisabled(a, cable) || lab.Get(cable.B) is var b && ErrDisabled(b, cable);

    /// <summary>
    /// Decides whether a frame from <paramref name="sourceMac"/> may enter <paramref name="sw"/> on <paramref name="cable"/>.
    /// With <paramref name="commit"/> a new address is learned and a violation is counted, logged or err-disables the port.
    /// Without it, the same decision is made from the current state, which is left unchanged.
    /// </summary>
    internal bool Admit(Device sw, Link cable, string sourceMac, bool commit, out string? reason)
    {
        reason = null;
        if (sw.Kind != DeviceKind.Switch) return true;
        var port = cable.At(sw.Id);
        if (port.SecurePort != true) return true;
        var state = Find(sw, cable);
        var alias = Alias(lab, sw, cable);
        if (state?.ErrDisabled == true) { reason = $"{sw.Name} {alias} is err-disabled by port security."; return false; }
        var configured = port.SecureMacs ?? [];
        if (configured.Contains(sourceMac) || state?.Learned.Contains(sourceMac) == true) return true;
        var maximum = port.SecureMaximum ?? DefaultMaximum;
        if (configured.Count + (state?.Learned.Count ?? 0) < maximum)
        {
            if (commit) Ensure(sw, cable).Learned.Add(sourceMac);
            return true;
        }
        var violation = port.SecureViolation ?? DefaultViolation;
        reason = $"{sw.Name} {alias} port security dropped a frame from {Dotted(sourceMac)} ({maximum} secure address{(maximum == 1 ? "" : "es")} in use, violation {Name(violation)}).";
        if (commit && violation != SecurityViolation.Protect)
        {
            var target = Ensure(sw, cable);
            target.Violations++; target.LastSource = sourceMac;
            if (violation == SecurityViolation.Shutdown) target.ErrDisabled = true;
            lab.Log(sw.Name, $"{alias}: port-security violation from {Dotted(sourceMac)}" +
                (violation == SecurityViolation.Shutdown ? "; port err-disabled." : $"; frame dropped (count {target.Violations})."));
        }
        return false;
    }

    public Status Get(Device sw, Link cable)
    {
        var port = cable.At(sw.Id);
        var state = Find(sw, cable);
        return new(Alias(lab, sw, cable), port.SecurePort == true, port.SecureMaximum ?? DefaultMaximum, port.SecureViolation ?? DefaultViolation,
            [.. port.SecureMacs ?? []], [.. state?.Learned ?? []], state?.Violations ?? 0, state?.LastSource, port.SecurePort == true && state?.ErrDisabled == true);
    }

    /// <summary>Clears learned addresses and the err-disabled state, as a port going down does. With <paramref name="all"/>, also the counters.</summary>
    internal void Reset(Device sw, Link cable, bool all)
    {
        if (Find(sw, cable) is not { } state) return;
        if (all) { lab.SecureStates.Remove((sw.Id, cable.Id)); return; }
        state.Learned.Clear(); state.ErrDisabled = false;
    }
    /// <summary>Drops learned addresses that no longer fit beside the static ones, newest first, and any now configured statically.</summary>
    internal void Fit(Device sw, Link cable)
    {
        if (Find(sw, cable) is not { } state) return;
        var port = cable.At(sw.Id);
        var configured = port.SecureMacs ?? [];
        state.Learned.RemoveAll(configured.Contains);
        var room = Math.Max(0, (port.SecureMaximum ?? DefaultMaximum) - configured.Count);
        if (state.Learned.Count > room) state.Learned.RemoveRange(room, state.Learned.Count - room);
    }
}
