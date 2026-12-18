# Switches and VLANs

Open a switch by double-clicking it or with **Configure → Open switch workspace**.

## Port names
`Gi1/0/1`, `Gi1/0/2`, … in the order the switch's cables appear in the lab. Removing a cable can renumber later ports.

## Access ports and trunks
- An **access port** carries one untagged VLAN (default VLAN 1).
- A port with a list of **trunk VLANs** is a trunk that carries those VLANs tagged (802.1Q). There is no "allow all" trunk: list the VLANs. Up to 128 VLANs per trunk. No native VLAN is simulated.

## Ports tab
Shows each port's peer, link and administrative state and VLANs. Select a port, choose **Access** (with **Access VLAN (1–4094)**) or **Trunk** (with **Trunk VLANs, such as 10,20 or 10-12**), set **Administratively enabled**, and click **Apply port**. The Ports tab, the CLI and the cable inspector all edit the same setting.

## VLANs tab
Each VLAN in use, its access ports and the trunks carrying it.

## CLI tab
| Mode | Commands |
| --- | --- |
| `SW01>` | `enable`, `show interfaces status`, `show vlan brief`, `show interfaces trunk`, `show spanning-tree`, `show etherchannel summary`, `show etherchannel detail`, `show port-security`, `show port-security address`, `show port-security interface <port>`, `show ip dhcp snooping`, `show ip dhcp snooping binding` |
| `SW01#` | `configure terminal`, `disable`, the `show` commands, `show running-config`, `show startup-config`, `copy running-config startup-config`, `reload`, `reload confirm` |
| `SW01(config)#` | `interface Gi1/0/n`, `interface port-channel <n>` (or `interface Po<n>`), `spanning-tree priority <0-61440>`, `ip dhcp snooping`, `no ip dhcp snooping`, `ip dhcp snooping vlan <list>`, `no ip dhcp snooping vlan <list>`, `exit`, `end` |
| `SW01(config-if)#` | `switchport mode access`, `switchport access vlan <1-4094>`, `switchport trunk allowed vlan <list>`, `switchport trunk allowed vlan add <list>`, `switchport trunk allowed vlan remove <list>`, `shutdown`, `no shutdown`, `spanning-tree cost <1-200000000>`, `spanning-tree port-priority <0-240>`, `channel-group <1-64> mode active\|passive\|on`, `no channel-group`, `switchport port-security`, `switchport port-security maximum <1-64>`, `switchport port-security violation protect\|restrict\|shutdown`, `switchport port-security mac-address <mac>`, `no switchport port-security`, `ip dhcp snooping trust`, `no ip dhcp snooping trust`, `exit`, `end` |

