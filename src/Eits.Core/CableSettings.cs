namespace Eits.Core;

/// <summary>The settings the canvas cable inspector edits on one end of a cable.</summary>
public sealed record PortEdit(bool Enabled, int AccessVlan, IReadOnlyList<int> TaggedVlans, Addressing Network);

/// <summary>
/// Applies the cable inspector's edits in place, so settings the inspector does not show (port security, EtherChannel,
/// spanning tree, router subinterfaces, DHCP relay, VRRP and access list bindings) are kept. Both ends are checked before either changes.
/// </summary>
public static class CableSettings
{
    public static void Apply(LabState lab, Link cable, bool enabled, PortEdit a, PortEdit b)
    {
        Check(lab.Get(cable.A), cable.PortA, a);
        Check(lab.Get(cable.B), cable.PortB, b);
        cable.Enabled = enabled;
        Update(lab, lab.Get(cable.A), cable, cable.PortA, a);
        Update(lab, lab.Get(cable.B), cable, cable.PortB, b);
    }
    static void Check(Device owner, Port port, PortEdit edit)
    {
        if (edit.AccessVlan is < 1 or > 4094 || edit.TaggedVlans.Any(v => v is < 1 or > 4094))
            throw new InvalidOperationException("VLAN IDs must be from 1 to 4094.");
        if (owner.Kind == DeviceKind.Switch && port.SecurePort == true && edit.TaggedVlans.Count > 0)
            throw new InvalidOperationException($"{owner.Name}'s port has port security, which needs an access port. Use no switchport port-security first.");
    }
    static void Update(LabState lab, Device owner, Link cable, Port port, PortEdit edit)
    {
        // Disabling a port is a shutdown: it clears learned secure addresses and recovers an err-disabled port.
        if (port.Enabled && !edit.Enabled) new PortSecurity(lab).Reset(owner, cable, false);
        port.Enabled = edit.Enabled;
        port.AccessVlan = edit.AccessVlan;
        port.TaggedVlans = [.. edit.TaggedVlans.Distinct()];
        // The inspector's address editor has no DHCP relay, VRRP or access list fields, so keep what the port already has.
        port.Network = edit.Network with { DhcpHelper = port.Network.DhcpHelper, AclIn = port.Network.AclIn, AclOut = port.Network.AclOut, Vrrp = port.Network.Vrrp };
    }
}
