# TCP/UDP transport and OSI 7-layer model (1.1 — #41)

**Status:** offline EITS simulation. Open the exercise from **Labs > Transport & OSI**. No host sockets or real packets are used.

## What this slice implements

1. **Port-aware listeners (`TransportEngine.Listeners`):**
   - Dynamically derived from live simulated device roles (never hardcoded to an exercise):
     - **Servers:** DNS (`UDP/53`, `TCP/53`), DHCP (`UDP/67`), Active Directory (`TCP/88` Kerberos, `TCP/389` LDAP), SMB (`TCP/445`), HTTP (`TCP/80`), SMTP (`TCP/25`), POP3 (`TCP/110`), Syslog (`UDP/514`).
     - **Routers:** NTP (`UDP/123`), SNMP (`UDP/161`).
2. **Deterministic ephemeral source ports (`49152–65535`):**
   - `TransportEngine.EphemeralPort` assigns a stable ephemeral port per `(source, destination, protocol, destinationPort)` for deterministic traces and tests.
3. **TCP lifecycle (`TransportEngine.ConnectTcp`):**
   - Models `SYN` → `SYN, ACK` → `ACK` (`ESTABLISHED`) → graceful close (`FIN, ACK` → `FIN, ACK` → `ACK` → `CLOSED`).
   - Clearly separates **Refused** (`RST, ACK` when the host is reachable at L3 but no service listens on the port) from **TimedOut** (blocked by firewall/ACL, routing/ARP failure, or asymmetric return-path failure where `SYN, ACK` or `RST, ACK` cannot return).
4. **UDP exchange (`TransportEngine.SendUdp`):**
   - Models connectionless request/reply (`UDP/53`, `UDP/123`, `UDP/161`), one-way datagrams (`UDP/514` Syslog), and **Refused** (`ICMP Port Unreachable` when no UDP service listens).
5. **Transport- and port-aware firewall rules (`FirewallRule`):**
   - Optional `Transport` (`Tcp` | `Udp`) and `Port` (`1–65535`) fields with `WhenWritingNull` JSON serialization so existing legacy lab files save byte-identically.
   - Validated in `Persistence.Decode` (rejecting out-of-range ports).
6. **OSI 7-layer model (`OsiBreakdown` & `TransportEngine.InspectOsi`):**
   - Shows evidence from the simulator as a seven-layer diagnostic. A bare ICMP probe belongs to Layer 3 and skips Layers 4–7. TCP/UDP probes test transport and modeled listener reachability, not Layers 5–6 or an application request; those rows remain `SKIP`.
7. **Router extended ACL transport & port matching (`RouterAcl` & `RouterConsole`):**
   - `permit|deny ip|tcp|udp <source> <destination> [eq <port|name>]` (supports `1–65535` and well-known IOS names such as `www`, `http`, `https`, `dns`, `smtp`, `pop3`, `ntp`, `snmp`, `syslog`, `smb`, `ldap`, `ssh`).
   - Backward-compatible `AclEntry` JSON (`WhenWritingNull` for `Transport` and `Port`), startup-config reload, and `show access-lists` IOS formatting.
8. **Optional stateful firewall mode (`Device.StatefulFirewall`, #47):**
   - When `StatefulFirewall == true` on a `Firewall` device, outbound permitted TCP/UDP flows automatically record a per-exchange 5-tuple session so established return traffic (`SYN, ACK`, `RST, ACK`, UDP reply) passes through the same firewall without a mirrored reverse rule; asymmetric return traffic hitting a different stateful firewall is dropped. Default `null` preserves stateless behavior and byte-identical legacy saves.
9. **PAT / NAT Overload (`Device.NatOverload`, #44):**
   - Cisco IOS-style `ip nat inside source list <acl> interface <Gi0/n[.vlan]> overload` lets multiple inside hosts share one outside router IP via deterministic translated ports (`10000–65535`), reversing the IP:port translation on return traffic and surviving `copy running-config startup-config` / `reload`.
10. **Guided 1.1 Practice Lab (`TransportOsiLab`, id `transport-osi-01`):**
   - Four-device topology (`PC01` → `RTR01` → stateful `FW01` → `SRV01`) contrasting `TimedOut` (router extended ACL blocking `TCP/80`) vs. `Refused` (`SRV01` Mail stopped on `TCP/25` after the ACL permits it), with 4 read-only graded objectives.
11. **Console commands (`LabShell`):**
   - `netstat [-ano]` — lists active TCP/UDP listeners on the selected device.
   - `tnc <IP|device> -port <1-65535> [-udp]` (alias `test-netconnection`) — runs a TCP handshake or UDP exchange and prints the transport segments + L1–L7 OSI breakdown.
   - `osi <IP|device> [tcp|udp <port>]` — prints the read-only L1–L7 OSI walkthrough.

## Planned follow-ups (UI / 1.1+)
- WPF firewall workspace UI controls for `Transport`, `Port`, and `StatefulFirewall`, plus an interactive OSI layer inspector pane.
- Deterministic retransmissions/timing (coordinated with #60).
