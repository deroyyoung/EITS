# Instructor answer key: Tutorial 12, small-office routing

**Instructor material.** This page is in the public repository; don’t distribute it or a solved lab file with an assessment. The learner material is [Tutorial 12](../tutorials/12-small-office-routing-lab.md) and the [starter lab](../labs/small-office-routing-starter.eits.json). Neither contains this key.

Every output quoted here was produced by EITS from the starter file. The test `Tutorial 12 starter lab opens with the link fault, survives save/reopen and grades the NAT goal` checks the Grade results quoted below, including the two shortcuts that wrongly pass.

## The fault and the fix in one paragraph

The starter file has the RTR01–RTR03 cable disconnected (RTR01 Gi0/1 – RTR03 Gi0/0, `10.0.13.0/30`). OSPF reroutes the office through RTR02, so users notice nothing except an extra hop. The fix is to reconnect that cable in the cable inspector. No router command is needed or correct. The second task is static NAT on RTR01: `ip nat inside` on Gi0/0 **and** Gi0/1, `ip nat outside` on Gi0/2, and `ip nat inside source static 10.3.30.10 203.0.113.10`. SRV01 must keep **no gateway**.

## What Grade checks, and what it cannot

| Grade line | At start | Solved | What it proves | What it does **not** prove |
| --- | --- | --- | --- | --- |
| `PC01 reaches SRV01 over IPv4` | `TODO` | `PASS` | PC01's ping gets an answer from SRV01 | That NAT did it: giving SRV01 a gateway also passes. That the link was repaired: NAT alone passes with the cable still down. |
| `PC02 reaches RTR01 over IPv4` | `PASS` | `PASS` | Office routing still works | Anything about the fault. It is a guard and only turns `TODO` if routing breaks, for example `no router ospf 1` on RTR03. |

So **`2 / 2 objectives met` is necessary but not sufficient.** It can come from the right answer, from a NAT-only answer that never fixed the link, or from the SRV01-gateway shortcut. Always check items 6, 7 and 9 below by hand.

## Marking guide, item by item

