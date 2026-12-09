#!/usr/bin/env python3
"""Read-only audit of the classroom lab files and their documentation.

Checks, under a repository root:

  * companion files: every ``docs/labs/*.eits.json`` is listed in
    ``docs/labs/README.md``, has a learner handout (a page in ``docs/labs`` or
    ``docs/tutorials`` that links it) and an instructor answer key. A key is
    identified explicitly by its file name: ``docs/instructor/*-answer-key.md``
    or ``docs/instructor/*-rubric.md`` that links the lab file or its handout.
    Other instructor pages, such as a catalog, never count as a key. Files
    passed with ``--author-only`` need only the README entry.
  * answer separation: no learner handout links into ``docs/instructor``.
  * duplicate exercise IDs: two lab files with the same exercise title
    (``CustomExercise.Title``) or the same lab ``Name``, compared without case
    or repeated spaces. Learners and instructors pick labs by these names.
  * broken local links: every relative link in ``README.md`` and
    ``docs/**/*.md`` points to a file or folder that exists and, for ``#anchor``
    links into Markdown, to a heading that exists. Links are inline
    ``[text](target)``, images, reference definitions ``[label]: target``, and
    HTML ``href``/``src`` attributes, and reference links. Every kind also
    counts for the companion and separation checks.

Reference links are resolved on use, as Markdown renders them. A full
``[text][label]``, collapsed ``[label][]`` or shortcut ``[label]`` reference
counts as a link to its definition's target, on the line where it is used. A
definition ``[label]: target`` that nothing uses is not a link: it neither
satisfies a companion check nor breaks answer separation. Labels match without
case or repeated spaces, and the first definition of a label wins. A full or
collapsed reference with no definition on the page is reported; an unmatched
shortcut ``[label]`` is plain text. Supported definition syntax: up to three
spaces of indent, the label on one line, and the target either after the colon
or alone on the next line (``<target>`` or a bare target); a title, if any, is
ignored. Not supported, and not counted: a label that spans lines, and
definitions inside block quotes or list items indented by four or more spaces.

Inline links and images take a destination in ``<angle brackets>`` (spaces
allowed) or bare (balanced parentheses allowed), with an optional title in
double quotes, single quotes or parentheses. Percent-encoding such as ``%20`` is
decoded before the file is looked up. A backslash-escaped ``\\[`` is not a link,
and HTML comments are ignored. Fenced code blocks and inline code are ignored.
Not supported: indented (four-space) code blocks are scanned like text, because
they cannot be told apart from list continuations without a full Markdown
parser, so a link-like line in one may be reported.

The tool only reads files. It never writes, deletes, runs EITS or opens a
network connection. Exit status: 0 = clean, 1 = findings, 2 = usage error.
"""
from __future__ import annotations

import argparse
import json
import re
import sys
import unicodedata
from dataclasses import dataclass, asdict
from pathlib import Path
from urllib.parse import unquote

# Inline destination: <angle brackets, spaces allowed> or a bare target with balanced parentheses,
# then an optional title in "double", 'single' or (parenthesised) form.
_DEST = r"\(\s*(?:<([^<>\n]*)>|((?:[^\s()<>\\]|\\.|\([^\s()]*\))+))(?:\s+(?:\"[^\"]*\"|'[^']*'|\([^()]*\)))?\s*\)"
LINK = re.compile(r"(?<![!\\])\[(?:[^\]\\]|\\.)*\]" + _DEST)
IMAGE = re.compile(r"(?<!\\)!\[(?:[^\]\\]|\\.)*\]" + _DEST)
HTML_COMMENT = re.compile(r"<!--.*?-->", re.DOTALL)
HEADING = re.compile(r"^(#{1,6})\s+(.*?)\s*#*\s*$")
HTML_ANCHOR = re.compile(r"<a\s+(?:name|id)=\"([^\"]+)\"", re.IGNORECASE)
INLINE_CODE = re.compile(r"`[^`]*`")
REF_DEF = re.compile(r"^ {0,3}\[((?:[^\]\\]|\\.)+)\]:[ \t]*(?:<([^>]*)>|(\S+))?")
DEF_TARGET = re.compile(r"^[ \t]*(?:<([^>]*)>|(\S+))")
SHORTCUT = re.compile(r"(?<![\]\\])\[((?:[^\]\\]|\\.)+)\](?![\[(:])")
REF_USE = re.compile(r"(?<![\]\\])\[((?:[^\]\\]|\\.)+)\]\[((?:[^\]\\]|\\.)*)\]")
HTML_LINK = re.compile(r"<(?:a|img|link|source)\b[^>]*?\s(?:href|src)\s*=\s*[\"']([^\"']+)[\"']", re.IGNORECASE)
KEY_NAME = re.compile(r".+-(answer-key|rubric)\.md$", re.IGNORECASE)
FENCE = re.compile(r"^\s*(```|~~~)")


