# EITS documentation

Start at the top and work down. Each page says what it covers in its first lines.

## 1. Get going
- [Install, first launch and uninstall](install.md)
- [If an upgrade fails](upgrade-recovery.md)
- [Tutorial 11: First Steps (5 minutes, no experience needed)](tutorials/11-first-steps-lab.md)
- [Tutorial 00: Getting started (the whole screen, no experience needed)](tutorials/00-getting-started.md)

## 2. User guide (reference)
Also bundled in EITS under **Help → User Guide**, readable offline.

- [The main window](user-guide/main-window.md): every area of the screen and what it is for
- [Topology: devices and cables](user-guide/topology.md)
- [Routers](user-guide/routers.md): interfaces, static routes, router-on-a-stick, DHCP relay, startup config
- [Switches and VLANs](user-guide/switches-and-vlans.md)
- [Firewalls](user-guide/firewalls.md)
- [Simulated Windows Server 2022](user-guide/windows-server.md): Server Manager, AD DS, DNS, DHCP, file shares, Group Policy
- [Simulated Windows PC](user-guide/windows-pc.md): sign-in, Terminal, File Explorer, Browser, Email, Control Panel
- [Network services: web and email](user-guide/network-services.md)
- [Troubleshooting tools](user-guide/troubleshooting-tools.md): Console, Packet trace, Address Plan, Event log
- [Labs, grading, tickets and Lab Builder](user-guide/labs-and-grading.md)
- [Command reference](user-guide/command-reference.md)
- [Saving and lab files](user-guide/saving-and-files.md)
- [Limitations: what EITS does not simulate](user-guide/limitations.md)
- [Glossary](user-guide/glossary.md)

## 3. Tutorials (step by step)
See the [tutorial index](tutorials/README.md). Every guided lab has a walkthrough with expected results and a "how this works on real Windows" section.

## Instructors
- [Classroom lab catalog](instructor/lab-catalog.md): every shipped lab with its grade at start, time, prerequisites, handouts and answer key. Not for learners.
- [Tutorial 12 instructor answer key](instructor/12-small-office-routing-answer-key.md): marking guide, grading limits, and reset instructions.

## 4. Developers
- [Building, testing and packaging](developer/building.md)
- [Architecture](developer/architecture.md)
- [Contributing and branch rules](developer/contributing.md)
- [Update verification foundation](developer/update-verification.md)
- [Design: DNS-result Lab Builder goal](developer/dns-result-goal.md)
- [Release version audit](developer/release-version-audit.md)
- [.NET 10 migration rehearsal](developer/net10-migration-rehearsal.md)
- [Capstone grading-gap inventory](developer/capstone-grading-gaps.md)
- [Lab file compatibility matrix](developer/lab-compatibility.md)
- [VLSM planner design](developer/vlsm-planner.md)
- [Release notes conventions](developer/release-notes.md)
- [Installer upgrade acceptance checklist](qa/installer-upgrade-acceptance.md)
- [Clean-profile QA fixtures](qa/clean-profile-fixtures.md)
- [Development tracker](PROGRESS.md)

## About these docs
- They describe EITS 0.1.0 as of commit `c6a12cd`. Steps were checked against the source code and, where possible, by running the same actions through `Eits.Core`.
- **The UI is being redesigned.** These pages name controls by their label (for example **Grade** or **Connect cable**), not by where they sit on screen. If a control has moved, look for the same label. Pages that describe a position say so and will be updated with the redesign.
- Screenshots are not embedded yet (the UI is being redesigned), so there are no broken image links. Pages use a text placeholder: *Screenshot placeholder (to be captured after the UI redesign): …*. The list of images to capture later is in [images/README.md](images/README.md).
