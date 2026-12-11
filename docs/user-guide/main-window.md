# The main window

The main window has seven areas. Controls are listed by label; *Layout 0.1.0* gives the current position, which the redesign may change.

> **Screenshot placeholder (to be captured after the UI redesign):** main window, areas labelled.

## Toolbar (Layout 0.1.0: top)
| Control | What it does |
| --- | --- |
| **New** | Empty free-build lab. |
| **Open** / **Save** | Open or save an `.eits.json` lab file. See [Saving and lab files](saving-and-files.md). |
| **Labs → Sales onboarding**, **Labs → Routing**, **Labs → DNS/DHCP**, **Labs → Services**, **Labs → Mapped drive (Sales)**, **Labs → Branch outage** | Load a fresh copy of that practice lab. |
| **Tickets** | This lab's offline ticket queue. |
| **Grade** | Check the current lab's objectives. A result card opens in the middle of the window (**Passed** or **Not passed yet**). The full PASS and TODO lines stay in **Practice lab**. |

If the current lab has unsaved changes, anything that replaces it asks first. Save your work first, or choose **No** to stay in your lab. Closing the window asks the same.

**Help → Start Here**, and the **Start Here** button at the top of the DEVICES rail, reopen the First Steps lab through that same question. **Labs → First Steps** is the same command. **Help → User Guide** opens this guide inside EITS, offline; **Help → Documentation** and **Help → Tutorials** are unchanged. **Grade** stays at the top right, beside the canvas. **Address Plan** stays on the canvas toolbar, on the canvas right-click menu, and on the A key while the canvas has focus.

## Appearance
**Appearance → Light** and **Appearance → Dark** recolor the workspace. Dark is the default when this PC has no saved choice. The choice is stored in `%LOCALAPPDATA%\EITS\settings.json` and is not written into the lab file, so opening a lab on another PC does not change that PC's theme. From the keyboard, press Alt+A, then L for Light or D for Dark.

The topology canvas, device labels, cables, toolbar, workbench, inspector, menus, grade card, tour, tickets, Lab Builder, Address Plan, and the router, switch, firewall, directory, and Group Policy windows follow the choice. Text in Light is aimed at WCAG AA (4.5:1). Focus, hover, selection, and disabled controls keep a visible treatment in both themes.

These simulated Windows screens keep their own colors and do not follow Appearance yet: the server desktop, Start menu, taskbar, Server Manager, sign-in and access prompts, the Add Roles and Features Wizard, and the PC desktop, taskbar, and sign-in. If Windows high contrast is on, it overrides Appearance until you turn high contrast off. The saved Light or Dark choice is kept.

## Title line (Layout 0.1.0: top left)
Lab name, `v0.1.0` and `Unsaved` when there are unsaved changes.

## DEVICES rail (Layout 0.1.0: left)
The rail is labelled **DEVICES**. It has **Start Here**, then Router, Switch, Firewall, Windows Server, Computer and Printer. Click a device to add it to the visible canvas area, or drag it onto the canvas.

## Canvas toolbar (Layout 0.1.0: above the canvas)
- **Connect cable** (key **C** while the canvas has focus): turns on cable mode (the button becomes **Cancel cable**). Click two devices to cable them. The same command is under **Edit** and on the canvas right-click menu.
- **Delete selected:** removes the selected cable, or the selected device after confirmation (with its cables, DHCP leases, domain computer entry and mailboxes).

## Canvas (Layout 0.1.0: centre)
- Cards are devices, lines are cables. Solid = up. Dashed red = down. Faded card = powered off. The selected item has a coloured border or line.
- Click to select, drag to move, double-click to open the device's window (not printers).
- Above the canvas: the canvas toolbar (**Select**, **Connect cable**, **Delete**, **Address Plan**, **Trace**) and a caption with device and cable counts (or the cable-mode prompt). Zoom **−**/**+** (50–175%) is at the bottom right of the canvas. **Help → Documentation** and **Help → Tutorials** are in the **Help** menu.
- The canvas scrolls; it is much larger than the window.

## Workbench tabs (Layout 0.1.0: bottom)
| Tab | Contents |
| --- | --- |
| **Practice lab** | The lab brief (selectable, copyable), **Lab Builder**, **Start / replay DNS variant**, hint controls for custom labs, and grade results. |
| **Console** | Run [simulated commands](command-reference.md) on the selected device. **Help** lists commands, **Clear** clears output, ↑/↓ recall history. |
| **Packet trace** | Send a ping from the selected device to an IP or device name, then step through it with **‹ Prev** / **Next ›**. |
| **Event log** | Every change and test in this lab, newest first (up to 300 entries). |

## Inspector (Layout 0.1.0: right)
Shows the selection's name and status.
- **Configure:** device name, **Power on**, addressing (PCs, servers, printers), static routes (routers, firewalls), firewall rules, and a button to open the device window. For a selected cable: **Cable connected**, each end's **Port enabled**, VLANs (switch ends) or addresses (router/firewall ends), and **Apply cable & ports**.
- **Server / PC:** role tools for servers (promote, users, DNS, DHCP, web, mail, shares) and client tools for PCs and printers (renew lease, join, sign in, policy and share checks).

Details: [Topology](topology.md), [Windows Server](windows-server.md), [Windows PC](windows-pc.md).

## Status bar (Layout 0.1.0: bottom)
The result of the last action, and the reminder *SIMULATION ONLY • No connection to your host network*.
