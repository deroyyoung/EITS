# Capstone goal checks: OSPF adjacency, reach after reload, passive toward

Status: **Core and tests only.** This adds three Lab Builder goal kinds to `GoalKind`. They are the top three goal types ranked in the [capstone grading-gap inventory](capstone-grading-gaps.md#ranked-goal-types). There's no WPF change, so the desktop *Goal type* list can't add them yet. That's Windows-lane work. The shipped capstone lab, its goals and ticket are unchanged. The answer key has a [candidate-checks section](../instructor/capstone-failover-answer-key.md#candidate-grade-checks-piloted-not-in-the-shipped-lab) with the pilot results, but its rubric stays manual until the kinds are reviewed.

## The three kinds

All three keep today's `LabGoal(Kind, Source, Target)` with two different devices and no `Name`. All three are read-only: Grade never changes the open lab.

| Kind | Reads as | Source / Target | Passes when |
| --- | --- | --- | --- |
| `OspfAdjacency` | *BR1-RTR has a FULL OSPF neighbor BR2-RTR* | Router / router | Both routers are online, and the source's OSPF status (`Ospf.For`) lists a neighbor whose router **is the target**. The simulator lists only FULL adjacencies. A FULL neighbor on any other router gives no credit. |
| `ReachIPv4AfterReload` | *BR1-PC01 reaches HQ-SRV01 over IPv4 after saved configs reload* | Any non-switch devices | On a **copy** of the lab, every online device with a startup-config reloads it. A device that was never saved, or is switched off, keeps its running state. Then the `ReachIPv4` check runs on the copy. A reload the simulator refuses gives **TODO**, not an error, and the other goals still grade. Refusals include a saved hostname now used by another device, and saved channel groups that conflict with newer ports. Only `StartupReloadRefusedException` is caught; any other exception still surfaces. |
| `OspfPassiveToward` | *BR2-RTR keeps OSPF passive toward BR2-PC01* | Router / computer or server | The router is online and runs OSPF. At least one of its OSPF interfaces is on a subnet holding one of the host's IPv4 addresses, and **every** such interface is passive. The host may be off: this reads the router's design, not traffic. |

`LabBuilder.Check` refuses other device kinds with the existing message: *Select compatible devices that are still in the topology.*

## What it catches in the capstone

`CapstoneGoalChecks` grades each kind against every variant in the [instructor answer key](../instructor/capstone-failover-answer-key.md#variants-what-grade-shows-and-how-to-tell-them-apart). It fails unless every answer equals the matching prototype column (*Adjacency*, *After reload*, *Passive*) in the inventory's [evidence matrix](capstone-grading-gaps.md#evidence-matrix), and the answer key's candidate-check table.

| False 4 / 4 today | Caught by |
| --- | --- |
| Carrier cable re-enabled | `OspfAdjacency` BR1-RTR → BR2-RTR. BR1 is FULL with HQ-RTR only, so the expected peer is missing. |
| Static routes around the outage | `OspfAdjacency`: no BR1–BR2 neighbor |
| Not saved | `ReachIPv4AfterReload`: plain `ReachIPv4` passes on the running state, but the reloaded copy brings back `passive-interface Gi0/1` |
| Solved, but noisy | `OspfPassiveToward` BR2-RTR → BR2-PC01: Gi0/2 is no longer passive |

The test also checks:
- grading each kind leaves the lab byte-identical (`Persistence.Encode`), including after-reload;
- a powered-off peer isn't a neighbor;
- a router with no OSPF interface toward the host gives no passive credit;
- the device rules;
- `Describe`;
- Apply, save and reopen, and a learner copy.

## Limits

- `OspfAdjacency` and `OspfPassiveToward` inherit the OSPF simulator's scope: single area 0, with no hello timers, DR/BDR election or LSAs. See the summary on the `Ospf` class.
- `ReachIPv4AfterReload` checks IPv4 only. It reloads saved configs; it doesn't power-cycle devices or replay events.
- None of the kinds is in the shipped capstone. Piloting them against the variants and changing the rubric is a separate step. Only checks the simulator actually proves should go in, and the learner lab is replaced only after review.

## File compatibility

The rules are the same as for `ResolveName` in the [DNS-result goal design](dns-result-goal.md#compatibility-with-older-labs):
- The kinds are **appended**, and files store the name (`"Kind": "OspfAdjacency"`).
- `SchemaVersion` stays `1`. Labs without these goals save exactly as before.
- An older EITS refuses a lab that uses them on open (`Unsupported GoalKind value.`) instead of mis-grading it.

### Compatibility matrix

| # | File | Opened by `main` (`15addb5`) | Opened by this branch | Evidence |
| --- | --- | --- | --- | --- |
| 1 | Shipped classroom labs in `docs/labs` | Opens | Opens, and re-saves byte-identical | `CapstoneGoalCompatibility`; one-off older-reader run below |
| 2 | The pre-DNS-goal fixture (`ReachIPv4`, `ReachIPv6`, `DomainMembership`) | Opens | Opens, and re-saves byte-identical | `CapstoneGoalCompatibility`, `DnsResultGoal`; older-reader run |
| 3 | A lab with only the older kinds, saved by this branch | Opens | Opens | Byte-identical to the shipped capstone file it was opened from (older-reader run). Existing kind numbers don't move: `CapstoneGoalCompatibility` |
| 4 | A lab with one new kind, saved by this branch | **Refused** on open: `Unsupported GoalKind value.` The file on disk is unchanged. | Opens and grades | Older-reader run (all three kinds); `CapstoneGoalChecks` |
| 5 | A new kind written as a number, or a kind name this build doesn't know | Refused | Refused | `CapstoneGoalCompatibility` |
| 6 | A lab whose new goal was removed again | Opens | Opens | `CapstoneGoalCompatibility`: no trace of the kind in the saved file |

**Older-reader run, 2026-12-11 (Linux, .NET SDK 10.0.115, not Windows).** A throwaway console referenced `Eits.Core` from a detached `15addb5` checkout and called `Persistence.Read` on each file. Results:
- All eight `docs/labs` files, the pre-DNS-goal fixture and the branch-saved old-kinds lab opened.
- Labs saved by this branch with `OspfAdjacency`, `ReachIPv4AfterReload` or `OspfPassiveToward` were each refused with `JsonException: Unsupported GoalKind value.`
- Every file's bytes were unchanged afterwards.

The console wasn't committed. Builds older than `ResolveName` use the same strict enum reading, so they should refuse these files the same way, but none was run. Neither the desktop's error dialog nor a Windows build was exercised.