```text
enable
show interfaces status
configure terminal
interface Gi1/0/1
switchport access vlan 10
interface Gi1/0/3
switchport trunk allowed vlan 10,20
switchport trunk allowed vlan add 30-31
end
show interfaces trunk
```
`switchport mode access` turns a trunk back into an access port. `remove` keeps at least one VLAN on a trunk. Startup configuration works as for [routers](routers.md#startup-configuration). In the 1.1 preview, type `show ?` for next keywords or `sh?` for matching keywords, then enter the full command. After `enable`, `show archive config differences` compares running and startup text without changing either.

## Rapid Spanning Tree

Switches run a simulated Rapid Spanning Tree (RSTP, IEEE 802.1D-2004/802.1w) on any topology you build, so you can cable redundant links between switches without creating a loop. The switch with the lowest bridge ID (priority, then MAC address) becomes the root. Each other switch chooses as its **root port** the port with the lowest total path cost to the root. Ties are broken by the neighbor's bridge ID, then the neighbor's port ID. On each switch-to-switch link, the end with the better root path is the **designated** port. If the far end is that switch's root port, the link is part of the tree and both ends forward. Otherwise the link is redundant, and the far end is an **alternate** port that discards frames. Only root and designated ports forward. Ports facing routers, firewalls, PCs and servers are **edge** designated ports. A port whose cable or peer is down is **disabled**.

The packet simulator uses the same tree: frames never leave or enter a discarding switch port, so pings and traces follow the tree through the root, not the shortest cable path. When a link or switch fails, the tree is recalculated on the next frame and an alternate port takes over. Restoring the link restores the original tree.

```text
show spanning-tree
configure terminal
spanning-tree priority 4096
interface Gi1/0/2
spanning-tree cost 40000
spanning-tree port-priority 64
end
```

`show spanning-tree` lists the root bridge, this switch's bridge ID, root cost and root port, and each port's role (`Root`, `Desg`, `Altn`, `Disb`), state (`FWD`, `BLK`, `DIS`), cost and `priority.number`. In global configuration mode, `spanning-tree priority <0-61440>` sets the bridge priority in steps of 4096; the default is 32768. On an interface, `spanning-tree cost <1-200000000>` sets the port's path cost; the default is 20000, the 802.1D-2004 value for the 1 Gb/s ports every simulated switch has. `spanning-tree port-priority <0-240>` sets the port priority in steps of 16; the default is 128. The `no` form of each command returns it to the default. These settings appear in `show running-config`, are part of `copy running-config startup-config` and `reload confirm`, and are kept when you save the lab. Labs without them save exactly as before.

Simplifications in this first release ([Cisco STP reference](https://www.cisco.com/c/en/us/td/docs/switches/lan/c9000/lyr2-fwd/stp/stp-configuration-guide/m-stp.html)):

- There is one common spanning tree for all VLANs, not per-VLAN (Rapid PVST+) or MST instances. A blocked trunk blocks every VLAN on it, so a VLAN that is allowed only on a blocked trunk is cut off. This is a real risk of a common tree.
- Every switch-to-switch cable is a point-to-point link, so there are no backup ports. Parallel cables between two switches that are not bundled into a port-channel are redundant links: one forwards and the others are alternate ports. Port priority breaks the tie between them.
- Convergence is immediate. The proposal/agreement handshake, timers, BPDU contents and topology-change flushing are not simulated.
- Spanning tree cannot be turned off, and there is no BPDU guard, root guard or PortFast setting. Ports facing non-switch devices are always edge ports.

## EtherChannel and LACP

Two switches can share up to 8 parallel cables. Use **Connect cable** on the same pair of switches again to add another. Any other pair of devices still gets one cable. Put matching ports on both switches into a channel group, and the cables act as one logical **port-channel**:

```text
configure terminal
interface Gi1/0/1
channel-group 1 mode active
interface Gi1/0/2
channel-group 1 mode active
end
show etherchannel summary
show etherchannel detail
```

`channel-group <1-64> mode active|passive|on` adds the port to `Port-channel<n>`, and `no channel-group` removes it. Each end has its own group number, so SW01's Po1 can pair with SW02's Po3. `active` and `passive` use LACP: a bundle forms when at least one end is active. Two passive ends never start negotiation. `on` is a static bundle without LACP, and it needs `on` at the far end. Every port in a group uses the same mode, and a group holds at most 8 ports.

A member port is **bundled** (`P`) only when:
- its cable and both ends are up,
- it reaches the same switch and group as the group's first member that faces a channel group on a switch (its reference member, chosen in port order whether or not its link is up),
- the two ends' modes are compatible,
- its access or trunk VLAN settings match the reference member on both switches,
- and its `spanning-tree cost` and `spanning-tree port-priority` match the reference member on both switches.

A failed link lowers capacity or takes the port-channel down. It never changes which switch the group pairs with or which VLAN settings the other members must match.

Otherwise it is **suspended** (`s`) and carries no frames in any VLAN. A member whose link is down shows `D`. `show etherchannel detail` gives the reason for each suspended port. `interface port-channel <n>` (or `interface Po<n>`) applies `switchport` and `shutdown` commands to every member at once, so the VLAN settings stay consistent. The port-channel is up (`SU`) while at least one member is bundled. Its capacity is 1 Gb/s per bundled member.

Spanning tree sees a bundled port-channel as one port, listed as `Po<n>` in `show spanning-tree`. All bundled members take that port's role, so they forward together or block together. Its default cost follows its bandwidth: 20000 divided by the number of bundled members, for example 10000 for two. `spanning-tree cost` and `spanning-tree port-priority` under `interface port-channel <n>` set every member. A member with different values is suspended, so all bundled members share them. The bundle's port ID uses the port number of its first member, even while that member is down, so a member failure changes neither the bundle's settings nor its tie-breaking. A member that cannot bundle is disabled (`Disb`) for spanning tree. Without a channel group, parallel cables are separate redundant links, so spanning tree blocks all but one of them.

The packet simulator treats a port-channel as one link. Each sender's frames leave a switch on one bundled member, chosen like source-MAC load balancing: the last byte of the sender's simulated MAC, modulo the number of bundled members, in port order. The same sender always uses the same member. If that member fails, its traffic moves to a remaining member, so the bundle keeps working at reduced capacity. If every member is down, the port-channel is down and nothing crosses it. Traces show `Po<n>` on hops that arrive over a bundle. Channel groups appear in `show running-config` and `show startup-config`, are restored by `reload confirm`, and are kept when you save the lab. Labs without them save exactly as before.

Simplifications:

- Negotiation is immediate. LACP frames, timers, system and port priorities, and hot-standby members are not simulated.
- A port that cannot bundle is suspended. A real switch may instead run it as an individual port, and a static `on` port facing a non-channel port would still forward there.
- Source-MAC load balancing is the only method; there is no `port-channel load-balance` command. Capacity is informational, because the simulator does not model bandwidth or congestion.
- The canvas draws parallel cables on top of each other. Use the switch workspace's ports and CLI to tell them apart.

## Port security

A secured switch access port accepts frames only from approved MAC addresses. Each host's simulated MAC is shown by `ipconfig /all` on that PC.

```text
configure terminal
interface Gi1/0/3
switchport port-security
switchport port-security maximum 2
switchport port-security violation restrict
switchport port-security mac-address 0201.a2b3.c4d5
end
show port-security
show port-security address
show port-security interface Gi1/0/3
```

- `switchport port-security` turns it on. Only access ports outside a port-channel can be secured. A secured port can't become a trunk or join a channel group until you use `no switchport port-security`, which also clears its addresses and counters.
- `maximum <1-64>` sets how many addresses the port accepts (default 1). Static addresses from `mac-address` count toward it. Other addresses are learned as **SecureDynamic** in the order their traffic arrives, until the port is full. The CLI accepts `0201.a2b3.c4d5`, `02-01-A2-B3-C4-D5` or `02:01:a2:b3:c4:d5`. Multicast, broadcast and all-zero addresses are rejected.
- A frame from any other address is a violation. `protect` drops it silently. `restrict` drops it and increases the violation count. `shutdown` (the default) also **err-disables** the port, so it carries nothing until you enter `shutdown`, then `no shutdown`. Bringing the port down this way also forgets its learned addresses. `show interfaces status` and the Ports tab show `err-disabled`. Spanning tree treats the cable as down, and the far switch or router shows its end as `notconnect` or down. Violations are written to the lab log.

Only a console ping or other command that sends traffic learns addresses or records violations. Checks, graders and the packet simulator see the current state without changing it. A failed ping explains when port security dropped the frame or the port is err-disabled. Port-security settings appear in `show running-config` and `show startup-config`, are restored by `reload confirm`, and are saved with the lab. Labs without them save exactly as before. The canvas cable inspector keeps port-security settings when you apply cable changes, refuses tagged VLANs on a secured port, and clearing **Port enabled** acts like `shutdown`.

Simplifications:

- Learned addresses, violation counts and the err-disabled state are runtime state. Saving and reopening the lab or `reload confirm` clears them. `sticky` learning, aging and automatic err-disable recovery are not simulated.
- One secure address list covers the port; there are no per-VLAN or voice-VLAN limits.
- The usual violation is more hosts behind a secured port than its maximum, for example a small switch plugged into a desk port, or a static address that doesn't match the attached host.

## DHCP snooping

DHCP snooping stops a rogue DHCP server from handing out addresses. A snooping switch drops DHCP server replies that arrive on an **untrusted** port. Every port is untrusted until you trust it, so trust only the ports that face your real DHCP server or the router that relays for it.

```text
configure terminal
ip dhcp snooping vlan 1,10
ip dhcp snooping
interface Gi1/0/1
ip dhcp snooping trust
end
show ip dhcp snooping
show ip dhcp snooping binding
```

- Snooping is active on a VLAN only when `ip dhcp snooping` is on and the VLAN is listed with `ip dhcp snooping vlan <list>`. `no ip dhcp snooping` turns it off and clears the binding table, but keeps the VLAN list and trusted ports.
- `ip dhcp snooping trust` on an interface (or on `interface port-channel <n>` for all its members) lets replies in through that port. Trust the whole port-channel: each sender's frames pick a bundle member from its own MAC, so a reply can arrive on a different member than the request left on. `no ip dhcp snooping trust` returns it to untrusted.
- `ipconfig /renew` checks every snooping switch on the reply's own path from the server or relay to the client, and on the relay's far side between the server and the router. A dropped reply is named in the result, for example `SW01: DHCP snooping dropped the reply from SRV02 on untrusted port Gi1/0/2 (VLAN 1).` When the switch drops one of two servers' offers, the client leases from the other instead of reporting duplicate offers.
- Each lease that passes a snooping switch is recorded in `show ip dhcp snooping binding` with the client's simulated MAC, address, VLAN and port. A binding is removed when the client no longer holds that address, the cable is removed, the port stops carrying that VLAN or the VLAN stops being snooped.

Snooping settings appear in `show running-config` and `show startup-config`, are restored by `reload confirm`, and are saved with the lab. Labs without them save exactly as before.

Simplifications, compared with Cisco IOS DHCP snooping:

- The binding table is runtime state. Saving and reopening the lab or `reload confirm` empties it, and clients add their entries again when they renew. Leases never expire in EITS, so bindings show `infinite`. There is no binding database agent.
- Option 82 insertion, rate limits, source-MAC verification, IP Source Guard and Dynamic ARP Inspection are not simulated. Client requests are never dropped; only server replies are checked.

## Not simulated
There is no general-purpose learned MAC forwarding table or `show mac address-table` command. The secure MAC list shown by `show port-security address` is not a forwarding table. There is also no per-VLAN spanning tree (Rapid PVST+), MST, or voice VLANs. The CLI never touches a real switch.
