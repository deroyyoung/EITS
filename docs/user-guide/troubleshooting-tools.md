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

## tracert
`tracert [-d] [-h maximum_hops] <IP|device>` in the Console or a PC terminal lists the routers on the way, one line per hop, like Windows `tracert`. Real Windows sends ICMP echo requests with a time-to-live (TTL) of 1, 2, 3 and so on. Each router where the TTL runs out answers with ICMP *time exceeded*, and the destination answers with an *echo reply* ([Microsoft `tracert` reference](https://learn.microsoft.com/windows-server/administration/windows-commands/tracert), [RFC 792](https://www.rfc-editor.org/rfc/rfc792)). EITS follows the same rules on the lab topology:

```
Tracing route to SRV01 [10.10.3.10]
over a maximum of 30 hops:

  1    <1 ms    <1 ms    <1 ms  10.10.1.1
  2    <1 ms    <1 ms    <1 ms  10.10.2.2
  3    <1 ms    <1 ms    <1 ms  10.10.3.10

Trace complete.
```

- **Hop address:** each router answers from the interface the probe arrived on.
- **TTL limit:** a probe stops where its TTL runs out, so `tracert -h 1` teaches nothing past the first router, neither ARP entries nor port security addresses. Paths up to the hop limit (up to 255) are traced; `ping` still gives up after 24 routed hops.
- **Answers must get back:** a hop shows an address only if its answer can route back to the source. Otherwise it shows `Request timed out.`, even though the probe went on. For example, a router missing the return route shows a timeout but still forwards.
- **Through static NAT:** routers past the NAT router see the translated source and answer the global address. The NAT router translates their answers back, so a mapped host sees every hop. An unmapped host gets answers only up to the NAT router, then timeouts.
- **Routing loops stay bounded:** a loop prints the routers taking turns until the hop limit, and a note names the loop. A loop on the return path shows timeouts from the first hop whose answer can't get back.
- **Unreachable reports:** a router with no route to the destination reports `Destination net unreachable`. A router that gets no ARP reply for the destination reports `Destination host unreachable`. Either report ends the trace. If the PC cannot reach its own gateway, its own address reports `Destination host unreachable`.
- **Silent drops:** a firewall or router access list that denies the probe, or a device that does not route, drops it without answering. A router with a denying outbound list still answers its own hop. Every later hop times out up to the hop limit (`-h`, default 30). The same happens when the destination's echo reply cannot get back.
- **Routing loops:** the routers in the loop take turns answering until the hop limit.
- **EITS notes:** after the trace, notes name the device and interface behind each hop and explain any timeouts or reports.

**Simplifications:** round-trip times are not simulated, so every answer shows `<1 ms`. Each hop shows one result for all three probes. Names are never reverse-resolved, so `-d` changes nothing and hops always show addresses. Routers always send time exceeded and unreachable messages; there is no rate limiting or `no ip unreachables`. Unreachable reports are shown without times.

## Address Plan
**Address Plan** (above the canvas) opens a read-only IPv4 review.
- **Subnets:** each configured prefix, dotted mask, usable range, VLAN hints, gateways, DHCP pools and adapters.
- **Warnings:**
  - overlapping subnets or pools;
  - unusable gateways;
  - the same IPv4 address on two adapters in one broadcast domain, meaning the same VLAN, through any switches;
  - a static address inside a DHCP pool that can serve that adapter, with no matching lease.

A pool can serve an adapter when its server is on the same broadcast domain, or when a router interface there relays to the server (`ip helper-address`) from the pool's subnet. Identical addresses in isolated VLANs are not reported as duplicates or pool conflicts. Devices without a cable keep the pool check, because nothing yet shows they are isolated.

Warnings are hints, not verdicts: isolated networks may reuse addresses on purpose. Address Plan never changes the lab.

## Event log
The **Event log** tab lists changes, tests and grades for this lab, newest first. The newest 300 events are kept and saved with the lab.

## Other commands worth knowing
`subnet 10.77.10.129/26` or `subnet 10.77.10.129 255.255.255.192` calculates a network. `getmac`, `arp -a` and `ipconfig /all` show simulated MAC addresses and neighbours. `roles` summarises a server.

### Reading nslookup
`nslookup <name>` asks the client's configured DNS server; `nslookup <name> <server address>` (or `Resolve-DnsName <name> -Server <address>`) asks another one, so you can test the right server while the client still points at a wrong one. Each result points at a different fault:

| Output | Meaning |
|---|---|
| `print.corp.test → 10.77.30.20` | The server answered with its records. |
| `*** SRV01 (10.77.30.10) can't find x.corp.test: Non-existent domain` | The server was reached and has no record for that name. Check the spelling or add the record. |
| `ERROR: Configure the client DNS server address.` | The client has no DNS server set. |
| `ERROR: No unique simulated DNS server at that address.` | No lab device has that address: the client (or its DHCP scope) points at the wrong address. |
| `ERROR: SRV01 has the DNS server address … but is not running DNS.` | Right device, but DNS is not enabled on it (or it is not a server). |
| `ERROR: SRV01 has the DNS server address … but is powered off.` | Power the server on. |
| `ERROR: SRV01 and SRV02 both run DNS at ….` | Two servers share the address. Give each its own. |
| `ERROR: The configured DNS server is unreachable.` | The server is running but DNS traffic does not get there and back: check routes, VLANs and firewall rules for `Dns` in both directions. |

Real Windows reports most server faults only as `DNS request timed out`; EITS names the cause so you can practise the next check. Reverse (PTR) lookups, zones, forwarders and the client cache are not simulated yet.

### Simulated MAC addresses and ARP
Every adapter has a stable simulated MAC address. Router VLAN subinterfaces share their physical port's MAC but keep separate ARP entries. Only explicit tests (ping, tracert, **Send ping**) learn ARP entries, and only for IPv4 next hops (not remote hosts). Grading, background checks and IPv6 do not add entries, and the cache is not saved.

## Offline help
**Help → Documentation** is a searchable set of concept notes (subnets, ARP, VLANs, routes, DNS, DHCP, AD DS, Group Policy, permissions, packet traces, and study-only notes on OSPF, BGP and NAT), each with an optional official reference link that opens in your browser only when you click it. **Help → Tutorials** has short step-by-step walkthroughs. Both work offline.
