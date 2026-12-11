# EITS 1.0 Windows UI release acceptance

Tracks [#74](https://github.com/deroyyoung/EITS/issues/74) and the [33-screen traceability matrix](ui-redesign-traceability.md). The table below is a test script, not a sign-off.

## Evidence and priority

- **Current integration:** [#138](https://github.com/deroyyoung/EITS/pull/138) landed as `a26da01`. Focused native Windows checks at actual 150% verified that the canvas Fit, toolbar, Address Plan, Grade, and tour spotlight remained usable. This does not verify every topology action or both scales on a release installer.
- **Prior automated Windows baseline:** [#124](https://github.com/deroyyoung/EITS/pull/124) passed 135/135 tests, Release build, install, WPF startup and uninstall on exact candidate `06f00aae` ([run 48228308999](https://github.com/deroyyoung/EITS/actions/runs/48228308999)). This includes the PC Ethernet/IPv4 and one-shot approval flow (P07/P08), Server Share/NTFS dialogs (S09), and in-app routing walkthrough (A10). It did not include #138.
- **Additional focused native evidence:** [#172](https://github.com/deroyyoung/EITS/pull/172) verified centering of Locked and Other user at 100% and 150%. At 150%, selected checks covered the joined-PC sign-in, Server Manager, DNS New Host, populated DHCP and ADUC views, with a Narrator spot check on DHCP. [#171](https://github.com/deroyyoung/EITS/pull/171) corrected PC sign-in labels and DNS approval contrast. [#173](https://github.com/deroyyoung/EITS/pull/173) verified that both permission actions and Close work in a short window. These were focused checks, not full baseline sign-off.
- **Remaining checks:** verify untested keyboard and Narrator paths, other scales and layouts where not already covered, and the remaining screens in the matrix. S06 remains an implementation gap unless the approved wizard or an explicitly accepted replacement is present.

## Setup and record

Use a clean Windows installer from the exact candidate, a disposable test account, and a working copy of each sample lab. Do not capture practice credentials or unrelated host details. For each row record source SHA, installer SHA-256, Windows build, resolution, scale, lab and sign-in role, PASS/FAIL/BLOCKED, observation, and an evidence link. Do not infer 150% from 100%, native layout from automation, or a missing feature from an unrun test. Reopen the app after each Windows scale change; do not substitute app zoom. If the work area limits window sizing, record the actual viewport width and use the narrowest practical restored width.

## Screen-by-screen checks

| Screen | What to do; what passes |
| --- | --- |
| A01 Topology | At 100% and 150%, restore/narrow and maximize. With the DEVICES rail expanded and collapsed, confirm all five actions (Select, Connect cable, Delete, Address Plan, Trace) stay visible and clickable and wrap cleanly, including **Cancel cable** mode. Verify zoom/fit still works and the canvas is usable. Tab into the canvas; verify C/V/A/Del only act while it has focus, not while editing text. |
| A02 Address Plan | Open from toolbar, canvas right-click and A; verify drawer fits, conflict rows remain readable, and Pop out opens onscreen. Close with Esc/button; Inspector and focus return. Grade over the open drawer stays reachable. |
| A03 Workbench | Run a console command, trace a simulated ping, replay through delivery; confirm selected device, console, step text and canvas highlighting stay intelligible without overlap. |
| A04 Grade | Grade First Steps before and after one correct action. Read each reason, dismiss by keyboard, and change lab; old grade must not remain. Repeat with drawer open and the window narrow. |
| A05 Router | Open the device, use CLI for a read-only route display, switch navigation panes and reopen. Confirm navigation, console prompt and output contrast. |
| A06 Switch | Open Ports, inspect connected/disabled status and labels, select a port by keyboard, inspect front-panel/list consistency. |
| A07 Firewall | Inspect the rule table and default-deny presentation; on a disposable copy reorder two rules, rerun Trace and confirm reading and focus after the move. |
| A08 Tickets | Open a ticket, navigate list/detail by keyboard and add a note on a copy; reopen and verify selection feedback and note persistence. |
| A09 Lab Builder | Walk Brief, Goals, Hints and Review. Confirm the live pass/fail list updates when a goal is added or removed, Previous/Next and the step list, and that Cancel or Esc applies nothing. Then apply and export a learner copy. Check 100% and 150%, Tab order and Narrator. |
| A10 Help/Tutorials | Use a fresh app profile. Run Start Here, skip and replay the tour, open each reader, find Tutorial 12, and return to the app without losing lab context. Verify all navigation with keyboard and Narrator. |
| S01 Server lock | Open SRV01 from topology; confirm lock view, reachable host-bar Send Ctrl+Alt+Del and sign-in focus. No host secure attention action should occur. |
| S02 Other user | Check local administrator, domain name and UPN presentation, with joined member server and DC as applicable; verify sign-in target and displayed identity. |
| S03 Wrong password | Submit one mock wrong password; visible error, cleared field, predictable focus and prior simulated session unchanged. |
| S04 Server desktop | Open Start, navigate menu and switch among tools; retest minimize/restore while topology remains interactive. |
| S05 Server Manager | Sign in as authorized admin, decline once then accept opening; verify dashboard legibility, role cards and return to desktop. |
| S06 Roles wizard | Look for Add Roles and Features Wizard from the dashboard. If absent, record implementation BLOCKED, not PASS. If present, verify step navigation, role selection, cancellation without mutation and completion with the intended role only. |
| S07 DNS New Host | Add an A and an AAAA record; reject family mismatch, cancel by Esc without mutation, reopen with clear fields. As a standard user verify denial and no record. |
| S08 DHCP leases | Open an occupied scope then an empty scope and back; verify scoped reservation/lease state, scrolling and no stale rows. |
| S09 Share and NTFS | Open create-share, Share and NTFS dialogs separately; verify controls/focus and permission read-back. Cancel a draft and retry as a standard user; no unauthorized mutation or ambiguous target. |
| S10 ADUC | Open from Start, navigate directory tree, and inspect allowed/denied properties on a copy; confirm focus, error legibility and no denied write. |
| S11 Group Policy | Author a simulated Drive Map and sign in as a member; verify saved S: mapping and separate author/learner views. |
| S12 PowerShell | Open simulated PowerShell; confirm title/prompt, authorized tool entry, command visibility, safe history and focus on return. |
| S13 Event Viewer | Produce one lab event and find it in the viewer; verify readability and no stale data after reopening. Record layout differences from the approved viewer. |
| S14 Server UAC | Standard account sees credential prompt; wrong password and cancel don't open tool; authorized entry grants only that session; sign-out removes approval. |
| S15 MMC refusal | Exercise a denied edit in DNS and ADUC. Check consistent visible title/detail, predictable dismissal and unchanged simulated data. |
| P01 PC sign-in | On a joined lab PC choose the domain option using keyboard; verify local and domain identities, wrong password and disabled domain option when not joined. Compare approved tile layout explicitly. |
| P02 PC desktop | Open Start and launch an app; minimize the PC, interact with topology, reopen and confirm intended signed-in workspace restores. |
| P03 Terminal | Launch Command Prompt, run ipconfig and ping on the simulated lab, exercise keyboard command history and inspect output scrolling. |
| P04 Explorer | Open This PC; with a joined Sales user, confirm mapped S: discovery, open/return focus and understandable file feedback. |
| P05 Browser | Open an intranet page by lab host name, then try a missing record. Confirm readable distinct error and success states in the simulated browser. |
| P06 Mail | Send a simulated message from one lab PC to another and navigate recipient/inbox by keyboard. Verify visibly distinct compose/read states. |
| P07 Ethernet/IPv4 | Navigate to adapter then Ethernet and IPv4 properties; check displayed address/gateway and editable/read-only fields, Cancel no mutation, and authorized DNS behavior. |
| P08 PC UAC | Standard user requests DNS approval. Reject wrong password and Cancel without changes; valid approval changes only requested DNS and never the signed-in user. Retest a second action for one-shot scope. |

## Cross-screen gates

- **First-time learner:** fresh profile, no coaching. Find Start Here, complete First Steps, explain the grade, save a copy and reopen. Record first friction and any accidental lab replacement; repeat skip/recovery with a separate working copy.
- **Accessibility:** for required flows, use Tab/Shift+Tab, Enter, Space and Esc without a mouse, then use Narrator to check names, states and meaningful errors/status announcements. Record focus traps and contrast/legibility separately from scaling.
- **Release evidence:** attach results for the same candidate at both scales; log unimplemented and failed screens as issues with reproduction evidence. Package/upgrade/uninstall evidence is separate. Visual acceptance remains open until each required row passes or its change is explicitly accepted.
