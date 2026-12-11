# Offline manifest builder/validator and dry-run reporter tests

Strictly **read-only** prototype tools and synthetic regression tests for follow-up items 2, 3, 5, 6, and 7 on issue #190:
- `manifest_tool.py` — offline builder and validator for [`docs/developer/payload-manifest-format.md`](../../docs/developer/payload-manifest-format.md), reusing path rules from `scripts/compare-publish-manifests.py`.
- `dry_run_report.py` — read-only dry-run classifier and reporter for `known_owned_stale`, `known_owned_kept`, `changed_or_tampered`, `unowned_user_files`, `unowned_user_dirs`, `removable_empty_dirs`, mixed/interrupted-tree refusals, and locked-file refusals.
- `test_manifest_and_dry_run.py` — synthetic `unittest` suite (Python 3.9+ stdlib only).

## Run

```bash
python3 -m unittest discover -s tests/upgrade-cleanup-tools -v
```
