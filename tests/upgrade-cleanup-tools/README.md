# Offline manifest builder/validator and dry-run reporter tests

Strictly **read-only** prototype tools and synthetic regression tests for follow-up items 2, 3, 5, 6, and 7 on issue #190, aligned with merged **#191** (`tests/upgrade-cleanup/planner.py`):
- `manifest_tool.py` — stdout-only offline builder and validator for [`docs/developer/payload-manifest-format.md`](../../docs/developer/payload-manifest-format.md), reusing path rules from `scripts/compare-publish-manifests.py`. Never writes or overwrites files on disk.
- `dry_run_report.py` — read-only dry-run classifier and reporter backed directly by `tests/upgrade-cleanup/planner.py` (`production_mode=True` by default, refusing QA-only baselines, out-of-scope roots/user contexts, missing/unreadable/mismatched `Uninstall.exe`, reparse points, enumeration/read errors, locked paths, and mixed/interrupted trees with zero actionable removals). Real-tree inspection via `snapshot_folder()` is limited to controlled synthetic fixtures until the future native Windows helper exists.
- `test_manifest_and_dry_run.py` — synthetic `unittest` suite (Python 3.9+ stdlib only). On unprivileged Windows without Developer Mode, real symlink creation skips cleanly while platform-independent reparse-point and enumeration-error tests run; real Windows reparse-point acceptance is separate.

## Run

```bash
python3 -m unittest discover -s tests/upgrade-cleanup-tools -v
```
