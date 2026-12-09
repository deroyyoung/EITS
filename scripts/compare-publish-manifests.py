"""Compare two EITS publish manifests and report stale files by directory.

Read-only: it never deletes, moves or writes a file, never runs the installer
and never opens a network connection. "Stale" means a file in the OLD payload
that the NEW payload no longer ships, so an in-place upgrade (`File /r` with no
delete step) would leave it behind in $INSTDIR.

Each side may be:
  * a publish folder (every file below it, recursively);
  * an NSIS uninstall manifest written by make-uninstall-manifest.py
    (`Delete "$INSTDIR\\..."` lines; `RMDir` lines are ignored);
  * a plain list with one relative path per line, such as the output of
    `Get-ChildItem -Recurse -File | Resolve-Path -Relative`.

Paths are compared without case by default, as Windows does.
"""
from __future__ import annotations

import argparse
import json
import re
import sys
import unicodedata
from dataclasses import dataclass
from pathlib import Path, PurePosixPath

DELETE_LINE = re.compile(r'^\s*Delete\s+"\$INSTDIR\\(?P<path>[^"]+)"\s*$', re.IGNORECASE)
RMDIR_LINE = re.compile(r'^\s*RMDir\s', re.IGNORECASE)
DRIVE = re.compile(r"^[A-Za-z]:")
ROOT = "."


class ManifestError(ValueError):
    """An input that cannot be read as a manifest."""


def normalize(raw: str) -> str:
    """Return a canonical relative path with forward slashes, or raise ManifestError.

    Accepts either separator, a leading `.\\` or `./`, a leading `$INSTDIR\\`,
    repeated separators, `.` segments, surrounding whitespace and quotes.
    Rejects absolute paths, drive letters, UNC paths and `..` segments, so a
    manifest can never name a file outside the install folder.
    """
    text = unicodedata.normalize("NFC", raw.strip().strip('"').strip())
    if not text:
        raise ManifestError("empty path")
    text = text.replace("\\", "/")
    if text.lower().startswith("$instdir/"):
        text = text[len("$instdir/"):]
    if text.startswith("/") or DRIVE.match(text):
        raise ManifestError(f"absolute path not allowed: {raw.strip()!r}")
    parts = [p for p in text.split("/") if p not in ("", ".")]
    if not parts:
        raise ManifestError(f"path names the folder itself: {raw.strip()!r}")
    if any(p == ".." for p in parts):
        raise ManifestError(f"'..' not allowed: {raw.strip()!r}")
    if any(p != p.rstrip(" .") for p in parts):
        raise ManifestError(f"trailing dot or space in a segment: {raw.strip()!r}")
    return "/".join(parts)


def key(path: str, case_sensitive: bool) -> str:
    return path if case_sensitive else path.casefold()


def read_text_manifest(path: Path) -> list[str]:
    try:
        text = path.read_text(encoding="utf-8-sig")
    except UnicodeDecodeError:
        text = path.read_text(encoding="utf-16")
    entries: list[str] = []
    for number, line in enumerate(text.splitlines(), 1):
        stripped = line.strip()
        if not stripped or stripped.startswith("#") or stripped.startswith(";"):
            continue
        if RMDIR_LINE.match(stripped):
            continue
        match = DELETE_LINE.match(stripped)
        if match:
            stripped = match.group("path")
        elif stripped.lower().startswith("delete "):
            raise ManifestError(f"{path}:{number}: Delete line outside $INSTDIR")
        try:
            entries.append(normalize(stripped))
        except ManifestError as error:
            raise ManifestError(f"{path}:{number}: {error}") from None
    return entries


def read_folder(path: Path) -> list[str]:
    return [normalize(item.relative_to(path).as_posix())
            for item in sorted(path.rglob("*")) if item.is_file()]


def load(path: Path) -> list[str]:
    if path.is_dir():
        return read_folder(path)
    if path.is_file():
        return read_text_manifest(path)
    raise ManifestError(f"not found: {path}")


@dataclass
class Side:
    files: dict[str, str]   # comparison key -> display path (first spelling seen)
    duplicates: list[str]   # display paths that collapsed onto an earlier entry


