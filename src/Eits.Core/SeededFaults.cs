using System.Net;

namespace Eits.Core;

/// <summary>The instructor-side key for one generated fault. It is never written into the learner copy.</summary>
/// <param name="Seed">The seed that chose this fault from the lab's compatible candidates.</param>
/// <param name="Template">One of the <see cref="SeededFaults"/> template names.</param>
/// <param name="Target">The device whose setting was changed, or the cable's first device for a disconnected cable.</param>
/// <param name="Link">The cable involved, when there is one.</param>
/// <param name="Original">The value the repair restores, as text.</param>
/// <param name="Summary">What was broken, for the instructor.</param>
/// <param name="Repair">The one change that repairs it, for the instructor.</param>
public sealed record SeededFault(int Seed, string Template, Guid Target, Guid? Link, string Original, string Summary, string Repair);

/// <summary>A generated learner copy and its separate instructor key.</summary>
public sealed record SeededLab(LabState Learner, SeededFault Key);

/// <summary>
/// Preview: deterministic single-fault tickets generated from a healthy Lab Builder lab. The source lab is only read;
/// every candidate is tried on a separate copy and kept only if it fails at least one goal and its repair passes them all
/// again. The same source and seed always give the same fault. Nothing here touches files except
/// <see cref="WriteLearnerCopy"/>, which refuses to replace its source or any existing file.
/// </summary>
public static class SeededFaults
{
    public const string Cable = "cable-disconnected", Shutdown = "router-port-shutdown", Gateway = "endpoint-gateway", Vlan = "switch-access-vlan";
    public const int MaxCandidates = 64;
    const string Generic = "Start from the device named first in a failing goal: ping and tracert show where the path stops.";

    sealed record Candidate(SeededFault Key, string Hint, Action<LabState> Break);

    /// <summary>The compatible faults for this lab, in the deterministic order a seed chooses from. Seeds in the keys are -1.</summary>
    public static IReadOnlyList<SeededFault> Candidates(LabState source) => Compatible(source, Healthy(source)).Select(c => c.Key).ToArray();

    /// <summary>Parses a user-entered non-negative integer seed for practice copy generation.</summary>
    public static int ParseSeed(string? text)
    {
        var trimmed = text?.Trim() ?? "";
        if (!int.TryParse(trimmed, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var seed))
            throw new InvalidOperationException("Enter a seed of 0 or more.");
        return seed;
    }

    /// <summary>Returns null when the lab can generate a seeded practice copy, or a clear user-facing explanation when it cannot. Never modifies <paramref name="source"/>.</summary>
    public static string? CompatibilityProblem(LabState source)
    {
        try
        {
            return Candidates(source).Count == 0
                ? "No fault template fits this topology and its goals."
                : null;
        }
        catch (InvalidOperationException ex)
        {
            return ex.Message;
        }
    }

    /// <summary>Validates <paramref name="seedText"/> and generates a fresh unsaved practice copy from <paramref name="source"/> without changing it.</summary>
    public static SeededLab GeneratePracticeCopy(LabState source, string? seedText, bool guided) =>
        Generate(source, ParseSeed(seedText), guided);

    public static SeededLab Generate(LabState source, int seed, bool guided)
    {
        if (seed < 0) throw new InvalidOperationException("Enter a seed of 0 or more.");
        var exercise = Healthy(source);
        var list = Compatible(source, exercise);
        if (list.Count == 0) throw new InvalidOperationException("No fault template fits this topology and its goals.");
        var pick = list[(int)(Mix((uint)seed) % (uint)list.Count)];
        var lab = Copy(source);
        pick.Break(lab);
        var failing = LabBuilder.Grade(lab, exercise).Where(g => !g.Pass).Select(g => g.Label).ToArray();
        // The ticket lists only the symptoms: the failing goals. No template, device setting or seed.
        var ticket = "Generated ticket. Users report:\n" + string.Join("\n", failing.Select(f => "- Not working: " + f)) +
            "\nOne change broke this. Find it, repair it, and confirm every goal passes.";
        var title = Trim(exercise.Title, 96 - " (generated ticket)".Length) + " (generated ticket)";
        var generated = new CustomLab(title, ticket, [.. exercise.Goals], [Generic, pick.Hint]);
        var learner = LabBuilder.LearnerCopy(lab, generated, guided);
        return new(learner, pick.Key with { Seed = seed });
    }

