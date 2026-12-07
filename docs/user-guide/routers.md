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
| User `RTR01>` | `enable`, `show ip interface brief`, `show ip route`, `show clock`, `show ntp status`, `show ntp associations` |
| Privileged `RTR01#` | `configure terminal`, `disable`, the `show` commands, `show running-config`, `show startup-config`, `copy running-config startup-config`, `reload`, `reload confirm`, `clock set <hh:mm:ss> <day> <month> <year>` |
| Config `RTR01(config)#` | `interface Gi0/n` or `interface Gi0/n.VLAN`, `no interface Gi0/n.VLAN`, `ip route <dest> <mask> <next-hop>`, `no ip route …`, `ntp server <IPv4>`, `no ntp server <IPv4>`, `ntp master [1-15]`, `no ntp master`, `exit`, `end` |
| Interface `RTR01(config-if)#` | `ip address <IPv4> <mask>`, `no ip address`, `shutdown`, `no shutdown`, `ip helper-address <IPv4>`, `no ip helper-address <IPv4>`, `encapsulation dot1q <VLAN>` (subinterfaces), `exit`, `end` |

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

## Clock and NTP
Each lab keeps its own reference time. A new lab starts at 09:00 UTC on Monday 5 January 2026. The lab time runs while the lab is open and is saved with the lab file. Only elapsed time is used: the date never comes from your computer's clock, and time that passes after the last save is not kept. A router starts with the lab time and shows `*` in `show clock` until NTP synchronizes it, as IOS marks a time that is not authoritative.

- `clock set 14:30:00 5 January 2026` (or `March 1 2026`, month first) sets the router's own clock. Years 1993 to 2035 are accepted, as on IOS.
- `ntp master [stratum]` serves the router's own clock to NTP clients at that stratum (default 8). `ntp server <IPv4>` polls another router, and up to 4 servers are allowed.
- A client synchronizes to the reachable server with the lowest stratum and runs one stratum below it (RFC 5905). Its `show clock` then follows the master's clock. A server at stratum 15, an unsynchronized server, or a device that does not run NTP never synchronizes a client. A master that reaches a lower-stratum server uses that server instead.
- Polls take the simulated path in both directions, so interfaces, routes, port security and firewall rules all apply. A firewall must allow `Ntp`, not only ping. `show ntp associations` lists each server, marks the selected one with `*`, and adds an `EITS:` line explaining why a server does not count.

Example: R1 is the master, and R2 reaches it at 10.0.12.1.
```text
RTR01(config)# ntp master 3
RTR02(config)# ntp server 10.0.12.1
RTR02# show ntp status
Clock is synchronized, stratum 4, reference is 10.0.12.1
```
Simplifications: synchronization is immediate, with no poll interval, delay, offset filtering, peers, broadcast or authentication; times are UTC only; switches, PCs and servers have no NTP; polls do not learn ARP entries. `ntp` settings are part of the running and startup configuration. A clock set by hand is not saved: `reload confirm`, turning the router off and on (**Power on** in the Inspector), or reopening the lab starts it from the lab time again. The main-window event log keeps your computer's time; only router clocks use the lab time.

## Startup configuration
`copy running-config startup-config` saves a snapshot inside the device; `show startup-config` displays it; `reload` warns and `reload confirm` restores the snapshot and resets the CLI. The snapshot covers the hostname, static routes, NTP settings, subinterfaces, and the administrative settings of the router's own cable ends. It does not cover device position, the far end of cables, link state, sessions or removed cables. Reload clears the router's learned ARP entries. A hostname clash cancels the whole restore. The snapshot is kept when you save the lab.

## Real Cisco IOS differences
EITS accepts only the commands above, abbreviations are not supported, and there is no dynamic routing, NAT or ACL on routers (use a firewall device).
