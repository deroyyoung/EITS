# Lab files

Ready-made lab files you can load with **Open** in EITS. They are only in this repository; the installer does not include them.

| File | Tutorial | Starts at | Grade |
| --- | --- | --- | --- |
| [small-office-routing-starter.eits.json](small-office-routing-starter.eits.json) | [12: Small-office routing](../tutorials/12-small-office-routing-lab.md#starter-lab-skip-the-build) | Part C, with the RTR01–RTR03 cable disconnected and no NAT yet | 2 Lab Builder goals: 1 / 2 at the start, 2 / 2 when solved. The rest of the checklist is marked by hand. |
| [dns-or-connectivity.eits.json](dns-or-connectivity.eits.json) | [Classroom lab: DNS or connectivity?](dns-or-connectivity-lab.md) | Two PCs cannot open the intranet by name: one DNS client fault, one gateway fault | 3 Lab Builder goals: 1 / 3 at the start, 3 / 3 when solved. Name resolution is not a goal type, so the DNS repair is checked by hand. |

Each file was exported with **Lab Builder → Export with hints** from a topology built with the tutorial's commands. Learners choose **No Hints** or **Guided**. The test `Tutorial 12 starter lab opens with the link fault, survives save/reopen and grades the NAT goal` loads the file and checks the fault, save and reopen, the grade before and after the fix, and the grader's limits.

If you edit a file, re-export it from Lab Builder rather than hand-editing the JSON, and run the tests.

**Instructors:** See the [Tutorial 12 answer key](../instructor/12-small-office-routing-answer-key.md) and the [DNS or connectivity answer key](../instructor/dns-or-connectivity-answer-key.md) for marking and reset instructions.