    /// <summary>Applies the key's repair to a learner copy: the proof that the generated fault is repairable.</summary>
    public static void Repair(LabState learner, SeededFault key)
    {
        var device = learner.Devices.FirstOrDefault(d => d.Id == key.Target) ?? throw new InvalidOperationException("The key does not match this lab.");
        var link = key.Link is Guid id ? learner.Links.FirstOrDefault(l => l.Id == id) ?? throw new InvalidOperationException("The key does not match this lab.") : null;
        switch (key.Template)
        {
            case Cable: link!.Enabled = true; break;
            case Shutdown: link!.At(device.Id).Enabled = true; break;
            case Gateway: device.Network.Gateway4 = key.Original; break;
            case Vlan: link!.At(device.Id).AccessVlan = int.Parse(key.Original, System.Globalization.CultureInfo.InvariantCulture); break;
            default: throw new InvalidOperationException("Unknown fault template.");
        }
        learner.Touch();
    }

    /// <summary>Reads a healthy lab, generates a learner copy and writes it to a new file. Returns the instructor key.</summary>
    public static SeededFault WriteLearnerCopy(string sourcePath, string destinationPath, int seed, bool guided) =>
        WriteLearnerCopy(sourcePath, destinationPath, seed, guided, null);

    const string Exists = "That file already exists. Choose a new name: a generated copy never overwrites a saved lab.";

