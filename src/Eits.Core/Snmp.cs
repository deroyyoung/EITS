namespace Eits.Core;

/// <summary>Saved read-only SNMP agent settings on a lab router.</summary>
public sealed class SnmpSettings
{
    public const int MaxCommunities = 4;
    public const int MaxText = 255;
    /// <summary>Read-only community strings; case-sensitive, as on a real agent.</summary>
    public List<string> Communities { get; set; } = [];
    public string? Contact { get; set; }
    public string? Location { get; set; }
    internal SnmpSettings Clone() => new() { Communities = [.. Communities], Contact = Contact, Location = Location };
}

/// <summary>
/// Read-only SNMPv2c (RFC 3416 GET and GETNEXT-based walk) between a lab PC or server and a lab router. A request and its
/// response take the simulated path both ways, so routes, cables, port security and firewall rules for <c>Snmp</c> apply.
/// A router answers only when one of its <c>snmp-server community … ro</c> strings matches exactly; otherwise the request
/// times out, as a real agent drops it. The agent serves the MIB-2 system group (RFC 3418) and the interface table's
/// descriptions and administrative and operational status (RFC 2863). Simplifications: no SET, traps, SNMPv1 or SNMPv3,
/// no sysUpTime and no interface counters until the simulator models elapsed uptime and traffic volume.
/// </summary>
public sealed class Snmp(LabState lab)
{
    public sealed record Variable(string Oid, string Name, string Type, string Value);
    public sealed record Reply(bool Answered, string Error, IReadOnlyList<Variable> Variables);
    const string SystemDescription = "EITS simulated router";

    public static bool Valid(DeviceKind kind, SnmpSettings? s) => s is null ||
        kind == DeviceKind.Router && s.Communities is { Count: <= SnmpSettings.MaxCommunities } c &&
        (c.Count > 0 || s.Contact is not null || s.Location is not null) &&
        c.All(ValidCommunity) && c.Distinct(StringComparer.Ordinal).Count() == c.Count &&
        (s.Contact is null || ValidText(s.Contact)) && (s.Location is null || ValidText(s.Location));
    public static bool ValidCommunity(string? text) => text is { Length: >= 1 and <= 32 } && text.All(c => c is > ' ' and <= '~');
    public static bool ValidText(string? text) => text is { Length: >= 1 and <= SnmpSettings.MaxText } && text.All(c => c is >= ' ' and <= '~');

    /// <summary>Every object the router serves, in OID order.</summary>
    public IReadOnlyList<Variable> Objects(Device router)
    {
        var settings = router.Snmp;
        var list = new List<Variable>
        {
            new("1.3.6.1.2.1.1.1.0", "SNMPv2-MIB::sysDescr.0", "STRING", SystemDescription),
            new("1.3.6.1.2.1.1.4.0", "SNMPv2-MIB::sysContact.0", "STRING", settings?.Contact ?? ""),
            new("1.3.6.1.2.1.1.5.0", "SNMPv2-MIB::sysName.0", "STRING", router.Name),
            new("1.3.6.1.2.1.1.6.0", "SNMPv2-MIB::sysLocation.0", "STRING", settings?.Location ?? ""),
        };
        var ports = new RouterConsole(lab, router).Interfaces();
        // RouterConsole names ports Gi0/0, Gi0/1 … in the router's current cable order.
        var cables = lab.Links.Where(l => l.Has(router.Id)).ToArray();
        list.Add(new("1.3.6.1.2.1.2.1.0", "IF-MIB::ifNumber.0", "INTEGER", ports.Count.ToString()));
        foreach (var port in ports)
        {
            var parts = port.Alias[4..].Split('.');
            int physical = Index(router, cables[int.Parse(parts[0])].Id);
            int index = parts.Length == 1 ? physical : physical * 10000 + int.Parse(parts[1]);
            list.Add(new($"1.3.6.1.2.1.2.2.1.1.{index}", $"IF-MIB::ifIndex.{index}", "INTEGER", index.ToString()));
            list.Add(new($"1.3.6.1.2.1.2.2.1.2.{index}", $"IF-MIB::ifDescr.{index}", "STRING", "GigabitEthernet" + port.Alias[2..]));
            list.Add(new($"1.3.6.1.2.1.2.2.1.7.{index}", $"IF-MIB::ifAdminStatus.{index}", "INTEGER", port.Enabled ? "up(1)" : "down(2)"));
            list.Add(new($"1.3.6.1.2.1.2.2.1.8.{index}", $"IF-MIB::ifOperStatus.{index}", "INTEGER", port.LinkUp ? "up(1)" : "down(2)"));
        }
        list.Sort((a, b) => Compare(a.Oid, b.Oid));
        return list;
    }

