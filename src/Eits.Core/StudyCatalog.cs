namespace Eits.Core;

public enum StudySection { Documentation, Tutorials }
public sealed record StudyReference(string Name, string Address);
public sealed record StudyTopic(string Title, string Keywords, string Support, string Body, StudyReference? Reference=null);

/// <summary>Bundled help. This catalog does not fetch pages, read a lab file, or inspect the host network.</summary>
public static class StudyCatalog
{
    const string Microsoft="https://learn.microsoft.com/en-us/windows-server/";
    const string Rfc="https://www.rfc-editor.org/info/rfc";
    const string CiscoVlan="https://www.cisco.com/c/en/us/support/docs/lan-switching/inter-vlan-routing/14976-50.html";
    static readonly StudyTopic[] Documentation =
    [
        new("IPv4 subnets and CIDR","prefix mask IPv6 default gateway","Supported: addresses, prefixes and gateways",
            "A prefix length counts network bits. Devices on the same subnet normally exchange frames directly; a device uses a gateway to reach a different network. In EITS, select a device and use Configure to set its address and prefix. For a /24, enter 24 or 255.255.255.0 in IPv4 prefix or mask. Open Address Plan above the topology to see the IPv4 inventory and warnings. It does not change your settings.",
            new("IETF RFC 4632: CIDR",Rfc+"4632/")),
        new("ARP and IPv6 Neighbor Discovery","IP MAC layer 2 gateway","Supported: simulated IPv4 ARP cache and IPv6 resolution traces",
            "ARP finds the link-layer address for a local IPv4 next hop. A remote destination generally requires resolving the gateway, not the remote host. IPv6 uses Neighbor Discovery instead. Run ping, then arp -a to inspect learned IPv4 neighbors. Use getmac to see the PC’s own simulated MAC. EITS can report conflicting addresses and does not capture physical network frames.",
            new("IETF RFC 826: ARP",Rfc+"826/")),
        new("VLANs, access ports and trunks","802.1Q switch router-on-a-stick subinterfaces","Supported: access VLANs, switch trunks and tagged router subinterfaces",
            "An access port assigns untagged traffic to one VLAN. A trunk can carry multiple tagged VLANs. A router can connect otherwise separate IP networks. EITS supports router-on-a-stick with tagged subinterfaces and allowed VLANs. It does not run IOS or implement every command in the Cisco guide.",
            new("Cisco: Inter-VLAN routing and 802.1Q",CiscoVlan)),
        new("Connected and static routes","IPv4 IPv6 next hop route table default","Supported: connected and static routes",
            "Connected routes come from configured interfaces. A static route tells a router which next hop to use for a specified destination prefix; a default route is the fallback. A more specific matching prefix wins. Check the return route as well as the forward route.",
            new("IETF RFC 4632: Prefixes and forwarding",Rfc+"4632/")),
        new("DNS name resolution","hostname A AAAA Windows Server nslookup","Supported: simulated records and name lookups",
            "DNS resolves names, including hostnames used to find a web server or a domain controller. Compare access by IP with access by name. If direct IP traffic works but names fail, inspect the client's DNS server setting, reachability, and the record on the simulated server.",
            new("Microsoft Learn: DNS overview",Microsoft+"networking/dns/dns-overview")),
        new("DHCP leases, scopes and relay","ipconfig renew address pool prefix gateway helper giaddr","Supported: multiple IPv4 scopes, reservations and relay",
            "A DHCP scope defines which addresses a server can lease and which network settings it supplies. After fixing the scope, renew the client's lease and check its IP, prefix, gateway and DNS. For another VLAN, a router helper forwards DHCP to the lab server. The relay’s client-facing address (giaddr) selects the scope, and both routed directions must work. A lease does not prove that DNS can answer. Lease expiry and option 82 are not modeled.",
            new("Microsoft Learn: DHCP Server",Microsoft+"networking/technologies/dhcp/dhcp-top")),
        new("Active Directory Domain Services","AD DS join DC OU users groups Windows Server","Supported: simulated domain setup, join and sign-in",
            "AD DS organizes identities and computers in a domain. Domain members need working DNS to locate a domain controller. EITS models users and computers for practice; use only fictional accounts and passwords.",
            new("Microsoft Learn: AD DS overview",Microsoft+"identity/ad-ds/get-started/virtual-dc/active-directory-domain-services-overview")),
        new("Group Policy and mapped drives","GPO OU shared folder Sales","Partial: selected simulated policy settings",
            "Group Policy applies configuration to users or computers within scope. In EITS, the Drive lab lets you link a drive mapping to an OU and test it after signing in. A visible drive mapping does not by itself grant access to the share.",
            new("Microsoft Learn: Group Policy overview",Microsoft+"identity/ad-ds/manage/group-policy/group-policy-overview")),
        new("Share and NTFS permissions","SMB ACL Read Users Groups Access Denied","Partial: simulated share and file permission checks",
            "A network share and the underlying file permissions are separate checks. In the Drive lab, compare a Sales account and an Accounting account against the same share. Checking access in EITS does not change Windows permissions on your computer.",
            new("Microsoft Learn: icacls (real Windows file ACLs)",Microsoft+"administration/windows-commands/icacls")),
        new("Packet traces and Wireshark","capture ping tracert network troubleshooting","Partial: EITS traces simulated decisions, not real packets",
            "A simulator trace explains modeled forwarding, delivery or failure. Wireshark observes actual packet data and provides capture and display filters. The tools answer different questions; EITS does not provide a Wireshark capture or access your adapters.",
            new("Wireshark User’s Guide","https://www.wireshark.org/docs/wsug_html_chunked/")),
        new("OSPF","dynamic routing area link state shortest path","Supported: simulated single-area IPv4 OSPFv2",
            "OSPF routers use link costs to choose routes. In EITS, use show ip ospf neighbor and show ip route to compare neighbors and routes before and after a link failure. EITS reconverges immediately; protocol timers and multiple areas are not modeled.",
            new("IETF RFC 2328: OSPFv2",Rfc+"2328/")),
        new("BGP","dynamic routing AS autonomous system policy","Study only: not modeled in this release",
            "BGP exchanges reachability among autonomous systems. Routing policy matters: the chosen path is not simply a shortest physical path. Study how the AS path helps detect loops.",
            new("IETF RFC 4271: BGP-4",Rfc+"4271/")),
        new("NAT","translation PAT address port","Supported: simulated static one-to-one IPv4 NAT; no PAT",
            "Network Address Translation changes address information at a boundary. In EITS, mark inside and outside router interfaces, configure a static mapping, and check show ip nat translations. A mapping is not a firewall rule; PAT and dynamic pools are not modeled.",
            new("IETF RFC 3022: Traditional NAT",Rfc+"3022/"))
    ];
    static readonly StudyTopic[] Tutorials =
    [
        new("First steps: add a PC and ping it","first start beginner new user getting started add device cable configure console grade ping","Tutorial · works offline · start here",
            """
            This is the same loop you will use in every lab: add, cable, configure, test, Grade. Open Labs → First Steps (it opens automatically the first time you run EITS, not on later launches).
            1. Look at the canvas. PC01 and SW01 are already there with a cable between them. Click PC01 to select it. The Configure tab on the right shows its address, 10.77.1.10.
            Expected: the Inspector shows 10.77.1.10.
            2. In the DEVICES rail on the left, click Computer. A new device named PC02 appears on the canvas.
            3. Click Connect cable. Click PC02, then click SW01. A line joins them. Click Connect cable again to turn cable mode off.
            4. Click PC02, open the Configure tab, set IPv4 address to 10.77.1.20 and IPv4 prefix or mask to 24, leave the gateway blank and click Apply device configuration.
            Expected: the PC02 card shows 10.77.1.20.
            5. Click PC01, open the Console tab, type this command and click Run:
            `ping 10.77.1.20`
            Expected: the output starts with this line:
            ``PASS  PC02 replied from 10.77.1.20.``
            6. Click Grade at the top right. A result card shows the score, and the Practice lab tab shows each objective as PASS or TODO.
            Expected: the card says Passed, 4/4, and the Practice lab tab says 4 / 4 objectives met. If an objective says TODO, re-read its text. The usual causes are a missing cable, a typo in the address, or a prefix other than 24.
            Next step: open the Routing lab and follow Routing lab: repair the branch link.
            """),
        new("Routing lab: repair the branch link","routing lab gateway cable grade console packet inspector second after first steps","Tutorial · works offline · after First steps",
            """
            These steps also appear in the project documentation. Everything you need to finish the lab is here in Help → Tutorials. Do First steps first if you have not already.

            1. On a first run, EITS opens the First Steps lab. Look around the window: the File / Edit / Labs / View / Help menus, Grade at the top right, the Devices rail and Connect cable, the canvas, Practice lab / Console / Packet trace at the bottom, and the Inspector on the right. Later launches open a blank lab. Start Here, in Help and on the Devices rail, opens First Steps again and asks before replacing an unsaved lab. Labs → Routing opens the next lab.
            2. Choose Labs → Routing. If EITS asks about unsaved changes, save your work first, or choose No to stay in your lab.
            Expected: five devices appear (PC01, SW01, RTR01, SW02, SRV01). The status bar says Opened Branch routing. The RTR01–SW02 cable is dashed red because it is disconnected.
            3. Open the Practice lab tab.
            Expected: the brief starts with ROUTING 01  //  Repair the branch link.
            4. Click Grade.
            Expected: 0 / 3 objectives met, with each objective listed as TODO.
            5. Click PC01. In Console, run `ipconfig /all`, then `ping 10.77.20.10`.
            Expected: FAIL  PC01 has no usable IPv4 address or route.
            6. Click the dashed RTR01–SW02 cable. In the Inspector tick Cable connected and click Apply cable & ports, then click Grade.
            Expected: the cable turns solid, and Grade shows 1 / 3 objectives met with PASS  Router-to-server-switch cable enabled.
            7. Click PC01. In Configure set IPv4 gateway (optional) to 10.77.10.1 and IPv6 gateway (optional) to 2001:db8:10::1, then click Apply device configuration.
            8. Click SRV01 and set IPv4 gateway 10.77.20.1 and IPv6 gateway 2001:db8:20::1. Apply.
            9. Click PC01 and, in Console, run `ping 10.77.20.10` and `ping 2001:db8:20::10`.
            Expected: PASS  SRV01 replied from 10.77.20.10. and PASS  SRV01 replied from 2001:db8:20::10.
            10. Optional: in Packet trace, send a ping to 10.77.20.10 or SRV01 and step through it with Next ›.
            11. Make sure Connect cable is off. Double-click PC01, leave Local account selected, and sign in as student with Practice123!. Open Start → Terminal and run `ping 10.77.20.10`.
            Expected: PASS  SRV01 replied from 10.77.20.10.
            12. Double-click RTR01, open CLI, and run `show ip interface brief`.
            Expected: Gi0/0 and Gi0/1 are up/up. Before the cable was connected, Gi0/1 showed down/down.
            13. Double-click SRV01. It opens locked: click Send Ctrl+Alt+Del, then Administrator, type Practice123! and click Sign in. Choose Yes on the simulated User Account Control prompt to open Server Manager and see the dashboard. Close it without changing anything.
            14. Click Grade.
            Expected: 3 / 3 objectives met.
            15. Click Save if you want to keep this attempt (the first save asks for a folder and name). To start the lab again, save your work first, or choose No to stay in your lab, then choose Labs → Routing.

            Stuck? Read the exact FAIL line: it names the device that could not continue. Packet trace replays a ping hop by hop. Typing help in Console lists every command.
            """),
        new("Small-office routing: repair a link and verify static NAT","tutorial 12 small office OSPF failover static NAT tracert manual scoring","Tutorial · works offline · free build · manual scoring",
            """
            Use New to build this exercise. It is not a built-in lab, and Grade does not score it. Record the evidence in each step and use the manual checklist below.

            1. Add three routers, a Windows Server, a switch and two PCs. Connect in order so the port names below match: RTR01–RTR02, RTR01–RTR03, RTR02–RTR03, RTR01–SRV01, RTR03–SW01, PC01–SW01, PC02–SW01.
            2. On each router CLI, use enable, configure terminal, interface Gi0/x, then ip address ADDRESS MASK; use exit after each interface. Use 255.255.255.252 for /30 and 255.255.255.0 for /24.
               RTR01: Gi0/0 10.0.12.1/30, Gi0/1 10.0.13.1/30, Gi0/2 203.0.113.1/24.
               RTR02: Gi0/0 10.0.12.2/30, Gi0/1 10.0.23.1/30.
               RTR03: Gi0/0 10.0.13.2/30, Gi0/1 10.0.23.2/30, Gi0/2 10.3.30.1/24.
               In Configure, give PC01 10.3.30.10/24 and PC02 10.3.30.11/24, both with gateway 10.3.30.1. Give SRV01 203.0.113.50/24 with no gateway. Click Apply device configuration on each.
            3. In configuration mode on each router, enter router ospf 1, router-id (1.1.1.1, 2.2.2.2 or 3.3.3.3 for RTR01, RTR02 or RTR03), and network 10.0.0.0 0.255.255.255 area 0. On RTR01 also enter network 203.0.113.0 0.0.0.255 area 0. On RTR01 and RTR03 enter passive-interface Gi0/2. Enter end on each router.
            Expected: RTR03 show ip ospf neighbor shows two FULL neighbors; show ip route lists 203.0.113.0/24 [110/2] via 10.0.13.1. From PC01 Console, tracert 203.0.113.1 shows two hops. Ping to 203.0.113.50 fails because SRV01 cannot answer PC01's private address.
            4. Select the RTR01–RTR03 cable, untick Cable connected, and click Apply cable & ports. On RTR03 run `show ip interface brief`, `show ip ospf neighbor` and `show ip route`. On PC01 repeat `tracert 203.0.113.1`. Write down the failed link and the evidence, then reconnect it.
            Expected: RTR03 Gi0/0 shows down/down, RTR02 is the only FULL neighbor, the route becomes [110/3] via 10.0.23.1, and RTR02 is hop 2 in a three-hop trace. After repair, both neighbors, the cost of 2 and the original two-hop trace return.
            5. In RTR01 configuration mode, set ip nat inside on Gi0/0 and Gi0/1 and ip nat outside on Gi0/2. Exit each interface before selecting the next. Enter `ip nat inside source static 10.3.30.10 203.0.113.10` in global configuration mode, then `end`. Run `show ip nat translations`.
            Expected: 203.0.113.10 maps to 10.3.30.10. PC01 tracert 203.0.113.50 reaches SRV01 at hop 3; PC02 tracert -h 4 203.0.113.50 times out starting at hop 3 because the server has no route to 10.3.30.11. From SRV01, tracert 203.0.113.10 reaches PC01 via the mapping. Trace complete alone does not mean the destination answered.
            6. Optional: disconnect the direct link again and check that PC01 reaches SRV01 in four hops through RTR02. Reconnect before saving. Or save the repaired lab and open it again, then confirm the three-hop trace.

            Manual checklist (20 points; pass at 16 with all starred checks): topology and addresses (2); three adjacencies and passive interfaces (2); recorded baseline (1); *correct failed link and interfaces (3); failure evidence in trace, neighbor table and route table (2); *neighbor, route and hop recovery (3); NAT entry, interface roles and no SRV01 gateway (2); mapped PC reaches SRV01 (1); *unmapped PC fails and you explain why (2); *inbound trace reaches PC01 (1); optional detour or persistence check (1).
            """),
        new("Build and ping two PCs","new topology computer cable IPv4 address configure packets","Tutorial · works offline",
            """
            1. Click New. On the DEVICES rail, add two computers to the canvas.
            2. Select PC01 and open Configure. Set IPv4 address to 10.50.8.10, IPv4 prefix or mask to 24, leave the gateway blank, and click Apply device configuration.
            3. Select PC02 and repeat with 10.50.8.20 and prefix 24.
            4. Click Connect cable, then select PC01 and PC02. Turn off Connect cable mode if it is still on.
            5. Select PC01. In Console, enter `ping 10.50.8.20` and click Run.
            Expected: ping succeeds on the local subnet with no router. If not, check the cable, power and prefixes.
            """),
        new("Configure an access VLAN","switch ports trunk isolate devices ping","Tutorial · works offline",
            """
            1. Click New. Add PC01, PC02 and a switch. Give the PCs 10.50.8.10 and 10.50.8.20 with IPv4 prefix or mask 24, using Configure → Apply device configuration.
            2. Use Connect cable to connect each PC to the switch on its own cable.
            3. Exit cable mode and double-click SW01. On Ports, select the port connected to PC01, choose Access, enter VLAN 10, and click Apply port.
            4. Repeat for the port connected to PC02. Close the switch and ping 10.50.8.20 from PC01 using Console.
            Expected: the ping works when both ports are in VLAN 10. Change only PC02's switch port to VLAN 20 and retest; without inter-VLAN routing, the ping fails.
            """),
        new("Troubleshoot the DNS/DHCP lab","scope lease renew DNS nslookup grading","Tutorial · works offline",
            """
            1. Click DNS/DHCP lab and read the incident in Practice lab. Click Grade.
            Expected: 0 / 3.
            2. Select PC01. In Console, run `ipconfig /all`.
            Expected: every value is (not set).
            3. Run `ipconfig /renew`.
            Expected: DHCP lease: 10.77.30.100. Grade now shows 2 / 3 (lease and IP reachability pass).
            4. Run `ping 10.77.30.20`.
            Expected: PASS  PRN01 replied from 10.77.30.20.
            5. Run `nslookup print.corp.test`.
            Expected: ERROR: No unique simulated DNS server at that address.
            6. Run `ipconfig /all` again and read DNS Server. It is not SRV01's address (10.77.30.10). Fix the scope on SRV01: in the server DHCP tab (sign in as .\Administrator with Practice123! first), or in Console run `dhcp scope 10.77.30.100 10.77.30.119 24 - 10.77.30.10`.
            Expected: DHCP scope enabled. The "-" means no gateway.
            7. Editing a scope clears its leases, so select PC01 and run `ipconfig /renew` again, then `nslookup print.corp.test`, then Grade.
            Expected: DHCP lease: 10.77.30.100, print.corp.test → 10.77.30.20, and 3 / 3 objectives met.
            """),
        new("Use PC desktop apps","workstation Start File Explorer Terminal browser email","Tutorial · works offline",
            """
            1. Turn off Connect cable mode and double-click a PC. Choose Local account and use the practice student login.
            2. Open Start → File Explorer. Under Documents, create a folder named Notes.
            3. Open Start → Terminal. Run `cd Documents`, then `ls`.
            Expected: Notes appears in Terminal because the two apps share the same simulated files. Minimize Terminal with its own minus button and restore it from the simulated taskbar.
            """),
        new("Create and share a practice lab","Lab Builder goals Guided No Hints export","Tutorial · works offline",
            """
            1. On a working topology, open Practice lab → Lab Builder. On Brief, enter a learner title and help-desk ticket, then Next.
            2. On Goals, add a goal, such as IPv4 reachability from one device to another. The pass or fail line updates as you add it. Next, then add optional hints, one per line.
            3. On Review, apply the draft, then introduce a fault that breaks a goal. Reopen Lab Builder and export with hints or without hints.
            Expected: the separate learner file contains the broken starter. Grade before and after the repair. Exporting without hints leaves all hint text out of the file.
            """),
        new("Troubleshoot DHCP relay across VLANs","DHCP giaddr relay helper scope lease VLAN","Tutorial · works offline",
            """
            1. On a topology with working inter-VLAN routing, open the server's DHCP tab. Add a scope for the client subnet with the correct gateway and DNS.
            2. Under the router interface or tagged subinterface facing that client VLAN, configure ip helper-address followed by the DHCP server’s IPv4 address.
            3. Check the server’s return route to the client subnet. At the client, run `ipconfig /renew`, then `ipconfig /all`.
            Expected: the trace identifies the relay address (giaddr) and the client receives the scope for its own VLAN. If it fails, check the helper, matching scope, and forward and return reachability.
            """),
        new("Save a lab and reopen it","save open topology saved file project","Tutorial · works offline",
            """
            1. Build a small topology or open an exercise. Click Save.
            2. On its first save, choose a distinctive filename and folder. EITS saves a lab as an .eits.json file.
            3. Use Open and choose that file. If EITS asks about unsaved changes, save your work first, or choose No to stay in your lab, before opening another lab.
            4. Compare the devices, cables and settings with what you saved. Run the same ping or Grade check to verify the reopened configuration.
            Expected: saved topology and configuration return; this is an EITS project file, not a capture of live network traffic.
            """),
        new("Give Sales a mapped S: drive","drive lab share NTFS SalesStaff policy domain File Explorer","Tutorial · works offline",
            """
            1. Choose Labs → Mapped drive (Sales), then click Grade.
            Expected: 0 / 5.
            2. Double-click SRV01. Choose Send Ctrl+Alt+Del → Administrator, use the fictional password Practice123!, and click Sign in. Open Start → File Shares, click New share…, enter Sales, and click Create.
            3. Click Permissions…, select Sales, enter SalesStaff under User or group, and leave Allow Read ticked. Click Set Share permission, then Set NTFS permission and Close.
            Expected: SalesStaff Read is allowed on both the Share and NTFS lists.
            4. Open the Drive Policy tab. Enter Policy name SalesDrive, Target organizational unit (OU) Sales, Drive letter S:, Simulated share path \\SRV01\Sales. Click Save drive policy.
            5. Close the server window. Double-click PC01, choose Other user, and sign in as sales1 with Demo-Drive-1.
            6. Open File Explorer, expand Mapped network drives, select S: and click Open selected drive.
            Expected: S:  Read access granted to \\SRV01\Sales.
            7. Close the PC window and click Grade.
            Expected: 5 / 5 objectives met.
            Optional: Sign out, sign in as accounting1 with Demo-Drive-1, and check File Explorer again. The S: drive is not listed. Sign back in as sales1 before grading again.
            """),
        new("Build the Sales onboarding domain","sales lab promote OU user group DHCP join DriveMap share","Tutorial · works offline",
            """
            1. Click Sales lab, then Grade.
            Expected: 0 / 6.
            2. Promote SRV01 to corp.test: double-click SRV01, sign in as .\Administrator with Practice123! (Send Ctrl+Alt+Del → Administrator), choose Yes on the UAC prompt for Server Manager, then Add Roles and Features (Server Roles: Active Directory Domain Services; AD DS: corp.test; Install); or select SRV01 and run `domain new corp.test`.
            Expected: Domain corp.test ready.
            3. Start, Active Directory opens Active Directory Users and Computers (no second UAC prompt in the same sign-in). Create OU Sales, user sales1 in that OU with an invented password of 6–128 characters, group SalesStaff, and add sales1 to SalesStaff. Console: ou add Sales, then user add, group add, and group member.
            4. Create the DHCP scope on SRV01: first 10.77.10.100, last 10.77.10.119, prefix 24, no gateway, DNS 10.77.10.10. Console: dhcp scope 10.77.10.100 10.77.10.119 24 - 10.77.10.10.
            Expected: DHCP scope enabled.
            5. Select PC01, run `ipconfig /renew`, then `join corp.test`, then `signin sales1` followed by the password you set.
            Expected: DHCP lease: 10.77.10.100, Joined corp.test, and Signed in as sales1.
            6. Link SalesDrive to the Sales OU. For an S: drive in File Explorer, save S: → \\SRV01\Sales in Drive Policy / Group Policy Management. The older console command gpo link SalesDrive Sales DriveMap S also passes Grade and appears in gpresult, but does not create a File Explorer drive because it specifies no share path.
            7. On PC01 run `gpresult /r`.
            Expected: SalesDrive  Sales  DriveMap=S, or SalesDrive  Sales  MappedDrive=S: \\SRV01\Sales.
            8. On SRV01 create the Sales share and allow SalesStaff Read on both Share and NTFS lists (share add, acl). On PC01 run `net use \\SRV01\Sales`, then Grade.
            Expected: Access granted. and 6 / 6 objectives met.
            """),
        new("Bring the help desk services online","services lab firewall DNS HTTP SMTP POP3 default deny","Tutorial · works offline",
            """
            1. Click Services lab, then Grade.
            Expected: 1 / 6 (only FW01 blocks client pings already passes). FW01 has no rules, so it blocks everything else.
            2. On PC01 (student / Practice123!) run `nslookup helpdesk.corp.test`.
            Expected: ERROR: The configured DNS server is unreachable.
            3. On FW01 add Allow rules for Dns, Http, Smtp and Pop3 in both directions between 10.77.41.0/24 and 10.77.42.10/32 (eight rules). Do not allow ICMP or an allow-all rule.
            4. After the DNS rules, nslookup helpdesk.corp.test should return helpdesk.corp.test → 10.77.42.10.
            5. On SRV01 publish an HTTP home page, then on PC01 browse to http://helpdesk.corp.test/ once HTTP is allowed.
            Expected: HTTP 200 and your page.
            6. After SMTP rules, on PC01 Email send to bob@corp.test with subject exactly Lab check-in.
            Expected: Delivered to bob@corp.test inside this lab.
            7. After POP3 rules, on PC02 Email click Refresh inbox and confirm Alice's message. From PC01, ping 10.77.42.10 must still fail, then Grade.
            Expected: FAIL  FW01 blocked Icmp (default deny). and 6 / 6 objectives met.
            """),
        new("Troubleshoot the DNS outage variants","dns outage portal variant firewall client resolver INC-1058","Tutorial · works offline",
            """
            1. In Practice lab, click Start / replay DNS variant. Each click opens a fresh copy and alternates between two faults behind the same ticket. If EITS asks about unsaved changes, save your work first, or choose No to stay in your lab.
            2. Click Grade.
            Expected: 2 / 4 (direct web access and ICMP blocking already pass).
            3. On PC01 run `ipconfig /all` and `nslookup portal.example.test`. Read the error:
            - ERROR: No unique simulated DNS server at that address. means the client points at the wrong DNS address (variant A: set DNS to 10.44.20.10 in Configure, or as administrator with dnsclient).
            - ERROR: The configured DNS server is unreachable. means the address is right but DNS traffic is blocked (variant B: allow Dns both ways between 10.44.10.10/32 and 10.44.20.10/32). Do not allow ICMP.
            4. Confirm http://portal.example.test/ opens, and that ping to the server is still blocked, then Grade.
            Expected: 4 / 4 objectives met.
            """),
        new("Troubleshoot the branch outage incident","branch outage trunk VLAN DHCP scope DNS portal handoff","Tutorial · works offline",
            """
            1. Click Branch outage and read the brief and change record in Practice lab. Click Grade to see the starting score.
            2. On PC01, compare ping, ipconfig /renew, nslookup and browsing by IP versus by name. Typical first failure: renew fails until SW01's trunk to SW02 carries both VLAN 10 and VLAN 30 (Ports tab, Trunk VLANs 10,30, or `switchport trunk allowed vlan add 10`).
            Expected: after the trunk fix, ipconfig /renew gives DHCP lease: 10.66.10.100 and Grade shows 4 / 6.
            3. If names still fail, check the DNS address the scope hands out. The change record says DNS is 10.66.20.10; a wrong scope DNS such as 10.66.20.99 causes ERROR: No unique simulated DNS server at that address. Fix with `dhcp scope 10.66.10.100 10.66.10.119 24 10.66.10.1 10.66.20.10`, then renew PC01.
            4. Retest: PC01 resolves and opens http://support.corp.test/; PC02 still works; PC03 still cannot reach the portal. Do not change firewall rules or static routes. Click Grade.
            Expected: 6 / 6 objectives met.
            """),
        new("Work a help desk ticket","tickets queue priority notes resolve close incident","Tutorial · works offline",
            """
            1. Click Tickets. The Help desk tickets window opens.
            2. Click Load sample incident, or fill in New ticket and click Open ticket.
            3. Select the ticket. Click Start work, or add your first note (Investigation notes, Technician, Add note). The first note moves a New ticket to In progress.
            4. Change Priority with Set priority while the ticket is open.
            5. When the incident is fixed, write a Resolution summary and click Resolve. A resolved ticket can be opened again (the old resolution is kept as a note) or finished with Close ticket. Closed tickets are final.
            6. Save the lab; the queue comes back with it.
            Expected: the ticket moves from New to In progress to Resolved, and it is stored with the lab file.
            """),
    ];

    public static IReadOnlyList<StudyTopic> Search(StudySection section, string query)
    {
        var words=query.Split((char[]?)null,StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
        var topics=section==StudySection.Tutorials?Tutorials:Documentation;
        return topics.Where(t=>words.All(w=>($"{t.Title} {t.Keywords} {t.Support} {t.Body}")
            .Contains(w,StringComparison.OrdinalIgnoreCase))).ToArray();
    }

    // Accept only exactly bundled HTTPS links. A selected lab or search text cannot provide a destination.
    public static bool IsBundledReference(string address)=>Documentation.Any(t=>t.Reference?.Address==address)
        && Uri.TryCreate(address,UriKind.Absolute,out var uri) && uri.Scheme==Uri.UriSchemeHttps
        && uri.UserInfo.Length==0 && uri.IsDefaultPort;
}
