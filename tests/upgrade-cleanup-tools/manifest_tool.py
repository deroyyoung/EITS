"""Offline read-only payload manifest builder and validator for EITS.

Implements docs/developer/payload-manifest-format.md using only Python 3.9+
stdlib and reusing scripts/compare-publish-manifests.py for path validation,
ASCII-only case folding, Unicode lookalike detection, and 8.3 short-name rules.

Read-only with respect to publish/install trees: never deletes, moves, or
modifies input files, never runs NSIS, and never opens a network connection.
"""
from __future__ import annotations

import argparse
import hashlib
import importlib.util
import json
import os
import re
import sys
from dataclasses import dataclass
from pathlib import Path, PurePosixPath
from typing import Any, Iterable

REPO_ROOT = Path(__file__).resolve().parents[2]
_CPM_PATH = REPO_ROOT / "scripts" / "compare-publish-manifests.py"
_spec = importlib.util.spec_from_file_location("eits_cpm_manifest_tool", _CPM_PATH)
assert _spec is not None and _spec.loader is not None
cpm = importlib.util.module_from_spec(_spec)
sys.modules[_spec.name] = cpm
_spec.loader.exec_module(cpm)

SCHEMA_VERSION = 1
VALID_BASELINE_KINDS = frozenset({"published_release", "internal_test_baseline", "synthetic_fixture"})
RELEASE_ID_RE = re.compile(r"^[A-Za-z0-9._-]+$")
GIT_SHA_RE = re.compile(r"^[0-9a-f]{40}$")
SHA256_RE = re.compile(r"^[0-9a-f]{64}$")
UNINSTALLER_KEY = "uninstall.exe"


@dataclass(frozen=True)
class ValidationIssue:
    code: str
    message: str


class ManifestBuildError(ValueError):
    """Raised when a synthetic publish directory cannot produce a valid manifest."""


def sha256_file(path: Path) -> tuple[str, int]:
    h = hashlib.sha256()
    size = 0
    with path.open("rb") as fh:
        while chunk := fh.read(65536):
            h.update(chunk)
            size += len(chunk)
    return h.hexdigest(), size


def _ancestors(path: str) -> list[str]:
    parents: list[str] = []
    cur = PurePosixPath(path).parent
    while str(cur) != ".":
        parents.append(str(cur))
        cur = cur.parent
    return parents


def _detect_ambiguous_and_short(paths: Iterable[str]) -> tuple[list[tuple[str, ...]], list[str]]:
    by_folded: dict[str, str] = {}
    for p in sorted(set(paths)):
        by_folded.setdefault(cpm.ascii_fold(p), p)
    loose: dict[str, list[str]] = {}
    for display in by_folded.values():
        loose.setdefault(cpm.lookalike(display), []).append(display)
    ambiguous = sorted(tuple(sorted(g)) for g in loose.values() if len(g) > 1)
    short_names = sorted(
        p for p in set(paths) if any(cpm.SHORT_NAME.match(seg) for seg in p.split("/"))
    )
    return ambiguous, short_names


