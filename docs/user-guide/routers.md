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
| User `RTR01>` | `enable`, `show ip interface brief`, `show ip interface <Gi0/n[.VLAN]>`, `show ip route`, `show access-lists [<name>]` |
| Privileged `RTR01#` | `configure terminal`, `disable`, the `show` commands, `show running-config`, `show startup-config`, `copy running-config startup-config`, `reload`, `reload confirm`, `clear access-list counters [<name>]` |
| Config `RTR01(config)#` | `interface Gi0/n` or `interface Gi0/n.VLAN`, `no interface Gi0/n.VLAN`, `ip route <dest> <mask> <next-hop>`, `no ip route …`, `ip access-list extended <name>`, `no ip access-list extended <name>`, `exit`, `end` |
| Access list `RTR01(config-ext-nacl)#` | `[<sequence>] permit\|deny ip <source> <destination>`, `no <sequence>`, `exit`, `end` |
| Interface `RTR01(config-if)#` | `ip address <IPv4> <mask>`, `no ip address`, `shutdown`, `no shutdown`, `ip helper-address <IPv4>`, `no ip helper-address <IPv4>`, `encapsulation dot1q <VLAN>` (subinterfaces), `ip access-group <name> in\|out`, `no ip access-group [<name>] in\|out`, `exit`, `end` |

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
- An interface may name a list that is not defined yet, or one with no entries. Until the list has at least one entry, that interface permits all traffic, as on IOS, and `show ip interface` says so. Removing a list's last entry makes it permit all again, not deny all.

Lists and interface bindings appear in `show running-config` and `show startup-config`, are restored by `reload confirm`, and are saved with the lab. Labs without them save exactly as before. A router holds up to 32 lists of up to 64 entries.

Simplifications, compared with Cisco IOS named extended access lists:
- Only the `ip` protocol keyword is simulated. Protocol and port matching (`tcp`, `udp`, `eq 80`) will follow simulated transport.
- Not simulated: numbered and standard lists, discontiguous wildcards, `remark`, `log`, object groups, time ranges and IPv6 lists.
- IPv6 traffic and DHCP client broadcasts to a relay are not filtered. Relayed DHCP between the router and the server is filtered.
- Firewall devices keep their own first-match rules.

## Startup configuration
`copy running-config startup-config` saves a snapshot inside the device; `show startup-config` displays it; `reload` warns and `reload confirm` restores the snapshot and resets the CLI. The snapshot covers the hostname, static routes, access lists, subinterfaces, and the administrative settings of the router's own cable ends. It does not cover device position, the far end of cables, link state, sessions or removed cables. Reload clears the router's learned ARP entries. A hostname clash cancels the whole restore. The snapshot is kept when you save the lab.

## Real Cisco IOS differences
EITS accepts only the commands above, abbreviations are not supported, and there is no dynamic routing or NAT on routers. Router access lists match addresses only (see [Access lists](#access-lists-acls)).
