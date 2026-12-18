using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Eits.Core;

public enum DeviceKind { Router, Switch, Firewall, Server, Computer, Printer }
public enum Traffic { Icmp, Dns, Dhcp, Directory, Smb, Http, Smtp, Pop3, Ntp, Syslog, Snmp }
public record Addressing
{
    public string IPv4 { get; set; } = "";
    public int Prefix4 { get; set; } = 24;
    public string Gateway4 { get; set; } = "";
    public string IPv6 { get; set; } = "";
    public int Prefix6 { get; set; } = 64;
    public string Gateway6 { get; set; } = "";
    public string Dns { get; set; } = "";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DhcpHelper { get; set; }
    /// <summary>Router only: the named IPv4 access list applied to traffic arriving on this interface.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AclIn { get; set; }
    /// <summary>Router only: the named IPv4 access list applied to traffic the router forwards out of this interface.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AclOut { get; set; }
    /// <summary>Router only: VRRP groups on this interface; null when none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<VrrpGroup>? Vrrp { get; set; }
    /// <summary>A copy that does not share the VRRP group list.</summary>
    public Addressing Copy() => this with { Vrrp = Vrrp?.ToList() };
    internal static bool ValidDhcpHelper(string? value)=>value is null ||
        IpMath.Parse(value,out var ip) && ip.AddressFamily==AddressFamily.InterNetwork &&
        ip.GetAddressBytes()[0] is >0 and <224 && !IPAddress.IsLoopback(ip);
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
    bool online = true;
    public bool Online { get => online; set { if (value && !online) Boots++; online = value; } }
    /// <summary>How many times this device has been powered back on since the lab opened; runtime only.</summary>
    [JsonIgnore] internal int Boots { get; private set; }
    public Addressing Network { get; set; } = new();
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DeviceConfig? StartupConfig { get; set; }
    public List<StaticRoute> Routes { get; set; } = [];
    /// <summary>Switch spanning-tree bridge priority; null means the default 32768.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? BridgePriority { get; set; }
    /// <summary>Router OSPF process (single-area OSPFv2); null when OSPF is not configured.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public OspfProcess? Ospf { get; set; }
    /// <summary>Router static 1:1 NAT entries (ip nat inside source static); null when none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<NatStatic>? NatStatics { get; set; }
    /// <summary>Router PAT / NAT overload (ip nat inside source list &lt;acl&gt; interface &lt;port&gt; overload); null when none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NatOverload? NatOverload { get; set; }
    /// <summary>Switch global <c>ip dhcp snooping</c>: true when on; null when off.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? DhcpSnooping { get; set; }
    /// <summary>VLANs listed with <c>ip dhcp snooping vlan</c>; null when none. Snooping acts only when it is also on globally.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<int>? SnoopingVlans { get; set; }
    public List<FirewallRule> Rules { get; set; } = [];
    /// <summary>Firewall only: when true, outbound permitted TCP/UDP flows automatically allow matching established return traffic; null means stateless.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? StatefulFirewall { get; set; }
    /// <summary>Router named IPv4 access lists; null when none are defined.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<AccessList>? AccessLists { get; set; }
    /// <summary>Router NTP servers and master stratum; null when NTP is not configured.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NtpSettings? Ntp { get; set; }
    /// <summary>Router Syslog collectors and trap level; null when logging is not configured.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SyslogSettings? Logging { get; set; }
    /// <summary>Router read-only SNMP communities, contact and location; null when the agent is not configured.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SnmpSettings? Snmp { get; set; }
    public ServerRoles Server { get; set; } = new();
    /// <summary>PC, printer or server: the timed DHCP lease behind its IPv4 address; null when it has none. See <see cref="DhcpLeases"/>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DhcpClientLease? DhcpLease { get; set; }
    public string Domain { get; set; } = "";
    [JsonIgnore] public string SignedIn { get; set; } = "";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public List<LabFile>? LocalFiles { get; set; }
    [JsonIgnore] public Guid DesktopSessionId { get; internal set; }
    [JsonIgnore] public LocalPcRole LocalRole { get; internal set; }
    [JsonIgnore] public string WorkingFolder { get; internal set; } = WorkstationFiles.Root;
    [JsonIgnore] public bool IsGateway => Kind is DeviceKind.Router or DeviceKind.Firewall;
}
public sealed class VlanSubinterface
{
    public const int MaxPerPort = 128;
    public int Vlan { get; init; }
    public bool Enabled { get; set; } = true;
    public Addressing Network { get; set; } = new();
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public OspfInterface? Ospf { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NatRole? Nat { get; set; }
}
public sealed class Port
{
    public bool Enabled { get; set; } = true;
    public int AccessVlan { get; set; } = 1;
    public List<int> TaggedVlans { get; set; } = [];
    /// <summary>Switch-port EtherChannel group (1-64); null when the port is not in a port-channel.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ChannelGroup { get; set; }
    /// <summary>How the port joins <see cref="ChannelGroup"/>; set exactly when the group is.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ChannelMode? ChannelMode { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<VlanSubinterface>? Subinterfaces { get; set; }
    public Addressing Network { get; set; } = new();
    /// <summary>Switch-port spanning-tree path cost; null means the 1 Gb/s default 20000.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? StpCost { get; set; }
    /// <summary>Switch-port spanning-tree priority; null means the default 128.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? StpPriority { get; set; }
    /// <summary>Switch-port security: true when enabled; null when off. Needs an access port outside any port-channel.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? SecurePort { get; set; }
    /// <summary>Most secure MAC addresses the port accepts (1-64); null means 1.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? SecureMaximum { get; set; }
    /// <summary>What a port-security violation does; null means shutdown.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SecurityViolation? SecureViolation { get; set; }
    /// <summary>Statically configured secure MACs, in the dashed upper-case form ipconfig shows; null when none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? SecureMacs { get; set; }
    /// <summary>Router-port OSPF cost, timers and passive setting; null uses the defaults.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public OspfInterface? Ospf { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NatRole? Nat { get; set; }
    /// <summary>Switch port <c>ip dhcp snooping trust</c>: true when trusted; null means untrusted.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? SnoopingTrust { get; set; }
}
public sealed class Link
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid A { get; init; }
    public Guid B { get; init; }
    public Port PortA { get; set; } = new();
    public Port PortB { get; set; } = new();
    public bool Enabled { get; set; } = true;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public LinkTimingProfile? Timing { get; set; }
    public Guid Other(Guid id) => A == id ? B : A;
    public Port At(Guid id) => A == id ? PortA : PortB;
    public bool Has(Guid id) => A == id || B == id;
}
public record StaticRoute(string Network, string NextHop);
public record FirewallRule(
    string Source,
    string Destination,
    Traffic? Protocol,
    bool Allow,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] TransportProtocol? Transport = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Port = null);
