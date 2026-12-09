# Development tracker

## v0.1.0: simulator MVP
- [x] C#/.NET core and WPF/XAML desktop split into separate projects.
- [x] Editable topology and Ethernet ports; IPv4/IPv6, VLAN, static routing, stateless firewall, and packet traces.
- [x] Simulated AD, DNS, DHCP, join/sign-in, OU policies, and layered file permission checks.
- [x] Simulated console, log, versioned lab files, two scenarios, and automated grading.
- [x] Twenty automated core/acceptance scenarios, including full Sales workflow and failure/recovery tests.
- [x] Windows x64 self-contained publication and unsigned NSIS installer source.
- [x] Hosted Windows smoke on main (run 46430303422): 24 acceptance tests, clean Release build, x64 packaging, install, WPF startup and uninstall.
- [x] Hosted Windows smoke on main (run 46446113019): 25 tests, clean Release build, install, WPF startup, uninstall, and download of the verified installer and matching SHA-256.
- [ ] Visual drag-and-drop, high-DPI interaction, and full manual lab workflows are not covered by that run.

## Next milestones
1. Native validation: normal-user installer, drag/drop and cable selection, resizing/DPI, both labs, save/reopen, uninstall preserving lab file.
2. Networking depth: step-by-step playback, MAC learning, inter-switch diagnostics, more routing/VLAN labs, and richer DHCP/DNS trace.
3. Windows roles depth: object lifecycle, GPO precedence, delegated admin labs, typed DNS zones, DHCP reservations/exclusions, and file permission inheritance. Add tests and grading for each feature.
4. Optional Hyper-V adapter, separate from offline simulation. Opt-in, scoped to a named test VM/switch, with previews for host changes.

## Architecture
- Eits.Core: lab state, Ethernet and IP simulation, simulated Windows roles, fixed command parser, persistence and grading. No WPF, real packets or host shell invocation.
- Eits.Desktop: WPF topology board, inspector, role forms, and diagnostics.
- Eits.Tests: deterministic executable acceptance runner with nonzero exit for failures.
- installer: per-user setup with explicit uninstall manifest and registered uninstall entry.

## Unreleased: packet playback
- [x] Typed outbound/reply packet events identify the device and cable for each simulated frame hop.
- [x] Step backward or forward and highlight the current cable/device on the canvas, including routing and failure steps.
- [x] Core regression test for hop order, IPv4/IPv6, return path, and link failure.
- [ ] Native Windows visual check of path highlighting and navigation.

## Unreleased: device icons
- [x] Six original vector icons in palette and canvas, with accessible text labels.
- [x] Native smoke assertions cover icon loading and next-step replay; the combined build passed native Windows smoke (run 46435098434).


## Unreleased: lab file compatibility
- [x] Ten legacy lab files written by five earlier builds, from the MVP (2026-11-30) to the last build before OSPF and NAT, are kept as test fixtures. Each opens, keeps every setting with its value when saved (today the save is byte-identical; later schema additions only add defaulted settings), survives a file save and reopen, and grades as it did in its own build. The switching lab still runs EtherChannel, spanning tree, port security, router-on-a-stick, DHCP relay and DNS, and accepts OSPF.
- [x] A newer lab schema, or a setting this build does not know, is refused with an update message instead of being loaded with that setting silently dropped. The file is not changed.

