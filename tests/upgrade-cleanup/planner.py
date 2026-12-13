"""Read-only preflight planner for EITS installer upgrade cleanup.

This module is a pure design-verification prototype used by the synthetic
regression tests in tests/upgrade-cleanup/. It NEVER deletes, moves, or writes
any file on disk, never runs NSIS, and never opens a network connection.

Path normalization, ASCII-only case folding, Unicode lookalike detection, and
8.3 short-name detection are reused directly from
scripts/compare-publish-manifests.py so offline QA and cleanup planning share
one path-identity policy.

1.0 policy defaults reflected here:
- Canonical default per-user install root (%LOCALAPPDATA%\\Programs\\EITS) for
  the same non-elevated user only; refuse /D= custom destinations, machine-wide
  paths, elevated contexts, or unverified user contexts.
- In production mode, only manifests with baseline_kind == "published_release"
  are trusted; QA-only internal_test_baseline / beta manifests never authorize
  1.0 automatic cleanup (1.0 production trust list is empty).
- Require Uninstall.exe to be present, readable, and match the trusted baseline
  uninstaller_sha256 before planning any cleanup (missing, unreadable, or
  mismatched all refuse with zero mutations).
- Refuse any mixed or interrupted install state (including when an unauthenticated
  on-disk journal names valid release IDs) and direct the user to
  docs/upgrade-recovery.md.
- Preserve unowned user-created files AND unowned empty subdirectories (and all
  their ancestors).
- Fail closed on directory ambiguity, 8.3 short-name directories, and any
  file/directory path-type collision.
"""
from __future__ import annotations

import hashlib
import importlib.util
import json
import os
import re
import sys
from dataclasses import dataclass, field
from pathlib import Path, PurePosixPath
from typing import Iterable

REPO_ROOT = Path(__file__).resolve().parents[2]
_CPM_PATH = REPO_ROOT / "scripts" / "compare-publish-manifests.py"
_spec = importlib.util.spec_from_file_location("eits_compare_publish_manifests", _CPM_PATH)
assert _spec is not None and _spec.loader is not None
cpm = importlib.util.module_from_spec(_spec)
sys.modules[_spec.name] = cpm
_spec.loader.exec_module(cpm)

SHA256_RE = re.compile(r"^[0-9a-f]{64}$")
UNINSTALLER_KEY = "uninstall.exe"
RECOVERY_GUIDE = "docs/upgrade-recovery.md"
CANONICAL_INSTALL_ROOT_SCOPE = "default_per_user"


@dataclass(frozen=True)
class PayloadManifest:
    """Trusted build-time payload manifest mapping relative path -> lowercase sha256."""

    release_id: str
    files: dict[str, str]
    uninstaller_sha256: str | None = None
    baseline_kind: str = "synthetic_fixture"

    @classmethod
    def from_json_file(cls, path: Path) -> "PayloadManifest":
        data = json.loads(path.read_text(encoding="utf-8"))
        return cls(
            release_id=str(data["release_id"]),
            files=dict(data["files"]),
            uninstaller_sha256=data.get("uninstaller_sha256"),
            baseline_kind=str(data.get("baseline_kind", "synthetic_fixture")),
        )


@dataclass(frozen=True)
class UpgradeJournal:
    """On-disk journal left by an interrupted upgrade.

    Under the 1.0 refuse-only policy, an unauthenticated on-disk journal is
    never accepted as authority to resume or delete files.
    """

    source_baseline_id: str
    target_id: str
    phase: str


@dataclass(frozen=True)
class InstallSnapshot:
    """Read-only snapshot of an install directory ($INSTDIR) and execution scope."""

    files: dict[str, str] = field(default_factory=dict)
    dirs: frozenset[str] = field(default_factory=frozenset)
    reparse_points: frozenset[str] = field(default_factory=frozenset)
    locked_paths: frozenset[str] = field(default_factory=frozenset)
    unreadable_paths: frozenset[str] = field(default_factory=frozenset)
    install_root_scope: str = CANONICAL_INSTALL_ROOT_SCOPE
    is_elevated: bool = False
    user_context_verified: bool = True


