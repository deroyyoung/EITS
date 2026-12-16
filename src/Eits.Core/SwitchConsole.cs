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
    public sealed record PortInfo(string Alias, string Peer, bool Trunk, int AccessVlan, IReadOnlyList<int> AllowedVlans, bool Enabled, bool LinkUp,
        bool ErrDisabled = false)
    {
        public string Mode => Trunk ? "Trunk" : "Access";
        public string Status => ErrDisabled ? "Err-disabled" : LinkUp ? "Connected" : Enabled ? "Not connected" : "Disabled";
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
    int? channel;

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
        Mode.User => "enable | show interfaces status | show vlan brief | show interfaces trunk | show spanning-tree | show etherchannel summary | show etherchannel detail | " +
             "show port-security | show port-security address | show port-security interface <Gi1/0/n> | show ip dhcp snooping | show ip dhcp snooping binding | ?",
        Mode.Privileged => "configure terminal | disable | show interfaces status | show vlan brief | show interfaces trunk | show spanning-tree | show etherchannel summary | show etherchannel detail | " +
             "show port-security | show port-security address | show port-security interface <Gi1/0/n> | show ip dhcp snooping | show ip dhcp snooping binding | " +
             "show running-config | show startup-config | show archive config differences | copy running-config startup-config | reload | ?",
        Mode.Configuration => "interface <Gi1/0/n> | interface port-channel <1-64> | spanning-tree priority <0-61440> | no spanning-tree priority | " +
             "ip dhcp snooping | no ip dhcp snooping | ip dhcp snooping vlan <list> | no ip dhcp snooping vlan <list> | exit | end | ?",
        _ when channel is not null => "switchport mode access | switchport access vlan <1-4094> | switchport trunk allowed vlan <list> | " +
             "switchport trunk allowed vlan add|remove <list> | spanning-tree cost <1-200000000> | spanning-tree port-priority <0-240> | " +
             "no spanning-tree cost | no spanning-tree port-priority | ip dhcp snooping trust | no ip dhcp snooping trust | shutdown | no shutdown | exit | end | ? (applies to every member port)",
        _ => "switchport mode access | switchport access vlan <1-4094> | switchport trunk allowed vlan <list> | " +
             "switchport trunk allowed vlan add|remove <list> | spanning-tree cost <1-200000000> | spanning-tree port-priority <0-240> | " +
             "no spanning-tree cost | no spanning-tree port-priority | channel-group <1-64> mode active|passive|on | no channel-group | " +
             "switchport port-security | switchport port-security maximum <1-64> | switchport port-security violation protect|restrict|shutdown | " +
             "switchport port-security mac-address <H.H.H> | no switchport port-security [maximum|violation|mac-address <H.H.H>] | " +
             "ip dhcp snooping trust | no ip dhcp snooping trust | shutdown | no shutdown | exit | end | ?"
    };

    /// <summary>Command shapes accepted in the current mode, for contextual <c>?</c> help. Keep in step with <see cref="Execute"/>.</summary>
    IEnumerable<string> Syntax()
    {
        string[] shows = ["show interfaces status", "show interfaces trunk", "show vlan brief", "show spanning-tree", "show etherchannel summary|detail",
            "show port-security", "show port-security address", "show port-security interface <Gi1/0/n>", "show ip dhcp snooping", "show ip dhcp snooping binding"];
        string[] moves = ["interface <Gi1/0/n>", "interface port-channel <1-64>", "exit", "end"];
        switch (mode)
        {
            case Mode.User: return [.. shows, "enable"];
            case Mode.Privileged: return [.. shows, "configure terminal", "disable", "exit", "show running-config", "show startup-config","show archive config differences",
                "copy running-config startup-config", "reload", "reload confirm"];
            case Mode.Configuration: return [.. moves, "spanning-tree priority <0-61440>", "no spanning-tree priority",
                "ip dhcp snooping", "no ip dhcp snooping", "ip dhcp snooping vlan <list>", "no ip dhcp snooping vlan <list>"];
            default:
                IEnumerable<string> commands = [.. moves, "switchport mode access|trunk", "switchport access vlan <1-4094>",
                    "switchport trunk allowed vlan <list>", "switchport trunk allowed vlan add|remove <list>",
                    "spanning-tree cost <1-200000000>", "no spanning-tree cost", "spanning-tree port-priority <0-240>", "no spanning-tree port-priority",
                    "ip dhcp snooping trust", "no ip dhcp snooping trust", "shutdown", "no shutdown"];
                // EtherChannel membership and port security belong to a physical port, not to a port-channel.
                return channel is not null ? commands : [.. commands, "channel-group <1-64> mode active|passive|on", "no channel-group",
                    "switchport port-security", "no switchport port-security", "switchport port-security maximum <1-64>", "no switchport port-security maximum",
                    "switchport port-security violation protect|restrict|shutdown", "no switchport port-security violation",
                    "switchport port-security mac-address <H.H.H>", "no switchport port-security mac-address <H.H.H>"];
        }
    }

    bool Connected(PortBinding p) => lab.Links.Contains(p.Cable);
    PortInfo Describe(PortBinding port)
    {
        var local = port.Cable.At(device.Id);
        var peer = lab.Get(port.Cable.Other(device.Id));
        var security = new PortSecurity(lab);
        var errDisabled = security.ErrDisabled(device, port.Cable);
        // An err-disabled far end takes the link down, so this end shows notconnect.
        return new(port.Alias, peer.Name, local.TaggedVlans.Count > 0, local.AccessVlan, local.TaggedVlans.Order().ToArray(), local.Enabled,
            !errDisabled && !security.ErrDisabled(peer, port.Cable) && device.Online && peer.Online && port.Cable.Enabled && local.Enabled && port.Cable.At(peer.Id).Enabled, errDisabled);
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
    static int Group(string text) =>
        int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var id) && id is >= 1 and <= EtherChannel.MaxGroup
            ? id : throw new InvalidOperationException($"Channel group numbers must be whole numbers from 1 to {EtherChannel.MaxGroup}.");
    /// <summary>Accepts Po1, port-channel1 and Port-channel1 as one token.</summary>
    static int? ChannelAlias(string alias) =>
        alias.StartsWith("port-channel", StringComparison.OrdinalIgnoreCase) ? Group(alias["port-channel".Length..]) :
        alias.StartsWith("po", StringComparison.OrdinalIgnoreCase) ? Group(alias[2..]) : null;
    /// <summary>Members come from the live lab, not this console's port list, so a port another console added to the group is included.</summary>
    PortBinding[] Members(int group) => lab.Links.Where(l => l.Has(device.Id) && l.At(device.Id).ChannelGroup == group)
        .Select(l => ports.FirstOrDefault(p => p.Cable == l) ?? new PortBinding(new EtherChannel(lab).Alias(device, l), l)).ToArray();
    int SelectChannel(int group)
    {
        if (Members(group).Length == 0)
            throw new InvalidOperationException($"Port-channel{group} does not exist. Add ports to it with channel-group {group} mode active|passive|on.");
        return group;
    }
    /// <summary>The ports an interface-mode command edits: the selected port, or every member of the selected port-channel.</summary>
    PortBinding[] Targets()
    {
        if (channel is not int group) return [selected!];
        var members = Members(group);
        return members.Length > 0 ? members : throw new InvalidOperationException($"Port-channel{group} has no member ports left.");
    }
    PortBinding Physical(string command = "channel-group") => channel is null ? selected! :
        throw new InvalidOperationException($"Use {command} on a physical port, such as interface Gi1/0/1.");
    public IReadOnlyList<EtherChannel.Bundle> Channels() => new EtherChannel(lab).Bundles(device);

    string SetChannel(PortBinding port, int? group, ChannelMode? channelMode)
    {
        RequireOnline();
        if (!Connected(port)) throw new InvalidOperationException("This port is no longer connected.");
        var local = port.Cable.At(device.Id);
        if (group is int g)
        {
            if (local.SecurePort == true)
                throw new InvalidOperationException("Port security can't be used on a port-channel member. Use no switchport port-security first.");
            // Check the live lab, not this console's port list, so cables added since it opened still count.
            var others = lab.Links.Where(l => l != port.Cable && l.Has(device.Id) && l.At(device.Id).ChannelGroup == g).ToArray();
            if (others.Select(l => l.At(device.Id).ChannelMode).FirstOrDefault(m => m != channelMode) is { } existing)
                throw new InvalidOperationException($"Port-channel{g} uses {EtherChannel.Name(existing)}. Every member port needs the same mode.");
            if (others.Length >= EtherChannel.MaxMembers)
                throw new InvalidOperationException($"Port-channel{g} already has {EtherChannel.MaxMembers} member ports, the most this lab allows.");
        }
        else if (local.ChannelGroup is null) throw new InvalidOperationException("This port is not in a channel group.");
        if (local.ChannelGroup == group && local.ChannelMode == channelMode) return $"{port.Alias} is already in Port-channel{group}.";
        var left = local.ChannelGroup;
        local.ChannelGroup = group; local.ChannelMode = channelMode;
        lab.Log(device.Name, group is int joined ? $"{port.Alias}: channel-group {joined} mode {channelMode.ToString()!.ToLowerInvariant()}." : $"{port.Alias}: left Port-channel{left}.");
        if (group is not int number) return $"{port.Alias} left Port-channel{left}.";
        var member = new EtherChannel(lab).Get(device, number)!.Members.First(m => m.Cable == port.Cable);
        return $"{port.Alias} joined Port-channel{number} ({EtherChannel.Name(channelMode!.Value)}). " + member.State switch
        {
            MemberState.Bundled => "Bundled.",
            MemberState.Down => "The link is down.",
            _ => $"Suspended: {member.Reason}."
        };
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
        if (tags is { Count: > 0 } && local.SecurePort == true)
            throw new InvalidOperationException($"{port.Alias} has port security, which needs an access port. Use no switchport port-security first.");
        // Shutting a port down drops its learned secure addresses and clears err-disabled, as on a real switch.
        if (enabled == false) new PortSecurity(lab).Reset(device, port.Cable, false);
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
                $"{p.Alias,-10}{(p.ErrDisabled ? "err-disabled" : p.LinkUp ? "connected" : p.Enabled ? "notconnect" : "disabled"),-15}{(p.Trunk ? "trunk" : p.Vlans),-14}{p.Mode.ToLowerInvariant(),-8}{p.Peer}"));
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
    string ShowChannels()
    {
        var bundles = Channels();
        if (bundles.Count == 0) return "No port-channels. Use channel-group <1-64> mode active|passive|on on ports that connect two switches.";
        var rows = bundles.Select(b => $"{b.Group,-7}{$"Po{b.Group}({(b.Up ? "SU" : "SD")})",-14}{b.Protocol,-10}{$"{b.Gbps} Gb/s",-10}" +
            string.Join(" ", b.Members.Select(m => $"{Alias(m.Cable)}({(m.State switch { MemberState.Bundled => "P", MemberState.Down => "D", _ => "s" })})")));
        return "Flags: P - bundled  s - suspended  D - down  SU - in use  SD - down\n" +
            $"{"Group",-7}{"Port-channel",-14}{"Protocol",-10}{"Capacity",-10}Ports\n" + string.Join("\n", rows);
    }
    string ShowChannelDetail()
    {
        var bundles = Channels();
        if (bundles.Count == 0) return ShowChannels();
        return string.Join("\n", bundles.Select(b =>
            $"Port-channel{b.Group}  {EtherChannel.Name(b.Mode)}  {(b.Up ? "up" : "down")}  " +
            $"{(b.Partner is { } peer ? $"partner {peer.Name} Po{b.PartnerGroup}" : "no partner")}  capacity {b.Gbps} Gb/s\n" +
            string.Join("\n", b.Members.Select(m => $"  {Alias(m.Cable),-9}{(m.State == MemberState.Bundled ? "bundled" : m.State == MemberState.Down ? "down" : "suspended: " + m.Reason)}"))));
    }
    string Alias(Link cable) => ports.FirstOrDefault(p => p.Cable == cable)?.Alias ?? new EtherChannel(lab).Alias(device, cable);
    string ShowRunning()
    {
        var lines = new List<string> { $"hostname {device.Name}", "!" };
        if (device.BridgePriority is { } bridge) { lines.Add($"spanning-tree priority {bridge}"); lines.Add("!"); }
        StartupConfiguration.AddSnooping(lines, device.DhcpSnooping, device.SnoopingVlans);
        foreach (var p in Ports())
        {
            var local = ports.Single(b => b.Alias == p.Alias).Cable.At(device.Id);
            lines.Add($"interface {p.Alias}");
            lines.Add($" description to {p.Peer}");
            if (p.Trunk) { lines.Add(" switchport mode trunk"); lines.Add($" switchport trunk allowed vlan {p.Vlans}"); }
            else { lines.Add(" switchport mode access"); lines.Add($" switchport access vlan {p.AccessVlan}"); }
            if (local.StpCost is { } cost) lines.Add($" spanning-tree cost {cost}");
            if (local.StpPriority is { } priority) lines.Add($" spanning-tree port-priority {priority}");
            if (local.ChannelGroup is int group) lines.Add($" channel-group {group} mode {local.ChannelMode.ToString()!.ToLowerInvariant()}");
            StartupConfiguration.AddSecurity(lines, local.SecurePort, local.SecureMaximum, local.SecureViolation, local.SecureMacs);
            if (local.SnoopingTrust == true) lines.Add(" ip dhcp snooping trust");
            if (!p.Enabled) lines.Add(" shutdown");
            lines.Add("!");
        }
        foreach (var b in Channels())
        {
            lines.Add($"interface Port-channel{b.Group}");
            if (b.Partner is { } peer) lines.Add($" description to {peer.Name}");
            var first = b.Members[0].Cable.At(device.Id);
            if (first.TaggedVlans.Count > 0) { lines.Add(" switchport mode trunk"); lines.Add($" switchport trunk allowed vlan {Format(first.TaggedVlans)}"); }
            else { lines.Add(" switchport mode access"); lines.Add($" switchport access vlan {first.AccessVlan}"); }
            lines.Add("!");
        }
        lines.Add("end");
        return string.Join("\n", lines);
    }

    static string Role(SpanningTree.PortStatus p) => p.Role switch
    {
        StpRole.Root => "Root", StpRole.Designated => "Desg", StpRole.Alternate => "Altn", _ => "Disb"
    };
    /// <summary>Cisco-like spanning-tree summary of this switch, computed from the current lab like the packet simulator.</summary>
    public string ShowSpanningTree()
    {
        var bridge = new SpanningTree(lab).Bridge(device) ?? throw new InvalidOperationException("Power on the switch in the lab first.");
        var root = lab.Devices.First(d => d.Kind == DeviceKind.Switch && d.Online && SpanningTree.Identity(d) == bridge.Root);
        var lines = new List<string>
        {
            "Spanning tree enabled protocol rstp (one common tree for all VLANs)",
            $"  Root ID    Priority    {bridge.Root.Priority}",
            $"             Address     {bridge.Root.Address}",
        };
        if (bridge.IsRoot) lines.Add("             This bridge is the root");
        else
        {
            lines.Add($"             Cost        {bridge.RootCost}");
            lines.Add($"             Port        {bridge.RootPort!.Alias} ({root.Name} is root)");
        }
        lines.Add("");
        lines.Add($"  Bridge ID  Priority    {bridge.Bridge.Priority}");
        lines.Add($"             Address     {bridge.Bridge.Address}");
        lines.Add("");
        var rows = bridge.Ports.Where(p => lab.Links.Contains(p.Cable)).ToArray();
        if (rows.Length == 0) { lines.Add("No ports. Connect a cable to the switch first."); return string.Join("\n", lines); }
        lines.Add($"{"Interface",-12}{"Role",-5}{"Sts",-4}{"Cost",-10}{"Prio.Nbr",-9}Type");
        lines.Add(new string('-', 50));
        lines.AddRange(rows.Select(p => $"{p.Alias,-12}{Role(p),-5}{(p.Role == StpRole.Disabled ? "DIS" : p.Forwarding ? "FWD" : "BLK"),-4}{p.Cost,-10}{p.Id,-9}P2p{(p.Edge ? " Edge" : "")}"));
        return string.Join("\n", lines);
    }

    void SetBridgePriority(int? priority)
    {
        RequireOnline();
        if (!SpanningTree.ValidBridgePriority(priority))
            throw new InvalidOperationException("Bridge priority must be 0 to 61440 in steps of 4096, such as 4096 or 28672.");
        if (device.BridgePriority == priority) return;
        device.BridgePriority = priority;
        lab.Log(device.Name, $"Spanning-tree bridge priority {priority ?? SpanningTree.DefaultBridgePriority}.");
    }
    void SetPortStp(PortBinding port, int? cost, int? priority, bool setCost)
    {
        RequireOnline();
        if (!Connected(port)) throw new InvalidOperationException("This port is no longer connected.");
        var local = port.Cable.At(device.Id);
        if (setCost)
        {
            if (!SpanningTree.ValidPortCost(cost)) throw new InvalidOperationException($"Port cost must be a whole number from 1 to {SpanningTree.MaxPortCost}.");
            if (local.StpCost == cost) return;
            local.StpCost = cost;
            lab.Log(device.Name, $"{port.Alias}: spanning-tree cost {cost ?? SpanningTree.DefaultPortCost}.");
        }
        else
        {
            if (!SpanningTree.ValidPortPriority(priority)) throw new InvalidOperationException("Port priority must be 0 to 240 in steps of 16, such as 64 or 128.");
            if (local.StpPriority == priority) return;
            local.StpPriority = priority;
            lab.Log(device.Name, $"{port.Alias}: spanning-tree port-priority {priority ?? SpanningTree.DefaultPortPriority}.");
        }
    }
    static int Number(string text, string what) =>
        int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var value)
            ? value : throw new InvalidOperationException($"Enter the {what} as a whole number.");

    string Trunk(string? action, string list)
    {
        var change = ParseList(list);
        // Check every target first so a port-channel never ends up with some members changed and others not.
        var plan = Targets().Select(port =>
        {
            var current = port.Cable.At(device.Id).TaggedVlans.ToHashSet();
            IReadOnlyList<int> next = action switch
            {
                "add" => current.Union(change).Order().ToArray(),
                "remove" => current.Except(change).Order().ToArray(),
                _ => change
            };
            if (action == "remove" && current.Count == 0) throw new InvalidOperationException("This port is in access mode. It has no trunk VLANs to remove.");
            if (next.Count == 0) throw new InvalidOperationException("A trunk must carry at least one VLAN. Use switchport mode access instead.");
            if (next.Count > MaxAllowedVlans) throw new InvalidOperationException($"A trunk can list at most {MaxAllowedVlans} VLANs in this lab.");
            return (port, next);
        }).ToArray();
        foreach (var (port, next) in plan) Update(port, allowed: next);
        return $"Trunk VLANs: {string.Join("; ", plan.Select(p => Format(p.next)).Distinct())}.";
    }

    PortBinding SecureTarget()
    {
        RequireOnline();
        var port = Physical("port-security");
        return Connected(port) ? port : throw new InvalidOperationException("This port is no longer connected.");
    }
    string SecureEnable(bool on)
    {
        var port = SecureTarget(); var local = port.Cable.At(device.Id);
        if (!on)
        {
            if (local.SecurePort != true) throw new InvalidOperationException("Port security is not enabled on this port.");
            local.SecurePort = null; new PortSecurity(lab).Reset(device, port.Cable, true);
            lab.Log(device.Name, $"{port.Alias}: port security disabled.");
            return "Port security disabled. Learned addresses, the violation count and any err-disabled state were cleared.";
        }
        if (local.TaggedVlans.Count > 0) throw new InvalidOperationException("Port security needs an access port. Use switchport mode access first.");
        if (local.ChannelGroup is not null) throw new InvalidOperationException("Port security can't be used on a port-channel member. Use no channel-group first.");
        if (local.SecurePort == true) return $"Port security is already enabled on {port.Alias}.";
        local.SecurePort = true;
        var status = new PortSecurity(lab).Get(device, port.Cable);
        lab.Log(device.Name, $"{port.Alias}: port security enabled.");
        return $"Port security enabled: up to {status.Maximum} secure MAC address{(status.Maximum == 1 ? "" : "es")}, violation {PortSecurity.Name(status.Violation)}.";
    }
    string SecureMaximum(int? maximum)
    {
        var port = SecureTarget(); var local = port.Cable.At(device.Id);
        if (!PortSecurity.ValidMaximum(maximum)) throw new InvalidOperationException($"Choose a maximum from 1 to {PortSecurity.MaxAddresses} secure addresses.");
        var configured = local.SecureMacs?.Count ?? 0;
        if ((maximum ?? PortSecurity.DefaultMaximum) < configured)
            throw new InvalidOperationException($"{port.Alias} has {configured} static secure addresses. Remove some with no switchport port-security mac-address first.");
        local.SecureMaximum = maximum; new PortSecurity(lab).Fit(device, port.Cable);
        var value = maximum ?? PortSecurity.DefaultMaximum;
        lab.Log(device.Name, $"{port.Alias}: port-security maximum {value}.");
        return $"Maximum {value} secure MAC address{(value == 1 ? "" : "es")}{(maximum is null ? " (default)" : "")}.";
    }
    string SecureViolation(SecurityViolation? violation)
    {
        var port = SecureTarget(); var local = port.Cable.At(device.Id);
        local.SecureViolation = violation;
        var value = violation ?? PortSecurity.DefaultViolation;
        lab.Log(device.Name, $"{port.Alias}: port-security violation {PortSecurity.Name(value)}.");
        return $"Violation mode {PortSecurity.Name(value)}{(violation is null ? " (default)" : "")}.";
    }
    string SecureMac(string text, bool add)
    {
        var port = SecureTarget(); var local = port.Cable.At(device.Id);
        if (!PortSecurity.TryParseMac(text, out var mac))
            throw new InvalidOperationException("Enter a unicast MAC address such as 0201.a2b3.c4d5 or 02-01-A2-B3-C4-D5.");
        var list = local.SecureMacs ?? [];
        if (add)
        {
            if (list.Contains(mac)) return $"{PortSecurity.Dotted(mac)} is already a secure address on {port.Alias}.";
            var maximum = local.SecureMaximum ?? PortSecurity.DefaultMaximum;
            if (list.Count >= maximum)
                throw new InvalidOperationException($"{port.Alias} already has {maximum} static secure address{(maximum == 1 ? "" : "es")}. Raise switchport port-security maximum first.");
            local.SecureMacs = [.. list, mac];
        }
        else
        {
            if (!list.Contains(mac)) throw new InvalidOperationException($"{PortSecurity.Dotted(mac)} is not a static secure address on {port.Alias}.");
            local.SecureMacs = list.Count == 1 ? null : list.Where(m => m != mac).ToList();
        }
        new PortSecurity(lab).Fit(device, port.Cable);
        lab.Log(device.Name, $"{port.Alias}: {(add ? "added" : "removed")} secure MAC {PortSecurity.Dotted(mac)}.");
        return $"{(add ? "Added" : "Removed")} secure address {PortSecurity.Dotted(mac)}.";
    }
    PortSecurity.Status[] Secured()
    {
        var security = new PortSecurity(lab);
        return ports.Where(p => Connected(p) && p.Cable.At(device.Id).SecurePort == true).Select(p => security.Get(device, p.Cable) with { Alias = p.Alias }).ToArray();
    }
    string ShowSecurity()
    {
        var rows = Secured();
        if (rows.Length == 0) return "No ports have port security. Use switchport port-security on an access port.";
        return $"{"Secure Port",-13}{"MaxSecureAddr",-15}{"CurrentAddr",-13}{"SecurityViolation",-19}Security Action\n" + string.Join("\n", rows.Select(r =>
            $"{r.Alias,-13}{r.Maximum,-15}{r.Total,-13}{r.Violations,-19}{(r.ErrDisabled ? "Shutdown (err-disabled)" : PortSecurity.Name(r.Violation) is var n ? char.ToUpperInvariant(n[0]) + n[1..] : "")}"));
    }
    string ShowSecureAddresses()
    {
        var rows = Secured().SelectMany(r =>
        {
            var vlan = ports.Single(p => p.Alias == r.Alias).Cable.At(device.Id).AccessVlan;
            return r.Configured.Select(m => (vlan, m, "SecureConfigured", r.Alias)).Concat(r.Learned.Select(m => (vlan, m, "SecureDynamic", r.Alias)));
        }).ToArray();
        return rows.Length == 0 ? "No secure MAC addresses." :
            $"{"Vlan",-6}{"Mac Address",-16}{"Type",-18}Port\n" + string.Join("\n", rows.Select(r => $"{r.vlan,-6}{PortSecurity.Dotted(r.m),-16}{r.Item3,-18}{r.Alias}"));
    }
    string ShowSecureInterface(PortBinding port)
    {
        var s = new PortSecurity(lab).Get(device, port.Cable) with { Alias = port.Alias };
        var info = Describe(port);
        var status = !s.Enabled ? "Secure-down" : s.ErrDisabled ? "Secure-shutdown" : info.LinkUp ? "Secure-up" : "Secure-down";
        return string.Join("\n",
            $"Port Security              : {(s.Enabled ? "Enabled" : "Disabled")}",
            $"Port Status                : {status}",
            $"Violation Mode             : {char.ToUpperInvariant(PortSecurity.Name(s.Violation)[0])}{PortSecurity.Name(s.Violation)[1..]}",
            $"Maximum MAC Addresses      : {s.Maximum}",
            $"Total MAC Addresses        : {s.Total}",
            $"Configured MAC Addresses   : {s.Configured.Count}",
            $"Last Source Address        : {(s.LastSource is { } last ? PortSecurity.Dotted(last) : "none")}",
            $"Security Violation Count   : {s.Violations}");
    }

    string SetSnooping(bool on)
    {
        RequireOnline();
        if (on)
        {
            if (device.DhcpSnooping == true) return "DHCP snooping is already on.";
            device.DhcpSnooping = true;
            lab.Log(device.Name, "DHCP snooping enabled.");
            return device.SnoopingVlans is { } vlans
                ? $"DHCP snooping on for VLAN {Format(vlans)}. Trust the ports that face DHCP servers and relays with ip dhcp snooping trust."
                : "DHCP snooping on, but no VLANs are listed yet, so nothing is checked. Add them with ip dhcp snooping vlan <list>.";
        }
        if (device.DhcpSnooping != true) throw new InvalidOperationException("DHCP snooping is not on.");
        device.DhcpSnooping = null;
        new DhcpSnooping(lab).Clear(device);
        lab.Log(device.Name, "DHCP snooping disabled.");
        return "DHCP snooping off. The binding table was cleared; VLAN and trust settings are kept.";
    }
    string SnoopingVlans(string list, bool add)
    {
        RequireOnline();
        var change = ParseList(list);
        var current = device.SnoopingVlans?.ToHashSet() ?? [];
        if (!add && !change.Any(current.Contains)) throw new InvalidOperationException("None of those VLANs are listed for DHCP snooping.");
        var next = (add ? current.Union(change) : current.Except(change)).Order().ToList();
        if (next.Count > DhcpSnooping.MaxVlans) throw new InvalidOperationException($"DHCP snooping can list at most {DhcpSnooping.MaxVlans} VLANs in this lab.");
        device.SnoopingVlans = next.Count == 0 ? null : next;
        lab.Log(device.Name, $"DHCP snooping VLANs: {(next.Count == 0 ? "none" : Format(next))}.");
        var listed = next.Count == 0 ? "No VLANs are listed for DHCP snooping." : $"DHCP snooping VLANs: {Format(next)}.";
        return device.DhcpSnooping == true || next.Count == 0 ? listed : listed + " Turn it on with ip dhcp snooping.";
    }
    string SnoopingTrust(bool trust)
    {
        var targets = Targets();
        foreach (var port in targets)
        {
            RequireOnline();
            if (!Connected(port)) throw new InvalidOperationException("This port is no longer connected.");
            var local = port.Cable.At(device.Id);
            if ((local.SnoopingTrust == true) == trust) continue;
            local.SnoopingTrust = trust ? true : null;
            lab.Log(device.Name, $"{port.Alias}: DHCP snooping {(trust ? "trusted" : "untrusted")}.");
        }
        return trust ? "Trusted: DHCP servers and relays may answer through this port." :
            "Untrusted (the default): DHCP replies arriving here are dropped on snooped VLANs.";
    }
    string ShowSnooping()
    {
        var vlans = device.SnoopingVlans;
        var trusted = ports.Where(p => Connected(p) && p.Cable.At(device.Id).SnoopingTrust == true).Select(p => p.Alias).ToArray();
        var lines = new List<string>
        {
            $"Switch DHCP snooping is {(device.DhcpSnooping == true ? "enabled" : "disabled")}",
            "DHCP snooping is configured on following VLANs:",
            vlans is { Count: > 0 } ? Format(vlans) : "none",
            $"DHCP snooping is operational on following VLANs:",
            device.DhcpSnooping == true && vlans is { Count: > 0 } ? Format(vlans) : "none",
            "Insertion of option 82 is not simulated",
            "",
            $"{"Interface",-27}Trusted",
            $"{new string('-', 23),-27}-------",
        };
        lines.AddRange(trusted.Length == 0 ? ["No trusted ports. Every port is untrusted."] : trusted.Select(a => $"{a,-27}yes"));
        return string.Join("\n", lines);
    }
    string ShowBindings()
    {
        var rows = new DhcpSnooping(lab).Bindings(device);
        var lines = new List<string>
        {
            $"{"MacAddress",-20}{"IpAddress",-17}{"Lease(sec)",-12}{"Type",-15}{"VLAN",-6}Interface",
            $"{new string('-', 18),-20}{new string('-', 15),-17}{new string('-', 10),-12}{new string('-', 13),-15}{"----",-6}--------------------",
        };
        lines.AddRange(rows.Select(r => $"{r.Mac,-20}{r.Address,-17}{"infinite",-12}{"dhcp-snooping",-15}{r.Vlan,-6}{r.Port}"));
        lines.Add($"Total number of bindings: {rows.Count}");
        return string.Join("\n", lines);
    }

    public Reply Execute(string line)
    {
        try
        {
            if (line.Length > 256) throw new InvalidOperationException("Use a command up to 256 characters.");
            var tokens = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(s => s.ToLowerInvariant()).ToArray();
            if (tokens.Length == 0) return new(true, "");
            if (tokens is ["?"] or ["help"]) return new(true, Help);
            if (ConsoleHelp.IsRequest(line, Syntax())) { var (found, text) = ConsoleHelp.Answer(line, Syntax()); return new(found, text); }
            RequireOnline();
            string result;
            switch (tokens)
            {
                case ["enable"] when mode == Mode.User: mode = Mode.Privileged; result = ""; break;
                case ["disable"] when mode == Mode.Privileged: mode = Mode.User; result = ""; break;
                case ["configure", "terminal"] when mode == Mode.Privileged: mode = Mode.Configuration; result = ""; break;
                case ["end"] when mode is Mode.Interface or Mode.Configuration: mode = Mode.Privileged; selected = null; channel = null; result = ""; break;
                case ["exit"] when mode != Mode.User:
                    mode = mode switch { Mode.Interface => Mode.Configuration, Mode.Configuration => Mode.Privileged, _ => Mode.User }; selected = null; channel = null; result = ""; break;
                case ["show", "etherchannel", "summary"] when mode is Mode.User or Mode.Privileged: result = ShowChannels(); break;
                case ["show", "etherchannel", "detail"] when mode is Mode.User or Mode.Privileged: result = ShowChannelDetail(); break;
                case ["show", "interfaces", "status"] when mode is Mode.User or Mode.Privileged: result = ShowStatus(); break;
                case ["show", "vlan", "brief"] when mode is Mode.User or Mode.Privileged: result = ShowVlans(); break;
                case ["show", "interfaces", "trunk"] when mode is Mode.User or Mode.Privileged: result = ShowTrunks(); break;
                case ["show", "spanning-tree"] when mode is Mode.User or Mode.Privileged: result = ShowSpanningTree(); break;
                case ["spanning-tree", "priority", var value] when mode == Mode.Configuration:
                    SetBridgePriority(Number(value, "bridge priority")); result = $"Bridge priority {device.BridgePriority}."; break;
                case ["no", "spanning-tree", "priority"] when mode == Mode.Configuration:
                    SetBridgePriority(null); result = $"Bridge priority {SpanningTree.DefaultBridgePriority} (default)."; break;
                case ["spanning-tree", "cost", var value] when mode == Mode.Interface:
                {
                    var cost = Number(value, "port cost");
                    foreach (var t in Targets()) SetPortStp(t, cost, null, true);
                    result = $"Port cost {cost}."; break;
                }
                case ["no", "spanning-tree", "cost"] when mode == Mode.Interface:
                    foreach (var t in Targets()) SetPortStp(t, null, null, true);
                    result = channel is null ? $"Port cost {SpanningTree.DefaultPortCost} (default)." : "Port cost back to the default for the bundle's speed."; break;
                case ["spanning-tree", "port-priority", var value] when mode == Mode.Interface:
                {
                    var priority = Number(value, "port priority");
                    foreach (var t in Targets()) SetPortStp(t, null, priority, false);
                    result = $"Port priority {priority}."; break;
                }
                case ["no", "spanning-tree", "port-priority"] when mode == Mode.Interface:
                    foreach (var t in Targets()) SetPortStp(t, null, null, false); result = $"Port priority {SpanningTree.DefaultPortPriority} (default)."; break;
                case ["show","startup-config"] when mode==Mode.Privileged: result=startup.Show(true);break;
                case ["show","archive","config","differences"] when mode==Mode.Privileged: result=startup.Differences();break;
                case ["copy","running-config","startup-config"] when mode==Mode.Privileged: result=startup.CopyRunning();break;
                case ["reload"] when mode==Mode.Privileged:
                    result="Reload discards unsaved running settings. To restore startup-config, type reload confirm.";break;
                case ["reload","confirm"] when mode==Mode.Privileged:
                    result=startup.Reload();mode=Mode.User;selected=null;channel=null;break;
                case ["show", "running-config"] when mode == Mode.Privileged: result = ShowRunning(); break;
                case ["interface", "port-channel", var number] when mode is Mode.Configuration or Mode.Interface:
                    channel = SelectChannel(Group(number)); selected = null; mode = Mode.Interface; result = ""; break;
                case ["interface", var alias] when mode is Mode.Configuration or Mode.Interface:
                    if (ChannelAlias(alias) is int po) { channel = SelectChannel(po); selected = null; }
                    else { selected = FindPort(alias); channel = null; }
                    mode = Mode.Interface; result = ""; break;
                case ["switchport", "mode", "access"] when mode == Mode.Interface:
                {
                    var targets = Targets();
                    foreach (var t in targets) Update(t, allowed: []);
                    result = $"Access mode, VLAN {string.Join(", ", targets.Select(t => t.Cable.At(device.Id).AccessVlan).Distinct())}."; break;
                }
                case ["switchport", "mode", "trunk"] when mode == Mode.Interface:
                {
                    var targets = Targets();
                    if (targets.Any(t => t.Cable.At(device.Id).TaggedVlans.Count == 0))
                        throw new InvalidOperationException("Choose the trunk VLANs with switchport trunk allowed vlan <list>. This lab has no trunk that allows every VLAN.");
                    result = $"Trunk VLANs: {string.Join("; ", targets.Select(t => Format(t.Cable.At(device.Id).TaggedVlans)).Distinct())}."; break;
                }
                case ["switchport", "access", "vlan", var id] when mode == Mode.Interface:
                {
                    var targets = Targets(); var vlan = Vlan(id);
                    foreach (var t in targets) Update(t, access: vlan);
                    result = targets.Any(t => t.Cable.At(device.Id).TaggedVlans.Count > 0) ? $"Access VLAN stored as {vlan}; it applies once the port returns to access mode." : $"Access VLAN {vlan}.";
                    break;
                }
                case ["switchport", "trunk", "allowed", "vlan", "add" or "remove", var list] when mode == Mode.Interface: result = Trunk(tokens[4], list); break;
                case ["switchport", "trunk", "allowed", "vlan", var list] when mode == Mode.Interface: result = Trunk(null, list); break;
                case ["shutdown"] when mode == Mode.Interface: foreach (var t in Targets()) Update(t, enabled: false); result = channel is null ? "Port disabled." : "Member ports disabled."; break;
                case ["no", "shutdown"] when mode == Mode.Interface:
                {
                    var targets = Targets();
                    foreach (var t in targets) Update(t, enabled: true);
                    result = targets.Any(t => new PortSecurity(lab).ErrDisabled(device, t.Cable))
                        ? "The port is err-disabled by port security. Use shutdown, then no shutdown, to recover it."
                        : channel is null ? "Port enabled." : "Member ports enabled.";
                    break;
                }
                case ["channel-group", var number, "mode", var how] when mode == Mode.Interface:
                {
                    var port = Physical(); var group = Group(number);
                    var chosen = how switch { "active" => ChannelMode.Active, "passive" => ChannelMode.Passive, "on" => ChannelMode.On,
                        _ => throw new InvalidOperationException("Choose channel-group mode active, passive or on.") };
                    result = SetChannel(port, group, chosen); break;
                }
                case ["no", "channel-group"] when mode == Mode.Interface: result = SetChannel(Physical(), null, null); break;
                case ["show", "port-security"] when mode is Mode.User or Mode.Privileged: result = ShowSecurity(); break;
                case ["show", "port-security", "address"] when mode is Mode.User or Mode.Privileged: result = ShowSecureAddresses(); break;
                case ["show", "port-security", "interface", var alias] when mode is Mode.User or Mode.Privileged: result = ShowSecureInterface(FindPort(alias)); break;
                case ["switchport", "port-security"] when mode == Mode.Interface: result = SecureEnable(true); break;
                case ["no", "switchport", "port-security"] when mode == Mode.Interface: result = SecureEnable(false); break;
                case ["switchport", "port-security", "maximum", var value] when mode == Mode.Interface:
                    result = SecureMaximum(Number(value, "maximum number of secure addresses")); break;
                case ["no", "switchport", "port-security", "maximum"] when mode == Mode.Interface: result = SecureMaximum(null); break;
                case ["switchport", "port-security", "violation", var how] when mode == Mode.Interface:
                    result = SecureViolation(how switch { "protect" => SecurityViolation.Protect, "restrict" => SecurityViolation.Restrict, "shutdown" => SecurityViolation.Shutdown,
                        _ => throw new InvalidOperationException("Choose switchport port-security violation protect, restrict or shutdown.") }); break;
                case ["no", "switchport", "port-security", "violation"] when mode == Mode.Interface: result = SecureViolation(null); break;
                case ["switchport", "port-security", "mac-address", var mac] when mode == Mode.Interface: result = SecureMac(mac, true); break;
                case ["no", "switchport", "port-security", "mac-address", var mac] when mode == Mode.Interface: result = SecureMac(mac, false); break;
                case ["show", "ip", "dhcp", "snooping"] when mode is Mode.User or Mode.Privileged: result = ShowSnooping(); break;
                case ["show", "ip", "dhcp", "snooping", "binding"] when mode is Mode.User or Mode.Privileged: result = ShowBindings(); break;
                case ["ip", "dhcp", "snooping"] when mode == Mode.Configuration: result = SetSnooping(true); break;
                case ["no", "ip", "dhcp", "snooping"] when mode == Mode.Configuration: result = SetSnooping(false); break;
                case ["ip", "dhcp", "snooping", "vlan", var list] when mode == Mode.Configuration: result = SnoopingVlans(list, true); break;
                case ["no", "ip", "dhcp", "snooping", "vlan", var list] when mode == Mode.Configuration: result = SnoopingVlans(list, false); break;
                case ["ip", "dhcp", "snooping", "trust"] when mode == Mode.Interface: result = SnoopingTrust(true); break;
                case ["no", "ip", "dhcp", "snooping", "trust"] when mode == Mode.Interface: result = SnoopingTrust(false); break;
                default: throw new InvalidOperationException("Unsupported command in this mode. Type ? for help.");
            }
            return new(true, result);
        }
        catch (InvalidOperationException e) { return new(false, e.Message); }
    }
}
