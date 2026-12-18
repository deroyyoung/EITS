# Enterprise IT Simulator (EITS)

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

**Download:** [EITS 1.0.0 stable](https://github.com/deroyyoung/EITS/releases/tag/v1.0.0) or [EITS 1.1 preview.1](https://github.com/deroyyoung/EITS/releases/tag/v1.1.0-preview.1) for Windows x64. Download the installer and its `SHA256SUMS.txt` from the same release. Both installers are unsigned. For verification and upgrade guidance, see [Install](docs/install.md).

The full documentation index is [docs/README.md](docs/README.md).

## What you can practice

- **Networking:** Ethernet cabling, IPv4 and IPv6 addressing, default gateways, access VLANs and 802.1Q trunks, Rapid Spanning Tree, EtherChannel/LACP port-channels between switches, switch port security, DHCP snooping, router-on-a-stick, VRRP gateway redundancy, connected and static routes, single-area OSPF, static one-to-one NAT, router interface access lists, stateless first-match firewall rules, and step-by-step packet traces.
- **Windows Server 2022 (simulated):** promote a domain controller, manage users, groups and OUs, DNS A/AAAA records, IPv4 DHCP scopes, reservations and relay, file shares with Share and NTFS permissions, and OU-linked mapped-drive policies.
- **Windows clients (simulated):** sign-in, a command prompt with familiar commands (`ipconfig`, `ping`, `nslookup`, `gpresult`, `net use` and more), File Explorer, a lab-only web browser and email app.
- **Help desk skills:** guided labs with automatic grading, an offline ticket queue, and a Lab Builder for writing your own graded labs.

**In the 1.1 preview:** the simulation engine adds TCP/UDP listener probes, port-aware router ACLs and firewall rules, PAT overload, and optional stateful return traffic for a probe. The built-in **Transport & OSI** lab demonstrates TCP/UDP listener reachability, port filtering, and the OSI breakdown. Router and switch consoles gain contextual `?` help and a read-only running-vs-startup configuration diff. The preview also includes **Generate Practice Copy** and additional Light-theme accessibility fixes.

## What it does not do

EITS is not a replacement for Packet Tracer, Cisco IOS or a real Windows Server. There is no BGP, multi-area OSPF, per-VLAN spanning tree, dynamic NAT pools, long-lived firewall or PAT sessions, IPv6 DHCP/SLAAC, AD forests or replication, nested OUs, real SMB/NTFS files, real Group Policy enforcement or a full shell. See [docs/user-guide/limitations.md](docs/user-guide/limitations.md) for the complete list.

## Safety and privacy

- Use invented names and passwords only. Lab passwords are stored hashed in lab files, but lab files are not a secure vault.
- The console and the simulated desktops never run commands on your computer.
- Labs and simulated traffic are offline. Help reference links may open your real browser; the simulated browser and console do not.

## Project status

1.0.0 is the stable release; 1.1.0-preview.1 is a prerelease, not a feature-complete 1.1 release. The development tracker is [docs/PROGRESS.md](docs/PROGRESS.md). Contributors and coding agents should also read [CLAUDE.md](CLAUDE.md) and [docs/developer/contributing.md](docs/developer/contributing.md).