@dataclass(frozen=True)
class Finding:
    check: str      # companion | separation | duplicate-id | broken-link | unreadable
    path: str       # repo-relative, forward slashes
    line: int       # 0 when not tied to a line
    message: str


def rel(root: Path, path: Path) -> str:
    return path.relative_to(root).as_posix()


def inline_target(m: re.Match) -> str:
    """The destination of a LINK or IMAGE match, angle-bracketed or bare."""
    return m.group(1) if m.group(1) is not None else m.group(2)


def strip_code(text: str) -> list[tuple[int, str]]:
    """Return (line number, text) with HTML comments, fenced blocks and inline code removed."""
    # Blank out comments but keep their newlines, so line numbers stay right.
    text = HTML_COMMENT.sub(lambda m: re.sub(r"[^\n]", " ", m.group(0)), text)
    out, fenced = [], False
    for number, line in enumerate(text.splitlines(), 1):
        if FENCE.match(line):
            fenced = not fenced
            continue
        if not fenced:
            out.append((number, INLINE_CODE.sub("", line)))
    return out


def slug(heading: str) -> str:
    """GitHub-style heading anchor."""
    text = re.sub(r"\[([^\]]*)\]\([^)]*\)", r"\1", heading)  # [text](url) -> text
    text = re.sub(r"<[^>]+>", "", text).strip().lower()
    kept = []
    for ch in text:
        if ch in " -_" or unicodedata.category(ch)[0] in "LN":
            kept.append("-" if ch == " " else ch)
    return "".join(kept)


def anchors(path: Path, cache: dict[Path, set[str]]) -> set[str]:
    if path not in cache:
        found: set[str] = set()
        counts: dict[str, int] = {}
        for _, line in strip_code(path.read_text(encoding="utf-8")):
            found.update(a.lower() for a in HTML_ANCHOR.findall(line))
            m = HEADING.match(line)
            if m:
                base = slug(m.group(2))
                n = counts.get(base, 0)
                counts[base] = n + 1
                found.add(base if n == 0 else f"{base}-{n}")
        cache[path] = found
    return cache[path]


def label(text: str) -> str:
    return " ".join(text.split()).casefold()


def definitions(lines: list[tuple[int, str]]) -> tuple[dict[str, str], set[int]]:
    """Reference definitions on a page: label -> target (first wins), and the line numbers they occupy."""
    defs: dict[str, str] = {}
    used_lines: set[int] = set()
    for i, (number, line) in enumerate(lines):
        if number in used_lines or not (m := REF_DEF.match(line)):
            continue
        target = m.group(2) if m.group(2) is not None else m.group(3)
        lines_taken = {number}
        if target is None:
            # The target may sit alone on the next line.
            if i + 1 < len(lines) and lines[i + 1][0] == number + 1 and (t := DEF_TARGET.match(lines[i + 1][1])):
                target = t.group(1) if t.group(1) is not None else t.group(2)
                lines_taken.add(number + 1)
            else:
                continue
        used_lines |= lines_taken
        defs.setdefault(label(m.group(1)), target)
    return defs, used_lines