    internal static SeededFault WriteLearnerCopy(string sourcePath, string destinationPath, int seed, bool guided, Action? beforeCommit)
    {
        var source = Path.GetFullPath(sourcePath);
        var destination = Path.GetFullPath(destinationPath);
        if (string.Equals(source, destination, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Choose a new file: a generated copy never replaces its source lab.");
        // Early check for a friendly message only; the no-overwrite guarantee is the final rename in Persistence.WriteNew.
        if (File.Exists(destination) || Directory.Exists(destination))
            throw new InvalidOperationException(Exists);
        var result = Generate(Persistence.Read(source), seed, guided);
        Persistence.WriteNew(destination, result.Learner, Exists, beforeCommit);
        return result.Key;
    }

    static CustomLab Healthy(LabState source)
    {
        var exercise = source.CustomExercise ?? throw new InvalidOperationException("Open a Lab Builder lab with goals first.");
        LabBuilder.Check(source, exercise);
        if (!LabBuilder.Grade(Copy(source), exercise).All(g => g.Pass))
            throw new InvalidOperationException("Generate from a healthy lab: every goal must pass before a fault is added.");
        return exercise;
    }

    static List<Candidate> Compatible(LabState source, CustomLab exercise)
    {
        var kept = new List<Candidate>();
        foreach (var c in Enumerate(source))
        {
            if (kept.Count == MaxCandidates) break;
            var trial = Copy(source);
            c.Break(trial);
            if (LabBuilder.Grade(trial, exercise).All(g => g.Pass)) continue;   // breaks nothing the goals can see
            Repair(trial, c.Key);
            if (!LabBuilder.Grade(trial, exercise).All(g => g.Pass)) continue;   // the repair must restore every goal
            kept.Add(c);
        }
        return kept;
    }

    // Candidates in a fixed order: cables, router ports, endpoint gateways, switch access ports. All lookups are by ID,
    // so a candidate applies to any copy of the source.
    static IEnumerable<Candidate> Enumerate(LabState lab)
    {
        Device Get(Guid id) => lab.Devices.First(d => d.Id == id);
        string Peer(Link l, Guid id) => Get(l.Other(id)).Name;
        foreach (var l in lab.Links.Where(l => l.Enabled))
        {
            var a = Get(l.A); var b = Get(l.B);
            yield return new(new(-1, Cable, a.Id, l.Id, "connected", $"The {a.Name}–{b.Name} cable is disconnected.", $"Reconnect the {a.Name}–{b.Name} cable."),
                "Look at the physical path: is every cable on it connected?",
                x => x.Links.First(k => k.Id == l.Id).Enabled = false);
        }
        foreach (var l in lab.Links.Where(l => l.Enabled))
            foreach (var r in new[] { Get(l.A), Get(l.B) }.Where(d => d.Kind == DeviceKind.Router && l.At(d.Id).Enabled))
            {
                var port = Port(lab, r, l);
                yield return new(new(-1, Shutdown, r.Id, l.Id, "no shutdown", $"{r.Name} {port} (to {Peer(l, r.Id)}) is shut down.", $"On {r.Name}: interface {port}, no shutdown, then save."),
                    "On each router along the path, show ip interface brief shows whether an interface was disabled.",
                    x => x.Links.First(k => k.Id == l.Id).At(r.Id).Enabled = false);
            }
        foreach (var d in lab.Devices.Where(d => d.Kind is DeviceKind.Computer or DeviceKind.Server && d.Online))
            if (WrongGateway(lab, d) is { } wrong)
            {
                var right = d.Network.Gateway4;
                yield return new(new(-1, Gateway, d.Id, null, right, $"{d.Name}'s default gateway is {wrong} instead of {right}.", $"Set {d.Name}'s default gateway to {right}."),
                    "Compare the affected device's default gateway with the router address on its subnet.",
                    x => x.Devices.First(k => k.Id == d.Id).Network.Gateway4 = wrong);
            }
        foreach (var l in lab.Links.Where(l => l.Enabled))
            foreach (var sw in new[] { Get(l.A), Get(l.B) }.Where(s => s.Kind == DeviceKind.Switch))
            {
                var end = Get(l.Other(sw.Id));
                var p = l.At(sw.Id);
                if (end.Kind is not (DeviceKind.Computer or DeviceKind.Server or DeviceKind.Printer) || p.TaggedVlans.Count != 0 || p.ChannelGroup is not null) continue;
                var used = lab.Links.Where(k => k.Has(sw.Id)).Select(k => k.At(sw.Id)).Where(q => q.TaggedVlans.Count == 0).Select(q => q.AccessVlan)
                    .Concat(lab.Links.Where(k => k.Has(sw.Id)).SelectMany(k => k.At(sw.Id).TaggedVlans)).Where(v => v != p.AccessVlan).Distinct().Order().ToArray();
                int wrong = used.Length > 0 ? used[0] : 999;
                int right = p.AccessVlan;
                var alias = $"Gi1/0/{lab.Links.Where(k => k.Has(sw.Id)).ToList().IndexOf(l) + 1}";
                yield return new(new(-1, Vlan, sw.Id, l.Id, right.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        $"{sw.Name} {alias} (to {end.Name}) is in access VLAN {wrong} instead of VLAN {right}.", $"On {sw.Name}: interface {alias}, switchport access vlan {right}, then save."),
                    "Check which VLAN the affected device's switch port is in, and which VLAN its gateway serves.",
                    x => x.Links.First(k => k.Id == l.Id).At(sw.Id).AccessVlan = wrong);
            }
    }

    // A deterministic wrong gateway: the highest host address in the device's subnet that nothing in the lab uses.
    static string? WrongGateway(LabState lab, Device d)
    {
        var n = d.Network;
        if (!IpMath.Parse(n.IPv4, out var ip) || ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork ||
            !IpMath.Parse(n.Gateway4, out _) || n.Prefix4 is < 8 or > 29) return null;
        var used = lab.Devices.SelectMany(x => Addresses(lab, x)).ToHashSet(StringComparer.Ordinal);
        uint first = Number(IpMath.FirstAddress(ip, n.Prefix4)), last = first + (uint)((1L << (32 - n.Prefix4)) - 2);
        for (uint a = last, tries = 0; a > first && tries < 16; a--, tries++)
        {
            var text = new IPAddress(new[] { (byte)(a >> 24), (byte)(a >> 16), (byte)(a >> 8), (byte)a }).ToString();
            if (!used.Contains(text) && text != n.Gateway4) return text;
        }
        return null;
    }

    static IEnumerable<string> Addresses(LabState lab, Device d) =>
        new[] { d.Network.IPv4 }.Concat(lab.Links.Where(l => l.Has(d.Id)).SelectMany(l =>
            new[] { l.At(d.Id).Network.IPv4 }.Concat((l.At(d.Id).Subinterfaces ?? []).Select(s => s.Network.IPv4)))).Where(a => a.Length > 0);

    static uint Number(IPAddress ip) { var b = ip.GetAddressBytes(); return (uint)b[0] << 24 | (uint)b[1] << 16 | (uint)b[2] << 8 | b[3]; }

    // The router's own name for its port on this cable: Gi0/n, numbered by the order the router's cables were connected.
    static string Port(LabState lab, Device router, Link link) => $"Gi0/{lab.Links.Where(l => l.Has(router.Id)).ToList().IndexOf(link)}";

    static LabState Copy(LabState lab) => Persistence.Decode(Persistence.Encode(lab));

    static string Trim(string text, int max) => text.Length <= max ? text : text[..max].TrimEnd();

    // A fixed integer mix (the SplitMix32 finalizer), so nearby seeds pick unrelated candidates. Never change it:
    // the same seed must give the same fault in every release that accepts the same lab.
    static uint Mix(uint x)
    {
        x += 0x9E3779B9u;
        x = (x ^ (x >> 16)) * 0x85EBCA6Bu;
        x = (x ^ (x >> 13)) * 0xC2B2AE35u;
        return x ^ (x >> 16);
    }
}
