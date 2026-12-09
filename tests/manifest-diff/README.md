# Publish manifest comparison

`scripts/compare-publish-manifests.py` lists the files an old EITS payload shipped that a new payload no longer ships. These **stale** files are grouped by directory. An in-place upgrade leaves them behind, because the installer copies with `File /r` and deletes nothing first. This is input I5 of the installer upgrade acceptance checklist (`docs/qa/installer-upgrade-acceptance.md`, proposed separately).

The tool needs only Python 3.9 or later and the standard library. It is read-only: it never deletes, moves or writes a file, never runs the installer, and never opens a network connection.

```bash
python3 scripts/compare-publish-manifests.py OLD NEW
python3 scripts/compare-publish-manifests.py OLD NEW --added --json
python3 -m unittest discover -s tests/manifest-diff -v
```

`OLD` and `NEW` can each be any of:
- a publish folder;
- an uninstall manifest from `scripts/make-uninstall-manifest.py`, which reads the `Delete "$INSTDIR\…"` lines and ignores `RMDir`;
- a list of relative paths, one per line, such as the output of `Get-ChildItem -Recurse -File | Resolve-Path -Relative`. Lines starting with `#` or `;` are ignored.

## Path normalization

Paths are normalized before they are compared:
- `\` and `/` are treated the same.
- A leading `.\` or `$INSTDIR\` is removed, along with repeated separators, `.` segments, surrounding quotes and whitespace.
- Unicode is normalized to NFC.
- A UTF-8, UTF-8-with-BOM or UTF-16 list is accepted.

Paths are compared **without case** by default, as Windows does. A file whose case changed is listed separately and isn't reported as stale. Use `--case-sensitive` to compare with case. Entries that collapse into one after normalization are listed once, as duplicates.

Some inputs are rejected with exit code 2, and the message names the file and line:
- absolute paths, drive letters and UNC paths;
- `..` segments;
- segments ending in a dot or a space;
- a `Delete` line outside `$INSTDIR`.

## Exit codes and fixtures

Exit codes:
- 0: the report was printed;
- 1: only with `--fail-on-stale`, and a stale file was found;
- 2: an input error.

The fixtures pair an old uninstall manifest (CRLF) with a new path list in `Get-ChildItem` style. They model a .NET 8 → 10 change: three stale files, two added files and two case-only changes.
