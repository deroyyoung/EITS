# Installer upgrade acceptance checklist (#74)

**Status:** checklist only. It has **not been run**. Nothing in this page changes the installer, the workflow or the runtime. It complements the [.NET 10 migration rehearsal](../developer/net10-migration-rehearsal.md) and is a separate change from it.

**Use it for:** any release where the new installer ships **fewer or different files** than the installed one. The .NET 8 → .NET 10 cutover is the first such release: the rehearsal found 74 .NET 8 files that the .NET 10 payload no longer contains.

**Run it only** on a disposable Windows 10 or 11 x64 VM or profile, restored from a clean snapshot, with no other EITS state. EITS installs per user (`%LOCALAPPDATA%\Programs\EITS`, `HKCU`), so a standard user account is enough. Never run it on a personal machine.

## What the installer does today

These facts come from `installer/EITS.nsi`, `scripts/make-uninstall-manifest.py` and `scripts/Verify-WindowsUpgrade.ps1` on `main`.

| Step | Behaviour | Consequence for an upgrade |
| --- | --- | --- |
| Install | `SetOverwrite on` and `File /r` copy the new payload over `$INSTDIR`. Nothing is deleted first. | Files that only the **old** payload had stay behind. |
| Uninstall | Deletes the files in the manifest generated from the **new** payload, then `Uninstall.exe`, then `RMDir "$INSTDIR"`. That call isn't recursive and only succeeds on an empty folder. | Stale old-payload files survive, so `$INSTDIR` survives. User files in `$INSTDIR` also survive, which is correct. |
| Settings | `%LOCALAPPDATA%\EITS\settings.json`, outside `$INSTDIR`. | The installer and uninstaller never touch it. |
| Saved labs | The **Save** dialog defaults to the user's **Documents**. | Outside `$INSTDIR`. The installer and uninstaller never touch them. |
| `Verify-WindowsUpgrade.ps1` | Checks the baseline install, the in-place upgrade, the replaced `EITS.dll`, two `--smoke` runs, one staged lab's hash, and, after uninstall, `EITS.exe`, the registry key and the shortcuts. | It doesn't check removed files, labs in Documents or in `$INSTDIR`, `settings.json`, or an empty `$INSTDIR` after uninstall. |

## Inputs (record before you start)

| ID | Input | Record |
| --- | --- | --- |
| I1 | Baseline installer (the release users have, such as 0.1.0 on .NET 8) | Path and SHA-256, from an independent source such as the release page |
| I2 | Target installer (the candidate, such as .NET 10) | Path, SHA-256, and the commit it was built from |
| I3 | Baseline payload file list | `Get-ChildItem -Recurse -File` relative paths from the baseline publish folder, or from a clean baseline install minus `Uninstall.exe` |
| I4 | Target payload file list | The same, for the target |
| I5 | **Removed set** = I3 − I4, compared without case on Windows | Count and list. Expect 74 for .NET 8 → 10 (per the rehearsal). Recompute it for every build. |
| I6 | Added set = I4 − I3 | Count and list |
| I7 | Test labs | At least: one lab saved by the baseline build, the shipped `docs/labs/*.eits.json` files, and one lab with a learner fault and goals. Record each SHA-256. |
| I8 | VM image and Windows build | `winver`, and the snapshot name |

Comparing I3 and I4 by hand is error-prone. A read-only manifest comparison tool is planned as a separate change. Until it lands, use `Compare-Object` on the two sorted lists, and keep the output as evidence.

## A. Baseline install

