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
| User `RTR01>` | `enable`, `show ip interface brief`, `show ip interface <Gi0/n[.VLAN]>`, `show ip route`, `show access-lists [<name>]`, `show vrrp [brief]`, `show clock`, `show ntp status`, `show ntp associations` |
| Privileged `RTR01#` | `configure terminal`, `disable`, the `show` commands, `show running-config`, `show startup-config`, `copy running-config startup-config`, `reload`, `reload confirm`, `clear access-list counters [<name>]`, `clock set <hh:mm:ss> <day> <month> <year>`, `show logging` |
| Config `RTR01(config)#` | `interface Gi0/n` or `interface Gi0/n.VLAN`, `no interface Gi0/n.VLAN`, `ip route <dest> <mask> <next-hop>`, `no ip route …`, `ip access-list extended <name>`, `no ip access-list extended <name>`, `ntp server <IPv4>`, `no ntp server <IPv4>`, `ntp master [1-15]`, `no ntp master`, `logging host <IPv4>`, `no logging host <IPv4>`, `logging trap <0-7 or level>`, `no logging trap`, `snmp-server community <string> ro`, `no snmp-server community <string>`, `snmp-server contact <text>`, `snmp-server location <text>` (and their `no` forms), `exit`, `end` |
| Access list `RTR01(config-ext-nacl)#` | `[<sequence>] permit\|deny ip <source> <destination>`; in 1.1 preview also `[<sequence>] permit\|deny tcp\|udp <source> <destination> [eq <port>]`, `no <sequence>`, `exit`, `end` |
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
CLI mode and command history are not saved. Settings are saved when you save the lab. In the 1.1 preview, `show ?` lists the next words, `sh?` finds matching keywords, and `<cr>` means the command is complete. Use the full keyword to run a command. See [startup configuration](#startup-configuration) for the read-only config diff.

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

- Static one-to-one NAT is available in stable 1.0. The 1.1 preview also supports the separate PAT overload mode below. Dynamic address pools, port forwarding and translation timeouts are not modeled.
- IPv4 only. Application payloads that carry addresses (RFC 3022 §4.3, such as FTP) are not adjusted, because the simulator does not model payloads. Checksums are not modeled.
- Refusing one of the router's own addresses as a global is an EITS check that keeps the lab usable. IOS can map an interface address only with the `interface` keyword, for port forwarding, which is not simulated.
- The router itself is not translated when it originates a ping. NAT runs on routers only, not on firewalls.

Walkthrough: [Tutorial 12, part E](../tutorials/12-small-office-routing-lab.md#part-e-static-nat-confirmed-with-tracert-10-minutes) proves a static mapping with `tracert` from a mapped and an unmapped PC.

### PAT overload (1.1 preview)

In router configuration mode, `ip nat inside source list <name> interface <outside-interface> overload` enables IPv4 PAT for the specified outside interface on the router. Mark the interfaces with `ip nat inside` and `ip nat outside`; use a named IPv4 extended ACL to select inside sources (for example, `permit ip 10.77.10.0 0.0.0.255 any`). In this NAT selector, the first matching source entry determines eligibility; do not use it to filter by destination or port. Static mappings take precedence over overload.

A modeled TCP or UDP probe can translate an inside source address and port to the outside interface's address and a deterministic translated port. The return path must pass back through that translator. The trace shows the address-and-port translation; `show ip nat translations` reports the overload configuration, not a lasting per-flow table. The configuration is saved; per-probe mappings are not. ICMP does not use PAT.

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
- Stable 1.0 supports `ip` entries. The 1.1 preview also supports `tcp` and `udp` on modeled transport probes. Optional `eq 80` matches the **destination** port; it is not a range or source-port selector. A blanket `ip` rule still applies to ordinary IPv4 traffic.
- Not simulated: numbered and standard lists, discontiguous wildcards, `remark`, `log`, object groups, time ranges and IPv6 lists.
- IPv6 traffic and DHCP client broadcasts to a relay are not filtered. Relayed DHCP between the router and the server is filtered.
- Firewall devices keep their own first-match rules.

## Startup configuration
`copy running-config startup-config` saves a snapshot inside the device; `show startup-config` displays it; `reload` warns and `reload confirm` restores the snapshot and resets the CLI. The snapshot covers the hostname, static routes, access lists, OSPF, NAT settings, VRRP groups, NTP, logging and SNMP settings, subinterfaces, and the administrative settings of the router's own cable ends. It does not cover device position, the far end of cables, link state, sessions or removed cables. Reload clears the router's learned ARP entries. A hostname clash cancels the whole restore. The snapshot is kept when you save the lab.

In the 1.1 preview, enter privileged mode with `enable` and use `show archive config differences` to compare running configuration text with the saved startup text. `+` means running-only and `-` means saved-only. This is read-only, not a prediction of what reload will do: removed and newly cabled ports are handled separately by reload.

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

## Clock and NTP
Each lab keeps its own reference time. A new lab starts at 09:00 UTC on Monday 5 January 2026. The lab time runs while the lab is open. It is saved with the lab file once any router has NTP, logging or SNMP settings (running or startup) or a server has collected Syslog messages; a lab without these saves exactly as before and reopens at the starting time. Only elapsed time is used: the date never comes from your computer's clock, and time that passes after the last save is not kept. A router starts with the lab time and shows `*` in `show clock` until NTP synchronizes it, as IOS marks a time that is not authoritative.

- `clock set 14:30:00 5 January 2026` (or `March 1 2026`, month first) sets the router's own clock. Years 1993 to 2035 are accepted, as on IOS.
- `ntp master [stratum]` serves the router's own clock to NTP clients at that stratum (default 8). `ntp server <IPv4>` polls another router, and up to 4 servers are allowed.
- A client synchronizes to the reachable server with the lowest stratum and runs one stratum below it (RFC 5905). Its `show clock` then follows the master's clock. A server at stratum 15, an unsynchronized server, or a device that does not run NTP never synchronizes a client. A master that reaches a lower-stratum server uses that server instead.
- Polls take the simulated path in both directions, so interfaces, routes (static or learned by OSPF), static NAT, port security and firewall rules all apply. A firewall must allow `Ntp`, not only ping. `show ntp associations` lists each server, marks the selected one with `*`, and adds an `EITS:` line explaining why a server does not count.

Example: R1 is the master, and R2 reaches it at 10.0.12.1.
```text
RTR01(config)# ntp master 3
RTR02(config)# ntp server 10.0.12.1
RTR02# show ntp status
Clock is synchronized, stratum 4, reference is 10.0.12.1
```
Simplifications: synchronization is immediate, with no poll interval, delay, offset filtering, peers, broadcast or authentication; times are UTC only; switches, PCs and servers have no NTP; polls do not learn ARP entries. `ntp` settings are part of the running and startup configuration. A clock set by hand is not saved: `reload confirm`, turning the router off and on (**Power on** in the Inspector), or reopening the lab starts it from the lab time again. The main-window event log keeps your computer's time; only router clocks use the lab time.

## Syslog
Routers log messages in the IOS format `%FACILITY-SEVERITY-MNEMONIC: text`. Severities follow RFC 5424: 0 emergencies, 1 alerts, 2 critical, 3 errors, 4 warnings, 5 notifications, 6 informational and 7 debugging.

- Messages: `%SYS-5-CONFIG_I` when you leave configuration mode, `%LINK-5-CHANGED` on `shutdown`, `%LINK-3-UPDOWN` on `no shutdown`, `%SYS-6-CLOCKUPDATE` on `clock set`, and `%SYS-5-RESTART` after `reload confirm`.
- `logging host <IPv4>` sends messages to a collector, and up to 4 collectors are allowed. `logging trap <level>` sends only messages at that severity or lower (default `informational`). Every message stays in the router's local buffer, which keeps the last 50 lines.
- Any online lab server is a collector. On the server console, `syslog` lists the last 30 messages it received, newest first, with the sender's name and source address.
- Syslog uses UDP, so it is one way: the collector needs no route back to the router. The forward path still has to work, and a firewall must allow `Syslog`. Routes learned by OSPF count. When static NAT on the way translates the router's address, the collector records the translated source, as a real collector would.
- Each message carries the sending router's clock. A router that NTP has not synchronized marks its time with `*`, so collected logs from several routers line up only when they share an NTP source. That is the main reason to run NTP with Syslog.
- `show logging` shows the trap level, how many messages each collector got or dropped, an `EITS:` reason for the last drop, and the local buffer.

Simplifications: only the messages above are generated, not cable or power changes made on the canvas; no facility, source interface, rate limiting, TCP or TLS transport; nothing is retransmitted; deliveries do not learn ARP entries. The lab keeps the newest 300 collected messages across all collectors, and they are saved with the lab. That limit is shared: a busy collector can push out another collector's older messages. The local buffer and counters are not saved, and `reload confirm` or turning the router off and on empties them.

## SNMP (read-only)
A router can answer SNMPv2c queries from lab PCs and servers.

- `snmp-server community <string> ro` lets managers that send that exact community string read the router, and up to 4 strings are allowed. Community strings are case-sensitive and are shown in `show running-config`, as on IOS. They are never written to the event log. `rw` is refused because EITS models read-only SNMP.
- `snmp-server contact <text>` and `snmp-server location <text>` set `sysContact` and `sysLocation`.
- On a PC or server console:
  - `snmpget -v2c -c <community> <router> <oid>` reads one object.
  - `snmpwalk -v2c -c <community> <router> [oid]` lists a subtree in OID order. The default subtree is all of MIB-2.
  - Objects can be given as numbers (`1.3.6.1.2.1.1.5.0`) or names (`sysName.0`, `IF-MIB::ifOperStatus.2`, `system`, `ifTable`).
- Objects: `sysDescr`, `sysContact`, `sysName` and `sysLocation` (RFC 3418), `ifNumber`, and for each port and subinterface `ifIndex`, `ifDescr`, `ifAdminStatus` and `ifOperStatus` (RFC 2863). An object the router lacks reads `No Such Object`. Interface indexes are stable (RFC 2863). Each of the router's cables gets 1, 2, 3 … in the order the agent first sees it, and its subinterface for VLAN v gets the port's index × 10000 + v. Removing a cable or a subinterface never renumbers another interface, even though EITS renames the remaining Gi0/n ports, and a new cable never reuses an old index. Numbering starts again when the router reinitializes: after `reload confirm`, a power cycle, or reopening the lab.
- The request and its response both take the simulated path, so the router needs a route back. A firewall must allow `Snmp`. A router without an agent, a wrong community or a failed path all end in `Timeout: No Response`, as with a real agent. An `EITS:` line then explains why.

A console query is real traffic, like `ping`: it can teach ARP entries and trip port security. Reads through the monitoring API do neither.

Simplifications: no SET, traps, SNMPv1 or SNMPv3; no `sysUpTime` or interface traffic counters yet, because EITS does not model uptime or traffic volume; only routers run an agent.

## Real Cisco IOS differences
EITS uses a subset of IOS-style commands, not IOS. Contextual help in the 1.1 preview does not run abbreviations such as `sh` or `conf t`. Dynamic routing is single-area OSPFv2 only. See [Static NAT](#static-nat), [PAT overload](#pat-overload-11-preview) and [Access lists](#access-lists-acls) for the supported filtering and translation behavior.
