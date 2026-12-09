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

Names are kept exactly as written: no Unicode normalization and no trimming.
By default they are compared without case for ASCII letters only. Any other
pair that Windows might or might not treat as one name (non-ASCII case, such
as Ä/ä, or canonically equivalent spellings, such as a precomposed é and e plus
a combining accent) is kept as two different files, so the old one counts as
stale, and the pair is listed as ambiguous for a person to check. Folding that
expands a character, such as ß to ss, is never applied. A stale or added name
shaped like an 8.3 short name (PROGRA~1) may be a second name for a long file
on Windows, so it is also listed for a person to check, and never matched.
Reserved device names (CON, NUL, COM1, LPT1.txt, ...) are input errors.

Exit status: 0 = report printed, 1 = only with --fail-on-stale, a stale file
was found, 2 = input error (unreadable or undecodable file, or an invalid path).
"""
from __future__ import annotations

import argparse
import json
import re
import sys
import unicodedata
from dataclasses import dataclass
from pathlib import Path, PurePosixPath

DELETE_LINE = re.compile(r'^[ \t]*Delete[ \t]+"\$INSTDIR\\(?P<path>[^"]+)"[ \t]*$', re.IGNORECASE)
QUOTED_DELETE = re.compile(r'^[ \t]*Delete[ \t]+"[^"]*"[ \t]*$', re.IGNORECASE)
DIRECTIVE = re.compile(r"^[ \t]*(?P<word>[A-Za-z]+)(?:[ \t]|$)")
DRIVE = re.compile(r"^[A-Za-z]:")
# Characters Windows does not allow in a file or folder name (':' also blocks drive letters and streams).
INVALID = re.compile(r'[\x00-\x1f<>:"|?*\x7f]')
# Device names Windows reserves in any folder, with or without an extension (CON, CON.txt, com1.dll).
RESERVED = re.compile(r"^(CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|COM[0-9\u00b9\u00b2\u00b3]|LPT[0-9\u00b9\u00b2\u00b3])(\.|$)", re.IGNORECASE)
# A name shaped like an 8.3 short-name alias (PROGRA~1, EITSSE~2.DLL). On Windows it may be a second name for a long file.
SHORT_NAME = re.compile(r"^[^.~]{1,6}~[0-9]{1,6}(\.[^.]{1,3})?$")
ROOT = "."


class ManifestError(ValueError):
    """An input that cannot be read as a manifest."""


def normalize(raw: str) -> str:
    """Return a relative path with forward slashes, or raise ManifestError.

    The path is validated as written: nothing is trimmed and Unicode is not
    normalized. Accepts either separator, one pair of surrounding double
    quotes, a leading `.\\` or `./`, a leading `$INSTDIR\\`, repeated
    separators and `.` segments. Rejects leading or trailing whitespace,
    absolute paths, drive letters (in any segment), UNC paths, `..` segments,
    characters Windows forbids in names, control characters, unpaired
    surrogates, and segments ending in a dot or a space, so a manifest can
    never name a file outside the install folder or a name Windows can't hold.
    """
    shown = repr(raw)
    text = raw
    if len(text) >= 2 and text[0] == '"' and text[-1] == '"':
        text = text[1:-1]
    if not text.strip():
        raise ManifestError(f"empty path: {shown}")
    if text != text.strip():
        raise ManifestError(f"leading or trailing whitespace: {shown}")
    if any(0xD800 <= ord(ch) <= 0xDFFF for ch in text):
        raise ManifestError(f"not valid Unicode: {shown}")
    text = text.replace("\\", "/")
    if text.lower().startswith("$instdir/"):
        text = text[len("$instdir/"):]
    if text.startswith("/") or DRIVE.match(text):
        raise ManifestError(f"absolute path not allowed: {shown}")
    parts = [part for part in text.split("/") if part not in ("", ".")]
    if not parts:
        raise ManifestError(f"path names the folder itself: {shown}")
    if any(part == ".." for part in parts):
        raise ManifestError(f"'..' not allowed: {shown}")
    if any(INVALID.search(part) for part in parts):
        raise ManifestError(f"character not allowed in a Windows name (drive, stream, control or reserved): {shown}")
    if any(part != part.rstrip(" .") for part in parts):
        raise ManifestError(f"trailing dot or space in a segment: {shown}")
    if any(RESERVED.match(part.split(".")[0].rstrip(" ") + ("." if "." in part else "")) for part in parts):
        raise ManifestError(f"reserved Windows device name: {shown}")
    return "/".join(parts)


def ascii_fold(path: str) -> str:
    """Fold A-Z only. Every other code point is compared as written."""
    return path.translate(ASCII_LOWER)


ASCII_LOWER = {c: c + 32 for c in range(ord("A"), ord("Z") + 1)}


def key(path: str, case_sensitive: bool) -> str:
    return path if case_sensitive else ascii_fold(path)


def lookalike(path: str) -> str:
    """A loose key for spotting names Windows may or may not treat as one: NFC plus non-expanding upper case."""
    text = unicodedata.normalize("NFC", path)
    return "".join(u if len(u := ch.upper()) == 1 else ch for ch in text)


def decode(path: Path) -> str:
    data = path.read_bytes()
    try:
        if data.startswith(b"\xef\xbb\xbf"):
            return data[3:].decode("utf-8")
        if data.startswith((b"\xff\xfe", b"\xfe\xff")):
            return data.decode("utf-16")
        return data.decode("utf-8")
    except UnicodeDecodeError as error:
        raise ManifestError(f"{path}: not valid UTF-8 or UTF-16 text (byte {error.start})") from None


def read_text_manifest(path: Path) -> list[str]:
    entries: list[str] = []
    for number, line in enumerate(decode(path).splitlines(), 1):
        if not line.strip() or line.lstrip(" \t").startswith(("#", ";")):
            continue
        directive = DIRECTIVE.match(line)
        word = directive.group("word").lower() if directive else ""
        if word == "rmdir":
            continue
        if word == "delete":
            match = DELETE_LINE.match(line)
            if not match and QUOTED_DELETE.match(line):
                raise ManifestError(f"{path}:{number}: Delete line outside $INSTDIR")
            if not match:
                raise ManifestError(f'{path}:{number}: malformed Delete line; expected Delete "$INSTDIR\\..."')
            line = match.group("path")
        try:
            entries.append(normalize(line))
        except ManifestError as error:
            raise ManifestError(f"{path}:{number}: {error}") from None
    return entries


def read_folder(path: Path) -> list[str]:
    entries = []
    for item in sorted(path.rglob("*")):
        if item.is_file():
            try:
                entries.append(normalize(item.relative_to(path).as_posix()))
            except ManifestError as error:
                raise ManifestError(f"{path}: {error}") from None
    return entries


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
    # Different names that Windows may treat as one (non-ASCII case or Unicode normalization). Kept apart: never matched.
    loose: dict[str, list[str]] = {}
    for p in [*stale, *added]:
        loose.setdefault(lookalike(p) if not case_sensitive else unicodedata.normalize("NFC", p), []).append(p)
    ambiguous = sorted(sorted(group_) for group_ in loose.values() if len(group_) > 1)
    # A short-name-shaped path may be the same file as a long name on the other side. Never matched; listed for a person.
    short_names = sorted(p for p in [*stale, *added] if any(SHORT_NAME.match(part) for part in p.split("/")))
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
        "ambiguous": ambiguous,
        "short_names": short_names,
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
    if report["ambiguous"]:
        lines.append("")
        lines.append("Ambiguous names, kept as different files (check by hand on Windows):")
        lines.extend("  " + " | ".join(names) for names in report["ambiguous"])
    if report["short_names"]:
        lines.append("")
        lines.append("Possible 8.3 short names, kept as different files (may alias a long name; check by hand on Windows):")
        lines.extend(f"  {p}" for p in report["short_names"])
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
                        help="compare paths with case (default: ignore ASCII case only)")
    parser.add_argument("--added", action="store_true", help="also list files only in NEW")
    parser.add_argument("--json", action="store_true", help="print the report as JSON")
    parser.add_argument("--fail-on-stale", action="store_true",
                        help="exit with 1 when any stale file is found")
    args = parser.parse_args(argv)
    try:
        report = compare(load(args.old), load(args.new), args.case_sensitive)
    except (ManifestError, OSError, UnicodeError) as error:
        print(f"error: {error}", file=sys.stderr)
        return 2
    sys.stdout.write(json.dumps(report, indent=2) + "\n" if args.json else render(report, args.added))
    return 1 if args.fail_on_stale and report["stale_count"] else 0


if __name__ == "__main__":
    sys.exit(main())
