# Instructor answer key: IPv4 addressing and a duplicate address

For the [classroom lab](../labs/ipv4-duplicate-address-lab.md) and its lab file, [ipv4-duplicate-address.eits.json](../labs/ipv4-duplicate-address.eits.json). Don't share this page with learners.

Every output quoted below was captured from EITS on `main` and is checked by the test `IPv4 duplicate-address lab: checked baseline, Address Plan warnings, both fixes, variants and save/reopen`.

## The two faults

| PC | Configured | Should be | Fault |
| --- | --- | --- | --- |
| PC02 | `10.10.10.50/24`, GW `10.10.10.1` | `10.10.10.22/24` | Given the printer's reserved address |
| PC03 | `10.10.10.23/28`, GW `10.10.10.1` | `10.10.10.23/24` | Mask typed as /28 (255.255.255.240) |

**Fix:** set PC02 to `10.10.10.22`, and set PC03's prefix to `24`. Nothing else changes.

## Checked baseline (at start)

**Address Plan warnings**, exactly three:

```text
Duplicate IPv4 10.10.10.50 on one broadcast domain: PC02 Ethernet and PRN01 Ethernet.
PC03 Ethernet: gateway 10.10.10.1 is not a usable address in 10.10.10.16/28.
Overlapping IPv4 definitions: 10.10.10.0/24 and 10.10.10.16/28. Check masks and whether these networks are meant to be separate.
```

**Commands** (first line of each result):

| Command | Result |
| --- | --- |
| `PC01> ping 10.10.20.10` | `PASS  SRV01 replied from 10.10.20.10.` (the healthy reference) |
| `PC01> ping 10.10.10.50` | `FAIL  PC01: ARP for 10.10.10.50 found duplicate addresses.` |
| `PC02> ipconfig` | `Interface 1  IPv4 10.10.10.50/24  GW 10.10.10.1 \| IPv6 /64  GW  \| DNS` |
| `PC02> ping 10.10.20.10` | `FAIL  Reply failed: RTR01: ARP for 10.10.10.50 found duplicate addresses.` |
| `PC03> ipconfig` | `Interface 1  IPv4 10.10.10.23/28  GW 10.10.10.1 \| IPv6 /64  GW  \| DNS` |
| `PC03> ping 10.10.20.10` | `FAIL  PC03 has no usable IPv4 address or route.` |
| `PC03> ping 10.10.10.1` | `FAIL  PC03 has no usable IPv4 address or route.` |
| `PC03> ping 10.10.10.21` | `PASS  PC01 replied from 10.10.10.21.` |
| `PC03> ping 10.10.10.50` | `FAIL  PC03 has no usable IPv4 address or route.` |

**Grade:** `1 / 4`. Only *PC01 reaches SRV01* passes.

### Model answers to step 3

1. Two devices answer ARP for 10.10.10.50, PC02 and PRN01. PC01 can't tell which MAC address is the printer, so the frame never leaves. The fault is on PC02, not PC01.
2. PC02's request reaches SRV01. The reply comes back to RTR01, which must ARP for 10.10.10.50 on the office LAN to deliver it, and finds two answers. RTR01 reports the failure.
3. 10.10.10.23/28 is in network `10.10.10.16`, broadcast `10.10.10.31`, usable `.17`–`.30`. PC01 (`.21`) is inside that range, so it is on-link and answers. The gateway `.1` and the printer `.50` are outside, and PC03 has no on-link route to its own gateway, so nothing off its /28 is reachable.

## What Grade checks, and what it cannot

| Grade line | At start | Solved | Proves | Does **not** prove |
| --- | --- | --- | --- | --- |
| PC01 reaches SRV01 over IPv4 | PASS | PASS | The reference PC and routing still work | — |
| PC01 reaches PRN01 over IPv4 | TODO | PASS | Only one device answers for 10.10.10.50 | **That the printer kept its reserved address.** Moving PRN01 instead of PC02 also passes. |
| PC02 reaches SRV01 over IPv4 | TODO | PASS | PC02 has a unique, routable address | That the address follows the plan (.20–.49) |
| PC03 reaches SRV01 over IPv4 | TODO | PASS | PC03 can reach its gateway and beyond | That the prefix is exactly /24 |

