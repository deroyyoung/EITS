# Tutorial 00: Getting started

**Who this is for:** anyone opening EITS for the first time. You do not need to know anything about networking or Windows Server.
**Time:** about 30–40 minutes.
**What you will do:** learn every part of the screen, open a practice lab, read its objectives, find the problems, fix them, look inside a simulated PC, router and server, and get a full grade.

The required steps and expected results are also in the installed app under **Help → Tutorials → Routing lab: repair the branch link**. Use that window if you do not have this repository. This page adds a glossary, layout notes and a mapping to real Windows. If you have not done First Steps yet, start with **Help → Tutorials → First steps: add a PC and ping it** or [Tutorial 11](11-first-steps-lab.md).

> **About the redesign.** The EITS interface is being redesigned. This tutorial names every control by its label (for example **Grade** or **Connect cable**). If a control has moved in your version, look for the same label. Notes marked *Layout 0.1.0* describe where things sit in the current release.

---

## Part 1: Three ideas before you start

1. **A lab is a pretend office network.** It is a set of devices (PCs, servers, switches, routers, firewalls, printers) joined by cables, drawn on a canvas. Nothing in it is real, so you cannot break your own computer.
2. **Practice labs have objectives and a grader.** Each practice lab starts broken on purpose. Instructions tell you what is wrong from the user's point of view. When you click **Grade**, EITS checks the lab and shows each objective as `PASS` or `TODO`. Grading never changes your lab, so you can grade as often as you like.
3. **You fix things in two ways.** You can fill in forms (the *inspector* on the right and the device windows), or type commands (the *Console* and the terminals inside the simulated devices). Both change the same settings.

---

## Part 2: Find your way around the screen

Open EITS from **Start → Enterprise IT Simulator**. The first time you run EITS, a small lab called **First Steps** is already loaded (see [Tutorial 11](11-first-steps-lab.md) if you want a five-minute warm-up first). Later launches open a blank lab. **Help → Start Here**, or **Start Here** on the Devices rail, reopens it and asks first if the current lab is unsaved. You will switch to the Routing lab in Part 3; first, learn the areas.

> **Screenshot placeholder (to be captured after the UI redesign):** whole main window with areas A–G labelled.

| Area | What it is | Layout 0.1.0 position |
| --- | --- | --- |
| **A. Menu bar** | **File**, **Edit**, **Labs**, **Appearance**, **View** and **Help**. **Help → Start Here** opens the First Steps lab (also the **Start Here** button on the Devices rail, and **Labs → First Steps**). Other practice labs, including **Sales onboarding**, are under **Labs**. **Tickets** and **Grade** stay at the top right. **Address Plan** is on the canvas toolbar. | Across the top |
| **B. DEVICES rail** | Labelled **DEVICES**. **Start Here**, then one button per device type (Router, Switch, Firewall, Windows Server, Computer, Printer). Click a device to add it, or drag it onto the canvas. | Left column |
| **C. Canvas (topology)** | The network drawing. Each card is a device; each line is a cable. The toolbar above it has **Select**, **Connect cable** (key **C** while the canvas has focus), **Delete**, **Address Plan** and **Trace**. Zoom (− / +) sits at the bottom right. The caption shows how many devices and cables the lab has. | Centre |
| **D. Workbench tabs** | **Practice lab** (the lab instructions and grade results), **Console** (type commands on the selected device), **Packet trace** (send a test ping and replay its path), **Event log** (everything that happened). | Bottom |
| **E. Inspector** | Settings for whatever you selected. **Configure** has the device or cable settings; **Server / PC** has role and client tools. | Right column |
| **F. Status bar** | The last thing that happened, for example `Device settings saved.` The right side reminds you that this is a simulation only. | Very bottom |
| **G. Title line** | The lab name, the version and `Unsaved` when you have changes that are not saved. | Top left, under the EITS logo |

**How to read the canvas**

