# Instructor rubric: VLAN trunks and the new floor switch

For the [classroom lab](../labs/vlan-trunk-lab.md) and its lab file, [vlan-trunk-floor-switch.eits.json](../labs/vlan-trunk-floor-switch.eits.json). Don't share this page with learners.

Every output quoted below was produced by EITS on `main`. The test `VLAN trunk lab: mode and allowed-list faults, every quoted output, save/reload/reopen and variants` checks them all.

## The two faults

Both faults are saved in startup-config.

| Switch | Port | Configured | Should be |
| --- | --- | --- | --- |
| SW01 | Gi1/0/2 (to SW02) | Access, VLAN 10 | Trunk, allowed `10,20` |
| SW02 | Gi1/0/1 (to SW01) | Trunk, allowed `10` | Trunk, allowed `10,20` |

**Fix:**

```text
SW01(config)# interface Gi1/0/2
SW01(config-if)# switchport trunk allowed vlan 10,20
SW02(config)# interface Gi1/0/1
SW02(config-if)# switchport trunk allowed vlan add 20
```

Then run `copy running-config startup-config` on both switches.

## Checked outputs at start

| Command | Output |
| --- | --- |
| `STAFF-PC01> ping 10.10.10.1` | `PASS  RTR01 replied from 10.10.10.1.` |
| `STAFF-PC01> ping 10.10.10.21` | `FAIL  STAFF-PC01: ARP for 10.10.10.21 got no reply.` |
| `STAFF-PC02> ping 10.10.10.1` | `FAIL  STAFF-PC02: ARP for 10.10.10.1 got no reply.` |
| `LAB-PC01> ping 10.10.20.1` | `FAIL  LAB-PC01: ARP for 10.10.20.1 got no reply.` |
| `STAFF-PC01> ping 10.10.20.21` | `FAIL  RTR01: ARP for 10.10.20.21 got no reply.` |

```text
SW01# show interfaces status
Port      Status         Vlan          Mode    Peer
Gi1/0/1   connected      trunk         trunk   RTR01
Gi1/0/2   connected      10            access  SW02
Gi1/0/3   connected      10            access  STAFF-PC01

SW02# show interfaces status
Port      Status         Vlan          Mode    Peer
Gi1/0/1   connected      trunk         trunk   SW01
Gi1/0/2   connected      10            access  STAFF-PC02
Gi1/0/3   connected      20            access  LAB-PC01

SW01# show interfaces trunk
Port      Status         Allowed VLANs
Gi1/0/1   trunking       10,20

SW02# show interfaces trunk
Port      Status         Allowed VLANs
Gi1/0/1   trunking       10

SW02# show vlan brief
VLAN  Access ports                      Trunks carrying it
1     -                                 -
10    Gi1/0/2                           Gi1/0/1
20    Gi1/0/3                           -
```

**Expected step 2 table:** SW01 Gi1/0/2 is *access, VLAN 10*. SW02 Gi1/0/1 is *trunk, allowed 10*.

### After the SW01 fix only

The grade is `PPP--`: VLAN 10 works, and VLAN 20 is still cut off. `SW01# show interfaces trunk` now lists `Gi1/0/2   trunking       10,20`. `LAB-PC01> ping 10.10.20.1` still fails with the same ARP error. That's the hidden second fault.

### Solved

`LAB-PC01> ping 10.10.20.1` gives `PASS  RTR01 replied from 10.10.20.1.`, and `STAFF-PC01> ping 10.10.20.21` gives `PASS  LAB-PC01 replied from 10.10.20.21.` SW02's `show vlan brief` shows VLAN 20 carried by `Gi1/0/1`.

### Model answers

1. Both ends must be trunks, and each must allow every VLAN that has to cross. An access port carries one VLAN untagged, and a trunk carries tagged VLANs. A mismatch in mode or in the allowed list cuts the missing VLANs off.
2. SW02 sends VLAN 10 frames **tagged** on its trunk. SW01's Gi1/0/2 is an access port, so it doesn't accept tagged frames, and SW01 sends untagged frames that SW02's trunk doesn't accept. In EITS, no VLAN crosses the cable.
3. No. SW02 allows only VLAN 10 on the uplink, so `show vlan brief` lists VLAN 20 with no trunk carrying it.
5. *(Native VLAN, written; not simulated.)* SW01 sends VLAN 10 frames untagged. SW02 treats untagged frames on its trunk as native VLAN 1, so Staff traffic lands in VLAN 1. That merges two broadcast domains, and is a VLAN-hopping and security risk. Cisco CDP logs `%CDP-4-NATIVE_VLAN_MISMATCH`. Accept any correct risk. **This answer is not checked in EITS.**

## What Grade checks, and what it cannot

| Grade line | At start | Solved |
| --- | --- | --- |
| STAFF-PC01 reaches RTR01 over IPv4 | PASS | PASS |
| STAFF-PC01 reaches STAFF-PC02 over IPv4 | TODO | PASS |
| STAFF-PC02 reaches RTR01 over IPv4 | TODO | PASS |
| LAB-PC01 reaches RTR01 over IPv4 | TODO | PASS |
| STAFF-PC01 reaches LAB-PC01 over IPv4 | TODO | PASS |

