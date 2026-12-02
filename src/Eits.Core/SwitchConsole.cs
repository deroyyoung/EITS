namespace Eits.Core;

/// <summary>
/// Lab-only switch CLI. Every command reads or edits the same <see cref="Port"/> settings the topology inspector and
/// <see cref="NetworkEngine"/> use: a port with tagged VLANs is a trunk, otherwise it is an access port in its access VLAN.
/// Nothing here touches the host, a real device or the network.
/// </summary>
public sealed class SwitchConsole
{
    enum Mode { User, Privileged, Configuration, Interface }
    sealed record PortBinding(string Alias, Link Cable);
    public sealed record PortInfo(string Alias, string Peer, bool Trunk, int AccessVlan, IReadOnlyList<int> AllowedVlans, bool Enabled, bool LinkUp)
    {
        public string Mode => Trunk ? "Trunk" : "Access";
        public string Status => LinkUp ? "Connected" : Enabled ? "Not connected" : "Disabled";
        public string Vlans => Trunk ? SwitchConsole.Format(AllowedVlans) : AccessVlan.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
    public sealed record VlanInfo(int Id, string AccessPorts, string TrunkPorts);
    public sealed record Reply(bool Succeeded, string Text);
    /// <summary>Upper bound on VLANs a single trunk may list, keeping saved labs and console output small.</summary>
    public const int MaxAllowedVlans = 128;

    readonly StartupConfiguration startup;
    readonly LabState lab;
    readonly Device device;
    readonly PortBinding[] ports;
    Mode mode;
    PortBinding? selected;

    public SwitchConsole(LabState lab, Device device)
    {
        if (device.Kind != DeviceKind.Switch || !lab.Devices.Contains(device))
            throw new ArgumentException("Select a switch in this lab.", nameof(device));
        this.lab = lab; this.device = device;
        startup=new(lab,device);
        ports = lab.Links.Where(l => l.Has(device.Id)).Select((l, i) => new PortBinding($"Gi1/0/{i + 1}", l)).ToArray();
    }

    public string Prompt => device.Name + (mode switch
    {
        Mode.User => ">", Mode.Privileged => "#", Mode.Configuration => "(config)#", _ => "(config-if)#"
    });
    public string Help => mode switch
    {
        Mode.User => "enable | show interfaces status | show vlan brief | show interfaces trunk | ?",
        Mode.Privileged => "configure terminal | disable | show interfaces status | show vlan brief | show interfaces trunk | show running-config | show startup-config | copy running-config startup-config | reload | ?",
        Mode.Configuration => "interface <Gi1/0/n> | exit | end | ?",
        _ => "switchport mode access | switchport access vlan <1-4094> | switchport trunk allowed vlan <list> | " +
             "switchport trunk allowed vlan add|remove <list> | shutdown | no shutdown | exit | end | ?"
    };

    bool Connected(PortBinding p) => lab.Links.Contains(p.Cable);
    PortInfo Describe(PortBinding port)
    {
        var local = port.Cable.At(device.Id);
        var peer = lab.Get(port.Cable.Other(device.Id));
        return new(port.Alias, peer.Name, local.TaggedVlans.Count > 0, local.AccessVlan, local.TaggedVlans.Order().ToArray(), local.Enabled,
            device.Online && peer.Online && port.Cable.Enabled && local.Enabled && port.Cable.At(peer.Id).Enabled);
    }
    public IReadOnlyList<PortInfo> Ports() => ports.Where(Connected).Select(Describe).ToArray();

    /// <summary>VLANs in use on this switch: each access VLAN with its ports, and each VLAN carried by a trunk.</summary>
    public IReadOnlyList<VlanInfo> Vlans()
    {
        var rows = Ports();
        var ids = rows.Where(p => !p.Trunk).Select(p => p.AccessVlan).Concat(rows.Where(p => p.Trunk).SelectMany(p => p.AllowedVlans)).Append(1).Distinct().Order();
        return ids.Select(id => new VlanInfo(id,
            string.Join(", ", rows.Where(p => !p.Trunk && p.AccessVlan == id).Select(p => p.Alias)),
            string.Join(", ", rows.Where(p => p.Trunk && p.AllowedVlans.Contains(id)).Select(p => p.Alias)))).ToArray();
    }