- A **solid** line is a working cable. A **dashed red** line is a cable that is down (disconnected, a port is disabled, or a device is powered off).
- Each device card shows its type (for example `WORKSTATION` or `SERVER 2022`), its name (for example `PC01`) and its IP address, or a hint such as `No IP address`, `Layer 2` or `Routed ports`.
- A faded card is a device that is powered off.
- Hover over a card or a cable to see a tooltip. Device tooltips end with `Double-click to open` when the device has its own window.

---

## Part 3: Open the Routing lab

The Routing lab is the next lab after First Steps: it is small, and it teaches cables, IP gateways and testing.

1. Choose **Labs → Routing**.
   - If EITS asks about unsaved changes, save your work first, or choose **No** to stay in your lab.
   - **Expected:** the canvas shows five devices: **PC01**, **SW01**, **RTR01**, **SW02** and **SRV01**. The status bar says `Opened Branch routing.` The cable between **RTR01** and **SW02** is dashed red.

> **Screenshot placeholder (to be captured after the UI redesign):** Routing lab just opened, dashed red cable visible.

2. Click the **Practice lab** tab (it is selected automatically when a lab opens).
   - **Expected:** you see the instructions, starting with `ROUTING 01  //  Repair the branch link`.

---

## Part 4: Read the objectives and grade first

The instructions are the "ticket" from your imaginary manager:

```text
ROUTING 01  //  Repair the branch link
PC01 is Staff (10.77.10.10 /24; 2001:db8:10::10 /64).
SRV01 is Servers (10.77.20.10 /24; 2001:db8:20::10 /64).
RTR01 has one interface in each subnet, using .1 and ::1.
1. Restore the disabled cable between RTR01 and SW02.
2. Set PC01's IPv4 gateway to 10.77.10.1 and its IPv6 gateway to 2001:db8:10::1.
3. Set SRV01's IPv4 gateway to 10.77.20.1 and its IPv6 gateway to 2001:db8:20::1.
4. From PC01, ping 10.77.20.10 and 2001:db8:20::10. Read the packet path, then grade.
```

In plain words: a PC in one network (the *Staff* subnet) must reach a server in another network (the *Servers* subnet). A router sits between them. One cable is unplugged, and neither machine knows to send far-away traffic to the router.

3. Click **Grade**.
   - **Expected:** under the instructions you see:
     ```text
     0 / 3 objectives met
     TODO  Router-to-server-switch cable enabled
     TODO  PC01 reaches SRV01 over IPv4
     TODO  PC01 reaches SRV01 over IPv6
     ```
   Grading first is a good habit: it shows exactly what will be checked.

---

## Part 5: Look before you change anything

Real IT work starts with evidence. Collect some now.

4. Click the **PC01** card on the canvas.
   - **Expected:** the card gets a coloured border. The inspector title changes to **PC01** with `WORKSTATION • Online`. The **Configure** tab shows **Device name**, **Power on** and the address fields.
5. Look at the address fields. **IPv4 address** is `10.77.10.10`, **IPv4 prefix or mask** is `24`, and **IPv4 gateway (optional)** is empty. That empty gateway is problem number 2.
6. Click the **Console** tab at the bottom. Click in the command box, type `ipconfig /all` and press **Enter** (or click **Run**).
   - **Expected:** output like this (the physical address will differ):
     ```text
     IP Configuration (simulated)

     Ethernet:
        Physical Address........ : B6-7E-DE-29-69-F3
        IPv4 Address............ : 10.77.10.10
        Subnet Mask............. : 255.255.255.0
        IPv4 Default Gateway.... : (not set)
        IPv6 Address............ : 2001:db8:10::10/64
        IPv6 Default Gateway.... : (not set)
        DNS Server.............. : (not set)
     ```
7. Type `ping 10.77.20.10` and press **Enter**.
   - **Expected:** `FAIL  PC01 has no usable IPv4 address or route.` The PC does not know where to send traffic for another subnet.
8. Type `help` and press **Enter** to see every command the Console understands. Commands run on whichever device is selected; if nothing is selected you get `Select a topology device.`

