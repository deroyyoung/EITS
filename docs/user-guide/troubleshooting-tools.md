# Troubleshooting tools

## Console (main window)
Runs [simulated commands](command-reference.md) on the **selected device**. Enter a command and press **Enter** or **Run**. **Help** prints the command list; **Clear** empties the output. ↑/↓ recall commands; Esc clears the line. Credential commands are shown as `[credential command hidden]` and are not kept in history. History resets when you select another device.

## Packet trace
Select the source device, type a destination IP or device name after **From selected device →**, and click **Send ping** (or press Enter). The result and every step appear below. **‹ Prev** / **Next ›** step through the path and highlight each device and cable on the canvas; a failed step is highlighted in a warning colour. If the lab changes, send a new ping. Explicit pings (here, in the Console or in a terminal) also teach devices ARP entries.

### Reading a trace
- First line: `PASS  <device> replied from <address>.` or `FAIL  <reason>`.
- `PC01  10.77.10.10 → 10.77.20.10  Icmp` — source, destination and protocol.
- `ARP 10.77.10.1: SW01 [VLAN 10] → RTR01` — the next hop being resolved and the switches and VLANs crossed. IPv6 shows `Neighbor Discovery`.
- `Reply` — everything after it is the return path.
- Common failures: `has no usable IPv4 address or route` (no address or gateway), `has no route to …` (missing route, often on the return path), `ARP for … got no reply` (wrong VLAN, cable down, wrong address), `<firewall> blocked <protocol>` (rule needed), `Routing loop at …`.
EITS traces explain the simulator's decisions; they are not packet captures like Wireshark.

## Address Plan
**Address Plan** (above the canvas) opens a read-only IPv4 review.
- **Subnets:** each configured prefix, dotted mask, usable range, VLAN hints, gateways, DHCP pools and adapters.
- **Warnings:** overlapping subnets or pools, unusable gateways, and pool addresses without a matching lease.
Warnings are hints, not verdicts: isolated networks may reuse addresses on purpose. It never changes the lab.

## Event log
The **Event log** tab lists changes, tests and grades for this lab, newest first. The newest 300 events are kept and saved with the lab.

## Other commands worth knowing
`subnet 10.77.10.129/26` or `subnet 10.77.10.129 255.255.255.192` calculates a network. `getmac`, `arp -a` and `ipconfig /all` show simulated MAC addresses and neighbours. `roles` summarises a server.

### Simulated MAC addresses and ARP
Every adapter has a stable simulated MAC address. Router VLAN subinterfaces share their physical port's MAC but keep separate ARP entries. Only explicit tests (ping, tracert, **Send ping**) learn ARP entries, and only for IPv4 next hops (not remote hosts). Grading, background checks and IPv6 do not add entries, and the cache is not saved.

## Offline help
**Help → Documentation** is a searchable set of concept notes (subnets, ARP, VLANs, routes, DNS, DHCP, AD DS, Group Policy, permissions, packet traces, and study-only notes on OSPF, BGP and NAT), each with an optional official reference link that opens in your browser only when you click it. **Help → Tutorials** has short step-by-step walkthroughs. Both work offline.