def index(entries: list[str], case_sensitive: bool) -> Side:
    files: dict[str, str] = {}
    duplicates: list[str] = []
    for entry in entries:
        k = key(entry, case_sensitive)
        if k in files:
            duplicates.append(entry)
        else:
            files[k] = entry
    return Side(files, duplicates)


def directory(path: str) -> str:
    parent = str(PurePosixPath(path).parent)
    return ROOT if parent == "." else parent


def group(paths: list[str]) -> dict[str, list[str]]:
    groups: dict[str, list[str]] = {}
    for p in sorted(paths, key=str.casefold):
        groups.setdefault(directory(p), []).append(PurePosixPath(p).name)
    return dict(sorted(groups.items(), key=lambda item: (item[0] != ROOT, item[0].casefold())))


def compare(old: list[str], new: list[str], case_sensitive: bool = False) -> dict:
    a, b = index(old, case_sensitive), index(new, case_sensitive)
    stale = [a.files[k] for k in a.files if k not in b.files]
    added = [b.files[k] for k in b.files if k not in a.files]
    kept = [b.files[k] for k in b.files if k in a.files]
    case_changed = sorted((a.files[k], b.files[k]) for k in a.files
                          if k in b.files and a.files[k] != b.files[k])
    return {
        "case_sensitive": case_sensitive,
        "old_count": len(a.files),
        "new_count": len(b.files),
        "kept_count": len(kept),
        "stale_count": len(stale),
        "added_count": len(added),
        "stale": group(stale),
        "added": group(added),
        "case_changed": [list(pair) for pair in case_changed],
        "duplicates": {"old": sorted(a.duplicates), "new": sorted(b.duplicates)},
    }


def render(report: dict, show_added: bool) -> str:
    lines = [f"old: {report['old_count']} files, new: {report['new_count']} files, "
             f"kept: {report['kept_count']}, stale: {report['stale_count']}, "
             f"added: {report['added_count']}"]
    sections = [("Stale (in old, not in new)", report["stale"])]
    if show_added:
        sections.append(("Added (in new, not in old)", report["added"]))
    for title, groups in sections:
        lines.append("")
        lines.append(f"{title}:")
        if not groups:
            lines.append("  (none)")
        for folder, names in groups.items():
            label = "(install root)" if folder == ROOT else folder + "/"
            lines.append(f"  {label}  [{len(names)}]")
            lines.extend(f"    {name}" for name in names)
    if report["case_changed"]:
        lines.append("")
        lines.append("Same file, different case (not stale on Windows):")
        lines.extend(f"  {old} -> {new}" for old, new in report["case_changed"])
    for side in ("old", "new"):
        if report["duplicates"][side]:
            lines.append("")
            lines.append(f"Duplicate entries in {side} after normalization (ignored):")
            lines.extend(f"  {p}" for p in report["duplicates"][side])
    return "\n".join(lines) + "\n"


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(
        description="Report files in OLD that NEW no longer ships, grouped by directory. Read-only.")
    parser.add_argument("old", type=Path, help="baseline publish folder, uninstall manifest or path list")
    parser.add_argument("new", type=Path, help="target publish folder, uninstall manifest or path list")
    parser.add_argument("--case-sensitive", action="store_true",
                        help="compare paths with case (default: ignore case, as Windows does)")
    parser.add_argument("--added", action="store_true", help="also list files only in NEW")
    parser.add_argument("--json", action="store_true", help="print the report as JSON")
    parser.add_argument("--fail-on-stale", action="store_true",
                        help="exit with 1 when any stale file is found")
    args = parser.parse_args(argv)
    try:
        report = compare(load(args.old), load(args.new), args.case_sensitive)
    except (ManifestError, OSError) as error:
        print(f"error: {error}", file=sys.stderr)
        return 2
    sys.stdout.write(json.dumps(report, indent=2) + "\n" if args.json else render(report, args.added))
    return 1 if args.fail_on_stale and report["stale_count"] else 0


if __name__ == "__main__":
    sys.exit(main())