Item numbers match the [grading checklist](../tutorials/12-small-office-routing-lab.md#grading-checklist). For the starter version, treat items 1–2 as setup credit. For item 3, ask learners to identify the healthy baseline in Tutorial 12, Part B. The starter opens with the fault in place, not with all links up.

| # | Pts | Model answer / evidence | How to verify in the learner's file | Grade? |
| --- | --- | --- | --- | --- |
| 1 | 2 | All ports `up/up` with peers RTR01/RTR02/SW01 on RTR03 | RTR03 `show ip interface brief` | No |
| 2 | 2 | Two `FULL` neighbors on every router. `PASSIVE` on RTR01 Gi0/2 and RTR03 Gi0/2 | `show ip ospf neighbor`, `show ip ospf interface brief` | No |
| 3 | 1 | `O  203.0.113.0/24 [110/2] via 10.0.13.1, Gi0/0` and a two-hop trace | Learner's notes | No |
| 4 | 3 | *"The RTR01–RTR03 link (RTR01 Gi0/1 – RTR03 Gi0/0, 10.0.13.0/30) is physically down. OSPF lost the 1.1.1.1–3.3.3.3 adjacency and rerouted through RTR02 (cost 2 → 3). Service continues with one extra hop."* | Written answer. Full marks need the link, both port names or the subnet, and "physical"/cable, not "shutdown" or "OSPF misconfigured" | No |
| 5 | 2 | Cites all three: PC trace with `10.0.23.1` at hop 2; RTR03 neighbors only `2.2.2.2`; `[110/3] via 10.0.23.1` | Written answer | No |
| 6 | 3 | After repair: RTR03 lists `1.1.1.1` and `2.2.2.2` as `FULL`; `O  203.0.113.0/24 [110/2] via 10.0.13.1, Gi0/0`; PC01 `tracert 203.0.113.1` shows 2 hops | Open the file: the RTR01–RTR03 cable must be solid. Run the three commands | **No.** Grade passes with the cable still down. |
| 7 | 2 | `show ip nat translations` on RTR01: `---  203.0.113.10      10.3.30.10 …`, `Inside interfaces: Gi0/0, Gi0/1`, `Outside interfaces: Gi0/2`. SRV01 **Configure** gateway empty | Run it; select SRV01 | Partly |
| 8 | 1 | PC01 `tracert 203.0.113.50`: hops `10.3.30.1`, `10.0.13.1`, `203.0.113.50`, `Trace complete.` | Run it | Partly |
| 9 | 2 | PC02 `tracert -h 4 203.0.113.50`: hops 1–2 answer, 3–4 `Request timed out.` Explanation: SRV01 has no route to `10.3.30.11`; PC01 works only because RTR01 makes its source `203.0.113.10`, which is on SRV01's own subnet | Run it; read the explanation | **No.** Goals cannot require a failure. |
| 10 | 1 | SRV01 `tracert 203.0.113.10`: `203.0.113.1`, `10.0.13.2`, `203.0.113.10`; note `Hop 3: PC01 is the destination` | Run it | **No.** Goals ping PC01's own address. |
| 11 | 1 | E6: with the cable down again, PC01's trace is 4 hops via `10.0.23.1`, `10.0.12.1`. Or E7: the same 3-hop trace after reopening | Run E6 yourself (then reconnect), or check the reopened file | No |

### Other valid answers (full marks)

- **A different global address**, such as `203.0.113.20`. Use an unused host address on `203.0.113.0/24`, excluding `.1` (RTR01) and `.50` (SRV01). Grade passes, and SRV01's `tracert` must use the learner's address. Item 10's expected trace changes only in the last hop.
- **NAT configured before the cable was repaired.** The order doesn't matter, as long as both Gi0/0 and Gi0/1 are inside.
- **Diagnosis wording** that names the subnet `10.0.13.0/30` instead of port names, or "RTR01 Gi0/1 down/down" seen from RTR01's side.

### Shortcuts and partial answers (deduct)

| What you see | Why it is wrong | Effect on Grade | Deduct |
| --- | --- | --- | --- |
| SRV01 has gateway `203.0.113.1` | In this topology, adding a gateway gives SRV01 a return path to the private subnet without NAT | `PC01 reaches SRV01` passes without NAT | Items 7–9 score 0 |
| RTR01–RTR03 cable still dashed, NAT correct | The fault was never fixed | `2 / 2` | Item 6 scores 0; score the written diagnosis separately in item 4 |
| Only Gi0/1 is `ip nat inside` | Works with the link up, but PC01 loses the server when traffic comes in through RTR02 (`FAIL  Reply failed: SRV01 has no route to 10.3.30.10.`) | `2 / 2` once the link is repaired; `TODO` while it is down | Item 7: 1 of 2; item 11 (E6) fails |
| A static route on RTR03, e.g. `ip route 203.0.113.0 255.255.255.0 10.0.13.1` | It replaces the `O … [110/2]` route with `S  203.0.113.0/24 via 10.0.13.1`. OSPF is hidden, though EITS still fails over when the link drops | No effect | Item 6 scores 0 (the required `O` route is absent) |
| `shutdown` / `no shutdown` typed on RTR01 Gi0/1 or RTR03 Gi0/0 | The cable is the fault; interface commands can't plug it back in | No effect; the link stays `down/down` | Item 4 loses credit only if the diagnosis misidentifies the fault |
| `no router ospf 1` on any router, or missing `network` statements | Breaks the routing the lab is about | `PC02 reaches RTR01` can turn `TODO` | Items 2 and 6 score 0 |

## Hints

The starter file carries five hints, smallest nudge first. Hint 5 gives the NAT commands. For an assessed run, tell learners to stay on **No Hints**: both modes grade the same, and EITS does not record which hints were revealed. If you need a file with no hint text at all, open the starter, choose **Practice lab → Lab Builder → Export without hints**, and hand out that export instead.

## Resetting for the next student

**Open** followed by **Save** overwrites the file that was opened. A learner who saves therefore changes the starter itself, including the repaired cable, NAT and an event log of their commands.

1. Keep a master copy in a folder learners can't write to, and give each learner their own copy, for example `small-office-<name>.eits.json`.
2. Check the master before each class. Its SHA-256 should match the file in this repository, at the commit you took it from: `Get-FileHash .\small-office-routing-starter.eits.json` on Windows, or `sha256sum` elsewhere. If you re-export or edit the master, compute a new hash and record it.
3. To reset a machine, delete the learner's copy and copy the master again. Don't try to "un-solve" a saved file. Reconnecting cables and removing NAT by hand leaves their event log and any stray settings behind.
4. A fresh copy opens with `1 / 2 objectives met`, a dashed RTR01–RTR03 cable and `No static NAT entries.` in RTR01's `show ip nat translations`. If any of these differ, it isn't a clean copy.
5. Collect submissions as the learner's saved copy plus their written diagnosis (items 4, 5 and 9). Mark the saved file with the [marking guide](#marking-guide-item-by-item). Items 6, 7, 9 and 10 can be re-run from the file in about three minutes.