    PortBinding FindPort(string alias)
    {
        const string full = "gigabitethernet";
        if (alias.StartsWith(full, StringComparison.OrdinalIgnoreCase)) alias = "Gi" + alias[full.Length..];
        return ports.FirstOrDefault(p => p.Alias.Equals(alias, StringComparison.OrdinalIgnoreCase) && Connected(p))
            ?? throw new InvalidOperationException("Interface not found. Connect a cable and use show interfaces status to see available ports.");
    }
    void RequireOnline()
    {
        if (!device.Online || !lab.Devices.Contains(device)) throw new InvalidOperationException("Power on the switch in the lab first.");
    }

    static int Vlan(string text) =>
        int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var id) && id is >= 1 and <= 4094
            ? id : throw new InvalidOperationException("VLAN IDs must be whole numbers from 1 to 4094.");

    /// <summary>Parses "10", "10,20" or "10-12,30" into distinct sorted VLAN IDs.</summary>
    public static IReadOnlyList<int> ParseList(string text)
    {
        var result = new SortedSet<int>();
        foreach (var part in text.Split(',', StringSplitOptions.TrimEntries))
        {
            if (part.Length == 0) throw new InvalidOperationException("Enter VLAN IDs such as 10,20 or 10-12.");
            var range = part.Split('-');
            if (range.Length > 2) throw new InvalidOperationException("Enter VLAN ranges as start-end, such as 10-12.");
            int first = Vlan(range[0]), last = range.Length == 2 ? Vlan(range[1]) : first;
            if (last < first) throw new InvalidOperationException("A VLAN range must go from low to high, such as 10-12.");
            if (last - first + 1 > MaxAllowedVlans) throw new InvalidOperationException($"A trunk can list at most {MaxAllowedVlans} VLANs in this lab.");
            for (var id = first; id <= last; id++) result.Add(id);
            if (result.Count > MaxAllowedVlans) throw new InvalidOperationException($"A trunk can list at most {MaxAllowedVlans} VLANs in this lab.");
        }
        return result.ToArray();
    }
    /// <summary>Formats VLAN IDs compactly, collapsing consecutive runs ("10-12,30").</summary>
    public static string Format(IEnumerable<int> vlans)
    {
        var ids = vlans.Distinct().Order().ToArray();
        var parts = new List<string>();
        for (var i = 0; i < ids.Length; i++)
        {
            var start = ids[i];
            while (i + 1 < ids.Length && ids[i + 1] == ids[i] + 1) i++;
            parts.Add(ids[i] == start ? $"{start}" : ids[i] == start + 1 ? $"{start},{ids[i]}" : $"{start}-{ids[i]}");
        }
        return string.Join(",", parts);
    }

    void Update(PortBinding port, bool? enabled = null, int? access = null, IReadOnlyList<int>? allowed = null)
    {
        RequireOnline();
        if (!Connected(port)) throw new InvalidOperationException("This port is no longer connected.");
        if (access is { } a && a is < 1 or > 4094) throw new InvalidOperationException("VLAN IDs must be whole numbers from 1 to 4094.");
        if (allowed is not null && (allowed.Count > MaxAllowedVlans || allowed.Any(v => v is < 1 or > 4094) || allowed.Distinct().Count() != allowed.Count))
            throw new InvalidOperationException($"Allowed VLANs must be up to {MaxAllowedVlans} distinct IDs from 1 to 4094.");
        var local = port.Cable.At(device.Id);
        var tags = allowed?.Order().ToList();
        bool changed = (enabled is { } e && local.Enabled != e) || (access is { } v && local.AccessVlan != v) ||
            (tags is not null && !tags.SequenceEqual(local.TaggedVlans.Order()));
        if (!changed) return;
        if (enabled.HasValue) local.Enabled = enabled.Value;
        if (access.HasValue) local.AccessVlan = access.Value;
        if (tags is not null) local.TaggedVlans = tags;
        var info = Describe(port);
        lab.Log(device.Name, $"{port.Alias}: {(info.Trunk ? $"trunk VLANs {info.Vlans}" : $"access VLAN {info.AccessVlan}")}; {(info.Enabled ? "enabled" : "administratively down")}.");
    }

