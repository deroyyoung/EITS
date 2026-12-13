using System.Net;
using System.Net.Sockets;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Eits.Core;

/// <summary>One named IPv4 access list on a lab router.</summary>
public sealed class AccessList
{
    public string Name { get; set; } = "";
    public List<AclEntry> Entries { get; set; } = [];
}

/// <param name="Source">IPv4 network in CIDR form; 0.0.0.0/0 is any and a /32 is one host.</param>
/// <param name="Destination">IPv4 network in CIDR form, as for <paramref name="Source"/>.</param>
public sealed record AclEntry(
    int Sequence,
    bool Permit,
    string Source,
    string Destination,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] TransportProtocol? Transport = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Port = null);

/// <summary>
/// Simulated router interface access lists. Evaluates named IPv4 lists against lab packets and keeps match counters.
/// It reads and edits only lab state; nothing here touches the host or a real network.
/// </summary>
/// <remarks>
/// Modeled on Cisco IOS named extended IP access lists: <c>ip access-list extended</c>, sequenced
/// <c>permit</c>/<c>deny</c> <c>ip|tcp|udp</c> entries (with optional <c>eq &lt;port&gt;</c> for tcp/udp)
/// checked top-down with first match, an implicit deny at the end, <c>ip access-group &lt;name&gt; in|out</c>,
/// an applied list that is not defined or has no entries permitting everything, and outbound lists not filtering
/// traffic the router itself sends.
/// Simplified: contiguous wildcard masks only, no numbered or standard lists, <c>remark</c>, <c>log</c>,
/// object groups, time ranges or IPv6 lists. DHCP client broadcasts to a relay are not filtered.
/// </remarks>
public sealed partial class RouterAcl(LabState lab)
{
    public const int MaxLists = 32;
    public const int MaxEntries = 64;
    public const int MaxSequence = 2147483647;
    public const int Step = 10;

    [GeneratedRegex("^[A-Za-z][A-Za-z0-9_-]{0,31}$")]
    private static partial Regex NamePattern();
    public static bool ValidName(string? name) => name is not null && NamePattern().IsMatch(name);

    static bool ValidNetwork(string? cidr) =>
        cidr is not null && IpMath.Cidr(cidr, out var net, out var bits) && net.AddressFamily == AddressFamily.InterNetwork &&
        IpMath.FirstAddress(net, bits).Equals(net) && cidr == $"{net}/{bits}";

    /// <summary>Checks a device's saved lists: routers only, unique names, bounded, sorted unique sequences, canonical networks.</summary>
    public static bool Valid(List<AccessList>? lists, bool router) =>
        lists is null || router && lists.Count is >= 1 and <= MaxLists &&
        lists.All(l => l is not null && ValidName(l.Name) && l.Entries is { Count: <= MaxEntries } &&
            l.Entries.All(e => e is not null && e.Sequence is >= 1 and <= MaxSequence && ValidNetwork(e.Source) && ValidNetwork(e.Destination) &&
                (e.Port is null || (e.Transport is not null && e.Port is >= 1 and <= 65535))) &&
            l.Entries.Zip(l.Entries.Skip(1)).All(p => p.First.Sequence < p.Second.Sequence)) &&
        lists.Select(l => l.Name.ToUpperInvariant()).Distinct().Count() == lists.Count;
    /// <summary>An interface binding is a list name or nothing; whether the list exists is checked when traffic arrives.</summary>
    public static bool ValidBinding(Addressing a) =>
        (a.AclIn is null || ValidName(a.AclIn)) && (a.AclOut is null || ValidName(a.AclOut));
    public static bool Unbound(Addressing a) => a.AclIn is null && a.AclOut is null;

    public static List<AccessList>? Clone(List<AccessList>? lists) =>
        lists?.Select(l => new AccessList { Name = l.Name, Entries = [.. l.Entries] }).ToList();

