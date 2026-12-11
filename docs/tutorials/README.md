# Tutorials

Each tutorial is a numbered walkthrough with the expected result after every step. Start with Tutorial 11 (five minutes) if you have never used EITS, then Tutorial 00 for a tour of the whole screen.

| # | Tutorial | How to open | You practise | Grade |
| --- | --- | --- | --- | --- |
| 11 | [First Steps: add a PC and ping it](11-first-steps-lab.md) | **Help → Start Here** (also the DEVICES rail and **Labs → First Steps**) | Add, cable, configure, ping, Grade. **Start here (5 minutes).** | 4 objectives |
| 00 | [Getting started](00-getting-started.md) | **Labs → Routing** | The whole screen, cables, gateways, Console, PC/router/server windows | 3 objectives |
| 01 | [Routing lab: repair the branch link](01-routing-lab.md) | **Labs → Routing** | Cables, IPv4/IPv6 gateways, router CLI | 3 |
| 02 | [DNS/DHCP lab: restore addressing and DNS](02-dns-dhcp-lab.md) | **Labs → DNS/DHCP** | DHCP scopes and leases, DNS lookups | 3 |
| 03 | [Drive lab: give Sales an S: drive](03-drive-lab.md) | **Labs → Mapped drive (Sales)** | File shares, Share and NTFS permissions, mapped-drive policy, domain sign-in | 5 |
| 04 | [Sales onboarding: build a small domain](04-sales-onboarding-lab.md) | **Labs → Sales onboarding** | Promote a DC, OUs, users, groups, DHCP, join, Group Policy, shares | 6 |
| 05 | [Services lab: bring a help desk online](05-services-lab.md) | **Labs → Services** | Stateless firewall rules for DNS, HTTP, SMTP, POP3; browser and email | 6 |
| 06 | [DNS outage (two variants)](06-dns-outage-lab.md) | **Practice lab → Start / replay DNS variant** | Separating client DNS settings from firewall policy | 4 |
| 07 | [Branch outage incident](07-branch-outage-lab.md) | **Labs → Branch outage** | Trunks, DHCP options, DNS, routing; incident handoff | 6 |
| 08 | [Free-build tutorials](08-free-build.md) | **New** | Two PCs, VLANs, router-on-a-stick, DHCP relay | none |
| 09 | [Lab Builder: write your own graded lab](09-lab-builder.md) | **Practice lab → Lab Builder** | Goals, hints, export | your goals |
| 10 | [Help desk tickets](10-tickets.md) | **Tickets** | Ticket lifecycle and notes | none |
| 12 | [Small-office routing: failed link, OSPF recovery, static NAT](12-small-office-routing-lab.md) | **New** (you build it), or **Open** the [starter lab](../labs/small-office-routing-starter.eits.json) | OSPF triangle, diagnosing a failed link, verifying recovery, static NAT proved with `tracert` | grading checklist (20 points); the starter lab grades 2 goals |

Every tutorial ends with **How this works on real Windows**, which lists the real Windows Server 2022 or Windows 11 steps that the simulated step stands for. EITS simplifies these; the real steps are there so the practice transfers.

The same walkthroughs — every required step and the expected result — are also in the installed app under **Help → Tutorials**, so you do not need this repository to follow them. In the app, **First steps: add a PC and ping it** is first; the Routing walkthrough is titled **Routing lab: repair the branch link** (this folder's Tutorial 00 is the longer version of that). This folder adds layout notes, a glossary and the mapping to real Windows. When a lab or step changes, update the matching **Help → Tutorials** topic in `src/Eits.Core/StudyCatalog.cs` in the same change.