    /// <summary>Applies a whole port configuration, as the switch workspace's Ports tab does. An empty trunk list means access mode.</summary>
    public void ConfigurePort(string alias, bool enabled, int accessVlan, IReadOnlyList<int> allowedVlans) =>
        Update(FindPort(alias), enabled, accessVlan, allowedVlans.Distinct().ToArray());

    string ShowStatus()
    {
        var rows = Ports();
        return rows.Count == 0 ? "No ports. Connect a cable to the switch first." :
            $"{"Port",-10}{"Status",-15}{"Vlan",-14}{"Mode",-8}Peer\n" + string.Join("\n", rows.Select(p =>
                $"{p.Alias,-10}{(p.LinkUp ? "connected" : p.Enabled ? "notconnect" : "disabled"),-15}{(p.Trunk ? "trunk" : p.Vlans),-14}{p.Mode.ToLowerInvariant(),-8}{p.Peer}"));
    }
    string ShowVlans()
    {
        var rows = Vlans();
        return $"{"VLAN",-6}{"Access ports",-34}Trunks carrying it\n" + string.Join("\n", rows.Select(v =>
            $"{v.Id,-6}{(v.AccessPorts.Length == 0 ? "-" : v.AccessPorts),-34}{(v.TrunkPorts.Length == 0 ? "-" : v.TrunkPorts)}"));
    }
    string ShowTrunks()
    {
        var rows = Ports().Where(p => p.Trunk).ToArray();
        return rows.Length == 0 ? "No trunk ports. Use switchport trunk allowed vlan <list> on a port to make it a trunk." :
            $"{"Port",-10}{"Status",-15}Allowed VLANs\n" + string.Join("\n", rows.Select(p => $"{p.Alias,-10}{(p.LinkUp ? "trunking" : p.Status.ToLowerInvariant()),-15}{p.Vlans}"));
    }
    string ShowRunning()
    {
        var lines = new List<string> { $"hostname {device.Name}", "!" };
        foreach (var p in Ports())
        {
            lines.Add($"interface {p.Alias}");
            lines.Add($" description to {p.Peer}");
            if (p.Trunk) { lines.Add(" switchport mode trunk"); lines.Add($" switchport trunk allowed vlan {p.Vlans}"); }
            else { lines.Add(" switchport mode access"); lines.Add($" switchport access vlan {p.AccessVlan}"); }
            if (!p.Enabled) lines.Add(" shutdown");
            lines.Add("!");
        }
        lines.Add("end");
        return string.Join("\n", lines);
    }

    string Trunk(string? action, string list)
    {
        var port = selected!;
        var current = port.Cable.At(device.Id).TaggedVlans.ToHashSet();
        var change = ParseList(list);
        IReadOnlyList<int> next = action switch
        {
            "add" => current.Union(change).Order().ToArray(),
            "remove" => current.Except(change).Order().ToArray(),
            _ => change
        };
        if (action == "remove" && current.Count == 0) throw new InvalidOperationException("This port is in access mode. It has no trunk VLANs to remove.");
        if (next.Count == 0) throw new InvalidOperationException("A trunk must carry at least one VLAN. Use switchport mode access instead.");
        if (next.Count > MaxAllowedVlans) throw new InvalidOperationException($"A trunk can list at most {MaxAllowedVlans} VLANs in this lab.");
        Update(port, allowed: next);
        return $"Trunk VLANs: {Format(next)}.";
    }

