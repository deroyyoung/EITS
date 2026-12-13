# Disposable Windows upgrade acceptance matrix

**Status:** QA matrix only — **not yet run**. Complements [`docs/qa/installer-upgrade-acceptance.md`](installer-upgrade-acceptance.md) and [`docs/qa/release-evidence-checklist.md`](release-evidence-checklist.md) (rows **W1–W4**, **C5**, **C6**). Run only on clean, disposable Windows x64 VMs restored from a known-clean snapshot (no personal machines, no existing EITS state).

## 1. Environment coverage

| Env ID | OS & architecture | Display scale | Account type | `winver` build | Baseline (`internal_test_baseline`) | Target (`E1` / `E7`) |
| --- | --- | --- | --- | --- | --- | --- |
| `ENV-W11-100` | Windows 11 x64 | 100% | Standard (non-admin) | *record* | `06f00aa` (`e6c4c408...`) | *record E1 + E7* |
| `ENV-W11-150` | Windows 11 x64 | 150% | Standard (non-admin) | *record* | `06f00aa` (`e6c4c408...`) | *record E1 + E7* |
| `ENV-W10-100` | Windows 10 x64 | 100% | Standard (non-admin) | *record* | `06f00aa` (`e6c4c408...`) | *record E1 + E7* |

## 2. Sentinel data set (created per snapshot; non-personal only)

