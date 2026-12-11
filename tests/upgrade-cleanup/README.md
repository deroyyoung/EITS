# Installer upgrade cleanup synthetic regression tests

Synthetic, strictly **read-only** regression suite for the installer upgrade cleanup design documented in [`docs/developer/installer-upgrade-cleanup-design.md`](../../docs/developer/installer-upgrade-cleanup-design.md).

This suite uses only Python 3.9+ and the standard library, and reuses the path validation, ASCII-only case folding, Unicode lookalike detection, and 8.3 short-name rules directly from [`scripts/compare-publish-manifests.py`](../../scripts/compare-publish-manifests.py). It never deletes, moves, or modifies any installed files, never runs NSIS, and never opens a network connection.

**Scope boundary:** These tests verify the planner's classification and fail-closed refusal logic on synthetic inputs only. They do **not** verify real Windows NTFS semantics, Win32 handle-based TOCTOU prevention, real NSIS execution, or .NET 10 WPF startup; those require native Windows acceptance per [`docs/qa/installer-upgrade-acceptance.md`](../../docs/qa/installer-upgrade-acceptance.md).

## Run

```bash
python3 -m unittest discover -s tests/upgrade-cleanup -v
```

## Layout

- `planner.py` — read-only preflight planner prototype implementing the 1.0 ownership, containment, directory-identity, collision, `Uninstall.exe`, lock, and refuse-only interrupted-upgrade rules from the design note.
- `test_upgrade_cleanup.py` — synthetic regression cases covering:
  - clean .NET 8 → .NET 10 stale file and deepest-first empty-directory planning;
  - preservation of user-created files and **unowned empty subdirectories** in `$INSTDIR` (root and culture subfolders), `Documents\EITS labs\`, and `%LOCALAPPDATA%\EITS\settings.json`;
  - ownership refusal on hash mismatch, unknown baselines, and unverified/unknown `Uninstall.exe` (never treating pathname alone as ownership);
  - containment refusal on invalid paths, duplicate manifest entries, duplicate ASCII-folded directory names on disk, non-ASCII/NFC-NFD file and directory pairs, 8.3 short-name files and directories, file/directory path-type collisions (user directory at target file path, user file at target parent path, directory at stale file or `Uninstall.exe`), and reparse points;
  - locked files (open `EITS.exe`), unjournaled mixed payloads, partial baselines, and 1.0 refuse-only behavior even when an on-disk journal names valid release IDs;
  - on-disk byte-for-byte read-only verification.
- `fixtures/baseline-net8.manifest.json` and `fixtures/target-net10.manifest.json` — synthetic fixtures (`baseline_kind: "synthetic_fixture"`, distinct from both the preserved internal .NET 8 test baseline and any historically published release).
