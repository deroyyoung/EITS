# Installer upgrade acceptance checklist (#74)

**Status:** checklist only. It has **not been run**. Nothing in this page changes the installer, the workflow or the runtime. It complements the [.NET 10 migration rehearsal](../developer/net10-migration-rehearsal.md) and is a separate change from it.

**Use it for:** any release where the new installer ships **fewer or different files** than the installed one. The .NET 8 → .NET 10 cutover is the first such release: the rehearsal found 74 .NET 8 files that the .NET 10 payload no longer contains.

**Run it only** on a disposable Windows 10 or 11 x64 VM or profile, restored from a clean snapshot, with no other EITS state. EITS installs per user (`%LOCALAPPDATA%\Programs\EITS`, `HKCU`), so a standard user account is enough. Never run it on a personal machine.

## What the installer does today

These facts describe the baseline installer on `main`. The separate #155 verifier candidate strengthens the automated checks but does not change the installer.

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
| I7 | Test labs (a ready-made synthetic set: [clean-profile fixtures](clean-profile-fixtures.md)) | **Compatibility set:** a baseline-saved lab and at least one baseline-supported faulted lab with goals. Record each hash and its baseline grade and failed objectives. **Candidate-only set:** labs shipped with the target but not supported by the baseline. Record each hash and expected initial grade or manual checklist evidence from the matching catalog. |
| I8 | VM image and Windows build | `winver`, and the snapshot name |

Comparing I3 and I4 by hand is error-prone. Use the same spelling policy as #155: ordinal, case-insensitive path comparison without Unicode normalization, and flag aliases or case-only changes for review. Keep the output as evidence. Never use a comparison report as input to a delete command.

## Run order and automated check

Prepare a clean disposable snapshot after confirming that the EITS install directory, uninstall key, and Start menu folder are all absent. Use copies of sample labs only. Stage evidence outside the install directory and the sample lab folder. Keep the exact win-x64 publish folder from I2; do not substitute a later rebuild. Verify both installer hashes against the build records before executing either file.

Restore that snapshot before each independent pass:

1. **Automated clean install → in-place upgrade → uninstall.** Use the #155 verifier. This pass stages and hashes one fixture, but does not open that fixture, edit settings, or seed a file inside the install tree. Save its output and exit code. A stale payload mismatch at upgrade is already a failure; still run the separate manual pass if you need post-uninstall evidence.
2. **Manual preservation:** A–D with all A5 sample data and `user-note.eits.json` in the install directory. Expect that directory to survive, containing only the unchanged user file.
3. **Manual clean removal and reinstall:** A–E on a fresh snapshot without the install-directory user file (retain Documents and settings samples). Expect the install directory itself to disappear on uninstall. Row B8 below is a separate restored-snapshot trial, not a step within this sequential pass.

With the `Verify-WindowsUpgrade.ps1` version that accepts `-TargetPayloadDirectory`, set the verifier path and the six input paths/hashes and run this inside the disposable Windows profile:

```powershell
powershell.exe -NoProfile -File $VerifierPath -BaselineSetup $BaselineSetup -BaselineSha256 $BaselineHash `
    -TargetSetup $TargetSetup -TargetSha256 $TargetHash `
    -LabFixture $BaselineCompatibleLab -TargetPayloadDirectory $TargetPublishDirectory `
    -DisposableWindowsProfile
```

Record the verifier commit. Fail the automated pass if it exits nonzero, prints `SKIP target payload inventory`, or lacks either `PASS installed target file list matches the target publish payload` or the final `PASS` line. This checks path membership, not per-file hashes; B3 supplies that evidence. On failure or timeout, preserve evidence and restore the snapshot instead of manually deleting stale files.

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
| B8 | Attempt an upgrade with the app **open** on a separate baseline snapshot | Accept a completed upgrade that passes B2–B7 and C1–C4, or an explicit refusal that leaves the full baseline payload, install metadata, and user samples unchanged and the baseline still launches. If the installer asks you to close the app and retry, record that separately and verify the entire target pass after retry. A false success, mixed payload, or lost user data fails. | Unknown; record the outcome |

## C. User labs and settings left intact

| ID | Check | Pass when |
| --- | --- | --- |
| C1 | Documents labs | Every file from A5 in `Documents\EITS labs\` has the same SHA-256 after the upgrade |
| C2 | Lab inside `$INSTDIR` | `user-note.eits.json` still exists with the same SHA-256 |
| C3 | Settings | `settings.json` has the same SHA-256, and the first-run tour doesn't reappear |
| C4 | Opening older labs | The target opens every I7 fixture. Compatibility fixtures retain baseline grade, failed objectives, and named fault symptoms. Candidate-only fixtures match the target catalog or manual evidence; no baseline grade is required for them. |
| C5 | Save an older lab as a new file | Open `baseline-saved.eits.json`, save a copy under a new name, and reopen that copy with the target. The original hash and the expected learner fault and grade stay unchanged. Downgrade testing, if required, uses a separate clean baseline VM. |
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
| D6 | Metadata | The `HKCU` uninstall key, both shortcuts and the Start menu folder are gone | Expected pass. The baseline verifier checks the key and shortcut files; #155 additionally checks the Start menu folder itself. |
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

Mark each row **PASS**, **FAIL** (with the leftover paths) or **NOT RUN**, with the reason. A run is accepted only when every applicable row passes across its designated clean snapshots on each supported Windows version. Record any skipped or blocked row; it is not a pass. A hosted CI run does not replace the native manual checklist.

## Before enabling stale-payload deletion

Current installers provide no authenticated previous-payload manifest. Registry display version, installed filenames, generated diff reports, or a manifest read from the installed tree are not sufficient authority for deletion. In particular, B2/B4/D3/D5 are expected to fail on an upgrade that removes files until a cleanup implementation has passed this gate.

- **Ownership:** use exact shipped relative paths and SHA-256 hashes for known baseline builds, as reviewed build-time inputs embedded in or authenticated with the trusted target installer. Only consider baseline-owned regular files absent from the target payload. A file at a known path with unexpected bytes may be a user replacement: do not delete it; report an unsupported upgrade state and leave the baseline untouched. If the old release is unrecognized, stop before copying the target; do not silently overlay a tree that cannot be cleaned safely.
- **Containment:** use the approved per-user root, not a path supplied by uninstall metadata. Reject absolute/rooted paths, traversal, wildcards, alternate streams, Windows device/path aliases, duplicate path identities, and reparse points in the root, ancestors, intermediate directories, and target entries. Do not perform path-based recursive removal. Plan and test the Windows handle/identity checks needed to prevent path substitution after a check; a string prefix alone is not containment.
- **Partial upgrades:** prove the preflight can refuse collisions, locked files and ambiguous ownership before destructive work, and document rollback or a recoverable transaction for interruption. A refused upgrade must leave the baseline usable. A hash mismatch is not permission to overwrite or delete.
- **Removal scope:** delete only verified stale shipped files. Remove only now-empty known directories, deepest first, never recursively. Leave the preserved user file, Documents labs and settings untouched. Add negative cases for a user replacement at a stale name, a nested junction to an external test directory, an unknown baseline, an interrupted upgrade, and an open EITS process. Use disposable snapshots with non-personal sentinel data, and verify all sentinels by hash.

#155 strengthens verification but is not this cleanup. The separate [release version audit](../developer/release-version-audit.md) tracks the metadata work for B6.
