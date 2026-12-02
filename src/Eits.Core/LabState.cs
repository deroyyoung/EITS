using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Eits.Core;

public enum DeviceKind { Router, Switch, Firewall, Server, Computer, Printer }
public enum Traffic { Icmp, Dns, Dhcp, Directory, Smb, Http, Smtp, Pop3 }
public record Addressing
{
    public string IPv4 { get; set; } = "";
    public int Prefix4 { get; set; } = 24;
    public string Gateway4 { get; set; } = "";
    public string IPv6 { get; set; } = "";
    public int Prefix6 { get; set; } = 64;
    public string Gateway6 { get; set; } = "";
    public string Dns { get; set; } = "";
    public string Ip(bool v6) => v6 ? IPv6 : IPv4;
    public int Prefix(bool v6) => v6 ? Prefix6 : Prefix4;
    public string Gateway(bool v6) => v6 ? Gateway6 : Gateway4;
}
public sealed class Device
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    [JsonRequired] public DeviceKind Kind { get; init; }
    public double X { get; set; }
    public double Y { get; set; }
    public bool Online { get; set; } = true;
    public Addressing Network { get; set; } = new();
    public List<StaticRoute> Routes { get; set; } = [];
    public List<FirewallRule> Rules { get; set; } = [];
    public ServerRoles Server { get; set; } = new();
    public string Domain { get; set; } = "";
    [JsonIgnore] public string SignedIn { get; set; } = "";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<LabFile>? LocalFiles { get; set; }
    [JsonIgnore] public Guid DesktopSessionId { get; internal set; }
    [JsonIgnore] public LocalPcRole LocalRole { get; internal set; }
    [JsonIgnore] public string WorkingFolder { get; internal set; } = WorkstationFiles.Root;
    [JsonIgnore] public bool IsGateway => Kind is DeviceKind.Router or DeviceKind.Firewall;
}
public sealed class Port
{
    public bool Enabled { get; set; } = true;
    public int AccessVlan { get; set; } = 1;
    public List<int> TaggedVlans { get; set; } = [];
    public Addressing Network { get; set; } = new();
}
public sealed class Link
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid A { get; init; }
    public Guid B { get; init; }
    public Port PortA { get; set; } = new();
    public Port PortB { get; set; } = new();
    public bool Enabled { get; set; } = true;
    public Guid Other(Guid id) => A == id ? B : A;
    public Port At(Guid id) => A == id ? PortA : PortB;
    public bool Has(Guid id) => A == id || B == id;
}
public record StaticRoute(string Network, string NextHop);
public record FirewallRule(string Source, string Destination, Traffic? Protocol, bool Allow);
public record LabEvent(DateTimeOffset Time, string Source, string Message)
{
    public override string ToString() => $"{Time.ToLocalTime():HH:mm:ss}  {Source}  {Message}";
}
public sealed class LabState
{
    public int SchemaVersion { get; init; } = 1;
    public string Name { get; set; } = "Untitled lab";
    public string Exercise { get; set; } = "";
    public List<Device> Devices { get; set; } = [];
    public List<Link> Links { get; set; } = [];
    public List<LabEvent> Events { get; set; } = [];
    /// <summary>Lab-local help desk queue; omitted from the file until the first ticket is opened.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<LabTicket>? Tickets { get; set; }
    [JsonIgnore] public int Revision { get; private set; }
    public Device? Find(string name) => Devices.FirstOrDefault(d => d.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
    public Device Get(Guid id) => Devices.First(d => d.Id == id);
    public Device Add(DeviceKind kind, double x, double y)
    {
        var prefix = kind switch { DeviceKind.Server => "SRV", DeviceKind.Computer => "PC", DeviceKind.Switch => "SW", DeviceKind.Router => "RTR", DeviceKind.Firewall => "FW", _ => "PRN" };
        var i = 1;
        while (Find($"{prefix}{i:00}") is not null) i++;
        var device = new Device { Kind = kind, Name = $"{prefix}{i:00}", X = x, Y = y };
        Devices.Add(device);
        Log("Topology", $"Added {device.Name}.");
        return device;
    }
    public Link Connect(Device a, Device b)
    {
        if (a.Id == b.Id || !Devices.Contains(a) || !Devices.Contains(b) || Links.Any(l => l.Has(a.Id) && l.Has(b.Id)))
            throw new InvalidOperationException("Choose two different devices without an existing cable.");
        if (new[] { a, b }.Any(d => !d.IsGateway && d.Kind != DeviceKind.Switch && Links.Any(l => l.Has(d.Id))))
            throw new InvalidOperationException("Endpoints in this release have one network interface. Use a switch.");
        var link = new Link { A = a.Id, B = b.Id };
        Links.Add(link);
        Log("Topology", $"Cabled {a.Name} to {b.Name}.");
        return link;
    }
    public void Log(string source, string message)
    {
        Events.Add(new LabEvent(DateTimeOffset.Now, source, message));
        if (Events.Count > 300) Events.RemoveRange(0, Events.Count - 300);
        Revision++;
    }
    public void Touch() => Revision++;
}

public static class IpMath
{
    public static bool Parse(string text, out IPAddress ip)
    {
        ip = IPAddress.None;
        if (string.IsNullOrWhiteSpace(text) || text.Contains('%') || !IPAddress.TryParse(text, out var value) || value.IsIPv4MappedToIPv6) return false;
        if (value.AddressFamily == AddressFamily.InterNetwork && (text.Split('.').Length != 4 || text != value.ToString())) return false;
        ip = value;
        return true;
    }
    public static bool Matches(IPAddress ip, IPAddress network, int bits)
    {
        if (ip.AddressFamily != network.AddressFamily) return false;
        var a = ip.GetAddressBytes(); var b = network.GetAddressBytes();
        if (bits < 0 || bits > a.Length * 8) return false;
        for (int i = 0; i < bits; i++)
            if ((a[i / 8] & (128 >> (i % 8))) != (b[i / 8] & (128 >> (i % 8)))) return false;
        return true;
    }
    public static IPAddress FirstAddress(IPAddress ip, int bits)
    {
        var bytes = ip.GetAddressBytes();
        if (bits < 0 || bits > bytes.Length * 8) throw new ArgumentOutOfRangeException(nameof(bits));
        for (var i = bits; i < bytes.Length * 8; i++) bytes[i / 8] &= (byte)~(128 >> (i % 8));
        return new IPAddress(bytes);
    }
    public static bool Cidr(string value, out IPAddress network, out int bits)
    {
        var parts = value.Split('/');
        network = IPAddress.None; bits = 0;
        return parts.Length == 2 && Parse(parts[0], out network) && int.TryParse(parts[1], out bits)
            && bits >= 0 && bits <= (network.AddressFamily == AddressFamily.InterNetwork ? 32 : 128);
    }
}