## Unreleased: DNS/DHCP troubleshooting lab
- [x] Same-switch client, DHCP/DNS server, and printer with separate lease, IP reachability, and DNS objectives.
- [x] Acceptance test exercises the console repair, partial credit, read-only grading, and save/reopen.
- [x] Windows startup smoke exercises the real toolbar and Console button handlers and checks rendered grades at every repair stage.
- [x] Expanded Windows installer smoke passed (run 46496915428): 26 tests, the DNS/DHCP walkthrough, verified installer download.
- [x] User reported drag, cabling, and save/reopen passed on their Windows setup at 150% display scale; other configurations have not been verified.
- [x] DNS diagnostics (first part of #42): `nslookup` distinguishes an answer, an authoritative non-existent name, no client DNS setting, a wrong address, a server that is off or not running DNS, two servers on one address, and an unreachable server. `nslookup <name> <server>` and `Resolve-DnsName -Server` query a named server. Lookups never change the lab. Zones, forwarders, PTR and a client cache with TTL on lab time (needs the lab clock, #110) remain.


## Unreleased: per-router workspace
- [x] Double-click to open a router, with an inspector button as an alternate entry point.
- [x] Interfaces and mode-aware IPv4 CLI share live port state; IPv4 static routes affect simulation and persist.
- [x] Core regression coverage and WPF smoke assertions for edits in both directions.
- [x] Single-area OSPFv2 (1.0 roadmap, #74): `router ospf`, `network ... area 0`, `router-id`, `passive-interface`, and per-interface `ip ospf cost|hello-interval|dead-interval`. Neighbors form only over working simulated layer 2 with matching subnet, timers and unique router IDs; `show ip ospf interface` explains mismatches. Shortest-path `O` routes (distance 110) drive packet forwarding and update immediately on link or cost changes. Adds `show ip ospf [neighbor|interface [brief]]`. Saved in labs and startup-config. No DR/BDR, LSA flooding, timers or multi-area. Native Windows check pending.
- [x] Static 1:1 NAT (1.0 roadmap, #74; RFC 2663 §4.1.1, RFC 3022 §2.1): `ip nat inside|outside` on ports and subinterfaces and `ip nat inside source static <local> <global>`. Inside-to-outside sources and outside-to-inside destinations are translated in both directions; the router answers ARP for global addresses on its outside subnet. Packet trace shows each translation; `show ip nat translations` lists entries and interfaces. Saved in labs and startup-config. No PAT, dynamic pools or timeouts. Native Windows check pending.
- [ ] Native WPF run and real double-click verification for this change.

## Unreleased: per-PC desktop
- [x] Open a simulated workstation desktop by double-clicking a PC or from its inspector.
- [x] Launch a dedicated terminal tied to the selected PC, with contextual help and live IP/DNS status.
- [x] Add Windows smoke checks for terminal launch, DHCP, ping, transcript redaction and the powered-off state.
- [ ] Run the new workspace checks natively on Windows and verify mouse entry at 150% display scale.

## Unreleased: simulated web browser and HTTP role
- [x] Publish or stop a plain-text lab home page from a simulated server; page and rules survive save/reopen.
- [x] PC browser uses simulated DNS, routing and bidirectional HTTP ACLs, with distinct DNS, network, stopped service and 404 results.
- [x] Cross-platform tests for HTTP routing, DNS, IPv4/v6, ACLs and save/load; added WPF browser smoke assertions.
- [x] Fix DNS fallback when a name has multiple A/AAAA records and its first address cannot serve HTTP.
- [x] Import one bounded PNG per site and render the image via a second routed HTTP request; save only decoded pixels.
- [x] Exercise missing and blocked assets, direct image navigation, save/reopen, and stale image clearing.
- [ ] Native Windows smoke and manual browser walkthrough.
- [ ] Later slice: simulated external ISP/WAN.

## Unreleased: simulated lab email
- [x] Set up a lab mail service and assign mailboxes to PCs, with an Email workspace for compose and refresh.
- [x] Simulate SMTP and POP3-style checks across the lab network and independent firewall rules. Inboxes persist in the save; no actual mail is sent.
- [x] Acceptance coverage for ownership, rejection, protocol rules, retention and save/reopen. Added WPF send/receive smoke checks.
- [ ] Native Windows smoke and manual walkthrough.

## Unreleased: help desk services lab
- [x] Guided firewall troubleshooting exercise for DNS, HTTP, SMTP and POP3, with six read-only grading objectives.
- [x] Acceptance tests cover staged repairs, offline mail delivery, grading and save/reopen.
- [x] WPF smoke assertions verify toolbar, grade progression, named email delivery and a successful empty inbox read.
- [ ] Native Windows installer smoke with the new scenario.

## Unreleased: lab clock and router NTP (#53, first part)
- [x] Saved lab reference time from a fixed start date, never the host date. The desktop runs it with elapsed time; Core tests drive it with their own timer.
- [x] Router `clock set`, `show clock`, `ntp master`, `ntp server`, `show ntp status` and `show ntp associations` (RFC 5905 stratum selection over the simulated path, firewall protocol `Ntp`).
- [x] NTP settings saved in labs and startup-config; malformed settings or lab times are rejected on open.
- [x] Central Syslog (second part of #53): `logging host`, `logging trap`, `show logging` and the server `syslog` command. Messages travel one way over the simulated path, stamped with the sender's clock, and collected messages are saved (newest 300 per lab, shared by all collectors).
- [x] Read-only SNMPv2c (third part of #53): router `snmp-server community … ro`, contact and location; `snmpget` and `snmpwalk` from PCs and servers for the system group and interface status. The monitoring dashboard can use `Snmp.Get`, `Snmp.Walk` and `Syslog.Collected`.
- [ ] SNMP `sysUpTime` and interface counters after uptime and traffic volume are modeled (#60); QoS later in #53.
- [ ] Native Windows check of the router workspace output.

## Unreleased: router route table
- [x] Shared IPv4/IPv6 table for connected, static, and default routes with next-hop eligibility.
- [x] Added acceptance tests and compiled WPF smoke for route removal after interface shutdown.
- [x] Router interface access lists (first part of #51): named extended IPv4 lists (`ip access-list extended`, sequenced `permit|deny ip <source> <destination>`, first match, implicit deny) applied `in` or `out` on interfaces and VLAN subinterfaces with `ip access-group`. Inbound lists also filter traffic to the router; outbound lists skip router-originated traffic; an undefined applied list permits all. Denials name the router, interface, direction, list and line in pings and traces. Adds `show access-lists` with console-only match counters, `show ip interface <port>` and `clear access-list counters`. Saved in labs and startup-config. Address matching only: protocol and port entries wait for transport #41. A native Windows check is pending.
- [x] VRRP gateway redundancy (first part of #50): `vrrp <group> ip|priority|preempt` on router interfaces and VLAN subinterfaces. Priority election with address owner 255, preemption, instant failover. The master answers ARP with the virtual MAC, so hosts keep their gateway and ARP entry. When every router in a group is down, the failure says so. Adds `show vrrp [brief]`. Saved in labs and startup-config. No timers, tracking, authentication or HSRP. A native Windows check is pending.
- [ ] Native Windows runtime and visual checks.

## Unreleased: offline help desk tickets
- [x] Lab-local ticket queue saved with the lab file (omitted until the first ticket, so existing saves are unchanged): number, title, description, affected device, priority, status, timestamped investigation notes and resolution summary.
- [x] Lifecycle New → In progress → Resolved → Closed, with reopen from Resolved (previous resolution kept as a note). Resolving requires a summary; closed tickets are final.
- [x] One seeded practice incident that can be loaded into any lab without changing its devices or grading. No accounts, notifications or services.
- [x] Acceptance coverage for lifecycle rules, save/reopen and strict import validation. WPF smoke drives the Tickets window buttons.
- [ ] Native Windows smoke of the Tickets window; linking tickets to scenarios such as the branch outage is deferred until the model is reviewed.

## Unreleased: branch outage incident
- [x] Roadmap-based cutover incident with a working comparison endpoint and intentionally layered trunk and DHCP/DNS faults.
- [x] Six read-only objectives check recovery, route and guest isolation. Includes a change record and incident handoff prompt.
- [x] Acceptance tests for the staged repair and save/reopen; added Windows toolbar and initial grade smoke assertions.
- [ ] Native Windows smoke for this scenario. Ticket queue integration is a separate feature.

## Unreleased: PC terminal usability
- [x] Windows-style inline prompt, familiar editing and clipboard shortcuts, keyboard history, hostname and clear commands.
- [x] Bounded session history excludes credential and malformed commands.
- [x] Added acceptance coverage and enhanced WPF startup assertions; native keyboard interactions remain to verify.
- [x] Preserve a PC workspace across close/reopen while its lab is loaded; make lab instructions copyable.
- [x] Per-hop `tracert` (#29, roadmap #48): TTL-expiry hops answered from each router's arriving interface, echo reply from the destination, `Destination net|host unreachable` reports, silent drops and failed return paths as timeouts up to `-h`, routing loops, and EITS notes per hop. Times and reverse DNS are not simulated.

## Unreleased: simulated server workspace
- [x] Open a Server 2022 administration-inspired workspace from the server card or its inspector.
- [x] Inspect local networking and configured roles; edit DNS A/AAAA and IPv4 DHCP through shared lab services.
- [x] Run supported simulated PowerShell-style/CMD commands in a copyable console without invoking host tools.
- [x] Cover inspector modal launch, DNS-to-console state, DHCP refresh/validation and credential redaction in WPF startup assertions.
- [ ] Native Windows runtime verification.

## Unreleased: switch workspace and CLI
- [x] Open a switch workspace from the switch card or its inspector. Ports shows peer, link/admin status and access or trunk VLANs, and applies edits. VLANs lists access ports and trunks per VLAN.
- [x] Lab-only switch CLI (`show interfaces status`, `show vlan brief`, `show interfaces trunk`, `show running-config`, `switchport` access/trunk VLAN edits, `shutdown`) that edits the same port settings as the cable inspector and packet simulator. It never runs host commands or does real network I/O.
- [x] Rapid Spanning Tree (#36): root bridge election with bridge/port priorities and port costs; root, designated, alternate and disabled port roles; discarding ports enforced in simulated frame forwarding; immediate reconvergence on link, port or switch failure; `show spanning-tree` and `spanning-tree priority|cost|port-priority` in the switch CLI, saved in labs and startup-config. One common tree for all VLANs; no timers or BPDU wire format. Native Windows check of the switch workspace output is pending.
- [x] Acceptance tests cover views, forwarding changes after access, trunk and shutdown edits, save/reopen, and rejection of malformed VLANs, ports, modes and powered-off switches. WPF startup smoke drives the Ports, CLI and VLAN tabs through the inspector launch.
- [x] LACP/EtherChannel (#40): up to 8 parallel cables between two switches. `channel-group <1-64> mode active|passive|on` bundles them into a port-channel. LACP and static modes are checked at both ends, member VLAN settings must match, and mismatched or misdirected members are suspended. Frames pick one bundled member per sender by source MAC and move to a survivor when a member fails. All members down takes the port-channel down. Adds `show etherchannel summary|detail` and `interface port-channel <n>` editing for all members. Groups are saved in labs and startup-config. Spanning tree treats a bundled port-channel as one port (`Po<n>`) with a bandwidth-based default cost; members that cannot bundle are disabled. A native Windows check of the switch workspace is pending.
- [x] Port security (first part of #54): `switchport port-security` on access ports with `maximum`, `violation protect|restrict|shutdown` and static `mac-address` entries. Addresses are learned only from committed console traffic, so graders stay read-only. Violations drop, count or err-disable the port, and `shutdown` then `no shutdown` recovers it. Adds `show port-security [address|interface]`. Settings are saved in labs and startup-config; learned addresses and counters are runtime only. Trunks and port-channel members are rejected. A native Windows check is pending.
- [x] DHCP snooping (second part of #54): `ip dhcp snooping`, `ip dhcp snooping vlan <list>` and per-port `ip dhcp snooping trust`. Server and relay replies entering an untrusted port on a snooped VLAN are dropped, on the client side and on the server side of a relay, and the drop is named in the renew trace. Successful leases are learned into `show ip dhcp snooping binding`; stale entries are pruned. Settings are saved in labs and startup-config; bindings are runtime only. No option 82, rate limits, IP Source Guard or Dynamic ARP Inspection. A native Windows check is pending.
- [ ] Separate startup configuration with save and reload; MAC address table learned from simulated frames per VLAN.
- [ ] Native Windows runtime and visual checks.

## Unreleased: firewall workspace
- [x] Open a dedicated firewall workspace from the topology or inspector.
- [x] Edit and reorder first-match CIDR/protocol rules, view interface status, and run simulated packet traces.
- [x] Add startup smoke checks for modal launch, rule validation and ordering, and default deny.
- [x] Firewall Trace selectors use a scoped dark surface for prompts, selected labels, and readable options. Startup smoke opens all three dropdowns and checks contrast and accessible labels.
- [ ] Native Windows runtime and visual verification.

## Preview: seeded fault generator (#59)
- [x] Core-only prototype, `SeededFaults` in `src/Eits.Core/SeededFaults.cs`. From a healthy Lab Builder lab (every goal passing), `Generate(source, seed, guided)` returns a learner copy with exactly one fault, plus a separate instructor key with the summary, repair and original value. Nothing from the key is written into the learner copy.
- [x] Four templates, each tried only where it fits the topology:
  - disconnected cable;
  - router port shut down;
  - wrong endpoint default gateway (the highest unused host in its subnet);
  - switch access port in the wrong VLAN.
- [x] A candidate is kept only if it fails at least one goal and restoring the original value passes every goal again. `Repair(learner, key)` is that proof.
- [x] The same source and seed always give the same fault and learner file. Candidates come in a fixed order, and a fixed integer mix picks one. The test pins the first seeds.
- [x] The learner ticket lists only the failing goals. **No Hints** has no hints; **Guided** adds one generic hint and one hint for the fault's category, with no addresses or ports. The source lab's own hints are dropped. Guided and No Hints share the same faulted topology, goals and ticket.
- [x] The source is only read. `WriteLearnerCopy(source, destination, seed, guided)` refuses the source path and any existing file, so it never overwrites a saved lab.
- [ ] Not yet:
  - a UI entry point;
  - writing a fault into startup-config, so `reload` on a router or switch restores its saved settings and may clear a port or VLAN fault;
  - templates for routing protocols, DHCP and DNS;
  - multi-ticket shifts.
