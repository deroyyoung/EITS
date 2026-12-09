# Classroom lab: VLAN trunks and the new floor switch

**Lab file:** [vlan-trunk-floor-switch.eits.json](vlan-trunk-floor-switch.eits.json).

**Before you start, make a working copy.** EITS has no **Save As**: **Save** overwrites the file you opened. In File Explorer, copy the lab file to a new name, for example `vlan-trunk-yourname.eits.json`, and open only that copy.

Then choose **No Hints** or **Guided** in the hint selector. **No Hints** only hides the hints in this file; a file your instructor exported with **Export without hints** has none.

**Two different saves.** `copy running-config startup-config` saves a *switch's* configuration inside the lab. **Save** writes the *lab file*. Saving the lab file does **not** save a switch's startup-config, and a lab you reopen can still lose an unsaved switch fix at the next reload.

Background reading: [Switches and VLANs](../user-guide/switches-and-vlans.md), [free build B and C](../tutorials/08-free-build.md) and [Tutorial 07](../tutorials/07-branch-outage-lab.md) (trunks).

**Time:** about 30 minutes. Everything is simulated inside EITS. No frames reach your real network.

## The network

```text
                RTR01  Gi0/0.10 10.10.10.1/24 (Staff)   Gi0/0.20 10.10.20.1/24 (Lab)
                  |
           Gi1/0/1 (trunk 10,20)
                SW01 ------------------------------- SW02   (second floor, new)
           Gi1/0/2                            Gi1/0/1
           Gi1/0/3                            Gi1/0/2        Gi1/0/3
             |                                  |              |
        STAFF-PC01                         STAFF-PC02       LAB-PC01
        10.10.10.11 (VLAN 10)              10.10.10.21      10.10.20.21
                                           (VLAN 10)        (VLAN 20)
```

Each PC's gateway is its VLAN's `.1` on RTR01. The PCs and RTR01 are configured correctly.

## The ticket

> **TKT-6120.** SW02 was installed on the second floor last night and patched to SW01 port Gi1/0/2. This morning nobody on SW02 can reach anything: STAFF-PC02 (Staff, VLAN 10) and LAB-PC01 (Lab, VLAN 20). STAFF-PC01 on SW01 works. The uplink between SW01 and SW02 must carry both VLANs.

**Your job:** fix the switches, save them, and prove that both VLANs work end to end.

**Rules:**
- Don't change the PCs or RTR01.
- Change only what the ticket needs. Keep every PC in its current VLAN.
- Save every switch you change with `copy running-config startup-config`.

## 1. Record the symptoms

```text
STAFF-PC01> ping 10.10.10.1
STAFF-PC01> ping 10.10.10.21
STAFF-PC02> ping 10.10.10.1
LAB-PC01>   ping 10.10.20.1
```

The first ping should pass: STAFF-PC01's own path to RTR01 works. Copy the exact error from each of the other three.

## 2. Inspect both ends of the uplink

Run these on **both** SW01 and SW02:

```text
show interfaces status
show interfaces trunk
show vlan brief
```

Fill in this table for the SW01–SW02 cable:

| End | Port | Mode (access or trunk) | VLAN or allowed VLANs |
| --- | --- | --- | --- |
| SW01 | Gi1/0/2 | | |
| SW02 | Gi1/0/1 | | |

## 3. Explain

1. What must be true of the two ends of a link between switches for VLANs 10 and 20 to cross it?
2. Why does STAFF-PC02 fail even though it's in VLAN 10, and SW01's port toward SW02 is in VLAN 10?
3. After you fix the first problem, does LAB-PC01 work? If not, what does `show vlan brief` on SW02 tell you about VLAN 20?

## 4. Fix, save and verify

1. Fix one problem, then rerun the pings from step 1. Then fix the next.
2. On each switch you changed, run `copy running-config startup-config`.
3. Prove it end to end: `STAFF-PC01> ping 10.10.10.21`, `LAB-PC01> ping 10.10.20.1` and `STAFF-PC01> ping 10.10.20.21`.
4. On **both** switches, run `show startup-config` and copy the uplink interface. It must show the trunk allowing `10,20`.
5. Run `reload confirm` on **both** switches. The pings should still pass and **Grade** should still show 5 / 5. Reopening the lab file isn't enough to prove this.
6. **Save** your working copy.

## 5. Native VLAN (written question; not simulated)

EITS doesn't simulate native VLANs. A trunk carries only the tagged VLANs in its list, and untagged frames never cross a trunk (see [Limitations](../user-guide/limitations.md)). Answer this from your course notes. Nothing in the lab will show it:

> On real Cisco switches, a trunk also has a **native VLAN** whose frames are sent untagged (VLAN 1 by default). Suppose SW01's end of an access–trunk mismatch like this one were in VLAN 10, and SW02's trunk had native VLAN 1. Where would STAFF-PC01's untagged frames end up on SW02? Name one risk, and the message a real switch logs when the two ends of a trunk disagree on the native VLAN.

## Hand in

- The step 1 errors and the step 2 table.
- Your answers to step 3, and your **written** answer to step 5 (native VLAN; EITS doesn't simulate it).
- The `show interfaces trunk` output from both switches after the fix.
- The `show startup-config` uplink interface from **both** switches, and the Grade after `reload confirm` on both.
- Your saved working copy, not the original lab file.

## How this works on real Windows and Cisco

- On Cisco IOS, `switchport mode trunk` with `switchport trunk allowed vlan 10,20` is what you set here. Real switches may also negotiate trunks with DTP (`switchport mode dynamic …`). Disable DTP with `switchport nonegotiate` on uplinks you configure by hand.
- `show interfaces trunk` on real IOS lists the mode, encapsulation, native VLAN and three VLAN lists (allowed, active, and forwarding after spanning tree). EITS shows only the allowed list.
- A Windows PC never sees the tag on an access port. `ipconfig` looks normal even when its VLAN is cut off upstream, which is why switch-side evidence matters.
