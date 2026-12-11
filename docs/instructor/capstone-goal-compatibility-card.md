# Author card: the three capstone goal kinds

For lab authors. It covers the read-only goal kinds added in #193; the full spec and the evidence are in [Capstone goal checks](../developer/capstone-goal-checks.md#compatibility-matrix).

| Goal kind in the file | Grade line |
| --- | --- |
| `OspfAdjacency` | *A has a FULL OSPF neighbor B* |
| `ReachIPv4AfterReload` | *A reaches B over IPv4 after saved configs reload* |
| `OspfPassiveToward` | *A keeps OSPF passive toward B* |

**How you get them into a lab.** The desktop's Lab Builder goal list doesn't offer them yet: it lists IPv4 reachability, IPv6 reachability and Domain membership only. A lab only uses them if it was built outside the desktop, for example with `LabBuilder.Apply` in `Eits.Core`. No shipped lab uses them, including the capstone.

## What older EITS builds do

- **They refuse it.** An EITS build from before these kinds refuses to open any lab that contains one, with *Unsupported GoalKind value.* It never opens the lab with the goal dropped, and never grades it wrongly. The file on disk isn't changed.
- **Labs without them are unaffected.** A lab that uses only the older kinds saves exactly as before, and older builds open it.
- **Removing them makes the lab readable again.** If you remove the new goals again, the saved file has no trace of them and older builds open it again.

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
