# Glossary

| Term | Meaning | In EITS |
| --- | --- | --- |
| 802.1Q | The standard for tagging Ethernet frames with a VLAN number | Trunk ports and router subinterfaces |
| A / AAAA record | DNS records mapping a name to an IPv4 / IPv6 address | Server DNS tab, `dns add` |
| Access port | Switch port in one untagged VLAN | Switch Ports tab |
| ACL | Access control list: who may do what | Share and NTFS lists; firewall rules |
| AD DS | Active Directory Domain Services: users, groups and computers in a domain | Promote server, Active Directory window |
| ARP | Finds the MAC address for a local IPv4 address | `arp -a`, trace lines starting `ARP` |
| CIDR / prefix | Writing a subnet as address/bits, e.g. `10.77.10.0/24` | Address fields, firewall rules |
| Default gateway | The router used for destinations outside the local subnet | Address field "IPv4 gateway" |
| DHCP | Hands out IP settings automatically | Server DHCP tab, `ipconfig /renew` |
| DHCP relay / helper / giaddr | A router forwarding DHCP to a server in another subnet; giaddr is the relay address that selects the scope | `ip helper-address` |
| DNS | Resolves names to addresses | Server DNS tab, `nslookup` |
| Domain controller (DC) | Server running AD DS | Promoted server |
| Firewall | Device that allows or blocks traffic by rule | First match, default deny, stateless |
| GPO / Group Policy | Settings applied to users or computers in an OU | `gpo link`, Drive Policy, Group Policy Management |
| IPv4 / IPv6 | Internet Protocol versions 4 and 6 | Both supported for addressing and routing |
| Lease | An address handed to one client by DHCP | Shown by `ipconfig /renew` |
| MAC address | Hardware address of a network adapter | `getmac`, `ipconfig /all` |
| Mapped drive | A drive letter pointing at a network share | PC File Explorer → Mapped network drives |
| Neighbor Discovery | IPv6's replacement for ARP | Trace lines |
| NTFS permissions | File-system permissions on the server's folder | File Shares → Set NTFS permission |
| OU | Organizational unit: container for users/computers | Active Directory window |
| Ping / ICMP | Reachability test | Console, Packet trace, Terminal |
| Router | Forwards traffic between subnets | Router workspace |
| Router-on-a-stick | One router link carrying several VLANs via subinterfaces | `interface Gi0/0.10` |
| Scope | A DHCP address pool plus options (gateway, DNS) | DHCP tab |
| Share permissions | Network-level permissions on a share | File Shares → Set Share permission |
| Stateless | Each packet is judged alone; replies need their own rule | EITS firewalls |
| Static route | A manually configured route | `ip route`, inspector STATIC ROUTES |
| Subnet mask | Dotted form of a prefix, e.g. `255.255.255.0` = `/24` | Accepted wherever a prefix is |
| Switch | Connects devices in the same network/VLAN | Switch workspace |
| Trunk | Switch link carrying several tagged VLANs | Trunk VLAN list |
| VLAN | Virtual LAN: separate network sharing switch hardware | Access VLAN / trunk VLANs |