Record SHA-256 before **every** transition and re-verify after:
- **S1 — Documents lab:** `Documents\EITS labs\baseline-saved.eits.json` (saved from baseline app) + clean-profile compatibility fixtures.
- **S2 — User lab inside `$INSTDIR` root:** `%LOCALAPPDATA%\Programs\EITS\user-note.eits.json`.
- **S3 — Empty user folder inside baseline culture dir:** `%LOCALAPPDATA%\Programs\EITS\de\notes\` (empty directory).
- **S4 — Settings file (`%LOCALAPPDATA%\EITS\settings.json`):**
  - After baseline tour: `TourVersionCompleted` > 0 (`Theme` absent in .NET 8 baseline).
  - After switching **Appearance → Light** in .NET 10 target: `Theme: "Light"` and `TourVersionCompleted` > 0.

## 3. Lifecycle matrix (restore clean snapshot per independent pass)

> **Important scope distinction:** EITS 1.0 ships with an **empty production trust list** (`06f00aa` and classroom betas are **QA-only `internal_test_baseline`** builds, never public releases), so 1.0 automatic cleanup plans zero changes. Rows marked **Future-helper acceptance** below test the separately reviewed future Windows helper design (stale-file removal and pre-copy refusal) — **not** behavior that the current 1.0 NSIS installer already supplies.

| Case ID | Applies to | Scenario | Starting state | Action | Expected files & stale runtime check | Expected settings & Light preference | Expected user-file hashes & folders | Status |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| **M1** | **Current 1.0** | **Clean install** (target) | Clean snapshot (no `$INSTDIR`, no `HKCU` key, no Start Menu folder) | `target.exe /S`, then `EITS.exe --smoke`, then normal launch | `$INSTDIR` = exact target publish list (TB6) + `Uninstall.exe`; 0 `.NET 8` files; `EITS.runtimeconfig.json` lists `10.0.x` | `settings.json` absent until user finishes tour or picks **Appearance → Light** (defaults to `Dark`) | N/A (clean profile) | NOT RUN |
| **M2** | **Future-helper acceptance** | **In-place upgrade with user data** (QA-only `.NET 8` `06f00aa` → `.NET 10`) | QA baseline `06f00aa` installed + S1, S2, S3, S4 (tour finished) | `target.exe /S` over baseline (do **not** uninstall first); run `EITS.exe --smoke` + launch | All 74 stale `.NET 8` files gone; empty culture dirs (`fr`, `zh-Hans`, etc.) gone; **`de\` remains** because of S3 (`de\notes\`); every target file matches TB6 SHA-256 | S4 `TourVersionCompleted` preserved (tour does not reappear); `Theme` defaults to `Dark` cleanly; switching to **Appearance → Light** writes `"Theme": "Light"` and persists across restart | S1, S2 SHA-256 unchanged; S3 (`de\notes\`) still exists and is empty | NOT RUN |
| **M3** | **Current 1.0** | **Repeat upgrade over target** (E2) | Clean target install with S1, S2, S3, and `Theme: "Light"` saved in S4 | Run `target.exe /S` again over target; launch | `$INSTDIR` file list and SHA-256s unchanged; 0 stale files | S4 SHA-256 unchanged; app opens in **Light** theme; tour does not reappear | S1, S2 SHA-256 unchanged; S3 still exists | NOT RUN |
| **M4** | **Current 1.0 & Future-helper** | **Uninstall preserving user files** | Installed target state (with S1, S2, S3, S4 `Theme: "Light"`) | `$INSTDIR\Uninstall.exe /S` (wait for child process) | All target payload files and `Uninstall.exe` removed; 0 stale `.NET 8` files (after M2 in future-helper pass); `HKCU` key and Start Menu folder gone; **`$INSTDIR` survives by design** containing **only** S2 and `de\notes\` | S4 (`%LOCALAPPDATA%\EITS\settings.json`) survives with identical SHA-256 (`Theme: "Light"`) | S1, S2 SHA-256 unchanged; S3 (`de\notes\`) survives | NOT RUN |
| **M5** | **Future-helper acceptance** | **Uninstall clean removal after `.NET 8 → 10` upgrade** (no user files inside `$INSTDIR`) | Separate clean snapshot: QA baseline `06f00aa` + S1 + S4 (no S2/S3) → upgrade to target → set `Theme: "Light"` → uninstall | `$INSTDIR\Uninstall.exe /S` | `$INSTDIR` itself is **completely removed**; 0 stale `.NET 8` files; `HKCU` key and Start Menu folder gone | S4 survives with identical SHA-256 (`Theme: "Light"`) | S1 SHA-256 unchanged | NOT RUN |
| **M6** | **Current 1.0** | **Clean reinstall after uninstall** | Clean post-uninstall state (S1 and S4 `Theme: "Light"` present, `$INSTDIR` absent) | `target.exe /S`; run `EITS.exe --smoke`; launch and open S1 | `$INSTDIR` = exact TB6 + `Uninstall.exe`; 0 stale files | App opens directly in **Light** theme (from preserved S4) with no first-run tour; S4 SHA-256 unchanged | S1 SHA-256 unchanged; opens with baseline grade preserved | NOT RUN |
| **M7** | **Future-helper acceptance** | **Negative: running app / locked file (B8)** | Separate snapshot: QA baseline `06f00aa` running (`EITS.exe` open) + S1, S2, S4 | `target.exe /S` while `EITS.exe` is open | Non-zero exit (pre-copy refusal); full baseline payload and `Uninstall.exe` unchanged; baseline still usable; 0 target files partially copied | S4 unchanged | S1, S2 unchanged | NOT RUN |
| **M8** | **Future-helper acceptance** | **Negative: tampered stale file / missing or unknown `Uninstall.exe` / junction / out-of-scope `/D=`** | Separate snapshots per negative case (QA baseline `06f00aa` with (a) modified `System.Windows.Forms.dll`, (b) missing or modified `Uninstall.exe`, (c) `de` replaced by NTFS junction to external sentinel dir, or (d) non-default `/D=` root) | `target.exe /S` | Non-zero exit (pre-copy refusal); 0 files deleted; external sentinel dir untouched by hash | S4 unchanged | All sentinels unchanged by hash | NOT RUN |
| **M9** | **Current 1.0** | **Negative: damaged `settings.json`** (C6) | M6 installed state; corrupt `%LOCALAPPDATA%\EITS\settings.json` with invalid JSON | Launch `EITS.exe` | App starts cleanly without crash; falls back to default `Dark` theme and first-run tour | Defaults applied; no lab files affected | S1 unchanged | NOT RUN |

## 4. Evidence to attach per run

- Same-build target bundle (`TB1`–`TB10` from [`target-build-evidence-checklist.md`](target-build-evidence-checklist.md)) and baseline record (`06f00aa` from [`internal-net8-baseline-inventory.md`](../developer/internal-net8-baseline-inventory.md)).
- `Verify-WindowsUpgrade.ps1` output and exit code (including `-TargetPayloadDirectory`).
- Pre- and post-step SHA-256 inventories of `$INSTDIR`, S1–S4, and `Compare-Object` / `compare-publish-manifests.py` diff output.
- Screenshots of Light theme persistence across M3 → M6 and `winver` per environment.
