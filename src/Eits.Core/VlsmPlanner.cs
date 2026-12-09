using System.Globalization;

namespace Eits.Core;

public enum VlsmKind { Lan, PointToPoint, HostRoute }

/// <summary>One segment to plan. <see cref="Hosts"/> counts every address the segment needs, including its gateways.</summary>
public sealed record VlsmRequest(string Name, int Hosts, VlsmKind Kind = VlsmKind.Lan);

/// <summary>One planned subnet. <see cref="Index"/> is the segment's position in the request list. Gateway, Broadcast and
/// Spare apply to LANs only.</summary>
public sealed record VlsmSubnet(int Index, string Name, VlsmKind Kind, int Hosts, string Network, int Prefix, string Mask,
    string FirstUsable, string LastUsable, string? Gateway, string? Broadcast, long Usable, long Spare);

/// <summary>A complete plan: subnets in address order and the unallocated rest of the base as the fewest aligned CIDR blocks.</summary>
public sealed record VlsmPlan(string Base, IReadOnlyList<VlsmSubnet> Subnets, IReadOnlyList<string> Unallocated);

/// <summary>Offline VLSM planning (docs/developer/vlsm-planner.md). Pure: it reads no lab and changes nothing. Every failure
/// throws <see cref="InvalidOperationException"/> before any subnet is returned, so there is never a partial plan.</summary>
public static class VlsmPlanner
{
    public const int MinBasePrefix = 8, MaxBasePrefix = 31, MaxSegments = 64, MaxNameLength = 40, MaxLanHosts = 16_777_214;

