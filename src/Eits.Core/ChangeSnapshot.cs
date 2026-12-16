namespace Eits.Core;

/// <summary>Output of one read-only show command in a snapshot.</summary>
public sealed record SnapshotSection(string Command, string Output);

/// <summary>What changed in one show command between two snapshots, line by line in output order.</summary>
public sealed record SnapshotChange(string Command, string Before, string After, IReadOnlyList<string> Removed, IReadOnlyList<string> Added)
{
    public bool Changed => Removed.Count > 0 || Added.Count > 0;
}

/// <summary>
/// A pre-check or post-check snapshot for a change window (#208): the output of a fixed set of read-only show commands on
/// one lab router or switch. Capturing runs those commands on a fresh console, so it never changes the learner's CLI mode,
/// the lab, its revision or its event log, and nothing is saved in the lab file. Comparing two snapshots of the same device
/// lists, for each command, the lines only in the pre-check (<c>-</c>) and only in the post-check (<c>+</c>).
/// </summary>
public sealed record ChangeSnapshot(Guid DeviceId, string DeviceName, DeviceKind Kind, string Label, IReadOnlyList<SnapshotSection> Sections)
{
    public const string PreCheck = "Pre-check";
    public const string PostCheck = "Post-check";

    /// <summary>The show commands a snapshot records for a router or a switch, in report order.</summary>
    public static IReadOnlyList<string> Commands(DeviceKind kind) => kind switch
    {
        DeviceKind.Router => ["show ip interface brief", "show ip route", "show ip ospf neighbor"],
        DeviceKind.Switch => ["show interfaces status", "show vlan brief", "show interfaces trunk", "show spanning-tree", "show etherchannel summary"],
        _ => throw new ArgumentException("Snapshots are for lab routers and switches.", nameof(kind))
    };

    /// <summary>Records the current output of <see cref="Commands"/> on <paramref name="device"/>. A command that fails
    /// (for example, on a powered-off device) records its message, so the comparison shows that too.</summary>
    public static ChangeSnapshot Capture(LabState lab, Device device, string label)
    {
        var commands = Commands(device.Kind);
        if (!lab.Devices.Contains(device)) throw new ArgumentException("Select a router or switch in this lab.", nameof(device));
        Func<string, string> run;
        if (device.Kind == DeviceKind.Router) { var router = new RouterConsole(lab, device); run = line => router.Execute(line).Text; }
        else { var cli = new SwitchConsole(lab, device); run = line => cli.Execute(line).Text; }
        return new(device.Id, device.Name, device.Kind, label, commands.Select(c => new SnapshotSection(c, run(c))).ToArray());
    }

    /// <summary>Per-command changes from <paramref name="before"/> to <paramref name="after"/>, which must be of one device.</summary>
    public static IReadOnlyList<SnapshotChange> Changes(ChangeSnapshot before, ChangeSnapshot after)
    {
        if (before.DeviceId != after.DeviceId)
            throw new InvalidOperationException($"Compare two snapshots of the same device. These are of {before.DeviceName} and {after.DeviceName}.");
        return before.Sections.Select(b =>
        {
            var a = after.Sections.FirstOrDefault(s => s.Command == b.Command)?.Output ?? "";
            var old = Lines(b.Output); var now = Lines(a);
            return new SnapshotChange(b.Command, b.Output, a, Without(old, now), Without(now, old));
        }).ToArray();
    }

    /// <summary>A plain-text report of <see cref="Changes"/>: changed commands with their lines, then the unchanged ones.</summary>
    public static string Compare(ChangeSnapshot before, ChangeSnapshot after)
    {
        var changes = Changes(before, after);
        var lines = new List<string> { $"{after.DeviceName}: {before.Label} vs {after.Label} (- only in {before.Label}, + only in {after.Label})" };
        foreach (var c in changes.Where(c => c.Changed))
        {
            lines.Add(c.Command);
            lines.AddRange(c.Removed.Select(l => " - " + l));
            lines.AddRange(c.Added.Select(l => " + " + l));
        }
        var same = changes.Where(c => !c.Changed).Select(c => c.Command).ToArray();
        if (same.Length == changes.Count) lines.Add("No changes in any recorded command.");
        else if (same.Length > 0) lines.Add("Unchanged: " + string.Join(", ", same) + ".");
        return string.Join("\n", lines);
    }

    static List<string> Lines(string text) => text.Split('\n').Select(l => l.TrimEnd()).Where(l => l.Length > 0).ToList();
    static List<string> Without(List<string> from, List<string> other)
    {
        var left = other.ToList(); var result = new List<string>();
        foreach (var line in from) if (!left.Remove(line)) result.Add(line);
        return result;
    }
}