    /// <summary>
    /// A stable ifIndex (RFC 2863 section 6) for the router end of a cable. Cables get 1, 2, 3 … in the order the agent first
    /// sees them, and a subinterface for VLAN v is the port's index * 10000 + v. Removing a cable or subinterface never
    /// renumbers another interface, even though EITS renames the remaining Gi0/n ports. Numbering starts again only when the
    /// router reinitializes: a reload, a power cycle or reopening the lab. Indexes are not saved.
    /// </summary>
    int Index(Device router, Guid cable)
    {
        if (!lab.IfIndexes.TryGetValue(router.Id, out var known) || known.Boot != router.Boots)
        {
            known = (router.Boots, []);
            foreach (var l in lab.Links.Where(l => l.Has(router.Id))) known.Map[l.Id] = known.Map.Count + 1;
            lab.IfIndexes[router.Id] = known;
        }
        if (!known.Map.TryGetValue(cable, out var index))
            known.Map[cable] = index = known.Map.Values.DefaultIfEmpty(0).Max() + 1;
        return index;
    }
    /// <summary>A reload reinitializes the agent, so interfaces are numbered afresh.</summary>
    internal void Restart(Device router) => lab.IfIndexes.Remove(router.Id);

    static readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["system"] = "1.3.6.1.2.1.1", ["sysDescr"] = "1.3.6.1.2.1.1.1", ["sysContact"] = "1.3.6.1.2.1.1.4",
        ["sysName"] = "1.3.6.1.2.1.1.5", ["sysLocation"] = "1.3.6.1.2.1.1.6", ["interfaces"] = "1.3.6.1.2.1.2",
        ["ifNumber"] = "1.3.6.1.2.1.2.1", ["ifTable"] = "1.3.6.1.2.1.2.2", ["ifEntry"] = "1.3.6.1.2.1.2.2.1",
        ["ifIndex"] = "1.3.6.1.2.1.2.2.1.1", ["ifDescr"] = "1.3.6.1.2.1.2.2.1.2", ["ifAdminStatus"] = "1.3.6.1.2.1.2.2.1.7",
        ["ifOperStatus"] = "1.3.6.1.2.1.2.2.1.8", ["mib-2"] = "1.3.6.1.2.1",
    };
    /// <summary>A numeric OID, or a name such as <c>sysName.0</c> or <c>IF-MIB::ifOperStatus.2</c>, as dotted numbers.</summary>
    public static string ParseOid(string text)
    {
        var t = text.TrimStart('.');
        var colon = t.IndexOf("::", StringComparison.Ordinal);
        if (colon >= 0) t = t[(colon + 2)..];
        var dot = t.IndexOf('.');
        var head = dot < 0 ? t : t[..dot];
        if (Names.TryGetValue(head, out var oid)) t = oid + (dot < 0 ? "" : t[dot..]);
        var parts = t.Split('.');
        if (parts.Length is < 2 or > 32 || !parts.All(p => p.Length is >= 1 and <= 9 && p.All(char.IsAsciiDigit)))
            throw new InvalidOperationException($"Unknown object identifier {text}. Use a numeric OID or a name such as sysName.0.");
        return string.Join('.', parts.Select(p => uint.Parse(p).ToString()));
    }
    static int Compare(string a, string b)
    {
        var x = a.Split('.').Select(uint.Parse).ToArray(); var y = b.Split('.').Select(uint.Parse).ToArray();
        for (int i = 0; i < Math.Min(x.Length, y.Length); i++) if (x[i] != y[i]) return x[i].CompareTo(y[i]);
        return x.Length.CompareTo(y.Length);
    }

    // commit: false (the default) is a read for dashboards and graders: no ARP entries, port-security addresses or violations
    // are recorded. The console passes true, as ping does, because the learner actually sent the packets.
    Reply Ask(Device manager, string host, string community, bool commit, Func<IReadOnlyList<Variable>, IReadOnlyList<Variable>> pick)
    {
        var reply = new NetworkEngine(lab).Send(manager, host, Traffic.Snmp, learnArp: commit);
        var agent = reply.Success && reply.ResponderId is { } id ? lab.Devices.FirstOrDefault(d => d.Id == id) : null;
        string? why = agent is null ? reply.Message : agent == manager ? $"{host} is this device's own address." :
            agent.Kind != DeviceKind.Router || agent.Snmp is null ? $"{agent.Name} does not run an SNMP agent." :
            !agent.Snmp.Communities.Contains(community, StringComparer.Ordinal) ? $"{agent.Name} does not accept that community string, so it drops the request." :
            null;
        return why is null ? new(true, "", pick(Objects(agent!))) : new(false, why, []);
    }
    public Reply Get(Device manager, string host, string community, string oid, bool commit = false)
    {
        var target = ParseOid(oid);
        return Ask(manager, host, community, commit, all =>
            [all.FirstOrDefault(v => v.Oid == target) ?? new(target, target, "", "No Such Object available on this agent at this OID")]);
    }
    public Reply Walk(Device manager, string host, string community, string? subtree = null, bool commit = false)
    {
        var root = ParseOid(subtree ?? "mib-2");
        return Ask(manager, host, community, commit, all => all.Where(v => v.Oid == root || v.Oid.StartsWith(root + ".", StringComparison.Ordinal)).ToArray());
    }

    /// <summary>Runs <c>snmpget</c> or <c>snmpwalk</c> with Net-SNMP style options: <c>-v2c -c community host [oid]</c>.</summary>
    public string Command(Device manager, IReadOnlyList<string> args)
    {
        bool walk = args[0].Equals("snmpwalk", StringComparison.OrdinalIgnoreCase);
        string usage = walk ? "Use snmpwalk -v2c -c <community> <host> [oid]." : "Use snmpget -v2c -c <community> <host> <oid>.";
        if (manager.Kind is not (DeviceKind.Computer or DeviceKind.Server)) return "Run SNMP queries from a lab PC or server.";
        string? version = null, community = null; var rest = new List<string>();
        for (int i = 1; i < args.Count; i++)
        {
            if (args[i] == "-v2c") version = "2c";
            else if (args[i] == "-v" && i + 1 < args.Count) version = args[++i];
            else if (args[i] == "-c" && i + 1 < args.Count) community = args[++i];
            else if (args[i].StartsWith('-')) return usage;
            else rest.Add(args[i]);
        }
        if (version != "2c" || community is null || rest.Count < (walk ? 1 : 2) || rest.Count > 2) return usage;
        var reply = walk ? Walk(manager, rest[0], community, rest.Count == 2 ? rest[1] : null, commit: true) : Get(manager, rest[0], community, rest[1], commit: true);
        if (!reply.Answered) return $"Timeout: No Response from {rest[0]}.{Environment.NewLine}EITS: {reply.Error}";
        if (reply.Variables.Count == 0) return $"{rest[^1]} = No more variables left in this MIB View";
        return string.Join(Environment.NewLine, reply.Variables.Select(v => v.Type.Length == 0 ? $"{v.Name} = {v.Value}" :
            $"{v.Name} = {v.Type}: {v.Value}"));
    }
}
