# Architecture

```text
EITS.sln
├─ src/Eits.Core      net10.0 class library: all simulation logic, no WPF, no host networking or shell
├─ src/Eits.Desktop   net10.0-windows WPF app (EITS.exe): windows, inspector, canvas
├─ tests/Eits.Tests   net10.0 console acceptance runner
├─ installer/EITS.nsi per-user NSIS installer
└─ scripts/           packaging and Windows verification
```

## Eits.Core
| Area | Files |
| --- | --- |
| Lab model | `LabState.cs` (devices, links, ports, addressing, events, tickets), `Persistence.cs` (versioned JSON, schema 1, strict validation) |
| Networking | `NetworkEngine.cs` (L2/L3 forwarding, VLANs, routes, firewall rules, packet steps), `ArpCache.cs`, `AddressPlan.cs` |
| Device CLIs | `RouterConsole.cs`, `SwitchConsole.cs`, `StartupConfiguration.cs` |
| Windows roles | `WindowsServices.cs` (AD DS, DNS, DHCP, shares, policies), `DhcpSimulation.cs`, `DirectoryAdministration.cs`, `MappedDrives.cs`, `WorkstationFiles.cs` (local accounts and files) |
| Services | `WebSimulation.cs`, `WebImage.cs`, `MailSimulation.cs` |
| Console | `LabShell.cs` (fixed command parser, never invokes a host shell), `TerminalHistory.cs` |
| Labs | `Exercises.cs` (built-in labs, briefs, grading), `BranchOutage.cs`, `DnsOutage.cs`, `SalesDriveLab.cs`, `CustomLab.cs` (Lab Builder), `Ticketing.cs` |
| Help | `StudyCatalog.cs` (in-app Documentation and Tutorials text) |
| Updates | `UpdateVerification.cs` (signed manifest verification library, no UI) |

## Eits.Desktop
`App.xaml` (shared control styles; `--smoke` handling in `App.xaml.cs`), `Themes/Dark.xaml` and `Themes/Light.xaml` (the workspace brushes, swapped by `AppThemeHost`), `MainWindow` (toolbar, palette, canvas, workbench, inspector, Appearance menu), and one window per tool: `RouterWindow`, `SwitchWindow`, `FirewallWindow`, `ServerWindow` (+ `FileTools`), `PcWindow` (+ `Desktop`, `DriveTools`), `DirectoryWindow`, `GroupPolicyWindow`, `TicketWindow`, `LabBuilderWindow`, `AddressPlanWindow`, `StudyWindow`. The server desktop, PC desktop, and Add Roles wizard pin `Themes/Dark.xaml` so those simulated screens do not follow Appearance. Device icons are vector resources in `DeviceIcons.xaml`.

## Principles
- All behaviour lives in Core and is covered by `tests/Eits.Tests`; the desktop is a thin view.
- Offline only: no real packets, no host commands, no network calls except opening a bundled official reference URL on request.
- Grading is read-only and checks outcomes.