def validate_manifest(data: Any) -> list[ValidationIssue]:
    """Validate a manifest dictionary against schema_version 1. Returns [] if valid."""
    issues: list[ValidationIssue] = []
    if not isinstance(data, dict):
        return [ValidationIssue("invalid_schema", "manifest root must be a JSON object")]

    if data.get("schema_version") != SCHEMA_VERSION:
        issues.append(ValidationIssue("invalid_schema_version", f"expected schema_version == {SCHEMA_VERSION}"))

    release_id = data.get("release_id")
    if not isinstance(release_id, str) or not RELEASE_ID_RE.match(release_id):
        issues.append(ValidationIssue("invalid_release_id", f"invalid release_id: {release_id!r}"))

    baseline_kind = data.get("baseline_kind")
    if baseline_kind not in VALID_BASELINE_KINDS:
        issues.append(ValidationIssue("invalid_baseline_kind", f"invalid baseline_kind: {baseline_kind!r}"))

    source_sha = data.get("source_sha")
    if not isinstance(source_sha, str) or not GIT_SHA_RE.match(source_sha):
        issues.append(ValidationIssue("invalid_source_sha", f"source_sha must be 40 lowercase hex chars: {source_sha!r}"))

    sdk_version = data.get("sdk_version")
    if not isinstance(sdk_version, str) or not sdk_version.strip():
        issues.append(ValidationIssue("invalid_sdk_version", "sdk_version must be a non-empty string"))

    tfm = data.get("target_framework")
    if not isinstance(tfm, str) or not tfm.strip():
        issues.append(ValidationIssue("invalid_target_framework", "target_framework must be a non-empty string"))

    rid = data.get("runtime_identifier")
    if rid != "win-x64":
        issues.append(ValidationIssue("invalid_runtime_identifier", f"expected runtime_identifier 'win-x64', got {rid!r}"))

    installer_sha = data.get("installer_sha256")
    if installer_sha is None:
        if baseline_kind in ("published_release", "internal_test_baseline"):
            issues.append(ValidationIssue("missing_installer_sha256", f"installer_sha256 is required for {baseline_kind}"))
    elif not isinstance(installer_sha, str) or not SHA256_RE.match(installer_sha):
        issues.append(ValidationIssue("invalid_installer_sha256", f"invalid installer_sha256: {installer_sha!r}"))

    uninst = data.get("uninstaller_evidence")
    if uninst is None:
        if baseline_kind in ("published_release", "internal_test_baseline"):
            issues.append(ValidationIssue("missing_uninstaller_evidence", f"uninstaller_evidence is required for {baseline_kind}"))
    elif not isinstance(uninst, dict):
        issues.append(ValidationIssue("invalid_uninstaller_evidence", "uninstaller_evidence must be an object or null"))
    else:
        u_path = uninst.get("relative_path")
        u_sha = uninst.get("sha256")
        u_size = uninst.get("size_bytes")
        if u_path != "Uninstall.exe":
            issues.append(ValidationIssue("invalid_uninstaller_evidence", f"uninstaller relative_path must be 'Uninstall.exe', got {u_path!r}"))
        if not isinstance(u_sha, str) or not SHA256_RE.match(u_sha):
            issues.append(ValidationIssue("invalid_uninstaller_evidence", f"invalid uninstaller sha256: {u_sha!r}"))
        if not isinstance(u_size, int) or isinstance(u_size, bool) or u_size < 0:
            issues.append(ValidationIssue("invalid_uninstaller_evidence", f"invalid uninstaller size_bytes: {u_size!r}"))

    files = data.get("files")
    if not isinstance(files, dict) or not files:
        issues.append(ValidationIssue("invalid_files", "files must be a non-empty object"))
        return issues

    folded_files: dict[str, str] = {}
    implied_dirs: dict[str, str] = {}
    all_paths: list[str] = []

    for raw_path, meta in files.items():
        if not isinstance(raw_path, str):
            issues.append(ValidationIssue("invalid_path", f"non-string path key: {raw_path!r}"))
            continue
        try:
            norm = cpm.normalize(raw_path)
        except cpm.ManifestError as exc:
            issues.append(ValidationIssue("unsafe_path", str(exc)))
            continue
        if norm != raw_path:
            issues.append(ValidationIssue("non_canonical_path", f"path {raw_path!r} must be stored canonically as {norm!r}"))
        folded = cpm.ascii_fold(norm)
        if folded == UNINSTALLER_KEY:
            issues.append(ValidationIssue("uninstaller_in_payload", "Uninstall.exe must not appear in files; use uninstaller_evidence"))
            continue
        if folded in folded_files:
            issues.append(ValidationIssue("duplicate_identity", f"{norm!r} collides with {folded_files[folded]!r}"))
            continue
        folded_files[folded] = norm
        all_paths.append(norm)

        for parent in _ancestors(norm):
            p_fold = cpm.ascii_fold(parent)
            if p_fold in implied_dirs and implied_dirs[p_fold] != parent:
                issues.append(ValidationIssue("duplicate_identity", f"directory {parent!r} collides with {implied_dirs[p_fold]!r}"))
            else:
                implied_dirs[p_fold] = parent

        if not isinstance(meta, dict):
            issues.append(ValidationIssue("invalid_file_entry", f"entry for {norm!r} must be an object"))
            continue
        f_sha = meta.get("sha256")
        f_size = meta.get("size_bytes")
        if not isinstance(f_sha, str) or not SHA256_RE.match(f_sha):
            issues.append(ValidationIssue("invalid_file_hash", f"invalid sha256 for {norm!r}"))
        if not isinstance(f_size, int) or isinstance(f_size, bool) or f_size < 0:
            issues.append(ValidationIssue("invalid_file_size", f"invalid size_bytes for {norm!r}"))

    # Check controlled_directories matches implied_dirs exactly.
    ctrl_dirs = data.get("controlled_directories")
    if not isinstance(ctrl_dirs, list) or not all(isinstance(d, str) for d in ctrl_dirs):
        issues.append(ValidationIssue("invalid_controlled_directories", "controlled_directories must be a list of strings"))
    else:
        folded_ctrl: dict[str, str] = {}
        for raw_dir in ctrl_dirs:
            try:
                norm_dir = cpm.normalize(raw_dir)
            except cpm.ManifestError as exc:
                issues.append(ValidationIssue("unsafe_path", f"controlled_directories: {exc}"))
                continue
            if norm_dir != raw_dir:
                issues.append(ValidationIssue("non_canonical_path", f"directory {raw_dir!r} must be canonical {norm_dir!r}"))
            d_fold = cpm.ascii_fold(norm_dir)
            if d_fold in folded_ctrl:
                issues.append(ValidationIssue("duplicate_identity", f"duplicate controlled directory {norm_dir!r}"))
                continue
            folded_ctrl[d_fold] = norm_dir
            all_paths.append(norm_dir)
            if d_fold == UNINSTALLER_KEY:
                issues.append(ValidationIssue("path_type_collision", "controlled directory collides with Uninstall.exe"))

        if set(folded_ctrl.keys()) != set(implied_dirs.keys()):
            missing = sorted(implied_dirs[k] for k in set(implied_dirs) - set(folded_ctrl))
            extra = sorted(folded_ctrl[k] for k in set(folded_ctrl) - set(implied_dirs))
            issues.append(
                ValidationIssue(
                    "controlled_directories_mismatch",
                    f"controlled_directories mismatch (missing={missing}, extra={extra})",
                )
            )

        # File/directory collisions between files and controlled_directories.
        for k in sorted(set(folded_files.keys()) & set(folded_ctrl.keys())):
            issues.append(
                ValidationIssue(
                    "path_type_collision",
                    f"path {folded_files[k]!r} is both a file and a controlled directory",
                )
            )

    # Also catch file/dir collisions via implied_dirs even if controlled_directories was bad.
    for k in sorted(set(folded_files.keys()) & set(implied_dirs.keys())):
        msg = f"path {folded_files[k]!r} is both a file and an ancestor directory"
        if not any(i.code == "path_type_collision" and folded_files[k] in i.message for i in issues):
            issues.append(ValidationIssue("path_type_collision", msg))

    # Ambiguous Unicode/non-ASCII pairs and 8.3 short names across all files & dirs.
    all_paths.extend(implied_dirs.values())
    ambiguous, short_names = _detect_ambiguous_and_short(all_paths)
    for pair in ambiguous:
        issues.append(ValidationIssue("ambiguous_identity", f"ambiguous path pair: {' | '.join(pair)}"))
    for sn in short_names:
        issues.append(ValidationIssue("short_name_alias", f"possible 8.3 short name: {sn!r}"))

    return issues