    public static VlsmPlan Plan(string baseCidr, IReadOnlyList<VlsmRequest> segments)
    {
        var (network, basePrefix) = ParseBase(baseCidr);
        long baseSize = 1L << (32 - basePrefix);
        Need(segments is { Count: > 0 }, "Add at least one segment.");
        Need(segments.Count <= MaxSegments, $"Plan at most {MaxSegments} segments at a time.");
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sized = new List<(int Index, VlsmRequest Request, string Name, int Prefix)>();
        for (int i = 0; i < segments.Count; i++)
        {
            var s = segments[i] ?? throw new InvalidOperationException("Name every segment.");
            var name = (s.Name ?? "").Trim();
            Need(name.Length > 0, "Name every segment.");
            Need(name.Length <= MaxNameLength && !name.Any(char.IsControl), $"Segment names are 1–{MaxNameLength} characters without control characters.");
            Need(names.Add(name), $"Two segments are named {name}.");
            Need(Enum.IsDefined(s.Kind), $"{name} has an unknown segment kind.");
            var prefix = s.Kind switch
            {
                VlsmKind.PointToPoint => s.Hosts == 2 ? 31 : throw new InvalidOperationException("A point-to-point link has exactly two hosts."),
                VlsmKind.HostRoute => s.Hosts == 1 ? 32 : throw new InvalidOperationException("A host route has exactly one host."),
                _ => LanPrefix(name, s.Hosts),
            };
            if (prefix < basePrefix)
                throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
                    $"{name} needs a /{prefix} ({Usable(s.Kind, prefix):N0} usable), larger than the base {Dotted(network)}/{basePrefix}."));
            sized.Add((i, s, name, prefix));
        }

        // Largest block first; ties keep input order (OrderBy is a stable sort).
        var order = sized.OrderBy(x => x.Prefix).ToList();
        long need = order.Sum(x => 1L << (32 - x.Prefix));
        if (need > baseSize)
        {
            long running = 0;
            var first = order.First(x => (running += 1L << (32 - x.Prefix)) > baseSize);
            throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
                $"The segments need {need:N0} addresses, but {Dotted(network)}/{basePrefix} has {baseSize:N0}. The first segment that does not fit is {first.Name} (/{first.Prefix})."));
        }

        // Power-of-two blocks placed largest first are contiguous and aligned, so the next free address is always aligned.
        long next = network;
        var subnets = new List<VlsmSubnet>();
        foreach (var x in order)
        {
            long size = 1L << (32 - x.Prefix);
            subnets.Add(Subnet(x.Index, x.Name, x.Request, (uint)next, x.Prefix));
            next += size;
        }
        return new VlsmPlan($"{Dotted(network)}/{basePrefix}", subnets.AsReadOnly(), Free(next, network + baseSize).AsReadOnly());
    }

    static int LanPrefix(string name, int hosts)
    {
        Need(hosts >= 1, $"{name} needs at least one host.");
        Need(hosts <= MaxLanHosts, string.Create(CultureInfo.InvariantCulture, $"{name} can have at most {MaxLanHosts:N0} hosts."));
        for (int p = 30; ; p--)
            if ((1L << (32 - p)) - 2 >= hosts) return p;
    }

    static long Usable(VlsmKind kind, int prefix) => kind == VlsmKind.Lan ? (1L << (32 - prefix)) - 2 : 1L << (32 - prefix);

    static VlsmSubnet Subnet(int index, string name, VlsmRequest r, uint network, int prefix)
    {
        long size = 1L << (32 - prefix);
        uint last = (uint)(network + size - 1);
        string mask = Dotted(prefix == 0 ? 0 : uint.MaxValue << (32 - prefix));
        if (r.Kind == VlsmKind.Lan)
        {
            long usable = size - 2;
            return new(index, name, r.Kind, r.Hosts, Dotted(network), prefix, mask, Dotted(network + 1), Dotted(last - 1),
                Dotted(network + 1), Dotted(last), usable, usable - r.Hosts);
        }
        return new(index, name, r.Kind, r.Hosts, Dotted(network), prefix, mask, Dotted(network), Dotted(last), null, null, size, 0);
    }

    /// <summary>The fewest aligned CIDR blocks covering [from, to).</summary>
    static List<string> Free(long from, long to)
    {
        var blocks = new List<string>();
        while (from < to)
        {
            int bits = 0;
            while (bits < 32 && (from & ((1L << (bits + 1)) - 1)) == 0 && from + (1L << (bits + 1)) <= to) bits++;
            blocks.Add($"{Dotted((uint)from)}/{32 - bits}");
            from += 1L << bits;
        }
        return blocks;
    }

    static (uint Network, int Prefix) ParseBase(string? text)
    {
        const string Example = "Use an IPv4 block such as 10.20.0.0/22.";
        var parts = (text ?? "").Trim().Split('/');
        if (parts.Length != 2 || !TryDotted(parts[0], out var address) ||
            !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var prefix) || parts[1].Length > 2)
            throw new InvalidOperationException(Example);
        Need(prefix is >= MinBasePrefix and <= MaxBasePrefix, $"Use a base prefix from /{MinBasePrefix} to /{MaxBasePrefix}.");
        uint mask = uint.MaxValue << (32 - prefix);
        if ((address & ~mask) != 0)
            throw new InvalidOperationException($"{parts[0]}/{prefix} has host bits set. Use the network address {Dotted(address & mask)}/{prefix}.");
        return (address, prefix);
    }

    // Strict dotted quad: four decimal octets 0-255, no leading zeros, no shorthand like "10.1" that IPAddress.TryParse accepts.
    static bool TryDotted(string text, out uint value)
    {
        value = 0;
        var octets = text.Split('.');
        if (octets.Length != 4) return false;
        foreach (var o in octets)
        {
            if (o.Length is 0 or > 3 || !o.All(char.IsAsciiDigit) || (o.Length > 1 && o[0] == '0')) return false;
            var n = int.Parse(o, CultureInfo.InvariantCulture);
            if (n > 255) return false;
            value = (value << 8) | (uint)n;
        }
        return true;
    }

    static string Dotted(long value) => Dotted((uint)value);
    static string Dotted(uint v) => $"{v >> 24}.{(v >> 16) & 255}.{(v >> 8) & 255}.{v & 255}";

    static void Need(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
}
