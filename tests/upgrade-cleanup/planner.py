"""Read-only preflight planner for EITS installer upgrade cleanup.

This module is a pure design-verification prototype used by the synthetic
regression tests in tests/upgrade-cleanup/. It NEVER deletes, moves, or writes
any file on disk, never runs NSIS, and never opens a network connection.

Path normalization, ASCII-only case folding, Unicode lookalike detection, and
8.3 short-name detection are reused directly from
scripts/compare-publish-manifests.py so offline QA and cleanup planning share
one path-identity policy.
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
VALID_JOURNAL_PHASES = frozenset({"staging", "applying", "cleaning"})


@dataclass(frozen=True)
class PayloadManifest:
    """Trusted build-time payload manifest mapping relative path -> lowercase sha256."""

    release_id: str
    files: dict[str, str]

    @classmethod
    def from_json_file(cls, path: Path) -> "PayloadManifest":
        data = json.loads(path.read_text(encoding="utf-8"))
        return cls(release_id=str(data["release_id"]), files=dict(data["files"]))


@dataclass(frozen=True)
class UpgradeJournal:
    """Explicit state recorded by an instrumented upgrade transaction."""

    source_baseline_id: str
    target_id: str
    phase: str


@dataclass(frozen=True)
class InstallSnapshot:
    """Read-only snapshot of an install directory ($INSTDIR)."""

    files: dict[str, str] = field(default_factory=dict)
    dirs: frozenset[str] = field(default_factory=frozenset)
    reparse_points: frozenset[str] = field(default_factory=frozenset)
    locked_paths: frozenset[str] = field(default_factory=frozenset)


@dataclass(frozen=True)
class PlanResult:
    """Result of read-only upgrade cleanup preflight."""

    decision: str  # "proceed" | "noop" | "refuse"
    matched_baseline_id: str | None = None
    resumed_from_phase: str | None = None
    reason_codes: tuple[str, ...] = ()
    delete_files: tuple[str, ...] = ()
    remove_empty_dirs: tuple[str, ...] = ()
    preserve_files: tuple[str, ...] = ()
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
) -> InstallSnapshot:
    """Build an InstallSnapshot from a real directory without mutating anything.

    Uses lstat / is_symlink so symlinks and junctions are recorded in
    reparse_points and never traversed or followed.
    """
    reparse_points: set[str] = set()
    files: dict[str, str] = {}
    dirs: set[str] = set()

    if ancestor_reparse_points:
        reparse_points.add("<ancestor>")

    if install_root.is_symlink():
        reparse_points.add(".")
        return InstallSnapshot(
            files=files,
            dirs=frozenset(dirs),
            reparse_points=frozenset(reparse_points),
            locked_paths=frozenset(locked_paths),
        )

    if not install_root.exists():
        return InstallSnapshot(
            files=files,
            dirs=frozenset(dirs),
            reparse_points=frozenset(reparse_points),
            locked_paths=frozenset(locked_paths),
        )

    if not install_root.is_dir():
        reparse_points.add(".")
        return InstallSnapshot(
            files=files,
            dirs=frozenset(dirs),
            reparse_points=frozenset(reparse_points),
            locked_paths=frozenset(locked_paths),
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
                files[rel] = sha256_bytes(entry.read_bytes())

    return InstallSnapshot(
        files=files,
        dirs=frozenset(dirs),
        reparse_points=frozenset(reparse_points),
        locked_paths=frozenset(locked_paths),
    )


def _validate_manifest(
    manifest: PayloadManifest,
    label: str,
) -> tuple[dict[str, tuple[str, str]], list[str], list[str]]:
    """Return (folded_key -> (display_path, sha256), reason_codes, diagnostics)."""
    indexed: dict[str, tuple[str, str]] = {}
    reasons: list[str] = []
    diagnostics: list[str] = []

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

    return indexed, reasons, diagnostics


def _ancestors(path: str) -> list[str]:
    """Return all parent directories of a normalized relative path, excluding '.'."""
    parents: list[str] = []
    current = PurePosixPath(path).parent
    while str(current) != ".":
        parents.append(str(current))
        current = current.parent
    return parents


def _detect_ambiguous_and_short_names(paths: Iterable[str]) -> tuple[list[tuple[str, ...]], list[str]]:
    """Flag non-ASCII case / Unicode normalization collisions and 8.3 short names."""
    # Group distinct ASCII-folded identities by their loose lookalike key.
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
    baseline_indexed: dict[str, tuple[str, str]],
    target_indexed: dict[str, tuple[str, str]],
    preserve_files: list[str],
    disk_dirs_folded: dict[str, str],
) -> list[str]:
    """Compute known baseline directories that will be empty after cleanup, deepest-first."""
    baseline_dirs: dict[str, str] = {}
    for display_path, _ in baseline_indexed.values():
        for parent in _ancestors(display_path):
            baseline_dirs.setdefault(cpm.ascii_fold(parent), parent)

    occupied_dirs: set[str] = set()
    for display_path, _ in target_indexed.values():
        for parent in _ancestors(display_path):
            occupied_dirs.add(cpm.ascii_fold(parent))
    for user_path in preserve_files:
        for parent in _ancestors(user_path):
            occupied_dirs.add(cpm.ascii_fold(parent))

    removable: list[str] = []
    for folded_dir, baseline_display in baseline_dirs.items():
        if folded_dir in occupied_dirs:
            continue
        # Only schedule directories that actually exist on disk (or whose files existed).
        if folded_dir in disk_dirs_folded:
            removable.append(disk_dirs_folded[folded_dir])

    return sorted(removable, key=lambda p: (-p.count("/"), p.casefold(), p))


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


def plan_upgrade_cleanup(
    snapshot: InstallSnapshot,
    baselines: Iterable[PayloadManifest],
    target: PayloadManifest,
    journal: UpgradeJournal | None = None,
) -> PlanResult:
    """Compute a read-only upgrade cleanup plan.

    Fails closed ("refuse" with zero deletions) on any ownership ambiguity,
    hash mismatch, invalid path, reparse point, lock, or unverified mixed tree.
    """
    reasons: list[str] = []
    diagnostics: list[str] = []

    # 1. Validate target and baseline manifests.
    target_idx, t_reasons, t_diag = _validate_manifest(target, f"target:{target.release_id}")
    reasons.extend(t_reasons)
    diagnostics.extend(t_diag)

    baseline_map: dict[str, dict[str, tuple[str, str]]] = {}
    for baseline in baselines:
        b_idx, b_reasons, b_diag = _validate_manifest(baseline, f"baseline:{baseline.release_id}")
        reasons.extend(b_reasons)
        diagnostics.extend(b_diag)
        baseline_map[baseline.release_id] = b_idx

    if reasons:
        return _refuse(reasons, diagnostics)

    # 2. Containment: reject any reparse point at root, ancestor, intermediate dir, or file.
    if snapshot.reparse_points:
        bad = sorted(snapshot.reparse_points)
        return _refuse(
            ["reparse_point"],
            [f"reparse point / symlink / junction detected at: {', '.join(bad)}"],
        )

    # 3. Validate on-disk paths and normalize them.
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

    if disk_ambiguous:
        return _refuse(
            ["ambiguous_path"],
            ["duplicate ASCII-folded paths present on disk"],
            ambiguous_paths=disk_ambiguous,
        )

    disk_dirs_folded: dict[str, str] = {}
    for raw_dir in sorted(snapshot.dirs):
        try:
            normalized_dir = cpm.normalize(raw_dir)
        except cpm.ManifestError as exc:
            return _refuse(["invalid_disk_path"], [f"disk dir: {exc}"])
        disk_dirs_folded.setdefault(cpm.ascii_fold(normalized_dir), normalized_dir)
    for display_path, _ in disk_files.values():
        for parent in _ancestors(display_path):
            disk_dirs_folded.setdefault(cpm.ascii_fold(parent), parent)

    # 4. Locked files (e.g., open EITS.exe / EITS.dll during upgrade, check B8).
    if snapshot.locked_paths:
        locked_present: list[str] = []
        for raw_locked in sorted(snapshot.locked_paths):
            try:
                norm_locked = cpm.normalize(raw_locked)
            except cpm.ManifestError:
                locked_present.append(raw_locked)
                continue
            if cpm.ascii_fold(norm_locked) in disk_files:
                locked_present.append(norm_locked)
        if locked_present:
            return _refuse(
                ["locked_file"],
                [f"locked file(s) prevent safe upgrade: {', '.join(locked_present)}"],
            )

    # 5. Ambiguous Unicode names and 8.3 short-name aliases across manifests and disk.
    all_paths: list[str] = [p for p, _ in target_idx.values()]
    for b_idx in baseline_map.values():
        all_paths.extend(p for p, _ in b_idx.values())
    all_paths.extend(p for k, (p, _) in disk_files.items() if k != UNINSTALLER_KEY)

    ambiguous, short_names = _detect_ambiguous_and_short_names(all_paths)
    if ambiguous or short_names:
        r_codes: list[str] = []
        r_diag: list[str] = []
        if ambiguous:
            r_codes.append("ambiguous_path")
            r_diag.append(
                "ambiguous Unicode/non-ASCII path pairs: "
                + "; ".join(" | ".join(pair) for pair in ambiguous)
            )
        if short_names:
            r_codes.append("short_name_alias")
            r_diag.append(f"possible 8.3 short-name path(s): {', '.join(short_names)}")
        return _refuse(r_codes, r_diag, ambiguous_paths=ambiguous, short_names=short_names)

    # Filter out NSIS's generated Uninstall.exe from payload comparisons.
    payload_disk = {k: v for k, v in disk_files.items() if k != UNINSTALLER_KEY}

    # 6. Journaled interrupted-upgrade resume path.
    if journal is not None:
        if (
            journal.target_id != target.release_id
            or journal.source_baseline_id not in baseline_map
            or journal.phase not in VALID_JOURNAL_PHASES
        ):
            return _refuse(
                ["journal_mismatch"],
                [
                    f"upgrade journal ({journal.source_baseline_id!r} -> {journal.target_id!r}, "
                    f"phase={journal.phase!r}) does not match trusted baselines and target {target.release_id!r}"
                ],
            )

        b_idx = baseline_map[journal.source_baseline_id]
        preserve: list[str] = []
        delete_files: list[str] = []

        if journal.phase == "cleaning":
            # In cleaning phase, every target file must already be present with exact target hash.
            for t_key, (t_path, t_hash) in target_idx.items():
                if t_key not in payload_disk:
                    return _refuse(
                        ["journal_mismatch"],
                        [f"cleaning journal inconsistent: missing target file {t_path!r}"],
                        matched_baseline_id=journal.source_baseline_id,
                    )
                if payload_disk[t_key][1] != t_hash:
                    return _refuse(
                        ["hash_mismatch"],
                        [f"target file {t_path!r} hash does not match target manifest during resume"],
                        matched_baseline_id=journal.source_baseline_id,
                    )

        for d_key, (d_path, d_hash) in sorted(payload_disk.items()):
            in_base = d_key in b_idx
            in_target = d_key in target_idx
            if in_base and not in_target:
                if d_hash != b_idx[d_key][1]:
                    return _refuse(
                        ["hash_mismatch"],
                        [f"stale file {d_path!r} has unexpected SHA-256 during interrupted-upgrade resume"],
                        matched_baseline_id=journal.source_baseline_id,
                    )
                delete_files.append(d_path)
            elif in_target and not in_base:
                if d_hash != target_idx[d_key][1]:
                    return _refuse(
                        ["hash_mismatch"],
                        [f"added target file {d_path!r} has unexpected SHA-256 during resume"],
                        matched_baseline_id=journal.source_baseline_id,
                    )
            elif in_base and in_target:
                allowed = (
                    {target_idx[d_key][1]}
                    if journal.phase == "cleaning"
                    else {b_idx[d_key][1], target_idx[d_key][1]}
                )
                if d_hash not in allowed:
                    return _refuse(
                        ["hash_mismatch"],
                        [f"shared file {d_path!r} has unexpected SHA-256 during resume"],
                        matched_baseline_id=journal.source_baseline_id,
                    )
            else:
                preserve.append(d_path)

        remove_dirs = _compute_empty_dirs(b_idx, target_idx, preserve, disk_dirs_folded)
        decision = (
            "noop"
            if journal.phase == "cleaning" and not delete_files and not remove_dirs
            else "proceed"
        )
        return PlanResult(
            decision=decision,
            matched_baseline_id=journal.source_baseline_id,
            resumed_from_phase=journal.phase,
            delete_files=tuple(sorted(delete_files, key=str.casefold)),
            remove_empty_dirs=tuple(remove_dirs),
            preserve_files=tuple(sorted(preserve, key=str.casefold)),
        )

    # 7. Unjournaled path: classify clean install, repeat target install, mixed tree, or baseline upgrade.
    all_known_keys: set[str] = set(target_idx.keys())
    for b_idx in baseline_map.values():
        all_known_keys.update(b_idx.keys())

    if not any(k in all_known_keys for k in payload_disk):
        # Clean install (empty dir or only user-created files).
        return PlanResult(
            decision="noop",
            preserve_files=tuple(sorted((p for p, _ in payload_disk.values()), key=str.casefold)),
            diagnostics=("clean install: no existing app payload detected",),
        )

    # Check if already cleanly at target (repeat upgrade over itself, E2).
    all_baseline_only_keys: set[str] = set()
    for b_idx in baseline_map.values():
        all_baseline_only_keys.update(k for k in b_idx if k not in target_idx)

    if (
        all(k in payload_disk and payload_disk[k][1] == h for k, (_, h) in target_idx.items())
        and not any(k in all_baseline_only_keys for k in payload_disk)
    ):
        preserve = [p for k, (p, _) in payload_disk.items() if k not in target_idx]
        return PlanResult(
            decision="noop",
            preserve_files=tuple(sorted(preserve, key=str.casefold)),
            diagnostics=("target payload already installed cleanly; no stale files",),
        )

    # Check for unjournaled mixed payload (target-only files alongside baseline-only files).
    target_only_keys = {
        k for k in target_idx if all(k not in b_idx for b_idx in baseline_map.values())
    }
    has_target_only = any(k in target_only_keys for k in payload_disk)
    has_baseline_only = any(k in all_baseline_only_keys for k in payload_disk)
    if has_target_only and has_baseline_only:
        return _refuse(
            ["interrupted_upgrade_unverified"],
            ["mixed baseline and target payload detected without a valid upgrade journal"],
        )

    # Match against trusted baselines.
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
        # Reject if an unjournaled target-only file is also sitting in the tree.
        if has_target_only:
            return _refuse(
                ["interrupted_upgrade_unverified"],
                ["target-only file present alongside baseline without a valid upgrade journal"],
                matched_baseline_id=matched_id,
            )
        delete_files = [
            payload_disk[k][0] for k in b_idx if k not in target_idx
        ]
        preserve = [
            p for k, (p, _) in payload_disk.items() if k not in b_idx and k not in target_idx
        ]
        remove_dirs = _compute_empty_dirs(b_idx, target_idx, preserve, disk_dirs_folded)
        return PlanResult(
            decision="proceed" if (delete_files or remove_dirs) else "noop",
            matched_baseline_id=matched_id,
            delete_files=tuple(sorted(delete_files, key=str.casefold)),
            remove_empty_dirs=tuple(remove_dirs),
            preserve_files=tuple(sorted(preserve, key=str.casefold)),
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
        ["installed files do not match any trusted baseline manifest"],
    )
