# Sales onboarding: classroom acceptance run sheet

**Status: prepared, not run.** Nothing on this page has been observed with a learner. Don't record it as run, and copy it to the release record before filling anything in. It covers [Tutorial 04: Sales onboarding](../tutorials/04-sales-onboarding-lab.md), opened from **Labs → Sales onboarding**. The rules for what you can say, when to stop and what counts as uncoached are the same as the [First Steps run sheet](first-steps-observer-run-sheet.md). Record friction in the [friction report](friction-report-template.md).

## Starting state

Checked on `main` with a Core walk-through of Tutorial 04's console commands, not on Windows:

| Item | Expected |
| --- | --- |
| Lab name | *Sales onboarding* |
| Devices | **PC01** (no address), **SW01**, **SRV01** (`10.77.10.10`, no roles) |
| First **Grade** | `0 / 6 objectives met`, card *Not passed yet* |
| Fictional credentials | Server local administrator `.\Administrator` / `Practice123!`. The learner invents a 6–128 character password for `sales1`. |

Give the learner Tutorial 04 or the in-app topic **Help → Tutorials → Build the Sales onboarding domain**, a fresh Windows profile and nothing else. The in-app topic's step 1 says *Click Sales lab*, which is stale wording; the menu item is **Labs → Sales onboarding**. Watch whether that stalls the learner.

## Intended outcome

| # | Objective (as Grade lists it) | Passes when |
| --- | --- | --- |
| 1 | corp.test domain controller and DNS | SRV01 promoted to `corp.test` (wizard or `domain new corp.test`) |
| 2 | Sales OU, user and group membership | OU `Sales`; user `sales1` in it; group `SalesStaff` containing `sales1` |
| 3 | PC01 received the expected DHCP scope | Scope `10.77.10.100`–`10.77.10.119`/24, DNS `10.77.10.10`; PC01 lease `10.77.10.100` |
| 4 | PC01 joined corp.test and signed in as sales1 | `Joined corp.test.`, then `Signed in as sales1.` |
| 5 | SalesDrive policy applies from Sales | `gpresult /r` shows `SalesDrive  Sales  DriveMap=S` or `MappedDrive=S: \\SRV01\Sales` |
| 6 | SalesStaff has effective read access to Sales | Share and NTFS Read for SalesStaff; `net use \\SRV01\Sales` gives `Access granted.` |

The final **Grade** is `6 / 6 objectives met`, card *Passed*.

**Save and reopen.** Sign-in sessions aren't saved. A solved lab reopens at `3/6`: objectives 4–6 show TODO until `sales1` signs in on PC01 again, then it's `6/6`. This is documented behaviour ([Saving and files](../user-guide/saving-and-files.md)), not a learner error. Watch whether the learner can recover without help.

## Evidence to capture

Use the [scorecard format](uncoached-classroom-acceptance.md#first-steps-observer-scorecard), with these steps instead of First Steps' nine. Note for each whether the learner used the **server desktop**, the **Inspector**, or the **Console**.

| # | Step | Evidence |
| --- | --- | --- |
| 1 | First Grade | `0/6` seen |
| 2 | Promote SRV01 | `Domain corp.test ready.`, or the wizard's **Results** page |
| 3 | OU, user, group | Active Directory window or console output |
| 4 | DHCP scope | `DHCP scope enabled.` |
| 5 | PC01 address | `DHCP lease: 10.77.10.100` |
| 6 | Join and sign in | `Joined corp.test.`, `Signed in as sales1.` |
| 7 | Policy | `gpresult /r` line |
| 8 | Share and permissions | `Access granted.` |
| 9 | Final Grade | `6/6`, *Passed* |
| 10 | Save, close, reopen, sign in again | `3/6` after reopening, then `6/6` after signing in |

Plus: elapsed time, time to first friction, the tour outcome if it was shown, and any outside help (which makes the run **not yet accepted**).

## What needs real Windows

Only a run on Windows, with the installed candidate, can show these:

- the simulated server desktop: **Send Ctrl+Alt+Del**, the sign-in tiles, and the simulated User Account Control prompt;
- Server Manager's **Add Roles and Features Wizard**: page order, keyboard, Enter, Esc, and the narrow-window step counter;
- **Active Directory Users and Computers**, **DHCP**, **Drive Policy** / **Group Policy Management**, and **File Shares** windows;
- the PC desktop's **Other user** tile and File Explorer showing **S:** (for the full mapping only);
- the File dialogs for save and reopen;
- display scaling, Appearance (Light or Dark), high contrast, and Narrator, for any of the above.

The console path and the grade results above were checked in Core only. They support the run; they don't replace it.