> **Screenshot placeholder (to be captured after the UI redesign):** Console tab with ipconfig /all and failed ping.

---

## Part 6: Fix 1 — reconnect the cable

9. Click the **dashed red line** between **RTR01** and **SW02**. Aim for the line itself; the clickable area is a little wider than the line.
   - **Expected:** the line turns the accent colour. The inspector title says **Ethernet cable** and `RTR01 ↔ SW02`. You see a **Cable connected** checkbox (unticked), a **RTR01 PORT** section and a **SW02 PORT** section.
10. Tick **Cable connected**. Leave the port settings as they are.
11. Click **Apply cable & ports**.
    - **Expected:** the line becomes solid. The status bar says `Cable settings saved.`
12. Click **Grade**.
    - **Expected:** `1 / 3 objectives met`, with `PASS  Router-to-server-switch cable enabled`.

> **Tip:** if clicking a device starts drawing a cable instead of selecting it, **Connect cable** mode is on. Click **Cancel cable** (the same button) to turn it off.

---

## Part 7: Fix 2 — give PC01 a default gateway

A *default gateway* is the router a device sends traffic to when the destination is not on its own subnet.

13. Click **PC01**. In the inspector **Configure** tab, set:
    - **IPv4 gateway (optional):** `10.77.10.1`
    - **IPv6 gateway (optional):** `2001:db8:10::1`
14. Click **Apply device configuration**.
    - **Expected:** status bar shows `Device settings saved.`
15. In the **Console** (PC01 still selected), run `ping 10.77.20.10` again.
    - **Expected:** it still fails, but differently:
      ```text
      FAIL  Reply failed: SRV01 has no route to 10.77.10.10.
      PC01  10.77.10.10 → 10.77.20.10  Icmp
      ARP 10.77.10.1: SW01 [VLAN 10] → RTR01
      ARP 10.77.20.10: SW02 [VLAN 20] → SRV01
      Reply
      ```
    Read it line by line: the ping reached SRV01, but SRV01 could not send the reply back, because the server has no gateway either. This is why you must always check **both directions**.

---

## Part 8: Fix 3 — give SRV01 a default gateway

16. Click **SRV01**. In **Configure**, set **IPv4 gateway (optional)** to `10.77.20.1` and **IPv6 gateway (optional)** to `2001:db8:20::1`. Click **Apply device configuration**.
17. Click **PC01** again and, in the **Console**, run `ping 10.77.20.10`.
    - **Expected:** `PASS  SRV01 replied from 10.77.20.10.` followed by the forward and reply steps.
18. Run `ping 2001:db8:20::10`.
    - **Expected:** `PASS  SRV01 replied from 2001:db8:20::10.` IPv6 uses *Neighbor Discovery* lines where IPv4 used *ARP*.

---

## Part 9: Watch the packet move

19. With **PC01** selected, click the **Packet trace** tab.
20. In the box after **From selected device →**, type `10.77.20.10` (you can also type a device name such as `SRV01`). Click **Send ping**.
    - **Expected:** the result appears below, and the replay line shows step `1/…`.
21. Click **Next ›** repeatedly. Each step highlights the device and cable involved on the canvas. Click **‹ Prev** to go back.
    - If you change the lab, the replay says `Lab changed. Send a new ping to replay its current path.` Send a new ping.

> **Screenshot placeholder (to be captured after the UI redesign):** Packet trace with a highlighted step on the canvas.

---

## Part 10: Open the simulated PC

Most devices have their own window. Double-click a device card to open it (or select it and use the button at the bottom of its **Configure** tab, for example **Open PC desktop**).

22. Make sure **Connect cable** mode is off. Double-click **PC01**.
    - **Expected:** a window titled **PC desktop** opens on a **Sign in** screen with user tiles.
23. Choose the **Student** tile. Enter password `Practice123!` (the hint above the tiles shows it). Click **Sign in**.
    - **Expected:** the simulated Windows desktop with a Start button and a taskbar.
