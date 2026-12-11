# Upgrade cleanup implementation handoff (1.0)

**Status:** design, read-only tooling, and handoff specification only. **Do not start implementation** until PR #191 clears review and the owners below confirm the remaining decisions.

## 1. Mixed / interrupted-tree refusal matrix (1.0 refuse-only policy)

Automatic resume is **out of scope for 1.0**. Every mixed or interrupted state refuses before any write or delete and points the user to [`docs/upgrade-recovery.md`](../upgrade-recovery.md):

| Case | Install-tree state | Journal state | Expected decision | Reason code | Automatic resume in 1.0? |
| --- | --- | --- | --- | --- | --- |
| **I1** | Mix of baseline-only (.NET 8) and target-only (.NET 10) files | No journal | `refuse` (0 mutations) | `interrupted_upgrade_unverified` | No |
| **I2** | Any tree | Incomplete or malformed journal (corrupt JSON, missing fields, invalid phase) | `refuse` (0 mutations) | `interrupted_upgrade_refused` | No |
| **I3** | Mixed or target tree | On-disk journal naming valid `source_baseline_id`, `target_id`, and phase (`staging` / `applying` / `cleaning`) | `refuse` (0 mutations) | `interrupted_upgrade_refused` | No (unauthenticated journal is not deletion authority) |
| **I4** | Any tree | On-disk journal with unknown `source_baseline_id` or wrong `target_id` | `refuse` (0 mutations) | `interrupted_upgrade_refused` | No |
| **I5** | Partial baseline (one or more baseline files missing, no target-only files) | No journal | `refuse` (0 mutations) | `unknown_baseline` | No |
| **I6** | Baseline files present, one stale or kept file has unexpected SHA-256 | No journal | `refuse` (0 mutations) | `hash_mismatch` | No |
| **I7** | Baseline files present + unknown `Uninstall.exe` SHA-256 | No journal | `refuse` (0 mutations) | `unverified_uninstaller` | No |

## 2. Running-app and locked-file outcomes

| Scenario | Expected read-only outcome | Synthetic test coverage | What only real Windows can prove |
| --- | --- | --- | --- |
| `EITS.exe` running (locked executable) | `refuse` (`locked_file`), 0 mutations, baseline stays launchable | `test_locked_eits_exe_refuses` | Real Win32 `CreateFileW` sharing/delete-access denial on a running `.NET` apphost process |
| `EITS.dll` locked (mapped assembly) | `refuse` (`locked_file`), 0 mutations | `test_locked_eits_dll_refuses` | Real Windows memory-mapped image section lock |
| Stale `.NET 8` DLL locked (e.g., Defender scan or open handle) | `refuse` (`locked_file`), 0 mutations | `test_locked_stale_dll_refuses` | Real antivirus/filter-driver sharing locks and transient lock behavior |
| `Uninstall.exe` locked | `refuse` (`locked_file`), 0 mutations | `test_locked_uninstaller_refuses` | Real NSIS `WriteUninstaller` overwrite failure on a locked uninstaller |
| Baseline directory handle open (e.g., Explorer or terminal `cd` inside `de\`) | `refuse` (`locked_file`), 0 mutations | `test_locked_directory_handle_refuses` | Real Windows `ERROR_SHARING_VIOLATION` / `ERROR_DIR_NOT_EMPTY` on `RemoveDirectoryW` |

## 3. Recommended conservative defaults for 1.0

1. **Ownership:** Embed reviewed build-time SHA-256 manifests (`payload-manifest-format.md`) inside the target installer binary; require exact SHA-256 match for every stale file and for `Uninstall.exe` (`uninstaller_evidence`). Never trust registry keys, filenames alone, or sidecar files.
2. **Baseline provenance:** Distinguish `published_release` vs. `internal_test_baseline` vs. `synthetic_fixture`. Embed only `published_release` manifests in public releases; use `06f00aa` (`internal_test_baseline`) for disposable-VM QA only unless explicitly promoted.
3. **Containment:** Approved `%LOCALAPPDATA%\Programs\EITS` root only; reject reparse points (root, ancestors, intermediate dirs, files), ambiguous Unicode/non-ASCII names, 8.3 short names, duplicate folded dirs, and file/directory collisions; use Win32 handle-verified deletion (never path-based recursive removal).
4. **Preservation:** Preserve all unowned user files and unowned empty subdirectories (and all their ancestors) inside `$INSTDIR`, plus `Documents\*.eits.json` and `%LOCALAPPDATA%\EITS\settings.json` (including `Theme: "Light"`).
5. **Interrupted & locked states:** Refuse-only in 1.0 with zero mutations and a clear message pointing to `docs/upgrade-recovery.md`; fail fast in `/S` silent mode with a distinct non-zero exit code.

## 4. Remaining decisions and owners

| Decision | Owner | Needed before |
| --- | --- | --- |
| Confirm whether any `.NET 8` build was distributed outside GitHub Releases (if none, 1.0 ships with 0 `published_release` baselines in production while QA exercises `06f00aa` as `internal_test_baseline`) | **Deroy / Release owner** | First implementation PR |
| Capture `06f00aa` installed file list + `Uninstall.exe` SHA-256 on a clean disposable Windows VM from archived artifact `16248422436` (`e6c4c408...`) | **Dot (Windows execution)** | Disposable-VM upgrade QA |
| Decide interactive locked-file UX (fail immediately like `/S`, or offer Close & Retry that re-runs full preflight from scratch) | **Dot / Deroy** | Preflight implementation PR |
| Decide whether installer code signing is required before 1.0 distribution (`E8` in `release-evidence-checklist.md`) | **Deroy** | Release cutover |
| Approve native helper form for Win32 handle-verified preflight/cleanup (e.g., small self-contained helper or NSIS plugin calling `CreateFileW` + `GetFileInformationByHandle` + `SetFileInformationByHandle`) | **Dot** | Implementation PR #2 |

## 5. Smallest separate implementation PR to propose next

**Do not start this PR yet.** Once #191 clears review and the decisions above are confirmed, propose **one small, strictly read-only build-pipeline PR first** (before any runtime deletion is enabled in `EITS.nsi`):

- **Proposed PR title:** `Build: emit validated target payload manifest alongside win-x64 publish output`
- **Scope (smallest safe slice):**
  1. Promote the offline manifest builder/validator (`manifest_tool.py`) into `scripts/` so `scripts/package.sh` (and the Windows build script) emits a validated `<publish-manifest>.json` from the exact same `win-x64` publish directory (`TB5`/`TB6`) as `uninstall.nsh` and `EITS-Setup-*.exe`.
  2. Add a build-time verification check asserting `compare-publish-manifests.py` reports 0 drift between the publish directory, `uninstall.nsh`, and the generated manifest.
  3. **Zero changes to `installer/EITS.nsi` deletion behavior** in this first PR — runtime Win32 handle-verified preflight and stale-file deletion come in a second, separately reviewed PR gated by the disposable Windows acceptance matrix (`docs/qa/disposable-windows-upgrade-matrix.md`).
