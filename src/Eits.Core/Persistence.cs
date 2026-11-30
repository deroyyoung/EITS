using System.Text.Json;
using System.Text.Json.Serialization;

namespace Eits.Core;

public static class Persistence
{
    static readonly JsonSerializerOptions Options = new() { WriteIndented = true, MaxDepth = 32, Converters = { new JsonStringEnumConverter(allowIntegerValues: false) } };
    public static string Encode(LabState lab) => JsonSerializer.Serialize(lab, Options);
    public static LabState Decode(string text)
    {
        if (text.Length > 4_000_000) throw new InvalidDataException("Lab exceeds the 4 MB limit.");
        var lab = JsonSerializer.Deserialize<LabState>(text, Options) ?? throw new InvalidDataException("Missing lab.");
        if (lab.SchemaVersion != 1 || lab.Devices is null || lab.Links is null || lab.Events is null || lab.Devices.Count > 128 || lab.Links.Count > 512 || lab.Events.Count > 300)
            throw new InvalidDataException("Unsupported lab version or size.");
        if (lab.Devices.Any(d => d is null || d.Id == Guid.Empty || string.IsNullOrWhiteSpace(d.Name) || d.Name.Length > 64 || !double.IsFinite(d.X) || !double.IsFinite(d.Y) || d.X < 0 || d.Y < 0 || d.X > 3700 || d.Y > 2600
            || d.Network is null || d.Server is null || d.Routes is null || d.Rules is null || d.Domain is null || !ValidAddress(d.Network) || !d.Server.Valid() || d.Routes.Any(r => r is null || r.Network is null || r.NextHop is null) || d.Rules.Any(r => r is null || r.Source is null || r.Destination is null)))
            throw new InvalidDataException("Lab contains an invalid device.");
        var ids = lab.Devices.Select(d => d.Id).ToHashSet();
        if (ids.Count != lab.Devices.Count || lab.Devices.Select(d => d.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != lab.Devices.Count)
            throw new InvalidDataException("Duplicate device ID or name.");
        if (lab.Links.Any(l => l is null || l.Id == Guid.Empty || l.A == l.B || !ids.Contains(l.A) || !ids.Contains(l.B) || !ValidPort(l.PortA) || !ValidPort(l.PortB)) ||
            lab.Links.Select(l => l.Id).Distinct().Count() != lab.Links.Count ||
            lab.Links.Select(l => l.A.CompareTo(l.B) <= 0 ? (l.A,l.B) : (l.B,l.A)).Distinct().Count() != lab.Links.Count ||
            lab.Devices.Any(d => !d.IsGateway && d.Kind != DeviceKind.Switch && lab.Links.Count(l => l.Has(d.Id)) > 1) ||
            lab.Events.Any(e => e is null || e.Source is null || e.Message is null))
            throw new InvalidDataException("Lab contains an invalid cable or log entry.");
        return lab;
    }
    static bool ValidPort(Port? p) => p is not null && p.AccessVlan is >= 1 and <= 4094 && p.TaggedVlans is not null && p.TaggedVlans.All(v => v is >= 1 and <= 4094) && p.Network is not null && ValidAddress(p.Network);
    static bool ValidAddress(Addressing a) => a.IPv4 is not null && a.IPv6 is not null && a.Gateway4 is not null && a.Gateway6 is not null && a.Dns is not null && a.Prefix4 is >= 0 and <= 32 && a.Prefix6 is >= 0 and <= 128;
    public static LabState Read(string path)
    {
        if (new FileInfo(path).Length > 4_000_000) throw new InvalidDataException("Lab exceeds the 4 MB limit.");
        return Decode(File.ReadAllText(path));
    }
    public static void Write(string path, LabState lab)
    {
        var data = Encode(lab);
        if (System.Text.Encoding.UTF8.GetByteCount(data) > 4_000_000) throw new InvalidDataException("Lab exceeds the 4 MB limit.");
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { File.WriteAllText(temp, data); File.Move(temp, path, true); }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
