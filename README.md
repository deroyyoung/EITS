# Enterprise IT Simulator (EITS) 0.1.0

An offline Windows desktop practice lab. It simulates devices and Windows Server 2022 workflows; it does not run real Cisco firmware, modify the host, contact other machines, or require Hyper-V or a VM.

## Start here

1. On Windows 10/11 x64, unzip the release and run **EITS-Setup-0.1.0-x64.exe**. The installer is unsigned and per-user; no admin rights or .NET download are required. If Windows warns, verify the SHA-256 against the release checksum before deciding whether to run it. Follow your organization’s policies; do not disable security controls. Use Start → Enterprise IT Simulator. To remove it, use Settings → Installed apps.
2. The **Sales onboarding** starter is open on first launch. Read the **Practice lab** tab. Click **SRV01**, switch the right inspector to **Server / PC**, and promote it to a domain controller for **corp.test**. Follow the lab brief, then click **Grade**.
3. Click **Routing lab** for networking. Select the dashed red cable between **RTR01** and **SW02**, enable it, and apply. Add the two default gateways on both endpoints. Select PC01 and use **Packet trace** to ping the server's IPv4 and IPv6 addresses. Click **Grade** for live feedback.
4. Use **New** to free-build. Drag devices from the palette or click to add one. Move devices on the canvas, toggle **Connect cable**, select two devices, then click the cable to configure its ports. Switch ports support access or tagged trunk VLANs. On routers and firewalls, set interface addressing on each cable. The inspector configures ordered firewall rules and next-hop static routes.
5. Click **DNS/DHCP lab** to troubleshoot a client that can reach a printer by IP after renewal but cannot resolve its name. Check the DHCP scope options, renew the client again, and use **Grade** to check lease, IP reachability, and DNS separately.
6. Click **Save** for a versioned JSON lab file. Reopen with **Open**. Use invented credentials only. Active simulated sign-in sessions are not saved; sign in again after reopening. The console's **Help** lists supported commands. The graphical forms have password boxes.

## Router workspace

Double-click a router on the canvas, or select it and choose **Open router workspace** in the inspector. Connect cables first: Gi0/0, Gi0/1, and so on are labels assigned to the router's present cable ends in lab order. Removing a cable can renumber later labels the next time the workspace opens. **Interfaces** edits IPv4 address, prefix, and administrative state; it reads the same saved settings as the CLI. Use the existing cable inspector for IPv6. **Routing table** lists both families, including connected subnets and configured static/default routes. A route marked eligible has an active on-link interface; it does not prove the next-hop device replies.

Type **?** at any prompt for available commands. Example in the simulated Branch routing lab:

```text
enable
configure terminal
interface Gi0/0
ip address 10.77.10.1 255.255.255.0
no shutdown
end
show ip interface brief
show ip route
```

In global configuration mode, use `ip route <destination> <mask> <next-hop>` and `no ip route <destination> <mask> <next-hop>`. The simulator uses a directly connected next hop. Use the main window's **Save** to keep settings; CLI mode and command history are not saved. This is a limited IPv4 simulator, not a Cisco IOS shell or a Windows command prompt.

### OSPF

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
- Single area only: no area types, summarization, virtual links, authentication, default-route origination or redistribution.
- When two paths cost the same, one is chosen in router-ID order; equal-cost load sharing is not simulated. OSPF is IPv4 only (no OSPFv3).

### Static NAT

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
- Packet trace shows each translation, such as `RTR01: NAT inside source 10.1.0.10 → 203.0.113.10`. `show ip nat translations` lists the static entries and the inside and outside interfaces.

NAT settings appear in `show running-config` and `show startup-config`, are restored by `reload confirm`, and are saved with the lab. Labs without them save exactly as before.

