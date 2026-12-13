# Installer upgrade cleanup synthetic regression tests

Synthetic, strictly **read-only** regression suite for the installer upgrade cleanup design documented in [`docs/developer/installer-upgrade-cleanup-design.md`](../../docs/developer/installer-upgrade-cleanup-design.md).

This suite uses only Python 3.9+ and the standard library, and reuses the path validation, ASCII-only case folding, Unicode lookalike detection, and 8.3 short-name rules directly from [`scripts/compare-publish-manifests.py`](../../scripts/compare-publish-manifests.py). It never deletes, moves, or modifies any installed files, never runs NSIS, and never opens a network connection.

**Scope boundary & Windows portability:** These tests verify the planner's classification and fail-closed refusal logic on synthetic inputs only. On standard Windows without Developer Mode or elevation, `Path.symlink_to` raises `WinError 1314`, so `test_reparse_point_in_intermediate_dir_refuses_and_protects_external_target` cleanly skips there while the platform-independent `test_reparse_point_in_intermediate_dir_synthetic_refuses` still runs. Real Windows NTFS/reparse-point, Win32 handle-based TOCTOU, NSIS, and WPF acceptance are separate (`docs/qa/installer-upgrade-acceptance.md`).

## Run

```bash
python3 -m unittest discover -s tests/upgrade-cleanup -v
```

## Layout

- `planner.py` — read-only preflight planner prototype enforcing canonical per-user root/user-context scope, empty 1.0 production trust list filtering, mandatory `Uninstall.exe` presence/readability/SHA-256 verification, directory identity/collisions, user file and empty-folder preservation, locks, and 1.0 refuse-only interrupted-upgrade handling.
- `test_upgrade_cleanup.py` — 44 synthetic regression tests covering all ownership, scope, containment, collision, `Uninstall.exe`, lock, interrupted-upgrade, and read-only guarantees.
- `fixtures/baseline-net8.manifest.json` and `fixtures/target-net10.manifest.json` — synthetic fixtures (`baseline_kind: "synthetic_fixture"`).
