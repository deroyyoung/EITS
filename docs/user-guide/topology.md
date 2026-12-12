# Topology: devices and cables

## Device types
| DEVICES rail | Card label | Name prefix | Has a window | Network ports |
| --- | --- | --- | --- | --- |
| Router | ROUTER | RTR | [Router workspace](routers.md) | many (one per cable) |
| Switch | SWITCH | SW | [Switch workspace](switches-and-vlans.md) | many |
| Firewall | FIREWALL | FW | [Firewall workspace](firewalls.md) | many |
| Windows Server | SERVER 2022 | SRV | [Server desktop](windows-server.md) | one |
| Computer | WORKSTATION | PC | [PC desktop](windows-pc.md) | one |
| Printer | PRINTER | PRN | none | one |

Names are assigned in order (`PC01`, `PC02` …). Rename a device in **Configure → Device name** (letters, digits, `-` and `_`, up to 64 characters, unique in the lab). Limits: 128 devices and 512 cables per lab.

## Adding and moving
On the **DEVICES** rail, click a device (it appears in the visible area) or drag it to a spot. Drag cards to move them.

## Cables
1. Click **Connect cable** on the canvas toolbar, or press **C** while the canvas has focus. The caption reads *CABLE MODE • PICK FIRST DEVICE*.
2. Click the first device, then the second. The cable is created and selected.
3. Endpoints (PC, server, printer) accept only one cable. Two devices can have only one cable between them.

Select a cable by clicking its line. In **Configure**:
- **Cable connected** — the "plugged in" state.
- **<DEVICE> PORT → Port enabled** for each end (like `shutdown`/`no shutdown`).
- Switch ends: **Access VLAN** (1–4094) and **Tagged VLANs, comma-separated**. Leave tagged blank for an access port.
- Router and firewall ends: the interface's IPv4/IPv6 address, prefix and optional gateway/DNS.
- Click **Apply cable & ports**.

A cable is up only when it is connected, both ports are enabled and both devices are powered on.

## Addressing endpoints
PCs, servers and printers have one address set in **Configure**: **IPv4 address**, **IPv4 prefix or mask** (`24` or `255.255.255.0`), **IPv4 gateway (optional)**, **IPv6 address**, **IPv6 prefix**, **IPv6 gateway (optional)**, **DNS server (optional)**. Click **Apply device configuration**. If two devices on the same link share an address, a ping to that address fails and the message mentions the duplicate.

## Power
Untick **Power on** and apply to switch a device off. Its card fades and its cables go down. Powering off a PC signs it out.
