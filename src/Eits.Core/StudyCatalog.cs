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
            "A prefix length counts network bits. Devices on the same subnet normally exchange frames directly; a device uses a gateway to reach a different network. In EITS, select a device and use Configure to set its address and prefix. For a /24, enter 24 or 255.255.255.0 in the IPv4 prefix field. Open Address Plan above the topology to see the IPv4 inventory and warnings. It does not change your settings.",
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
        new("OSPF","dynamic routing area link state shortest path","Study only: not modeled in this release",
            "OSPF routers exchange information about links and calculate a shortest-path tree. Study the distinction between becoming neighbors, exchanging topology information, and selecting the route used for forwarding.",
            new("IETF RFC 2328: OSPFv2",Rfc+"2328/")),
        new("BGP","dynamic routing AS autonomous system policy","Study only: not modeled in this release",
            "BGP exchanges reachability among autonomous systems. Routing policy matters: the chosen path is not simply a shortest physical path. Study how the AS path helps detect loops.",
            new("IETF RFC 4271: BGP-4",Rfc+"4271/")),
        new("NAT","translation PAT address port","Study only: not modeled in this release",
            "Network Address Translation changes address information at a boundary. With port translation, multiple internal conversations can share an external address. NAT is not the same thing as firewall policy.",
            new("IETF RFC 3022: Traditional NAT",Rfc+"3022/"))
    ];
    static readonly StudyTopic[] Tutorials =
    [
        new("Build and ping two PCs","new topology computer cable IPv4 address configure packets","Tutorial · works offline",
            """
            1. Click New. From the device palette, add two computers to the canvas.
            2. Select PC01 and open Configure. Set IPv4 address to 10.50.8.10, IPv4 prefix to 24, leave the gateway blank, and click Apply device configuration.
            3. Select PC02 and repeat with 10.50.8.20 and prefix 24.
            4. Click Connect cable, then select PC01 and PC02. Turn off Connect cable mode if it is still on.
            5. Select PC01. In Console, enter ping 10.50.8.20 and click Run.
            Expected: ping succeeds on the local subnet with no router. If not, check the cable, power and prefixes.
            """),
        new("Configure an access VLAN","switch ports trunk isolate devices ping","Tutorial · works offline",
            """
            1. Click New. Add PC01, PC02 and a switch. Give the PCs 10.50.8.10 and 10.50.8.20 with IPv4 prefix 24, using Configure → Apply device configuration.
            2. Use Connect cable to connect each PC to the switch on its own cable.
            3. Exit cable mode and double-click SW01. On Ports, select the port connected to PC01, choose Access, enter VLAN 10, and click Apply port.
            4. Repeat for the port connected to PC02. Close the switch and ping 10.50.8.20 from PC01 using Console.
            Expected: the ping works when both ports are in VLAN 10. Change only PC02's switch port to VLAN 20 and retest; without inter-VLAN routing, the ping fails.
            """),
        new("Troubleshoot the DNS/DHCP lab","scope lease renew DNS nslookup grading","Tutorial · works offline",
            """
            1. Click DNS/DHCP lab and read the incident in Practice lab. Select PC01.
            2. In Console, run ipconfig /all, then ipconfig /renew. Compare ping 10.77.30.20 with nslookup print.corp.test.
            3. If IP reachability works but DNS fails, double-click SRV01, open DHCP, and check the DNS server supplied by the scope against the lab brief. Repair only that setting and click Apply scope.
            4. Return to PC01, renew its lease again, repeat nslookup, and click Grade.
            Expected: the printer remains reachable by IP and its hostname resolves after the client renews.
            """),
        new("Use PC desktop apps","workstation Start File Explorer Terminal browser email","Tutorial · works offline",
            """
            1. Turn off Connect cable mode and double-click a PC. Choose Local account and use the practice student login.
            2. Open Start → File Explorer. Under Documents, create a folder named Notes.
            3. Open Start → Terminal. Run cd Documents, then ls.
            Expected: Notes appears in Terminal because the two apps share the same simulated files. Minimize Terminal with its own minus button and restore it from the simulated taskbar.
            """),
        new("Create and share a practice lab","Lab Builder goals Guided No Hints export","Tutorial · works offline",
            """
            1. On a working topology, open Practice lab → Lab Builder. Enter a learner title and help-desk ticket.
            2. Add a goal, such as IPv4 reachability from one device to another. Click Check current lab. Add optional hints, one per line.
            3. Apply the draft, then introduce a fault that breaks a goal. Reopen Lab Builder and export with hints or without hints.
            Expected: the separate learner file contains the broken starter. Grade before and after the repair. Exporting without hints leaves all hint text out of the file.
            """),
        new("Troubleshoot DHCP relay across VLANs","DHCP giaddr relay helper scope lease VLAN","Tutorial · works offline",
            """
            1. On a topology with working inter-VLAN routing, open the server's DHCP tab. Add a scope for the client subnet with the correct gateway and DNS.
            2. Under the router interface or tagged subinterface facing that client VLAN, configure ip helper-address followed by the DHCP server’s IPv4 address.
            3. Check the server’s return route to the client subnet. At the client, run ipconfig /renew, then ipconfig /all.
            Expected: the trace identifies the relay address (giaddr) and the client receives the scope for its own VLAN. If it fails, check the helper, matching scope, and forward and return reachability.
            """),
        new("Save a lab and reopen it","save open topology saved file project","Tutorial · works offline",
            """
            1. Build a small topology or open an exercise. Click Save.
            2. On its first save, choose a distinctive filename and folder. EITS saves a lab as an .eits.json file.
            3. Use Open and choose that file. If you made later unsaved changes, save or discard them deliberately before opening another lab.
            4. Compare the devices, cables and settings with what you saved. Run the same ping or Grade check to verify the reopened configuration.
            Expected: saved topology and configuration return; this is an EITS project file, not a capture of live network traffic.
            """)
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