**Grade** gives `4 / 4` when solved. The plan checks are marked by hand: an empty **Address Plan** warning list, PRN01 still at `.50`, PC02 at `.22`, and PC03 at `/24`.

## Rubric (10 points)

| # | Pts | Objective | Evidence | Grade covers it? |
| --- | --- | --- | --- | --- |
| 1 | 2 | Evidence before changes | The step 2 table, with the three Address Plan warnings and the exact ping errors | **No: manual evidence** |
| 2 | 2 | Duplicate explained | Answers 1 and 2: two ARP answers; RTR01 fails on the reply | **No: manual evidence** |
| 3 | 2 | Mask explained | Answer 3: network `.16`, broadcast `.31`, usable `.17`–`.30`, gateway outside | **No: manual evidence** |
| 4 | 2 | PC02 fixed to plan | `10.10.10.22/24`, PRN01 unchanged at `.50` | Reachability only; check the addresses by hand |
| 5 | 1 | PC03 fixed to plan | `/24`, address and gateway unchanged | Reachability only; check the prefix by hand |
| 6 | 1 | Clean plan, survives reopen | No Address Plan warnings after reopening the submitted file | **No: manual evidence** |

## Variants

Each row is a learner file that the test builds and grades.

| What the learner did | Grade | Telling evidence | Mark |
| --- | --- | --- | --- |
| **Both fixed to plan** | 4 / 4 | No warnings | 10 |
| PC02 only | 3 / 4 | PC03 warnings remain | Lose items 5 and 6 |
| PC03 only | 2 / 4 | Duplicate warning remains | Lose items 4 and 6 |
| PC02 set to `.21` (PC01's address) | 1 / 4 (`---P`) | `Duplicate IPv4 10.10.10.21 … PC01 Ethernet and PC02 Ethernet.` PC01 now fails too | Item 4 scores 0 |
| **PRN01 moved** to `.51` instead of PC02 | **4 / 4** | No warnings, but PRN01 isn't at its reserved `.50` | Rule broken: item 4 scores 0 |
| PC02 set to `.15` | 4 / 4 | No warnings, but `.15` is reserved for network equipment | Item 4 loses 1 point |
| PC03 gateway changed to `.17` instead of the mask | 3 / 4 | `FAIL  PC03: ARP for 10.10.10.17 got no reply.` | Wrong layer: items 3 and 5 score 0 |
| PC03 prefix set to `/16` | 3 / 4 | `FAIL  PC03: ARP for 10.10.20.10 got no reply.` SRV01 now looks on-link, and Address Plan warns `Overlapping IPv4 definitions: 10.10.0.0/16 and 10.10.10.0/24.` | Item 5 scores 0 |

## Hints

The shipped file is a **Guided** export with five hints: open Address Plan first; ping the printer and read the ARP error; compare `ipconfig` with the plan; work out PC03's subnet; recheck after each fix and leave the printer alone.

Choosing **No Hints** in the hint selector only hides them; the hint text is still in the file. For a class with no hint text at all, open your master in Lab Builder and use **Export without hints**. That writes a separate learner file without the hints. Hand that out instead. Both files grade the same way.

Learners are told to copy the file and work in the copy, because EITS has no **Save As** and **Save** overwrites the opened file. Mark the copy they hand in.

## Resetting

Keep a master copy of `ipv4-duplicate-address.eits.json`. Before each class, check its SHA-256 against the repository copy at the commit you took it from (`Get-FileHash` on Windows, `sha256sum` elsewhere). Hand out copies, never the master.
