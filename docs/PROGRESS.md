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


## Unreleased: DNS/DHCP troubleshooting lab
- [x] Same-switch client, DHCP/DNS server, and printer with separate lease, IP reachability, and DNS objectives.
- [x] Acceptance test exercises the console repair, partial credit, read-only grading, and save/reopen.
- [x] Windows startup smoke exercises the real toolbar and Console button handlers and checks rendered grades at every repair stage.
- [ ] Execute the expanded smoke on Windows; real mouse input and high-DPI interaction are separate.
