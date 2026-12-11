# First Steps: observer run sheet

**Status: prepared, not run.** No uncoached First Steps run has been observed with this sheet. Don't record it as run, and copy it to the release record before filling anything in.

One page for the person watching an uncoached First Steps run. It doesn't replace the [uncoached classroom acceptance](uncoached-classroom-acceptance.md) page. Record results in that page's [observer scorecard](uncoached-classroom-acceptance.md#first-steps-observer-scorecard), and any friction in the [friction report](friction-report-template.md). Don't contact or recruit a learner on the project's behalf. The person running the class arranges the session.

## Before the learner arrives

- [ ] **Fresh profile.** Use a Windows account that has never run EITS. There should be no `%LOCALAPPDATA%\EITS` folder (tour and Appearance settings), no EITS install, and no `.eits.json` files in Documents.
- [ ] **Installer.** You have the exact installer, and its SHA-256 matches `SHA256SUMS.txt` from the same build. Note the source commit and the hash on the scorecard.
- [ ] **Handout.** Print only the [learner handout box](uncoached-classroom-acceptance.md#first-steps-learner-handout). Don't hand over Tutorial 11, the scorecard or the expected results.
- [ ] **Your sheet.** The scorecard is copied into the release record (not this repository), with the learner code, date, Windows build, display scale and input type filled in. Use a code, never a name.
- [ ] **Timer.** A clock or stopwatch is ready. Screen recording only if the learner agrees and the class allows it. Keep any recording out of the repository.

## What you can say

| When | Say | Don't |
| --- | --- | --- |
| At the start | Read the handout aloud once. *"Please think out loud. I can't help with the task, but you can stop at any time."* | Explain the tour, the DEVICES rail, or what "Grade" means |
| The learner asks how to do something | *"I can't help with that during the session. Do whatever you'd do on your own."* | Point, nod, or say "nearly" or "try the menu" |
| The learner goes quiet | *"What are you looking for right now?"* (at most once per step) | Suggest where to look |
| Something technical breaks (crash, installer error, no window) | *"Let's pause."* Note the time and the error text. | Fix it silently and carry on |
| The learner asks whether they've finished | *"What does EITS tell you?"* | Confirm or deny |

Using EITS's own **Help** menu or the published guides is allowed and isn't outside help. Note it under *How they got there*.

## When to stop

Stop the run, mark the scorecard, and thank the learner when any of these happens:

- The learner has the lab at **Passed, 4/4**, has saved it, reopened EITS and reopened the lab. That's the end of the task.
- The learner says they want to stop.
- **20 minutes** have passed since EITS first opened. First Steps is a five-minute lab, so record where they reached.
- A technical failure that the learner can't get past, such as a crash or an install that won't complete. Record it as a product blocker, not as learner friction.
- The learner seems distressed or frustrated in a way the session isn't worth. Stop, regardless of progress.

## What counts as uncoached

**Accepted (uncoached)** means all of the following:

- The learner reached **Passed, 4/4**.
- They saved, closed and reopened the lab, and it still showed **4/4**.
- Nobody else gave help of any kind: no answers, pointing, hints, demonstrations, or "you're close".
- Using EITS's **Help** menu, the tour, the User Guide or the published tutorials is fine.

**Not yet accepted** means any outside help at any step, even if the learner reaches **4/4**. Record the step and exactly what was said. A team member, an automated run, or a learner who has seen EITS before can't produce an accepted run.

## Afterwards

- [ ] Fill in the scorecard summary: time to first friction, the first stalled step, help needed, the tour outcome, the result.
- [ ] Write one [friction report](friction-report-template.md) for each point of friction, with no names or school details.
- [ ] Store any screenshots and the saved lab's SHA-256 with the release record, not in this repository.
- [ ] Delete the test Windows profile, or reset it, before the next learner.
