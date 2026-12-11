# Enterprise IT Simulator (EITS) 0.1.0

EITS is an offline practice lab for Windows. You build a small company network on a canvas, configure simulated routers, switches, firewalls, Windows Server 2022 machines and Windows PCs, and then fix guided incidents that are graded automatically.

Everything is simulated. EITS does not run real Cisco or Windows software, does not change your computer's settings, does not send real network traffic, and does not need Hyper-V or a virtual machine.

## New here? Start with these

| If you want to... | Read |
| --- | --- |
| Install EITS and open it for the first time | [docs/install.md](docs/install.md) |
| Finish the five-minute First Steps lab (no experience needed) | [docs/tutorials/11-first-steps-lab.md](docs/tutorials/11-first-steps-lab.md) |
| Learn the rest of the screen and the Routing lab, step by step | [docs/tutorials/00-getting-started.md](docs/tutorials/00-getting-started.md) |
| Look up what a button, window or command does | **Help → User Guide** in EITS, or [docs/user-guide/](docs/user-guide/README.md) |
| Work through every practice lab | [docs/tutorials/](docs/tutorials/README.md) |
| Build, test or package EITS from source | [docs/developer/building.md](docs/developer/building.md) |

Download the installer and its `SHA256SUMS.txt` from the same trusted **Windows installer smoke** GitHub Actions run; see [docs/install.md](docs/install.md).

The full documentation index is [docs/README.md](docs/README.md).

## What you can practice

- **Networking:** Ethernet cabling, IPv4 and IPv6 addressing, default gateways, access VLANs and 802.1Q trunks, Rapid Spanning Tree, EtherChannel/LACP port-channels between switches, switch port security, DHCP snooping, router-on-a-stick, VRRP gateway redundancy, connected and static routes, single-area OSPF, static one-to-one NAT, router interface access lists, stateless first-match firewall rules, and step-by-step packet traces.
- **Windows Server 2022 (simulated):** promote a domain controller, manage users, groups and OUs, DNS A/AAAA records, IPv4 DHCP scopes, reservations and relay, file shares with Share and NTFS permissions, and OU-linked mapped-drive policies.
- **Windows clients (simulated):** sign-in, a command prompt with familiar commands (`ipconfig`, `ping`, `nslookup`, `gpresult`, `net use` and more), File Explorer, a lab-only web browser and email app.
- **Help desk skills:** seven guided labs with automatic grading, an offline ticket queue, and a Lab Builder for writing your own graded labs.

## What it does not do

EITS is not a replacement for Packet Tracer, Cisco IOS or a real Windows Server. There is no BGP, multi-area or other dynamic routing beyond single-area OSPF, per-VLAN spanning tree, dynamic NAT or PAT, stateful firewall, IPv6 DHCP/SLAAC, AD forests or replication, nested OUs, real SMB/NTFS files, real Group Policy enforcement or a full shell. See [docs/user-guide/limitations.md](docs/user-guide/limitations.md) for the complete list.

## Safety and privacy

- Use invented names and passwords only. Lab passwords are stored hashed in lab files, but lab files are not a secure vault.
- The console and the simulated desktops never run commands on your computer.
- The only time EITS opens anything outside the app is when you click an official reference link in **Help → Documentation**, which opens a fixed HTTPS address in your browser.

## Project status

Version 0.1.0 is an MVP. The development tracker is [docs/PROGRESS.md](docs/PROGRESS.md). Contributors and coding agents should also read [CLAUDE.md](CLAUDE.md) and [docs/developer/contributing.md](docs/developer/contributing.md).