@dataclass(frozen=True)
class PlanResult:
    """Result of read-only upgrade cleanup preflight."""

    decision: str  # "proceed" | "noop" | "refuse"
    matched_baseline_id: str | None = None
    reason_codes: tuple[str, ...] = ()
    delete_files: tuple[str, ...] = ()
    remove_empty_dirs: tuple[str, ...] = ()
    preserve_files: tuple[str, ...] = ()
    preserve_dirs: tuple[str, ...] = ()
    ambiguous_paths: tuple[tuple[str, ...], ...] = ()
    short_names: tuple[str, ...] = ()
    diagnostics: tuple[str, ...] = ()


def sha256_bytes(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def snapshot_directory(
    install_root: Path,
    *,
    locked_paths: Iterable[str] = (),
    ancestor_reparse_points: bool = False,
    install_root_scope: str = CANONICAL_INSTALL_ROOT_SCOPE,
    is_elevated: bool = False,
    user_context_verified: bool = True,
) -> InstallSnapshot:
    """Build an InstallSnapshot from a real directory without mutating anything.

    Uses lstat / is_symlink so symlinks and junctions are recorded in
    reparse_points and never traversed or followed. Unreadable files are
    recorded in unreadable_paths rather than raising.
    """
    reparse_points: set[str] = set()
    files: dict[str, str] = {}
    dirs: set[str] = set()
    unreadable: set[str] = set()

    if ancestor_reparse_points:
        reparse_points.add("<ancestor>")

    if install_root.is_symlink():
        reparse_points.add(".")
        return InstallSnapshot(
            files=files,
            dirs=frozenset(dirs),
            reparse_points=frozenset(reparse_points),
            locked_paths=frozenset(locked_paths),
            unreadable_paths=frozenset(unreadable),
            install_root_scope=install_root_scope,
            is_elevated=is_elevated,
            user_context_verified=user_context_verified,
        )

    if not install_root.exists():
        return InstallSnapshot(
            files=files,
            dirs=frozenset(dirs),
            reparse_points=frozenset(reparse_points),
            locked_paths=frozenset(locked_paths),
            unreadable_paths=frozenset(unreadable),
            install_root_scope=install_root_scope,
            is_elevated=is_elevated,
            user_context_verified=user_context_verified,
        )

    if not install_root.is_dir():
        reparse_points.add(".")
        return InstallSnapshot(
            files=files,
            dirs=frozenset(dirs),
            reparse_points=frozenset(reparse_points),
            locked_paths=frozenset(locked_paths),
            unreadable_paths=frozenset(unreadable),
            install_root_scope=install_root_scope,
            is_elevated=is_elevated,
            user_context_verified=user_context_verified,
        )

    for dirpath, dirnames, filenames in os.walk(install_root, topdown=True, followlinks=False):
        current = Path(dirpath)
        rel_dir = current.relative_to(install_root)

        kept_dirnames: list[str] = []
        for name in sorted(dirnames):
            entry = current / name
            rel = (rel_dir / name).as_posix() if rel_dir != Path(".") else name
            if entry.is_symlink():
                reparse_points.add(rel)
            else:
                dirs.add(rel)
                kept_dirnames.append(name)
        dirnames[:] = kept_dirnames

        for name in sorted(filenames):
            entry = current / name
            rel = (rel_dir / name).as_posix() if rel_dir != Path(".") else name
            if entry.is_symlink():
                reparse_points.add(rel)
            else:
                try:
                    files[rel] = sha256_bytes(entry.read_bytes())
                except OSError:
                    unreadable.add(rel)

    return InstallSnapshot(
        files=files,
        dirs=frozenset(dirs),
        reparse_points=frozenset(reparse_points),
        locked_paths=frozenset(locked_paths),
        unreadable_paths=frozenset(unreadable),
        install_root_scope=install_root_scope,
        is_elevated=is_elevated,
        user_context_verified=user_context_verified,
    )


def _ancestors(path: str) -> list[str]:
    """Return all parent directories of a normalized relative path, excluding '.'."""
    parents: list[str] = []
    current = PurePosixPath(path).parent
    while str(current) != ".":
        parents.append(str(current))
        current = current.parent
    return parents


def _validate_manifest(
    manifest: PayloadManifest,
    label: str,
) -> tuple[dict[str, tuple[str, str]], dict[str, str], list[str], list[str]]:
    """Return (file_index, dir_index, reason_codes, diagnostics)."""
    indexed: dict[str, tuple[str, str]] = {}
    dir_index: dict[str, str] = {}
    reasons: list[str] = []
    diagnostics: list[str] = []

    if manifest.uninstaller_sha256 is not None:
        if not isinstance(manifest.uninstaller_sha256, str) or not SHA256_RE.match(
            manifest.uninstaller_sha256
        ):
            reasons.append("invalid_manifest_hash")
            diagnostics.append(f"{label}: invalid SHA-256 for uninstaller_sha256")

    for raw_path, digest in manifest.files.items():
        try:
            normalized = cpm.normalize(raw_path)
        except cpm.ManifestError as exc:
            reasons.append("invalid_manifest_path")
            diagnostics.append(f"{label}: {exc}")
            continue

        if not isinstance(digest, str) or not SHA256_RE.match(digest):
            reasons.append("invalid_manifest_hash")
            diagnostics.append(f"{label}: invalid SHA-256 for {normalized!r}")
            continue

        folded = cpm.ascii_fold(normalized)
        if folded in indexed:
            reasons.append("duplicate_manifest_entry")
            diagnostics.append(
                f"{label}: duplicate path identity {normalized!r} collides with {indexed[folded][0]!r}"
            )
            continue

        indexed[folded] = (normalized, digest)
        for parent in _ancestors(normalized):
            dir_index.setdefault(cpm.ascii_fold(parent), parent)

    for folded, (display_path, _) in indexed.items():
        if folded in dir_index:
            reasons.append("path_type_collision")
            diagnostics.append(
                f"{label}: path {display_path!r} is both a file and a parent directory"
            )

    return indexed, dir_index, reasons, diagnostics


def _detect_ambiguous_and_short_names(paths: Iterable[str]) -> tuple[list[tuple[str, ...]], list[str]]:
    """Flag non-ASCII case / Unicode normalization collisions and 8.3 short names."""
    by_folded: dict[str, str] = {}
    for p in sorted(set(paths)):
        folded = cpm.ascii_fold(p)
        by_folded.setdefault(folded, p)

    loose_groups: dict[str, list[str]] = {}
    for display in by_folded.values():
        loose_groups.setdefault(cpm.lookalike(display), []).append(display)

    ambiguous = sorted(tuple(sorted(group)) for group in loose_groups.values() if len(group) > 1)
    short_names = sorted(
        p for p in set(paths) if any(cpm.SHORT_NAME.match(segment) for segment in p.split("/"))
    )
    return ambiguous, short_names


def _compute_empty_dirs(
    baseline_dirs: dict[str, str],
    target_dirs: dict[str, str],
    preserve_files: list[str],
    disk_dirs_folded: dict[str, str],
) -> tuple[list[str], list[str]]:
    """Return (remove_empty_dirs, preserve_dirs)."""
    occupied_dirs: set[str] = set(target_dirs.keys())

    for user_path in preserve_files:
        for parent in _ancestors(user_path):
            occupied_dirs.add(cpm.ascii_fold(parent))

    preserve_dirs: list[str] = []
    for folded_dir, display_dir in sorted(disk_dirs_folded.items()):
        if folded_dir not in baseline_dirs and folded_dir not in target_dirs:
            preserve_dirs.append(display_dir)
            occupied_dirs.add(folded_dir)
            for parent in _ancestors(display_dir):
                occupied_dirs.add(cpm.ascii_fold(parent))

    removable: list[str] = []
    for folded_dir in baseline_dirs:
        if folded_dir in occupied_dirs:
            continue
        if folded_dir in disk_dirs_folded:
            removable.append(disk_dirs_folded[folded_dir])

    removable_sorted = sorted(removable, key=lambda p: (-p.count("/"), p.casefold(), p))
    preserve_dirs_sorted = sorted(preserve_dirs, key=str.casefold)
    return removable_sorted, preserve_dirs_sorted


def _refuse(
    reasons: Iterable[str],
    diagnostics: Iterable[str],
    *,
    matched_baseline_id: str | None = None,
    ambiguous_paths: Iterable[tuple[str, ...]] = (),
    short_names: Iterable[str] = (),
) -> PlanResult:
    unique_reasons = tuple(dict.fromkeys(reasons))
    return PlanResult(
        decision="refuse",
        matched_baseline_id=matched_baseline_id,
        reason_codes=unique_reasons,
        ambiguous_paths=tuple(ambiguous_paths),
        short_names=tuple(short_names),
        diagnostics=tuple(diagnostics),
    )


def _verify_uninstaller(
    uninstaller_entry: tuple[str, str] | None,
    expected_sha256: str | None,
    context: str,
    *,
    required: bool,
    unreadable: bool = False,
) -> tuple[bool, str | None]:
    """Verify Uninstall.exe by SHA-256.

    When required=True (planning cleanup for a matched baseline), missing,
    unreadable, or mismatched Uninstall.exe all refuse with zero mutations.
    Pathname alone is never treated as ownership.
    """
    if unreadable:
        return (
            False,
            f"'Uninstall.exe' is unreadable during {context}; refusing with zero mutations",
        )
    if uninstaller_entry is None:
        if required:
            return (
                False,
                f"expected 'Uninstall.exe' is missing during {context}; refusing cleanup with zero mutations",
            )
        return True, None
    display_path, actual_hash = uninstaller_entry
    if expected_sha256 is None:
        return (
            False,
            f"{display_path!r} is present on disk during {context}, but no trusted "
            "uninstaller SHA-256 is recorded; refusing to overwrite unknown occupant",
        )
    if actual_hash != expected_sha256:
        return (
            False,
            f"{display_path!r} SHA-256 does not match trusted {context} uninstaller; "
            "refusing to overwrite unknown occupant",
        )
    return True, None


def plan_upgrade_cleanup(
    snapshot: InstallSnapshot,
    baselines: Iterable[PayloadManifest],
    target: PayloadManifest,
    journal: UpgradeJournal | None = None,
    *,
    production_mode: bool = False,
) -> PlanResult:
    """Compute a read-only upgrade cleanup plan under the 1.0 safety policy.

    When production_mode=True, only baselines with baseline_kind == "published_release"
    are accepted as trusted cleanup authorities (QA-only internal_test_baseline and
    synthetic_fixture manifests are excluded).
    """
    # 0. Execution scope: canonical default per-user install root for the same non-elevated user.
    if snapshot.install_root_scope != CANONICAL_INSTALL_ROOT_SCOPE:
        return _refuse(
            ["out_of_scope_root"],
            [
                f"install root scope {snapshot.install_root_scope!r} is outside canonical "
                "default per-user root (%LOCALAPPDATA%\\Programs\\EITS); refusing with zero mutations"
            ],
        )
    if snapshot.is_elevated or not snapshot.user_context_verified:
        return _refuse(
            ["out_of_scope_user_context"],
            [
                "cleanup requires a verified, non-elevated same-user context "
                f"(is_elevated={snapshot.is_elevated}, user_context_verified={snapshot.user_context_verified}); "
                "refusing with zero mutations"
            ],
        )

    reasons: list[str] = []
    diagnostics: list[str] = []

    # 1. Validate target and trusted baseline manifests.
    target_idx, target_dirs, t_reasons, t_diag = _validate_manifest(
        target, f"target:{target.release_id}"
    )
    reasons.extend(t_reasons)
    diagnostics.extend(t_diag)

    baseline_manifests: dict[str, PayloadManifest] = {}
    baseline_map: dict[str, dict[str, tuple[str, str]]] = {}
    baseline_dirs_map: dict[str, dict[str, str]] = {}
    for baseline in baselines:
        if production_mode and baseline.baseline_kind != "published_release":
            continue
        b_idx, b_dirs, b_reasons, b_diag = _validate_manifest(
            baseline, f"baseline:{baseline.release_id}"
        )
        reasons.extend(b_reasons)
        diagnostics.extend(b_diag)
        baseline_manifests[baseline.release_id] = baseline
        baseline_map[baseline.release_id] = b_idx
        baseline_dirs_map[baseline.release_id] = b_dirs

    if reasons:
        return _refuse(reasons, diagnostics)

    # 2. Containment: reject any reparse point at root, ancestor, intermediate dir, or file.
    if snapshot.reparse_points:
        bad = sorted(snapshot.reparse_points)
        return _refuse(
            ["reparse_point"],
            [f"reparse point / symlink / junction detected at: {', '.join(bad)}"],
        )

    # 3. Check unreadable files on disk (including unreadable Uninstall.exe).
    unreadable_folded: dict[str, str] = {}
    for raw_u in sorted(snapshot.unreadable_paths):
        try:
            norm_u = cpm.normalize(raw_u)
        except cpm.ManifestError as exc:
            return _refuse(["invalid_disk_path"], [f"disk unreadable path: {exc}"])
        unreadable_folded[cpm.ascii_fold(norm_u)] = norm_u

    if UNINSTALLER_KEY in unreadable_folded:
        return _refuse(
            ["unverified_uninstaller"],
            [f"{unreadable_folded[UNINSTALLER_KEY]!r} is unreadable; refusing with zero mutations"],
        )
    if unreadable_folded:
        return _refuse(
            ["unreadable_file"],
            [f"unreadable file(s) prevent safe verification: {', '.join(sorted(unreadable_folded.values()))}"],
        )

    # 4. Validate on-disk files and directories, checking for ASCII-folded duplicates.
    disk_files: dict[str, tuple[str, str]] = {}
    disk_ambiguous: list[tuple[str, ...]] = []
    for raw_path, digest in sorted(snapshot.files.items()):
        try:
            normalized = cpm.normalize(raw_path)
        except cpm.ManifestError as exc:
            return _refuse(["invalid_disk_path"], [f"disk: {exc}"])
        folded = cpm.ascii_fold(normalized)
        if folded in disk_files:
            disk_ambiguous.append(tuple(sorted((disk_files[folded][0], normalized))))
            continue
        disk_files[folded] = (normalized, digest)

    disk_dirs_folded: dict[str, str] = {}
    raw_dir_candidates: list[str] = []
    for raw_dir in sorted(snapshot.dirs):
        try:
            normalized_dir = cpm.normalize(raw_dir)
        except cpm.ManifestError as exc:
            return _refuse(["invalid_disk_path"], [f"disk dir: {exc}"])
        raw_dir_candidates.append(normalized_dir)
        raw_dir_candidates.extend(_ancestors(normalized_dir))
    for display_path, _ in disk_files.values():
        raw_dir_candidates.extend(_ancestors(display_path))

    for dir_path in sorted(set(raw_dir_candidates)):
        folded = cpm.ascii_fold(dir_path)
        if folded in disk_dirs_folded and disk_dirs_folded[folded] != dir_path:
            disk_ambiguous.append(tuple(sorted((disk_dirs_folded[folded], dir_path))))
            continue
        disk_dirs_folded[folded] = dir_path

    if disk_ambiguous:
        return _refuse(
            ["ambiguous_path"],
            ["duplicate ASCII-folded file or directory paths present on disk"],
            ambiguous_paths=sorted(set(disk_ambiguous)),
        )

    # 5. File/directory path-type collisions.
    collisions: list[str] = []
    for folded in sorted(set(disk_files.keys()) & set(disk_dirs_folded.keys())):
        collisions.append(
            f"path {disk_files[folded][0]!r} exists as both a file and a directory on disk"
        )
    if UNINSTALLER_KEY in disk_dirs_folded:
        collisions.append(
            f"directory {disk_dirs_folded[UNINSTALLER_KEY]!r} collides with installer Uninstall.exe path"
        )
    for folded, (t_path, _) in sorted(target_idx.items()):
        if folded in disk_dirs_folded:
            collisions.append(
                f"directory {disk_dirs_folded[folded]!r} collides with target file {t_path!r}"
            )
    for folded, t_dir in sorted(target_dirs.items()):
        if folded in disk_files:
            collisions.append(
                f"file {disk_files[folded][0]!r} collides with target parent directory {t_dir!r}"
            )
    for release_id, b_idx in sorted(baseline_map.items()):
        for folded, (b_path, _) in sorted(b_idx.items()):
            if folded in disk_dirs_folded:
                collisions.append(
                    f"directory {disk_dirs_folded[folded]!r} collides with baseline {release_id!r} file {b_path!r}"
                )
        for folded, b_dir in sorted(baseline_dirs_map[release_id].items()):
            if folded in disk_files:
                collisions.append(
                    f"file {disk_files[folded][0]!r} collides with baseline {release_id!r} directory {b_dir!r}"
                )
    if collisions:
        return _refuse(["path_type_collision"], collisions)

    # 6. Locked files (e.g., open EITS.exe / EITS.dll during upgrade, check B8).
    if snapshot.locked_paths:
        locked_present: list[str] = []
        for raw_locked in sorted(snapshot.locked_paths):
            try:
                norm_locked = cpm.normalize(raw_locked)
            except cpm.ManifestError:
                locked_present.append(raw_locked)
                continue
            folded_locked = cpm.ascii_fold(norm_locked)
            if folded_locked in disk_files or folded_locked in disk_dirs_folded:
                locked_present.append(norm_locked)
        if locked_present:
            return _refuse(
                ["locked_file"],
                [f"locked file(s) prevent safe upgrade: {', '.join(locked_present)}"],
            )

    # 7. Ambiguous Unicode names and 8.3 short-name aliases across BOTH files AND directories.
    all_paths: list[str] = [p for p, _ in target_idx.values()]
    all_paths.extend(target_dirs.values())
    for release_id, b_idx in baseline_map.items():
        all_paths.extend(p for p, _ in b_idx.values())
        all_paths.extend(baseline_dirs_map[release_id].values())
    all_paths.extend(p for p, _ in disk_files.values())
    all_paths.extend(disk_dirs_folded.values())

    ambiguous, short_names = _detect_ambiguous_and_short_names(all_paths)
    if ambiguous or short_names:
        r_codes: list[str] = []
        r_diag: list[str] = []
        if ambiguous:
            r_codes.append("ambiguous_path")
            r_diag.append(
                "ambiguous Unicode/non-ASCII file or directory pairs: "
                + "; ".join(" | ".join(pair) for pair in ambiguous)
            )
        if short_names:
            r_codes.append("short_name_alias")
            r_diag.append(f"possible 8.3 short-name path(s): {', '.join(short_names)}")
        return _refuse(r_codes, r_diag, ambiguous_paths=ambiguous, short_names=short_names)

    # 8. 1.0 refuse-only policy for interrupted upgrades: never trust an on-disk journal to resume.
    if journal is not None:
        return _refuse(
            ["interrupted_upgrade_refused"],
            [
                f"interrupted upgrade state detected (journal phase={journal.phase!r}, "
                f"{journal.source_baseline_id!r} -> {journal.target_id!r}); 1.0 refuses "
                f"automatic resume — follow {RECOVERY_GUIDE}"
            ],
        )

    uninstaller_entry = disk_files.get(UNINSTALLER_KEY)
    payload_disk = {k: v for k, v in disk_files.items() if k != UNINSTALLER_KEY}

    all_known_keys: set[str] = set(target_idx.keys())
    for b_idx in baseline_map.values():
        all_known_keys.update(b_idx.keys())

    # 9. Clean install (no known baseline or target payload files on disk).
    if not any(k in all_known_keys for k in payload_disk):
        ok_uninst, uninst_err = _verify_uninstaller(
            uninstaller_entry, None, "clean install", required=False
        )
        if not ok_uninst:
            return _refuse(["unverified_uninstaller"], [uninst_err or "unverified Uninstall.exe"])
        preserve_files = sorted((p for p, _ in payload_disk.values()), key=str.casefold)
        preserve_dirs = sorted(disk_dirs_folded.values(), key=str.casefold)
        return PlanResult(
            decision="noop",
            preserve_files=tuple(preserve_files),
            preserve_dirs=tuple(preserve_dirs),
            diagnostics=("clean install: no existing app payload detected",),
        )

    # 10. Repeat upgrade over target (E2).
    all_baseline_only_keys: set[str] = set()
    for b_idx in baseline_map.values():
        all_baseline_only_keys.update(k for k in b_idx if k not in target_idx)

    if (
        all(k in payload_disk and payload_disk[k][1] == h for k, (_, h) in target_idx.items())
        and not any(k in all_baseline_only_keys for k in payload_disk)
    ):
        ok_uninst, uninst_err = _verify_uninstaller(
            uninstaller_entry, target.uninstaller_sha256, f"target {target.release_id!r}", required=False
        )
        if not ok_uninst:
            return _refuse(["unverified_uninstaller"], [uninst_err or "unverified Uninstall.exe"])
        preserve = sorted(
            (p for k, (p, _) in payload_disk.items() if k not in target_idx),
            key=str.casefold,
        )
        preserve_dirs = sorted(
            (d for k, d in disk_dirs_folded.items() if k not in target_dirs),
            key=str.casefold,
        )
        return PlanResult(
            decision="noop",
            preserve_files=tuple(preserve),
            preserve_dirs=tuple(preserve_dirs),
            diagnostics=("target payload already installed cleanly; no stale files",),
        )

    # 11. Refuse unjournaled mixed baseline + target payload.
    target_only_keys = {
        k for k in target_idx if all(k not in b_idx for b_idx in baseline_map.values())
    }
    has_target_only = any(k in target_only_keys for k in payload_disk)
    has_baseline_only = any(k in all_baseline_only_keys for k in payload_disk)
    if has_target_only and has_baseline_only:
        return _refuse(
            ["interrupted_upgrade_unverified"],
            [f"mixed baseline and target payload detected; follow {RECOVERY_GUIDE}"],
        )

    # 12. Match against trusted baselines by exact path + SHA-256.
    exact_matches: list[str] = []
    hash_mismatch_candidates: list[tuple[str, list[str]]] = []

    for release_id, b_idx in baseline_map.items():
        if all(k in payload_disk for k in b_idx):
            mismatched = [
                payload_disk[k][0]
                for k, (_, expected_hash) in b_idx.items()
                if payload_disk[k][1] != expected_hash
            ]
            if not mismatched:
                exact_matches.append(release_id)
            else:
                hash_mismatch_candidates.append((release_id, mismatched))

    if len(exact_matches) == 1:
        matched_id = exact_matches[0]
        b_idx = baseline_map[matched_id]
        b_manifest = baseline_manifests[matched_id]
        if has_target_only:
            return _refuse(
                ["interrupted_upgrade_unverified"],
                [
                    "target-only file present alongside baseline payload; "
                    f"follow {RECOVERY_GUIDE}"
                ],
                matched_baseline_id=matched_id,
            )
        # Require Uninstall.exe to be present, readable, and match expected hash before any cleanup.
        ok_uninst, uninst_err = _verify_uninstaller(
            uninstaller_entry,
            b_manifest.uninstaller_sha256,
            f"baseline {matched_id!r}",
            required=True,
        )
        if not ok_uninst:
            return _refuse(
                ["unverified_uninstaller"],
                [uninst_err or "unverified Uninstall.exe"],
                matched_baseline_id=matched_id,
            )

        delete_files = [payload_disk[k][0] for k in b_idx if k not in target_idx]
        preserve = sorted(
            (p for k, (p, _) in payload_disk.items() if k not in b_idx and k not in target_idx),
            key=str.casefold,
        )
        remove_dirs, preserve_dirs = _compute_empty_dirs(
            baseline_dirs_map[matched_id], target_dirs, preserve, disk_dirs_folded
        )
        return PlanResult(
            decision="proceed" if (delete_files or remove_dirs) else "noop",
            matched_baseline_id=matched_id,
            delete_files=tuple(sorted(delete_files, key=str.casefold)),
            remove_empty_dirs=tuple(remove_dirs),
            preserve_files=tuple(preserve),
            preserve_dirs=tuple(preserve_dirs),
        )

    if len(exact_matches) > 1:
        return _refuse(
            ["ambiguous_baseline"],
            [f"install tree matches multiple baselines: {', '.join(sorted(exact_matches))}"],
        )

    if hash_mismatch_candidates:
        release_id, mismatched = hash_mismatch_candidates[0]
        return _refuse(
            ["hash_mismatch"],
            [
                f"baseline {release_id!r} file(s) have unexpected SHA-256 (possible user replacement): "
                + ", ".join(sorted(mismatched))
            ],
            matched_baseline_id=release_id,
        )

    return _refuse(
        ["unknown_baseline"],
        [f"installed files do not match any trusted baseline manifest; follow {RECOVERY_GUIDE}"],
    )
