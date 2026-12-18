# Command reference

Command words are case-insensitive. Enter passwords and community strings exactly as configured. Quote names that contain spaces. No command ever runs on your real computer.

## Main-window Console (and server Console)
Runs on the device selected on the canvas (or the server whose desktop is open). Type `help` for this list.

### Client and diagnostic (CMD and PowerShell-style)
| Command | Does |
| --- | --- |
| `ipconfig` / `Get-NetIPConfiguration` | Short address summary |
| `ipconfig /all` | Physical address, IPv4/IPv6 address, mask, gateways, DNS |
| `ipconfig /renew` | Request a DHCP lease (shows relay trace when relayed) |
| `ping <IP|device>` / `Test-Connection <…>` | Simulated ICMP test with the forward and return path |
| `tracert [-d] [-h maximum_hops] <IP|device>` | Per-hop simulated traceroute: time exceeded from each router, unreachable reports and timeouts ([details](troubleshooting-tools.md#tracert)) |
| `getmac` | Simulated adapter MAC addresses |
| `snmpget -v2c -c <community> <router> <oid>` / `snmpwalk -v2c -c <community> <router> [oid]` | Read-only SNMP query to a lab router (see [Routers](routers.md#snmp-read-only)) |
| `arp -a` | Learned IPv4 neighbours |
| `nslookup <name> [server]` / `Resolve-DnsName <name> [-Server <address>]` | Query the device's configured DNS server, or the named one. [Reading the result](troubleshooting-tools.md#reading-nslookup) |
| `whoami` | Signed-in user |
| `gpresult /r` (or `gpresult`) | Policies applied to the signed-in user/computer |
| `net use \\SERVER\SHARE [read|write]` | Simulated share access check |
| `join <domain> [ou]` / `Add-Computer -DomainName <name>` | Join a domain |
| `signin <user> <password>` / `signout` | Domain sign-in (password hidden in the transcript) |
| `Get-ADUser`, `Get-ADGroup`, `Get-ADComputer`, `Get-ADOrganizationalUnit`, `Get-GPO`, `Get-SmbShare`, `Get-DnsServerResourceRecord`, `Get-DhcpServerv4Scope`, `Get-WinEvent` | Read-only listings |
| `pwd`, `ls [path]`, `cd <path>`, `mkdir <path>`, `touch <file>`, `cp <from> <to>`, `cat <file>` | Simulated files |
| `roles` | Server role summary |
| `subnet <ip/prefix>` / `subnet <IPv4> <mask>` | Subnet calculator (no device needed) |
| `help` or `?` | Command list |

### Server administration (select a server)
| Command | Does |
| --- | --- |
| `domain new <domain>` | Promote to a domain controller for a new domain |
| `ou add <ou>` | Create an OU |
| `user add <user> <ou> <lab-password>` | Create a user (6–128 character invented password) |
| `group add <group>` / `group member <group> <user>` | Create a group / add a member |
| `dns enable` / `dns add <name> <ip>` | Enable DNS / add an A or AAAA record |
| `dhcp scope <first> <last> <prefix|mask> <gateway|-> <dns|->` | Create or replace the scope for that subnet (`-` = none) |
| `dhcp reserve <IPv4> <client>` | Reserve a pool address for a device |
| `dhcp remove <first IPv4>` / `get-dhcpserverv4scope` | Remove / list scopes |
| `gpo link <name> <ou> <key> <value>` | Create and link a key/value policy |
| `syslog` | Router Syslog messages this server collected, newest first |
| `share add <name>` | Create a share |
| `acl <share> <share|ntfs> <user|group|Everyone> <read|write> <allow|deny>` | Set a permission |

### Transport and OSI (1.1 preview)

- `netstat -ano` lists simulated TCP and UDP listeners on the selected device.
- `tnc <IP-or-device> -port <1-65535>` probes an active TCP listener; add `-udp` for a UDP probe. Use the result to distinguish a reply, a reachable host with no listener, and a path that times out.
- `osi <IP-or-device> tcp <port>` (or `udp <port>`) shows the transport probe by OSI layer. Without a transport argument, `osi <IP-or-device>` uses ICMP and skips Layers 4–7. Layers 5 and 6 are not independently modeled. Listener reachability is not a real application transaction: use `nslookup` to test a lab DNS record or the simulated browser to request a lab page.

## PC Terminal
Same client commands, plus `hostname`, `dnsclient <address|->` (local administrator or Domain Admins, not Dns Admins) and `cls` / `clear`. See [Windows PC](windows-pc.md#terminal).

## Router CLI and switch CLI
See [Routers](routers.md#cli-tab) and [Switches and VLANs](switches-and-vlans.md#cli-tab). Type `?` for the commands in the current mode. The 1.1 preview also supports contextual help such as `show ?` or `sh?`, and privileged `show archive config differences` for a read-only comparison.

## Real-world equivalents
The CMD commands (`ipconfig`, `ping`, `tracert`, `nslookup`, `arp`, `getmac`, `whoami`, `gpresult`, `net use`) and the `Get-…` cmdlets exist on real Windows with many more options. The *simulator* commands (`domain new`, `dhcp scope`, `acl`, `gpo link`, `dnsclient`, `signin`, `join`, `roles`, `subnet`) are EITS shortcuts with no direct Windows equivalent; the matching real steps are listed in each tutorial.
