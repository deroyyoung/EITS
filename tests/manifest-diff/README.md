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

## Paths and names

Each path is validated **as written**: nothing is trimmed and Unicode is not normalized. Then:
- `\` and `/` are treated the same.
- One pair of surrounding double quotes, a leading `.\` or `$INSTDIR\`, repeated separators and `.` segments are removed.
- A UTF-8, UTF-8-with-BOM or UTF-16-with-BOM list is accepted. A list without a BOM must be UTF-8.
- An uninstall manifest's `Delete "$INSTDIR\…"` and `RMDir` lines may use spaces or tabs. Any other line that starts with `Delete` is an error, never a path.

**Comparing names.** By default, only ASCII letters A–Z are compared without case. A file whose ASCII case changed is listed separately and isn't stale. Every other difference keeps two names apart, so the old one is reported as stale:
- canonically equivalent spellings, such as precomposed `café.dll` and `cafe` plus a combining accent;
- non-ASCII case, such as `Ärger.dll` and `ärger.dll`;
- expanding folds, such as `Straße.dll` and `Strasse.dll`. These are never folded.

Windows may treat the first two kinds as one file or as two. The report lists such pairs under **Ambiguous names**, so a person can check them on Windows. A stale or added name shaped like an 8.3 short name, such as `PROGRA~1` or `EITSSE~2.DLL`, may be a second name for a long file on Windows; it is never matched to one, and is listed under **Possible 8.3 short names**. This is the conservative choice: `--fail-on-stale` fails rather than hiding a possible leftover. Use `--case-sensitive` to compare with case. Entries that collapse into one under these rules are listed once, as duplicates.

Some inputs are rejected with exit code 2, and the message names the file and line:
- text that isn't valid UTF-8 or UTF-16, including an undecodable byte in a folder name;
- leading or trailing whitespace on a path;
- absolute paths, drive letters in any segment (`./C:/x.dll`), streams (`a.dll:s`) and UNC paths;
- `..` segments;
- control characters and `< > " | ? *`;
- segments ending in a dot or a space;
- reserved device names in any segment, with or without an extension: `CON`, `PRN`, `AUX`, `NUL`, `CONIN$`, `CONOUT$`, `COM0`–`COM9`, `LPT0`–`LPT9` (and the superscript-digit forms);
- a malformed `Delete` line, or one outside `$INSTDIR`.

## Exit codes and fixtures

Exit codes:
- 0: the report was printed;
- 1: only with `--fail-on-stale`, and a stale file was found;
- 2: an input error. It prints `error: …` and no traceback, and never falls back to exit 1.

The fixtures pair an old uninstall manifest (CRLF) with a new path list in `Get-ChildItem` style. They model a .NET 8 → 10 change: three stale files, two added files and two case-only changes.
