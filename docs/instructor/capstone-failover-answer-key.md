# Instructor answer key: capstone WAN outage failover

**Instructor material.** This page is in the public repository; don't hand it out or link to it from learner material. The learner material is the [ticket page](../labs/capstone-failover-ticket.md) and the [lab file](../labs/enterprise-capstone-failover.eits.json). Neither contains this key, and the learner page does not link here.

Every output quoted here was produced by EITS from the lab file. The test `capstone failover key: solved, unsaved, carrier, static-route, wrong-place and over-correction variants grade as documented, with the by-hand evidence that separates them` checks every row of the [variants table](#variants-what-grade-shows-and-how-to-tell-them-apart). The test `capstone failover ticket: …` checks the symptoms and post-repair evidence.

## The fault and the fix in one paragraph

The file has two faults:
- **The outage:** the HQ-RTR Gi0/1 to BR1-RTR Gi0/0 cable is disconnected. This is the "carrier circuit". Learners must leave it down.
- **The real fault:** BR2-RTR has `passive-interface Gi0/1` under `router ospf 1`, saved to startup-config. Gi0/1 is BR2's end of the BR1–BR2 backup link (10.255.0.8/30), so BR2 sends no hellos there. BR1 and BR2 never become neighbors, and with the HQ link down, BR1 has no OSPF neighbors at all.

The fix on BR2-RTR:

```text
configure terminal
router ospf 1
no passive-interface Gi0/1
end
copy running-config startup-config
```

Nothing else is needed. BR2's user LAN (Gi0/2) must stay passive.

## What Grade checks, and what it cannot

| Grade line | At start | Solved | What it proves | What it does **not** prove |
| --- | --- | --- | --- | --- |
| `HQ-PC01 reaches HQ-SRV01 over IPv4` | `PASS` | `PASS` | HQ still works (a guard) | Anything about Branch 1 |
| `BR1-PC01 reaches HQ-SRV01 over IPv4` | `TODO` | `PASS` | Branch 1 has a path to HQ and back | That it is OSPF over the backup link. Re-enabling the carrier cable or adding static routes also passes. |
| `BR2-PC01 reaches HQ-SRV01 over IPv4` | `PASS` | `PASS` | Branch 2 still works (a guard). It turns `TODO` if OSPF is removed from BR2. | Anything about the fault |
| `BR1-PC01 reaches BR2-PC01 over IPv4` | `TODO` | `PASS` | Branch-to-branch traffic works | Same limits as line 2 |

So **`4 / 4 objectives met` is necessary but not sufficient.** It can come from the right answer, from a fix that was never saved, from re-enabling the carrier cable, or from static routes. Always check rubric items 4–7 by hand.

## Rubric (20 points)

Marked from the learner's saved file plus their written hand-in. Re-running the by-hand checks takes about three minutes per file.

| # | Pts | Objective | Model answer / evidence | How to verify | Grade covers it? |
| --- | --- | --- | --- | --- | --- |
| 1 | 2 | Symptoms recorded | BR1-PC01 ping fails. Trace: hop 1 `10.20.10.1`, then `10.20.10.1  reports: Destination net unreachable.` BR1-RTR `No OSPF neighbors.` and only `C` routes. HQ-RTR has no `10.20.10.0/24`. | Written hand-in | **No — manual evidence** |
| 2 | 3 | Cause in one sentence | *"BR2-RTR's Gi0/1, its end of the BR1–BR2 backup link, is passive in OSPF, so BR1 and BR2 never formed an adjacency. When the carrier took down HQ–BR1, Branch 1 had no OSPF neighbor left."* Full marks need BR2, Gi0/1 or 10.255.0.8/30, and passive or no hellos. | Written hand-in | **No — manual evidence** |
| 3 | 3 | Branch 1 reaches HQ and Branch 2 | `4 / 4 objectives met` | **Grade** in Lab Builder | **Yes**, but see items 4–7 |
| 4 | 3 | Repaired with OSPF over the backup link | BR1-RTR `show ip ospf neighbor`: `3.3.3.3  FULL  10.255.0.10  Gi0/1`. `show ip route`: `O  10.10.20.0/24 [110/3] via 10.255.0.10, Gi0/1`. No `S` routes anywhere. | Run both on BR1-RTR; `show ip route` on HQ-RTR and BR2-RTR | **No — manual evidence** |
| 5 | 3 | Carrier circuit left down | The HQ-RTR–BR1-RTR cable is still dashed. BR1-RTR `show ip interface brief` shows Gi0/0 `down/down`. | Look at the canvas, or the cable inspector | **No — manual evidence** |
| 6 | 2 | Repair saved | BR2-RTR `show startup-config` has no `passive-interface Gi0/1`. After `reload confirm` on BR2-RTR, item 4's output is unchanged. | Run it on a disposable copy of the submitted file; don't save back to the submission | **No — manual evidence** (Grade reads running state) |
| 7 | 2 | Design kept | BR2-RTR still has `passive-interface Gi0/2`. Router IDs 1.1.1.1, 2.2.2.2 and 3.3.3.3 are unchanged. The OSPF process is still `router ospf 1`, area 0. | BR2-RTR `show running-config`, `show ip ospf interface` | **No — manual evidence** |
| 8 | 2 | Post-repair evidence handed in | BR1-PC01 `tracert 10.10.20.10` hops `10.20.10.1`, `10.255.0.10`, `10.255.0.5`, `10.10.20.10`, with the carrier still down | Written hand-in; reproduce on the file | **No — manual evidence** |

Seven of the eight objectives need manual evidence. Only item 3 is fully graded by Lab Builder. Lab Builder goals can only require reachability. They can't require a cable to stay down, a route to be OSPF, or the startup-config to be saved.

### Worked example: passing Grade but losing a rubric item

This uses the **Not saved** variant from the table below. The test `capstone failover key: …` builds it, saves it and reopens it.

1. The learner types the right fix on BR2-RTR, `no passive-interface Gi0/1` under `router ospf 1`, but never runs `copy running-config startup-config`.
2. **Grade** shows `4 / 4 objectives met`, so rubric item 3 (3 points) is earned. Grade reads the running state, which is repaired.
3. Item 6, *Repair saved*, is checked by hand on a **disposable copy** of the submitted file. Copy the learner's file in File Explorer, open the copy, and never save changes back to the submission:
   - BR2-RTR `show startup-config` still contains ` passive-interface Gi0/1`;
   - after `reload confirm` on BR2-RTR (in the copy), Grade drops to `2 / 4`.
   - Close the copy without saving, or delete it. The learner's file must stay exactly as submitted.
4. So item 6 scores 0 (−2 points), even though the automatic grade was perfect. Items 4, 5, 7 and 8 are marked on their own evidence as usual.

Don't change the learner's file, and don't re-grade the shipped lab to make the score agree with the rubric. Grade's `4 / 4` is correct for what it checks. The rubric asks for more.

## Variants: what Grade shows and how to tell them apart

Each row is a learner file the grading test builds, saves and reopens before checking it.

| Variant | What the learner did | Grade | Telling evidence | Mark |
| --- | --- | --- | --- | --- |
| Unattempted | Nothing | 2 / 4 | Item 1 output as quoted | Items 1–2 only, if handed in |
| **Solved** | `no passive-interface Gi0/1` on BR2-RTR, then saved | 4 / 4 | Item 4 output; cable dashed; startup-config clean; unchanged after `reload confirm` | Full marks |
| Not saved | The right command, no `copy running-config startup-config` | 4 / 4 | BR2-RTR `show startup-config` still has ` passive-interface Gi0/1`. After `reload confirm`, Grade drops to 2 / 4. | Lose item 6 |
| Carrier cable re-enabled | Reconnected HQ-RTR–BR1-RTR | 4 / 4 | Cable solid. BR2-RTR Gi0/1 still `OSPF state PASSIVE`. BR1 neighbors are 1.1.1.1 only, not 3.3.3.3. | Items 4, 5 and 8 score 0; item 2 only if the cause is still right |
| Static routes around the outage | `ip route 0.0.0.0 0.0.0.0 10.255.0.10` on BR1, and `ip route 10.20.10.0 255.255.255.0 …` on BR2 (via 10.255.0.9) and HQ (via 10.255.0.6) | 4 / 4 | BR1-RTR shows `S  0.0.0.0/0 via 10.255.0.10` and no `O` HQ routes. There's no BR1–BR2 neighbor. | Items 4 and 7 score 0 |
| Static default on BR1 only | `ip route 0.0.0.0 0.0.0.0 10.255.0.10` on BR1 | 2 / 4 | HQ and BR2 have no route back to 10.20.10.0/24 | As unattempted, plus item 7 |
| Wrong end of the link | `no passive-interface Gi0/1` on BR1-RTR | 2 / 4 | BR1's Gi0/1 was never passive. The command succeeds and changes nothing. | As unattempted |
| Wrong interface | `no passive-interface Gi0/2` on BR2-RTR | 2 / 4 | BR2 Gi0/2 now shows `OSPF state UP` on a user LAN | As unattempted; lose item 7 |
| Solved, but noisy | Both Gi0/1 and Gi0/2 made non-passive on BR2-RTR | 4 / 4 | `passive-interface Gi0/2` missing from BR2-RTR's config | Lose item 7 |
| Over-correction | `no router ospf 1` on BR2-RTR | 1 / 4 (only HQ-PC01 passes) | BR2 has no OSPF; Branch 2 is lost too | Items 3, 4 and 7 score 0 |

### Other valid answers (full marks)

- Removing the passive setting through a fresh `router ospf 1` block typed in a different order, or saving with `copy running-config startup-config` from any later point. Only the final running and startup state matters.
- A cause that names the subnet `10.255.0.8/30` instead of the port, or says "BR2 sends no hellos to BR1".

## Candidate Grade checks (piloted, not in the shipped lab)

Three read-only goal kinds are specified in [capstone goal checks](../developer/capstone-goal-checks.md). The shipped lab file doesn't use them, and the rubric above stays manual until they're reviewed. The test `CapstoneGoalChecks` builds and saves every variant, reopens it, and grades it with these goals. The table below shows what the simulator returned:

- **Adjacency:** `BR1-RTR has a FULL OSPF neighbor BR2-RTR`
- **After reload:** `BR1-PC01 reaches HQ-SRV01 over IPv4 after saved configs reload` (graded on a copy, so the learner's file isn't touched)
- **Passive:** `BR2-RTR keeps OSPF passive toward BR2-PC01`

| Variant | Adjacency | After reload | Passive |
| --- | --- | --- | --- |
| Unattempted | no | no | yes |
| **Solved** | yes | yes | yes |
| Not saved | yes | no | yes |
| Carrier cable re-enabled | no | yes | yes |
| Static routes around the outage | no | yes | yes |
| Static default on BR1 only | no | no | yes |
| Wrong end of the link | no | no | yes |
| Wrong interface | no | no | no |
| Solved, but noisy | yes | yes | no |
| Over-correction | no | no | no |

Only **Solved** passes all three, and every other variant fails at least one of them.

What each check would settle, and what still needs manual evidence:

| Rubric item | Check | Proves | Still manual |
| --- | --- | --- | --- |
| 4 Repaired with OSPF over the backup link | Adjacency | BR1 and BR2 are FULL neighbors. This fails the carrier and static-route variants. | No `S` routes anywhere; the `O` route via 10.255.0.10 |
| 5 Carrier circuit left down | None | Nothing. The carrier variant passes After reload and Passive. | Everything |
| 6 Repair saved | After reload | Branch 1 still reaches HQ when every device reloads its saved config. This fails Not saved. | The `show startup-config` text itself |
| 7 Design kept | Passive | BR2's user LAN is still passive. This fails Wrong interface, the noisy fix and the over-correction. | Router IDs, the process number and area 0 |
| 1, 2, 8 Written hand-in | None | Nothing | Everything |

## Hints

The file is a **Guided** export with five hints, smallest nudge first. Hint 3 points at both ends of the BR1–BR2 link. Hint 4 names passive interfaces. For an assessed run, tell learners to stay on **No Hints**; EITS doesn't record which hints were revealed. For a file with no hint text at all, open it, then choose **Practice lab → Lab Builder → Export without hints**. The ticket text names neither BR2-RTR nor passive interfaces.

## Resetting for the next student

1. Keep a master copy of `enterprise-capstone-failover.eits.json` in a folder learners can't write to, and give each learner their own copy. **Open** followed by **Save** overwrites the opened file, including an event log of the learner's commands.
2. Before each class, check the master's SHA-256 against the file in this repository at the commit you took it from: `Get-FileHash` on Windows, or `sha256sum` elsewhere.
3. To reset, delete the learner's copy and copy the master again. Don't "un-solve" a saved file by hand.
4. A fresh copy opens with `2 / 4 objectives met` and a dashed HQ-RTR–BR1-RTR cable, and BR1-RTR shows `No OSPF neighbors.` If any of these differ, it isn't a clean copy.
5. To show the repaired baseline after marking, open a solved copy and re-enable the carrier cable. Every router's `show ip route` then matches the [baseline file](../labs/enterprise-capstone-baseline.eits.json).
