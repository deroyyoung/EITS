# Routers

Open a router by double-clicking it (with **Connect cable** off) or with **Configure → Open router workspace**. The **Router workspace** has three tabs.

## Port names
Ports are named `Gi0/0`, `Gi0/1`, … in the order the router's cables appear in the lab. Removing a cable can renumber later ports the next time the workspace opens. **Cable the router first**, then configure it.

## Interfaces tab
Select a port to edit **IPv4 address**, **IPv4 prefix or mask** and **Administratively enabled**, then **Apply interface**. This is the same setting as the CLI and the cable inspector. IPv6 interface addresses are set in the cable inspector.

## CLI tab
A small IOS-style CLI. Type `?` at any prompt for the commands available in that mode.

| Mode (prompt) | Commands |
| --- | --- |
| User `RTR01>` | `enable`, `show ip interface brief`, `show ip route`, `show vrrp`, `show vrrp brief` |
| Privileged `RTR01#` | `configure terminal`, `disable`, the `show` commands, `show running-config`, `show startup-config`, `copy running-config startup-config`, `reload`, `reload confirm` |
| Config `RTR01(config)#` | `interface Gi0/n` or `interface Gi0/n.VLAN`, `no interface Gi0/n.VLAN`, `ip route <dest> <mask> <next-hop>`, `no ip route …`, `exit`, `end` |
| Interface `RTR01(config-if)#` | `ip address <IPv4> <mask>`, `no ip address`, `shutdown`, `no shutdown`, `ip helper-address <IPv4>`, `no ip helper-address <IPv4>`, `encapsulation dot1q <VLAN>` (subinterfaces), `vrrp <1-255> ip <IPv4>`, `vrrp <1-255> priority <1-254>`, `vrrp <1-255> preempt`, `no vrrp <1-255> preempt`, `no vrrp <1-255>`, `exit`, `end` |

Example:
```text
enable
configure terminal
interface Gi0/0
ip address 10.77.10.1 255.255.255.0
no shutdown
end
show ip interface brief
```
CLI mode and command history are not saved. Settings are saved when you save the lab.

## Routing table tab
IPv4 and IPv6 connected, static and gateway routes, with type, destination, next hop, port and status. *Eligible* means the next hop is on an active connected subnet; it does not prove the next hop answers.

## Static routes
- CLI: `ip route 10.66.20.0 255.255.255.0 172.20.10.2`.
- Inspector: **Configure → STATIC ROUTES → Destination prefix** (CIDR such as `10.66.20.0/24` or an IPv6 prefix) and **Next-hop IP** → **Add static route**. Existing routes have **Remove … via …** buttons.
- The next hop must be on a directly connected subnet. The most specific matching route wins. Remember the return route.

## Router-on-a-stick (802.1Q subinterfaces)
Use one cable to a switch port that is a trunk for the VLANs. On the router: `interface Gi0/0.10`, `encapsulation dot1q 10`, `ip address …`. The subinterface suffix must equal the VLAN tag. `no interface Gi0/0.10` removes one. No native VLAN is simulated. Walkthrough: [free build C](../tutorials/08-free-build.md#c-router-on-a-stick-routing-between-vlans-15-minutes).

## DHCP relay
Under the client-facing interface or subinterface: `ip helper-address <DHCP server IPv4>`. One helper per interface. The interface's address (giaddr) chooses the DHCP scope, and the server needs a route back. Walkthrough: [free build D](../tutorials/08-free-build.md#d-dhcp-relay-across-vlans-15-minutes).

## Gateway redundancy (VRRP)
VRRP lets two or more routers share one virtual gateway address, so PCs keep working when a router fails. Give each router its own address on the LAN, then the same group and virtual address. PCs use the virtual address as their default gateway.

```text
configure terminal
interface Gi0/0
ip address 10.50.10.2 255.255.255.0
vrrp 1 ip 10.50.10.1
vrrp 1 priority 110
end
show vrrp brief
```

- **Election:** one router per group is **Master** and answers ARP for the virtual address with the virtual MAC `00-00-5E-00-01-<group>`. The others are **Backup**. The highest priority wins (default 100) and the higher interface address breaks a tie. A router whose own interface address is the virtual address is the *address owner* and counts as priority 255.
- **Failover:** when the master's router powers off, its interface is shut down, or its cable goes down, a backup takes over at once. PCs keep the same gateway, and their ARP entry keeps the same virtual MAC, so `arp -a` doesn't change. The packet trace shows which router answered, for example `R02 [VRRP 1 master]`.
- **Preemption:** with preemption on (the default), a recovered higher-priority router takes the master role back. `no vrrp <group> preempt` makes it wait as backup until the current master fails. The address owner always preempts. Each backup decides for itself: a higher-priority backup that may not preempt does not stop a lower one that may.
- **One election per LAN:** routers elect only with the group members they share a layer 2 segment with. Separate LANs can reuse the same group number and virtual address without affecting each other. EITS counts two routers as sharing a segment only when frames pass both ways between them. If something blocks one direction, such as port security dropping one router's frames, EITS splits them into separate elections and both become master. This is a simplification: with one-way loss, a real router that still hears the other's advertisements can stay backup.
- **All routers down:** when no router in the group is up on the PC's LAN, a ping fails with `ARP for 10.50.10.1 got no reply. VRRP group 1 (10.50.10.1) has no router available to answer: no router configured for it is up on this LAN.`
- **Pinging the virtual address:** the master answers. This models RFC 9568's `Accept_Mode` set to true; the RFC's default is false.
- `show vrrp brief` lists each group with priority, owner, preempt, state (Master, Backup, or Init when the interface is down or lacks an address in that subnet), the master's address and the virtual address. `show vrrp` adds the virtual MAC and which router is master.

Groups work on VLAN subinterfaces too. They appear in `show running-config` and `show startup-config`, are restored by `reload confirm`, are kept by the cable inspector, and are saved with the lab. Labs without them save exactly as before. An interface holds up to 16 groups.

Simplifications, compared with VRRP version 3 (RFC 9568) and Cisco IOS:
- Elections are instant. There are no advertisements, timers or skew.
- One virtual address per group. No authentication, IPv6 groups or HSRP.
- Which router is master is runtime state. Reopening a lab starts a fresh election.
- **Object tracking is not simulated.** If the master loses its *other* interface, it stays master and traffic fails with `has no route`. Lower its priority by hand, as tracking would.

## Startup configuration
`copy running-config startup-config` saves a snapshot inside the device; `show startup-config` displays it; `reload` warns and `reload confirm` restores the snapshot and resets the CLI. The snapshot covers the hostname, static routes, VRRP groups, subinterfaces, and the administrative settings of the router's own cable ends. It does not cover device position, the far end of cables, link state, sessions or removed cables. Reload clears the router's learned ARP entries. A hostname clash cancels the whole restore. The snapshot is kept when you save the lab.

## Real Cisco IOS differences
EITS accepts only the commands above, abbreviations are not supported, and there is no dynamic routing, NAT or ACL on routers (use a firewall device).
