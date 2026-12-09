# Classroom lab catalog (authors and instructors)

This catalog is for authors and instructors. It links learner handouts and instructor answer keys side by side, so **don't give this page to learners**. Give them only the files in the *Learner files* column.

Every link below points to a file that is on `main`. Work that is planned or still in review is listed under [Pending](#pending-not-yet-shipped), without links. The test `lab catalog: every shipped lab links existing files and opens at the grade it lists` opens each lab file in the first table and checks that it is a valid Lab Builder export with the listed number of goals and the listed grade at start. Each lab's own test checks the solved grade. It also checks that every local link on this page points to a file that exists, and that no learner handout links to `docs/instructor/`.

## Shipped classroom labs

Open each lab file with **Open** in EITS, then choose **No Hints** or **Guided** in Lab Builder. *Grade at start* is what **Grade** shows before the learner changes anything. *Solved* is the grade once every graded fault is repaired. Times are author estimates for one learner working alone, and include the written hand-in.

| Lab | Learner files | Instructor key | Grade at start | Solved | Time | Prerequisites | Hand-marked |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Tutorial 12 starter: small-office routing | [Tutorial 12](../tutorials/12-small-office-routing-lab.md), [small-office-routing-starter.eits.json](../labs/small-office-routing-starter.eits.json) | [Tutorial 12 answer key](12-small-office-routing-answer-key.md) | 1 / 2 | 2 / 2 | 25 min (Parts C–E) | [Tutorial 01](../tutorials/01-routing-lab.md), [free build A–C](../tutorials/08-free-build.md), [Routers → OSPF](../user-guide/routers.md#ospf) | Most of the 20-point checklist: the diagnosis, the OSPF evidence and the `tracert` explanation |
| Capstone ticket: WAN outage failover | [Capstone failover ticket](../labs/capstone-failover-ticket.md), [evidence worksheet](../labs/capstone-failover-worksheet.md), [enterprise-capstone-failover.eits.json](../labs/enterprise-capstone-failover.eits.json) | [Capstone failover answer key](capstone-failover-answer-key.md) | 2 / 4 | 4 / 4 | 40 min | Tutorial 12, the [capstone baseline](../labs/README.md#enterprise-capstone-baseline), [tracert](../user-guide/troubleshooting-tools.md#tracert) | Carrier cable left down, saved configs, written root cause (20-point rubric) |
| DHCP relay across two VLANs | [DHCP relay lab](../labs/dhcp-relay-lab.md), [dhcp-relay-two-vlan.eits.json](../labs/dhcp-relay-two-vlan.eits.json) | [DHCP relay answer key](dhcp-relay-answer-key.md) | 1 / 3 | 3 / 3 | 25 min | [Tutorial 02](../tutorials/02-dns-dhcp-lab.md), [free build D](../tutorials/08-free-build.md), [Routers → DHCP relay](../user-guide/routers.md#dhcp-relay) | Scope, lease source and saved config (10-point rubric) |
| DNS or connectivity? | [DNS or connectivity lab](../labs/dns-or-connectivity-lab.md), [dns-or-connectivity.eits.json](../labs/dns-or-connectivity.eits.json) | [DNS or connectivity answer key](dns-or-connectivity-answer-key.md) | 1 / 3 | 3 / 3 | 25 min | [Tutorial 02](../tutorials/02-dns-dhcp-lab.md), [Tutorial 06](../tutorials/06-dns-outage-lab.md), [Troubleshooting tools](../user-guide/troubleshooting-tools.md) | The DNS repair (name resolution is not a goal type yet), the layer diagnosis per PC (10-point rubric) |
| IPv4 addressing and a duplicate address | [IPv4 duplicate-address lab](../labs/ipv4-duplicate-address-lab.md), [ipv4-duplicate-address.eits.json](../labs/ipv4-duplicate-address.eits.json) | [IPv4 duplicate-address answer key](ipv4-duplicate-address-answer-key.md) | 1 / 4 | 4 / 4 | 30 min | [free build A](../tutorials/08-free-build.md), [Tutorial 01](../tutorials/01-routing-lab.md), [Address Plan](../user-guide/troubleshooting-tools.md#address-plan) | The address plan: printer kept at `.50`, PCs in their range, /24 (variants in the key), the evidence table and the PC03 subnet working |
| VLAN trunk troubleshooting | [VLAN trunk lab](../labs/vlan-trunk-lab.md), [vlan-trunk-floor-switch.eits.json](../labs/vlan-trunk-floor-switch.eits.json) | [VLAN trunk rubric](vlan-trunk-rubric.md) | 1 / 5 | 5 / 5 | 30 min | [Switches and VLANs](../user-guide/switches-and-vlans.md), [free build B and C](../tutorials/08-free-build.md), [Tutorial 07](../tutorials/07-branch-outage-lab.md) | Both switches' saved startup-config and a reload (reopening is not proof), nothing else changed, and the written native VLAN answer (not simulated); 20-point rubric |
| LACP member failure and recovery | [LACP member failure lab](../labs/lacp-member-failure-lab.md), [lacp-member-failure.eits.json](../labs/lacp-member-failure.eits.json) | [LACP member failure rubric](lacp-member-failure-rubric.md) | 0 / 2 | 2 / 2 | 35 min | [Switches and VLANs → EtherChannel and LACP](../user-guide/switches-and-vlans.md#etherchannel-and-lacp), [Rapid Spanning Tree](../user-guide/switches-and-vlans.md#rapid-spanning-tree) | Bundle flags and capacity in every phase, ACC-SW02's `Po1` root-port cost, ACC-SW02's saved startup-config and a reload (reopening is not proof), CORE-SW01 unchanged, written answers; 20-point rubric |

**Grade is not the whole mark.** In every lab, some evidence can only be checked by hand. The *Hand-marked* column lists it, and each answer key explains what **Grade** cannot see. The DNS lab has a known false pass: a learner who fixes only HR-PC01 reaches 3 / 3 while ACC-PC01 still can't resolve names. Mark the DNS repair by hand until a DNS-result goal ships (see Pending).

## Author resources (not for learners)

| File | Purpose | Grade at start |
| --- | --- | --- |
| [enterprise-capstone-baseline.eits.json](../labs/enterprise-capstone-baseline.eits.json) | The known-good HQ and two-branch network that capstone tickets are built from. See [Lab files → Enterprise capstone baseline](../labs/README.md#enterprise-capstone-baseline). | 4 / 4. Lab Builder will not export a learner copy until an author adds a fault. |
| [Lab Builder tutorial](../tutorials/09-lab-builder.md) | How to write goals and hints, and how to export with hints. | — |

The built-in labs (Tutorials 00–07 and 11) open from buttons in the app and are graded by their own objectives. They are listed in the [tutorial index](../tutorials/README.md), not here.

## Pending (not yet shipped)

These are not on `main`. Don't hand them out, and don't link them until they merge.

| Item | Status | What it adds |
| --- | --- | --- |
| DNS-result grading goal | Design and Core implementation queued | A Lab Builder goal that checks a name resolves to the expected address. It would close the DNS lab's false pass. |
| Seeded fault generator | Draft PR, Core only, no UI | Generates per-learner fault variants from a seed. Not usable from the app yet. |

## Keeping this catalog current

- When a lab merges, move its row from *Pending* to *Shipped*. Fill in the grade at start and the solved grade from **Grade**, not from memory. The catalog test checks the grade at start and the goal count.
- Keep answer keys under `docs/instructor/`. A learner handout must never link to an answer key or to this page.
- If you change a lab file, re-export it from Lab Builder and update its row and the [lab files list](../labs/README.md).
