# Clean-profile QA fixtures (#74)

**Status:** fixtures and instructions only. Nothing here has been run on Windows, and no installer has been run. This page gives the [installer upgrade acceptance checklist](installer-upgrade-acceptance.md) (#153) and the #155 upgrade verifier a small, synthetic preservation set:
- expected grades and evidence for each file;
- where to stage it;
- how to record hashes at test time;
- what counts as missing or damaged data.

All files are invented. They contain no personal data, real addresses or credentials.

## The baseline

The checklist's baseline is the release users have: 0.1.0 on .NET 8. No release or tag exists yet, so these fixtures were written by the **last .NET 8 main, e8866ee** (the parent of #164). That build's own `Persistence` wrote them, run offline through [`tests/qa-fixtures`](../../tests/qa-fixtures/Program.cs). They are therefore genuinely baseline-written, not current files relabeled.

Evidence that both builds read them the same way:
- `Program.cs check` printed **identical** output against e8866ee's Core (net8.0) and current main's Core (net10.0): grades, pings, the startup-config helper line and the settings result.
- The `QaCleanProfileFixtures` test pins the same evidence on main. It also checks that each file opens, keeps every setting on save, and is never rewritten by opening.

If your baseline installer was built from another commit, regenerate the files with that commit's Core (see [Regenerating](#regenerating)) and repeat the check before using them.

## The set

Files are in [`fixtures/clean-profile`](fixtures/clean-profile/).

| File | Checklist rows | Stage it at | Expected in baseline **and** target |
| --- | --- | --- | --- |
| `qa-baseline-free-build.eits.json` | I7 compatibility, A5.1–2, C1, C4, C5, D7 | `Documents\EITS labs\` | Opens with 5 devices and no exercise. PC01 holds the relayed lease **10.60.10.100**. PC01 and PC02 `ping 10.60.20.10` → `PASS  SRV01 replied from 10.60.20.10.` PC01 `nslookup srv01.qa.test` → `srv01.qa.test → 10.60.20.10`. RTR01 `show startup-config` contains `ip helper-address 10.60.20.10`. |
| `qa-baseline-faulted-goals.eits.json` | I7 compatibility (faulted lab with goals), A5.2, C1, C4, D7 | `Documents\EITS labs\` | **Grade 1 / 3**: `PASS PC01 reaches SRV01`, `TODO PC02 reaches SRV01`, `TODO SRV01 reaches PC02`. The fault symptom is PC02 `ping 10.60.20.10` → `FAIL  PC02: ARP for 10.60.10.254 got no reply.` (gateway mistyped). Two hints. Grading changes nothing. |
| `qa-user-note.eits.json` | A5.3, C2, D4 | Inside the install folder, `%LOCALAPPDATA%\Programs\EITS\` (unsupported, on purpose) | Opens with 2 devices. NOTE-PC01 `ping 192.168.50.2` → `PASS  NOTE-PC02 replied from 192.168.50.2.` |
| `settings.json` | A5.4, C3, D7 | `%LOCALAPPDATA%\EITS\settings.json`, replacing the one the app wrote, **with EITS closed** | `{"TourVersionCompleted": 1}`. The first-run tour does **not** appear. |

**Candidate-only set (I7):** empty today. Every lab in `docs/labs` on current main also opens in e8866ee, with the same objectives passing. Add a file here only when the target ships a lab that the baseline refuses, for example one using a goal kind the baseline lacks. Its expected evidence then comes from the target's catalog and answer key, not from the baseline.

Optional extra for A5.1: also save one lab from the baseline **app** itself, as the checklist says. Record it the same way. Its expected evidence is whatever the baseline showed before the upgrade.

## Hashes: record at test time

Don't copy hashes from this page or from git. A Windows checkout can change line endings, and a download may differ in other ways. Record the bytes you actually staged:

1. Download the four files from the **target commit** under test, and stage them as in the table, with EITS closed.
2. Open each lab once in the **baseline** app. Confirm the evidence in the table, then close it **without saving**.
3. Record the hashes. Keep this file outside every staged folder:

   ```powershell
   $staged = @(
     "$env:USERPROFILE\Documents\EITS labs\qa-baseline-free-build.eits.json",
     "$env:USERPROFILE\Documents\EITS labs\qa-baseline-faulted-goals.eits.json",
     "$env:LOCALAPPDATA\Programs\EITS\qa-user-note.eits.json",
     "$env:LOCALAPPDATA\EITS\settings.json")
   Get-FileHash -Algorithm SHA256 $staged | Select-Object Hash, Path | Export-Csv C:\qa-evidence\before.csv -NoTypeInformation
   ```

4. After the upgrade (C rows) and again after uninstall (D rows), run the same command into `after-upgrade.csv` and `after-uninstall.csv`. Compare with `Compare-Object (Import-Csv …before.csv) (Import-Csv …after-upgrade.csv) -Property Hash, Path`.

At C4 and C5, open the labs in the **target**, confirm the same evidence, and close without saving. EITS has no **Save As**, and **Save** overwrites the file you opened. For C5, copy the file in File Explorer to a new name first, open and save the copy, and check that the original's hash is unchanged.

## Missing-data failure criteria

The run fails, and the row is marked **FAIL** with the path, when any of these happens:

| Data | Fails when |
| --- | --- |
| Either `Documents\EITS labs\` file (C1, D7) | It's missing, its hash differs from `before.csv`, a `*.tmp` or other unexpected file appears beside it (C6), or the target refuses it or shows different evidence from the table |
| `qa-user-note.eits.json` (C2, D4) | It's missing or its hash changed after the upgrade, or after uninstall the install folder doesn't contain **exactly** this file. On the D5 snapshot without the note, the install folder still exists. |
| `settings.json` (C3, D7) | It's missing or its hash changed, or the first-run tour appears at the target's first launch. A missing or damaged settings file makes EITS fall back to showing the tour; `QaCleanProfileFixtures` pins that behaviour. |
| Grades and evidence (C4) | Any grade, PASS/TODO line, ping result or startup-config line differs from the table |
| The faulted lab (C4) | The fault is gone: PC02 reaches SRV01 before anyone fixed it. An upgrade must never repair a learner's fault. |

A skipped row is **NOT RUN** with a reason, never a pass. Restore the snapshot after a failure; don't repair files by hand.

## Regenerating

Only regenerate for a different baseline commit or a deliberate fixture change. This runs offline and only writes into the folder you name:

```bash
git worktree add --detach ../eits-baseline <baseline-commit>
dotnet run --project tests/qa-fixtures/Generate.csproj -c Release -p:TF=net8.0 \
  -p:CoreProj=$PWD/../eits-baseline/src/Eits.Core/Eits.Core.csproj -- write /tmp/qa-out
dotnet run --project tests/qa-fixtures/Generate.csproj -c Release -p:TF=net8.0 \
  -p:CoreProj=$PWD/../eits-baseline/src/Eits.Core/Eits.Core.csproj -- check /tmp/qa-out > baseline.txt
dotnet run --project tests/qa-fixtures/Generate.csproj -c Release -p:TF=net10.0 \
  -p:CoreProj=$PWD/src/Eits.Core/Eits.Core.csproj -- check /tmp/qa-out > target.txt
diff baseline.txt target.txt
```

Use `TF=net8.0` with a .NET 8 SDK for the baseline Core. Device IDs are random, so new files have new bytes. Copy them into `docs/qa/fixtures/clean-profile/`, then update the pinned hashes and expected evidence in `QaCleanProfileFixtures` and in this page together. `tests/qa-fixtures` is not part of `EITS.sln`, and no installer or workflow uses it.