def references(path: Path) -> list[tuple[int, str, str | None]]:
    """Reference uses on a page: (line, label, target or None when undefined). Unmatched shortcuts are text."""
    lines = strip_code(path.read_text(encoding="utf-8"))
    defs, def_lines = definitions(lines)
    out = []
    for number, line in lines:
        if number in def_lines:
            continue
        for rx in (LINK, IMAGE):
            line = rx.sub(lambda m: " " * len(m.group(0)), line)
        def full(m):
            name = m.group(2) if m.group(2).strip() else m.group(1)
            out.append((number, name, defs.get(label(name))))
            return " " * len(m.group(0))
        line = REF_USE.sub(full, line)
        for m in SHORTCUT.finditer(line):
            if (target := defs.get(label(m.group(1)))) is not None:
                out.append((number, m.group(1), target))
    return sorted(out, key=lambda r: r[0])


def links(path: Path) -> list[tuple[int, str]]:
    """Every link target on a page: inline, image, HTML, and reference links resolved on use."""
    out = []
    for number, line in strip_code(path.read_text(encoding="utf-8")):
        for rx in (LINK, IMAGE):
            out.extend((number, inline_target(m)) for m in rx.finditer(line))
        out.extend((number, m.group(1)) for m in HTML_LINK.finditer(line))
    out.extend((number, target) for number, _, target in references(path) if target is not None)
    return sorted(out, key=lambda r: r[0])


def undefined_references(path: Path) -> list[tuple[int, str]]:
    """Full and collapsed references whose label has no definition on the page."""
    return [(number, name) for number, name, target in references(path) if target is None]


def is_external(target: str) -> bool:
    return bool(re.match(r"^[a-zA-Z][a-zA-Z0-9+.-]*:", target)) or target.startswith("//")


def resolve(source: Path, target: str) -> tuple[Path, str]:
    file_part, _, anchor = target.partition("#")
    file_part = unquote(file_part)  # %20 and friends name the same file as a literal space
    dest = source if not file_part else (source.parent / file_part)
    return dest, anchor


def markdown_files(root: Path) -> list[Path]:
    files = [root / "README.md"] if (root / "README.md").is_file() else []
    docs = root / "docs"
    if docs.is_dir():
        files.extend(sorted(docs.rglob("*.md")))
    return files


def inside(path: Path, folder: Path) -> bool:
    try:
        path.resolve().relative_to(folder.resolve())
        return True
    except ValueError:
        return False


def check_links(root: Path, findings: list[Finding]) -> None:
    cache: dict[Path, set[str]] = {}
    for page in markdown_files(root):
        for line, target in links(page):
            if is_external(target):
                continue
            dest, anchor = resolve(page, target)
            if not inside(dest, root):
                findings.append(Finding("broken-link", rel(root, page), line, f"{target} points outside the repository"))
                continue
            if not dest.exists():
                findings.append(Finding("broken-link", rel(root, page), line, f"{target}: file not found"))
                continue
            if anchor and dest.suffix.lower() == ".md" and dest.is_file():
                if anchor.lower() not in anchors(dest, cache):
                    findings.append(Finding("broken-link", rel(root, page), line, f"{target}: no heading for #{anchor}"))
        for line, name in undefined_references(page):
            findings.append(Finding("broken-link", rel(root, page), line, f"[{name}]: reference has no definition on this page"))


def norm(name: str) -> str:
    return " ".join(name.split()).casefold()


def linked_from(root: Path, pages: list[Path], targets: set[Path]) -> list[Path]:
    hits = []
    for page in pages:
        for _, target in links(page):
            if is_external(target):
                continue
            dest, _ = resolve(page, target)
            if dest.resolve() in targets:
                hits.append(page)
                break
    return hits


