namespace Eits.Core;

/// <summary>
/// Simulated DHCP snooping on lab switches. A switch with snooping on for a VLAN drops DHCP server messages
/// (offers and acknowledgements) that enter it on an untrusted port, and learns a binding for each lease it lets through.
/// It reads and edits only lab state; nothing here touches the host or a real network.
/// </summary>
/// <remarks>
/// Modeled on Cisco IOS DHCP snooping, which the IETF does not standardize: <c>ip dhcp snooping</c>,
/// <c>ip dhcp snooping vlan</c>, <c>ip dhcp snooping trust</c>, and the binding table.
/// Simplified: no option 82 insertion, rate limits, MAC verification, binding database agent,
/// IP source guard or dynamic ARP inspection. Leases in EITS do not expire, so bindings show "infinite".
/// </remarks>
public sealed class DhcpSnooping(LabState lab)
{
    /// <summary>Most VLANs one switch may list, matching the trunk limit.</summary>
    public const int MaxVlans = SwitchConsole.MaxAllowedVlans;
    /// <summary>Most bindings kept for the whole lab, so a long session cannot grow without bound.</summary>
    public const int MaxBindings = 4096;

    /// <param name="Cable">The client-facing port the lease's client sits behind on this switch.</param>
    public sealed record Binding(Guid Switch, int Vlan, Guid Cable, Guid Client, string Address, string Mac);
    public sealed record BindingRow(string Mac, string Address, int Vlan, string Port, string Client);

    public static bool Valid(bool? enabled, List<int>? vlans, bool isSwitch) =>
        enabled is null or true &&
        (vlans is null || vlans.Count is >= 1 and <= MaxVlans && vlans.All(v => v is >= 1 and <= 4094) && vlans.Distinct().Count() == vlans.Count) &&
        (isSwitch || enabled is null && vlans is null);
    public static bool ValidTrust(bool? trust, bool isSwitch) => trust is null || trust == true && isSwitch;

    /// <summary>True when the switch is snooping this VLAN: snooping is on globally and the VLAN is listed.</summary>
    public static bool Active(Device sw, int vlan) =>
        sw.Kind == DeviceKind.Switch && sw.Online && sw.DhcpSnooping == true && sw.SnoopingVlans?.Contains(vlan) == true;

    public string Alias(Device sw, Guid cable)
    {
        var index = lab.Links.Where(l => l.Has(sw.Id)).Select(l => l.Id).ToList().IndexOf(cable);
        return index < 0 ? "a removed port" : $"Gi1/0/{index + 1}";
    }

    /// <summary>Why a DHCP server message from <paramref name="sender"/> entering <paramref name="sw"/> on this cable is dropped; null when it is let through.</summary>
    public string? Drop(Device sw, Guid cable, int vlan, string sender)
    {
        if (!Active(sw, vlan)) return null;
        var link = lab.Links.FirstOrDefault(l => l.Id == cable);
        if (link is null || !link.Has(sw.Id) || link.At(sw.Id).SnoopingTrust == true) return null;
        return $"{sw.Name}: DHCP snooping dropped the reply from {sender} on untrusted port {Alias(sw, cable)} (VLAN {vlan}).";
    }

    /// <summary>
    /// Checks the server's reply against every snooping switch on <paramref name="reply"/>, the sender's own layer 2 path to the
    /// client. Each step records the cable the reply entered that switch by. The path is taken in the reply's direction because
    /// an EtherChannel picks its member from the sender's MAC, so the reply may cross a different member than the request did.
    /// The switch nearest the sender is checked first, because that is the one that drops it.
    /// </summary>
    public string? DropOnReply(Device sender, IReadOnlyList<NetworkEngine.FrameStep> reply)
    {
        foreach (var step in reply)
            if (step.Vlan is int vlan && lab.Get(step.DeviceId) is { Kind: DeviceKind.Switch } sw &&
                Drop(sw, step.CableId, vlan, sender.Name) is { } dropped)
                return dropped;
        return null;
    }

    /// <summary>Records a binding on every snooping switch the acknowledged lease passed through.</summary>
    public void Learn(IReadOnlyList<NetworkEngine.FrameStep> path, NetworkEngine.Interface client, string address)
    {
        var mac = AdapterMac.Of(client);
        foreach (var step in path)
        {
            if (step.Vlan is not int vlan || lab.Get(step.DeviceId) is not { Kind: DeviceKind.Switch } sw || !Active(sw, vlan)) continue;
            lab.SnoopingBindings.RemoveAll(b => b.Switch == sw.Id && (b.Client == client.Device.Id || b.Address == address && b.Vlan == vlan));
            if (lab.SnoopingBindings.Count >= MaxBindings) lab.SnoopingBindings.RemoveAt(0);
            lab.SnoopingBindings.Add(new(sw.Id, vlan, step.CableId, client.Device.Id, address, mac));
        }
    }

    /// <summary>Bindings still true in the lab: the client still holds the address and its lease has not expired, the port is still cabled and still carries the VLAN, and the VLAN is still snooped.</summary>
    public IReadOnlyList<BindingRow> Bindings(Device sw)
    {
        lab.SnoopingBindings.RemoveAll(b => !Current(b));
        return lab.SnoopingBindings.Where(b => b.Switch == sw.Id)
            .Select(b => new BindingRow(b.Mac.Replace('-', ':'), b.Address, b.Vlan, Alias(sw, b.Cable), lab.Get(b.Client).Name))
            .OrderBy(r => r.Vlan).ThenBy(r => r.Address, StringComparer.Ordinal).ToArray();
    }
    bool Current(Binding b) =>
        lab.Devices.FirstOrDefault(d => d.Id == b.Switch) is { } sw && Active(sw, b.Vlan) &&
        lab.Devices.FirstOrDefault(d => d.Id == b.Client) is { } client && client.Network.IPv4 == b.Address && !DhcpLeases.Expired(lab, client) &&
        lab.Links.FirstOrDefault(l => l.Id == b.Cable && l.Has(sw.Id)) is { } link && Carries(link.At(sw.Id), b.Vlan);
    static bool Carries(Port port, int vlan) => port.TaggedVlans.Count > 0 ? port.TaggedVlans.Contains(vlan) : port.AccessVlan == vlan;

    /// <summary>Forgets this switch's bindings, as turning snooping off or reloading does.</summary>
    public void Clear(Device sw) => lab.SnoopingBindings.RemoveAll(b => b.Switch == sw.Id);
}
