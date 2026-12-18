using System.Text.Json;
using System.Text.Json.Serialization;

namespace Eits.Core;

public static class Persistence
{
    /// <summary>The lab schema this build reads and writes.</summary>
    public const int CurrentSchema = 1;
    // A setting this build does not know is refused, not dropped: opening a newer lab and saving it would otherwise lose that setting silently.
    static readonly JsonSerializerOptions Options = new() { WriteIndented = true, MaxDepth = 32, Converters = { new StrictEnumConverter() },
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };
    // JsonStringEnumConverter still accepts numeric strings ("7") and flag lists ("Read, Write"),
    // which yield undefined or silently changed values. Accept only a single declared member name.
    sealed class StrictEnumConverter : JsonConverterFactory
    {
        public override bool CanConvert(Type type) => type.IsEnum;
        public override JsonConverter CreateConverter(Type type, JsonSerializerOptions options) =>
            (JsonConverter)Activator.CreateInstance(typeof(Strict<>).MakeGenericType(type))!;
        sealed class Strict<T> : JsonConverter<T> where T : struct, Enum
        {
            public override T Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            {
                var text = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
                foreach (var name in Enum.GetNames<T>())
                    if (string.Equals(name, text, StringComparison.OrdinalIgnoreCase)) return Enum.Parse<T>(name);
                throw new JsonException($"Unsupported {typeof(T).Name} value.");
            }
            public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
                writer.WriteStringValue(Enum.IsDefined(value) ? value.ToString() : throw new JsonException($"Unsupported {typeof(T).Name} value."));
        }
    }
    public static string Encode(LabState lab) => JsonSerializer.Serialize(lab, Options);
    public static LabState Decode(string text)
    {
        if (text.Length > 4_000_000) throw new InvalidDataException("Lab exceeds the 4 MB limit.");
        var schema = SchemaOf(text);
        if (schema > CurrentSchema)
            throw new InvalidDataException($"This lab was saved by a newer version of EITS (lab schema {schema}). This version opens schema {CurrentSchema}. Update EITS to open it; the file was not changed.");
        LabState lab;
        try { lab = JsonSerializer.Deserialize<LabState>(text, Options) ?? throw new InvalidDataException("Missing lab."); }
        catch (JsonException ex) when (ex.Message.Contains("could not be mapped", StringComparison.Ordinal))
        {
            throw new InvalidDataException($"This lab has a setting this version of EITS does not know ({ex.Path}). It may have been saved by a newer version. Update EITS to open it; the file was not changed.");
        }
        if (lab.SchemaVersion != CurrentSchema || lab.Name is null || lab.Exercise is null || lab.Devices is null || lab.Links is null || lab.Events is null || lab.Devices.Count > 128 || lab.Links.Count > 512 || lab.Events.Count > 300)
            throw new InvalidDataException("Unsupported lab version or size.");
        if (lab.Devices.Any(d => d is null || d.Id == Guid.Empty || string.IsNullOrWhiteSpace(d.Name) || d.Name.Length > 64 || !double.IsFinite(d.X) || !double.IsFinite(d.Y) || d.X < 0 || d.Y < 0 || d.X > 3700 || d.Y > 2600
            || d.Network is null || d.Server is null || d.Routes is null || d.Rules is null || d.Domain is null || !ValidAddress(d.Network) || d.Network.DhcpHelper is not null || d.Network.Vrrp is not null || !RouterAcl.Unbound(d.Network) || !RouterAcl.Valid(d.AccessLists,d.Kind == DeviceKind.Router) || !SpanningTree.ValidBridgePriority(d.BridgePriority) || !OspfProcess.Valid(d.Ospf) || (d.Ospf is not null && d.Kind != DeviceKind.Router) || !Nat.Valid(d.NatStatics) || (d.NatStatics is not null && d.Kind != DeviceKind.Router) || !Nat.ValidOverload(d.NatOverload) || (d.NatOverload is not null && d.Kind != DeviceKind.Router) || (d.BridgePriority is not null && d.Kind != DeviceKind.Switch) || !DhcpSnooping.Valid(d.DhcpSnooping,d.SnoopingVlans,d.Kind == DeviceKind.Switch) || !d.Server.Valid() || !StartupConfiguration.Valid(d.Kind,d.StartupConfig) || ((d.Server.WebHome is not null || d.Server.Mail is not null || d.Server.DhcpScopes.Any()) && d.Kind != DeviceKind.Server) || d.Routes.Any(r => r is null || r.Network is null || r.NextHop is null) || !NetworkTime.Valid(d.Kind,d.Ntp) || !Syslog.Valid(d.Kind,d.Logging) || !Snmp.Valid(d.Kind,d.Snmp) || (d.StatefulFirewall is not null && d.Kind != DeviceKind.Firewall) || d.Rules.Any(r => r is null || r.Source is null || r.Destination is null || (r.Port is int port && (r.Transport is null || port is < 1 or > 65535)))))
            throw new InvalidDataException("Lab contains an invalid device.");
        if (lab.Devices.Any(d => d.DhcpLease is not null && (d.Kind is not (DeviceKind.Computer or DeviceKind.Printer or DeviceKind.Server) ||
            !DhcpLeases.Valid(d.DhcpLease, lab.LabTime))))
            throw new InvalidDataException("Lab contains an invalid DHCP client lease.");
        if(lab.Devices.Sum(d=>(long)(d.Server.WebImage?.Bgra.Length??0))>WebImage.MaxLabBytes)
            throw new InvalidDataException("This lab can hold up to 2 MiB of decoded image pixels.");
        var ids = lab.Devices.Select(d => d.Id).ToHashSet();
        if (ids.Count != lab.Devices.Count || lab.Devices.Select(d => d.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != lab.Devices.Count)
            throw new InvalidDataException("Duplicate device ID or name.");
        var pcIds=lab.Devices.Where(d=>d.Kind==DeviceKind.Computer).Select(d=>d.Id).ToHashSet();
        if (lab.Devices.Any(d=>d.Server.Mail is { } mail && mail.Mailboxes.Any(b=>!pcIds.Contains(b.PcId))))
            throw new InvalidDataException("A lab mailbox is not assigned to a valid PC.");
        var routers=lab.Devices.Where(d=>d.Kind==DeviceKind.Router).Select(d=>d.Id).ToHashSet();
        var switches=lab.Devices.Where(d=>d.Kind==DeviceKind.Switch).Select(d=>d.Id).ToHashSet();
        if (lab.Links.Any(l => l is null || l.Id == Guid.Empty || l.Timing is { } timing && !timing.IsValid || l.A == l.B || !ids.Contains(l.A) || !ids.Contains(l.B) || !ValidPort(l.PortA,routers.Contains(l.A),switches.Contains(l.A)) || !ValidPort(l.PortB,routers.Contains(l.B),switches.Contains(l.B))) ||
            lab.Links.Select(l => l.Id).Distinct().Count() != lab.Links.Count ||
            // Only switch pairs may have parallel cables (EtherChannel members), and at most EtherChannel.MaxMembers of them.
            lab.Links.GroupBy(l => l.A.CompareTo(l.B) <= 0 ? (l.A,l.B) : (l.B,l.A)).Any(g => g.Count() > 1 &&
                (g.Count() > EtherChannel.MaxMembers || !switches.Contains(g.Key.Item1) || !switches.Contains(g.Key.Item2))) ||
            lab.Devices.Any(d => !EtherChannel.ValidPorts(lab.Links.Where(l => l.Has(d.Id)).Select(l => (l.At(d.Id).ChannelGroup,l.At(d.Id).ChannelMode)),d.Kind == DeviceKind.Switch)) ||
            lab.Devices.Any(d => !d.IsGateway && d.Kind != DeviceKind.Switch && lab.Links.Count(l => l.Has(d.Id)) > 1) ||
            lab.Events.Any(e => e is null || e.Source is null || e.Message is null))
            throw new InvalidDataException("Lab contains an invalid cable or log entry.");
        if (!Syslog.ValidMessages(lab)) throw new InvalidDataException("Lab contains an invalid Syslog message.");
        if (!LabBuilder.Valid(lab.CustomExercise)) throw new InvalidDataException("Lab contains an invalid custom exercise.");
        if (!WorkstationFiles.ValidLab(lab)) throw new InvalidDataException("Lab contains an invalid simulated disk.");
        if (!TicketDesk.Valid(lab.Tickets))
            throw new InvalidDataException("Lab contains an invalid ticket.");
        return lab;
    }
    static bool ValidPort(Port? p,bool router,bool bridge) => p is not null && p.AccessVlan is >= 1 and <= 4094 &&
        SpanningTree.ValidPortCost(p.StpCost) && SpanningTree.ValidPortPriority(p.StpPriority) && (bridge || p.StpCost is null && p.StpPriority is null) && p.TaggedVlans is not null && p.TaggedVlans.All(v => v is >= 1 and <= 4094) && PortSecurity.Valid(p.SecurePort,p.SecureMaximum,p.SecureViolation,p.SecureMacs,p.TaggedVlans.Count>0,p.ChannelGroup,bridge) && DhcpSnooping.ValidTrust(p.SnoopingTrust,bridge) && p.Network is not null && ValidAddress(p.Network) && (router || p.Network.DhcpHelper is null && p.Network.Vrrp is null && RouterAcl.Unbound(p.Network)) && OspfInterface.Valid(p.Ospf) && (router || p.Ospf is null) && Nat.ValidRole(p.Nat) && (router || p.Nat is null) &&
        (p.Subinterfaces is null || router && p.Subinterfaces.Count<=VlanSubinterface.MaxPerPort &&
         p.Subinterfaces.All(s=>s is not null && s.Vlan is >=1 and <=4094 && s.Network is not null && ValidTaggedAddress(s.Network) && OspfInterface.Valid(s.Ospf) && Nat.ValidRole(s.Nat)) &&
         p.Subinterfaces.Select(s=>s.Vlan).Distinct().Count()==p.Subinterfaces.Count);
    static bool ValidTaggedAddress(Addressing a)
    {
        static bool OptionalIp(string text,System.Net.Sockets.AddressFamily family) =>
            text.Length==0 || IpMath.Parse(text,out var ip) && ip.AddressFamily==family;
        return ValidAddress(a) &&
            OptionalIp(a.IPv4,System.Net.Sockets.AddressFamily.InterNetwork) &&
            OptionalIp(a.Gateway4,System.Net.Sockets.AddressFamily.InterNetwork) &&
            OptionalIp(a.IPv6,System.Net.Sockets.AddressFamily.InterNetworkV6) &&
            OptionalIp(a.Gateway6,System.Net.Sockets.AddressFamily.InterNetworkV6) &&
            (a.Dns.Length==0 || IpMath.Parse(a.Dns,out _));
    }
    static bool ValidAddress(Addressing a) => a.IPv4 is not null && a.IPv6 is not null && a.Gateway4 is not null && a.Gateway6 is not null && a.Dns is not null && a.Prefix4 is >= 0 and <= 32 && a.Prefix6 is >= 0 and <= 128 && Addressing.ValidDhcpHelper(a.DhcpHelper) && RouterAcl.ValidBinding(a) && Vrrp.Valid(a.Vrrp);
    /// <summary>The top-level SchemaVersion, read before the full lab so a newer file gets an update message instead of a field error. Null when absent or unreadable.</summary>
    static int? SchemaOf(string text)
    {
        try
        {
            using var doc = JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth = 64 });
            return doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("SchemaVersion", out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) ? n : null;
        }
        catch (JsonException) { return null; }
    }
    public static LabState Read(string path)
    {
        if (new FileInfo(path).Length > 4_000_000) throw new InvalidDataException("Lab exceeds the 4 MB limit.");
        return Decode(File.ReadAllText(path));
    }
    public static void Write(string path, LabState lab)
    {
        // Writing a file keeps the time that passed while the lab was open.
        lab.Clock.Commit();
        var data = Encode(lab);
        if (System.Text.Encoding.UTF8.GetByteCount(data) > 4_000_000) throw new InvalidDataException("Lab exceeds the 4 MB limit.");
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { File.WriteAllText(temp, data); File.Move(temp, path, true); }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    /// <summary>Writes a lab to a file that must not exist yet, and never replaces one that appears while writing. The data goes
    /// to a temporary file beside the destination, then a rename without overwrite publishes it. That final rename is the
    /// guarantee: on Windows MoveFileEx without REPLACE_EXISTING, on Unix a hard link, both of which fail if the destination
    /// exists. Any early existence check by a caller is only a friendlier message. The temporary file is always removed.</summary>
    public static void WriteNew(string path, LabState lab, string existsMessage = "That file already exists. Choose a new name.") =>
        WriteNew(path, lab, existsMessage, null);

    // beforeCommit runs after the temporary file is complete and before the rename: tests use it to create a competing file.
    internal static void WriteNew(string path, LabState lab, string existsMessage, Action? beforeCommit)
    {
        var data = Encode(lab);
        if (System.Text.Encoding.UTF8.GetByteCount(data) > 4_000_000) throw new InvalidDataException("Lab exceeds the 4 MB limit.");
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, data);
            beforeCommit?.Invoke();
            try { File.Move(temp, path, false); }
            catch (IOException) when (File.Exists(path) || Directory.Exists(path)) { throw new InvalidOperationException(existsMessage); }
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