    public static AccessList? Find(Device router, string name) =>
        router.AccessLists?.FirstOrDefault(l => l.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Parses one IOS address operand at <paramref name="at"/>: any, host A.B.C.D, A.B.C.D/len or A.B.C.D wildcard.</summary>
    public static string ParseAddress(IReadOnlyList<string> tokens, ref int at)
    {
        const string help = "Use any, host A.B.C.D, A.B.C.D/len or A.B.C.D with a wildcard such as 0.0.0.255.";
        if (at >= tokens.Count) throw new InvalidOperationException(help);
        var first = tokens[at++];
        if (first == "any") return "0.0.0.0/0";
        if (first == "host")
        {
            if (at >= tokens.Count) throw new InvalidOperationException(help);
            return $"{IPv4(tokens[at++], help)}/32";
        }
        if (first.Contains('/'))
        {
            var parts = first.Split('/');
            if (parts.Length != 2 || !int.TryParse(parts[1], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var len) || len is < 0 or > 32)
                throw new InvalidOperationException(help);
            return $"{IpMath.FirstAddress(IPv4(parts[0], help), len)}/{len}";
        }
        var ip = IPv4(first, help);
        if (at >= tokens.Count) throw new InvalidOperationException(help);
        var wildcard = IPv4(tokens[at++], help).GetAddressBytes();
        var mask = new IPAddress(wildcard.Select(b => (byte)~b).ToArray()).ToString();
        if (!IpMath.TryIPv4Prefix(mask, out var bits))
            throw new InvalidOperationException("Use a contiguous wildcard mask such as 0.0.0.255; discontiguous masks are not simulated.");
        return $"{IpMath.FirstAddress(ip, bits)}/{bits}";
    }
    static IPAddress IPv4(string text, string help) =>
        IpMath.Parse(text, out var ip) && ip.AddressFamily == AddressFamily.InterNetwork ? ip : throw new InvalidOperationException(help);

    /// <summary>IOS display of a CIDR operand: any, host A.B.C.D, or network and wildcard.</summary>
    public static string Show(string cidr)
    {
        IpMath.Cidr(cidr, out var net, out var bits);
        if (bits == 0) return "any";
        if (bits == 32) return $"host {net}";
        var wildcard = IPAddress.Parse(IpMath.IPv4Mask(bits)).GetAddressBytes().Select(b => (byte)~b).ToArray();
        return $"{net} {new IPAddress(wildcard)}";
    }
    public static int ParsePort(string token)
    {
        if (int.TryParse(token, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var port) && port is >= 1 and <= 65535)
            return port;
        return token.ToLowerInvariant() switch
        {
            "ssh" => 22,
            "telnet" => 23,
            "smtp" => 25,
            "dns" or "domain" => 53,
            "www" or "http" => 80,
            "kerberos" => 88,
            "pop3" => 110,
            "ntp" => 123,
            "snmp" => 161,
            "ldap" => 389,
            "https" => 443,
            "smb" => 445,
            "syslog" => 514,
            _ => throw new InvalidOperationException("Use a port number from 1 to 65535 or a well-known name (www, http, https, dns, smtp, pop3, ntp, snmp, syslog, smb, ldap, ssh).")
        };
    }

    public static string Show(AclEntry e)
    {
        var proto = e.Transport is { } t ? t.ToString().ToLowerInvariant() : "ip";
        var port = e.Port is int p ? $" eq {p}" : "";
        return $"{e.Sequence} {(e.Permit ? "permit" : "deny")} {proto} {Show(e.Source)} {Show(e.Destination)}{port}";
    }

    static bool Covers(string cidr, IPAddress ip) =>
        IpMath.Cidr(cidr, out var net, out var bits) && IpMath.Matches(ip, net, bits);

    /// <summary>
    /// Applies the list bound to <paramref name="iface"/> in one direction to an IPv4 packet. Returns why it was dropped, or null
    /// when it passes. Adds a trace line whenever a list is consulted. Counters change only when <paramref name="commit"/> is set,
    /// so checks and graders stay read-only.
    /// </summary>
    public string? Check(NetworkEngine.Interface iface, string adapter, bool inbound, IPAddress source, IPAddress destination, bool commit, List<string> trace, TransportFilter? transport = null)
    {
        var router = iface.Device;
        if (router.Kind != DeviceKind.Router || source.AddressFamily != AddressFamily.InterNetwork) return null;
        var name = inbound ? iface.Address.AclIn : iface.Address.AclOut;
        if (name is null) return null;
        var where = $"{router.Name} {adapter} {(inbound ? "in" : "out")}";
        if (Find(router, name) is not { } list)
        {
            trace.Add($"{where}: access list {name} is not defined, so traffic is permitted.");
            return null;
        }
        // IOS treats an applied list with no entries like an undefined one: the implicit deny needs at least one entry.
        if (list.Entries.Count == 0)
        {
            trace.Add($"{where}: access list {list.Name} has no entries, so traffic is permitted.");
            return null;
        }
        var hit = list.Entries.FirstOrDefault(e =>
            (e.Transport is null || (transport is { } tf && e.Transport == tf.Protocol)) &&
            (e.Port is null || (transport is { } tp && (e.Port == tp.DestinationPort || e.Port == tp.SourcePort))) &&
            Covers(e.Source, source) && Covers(e.Destination, destination));
        if (hit is not null && commit)
        {
            var key = (router.Id, list.Name.ToUpperInvariant(), hit.Sequence);
            lab.AclMatches[key] = lab.AclMatches.GetValueOrDefault(key) + 1;
        }
        var what = hit is null ? "implicit deny" : $"line {Show(hit)}";
        if (hit?.Permit == true)
        {
            trace.Add($"{where}: access list {list.Name} permitted {source} → {destination} ({what}).");
            return null;
        }
        var dropped = $"{where}: access list {list.Name} denied {source} → {destination} ({what}).";
        trace.Add(dropped);
        return dropped;
    }

    public long Matches(Device router, AccessList list, AclEntry entry) =>
        lab.AclMatches.GetValueOrDefault((router.Id, list.Name.ToUpperInvariant(), entry.Sequence));
    public void ClearCounters(Device router, string? name = null)
    {
        foreach (var key in lab.AclMatches.Keys.Where(k => k.Router == router.Id && (name is null || k.List == name.ToUpperInvariant())).ToArray())
            lab.AclMatches.Remove(key);
    }
}
