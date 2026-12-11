# Capstone grading-gap inventory

Status: **inventory only**. This change adds no goal kind, grading engine, lab change or UI. Ranks 1–3 below are now built as Core goal kinds; see [Capstone goal checks](capstone-goal-checks.md). This page stays the record of the variants and the prototypes. It records what Lab Builder's **Grade** can prove today for the [capstone failover ticket](../labs/capstone-failover-ticket.md), and ranks the smallest reusable goal types that would close the gaps. BGP, SD-WAN and multi-area OSPF are out of scope.

Evidence comes from the saved capstone variants in the [instructor answer key](../instructor/capstone-failover-answer-key.md#variants-what-grade-shows-and-how-to-tell-them-apart). Two tests rebuild them from `docs/labs/enterprise-capstone-failover.eits.json`:

- `EnterpriseCapstoneGrading` checks each variant's grade and the by-hand evidence that tells it apart.
- `CapstoneGradingGaps` runs a read-only prototype of each candidate check below against every variant. It fails if [the matrix](#evidence-matrix) here no longer matches, or if the answer key gains a variant that is not in it.

The prototypes live only in the test project and use existing public Core state (`Ospf.For`, `StartupConfiguration`, `Link.Enabled`, `LabShell`). They are not goals.

## What Grade checks today

`GoalKind` has three values: `ReachIPv4`, `ReachIPv6` and `DomainMembership`. A `ResolveName` goal is proposed separately in the [DNS-result goal design](dns-result-goal.md). The capstone uses four `ReachIPv4` goals:

| Goal | Role |
| --- | --- |
| HQ-PC01 reaches HQ-SRV01 | Guard: HQ still works |
| BR1-PC01 reaches HQ-SRV01 | The repair |
| BR2-PC01 reaches HQ-SRV01 | Guard: Branch 2 still works |
| BR1-PC01 reaches BR2-PC01 | The repair, branch to branch |

Every goal reads the **running** state of the open lab at the moment Grade is pressed. None of them looks at how traffic gets there, what is saved, or which cables are up.

## Requirements against Grade

The ticket's rules and the answer key's 20-point rubric, mapped to what Grade can prove.

| # | Requirement | Source | Grade proves it? | Variants that get credit anyway |
| --- | --- | --- | --- | --- |
| R1 | Branch 1 reaches HQ-SRV01 and Branch 2 | Rubric 3 | **Yes** | None. This is what the goals measure. |
| R2 | HQ and Branch 2 still work | Ticket guards | **Yes**, through the two guard goals | None. The over-correction drops to 1 / 4. |
| R3 | Repaired with OSPF over the backup link | Rubric 4 | No | Carrier cable re-enabled; static routes around the outage |
| R4 | No static routes | Rubric 4, ticket rule | No | Static routes around the outage |
| R5 | Carrier cable left down | Rubric 5, ticket rule | No | Carrier cable re-enabled |
| R6 | Saved, and unchanged after reload | Rubric 6, ticket rule | No: Grade reads running state | Not saved |
| R7 | Design kept: user LANs passive | Rubric 7 | No | Solved, but noisy |
| R8 | Design kept: router IDs and `router ospf 1`, area 0 | Rubric 7 | No | None in the saved variants |
| R9 | DHCP relay to HQ-SRV01 crosses BR2 | Ticket section 3 | Only indirectly: relay uses the same path as R1 | None |
| R10 | Survives save and reopen | Ticket section 3 | **Yes**: Grade on the reopened file gives the same result | None |
| R11 | Symptoms, cause and post-repair trace written down | Rubric 1, 2, 8 | No, and should stay manual | Not applicable |

Four variants reach **4 / 4** while losing rubric marks: *Not saved*, *Carrier cable re-enabled*, *Static routes around the outage* and *Solved, but noisy*. Those four are what new goal types must catch.

## Evidence matrix

Each column is one candidate check, prototyped in `CapstoneGradingGaps`. "yes" means the check would pass.

- **Adjacency**: BR1-RTR has a FULL OSPF neighbor that is BR2-RTR.
- **OSPF route**: BR1-RTR has an OSPF route covering HQ-SRV01's address, and no static route covering it.
- **Link down**: the HQ-RTR to BR1-RTR cable is disabled.
- **After reload**: on a copy of the lab, every device with a startup-config reloads it, then BR1-PC01 reaches HQ-SRV01.
- **Passive**: BR2-RTR runs OSPF and its interface on BR2-PC01's subnet is passive.
- **Lease**: BR1-PC01 `ipconfig /renew` gets 10.20.10.100 from HQ-SRV01.

| Variant | Grade | Adjacency | OSPF route | Link down | After reload | Passive | Lease |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Unattempted | 2 / 4 | no | no | yes | no | yes | no |
| Solved | 4 / 4 | yes | yes | yes | yes | yes | yes |
| Not saved | 4 / 4 | yes | yes | yes | no | yes | yes |
| Carrier cable re-enabled | 4 / 4 | no | yes | no | yes | yes | yes |
| Static routes around the outage | 4 / 4 | no | no | yes | yes | yes | yes |
| Static default on BR1 only | 2 / 4 | no | no | yes | no | yes | no |
| Wrong end of the link | 2 / 4 | no | no | yes | no | yes | no |
| Wrong interface | 2 / 4 | no | no | yes | no | no | no |
| Solved, but noisy | 4 / 4 | yes | yes | yes | yes | no | yes |
| Over-correction | 1 / 4 | no | no | yes | no | no | no |

What the matrix shows:

- **Adjacency** alone catches two of the four false 4 / 4s: the re-enabled carrier (BR1's only neighbor is 1.1.1.1) and the static routes (no BR1–BR2 neighbor).
- **After reload** catches *Not saved*. A plain "startup equals running" check would also catch it, but it needs one device. `LabBuilder.Valid` requires two different devices per goal, so the reload form fits today's `LabGoal` shape and the plain form does not.
- **Passive** is the only check that catches *Solved, but noisy*.
- **Link down** and **OSPF route** each catch one case that Adjacency already catches. OSPF route does **not** catch the re-enabled carrier: with the cable back, BR1 learns HQ's networks through Gi0/0.
- **Lease** passes exactly when the repair goal passes. It adds nothing for this lab.

Adjacency, After reload and Passive together leave no variant at 4 / 4 that the answer key marks down.

## Ranked goal types

Ranked by false 4 / 4s caught here, then by build cost and reuse. Every type keeps today's `LabGoal(Kind, Source, Target)` with two device IDs, so none needs a new field. Each one would be appended to `GoalKind`, following the compatibility rules in the [DNS-result goal design](dns-result-goal.md).

| Rank | Goal kind (working name) | Reads as | Source / Target | Catches here | Core state it reads | Reuse |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | `OspfAdjacency` | *BR1-RTR is an OSPF neighbor of BR2-RTR* | Router / router | Carrier re-enabled, static routes | `Ospf.For(source).Neighbors` | Any OSPF lab where the fix is an adjacency (passive, timers, subnet, area mismatch) |
| 2 | `ReachIPv4AfterReload` | *BR1-PC01 reaches HQ-SRV01 after reload* | Host / host | Not saved | `StartupConfiguration.Reload` on a copy, then the `ReachIPv4` check | Every router or switch lab with a "save your work" rule |
| 3 | `OspfPassiveToward` | *BR2-RTR keeps OSPF passive toward BR2-PC01* | Router / host | Solved, but noisy | `Ospf.For(source).Interfaces` | OSPF design-kept rules; a guard against over-correction |
| 4 | `LinkDown` | *HQ-RTR to BR1-RTR stays disconnected* | Device / device | Carrier re-enabled (also rank 1) | `Link.Enabled` | Outage tickets with a "leave the fault in place" rule. Cheapest to build. |
| 5 | `OspfRouteTo` | *BR1-RTR learns HQ-SRV01's network from OSPF* | Router / host | Static routes (also rank 1) | `Ospf.For(source).Routes` and `Device.Routes` | "No static routes" rules in labs without a single adjacency to name |
| 6 | `DhcpLease` | *BR1-PC01 gets a lease from HQ-SRV01* | Host / server | None here | DHCP simulation (renew on a copy) | The DHCP relay lab, where reachability and leasing can differ |

Notes for whoever builds them:

- Grade must stay read-only. Rank 2 and rank 6 change state, so they work on a copy, the same way `EnterpriseCapstoneGrading` reopens a lab through a file.
- Ranks 1, 3 and 5 depend on the OSPF simulator's scope: single area 0, no timers, DR/BDR or LSAs (see the summary on the `Ospf` class).
- Rank 2 reloads every device that has a startup-config. A device that was never saved keeps its running state, as it would on reload today.
- Each new kind also needs a `Check` rule for compatible devices, a `Describe` string and a Lab Builder picker. The picker is WPF work and belongs to the Windows lane.

## What stays manual

- **Written hand-ins** (rubric 1, 2 and 8): the symptoms, the one-sentence cause and the post-repair trace. These test reasoning, not state.
- **Router IDs and the OSPF process number** (part of rubric 7): no saved variant changes them, so no goal is ranked for them. Add one only if a variant shows the need.

## Not in scope

- A new grading engine, scoring weights or partial credit.
- BGP, SD-WAN, multi-area OSPF or any new protocol.
- Changes to the capstone lab file, its goals, the ticket or the answer key.