Modeled on [RFC 2663](https://www.rfc-editor.org/rfc/rfc2663) §4.1.1 (Basic NAT) and [RFC 3022](https://www.rfc-editor.org/rfc/rfc3022) §2.1 (Basic NAT operation) and §4.1 (translating IP headers): only the IP addresses are translated, in both directions, with a static address binding (RFC 3022 §2.3, static address assignment). The inside/outside interface roles, the order of routing and translation, ARP for global addresses and the CLI follow Cisco IOS.

Simplifications:

- Static one-to-one mappings only. Dynamic pools, port address translation (NAPT/PAT, RFC 3022 §2.2), port forwarding and translation timeouts are not simulated, so there is no translation table that changes as traffic passes.
- IPv4 only. Application payloads that carry addresses (RFC 3022 §4.3, such as FTP) are not adjusted, because the simulator does not model payloads. Checksums are not modeled.
- The router itself is not translated when it originates a ping. NAT runs on routers only, not on firewalls.

## Switch workspace

Double-click a switch on the canvas, or select it and choose **Open switch workspace** in the inspector. Gi1/0/1, Gi1/0/2, and so on are labels for the switch's present cable ends in lab order, so removing a cable can renumber later ports the next time the workspace opens. **Ports** shows each port's peer, link and administrative state, and its access VLAN or trunk VLANs, and edits them. **VLANs** lists each VLAN in use with its access ports and the trunks carrying it. The Ports tab, the CLI and the cable inspector all edit the same saved port settings that the packet simulator uses.

A port with trunk VLANs is a trunk carrying those VLANs tagged; otherwise it is an access port in its access VLAN. This lab has no trunk that allows every VLAN, so choose the VLAN list. Type **?** at any prompt for available commands. Example:

```text
enable
show interfaces status
show vlan brief
configure terminal
interface Gi1/0/1
switchport access vlan 10
no shutdown
interface Gi1/0/3
switchport trunk allowed vlan 10,20
switchport trunk allowed vlan add 30-31
end
show interfaces trunk
show running-config
```

`switchport mode access` turns a trunk back into an access port, and `switchport trunk allowed vlan remove <list>` removes VLANs while keeping at least one. A trunk lists at most 128 VLANs. `show running-config` displays the current port settings; there is no separate startup configuration yet, so use the main window's **Save** to keep changes. There is no MAC address table yet: it will come from simulated frames per VLAN in a later change. This is a limited lab simulator, not a Cisco IOS shell; it never runs host commands or touches a real switch.

### Rapid Spanning Tree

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

### EtherChannel and LACP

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

### Port security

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

## Firewall workspace

Double-click a firewall with **Connect cable** off, or select **Open firewall workspace** in its Configure inspector. Use **Rules** to add, update, reorder, or remove rules. The first matching rule wins; unmatched traffic is denied. Rules are stateless, so requests and replies must each be permitted. **Interfaces** shows the attached cables, addresses, and link state. **Trace** runs a read-only simulation between two devices in the lab. Save the lab to keep rule changes.

## PC desktop

Double-click a computer on the canvas, or select it and click **Open PC desktop** in the inspector. Sign in to that simulated PC, then choose **Terminal** from Start or the taskbar. In the DNS/DHCP lab, try `ipconfig /all`, `ipconfig /renew`, then `ping 10.77.30.20`. The desktop network summary updates with the simulated lease. Select **Help** for more commands. Use ↑/↓ to recall commands, Ctrl+C/Ctrl+V to copy or paste, and `cls`, `clear`, or Ctrl+L to clear the transcript. History excludes credential commands. Closing and reopening a PC within the same loaded lab restores its tab, transcript, command history, and non-credential drafts. Practice lab instructions are selectable and copyable. Workspace state is not saved to the lab file. Save the lab to keep network settings. Terminal output is not saved. The terminal never reaches the host shell or sends live packets.

### Practice: map the Sales drive

1. Click **Drive lab**. PC01 is already joined to the lab domain, and the Sales and Accounting users already exist.
2. Double-click **SRV01**. In **File Shares**, create **Sales** and allow **SalesStaff** Read on both the Share and NTFS lists.
3. In **Drive Policy**, save **SalesDrive** for the **Sales** OU and map **S:** to `\\SRV01\Sales`.
4. Double-click **PC01**, choose **Domain account**, and sign in as **sales1** with the practice password **Demo-Drive-1**. Open **File Explorer**, expand **Mapped network drives**, and select **S:**, choose **Open selected drive**, and check for **Read access granted**.
5. Click **Grade**. To verify policy scope, sign out of PC01 and sign in as **accounting1** with the same practice password. Accounting should not see S:. Sign back in as **sales1** before grading.

The drive opens only a simulated SMB read check, not a Windows drive or folder. Drive policies and ACLs save with the lab; sign in again after reopening. The server and workstation use original EITS assets and styling.

### Open a simulated website

1. In **DNS/DHCP lab**, select **SRV01** and open **Server / PC**. Expand **Publish HTTP home page**, add a title and plain text, and choose **Apply**.
2. Double-click **PC01**, sign in to the local practice account, open **Terminal**, and run `ipconfig /renew`. Open **Web Browser** from the taskbar, and go to `http://10.77.30.10/`.
3. To use a name, correct the lab's DHCP DNS address to SRV01, renew the PC lease, and add an A record such as `portal.corp.test` → `10.77.30.10` on SRV01. Open `http://portal.corp.test/` from the PC.
4. Try `/missing` for a 404. Stop simulated HTTP from the server inspector to practice telling a stopped service from a DNS or routing failure. If your lab uses a firewall, permit **Http** (and **Dns** for named requests) in both directions; the rules are stateless.

The browser displays a single home page per server, over simulated HTTP port 80. After publishing, select **Import PNG for home page** on the server to attach one image. Each PNG can be up to 512 × 512 pixels and 1 MiB on disk; the combined decoded images in a lab may use up to 2 MiB. The browser makes a separate simulated HTTP request for the image, and also supports opening `/image` directly. You can replace or remove the image in the server inspector. Images are embedded as decoded pixels when saving the lab; the original file is not needed to reopen it. Stopping HTTP removes the published page and image. It does not run scripts, fetch actual sites, or support HTTPS. Published pages and firewall rules are saved in the lab. For a DNS name with multiple records, the browser tries up to 16 unique addresses and stops at the first HTTP response.

### Send email inside the lab

1. Build a small network with two PCs and an addressed server connected to a switch. Put all three on the same subnet or configure routes and gateways.
2. On the server's **Server / PC** tab, choose **Set up simulated mail** (e.g., `corp.test`). Assign mailboxes **alice** to **PC01** and **bob** to **PC02**.
3. Open **Email** on PC01. Enter the server IP (or a name configured on lab DNS), address a message to `bob@corp.test`, then choose **Send lab mail**. Open **Email** on PC02, enter the same server, and click **Refresh inbox**.
4. On routed firewall labs, allow **Smtp** for sends and **Pop3** for inbox checks. Rules are stateless and must allow both directions. A DNS name additionally requires permitted **Dns**. **Stop simulated mail** preserves inboxes while disabling access.

### Help desk tickets

Each lab has its own offline ticket queue, saved in the lab file. Nothing is sent anywhere; there are no accounts or notifications.

1. Click **Tickets** on the toolbar, then **Load sample incident** (or open a **New ticket** with a title, priority, optional affected device and description).
2. Record what you check as **investigation notes**. Adding the first note moves a new ticket to *In progress*. Adjust the priority while the ticket is open.
3. Enter a **resolution summary** and click **Resolve**, then **Close ticket**. **Reopen** returns a resolved ticket to work and keeps the earlier resolution as a note.
4. Save the lab; the queue reopens with it.

Each mail server is isolated, binds at most one mailbox to each PC, and retains the newest 20 messages per mailbox when you save the lab. Messages are plain text and are not removed when read. Deleting a PC also removes its mailboxes. No real accounts, credentials, messages outside the lab, attachments, or server-to-server relay.

### Practice: bring a help desk online

Open **Services lab** on the toolbar. Start with two PCs, a firewall, and a server. Inspect the lab brief, then restore DNS, publish the home page, and repair email send and inbox access one protocol at a time. **Grade** checks six objectives, including actual mail delivery and whether client pings remain blocked by the firewall. Grading does not change the lab.

### Practice: troubleshoot a branch outage

Open **Branch outage** to pick up incident INC-1042. Sales cannot open the internal support portal after a switch replacement, but Operations still can. Separate layer-2, lease, DNS, and routing symptoms without relaxing the guest firewall policy. Read the incident and approved change record, verify the working workstation before and after, and submit a brief incident handoff. This offline lab uses VLAN trunks, static routes, DHCP, DNS, and HTTP without requiring OSPF or NAT.

## What this version simulates

- Ethernet links and ports, drag-and-drop, six device types, zoom, and save/open.
- Static IPv4/IPv6 prefixes and default gateways, access VLANs and tagged switch trunks, EtherChannel/LACP port-channels between switches, switch port security, connected/static routes, ordered stateless ACLs, and ICMP trace with failure and return path.
- Windows Server: domain promotion, users/groups/membership/computers/flat OUs, join and sign-in, A/AAAA DNS, IPv4 DHCP address assignment, OU-scoped policy display, and share and NTFS allow/deny checks.
- Simulated CMD and PowerShell-style commands, event log, guided Sales, Routing, DNS/DHCP, Services, and Branch outage labs, automatic objective grading.

Not a full Packet Tracer replacement, Cisco IOS implementation, or real Windows Server. No dynamic routing, STP, NAT, stateful firewall, IPv6 DHCP/SLAAC, Active Directory replication/forests/nested OUs, real SMB/NTFS files, GPO enforcement or full shell. Printers are network endpoints, not driver/queue simulators. Packet traces are deterministic explanations rather than captures. Hyper-V is deferred.

## Build from source

Restore the Git bundle with:

    git clone EITS-0.1.0-source.bundle EITS
    cd EITS
    dotnet run --project tests/Eits.Tests -c Release
    dotnet build EITS.sln -c Release

Use .NET 8 SDK version 8.0.428 or a later supported .NET 8 servicing SDK. Run the WPF app on Windows with dotnet run --project src/Eits.Desktop -c Release. The core and tests run on Linux. WPF can be compiled from Linux but must be launched on Windows.

Use scripts/package.sh with Bash, .NET SDK, Python 3 and NSIS 3 to cross-publish to artifacts/win-x64 and create the per-user installer. scripts/Verify-Windows.ps1 runs an install/startup/uninstall test in a clean Windows account. See docs/PROGRESS.md for verification status and CLAUDE.md for agent collaboration.

### Simulated server desktop
Double-click a server to open its desktop. **Start → Server Manager** or the pinned taskbar button shows live status for the lab's directory, DNS, DHCP and shares. In **Add roles**, open DNS or DHCP configuration or enter a lab DNS domain such as `corp.test` to promote the selected server. Configure an IP on the server first. The existing File Shares, Console and Event Viewer use the same lab state. Power affects only this simulated device.

On a simulated domain controller, **Start → Active Directory** manages lab users, groups and OUs. A masked reset sets a new invented lab password. Deleted Objects can restore a user to the original OU or another lab OU; a conflicting account name or invalid destination prevents restoration. **Start → Group Policy Management** shows OU-linked settings, configures supported mapped-drive policies and reports the results for a selected joined lab computer. A mapped drive still needs separate Share and NTFS permissions to open. Save the lab to keep changes. Unsupported Windows roles and policy categories are not emulated.

### Router-on-a-stick
Use one cable between a router and a switch. Set the switch port to trunk and allow the VLANs you want to route; put hosts in access ports in those VLANs. In the router Console, use `enable`, `configure terminal`, `interface Gi0/0.10`, `encapsulation dot1q 10`, and `ip address 10.10.10.1 255.255.255.0`. Repeat for a second VLAN (for example, `Gi0/0.20` with tag 20 and address `10.10.20.1`). Set each host's gateway to its own VLAN's router address, then try a ping across VLANs. `show ip interface brief` and `show ip route` list the subinterfaces and connected routes. Use `shutdown`/ `no shutdown` on a subinterface or its physical parent; use `no interface Gi0/0.10` to remove one. The suffix and tag must match in EITS. No native VLAN is simulated on trunks; existing untagged router interfaces on access ports still work. Save the lab to retain these settings.

### Simulated MAC addresses, ARP and dotted masks
`getmac` and `ipconfig /all` show stable simulated Ethernet MAC addresses. VLAN subinterfaces share the physical MAC but maintain separate ARP entries. Explicit `ping`/`tracert` (or Send in the packet tool) learns IPv4 next hops, not remote-destination MACs. `arp -a` shows live, unambiguous learned neighbors. Grading, passive checks and IPv6 do not populate this cache, and it is not written to the lab file.

IPv4 settings, DHCP scope editor and console accept either prefix lengths or contiguous dotted masks. `subnet 10.77.10.129/26` and `subnet 10.77.10.129 255.255.255.192` report the same network. Valid but incorrect mask choices are not auto-corrected.

On a PC, `ipconfig /all` shows separate lines for the simulated adapter’s physical address, IPv4 address, subnet mask, IPv4 gateway, IPv6 address, IPv6 gateway and DNS server. Unconfigured values say `(not set)`; lease timestamps and other unmodeled Windows fields are not shown. See [Microsoft’s ipconfig reference](https://learn.microsoft.com/en-us/windows-server/administration/windows-commands/ipconfig) for the real command.

### Simulated startup configuration
In the router or switch console, enter `enable`. Use `show running-config` for current settings, `copy running-config startup-config` to record a device snapshot, and `show startup-config` to inspect it. Unsaved changes take effect immediately while you work. To discard them, enter `reload` for a warning, then `reload confirm`. This restores the device configuration and returns the console to its initial prompt, without restarting the app or any real device.

The snapshot covers the hostname, router static routes, and typed 802.1Q router subinterface addresses and enabled state, as well as administrative settings of each cable end belonging to that router or switch. It does not restore device positions, peer settings, link/cable state, runtime/session data, or removed cables. Reload clears only that device's learned ARP rows; they are not snapshotted. New cables keep their present settings. A hostname collision aborts the entire restore. Use the main window's **Save** to retain the startup snapshot and the current topology when reopening a lab.

### Create a custom practice lab
1. Build a working topology. In **Practice lab → Lab Builder**, give it a learner title and a help-desk ticket. Add IPv4, IPv6, or domain membership goals, then click **Check current lab**.
2. Add optional one-line hints. Apply the draft, save your authoring lab, then introduce a fault so at least one goal fails.
3. Open Lab Builder again and choose **Export with hints** or **Export without hints**. Share only that separate learner file. It contains the current, unsolved topology and no original event history or ticket queue. The no-hints export omits hint text from the file; use it when hints must not be recoverable from the file.
4. Open the exported file, read the ticket, and click **Grade**. Custom labs start without hints shown. When the file includes hints, learners can select **Guided mode → Reveal next hint**. Both modes grade against the same criteria.

### DNS outage variants

In **Practice lab**, choose **Start / replay DNS variant**. Both variants use the same INC-1058 ticket, grading goals, and initial score; the fault changes. Selecting the button again alternates to a fresh starter with a new save target. Save your current work first if you want to return to it. The ticket and grade do not reveal which fault is active.

### Update foundation (development only)

The offline verifier accepts a bounded, UTF-8, schema-1 JSON manifest with `schema`, `version`, `architecture`, `installer`, `length`, `sha256`, and optional version-specific plain-text `notes`. The detached RSA-PSS/SHA-256 signature covers the exact manifest bytes. The caller must provide a trusted, pinned DER SubjectPublicKeyInfo, never a key obtained alongside the manifest. Verify the exact installer stream against the signed length and digest. No fetching, storage channel, key provisioning, installer launch or desktop UI is implemented by this library. A future installation path must verify a private staged artifact and avoid replacing it between verification and launch.

For an explicitly approved disposable Windows test profile, `scripts/Verify-WindowsUpgrade.ps1` takes two distinct pre-supplied installers, their independently expected SHA-256 digests, a sample lab file, and the `-DisposableWindowsProfile` switch. It checks in-place replacement, both startups, per-user metadata/shortcuts, sample file byte preservation and uninstall. It does not prove that an arbitrary pre-upgrade lab opens in the new build, or select or run any online update channel. It is not run by existing CI.

## Offline study help

Use **Help → Documentation** above the topology for searchable, bundled concept explanations, support notes, and optional official references. **Help → Tutorials** contains separate step-by-step EITS walkthroughs. Reading either section works offline; only clicking an official reference passes its fixed HTTPS address to the default browser.

## Windows-first PC desktop (Option A)

Double-click a PC to sign in. Local practice accounts are `student` (standard user) or `administrator` (local administrator); the invented password for both is `Practice123!`. On a joined PC, select **Domain account** to use the account from your lab. Domain membership by itself does not grant local administrator rights. **Start → Sign out / Switch user** returns to sign-in.

Start and the centered taskbar open **Browser**, **Terminal**, **Email**, and **File Explorer** in the simulated desktop. **Start → Control Panel** lets a local lab administrator change simulated DNS; the terminal's `dnsclient <address>` enforces the same role. No action changes your real PC. **File Explorer** shows the local simulated C: drive; select a text file to read or edit it, or use the name field to create and copy files. The **Mapped network drives** section retains the existing share/NTFS access test. Local files and folders persist with a lab save, but sign-in state does not.

Terminal and File Explorer use the same simulated files. Try `cd Documents`, `mkdir Notes`, `cd Notes`, `touch welcome.txt`, `ls`, `pwd`, `cp welcome.txt copy.txt`, and `cat copy.txt`. Open the file in Explorer to add text, then return to Terminal to read it.

## DHCP scopes and relay

Open **Server Manager → Add roles → DHCP**. Select an existing scope to edit it or choose **New scope**. Each pool covers one IPv4 subnet, with its own gateway, DNS options and leases. Editing a scope replaces the selected scope and clears only its leases; renew the affected clients. Use the server console's `get-dhcpserverv4scope` to list scopes, `dhcp reserve <IPv4> <client>` to reserve an in-pool address for a lab device, or `dhcp remove <first IPv4>` to remove a scope.

For a remote VLAN, set the gateway on the router and configure `ip helper-address <server IPv4>` under that client-facing router interface or tagged subinterface. Configure the DHCP server's return route to the client subnet (a default gateway works in a directly connected setup). The router's client-facing IPv4 address selects the scope; `ipconfig /renew` shows that relay address and the simulated result. The helper persists in lab saves and router startup config.

EITS models DHCP scope selection and lease allocation using the existing routed path and firewall rules. It supports one DHCP helper per interface, reports competing offers, and does not model DHCP lease expiry/renewal timing, relay option 82, or real network traffic. See [RFC 2131](https://www.rfc-editor.org/rfc/rfc2131.html) and [Microsoft's DHCP scope guide](https://learn.microsoft.com/windows-server/networking/technologies/dhcp/dhcp-scopes).

## IPv4 Address Plan

Click **Address Plan** above the topology. **Subnets** lists configured prefixes, dotted masks, usable ranges, VLAN hints, gateways, DHCP pools and adapters. **Warnings** flags overlapping definitions and pools, unusable gateways, and addresses in a pool without a matching lease. These are review hints, not reachability verdicts: intentionally isolated networks can reuse addresses. The planner reads the lab without changing it. For point-to-point /31 behavior, see [RFC 3021](https://www.rfc-editor.org/rfc/rfc3021.html).