| ID | Check | Pass when |
| --- | --- | --- |
| A1 | Silent install: `baseline.exe /S` | Exit code 0 |
| A2 | Files | Every path in I3 is in `$INSTDIR`, plus `Uninstall.exe`. Nothing else. |
| A3 | Metadata | `HKCU\…\Uninstall\EITS` has `DisplayVersion`, and `InstallLocation` = `$INSTDIR`. Both Start menu shortcuts exist. |
| A4 | First run | `EITS.exe --smoke` exits 0. A normal launch shows the expected title and version. |
| A5 | **User data setup** | 1. Save a lab to `Documents\EITS labs\baseline-saved.eits.json` from the baseline app. 2. Copy the I7 labs to `Documents\EITS labs\`. 3. Place `user-note.eits.json` **inside** `$INSTDIR` (unsupported, but users do this). 4. Finish the first-run tour so `settings.json` exists. 5. Record SHA-256 for every file in this row. |

## B. Upgrade in place: files removed from the new payload

Run `target.exe /S` over the baseline install. Don't uninstall first.

| ID | Check | Pass when | Today |
| --- | --- | --- | --- |
| B1 | Exit code | 0 | Expected pass |
| B2 | **Removed set gone** | No path in I5 exists under `$INSTDIR`, and empty folders left by them (culture folders) are gone too | **Expected FAIL.** The installer doesn't delete. This is blocker B2 in the rehearsal. |
| B3 | Target payload exact | Every path in I4 exists, and its SHA-256 matches the target publish folder | Expected pass |
| B4 | Nothing unexplained | `$INSTDIR` = I4 + `Uninstall.exe` + `user-note.eits.json`. List any other file. | Fails while B2 fails |
| B5 | Runtime | `EITS.runtimeconfig.json` names the target framework (for example `10.0.x`) in `includedFrameworks` | Expected pass |
| B6 | Metadata | `DisplayVersion` is the target version. `InstallLocation` is unchanged. There's exactly one EITS entry in **Installed apps**, and the shortcuts still point to `$INSTDIR\EITS.exe`. | `DisplayVersion` is hard-coded to 0.1.0 today (see the [release version audit](../developer/release-version-audit.md)) |
| B7 | Launch | `EITS.exe --smoke` exits 0. A normal launch shows the target version. | Windows-only; not run |
| B8 | Running copy | With the baseline app **open** during the upgrade, record what happens: a locked-file error, a retry prompt, or success | Unknown; record the behaviour |

## C. User labs and settings left intact

| ID | Check | Pass when |
| --- | --- | --- |
| C1 | Documents labs | Every file from A5 in `Documents\EITS labs\` has the same SHA-256 after the upgrade |
| C2 | Lab inside `$INSTDIR` | `user-note.eits.json` still exists with the same SHA-256 |
| C3 | Settings | `settings.json` has the same SHA-256, and the first-run tour doesn't reappear |
| C4 | Opening older labs | The target build opens each I7 lab with no error. **Grade** shows the same results as the baseline build did, so the learner faults are still present. |
| C5 | Saving over an older lab | Open `baseline-saved.eits.json`, save it under a new name, and reopen it in the target build. The baseline build is uninstalled by now, so test reopening with a second baseline VM if a downgrade matters. |
| C6 | Nothing written beside labs | No new files in `Documents\EITS labs\`, apart from what you saved yourself, and no `*.tmp` files left behind |

## D. Uninstall after upgrade

Run `$INSTDIR\Uninstall.exe /S`, or use **Settings → Apps → Installed apps → Enterprise IT Simulator → Uninstall**.

| ID | Check | Pass when | Today |
| --- | --- | --- | --- |
| D1 | Exit code | 0, including when NSIS hands off to a child process. Wait for it to finish. | Expected pass |
| D2 | Target payload removed | No path in I4 exists | Expected pass |
| D3 | **Stale baseline files removed** | No path in I5 exists | **Expected FAIL** (B2 left them, and the new manifest doesn't list them) |
| D4 | User file kept | `user-note.eits.json` is still there, unchanged. `$INSTDIR` therefore remains, containing **only** that file. | Expected pass for the file. The folder contents fail while D3 fails. |
| D5 | `$INSTDIR` gone when it holds no user files | Repeat D1–D3 on a second snapshot **without** `user-note.eits.json`. `$INSTDIR` no longer exists. | **Expected FAIL** (`RMDir` fails on the stale files from B2). The rehearsal's blocker B3 is that the upgrade check doesn't catch this. |
| D6 | Metadata | The `HKCU` uninstall key, both shortcuts and the Start menu folder are gone | Expected pass. This is the part `Verify-WindowsUpgrade.ps1` checks today. |
| D7 | User data untouched | C1 and C3 hashes are unchanged. `%LOCALAPPDATA%\EITS\settings.json` remains, by design. | Expected pass |

## E. After uninstall

| ID | Check | Pass when |
| --- | --- | --- |
| E1 | Clean reinstall | `target.exe /S` on the D5 snapshot gives exactly I4 + `Uninstall.exe`, the `--smoke` run passes, and C4 passes again |
| E2 | Repeat upgrade | Installing the target over itself leaves `$INSTDIR` unchanged (same file list and hashes) |

## Evidence to keep

For each run, store:
- I1–I8;
- the file lists before and after B and D, as sorted relative paths with SHA-256 (`Get-ChildItem -Recurse -File | Get-FileHash`);
- the `Compare-Object` output for I5, B2, D3 and D5;
- screenshots for B7 and C4;
- the snapshot name.

Mark each row **PASS**, **FAIL** (with the leftover paths) or **NOT RUN**, with the reason. A run is accepted only when every row passes on a clean snapshot of each supported Windows version. A hosted CI run doesn't replace this checklist.

## What would make the expected failures pass

These are installer changes for review. They are not part of this checklist:

1. **Remove what the previous version shipped.** Before `File /r`, delete the files listed in the installed version's manifest. The installer would need to keep a copy of that manifest in `$INSTDIR`. Alternatively, have the new installer list the known removed set from I5. Either way, it must never delete files outside a shipped manifest, so user files in `$INSTDIR` survive.
2. **Extend `Verify-WindowsUpgrade.ps1`.** After the upgrade, assert B2 and B4. After uninstall, assert D3 and D5, and fail on any leftover file other than a planted user file, which must survive (D4).
3. **Version metadata.** Write `DisplayVersion` and `VIProductVersion` from the single version source proposed in the [release version audit](../developer/release-version-audit.md), so that B6 can pass.