def check_labs(root: Path, author_only: set[str], findings: list[Finding]) -> None:
    labs_dir, tutorials, instructor = root / "docs" / "labs", root / "docs" / "tutorials", root / "docs" / "instructor"
    lab_files = sorted(labs_dir.glob("*.eits.json")) if labs_dir.is_dir() else []
    readme = labs_dir / "README.md"
    handout_pages = sorted(p for p in labs_dir.glob("*.md") if p.name != "README.md") if labs_dir.is_dir() else []
    handout_pages += sorted(tutorials.glob("*.md")) if tutorials.is_dir() else []
    key_pages = sorted(p for p in instructor.rglob("*.md") if KEY_NAME.match(p.name)) if instructor.is_dir() else []

    for name in sorted(author_only - {p.name for p in lab_files}):
        findings.append(Finding("companion", f"docs/labs/{name}", 0, "--author-only names a lab file that does not exist"))

    seen: dict[tuple[str, str], str] = {}
    for lab in lab_files:
        where = rel(root, lab)
        try:
            data = json.loads(lab.read_text(encoding="utf-8"))
        except (OSError, UnicodeDecodeError, json.JSONDecodeError) as error:
            findings.append(Finding("unreadable", where, 0, f"not valid JSON: {error}"))
            continue
        if not isinstance(data, dict):
            findings.append(Finding("unreadable", where, 0, "top level is not a JSON object"))
            continue
        exercise = data.get("CustomExercise")
        ids = [("lab name", data.get("Name"))]
        ids.append(("exercise title", exercise.get("Title") if isinstance(exercise, dict) else None))
        for kind, value in ids:
            if not isinstance(value, str) or not value.strip():
                findings.append(Finding("duplicate-id", where, 0, f"missing {kind}"))
                continue
            key = (kind, norm(value))
            if key in seen:
                findings.append(Finding("duplicate-id", where, 0, f"{kind} {value!r} is also used by {seen[key]}"))
            else:
                seen[key] = where

        me = {lab.resolve()}
        if not readme.is_file() or not linked_from(root, [readme], me):
            findings.append(Finding("companion", where, 0, "not listed in docs/labs/README.md"))
        if lab.name in author_only:
            continue
        handouts = linked_from(root, handout_pages, me)
        if not handouts:
            findings.append(Finding("companion", where, 0, "no learner handout in docs/labs or docs/tutorials links this lab file"))
        keyed = me | {h.resolve() for h in handouts}
        if not linked_from(root, key_pages, keyed):
            findings.append(Finding("companion", where, 0, "no instructor answer key (docs/instructor/*-answer-key.md or *-rubric.md) links this lab file or its handout"))

    for page in handout_pages:
        for line, target in links(page):
            if is_external(target):
                continue
            dest, _ = resolve(page, target)
            if instructor.is_dir() and inside(dest, instructor):
                findings.append(Finding("separation", rel(root, page), line, f"learner handout links instructor material: {target}"))


def audit(root: Path, author_only: set[str]) -> list[Finding]:
    findings: list[Finding] = []
    check_labs(root, author_only, findings)
    check_links(root, findings)
    return sorted(set(findings), key=lambda f: (f.check, f.path, f.line, f.message))


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    parser.add_argument("--repo", type=Path, default=Path(__file__).resolve().parent.parent,
                        help="repository root (default: the checkout this script is in)")
    parser.add_argument("--author-only", action="append", default=[], metavar="FILE",
                        help="lab file name in docs/labs that is an author resource, not a learner lab (repeatable)")
    parser.add_argument("--json", action="store_true", help="print findings as JSON")
    args = parser.parse_args(argv)
    root = args.repo
    if not (root / "docs").is_dir():
        print(f"error: {root} has no docs folder", file=sys.stderr)
        return 2
    findings = audit(root, set(args.author_only))
    if args.json:
        print(json.dumps([asdict(f) for f in findings], indent=2))
    else:
        for f in findings:
            print(f"{f.check}: {f.path}{':' + str(f.line) if f.line else ''}: {f.message}")
        print(f"{len(findings)} finding(s)" if findings else "clean: no findings")
    return 1 if findings else 0


if __name__ == "__main__":
    sys.exit(main())