**Grade** cannot see these, so check them by hand:
- whether **both** switches were **saved**. An unsaved fix grades `5 / 5`, still `5 / 5` after the lab file is saved and reopened, and drops back to `1 / 5` after `reload confirm`. **Reopening the lab is not proof of a save.** The lab file keeps each switch's running config separately from its startup-config;
- whether extra VLANs were allowed;
- whether a PC's VLAN was changed;
- the written native VLAN answer.

## Rubric (20 points)

| # | Pts | Objective | Evidence | Grade covers it? |
| --- | --- | --- | --- | --- |
| 1 | 2 | Symptoms recorded | Three exact ping errors, and the passing STAFF-PC01 ping | **No: manual evidence** |
| 2 | 3 | Both ends inspected | Step 2 table correct for both ends | **No: manual evidence** |
| 3 | 3 | Mode mismatch explained | Answers 1 and 2 | **No: manual evidence** |
| 4 | 2 | Hidden fault found | Answer 3, with SW02 `show vlan brief` showing VLAN 20 with no trunk | **No: manual evidence** |
| 5 | 3 | SW01 Gi1/0/2 a trunk allowing 10,20 | `show interfaces trunk` on SW01 | Partly: goals 2 and 3 |
| 6 | 2 | SW02 Gi1/0/1 allowing 10,20 | `show interfaces trunk` on SW02 | Partly: goals 4 and 5 |
| 7 | 2 | Both switches saved | `show startup-config` on **both** SW01 and SW02 shows the fixed uplink (below), **and** Grade is still `5 / 5` after `reload confirm` on both switches. A reopened lab alone earns nothing here. One switch saved: 1 point. | **No: inspect both startup-configs and run reload by hand** |
| 8 | 1 | Nothing else changed | PCs, RTR01 and access VLANs unchanged; no extra VLANs | **No: manual evidence** |
| 9 | 2 | Native VLAN question | Answer 5 | **No: written, not simulated** |

### Saved startup-config evidence

After `copy running-config startup-config`, `show startup-config` must contain:

```text
SW01:
interface Gi1/0/2
 switchport mode trunk
 switchport trunk allowed vlan 10,20

SW02:
interface Gi1/0/1
 switchport mode trunk
 switchport trunk allowed vlan 10,20
```

An unsaved SW01 still shows `interface Gi1/0/2` with ` switchport mode access` and ` switchport access vlan 10`. An unsaved SW02 still shows ` switchport trunk allowed vlan 10`.

## Variants

Each row except the last is a learner file the test builds and grades.

| What the learner did | Grade | Telling evidence | Mark |
| --- | --- | --- | --- |
| **Both fixed and saved** | 5 / 5, survives reload | Both trunks list `10,20` | 20 (minus any written gaps) |
| Both fixed, **not saved**, lab file saved and reopened | 5 / 5 after reopening, then 1 / 5 after `reload confirm` | Both startup-configs still have the faults | Item 7 scores 0 |
| Both fixed, **only SW01 saved** | 5 / 5 after reopening, then 3 / 5 (`PPP--`) after `reload confirm` on both | SW02 startup-config still allows only `10` | Item 7 scores 1 |
| SW01 only | 3 / 5 (`PPP--`) | SW02 trunk still `10` | Items 4 and 6 score 0 |
| SW02 only | 1 / 5 (`P----`) | Nothing visibly changes | Items 5 and 6 score 0 or partial; the hidden-fault logic was missed |
| SW02 uplink changed to **access VLAN 10** to match SW01 | 3 / 5 (`PPP--`) | `No trunk ports.` on SW02; VLAN 20 can't cross an access link | Wrong design: items 5 and 6 score 0 |
| SW01 trunk allows only `10` | 3 / 5 | SW01 `Gi1/0/2 trunking 10` | Item 5 partial (1) |
| Both trunks allow `10,20,30` | 5 / 5 | Extra VLAN 30 | Item 8 scores 0 |
| LAB-PC01's port moved to VLAN 10 instead | 3 / 5 | LAB-PC01 still fails; its address is VLAN 20's | Rule broken: item 8 scores 0 |
| Native VLAN answer says "EITS shows VLAN 1 traffic" | — | EITS doesn't simulate native VLANs | Item 9 at most 1 |

## Hints

The shipped file is a **Guided** export with five hints, in this order:
1. `show interfaces status` on both switches;
2. access versus trunk;
3. compare the `show interfaces trunk` lists;
4. one fault can hide another;
5. save with `copy running-config startup-config`.

Choosing **No Hints** in the hint selector only hides the hints; the text is still in the file. For a class with no hint text at all, use **Lab Builder → Export without hints** on your master and hand out that file. Both grade the same way.

## Resetting

Keep a master copy of `vlan-trunk-floor-switch.eits.json`. Check its SHA-256 against the repository copy before each class (`Get-FileHash` on Windows, `sha256sum` elsewhere). Hand out copies, never the master. Learners are told to copy the file and work in the copy, because EITS has no **Save As** and **Save** overwrites the opened file.