    public Reply Execute(string line)
    {
        try
        {
            if (line.Length > 256) throw new InvalidOperationException("Use a command up to 256 characters.");
            var tokens = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(s => s.ToLowerInvariant()).ToArray();
            if (tokens.Length == 0) return new(true, "");
            if (tokens is ["?"] or ["help"]) return new(true, Help);
            RequireOnline();
            string result;
            switch (tokens)
            {
                case ["enable"] when mode == Mode.User: mode = Mode.Privileged; result = ""; break;
                case ["disable"] when mode == Mode.Privileged: mode = Mode.User; result = ""; break;
                case ["configure", "terminal"] when mode == Mode.Privileged: mode = Mode.Configuration; result = ""; break;
                case ["end"] when mode is Mode.Interface or Mode.Configuration: mode = Mode.Privileged; selected = null; result = ""; break;
                case ["exit"] when mode != Mode.User:
                    mode = mode switch { Mode.Interface => Mode.Configuration, Mode.Configuration => Mode.Privileged, _ => Mode.User }; selected = null; result = ""; break;
                case ["show", "interfaces", "status"] when mode is Mode.User or Mode.Privileged: result = ShowStatus(); break;
                case ["show", "vlan", "brief"] when mode is Mode.User or Mode.Privileged: result = ShowVlans(); break;
                case ["show", "interfaces", "trunk"] when mode is Mode.User or Mode.Privileged: result = ShowTrunks(); break;
                case ["show","startup-config"] when mode==Mode.Privileged: result=startup.Show(true);break;
                case ["copy","running-config","startup-config"] when mode==Mode.Privileged: result=startup.CopyRunning();break;
                case ["reload"] when mode==Mode.Privileged:
                    result="Reload discards unsaved running settings. To restore startup-config, type reload confirm.";break;
                case ["reload","confirm"] when mode==Mode.Privileged:
                    result=startup.Reload();mode=Mode.User;selected=null;break;
                case ["show", "running-config"] when mode == Mode.Privileged: result = ShowRunning(); break;
                case ["interface", var alias] when mode is Mode.Configuration or Mode.Interface:
                    selected = FindPort(alias); mode = Mode.Interface; result = ""; break;
                case ["switchport", "mode", "access"] when mode == Mode.Interface:
                    Update(selected!, allowed: []); result = $"Access mode, VLAN {selected!.Cable.At(device.Id).AccessVlan}."; break;
                case ["switchport", "mode", "trunk"] when mode == Mode.Interface:
                    if (selected!.Cable.At(device.Id).TaggedVlans.Count == 0)
                        throw new InvalidOperationException("Choose the trunk VLANs with switchport trunk allowed vlan <list>. This lab has no trunk that allows every VLAN.");
                    result = $"Trunk VLANs: {Format(selected.Cable.At(device.Id).TaggedVlans)}."; break;
                case ["switchport", "access", "vlan", var id] when mode == Mode.Interface:
                    Update(selected!, access: Vlan(id));
                    result = selected!.Cable.At(device.Id).TaggedVlans.Count > 0 ? $"Access VLAN stored as {Vlan(id)}; it applies once the port returns to access mode." : $"Access VLAN {Vlan(id)}.";
                    break;
                case ["switchport", "trunk", "allowed", "vlan", "add" or "remove", var list] when mode == Mode.Interface: result = Trunk(tokens[4], list); break;
                case ["switchport", "trunk", "allowed", "vlan", var list] when mode == Mode.Interface: result = Trunk(null, list); break;
                case ["shutdown"] when mode == Mode.Interface: Update(selected!, enabled: false); result = "Port disabled."; break;
                case ["no", "shutdown"] when mode == Mode.Interface: Update(selected!, enabled: true); result = "Port enabled."; break;
                default: throw new InvalidOperationException("Unsupported command in this mode. Type ? for help.");
            }
            return new(true, result);
        }
        catch (InvalidOperationException e) { return new(false, e.Message); }
    }
}
