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
| User `RTR01>` | `enable`, `show ip interface brief`, `show ip interface <Gi0/n[.VLAN]>`, `show ip route`, `show access-lists [<name>]`, `show vrrp [brief]` |
| Privileged `RTR01#` | `configure terminal`, `disable`, the `show` commands, `show running-config`, `show startup-config`, `copy running-config startup-config`, `reload`, `reload confirm`, `clear access-list counters [<name>]` |
| Config `RTR01(config)#` | `interface Gi0/n` or `interface Gi0/n.VLAN`, `no interface Gi0/n.VLAN`, `ip route <dest> <mask> <next-hop>`, `no ip route …`, `ip access-list extended <name>`, `no ip access-list extended <name>`, `exit`, `end` |
| Access list `RTR01(config-ext-nacl)#` | `[<sequence>] permit\|deny ip <source> <destination>`, `no <sequence>`, `exit`, `end` |
| Interface `RTR01(config-if)#` | `ip address <IPv4> <mask>`, `no ip address`, `shutdown`, `no shutdown`, `ip helper-address <IPv4>`, `no ip helper-address <IPv4>`, `encapsulation dot1q <VLAN>` (subinterfaces), `ip access-group <name> in\|out`, `no ip access-group [<name>] in\|out`, `vrrp <1-255> ip <IPv4>`, `vrrp <1-255> priority <1-254>`, `vrrp <1-255> preempt`, `no vrrp <1-255> preempt`, `no vrrp <1-255>`, `exit`, `end` |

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

## OSPF

Routers can learn routes from each other with single-area OSPFv2 for IPv4. Turn it on and choose interfaces with `network` statements, which use a wildcard mask:

```text
configure terminal
router ospf 1
network 10.0.0.0 0.255.255.255 area 0
passive-interface Gi0/2
router-id 1.1.1.1
interface Gi0/1
ip ospf cost 10
end
show ip ospf
show ip ospf neighbor
show ip ospf interface brief
show ip route
```

- An interface runs OSPF when its IPv4 address matches a `network` statement: the address bits where the wildcard has 0s must match. `0.0.0.255` covers a /24. A subnet mask typed in place of a wildcard is accepted, as on IOS, with a hint. Only `area 0` is accepted. One OSPF process per router; `no router ospf <id>` removes it.
- Two routers become **FULL** neighbors when both interfaces run OSPF, neither is passive, simulated frames reach each other in both directions, and their subnet and mask, hello interval and dead interval match and their router IDs differ. VLANs, spanning tree, port-channels and port security on the switches between them all matter. `show ip ospf interface` explains a mismatch it can see, such as different timers, masks or duplicate router IDs.
- `passive-interface <Gi0/n[.VLAN]>` still advertises the interface's network but forms no neighbors on it, which suits a LAN. `router-id` sets the router ID; otherwise it is the highest IPv4 address on an interface that is up.
- `ip ospf cost <1-65535>` sets the interface cost (default 1, for the 1 Gb/s ports every simulated router has). `ip ospf hello-interval` and `ip ospf dead-interval` (defaults 10 and four times the hello) must match on both ends. The `no` forms return to the defaults.
- Each router computes shortest paths over its neighbors, adding up the cost of each outgoing interface, and installs `O` routes with administrative distance 110: `O 10.3.0.0/24 [110/2] via 10.0.13.2, Gi0/1`. A connected or static route for the same prefix wins; a longer prefix always wins. Changes take effect at once: shut a link or change a cost and the next ping follows the new path.

OSPF settings appear in `show running-config` and `show startup-config`, are restored by `reload confirm`, and are saved with the lab. Labs without them save exactly as before. Checks and graders read the same computed state, so they never change the lab.

