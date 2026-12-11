# Author card: the three capstone goal kinds

For lab authors. It covers the read-only goal kinds added in #193; the full spec and the evidence are in [Capstone goal checks](../developer/capstone-goal-checks.md#compatibility-matrix).

| Goal kind in the file | Grade line |
| --- | --- |
| `OspfAdjacency` | *A has a FULL OSPF neighbor B* |
| `ReachIPv4AfterReload` | *A reaches B over IPv4 after saved configs reload* |
| `OspfPassiveToward` | *A keeps OSPF passive toward B* |

**How you get them into a lab.** The desktop's Lab Builder goal list doesn't offer them yet: it lists IPv4 reachability, IPv6 reachability and Domain membership only. A lab only uses them if it was built outside the desktop, for example with `LabBuilder.Apply` in `Eits.Core`. No shipped lab uses them, including the capstone.

## What older EITS builds do

Tested with one older reader only: `Eits.Core` from `main` at `15addb5`, the commit before these kinds, on Linux (see the [compatibility matrix](../developer/capstone-goal-checks.md#compatibility-matrix)). No other older build, and no Windows desktop, was run.

- **That reader refused them.** It refused to open each lab containing one of the three kinds, with *Unsupported GoalKind value.* It didn't open the lab with the goal dropped, and didn't grade it wrongly. The file on disk wasn't changed. Builds older than `ResolveName` use the same strict reading, so they're expected to refuse too, but none was run.
- **Goal compatibility only.** Adding these kinds doesn't change how the older goals are saved: a lab with only the older goal kinds saves byte-identical, and the tested reader opened the shipped labs and such files. This says nothing about other settings. An older build can still refuse a lab for any other setting or goal it doesn't support, for example NTP, Syslog or SNMP, or the DNS name goal on a build from before it.
- **Removing them removes the trace.** If you remove the new goals again, the saved file holds no sign of them. Whether a given older build then opens it depends on the lab's other settings.

## When to stick to the older kinds

Use only the desktop's kinds (IPv4 reachability, IPv6 reachability, Domain membership) when any of these apply:

- a learner or classroom PC might run an EITS build from before #193;
- you can't confirm which build every learner has;
- the check you want can be made by hand with the rubric. The [answer key's candidate checks](capstone-failover-answer-key.md#candidate-grade-checks-piloted-not-in-the-shipped-lab) show which rubric items each kind would cover, and which stay manual.

Use the new kinds only when every learner is on a build that includes #193, and the class has reviewed what each check proves.

## Keep the original file

- **Before adding a new kind, copy the lab file** and keep the copy unchanged. Then edit the copy. EITS has no **Save As**, so **File → Save** overwrites whichever file you opened.
- **Name the copy** so it's clear which build it needs, for example `…-needs-capstone-goals.eits.json`.
- **Record the SHA-256** of the original (`Get-FileHash` on Windows, `sha256sum` elsewhere) with the commit you took it from, as for the [capstone master copy](capstone-failover-answer-key.md#resetting-for-the-next-student).
- **To go back,** use the original file. Don't hand-edit a learner's saved file to remove the goals.
