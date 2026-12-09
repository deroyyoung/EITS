# EITS 1.0: uncoached classroom acceptance

Use an exact release-candidate installer on a disposable Windows profile with no EITS settings or saved labs. Record the commit, installer SHA-256, Windows version, display scale and keyboard or pointer use. Give the learner the three assignments below, the installer, and the [routing starter file](../labs/small-office-routing-starter.eits.json). Allow only the app or its published guides as help. No live coaching: log the first point of friction and let the learner choose how to proceed. Use fictional lab credentials only. Start each assignment with a fresh lab; do not distribute a solved state.

| Assignment given to the learner | Observer checks (do not show the checks during the attempt) |
| --- | --- |
| Install EITS and complete [First Steps](../tutorials/11-first-steps-lab.md). Save and reopen your lab. | Learner can get to First Steps from first launch or Help → Start Here, add and configure PC02, use the Console, and earn **4/4** with the exact PC02 reply. Reopening preserves topology and score. |
| Open the [small-office ticket](../tutorials/12-small-office-routing-lab.md) starter. Diagnose the extra hop, recover the original path, and prove the static mapping works. | Initial Grade is **1/2**. Learner shows the failed link and backup route, restores the direct OSPF path, and explains why the unmapped client still fails. Check inbound mapping and save/reopen evidence against Tutorial 12's manual checklist; **2/2** alone is not a pass. |
| Give the Sales employee their [mapped S: drive](../tutorials/03-drive-lab.md). Show that Accounting does not get it. | Correct domain sign-in, both Read permission lists, and the Sales OU mapping produce **5/5** with **S:** readable after a fresh sign-in. Accounting sees no mapping; switching back works. A legacy `DriveMap=S` policy is not evidence of an accessible mapped drive. |

## First Steps: learner handout

Print or paste only this box for the learner. Do not add the observer checks, the tutorial steps or the expected grade.

> **Your task.** Install EITS with the installer you were given and open it. Complete the **First Steps** lab until EITS says you have passed. Then save your lab, close EITS, open it again and reopen your saved lab.
>
> You may use anything inside EITS, including its **Help** menu, and the published guides. Please don't ask anyone for help while you work. If you get stuck, say out loud what you are looking for and keep going in whatever way you choose. You can stop at any time.
>
> The network inside EITS is simulated: it never contacts real computers or networks. Installing EITS and saving a lab do create files on this computer.

## First Steps: what is already verified on `main`

Checked on `main` at the commit recorded in the PR that last changed this page, with the local test suite and a read-only reading of the window's source. These checks support the run; they do not replace it.

| Claim in Tutorial 11 | How it was checked | Result |
| --- | --- | --- |
| A first launch opens the *First Steps* lab; later launches open a blank lab | `FirstLaunchLab` test; `Exercises.OpenAtLaunch` | Passes |
| **Help → Start Here** and **Start Here** on the DEVICES rail open First Steps, and ask before replacing unsaved work | `StartHereEntry` test; both controls exist in `MainWindow.xaml` | Passes |
| The lab starts with PC01 (`10.77.1.10/24`) cabled to SW01 | Core walk-through of the tutorial steps | Passes |
| The first **Grade** reads `0 / 4 objectives met` with four `TODO` lines, and the result card says *Not passed yet*, `0/4` | Core walk-through (`GradeReport`) | Passes |
| **Computer** on the DEVICES rail adds a card named **PC02**; the status bar says `Added PC02.` | Core walk-through; `AddDevice` in `MainWindow.xaml.cs` | Passes (name in Core; status text read from source) |
| **Connect cable** (canvas toolbar, key **C**), **Configure**, **IPv4 address**, **IPv4 prefix or mask**, **Apply device configuration**, **Console**, **Run**, **Practice lab** and **Grade** exist with those names | Read-only check of `MainWindow.xaml` and `MainWindow.xaml.cs` | Present |
| `ping 10.77.1.20` from PC01 prints `PASS  PC02 replied from 10.77.1.20.` | Core walk-through (`LabShell`) | Exact match |
| The final **Grade** reads `4 / 4 objectives met`, and the card says *Passed*, `4/4` | Core walk-through; `FirstSteps` and `FirstStepsGrading` tests | Passes |
| A ping to another PC, or to `10.77.1.200`, does not earn the ping objective | `FirstStepsRejectsWrongPing`, `FirstStepsRejectsPrefixMatch` | Passes |
| Saving and reopening keeps the three devices, both cables, PC02's address and `4/4` | Core walk-through with `Persistence.Write`/`Read`; `FirstStepsGrading` | Passes |

**Not verified here:** anything on a real Windows desktop, the installer, the guided tour's spotlight, mouse or keyboard behaviour, display scaling, the File dialogs, or reading the result card. Those belong to the native and installer checks, and to the run below.

## First Steps: what only a real first-time learner can show

Only an uncoached person who has never used EITS can give evidence for these. A team member, an automated run or a coached attempt cannot.

- **Finding the start.** Does the learner reach First Steps from the first launch, or find **Start Here** after closing the tour, without being told?
- **The tour.** Does the tour help, get skipped, or confuse? Where does the learner go when it ends?
- **The vocabulary.** Does the learner connect "DEVICES rail", "Connect cable", "Configure", "prefix", "Console" and "Grade" in the instructions to what is on screen?
- **Cable mode.** Does the learner notice that cable mode stays on, and turn it off?
- **Apply.** Does the learner click **Apply device configuration**, or expect typing alone to save?
- **Reading results.** Can the learner tell from the result card and the `TODO` lines what is still missing, and recover without help?
- **Save and reopen.** Can the learner find **File → Save** and **File → Open**, choose a location and get back to the same lab and score?
- **Time and first friction.** How long it took, and the first point where they hesitated, guessed or were blocked.

Record task, outcome, elapsed time, first confusing or blocked step, and the evidence the learner produced. If a task required coaching, mark it **not yet accepted** and record where. Automated passes are supporting evidence, not a substitute for this run. Keep observer notes and screenshots free of private learner information.