Modeled on [RFC 2328](https://www.rfc-editor.org/rfc/rfc2328):

- Neighbor checks follow §10.5, Receiving Hello Packets: the network mask, HelloInterval and RouterDeadInterval must match. A duplicate router ID, which §10.5 does not check, is also refused here, because it breaks the link-state database.
- Each router advertises a stub link for every OSPF interface that is up, as in a router-LSA (§12.4.1.1). A passive interface still advertises its stub link but sends no hellos. An interface whose cable or far switch port is down, including err-disabled, advertises nothing (§9.3, interface state Down).
- Routes come from the shortest-path tree (§16.1), with link costs taken from the outgoing interfaces (§12.4.1). Stub networks are then added (§16.1, second stage). Changes are recalculated at once, which matches the eventual result of §13's flooding and §16's recalculation.
- Administrative distance 110, the `O` code and the CLI syntax follow Cisco IOS, not the RFC.

Simplifications:

- Neighbors and routes are computed from the current lab. Hello packets, timers counting down, neighbor states other than FULL, DR/BDR election, LSA types and flooding, and `clear ip ospf process` are not simulated. A router-ID change applies immediately.
- A failed cable, switch or router withdraws its routes at once, and recovery restores the same routes. Real OSPF reacts at once only when a router's own interface goes down. A failure further away, such as a switch between two routers, is noticed when the RouterDeadInterval expires (§10.3, InactivityTimer; 40 seconds by default). Learned routes are not saved with the lab: a reopened lab recomputes them from the saved configuration and the current links.
- Single area only: no area types, summarization, virtual links, authentication, default-route origination or redistribution.
- When two paths cost the same, one is chosen in router-ID order; equal-cost load sharing is not simulated. OSPF is IPv4 only (no OSPFv3).

Walkthrough: [Tutorial 12, small-office routing](../tutorials/12-small-office-routing-lab.md) breaks a link in an OSPF triangle and verifies recovery.

## Static NAT

A router can give an inside host a fixed public address with static one-to-one NAT for IPv4:

```text
configure terminal
interface Gi0/0
ip nat inside
interface Gi0/1
ip nat outside
exit
ip nat inside source static 10.1.0.10 203.0.113.10
end
show ip nat translations
```

- `ip nat inside` and `ip nat outside` mark a port or VLAN subinterface. `ip nat inside source static <local> <global>` maps an inside host's address to a global one. Each local and each global address can appear in only one entry, and an address can't be both. `no` forms remove them.
- A packet that enters an inside interface and leaves an outside interface has its source changed from the local to the global address after routing. A packet that enters an outside interface addressed to a global address has its destination changed to the local address before routing. Replies are translated the other way, so the inside host can reach outside servers, and outside hosts can reach it at its global address. Traffic between two inside interfaces, or with no matching entry, is not translated.
- If the global address is in the outside interface's subnet, the router answers ARP for it, as IOS does for static entries. Otherwise the outside network needs a route to the global address through the router.
- Choose a global address nobody else uses. EITS refuses one of the router's own interface addresses, and if an interface is later given a global's address, the router keeps that address for itself. A global that another device already uses is accepted, because the router can't know about it. Pings then fail and name the device that took the reply, such as `the reply to 203.0.113.2 reached RTR02 instead of PC02`.
- NAT works with static and OSPF routes alike. Advertise only the outside link into OSPF. If the private inside network is advertised too, outside routers learn it and NAT is no longer what makes replies come back.
- Packet trace shows each translation, such as `RTR01: NAT inside source 10.1.0.10 → 203.0.113.10`. `show ip nat translations` lists the static entries and the inside and outside interfaces.

NAT settings appear in `show running-config` and `show startup-config`, are restored by `reload confirm`, and are saved with the lab. Labs without them save exactly as before.

Modeled on [RFC 2663](https://www.rfc-editor.org/rfc/rfc2663) §4.1.1 (Basic NAT) and [RFC 3022](https://www.rfc-editor.org/rfc/rfc3022) §2.1 (Basic NAT operation) and §4.1 (translating IP headers): only the IP addresses are translated, in both directions, with a static address binding (RFC 3022 §2.3, static address assignment). The inside/outside interface roles, the order of routing and translation, ARP for global addresses and the CLI follow Cisco IOS.

Simplifications:

- Static one-to-one mappings only. Dynamic pools, port address translation (NAPT/PAT, RFC 3022 §2.2), port forwarding and translation timeouts are not simulated, so there is no translation table that changes as traffic passes.
- IPv4 only. Application payloads that carry addresses (RFC 3022 §4.3, such as FTP) are not adjusted, because the simulator does not model payloads. Checksums are not modeled.
- Refusing one of the router's own addresses as a global is an EITS check that keeps the lab usable. IOS can map an interface address only with the `interface` keyword, for port forwarding, which is not simulated.
- The router itself is not translated when it originates a ping. NAT runs on routers only, not on firewalls.

Walkthrough: [Tutorial 12, part E](../tutorials/12-small-office-routing-lab.md#part-e-static-nat-confirmed-with-tracert-10-minutes) proves a static mapping with `tracert` from a mapped and an unmapped PC.

## Router-on-a-stick (802.1Q subinterfaces)
Use one cable to a switch port that is a trunk for the VLANs. On the router: `interface Gi0/0.10`, `encapsulation dot1q 10`, `ip address …`. The subinterface suffix must equal the VLAN tag. `no interface Gi0/0.10` removes one. No native VLAN is simulated. Walkthrough: [free build C](../tutorials/08-free-build.md#c-router-on-a-stick-routing-between-vlans-15-minutes).

## DHCP relay
Under the client-facing interface or subinterface: `ip helper-address <DHCP server IPv4>`. One helper per interface. The interface's address (giaddr) chooses the DHCP scope, and the server needs a route back. Walkthrough: [free build D](../tutorials/08-free-build.md#d-dhcp-relay-across-vlans-15-minutes).

When a relayed `ipconfig /renew` fails, the `No DHCP offer:` message says how far the relay got:
- **`<server> (<address>) answered the relay, but it runs no DHCP service: it has no DHCP scopes.`** The helper reached a server, but that server has no DHCP role. Check that the helper points at the right server.
- **`<server>: no matching DHCP scope for <giaddr>.`** The server runs DHCP but has no scope for this interface's subnet. Add a scope, or check the interface address.
- **`Helper destination is not a simulated DHCP server.`** The helper address belongs to a device that isn't a server.
- **`<router> <interface> to <helper>: …`** The relayed request or the reply didn't get through. The rest of the message is the routing or ARP failure.
## Access lists (ACLs)
A router access list filters IPv4 traffic on one interface or VLAN subinterface. Use it to keep a guest VLAN away from staff subnets while still letting it reach shared servers.

```text
configure terminal
ip access-list extended GUEST
deny ip 10.51.20.0 0.0.0.255 10.51.10.0 0.0.0.255
permit ip any any
exit
interface Gi0/1
ip access-group GUEST in
end
show access-lists
show ip interface Gi0/1
```

- Each entry is `permit` or `deny ip <source> <destination>`. An address is `any`, `host A.B.C.D`, a prefix such as `10.51.20.0/24`, or a network and a wildcard such as `10.51.20.0 0.0.0.255`. Entries are numbered 10, 20, 30… unless you type a sequence number first (`15 deny ip …`), and `no 15` removes one.
- Entries are checked from the lowest number up and the first match wins. Traffic that matches nothing is denied by the **implicit deny** at the end, so finish with `permit ip any any` when the list should only block some traffic.
- `ip access-group <name> in` checks traffic arriving on the interface, including traffic addressed to the router. `out` checks traffic the router forwards out of the interface, but not traffic the router sends itself. One list per direction per interface.
- Lists are stateless. If the reply to a permitted request is denied on its way back, the ping fails with `Reply failed:` and names the list and line.
- A failed ping or trace names the router, interface, direction, list and line, for example `RTR01 Gi0/1 in: access list GUEST denied 10.51.20.10 → 10.51.10.10 (line 10 deny ip …)`.
- `show access-lists` shows `(n matches)` counts. Only console traffic, such as a ping from a PC, adds to them; checks and graders don't. `clear access-list counters` and `reload confirm` reset them.
- **With static NAT** the order is the one Cisco documents for IOS NAT. An inbound list runs before outside-to-inside translation, and an outbound list after inside-to-outside translation. So:
  - on the outside interface, both directions see the **global** address (`deny ip any host 203.0.113.10`), including the stateless replies coming back to a mapped host;
  - on the inside interface, both see the **local** address (`deny ip host 10.1.0.10 any`).
- **tracert** treats a denied probe like a firewall drop: no answer, then timeouts. With an `out` list, the router's own hop still answers, because the TTL runs out before the outbound list is checked. With an `in` list, nothing from that router answers. The EITS note names the list and line. IOS would usually send an *administratively prohibited* unreachable; EITS doesn't simulate it.
- An interface may name a list that is not defined yet, or one with no entries. Until the list has at least one entry, that interface permits all traffic, as on IOS, and `show ip interface` says so. Removing a list's last entry makes it permit all again, not deny all.

Lists and interface bindings appear in `show running-config` and `show startup-config`, are restored by `reload confirm`, and are saved with the lab. Labs without them save exactly as before. A router holds up to 32 lists of up to 64 entries.

Simplifications, compared with Cisco IOS named extended access lists:
- Only the `ip` protocol keyword is simulated. Protocol and port matching (`tcp`, `udp`, `eq 80`) will follow simulated transport.
- Not simulated: numbered and standard lists, discontiguous wildcards, `remark`, `log`, object groups, time ranges and IPv6 lists.
- IPv6 traffic and DHCP client broadcasts to a relay are not filtered. Relayed DHCP between the router and the server is filtered.
- Firewall devices keep their own first-match rules.

## Startup configuration
`copy running-config startup-config` saves a snapshot inside the device; `show startup-config` displays it; `reload` warns and `reload confirm` restores the snapshot and resets the CLI. The snapshot covers the hostname, static routes, access lists, subinterfaces, and the administrative settings of the router's own cable ends. It does not cover device position, the far end of cables, link state, sessions or removed cables. Reload clears the router's learned ARP entries. A hostname clash cancels the whole restore. The snapshot is kept when you save the lab.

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
- **tracert and OSPF:** hop 1 of `tracert` shows the master's own interface address, not the virtual address, because a real router sources its replies from its own address. After a failover hop 1 changes to the backup's address. With OSPF on the uplinks, the far router's route back to the LAN follows the router whose LAN link is up, so return traffic moves too.
- **Pinging the virtual address:** the master answers. This models RFC 9568's `Accept_Mode` set to true; the RFC's default is false.
- `show vrrp brief` lists each group with priority, owner, preempt, state (Master, Backup, or Init when the interface is down or lacks an address in that subnet), the master's address and the virtual address. `show vrrp` adds the virtual MAC and which router is master.

Groups work on VLAN subinterfaces too. They appear in `show running-config` and `show startup-config`, are restored by `reload confirm`, are kept by the cable inspector, and are saved with the lab. Labs without them save exactly as before. An interface holds up to 16 groups.

Simplifications, compared with VRRP version 3 (RFC 9568) and Cisco IOS:
- Elections are instant. There are no advertisements, timers or skew.
- One virtual address per group. No authentication, IPv6 groups or HSRP.
- Which router is master is runtime state. Reopening a lab starts a fresh election.
- The election is worked out when something looks at the LAN (a ping, trace or `show vrrp`). If the master fails and recovers with nothing looking in between, EITS never saw the failover, so a backup with preemption off does not keep the role.
- **Object tracking is not simulated.** If the master loses its *other* interface, it stays master and traffic fails with `has no route`. Lower its priority by hand, as tracking would, or let the routers form an OSPF neighborship across the LAN (`no passive-interface` on it) so the master reroutes through the backup.

## Startup configuration
`copy running-config startup-config` saves a snapshot inside the device; `show startup-config` displays it; `reload` warns and `reload confirm` restores the snapshot and resets the CLI. The snapshot covers the hostname, static routes, VRRP groups, subinterfaces, and the administrative settings of the router's own cable ends. It does not cover device position, the far end of cables, link state, sessions or removed cables. Reload clears the router's learned ARP entries. A hostname clash cancels the whole restore. The snapshot is kept when you save the lab.

## Real Cisco IOS differences
EITS accepts only the commands above, abbreviations are not supported, dynamic routing is single-area OSPF only (see [OSPF](#ospf)), NAT is static one-to-one only (see [Static NAT](#static-nat)), and router access lists match addresses only (see [Access lists](#access-lists-acls)).
