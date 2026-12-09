# Classroom lab: LACP member failure and recovery

**Lab file:** [lacp-member-failure.eits.json](lacp-member-failure.eits.json).

**Before you start, make a working copy.** EITS has no **Save As**: **Save** overwrites the file you opened. In File Explorer, copy the lab file to a new name, for example `lacp-member-failure-yourname.eits.json`, and open only that copy.

Then choose **No Hints** or **Guided** in the hint selector. **No Hints** only hides the hints in this file; a file your instructor exported with **Export without hints** has none.

**Two different saves.** `copy running-config startup-config` on ACC-SW02 saves the *switch's* configuration inside the lab. **Save** in EITS writes the *lab file*. Saving the lab file does **not** save the switch's startup-config: a fix that is only in the running-config survives a reopen, but is lost at the switch's next `reload`.

Background reading: [Switches and VLANs → EtherChannel and LACP](../user-guide/switches-and-vlans.md#etherchannel-and-lacp) and [Rapid Spanning Tree](../user-guide/switches-and-vlans.md#rapid-spanning-tree).

**Time:** about 35 minutes. Everything is simulated inside EITS. No LACP frames or packets reach your real network.

## The network

```text
   SRV01 10.10.10.10 ── Gi1/0/3  CORE-SW01
                                 Gi1/0/1  Gi1/0/2
                                   ║        ║       Port-channel 1 (two cables, LACP)
                                 Gi1/0/1  Gi1/0/2
                                 ACC-SW02
                         Gi1/0/3          Gi1/0/4
                            │                │
                    PC01 10.10.10.21   PC02 10.10.10.22
```

Everything is in VLAN 1, subnet 10.10.10.0/24. The two cables between the switches are meant to work as **one** logical link, Port-channel 1. Losing either cable should cost capacity, not connectivity.

## The ticket

> **TKT-7040.** After last night's maintenance on the uplink between CORE-SW01 and ACC-SW02, PC01 and PC02 can't reach the file server SRV01. The uplink is two cables bundled as Port-channel 1 with LACP.

**Your job:**
1. Restore the bundle on ACC-SW02 so that it negotiates, and save it.
2. Prove the bundle survives the loss of **either** member cable.
3. Prove it recovers when the cable comes back.

**Rules:**
- Don't change CORE-SW01, the PCs or SRV01.
- When you finish, both member ports must be up and bundled.
- Save ACC-SW02 with `copy running-config startup-config`, and show `show startup-config` as proof.
- Save your working copy of the lab with **Save** when you finish.

## 1. Before: record the fault

On **both** switches:

```text
show etherchannel summary
show etherchannel detail
show spanning-tree
```

From PC01 and PC02: `ping 10.10.10.10`.

Record each member's flag (`P`, `s` or `D`), the port-channel's flags (`SU` or `SD`), its capacity, and the reason `show etherchannel detail` gives for each member.

## 2. Fix the bundle on ACC-SW02

Read the reason in `show etherchannel detail`, then change ACC-SW02 so LACP negotiates. If the switch refuses a command, read its message. It tells you what the group needs.

Then confirm:
- `show etherchannel summary` on both switches shows `Po1(SU)`, both members `(P)`, and the capacity.
- `show spanning-tree` on **ACC-SW02** lists **one** port, `Po1`, for the bundle. It is ACC-SW02's root port, because CORE-SW01 is the root bridge. Note its cost: this is the cost the evidence table asks for.
- Both PCs can ping SRV01. The ping trace shows which hop crosses `Po1`.

Save ACC-SW02 with `copy running-config startup-config`, then run `show startup-config` and check that both members say `channel-group 1 mode active`.

## 3. During: fail one member, then the other

On ACC-SW02:

```text
configure terminal
interface Gi1/0/1
shutdown
end
```

Record `show etherchannel summary` (flags and capacity) on both switches, the `Po1` cost from `show spanning-tree` on **ACC-SW02**, and both PCs' pings.

Bring Gi1/0/1 back with `no shutdown`. Repeat the test with **Gi1/0/2**, then bring it back too.

## 4. After: prove recovery

With both members up again, record `show etherchannel summary` on both switches, the `Po1` cost on ACC-SW02, and both pings. Click **Grade**.

Then prove the fix is in the switch's startup-config, not just the running-config: on ACC-SW02 run `reload confirm`, then check `show etherchannel summary` again. Finally click **Save** to save your working copy of the lab, reopen it, and check the bundle once more.

## Evidence table

| Phase | Po1 flags | Capacity | Members (flags) | ACC-SW02 STP `Po1` cost | PC01 ping | PC02 ping |
| --- | --- | --- | --- | --- | --- | --- |
| Before | | | | (no `Po1`) | | |
| Fixed | | | | | | |
| Gi1/0/1 down | | | | | | |
| Gi1/0/2 down | | | | | | |
| After | | | | | | |

## Questions

1. Why did the bundle never form, even though both ends were in channel group 1 with LACP?
2. Why did ACC-SW02 refuse to change just one member's mode?
3. During each failure, what changed and what didn't? Name the capacity, the cost and the connectivity.
4. Without a channel group, what would spanning tree do with two parallel cables? Why is a bundle better?

## Hand in

- The evidence table and your answers.
- `show etherchannel detail` from ACC-SW02, before and after.
- `show startup-config` from ACC-SW02 after the fix.
- Your saved working copy of the lab file.

## How this works on real Cisco switches

- LACP (IEEE 802.3ad/802.1AX) sends LACPDUs, by default every 30 seconds in slow mode. A member that stops receiving them drops out of the bundle after about 90 seconds, or after 3 seconds with `lacp rate fast`. EITS reacts instantly and doesn't model timers, priorities or hot-standby members.
- `show etherchannel summary` on real IOS also shows the layer (`S` or `R`) and flags such as `I` (stand-alone) and `H` (hot-standby).
- A real port that can't bundle may run as an individual port. In EITS it is suspended and carries nothing.
- Windows Server can bundle NICs too, but its two teaming features differ:
  - **NIC Teaming** (LBFO, `New-NetLbfoTeam … -TeamingMode Lacp`) can run LACP. The switch ports must then be in a matching LACP port-channel.
  - **Switch Embedded Teaming (SET)** on Hyper-V hosts is **switch-independent** only. It does not support LACP or static teaming, so the switch ports stay ordinary, separate ports, not a port-channel.

  EITS models neither feature.
