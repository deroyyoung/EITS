# Tutorial 11: First Steps — add a PC and ping it

**Open it:** EITS opens this lab the first time you run it. Later launches open a blank lab. At any time, choose **Help → Start Here** or **Start Here** on the Devices rail (the same command is **Labs → First Steps**). If the current lab has unsaved changes, EITS asks before replacing it. The lab is called *First Steps*.
**Objectives graded:** 4. **Time:** about 5 minutes. **Who it is for:** anyone who has never used EITS. No networking knowledge needed.

This is the shortest lab in EITS. It teaches the loop you will repeat in every other lab: **add** a device, **cable** it, **configure** it, **test** it from the Console, then click **Grade**.

The required steps and expected results are also in the installed app under **Help → Tutorials → First steps: add a PC and ping it**. Use that window if you do not have this repository.

> If you took the guided tour on first launch, it ends here. If you skipped or closed it, **Start Here** is still in **Help** and on the Devices rail. The tour itself is under **Help → Show tour again**.

## The network
| Device | Role | Address |
| --- | --- | --- |
| PC01 | Workstation, already on the canvas | `10.77.1.10`, prefix `24` |
| SW01 | Switch, already on the canvas | layer 2, no address needed |
| PC02 | **You add this** | `10.77.1.20`, prefix `24` |

PC01 and SW01 start cabled together. A *switch* connects devices on one network. A *prefix* of `24` means the first three numbers of the address (`10.77.1`) name the network, so `10.77.1.10` and `10.77.1.20` are neighbours.

## Steps
1. Read the **Practice lab** tab at the bottom of the window. It holds these instructions. Click **Grade**. **Expected:** a result card in the middle of the window says **Not passed yet** with **0/4**, and the **Practice lab** tab says `0 / 4 objectives met`, with four `TODO` lines. Click **Close** to dismiss the card. Nothing is wrong with the lab; you simply have not done anything yet. Grading never changes your lab, so you can grade as often as you like.
2. Click **PC01** on the canvas. In the **Configure** tab on the right, find **IPv4 address**. **Expected:** `10.77.1.10`. This is the inspector: it shows the settings of whatever you selected.
3. In the **DEVICES** rail on the left, click **Computer**. **Expected:** a new card named **PC02** appears on the canvas and the status bar says it was added. (You can also drag the button onto the canvas.)
4. Click **Connect cable** in the toolbar above the canvas (or press **C**). Click **PC02**, then click **SW01**. **Expected:** a line joins PC02 to SW01. Click **Connect cable** again to turn cable mode off.
5. Click **PC02**. In **Configure** set **IPv4 address** to `10.77.1.20` and **IPv4 prefix or mask** to `24`. Leave the gateway blank, because both PCs are on the same network and no router is involved. Click **Apply device configuration**. **Expected:** the PC02 card now shows `10.77.1.20`.
6. Click **PC01**, open the **Console** tab, type this command and click **Run**:

   **`ping 10.77.1.20`**

   **Expected:** the output starts with this line:

   ```text
   PASS  PC02 replied from 10.77.1.20.
   ```

   A ping is a small test message: if the other device answers, the path works.
7. Click **Grade** at the top right. **Expected:** the result card says **Passed** with **4/4**, and the **Practice lab** tab says `4 / 4 objectives met`.

> **Screenshot placeholder (to be captured after the UI redesign):** First Steps solved, grade 4/4.

## What is graded
| Objective | Passes when |
| --- | --- |
| A second computer, PC02, is on the canvas | A computer named PC02 exists and is powered on |
| PC02 is cabled to the switch SW01 | PC02 and PC01 both have a working cable to SW01 |
| PC02 has the address 10.77.1.20 with prefix 24 | The address and prefix are exactly those |
| PC01 can ping PC02 | A ping from PC01 to PC02 really succeeds **and** a successful ping from PC01 is in the Event log (a ping from the Console or from **Packet trace** counts) |

## If it does not work
- **Objective 2 is `TODO`:** the cable is missing, dashed red (a port or cable is off), or you cabled PC02 to PC01. Cable PC02 to **SW01**. EITS endpoints have one network interface, so PCs always connect through a switch.
- **Objective 3 is `TODO`:** check for a typo and make sure you clicked **Apply device configuration**.
- **`FAIL  PC01 has no usable IPv4 address or route.`:** PC01's settings were changed. Save your work first, or choose **No** to stay in your lab, then choose **Help → Start Here** to reload a fresh copy.
- **Ping prints `FAIL`:** read the message. It names the first problem, such as a missing address or a cable that is down.
- **Objective 4 is `TODO` but ping works now:** run the ping again, then click **Grade**.

## How this works on real Windows
- **Set a static address (Windows 11 or Server 2022):** `ncpa.cpl` → right-click the adapter → **Properties** → **Internet Protocol Version 4 (TCP/IPv4)** → **Properties** → **Use the following IP address**. Enter `10.77.1.20` and subnet mask `255.255.255.0` (that is prefix 24). Leave the default gateway blank. PowerShell: `New-NetIPAddress -InterfaceAlias Ethernet -IPAddress 10.77.1.20 -PrefixLength 24`.
- **Test:** `ping 10.77.1.20`. The first reply can be slower while the PCs learn each other's hardware address (ARP).
- **Cable to a switch:** a real PC plugs into a switch port with an Ethernet cable, then you set its address.

## Next
[Tutorial 01: Routing lab](01-routing-lab.md) — the next lab to try. It adds a router so two networks can talk. For a tour of every part of the screen, see [Tutorial 00](00-getting-started.md).