24. Open **Start → Terminal** (or click the Terminal icon on the taskbar).
25. Run `hostname`, then `ipconfig /all`, then `ping 2001:db8:20::10`.
    - **Expected:** `PC01`, the same settings you configured (now with gateways), and a `PASS` reply.
26. Try `tracert SRV01` and `arp -a`. `arp -a` lists the router (`10.77.10.1`) as a learned neighbour, because PC01 sent traffic through it.
27. Type `cls` to clear the screen. Use **↑** and **↓** to recall earlier commands.
28. Close the PC window. If you reopen PC01 while this lab is still loaded, your terminal history is still there.

> **Screenshot placeholder (to be captured after the UI redesign):** simulated PC desktop with Terminal open.

> **Real Windows:** the same commands exist on a real Windows 10/11 PC. Open **Start**, type `cmd` or `Terminal`, and run `ipconfig /all`, `ping`, `tracert` and `arp -a`. Real output has more fields (lease times, adapter descriptions) that EITS does not simulate.

---

## Part 11: Open the router

29. Double-click **RTR01**.
    - **Expected:** a **Router workspace** window with tabs **Interfaces**, **CLI** and **Routing table**.
30. On **Interfaces**, notice `Gi0/0` (towards SW01) and `Gi0/1` (towards SW02). Port names are given to the router's cables in the order they were added.
31. Click the **CLI** tab and type:
    ```text
    show ip interface brief
    enable
    show ip route
    ```
    - **Expected:** both interfaces are `up/up`, and the route table lists two connected (`C`) routes, `10.77.10.0/24 via Gi0/0` and `10.77.20.0/24 via Gi0/1`. Before you fixed the cable, `Gi0/1` showed `down/down`.
32. Type `?` at any prompt to see what you can type next. Close the window.

---

## Part 12: Open the server

33. Double-click **SRV01**. The window opens locked: click **Send Ctrl+Alt+Del** → **Administrator**, type `Practice123!` and click **Sign in**.
    - **Expected:** a **Server desktop** window, and a simulated **User Account Control** prompt offering **Server Manager**. Choose **Yes**. (**No** leaves the desktop; **Start → Server Manager** or the taskbar button asks again.) The dashboard opens with **Active Directory**, **DNS Server**, **DHCP Server** and **File and Storage Services** tiles.
34. Look around **Dashboard**, **DNS**, **DHCP**, **File Shares** and **Events**. In this lab SRV01 has no roles yet; later labs use them. Close the window without changing anything.

> **Screenshot placeholder (to be captured after the UI redesign):** simulated Server Manager dashboard.

---

## Part 13: Get your grade

35. Click **Grade**.
    - **Expected:**
      ```text
      3 / 3 objectives met
      PASS  Router-to-server-switch cable enabled
      PASS  PC01 reaches SRV01 over IPv4
      PASS  PC01 reaches SRV01 over IPv6
      ```
Congratulations, you have finished your first lab.

---

## Part 14: Save your work

36. Click **Save**. The first time, choose a folder and name (the default folder is Documents). EITS saves an `.eits.json` lab file.
    - **Expected:** status bar shows `Saved <file name>.` and `Unsaved` disappears from the title line.
37. To come back later, click **Open** and choose the file. Sign-in sessions on simulated PCs are not saved; sign in again after reopening.

---

## When you are stuck

Work down this list.

1. **Read the instructions again.** They are in the **Practice lab** tab. You can select and copy the text.
2. **Grade.** The `TODO` lines tell you which objective is still failing.
3. **Check the selection.** Console commands and inspector forms act on the selected device. The inspector title shows what is selected.
4. **Is Connect cable on?** If clicking a device starts a cable, click **Cancel cable**.
5. **Look for dashed red cables and faded cards.** Something is disconnected, disabled or powered off. A device's **Power on** box is in **Configure**.
6. **Test step by step.** Ping the nearest thing first (the gateway), then further away. Read the `FAIL` message: it names the device where the packet stopped.
7. **Check both directions.** Replies need a route back. Firewall rules in EITS are stateless, so both directions need a rule.
8. **Open the Event log tab** to see every change and test, newest first.
9. **Use Help.** The same Routing lab steps are in **Help → Tutorials → Routing lab: repair the branch link** in the installed app (you do not need this repository). First Steps has its own topic, **First steps: add a PC and ping it**. **Help → Documentation** explains concepts like subnets, DNS and DHCP. Typing `help` in any console lists its commands; `?` works in router and switch CLIs.
10. **Start again.** If you want a fresh copy of the lab, save your work first, or choose **No** to stay in your lab, then choose the lab again from the **Labs** menu.