public record LabEvent(DateTimeOffset Time, string Source, string Message)
{
    public override string ToString() => $"{Time.ToLocalTime():HH:mm:ss}  {Source}  {Message}";
}
public sealed class LabState
{
    public int SchemaVersion { get; init; } = 1;
    public string Name { get; set; } = "Untitled lab";
    public string Exercise { get; set; } = "";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public CustomLab? CustomExercise { get; set; }
    public List<Device> Devices { get; set; } = [];
    public List<Link> Links { get; set; } = [];
    public List<LabEvent> Events { get; set; } = [];
    /// <summary>The lab reference time when the lab was last saved; see <see cref="LabClock"/>.</summary>
    [JsonIgnore] public DateTimeOffset LabTime { get => Clock.Saved; set => Clock.Reset(value); }
    /// <summary>
    /// LabTime as written to the file. It is written only when something in the lab depends on it: a router with NTP,
    /// Syslog or SNMP settings (running or startup), collected Syslog messages, or timed DHCP leases. A lab without these features saves
    /// exactly as before, and opens at <see cref="LabClock.Epoch"/>.
    /// </summary>
    [JsonInclude, JsonPropertyName("LabTime"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    internal DateTimeOffset? SavedLabTime
    {
        get => UsesLabTime ? Clock.Saved : null;
        set => Clock.Reset(value ?? throw new InvalidDataException("Lab time must be a date and time."));
    }
    bool UsesLabTime => Syslog is { Count: > 0 } || Devices.Any(d => d.Ntp is not null || d.Logging is not null || d.Snmp is not null
        || d.StartupConfig is { } c && (c.Ntp is not null || c.Logging is not null || c.Snmp is not null)
        || d.DhcpLease is not null || d.Server.DhcpScopes.Any(s => s.LeaseMinutes is not null));
    [JsonIgnore] public LabClock Clock { get; } = new();
    /// <summary>How far each router's own clock (from clock set) is from the lab time; runtime only, like an unsaved clock.</summary>
    [JsonIgnore] internal Dictionary<Guid, (TimeSpan Offset, int Boot)> ClockOffsets { get; } = [];
    /// <summary>Messages lab servers collected over Syslog; omitted from the file until the first one arrives.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<SyslogMessage>? Syslog { get; set; }
    /// <summary>Each router's local log buffer and per-collector counters; runtime only.</summary>
    [JsonIgnore] internal Dictionary<Guid, Eits.Core.Syslog.Runtime> SyslogStates { get; } = [];
    /// <summary>Each router's SNMP ifIndex for the router end of each cable, kept until it reinitializes; runtime only.</summary>
    [JsonIgnore] internal Dictionary<Guid, (int Boot, Dictionary<Guid, int> Map)> IfIndexes { get; } = [];
    /// <summary>Lab-local help desk queue; omitted from the file until the first ticket is opened.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<LabTicket>? Tickets { get; set; }
    [JsonIgnore] internal ArpCache LearnedArp { get; } = new();
    /// <summary>Port-security runtime state (learned MACs, violation counts, err-disabled ports); never saved.</summary>
    [JsonIgnore] internal Dictionary<(Guid Switch, Guid Cable), PortSecurity.State> SecureStates { get; } = [];
    /// <summary>Runtime ACL match counters, keyed by router, list name (upper case) and sequence number.</summary>
    [JsonIgnore] internal Dictionary<(Guid Router, string List, int Sequence), long> AclMatches { get; } = [];
    /// <summary>DHCP snooping bindings learned from acknowledged leases; never saved, like a switch without a binding database.</summary>
    [JsonIgnore] internal List<DhcpSnooping.Binding> SnoopingBindings { get; } = [];
    /// <summary>Runtime VRRP masters per group and virtual address (one per segment), so a master keeps its role without preemption.</summary>
    [JsonIgnore] internal Dictionary<(int Group, string Address), HashSet<(Guid Router, Guid Cable, int? Vlan)>> VrrpMasters { get; } = [];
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
        // Two switches may share up to EtherChannel.MaxMembers parallel cables so they can be bundled; any other pair gets one cable.
        var existing = Links.Count(l => l.Has(a.Id) && l.Has(b.Id));
        bool bridges = a.Kind == DeviceKind.Switch && b.Kind == DeviceKind.Switch;
        if (a.Id == b.Id || !Devices.Contains(a) || !Devices.Contains(b) || existing > 0 && !bridges)
            throw new InvalidOperationException("Choose two different devices without an existing cable.");
        if (existing >= EtherChannel.MaxMembers)
            throw new InvalidOperationException($"Two switches can share at most {EtherChannel.MaxMembers} cables.");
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
    public static bool TryIPv4Prefix(string text,out int prefix)
    {
        prefix=0;
        if(text.StartsWith('/'))text=text[1..];
        if(int.TryParse(text,System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out var bits))
        {
            if(bits is <0 or >32)return false;
            prefix=bits;return true;
        }
        if(!Parse(text,out var mask)||mask.AddressFamily!=AddressFamily.InterNetwork)return false;
        int count=0;bool zero=false;
        foreach(byte b in mask.GetAddressBytes())
            for(int bit=7;bit>=0;bit--)
                if((b&(1<<bit))==0)zero=true;
                else if(zero)return false;
                else count++;
        prefix=count;return true;
    }

    public static string IPv4Mask(int prefix)
    {
        if(prefix is <0 or >32)throw new ArgumentOutOfRangeException(nameof(prefix));
        uint bits=prefix==0?0:uint.MaxValue<<(32-prefix);
        return new IPAddress(new[]{(byte)(bits>>24),(byte)(bits>>16),(byte)(bits>>8),(byte)bits}).ToString();
    }
    public static bool Cidr(string value, out IPAddress network, out int bits)
    {
        var parts = value.Split('/');
        network = IPAddress.None; bits = 0;
        return parts.Length == 2 && Parse(parts[0], out network) && int.TryParse(parts[1], out bits)
            && bits >= 0 && bits <= (network.AddressFamily == AddressFamily.InterNetwork ? 32 : 128);
    }
}
