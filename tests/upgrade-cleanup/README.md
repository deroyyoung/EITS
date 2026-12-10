# Installer upgrade cleanup synthetic regression tests

Synthetic, strictly **read-only** regression suite for the installer upgrade cleanup design documented in [`docs/developer/installer-upgrade-cleanup-design.md`](../../docs/developer/installer-upgrade-cleanup-design.md).

This suite uses only Python 3.9+ and the standard library, and reuses the path validation, ASCII-only case folding, Unicode lookalike detection, and 8.3 short-name rules directly from [`scripts/compare-publish-manifests.py`](../../scripts/compare-publish-manifests.py). It never deletes, moves, or modifies any installed files, never runs NSIS, and never opens a network connection.

## Run

```bash
python3 -m unittest discover -s tests/upgrade-cleanup -v
```

## Layout

- `planner.py` — read-only preflight planner prototype implementing the ownership, containment, ambiguous-path, lock, and interrupted-upgrade rules from the design note.
- `test_upgrade_cleanup.py` — synthetic regression cases covering:
  - clean .NET 8 → .NET 10 stale file and deepest-first empty-directory planning;
  - preservation of user-created labs in `$INSTDIR` (root and culture subfolders), `Documents\EITS labs\`, and `%LOCALAPPDATA%\EITS\settings.json`;
  - ownership refusal on hash mismatch (user replacement) and unknown baselines;
  - containment refusal on invalid paths, duplicate manifest entries, non-ASCII case pairs, NFC/NFD normalization pairs, 8.3 short-name aliases, and reparse points (install root, intermediate junction, target file);
  - locked files (open `EITS.exe`), unjournaled mixed payloads, journaled `applying` / `cleaning` resume, corrupted mid-upgrade files, and mismatched journals;
  - on-disk byte-for-byte read-only verification.
- `fixtures/baseline-net8.manifest.json` and `fixtures/target-net10.manifest.json` — representative synthetic payload manifests modeling the .NET 8 → .NET 10 transition.