def build_manifest(
    publish_dir: Path,
    *,
    release_id: str,
    baseline_kind: str,
    source_sha: str,
    sdk_version: str,
    target_framework: str,
    runtime_identifier: str = "win-x64",
    installer_path: Path | None = None,
    uninstaller_path: Path | None = None,
) -> dict[str, Any]:
    """Build and validate a canonical manifest dictionary from a publish directory (read-only)."""
    if publish_dir.is_symlink() or not publish_dir.is_dir():
        raise ManifestBuildError(f"publish_dir must be a real directory (not a symlink): {publish_dir}")

    files: dict[str, dict[str, Any]] = {}
    folded_seen: dict[str, str] = {}
    dir_seen: dict[str, str] = {}

    for dirpath, dirnames, filenames in os.walk(publish_dir, topdown=True, followlinks=False):
        current = Path(dirpath)
        rel_dir = current.relative_to(publish_dir)
        for name in sorted(dirnames):
            entry = current / name
            rel = (rel_dir / name).as_posix() if rel_dir != Path(".") else name
            if entry.is_symlink():
                raise ManifestBuildError(f"reparse point / symlink not allowed in publish_dir: {rel}")
            norm_dir = cpm.normalize(rel)
            d_fold = cpm.ascii_fold(norm_dir)
            if d_fold in dir_seen and dir_seen[d_fold] != norm_dir:
                raise ManifestBuildError(f"duplicate folded directory in publish_dir: {dir_seen[d_fold]!r} vs {norm_dir!r}")
            dir_seen[d_fold] = norm_dir
        for name in sorted(filenames):
            entry = current / name
            rel = (rel_dir / name).as_posix() if rel_dir != Path(".") else name
            if entry.is_symlink():
                raise ManifestBuildError(f"reparse point / symlink not allowed in publish_dir: {rel}")
            norm = cpm.normalize(rel)
            f_fold = cpm.ascii_fold(norm)
            if f_fold in folded_seen:
                raise ManifestBuildError(f"duplicate folded file in publish_dir: {folded_seen[f_fold]!r} vs {norm!r}")
            folded_seen[f_fold] = norm
            digest, size = sha256_file(entry)
            files[norm] = {"sha256": digest, "size_bytes": size}

    controlled_dirs = sorted(
        {parent for p in files for parent in _ancestors(p)},
        key=lambda d: (d.casefold(), d),
    )

    installer_sha256: str | None = None
    if installer_path is not None:
        if installer_path.is_symlink() or not installer_path.is_file():
            raise ManifestBuildError(f"installer_path must be a real file: {installer_path}")
        installer_sha256, _ = sha256_file(installer_path)

    uninstaller_evidence: dict[str, Any] | None = None
    if uninstaller_path is not None:
        if uninstaller_path.is_symlink() or not uninstaller_path.is_file():
            raise ManifestBuildError(f"uninstaller_path must be a real file: {uninstaller_path}")
        u_sha, u_size = sha256_file(uninstaller_path)
        uninstaller_evidence = {
            "relative_path": "Uninstall.exe",
            "sha256": u_sha,
            "size_bytes": u_size,
        }

    manifest = {
        "schema_version": SCHEMA_VERSION,
        "release_id": release_id,
        "baseline_kind": baseline_kind,
        "source_sha": source_sha,
        "sdk_version": sdk_version,
        "target_framework": target_framework,
        "runtime_identifier": runtime_identifier,
        "installer_sha256": installer_sha256,
        "uninstaller_evidence": uninstaller_evidence,
        "controlled_directories": controlled_dirs,
        "files": dict(sorted(files.items())),
    }

    issues = validate_manifest(manifest)
    if issues:
        raise ManifestBuildError("; ".join(f"{i.code}: {i.message}" for i in issues))
    return manifest


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="Offline EITS payload manifest builder and validator.")
    sub = parser.add_subparsers(dest="cmd", required=True)

    v = sub.add_parser("validate", help="Validate an existing manifest JSON file (read-only).")
    v.add_argument("manifest", type=Path)

    b = sub.add_parser("build", help="Build and validate a manifest JSON from a publish directory.")
    b.add_argument("publish_dir", type=Path)
    b.add_argument("--release-id", required=True)
    b.add_argument("--baseline-kind", required=True, choices=sorted(VALID_BASELINE_KINDS))
    b.add_argument("--source-sha", required=True)
    b.add_argument("--sdk-version", required=True)
    b.add_argument("--target-framework", required=True)
    b.add_argument("--installer", type=Path)
    b.add_argument("--uninstaller", type=Path)
    b.add_argument("--output", type=Path)

    args = parser.parse_args(argv)
    try:
        if args.cmd == "validate":
            data = json.loads(args.manifest.read_text(encoding="utf-8"))
            issues = validate_manifest(data)
            if issues:
                for issue in issues:
                    print(f"error [{issue.code}]: {issue.message}", file=sys.stderr)
                return 2
            print(f"OK: {args.manifest} ({len(data['files'])} files)")
            return 0

        manifest = build_manifest(
            args.publish_dir,
            release_id=args.release_id,
            baseline_kind=args.baseline_kind,
            source_sha=args.source_sha,
            sdk_version=args.sdk_version,
            target_framework=args.target_framework,
            installer_path=args.installer,
            uninstaller_path=args.uninstaller,
        )
        rendered = json.dumps(manifest, indent=2) + "\n"
        if args.output:
            args.output.write_text(rendered, encoding="utf-8")
        else:
            sys.stdout.write(rendered)
        return 0
    except (ManifestBuildError, cpm.ManifestError, OSError, json.JSONDecodeError) as exc:
        print(f"error: {exc}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    sys.exit(main())