---

## What to do next

Suggested order:
0. [Tutorial 11: First Steps](11-first-steps-lab.md) — if you skipped it, it takes five minutes.
1. [Tutorial 01: Routing lab](01-routing-lab.md) — you just did it; read the "real Windows" notes.
2. [Tutorial 02: DNS/DHCP lab](02-dns-dhcp-lab.md) — addresses from DHCP and names from DNS.
3. [Tutorial 03: Drive lab](03-drive-lab.md) — file shares, permissions and a mapped drive.
4. [Tutorial 04: Sales onboarding](04-sales-onboarding-lab.md) — build a domain from scratch.
5. [Tutorial 05: Services lab](05-services-lab.md) — firewall rules for DNS, web and email.
6. [Tutorial 06: DNS outage](06-dns-outage-lab.md) and [Tutorial 07: Branch outage](07-branch-outage-lab.md) — realistic incidents.
7. [Free-build tutorials](08-free-build.md) and [Tutorial 09: Lab Builder](09-lab-builder.md).

---

## Mini glossary

| Term | Meaning |
| --- | --- |
| **IP address** | A device's address on the network, for example `10.77.10.10`. IPv4 uses four numbers; IPv6 looks like `2001:db8:10::10`. |
| **Subnet / prefix** | A group of addresses that can talk directly. `/24` (mask `255.255.255.0`) means the first three numbers must match, so `10.77.10.10` and `10.77.10.1` are in the same subnet. |
| **Default gateway** | The router a device uses to reach other subnets. |
| **Switch** | Connects devices in the same network. |
| **Router** | Connects different subnets and forwards traffic between them. |
| **VLAN** | A virtual network inside a switch. Ports in different VLANs cannot talk without a router. |
| **Trunk** | A switch link that carries several VLANs, each tagged with its VLAN number (802.1Q). |
| **Firewall** | Allows or blocks traffic using rules. In EITS the first matching rule wins and anything unmatched is blocked. |
| **DHCP** | A service that hands out IP settings (address, gateway, DNS server) automatically. A *scope* is the pool it hands out from; a *lease* is one address given to one device. |
| **DNS** | Turns names like `print.corp.test` into IP addresses. |
| **Domain / AD DS** | Active Directory Domain Services: a central list of users, groups and computers. A *domain controller* runs it. |
| **OU** | Organizational unit: a folder inside the domain for users or computers, used to target policies. |
| **Ping** | A test that sends a packet and waits for a reply. |

The full glossary is in [user-guide/glossary.md](../user-guide/glossary.md).

---

## How this maps to real Windows

| In EITS | On real Windows Server 2022 / Windows 11 |
| --- | --- |
| Inspector → IPv4/IPv6 gateway fields | **Settings → Network & internet → Ethernet → IP assignment → Edit** (Manual), or `ncpa.cpl` → adapter **Properties** → **Internet Protocol Version 4 (TCP/IPv4)** → **Default gateway**. PowerShell: `New-NetIPAddress -InterfaceAlias Ethernet -IPAddress 10.77.10.10 -PrefixLength 24 -DefaultGateway 10.77.10.1` |
| `ipconfig /all`, `ping`, `tracert`, `arp -a` | The same commands in Command Prompt or Windows Terminal |
| Router CLI | Real Cisco IOS uses the same `enable`, `show ip interface brief`, `show ip route`. EITS supports only a small subset. |
