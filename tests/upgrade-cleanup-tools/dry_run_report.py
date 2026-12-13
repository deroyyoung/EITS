"""Read-only dry-run reporter for EITS installer upgrade cleanup.

Reuses the merged #191 preflight planner (tests/upgrade-cleanup/planner.py) as
the single authoritative decision engine so dry-run reporting never diverges
from the #191 specification:
  - production_mode=True by default: trusts only baseline_kind == "published_release"
    (QA-only internal_test_baseline / beta manifests never authorize 1.0 cleanup;
    QA classification requires explicit production_mode=False).
  - Canonical default per-user root and verified non-elevated same-user context.
  - Mandatory Uninstall.exe presence, readability, and SHA-256 match before any
    cleanup is planned (missing, unreadable, or mismatched all refuse with zero
    actionable removals).
  - Link/junction, read, and directory enumeration failures always refuse and
    never produce a usable cleanup plan.

Strictly read-only: never deletes, moves, or modifies any file on disk.
Real-tree inspection via snapshot_folder() is limited to controlled synthetic
fixtures until the future native Windows helper exists.
"""
from __future__ import annotations

import importlib.util
import json
import os
import sys
from dataclasses import asdict, dataclass
from pathlib import Path
from typing import Any, Iterable

import manifest_tool as mt

cpm = mt.cpm
REPO_ROOT = Path(__file__).resolve().parents[2]
_PLANNER_PATH = REPO_ROOT / "tests" / "upgrade-cleanup" / "planner.py"
_p_spec = importlib.util.spec_from_file_location("eits_merged_upgrade_planner", _PLANNER_PATH)
assert _p_spec is not None and _p_spec.loader is not None
merged_planner = importlib.util.module_from_spec(_p_spec)
sys.modules[_p_spec.name] = merged_planner
_p_spec.loader.exec_module(merged_planner)

RECOVERY_GUIDE = "docs/upgrade-recovery.md"
UNINSTALLER_KEY = mt.UNINSTALLER_KEY
CANONICAL_INSTALL_ROOT_SCOPE = merged_planner.CANONICAL_INSTALL_ROOT_SCOPE


@dataclass(frozen=True)
class DiskSnapshot:
    files: dict[str, str]
    dirs: frozenset[str] = frozenset()
    reparse_points: frozenset[str] = frozenset()
    locked_paths: frozenset[str] = frozenset()
    unreadable_paths: frozenset[str] = frozenset()
    enumeration_errors: frozenset[str] = frozenset()
    install_root_scope: str = CANONICAL_INSTALL_ROOT_SCOPE
    is_elevated: bool = False
    user_context_verified: bool = True
    journal_raw: str | None = None


@dataclass(frozen=True)
class DryRunReport:
    decision: str  # "proceed" | "noop" | "refuse"
    production_mode: bool
    matched_baseline_id: str | None
    uninstaller_status: str
    known_owned_stale: tuple[str, ...] = ()
    known_owned_kept: tuple[str, ...] = ()
    changed_or_tampered: tuple[str, ...] = ()
    unowned_user_files: tuple[str, ...] = ()
    unowned_user_dirs: tuple[str, ...] = ()
    removable_empty_dirs: tuple[str, ...] = ()
    reason_codes: tuple[str, ...] = ()
    diagnostics: tuple[str, ...] = ()

    def to_json(self) -> str:
        return json.dumps(asdict(self), indent=2) + "\n"

    def to_text(self) -> str:
        lines = [
            f"decision: {self.decision}",
            f"production_mode: {self.production_mode}",
            f"matched_baseline: {self.matched_baseline_id or '(none)'}",
            f"uninstaller_status: {self.uninstaller_status}",
            f"known_owned_stale [{len(self.known_owned_stale)}]: "
            + (", ".join(self.known_owned_stale) or "(none)"),
            f"known_owned_kept [{len(self.known_owned_kept)}]: "
            + (", ".join(self.known_owned_kept) or "(none)"),
            f"changed_or_tampered [{len(self.changed_or_tampered)}]: "
            + (", ".join(self.changed_or_tampered) or "(none)"),
            f"unowned_user_files [{len(self.unowned_user_files)}]: "
            + (", ".join(self.unowned_user_files) or "(none)"),
            f"unowned_user_dirs [{len(self.unowned_user_dirs)}]: "
            + (", ".join(self.unowned_user_dirs) or "(none)"),
            f"removable_empty_dirs [{len(self.removable_empty_dirs)}]: "
            + (", ".join(self.removable_empty_dirs) or "(none)"),
        ]
        if self.reason_codes:
            lines.append(f"reason_codes: {', '.join(self.reason_codes)}")
        if self.diagnostics:
            lines.append("diagnostics:")
            lines.extend(f"  - {d}" for d in self.diagnostics)
        return "\n".join(lines) + "\n"


def snapshot_folder(
    install_root: Path,
    *,
    locked_paths: Iterable[str] = (),
    journal_path: Path | None = None,
    install_root_scope: str = CANONICAL_INSTALL_ROOT_SCOPE,
    is_elevated: bool = False,
    user_context_verified: bool = True,
) -> DiskSnapshot:
    """Walk a controlled synthetic fixture directory read-only (never following symlinks).

    Any symlink/reparse point, file read error, or directory enumeration error
    is recorded so build_dry_run_report() fails closed with zero removals.
    """
    files: dict[str, str] = {}
    dirs: set[str] = set()
    reparse_points: set[str] = set()
    unreadable: set[str] = set()
    enum_errors: set[str] = set()
    journal_raw: str | None = None

    if journal_path is not None and journal_path.exists():
        try:
            journal_raw = journal_path.read_text(encoding="utf-8", errors="replace")
        except OSError:
            journal_raw = "<unreadable-journal>"

    if install_root.is_symlink():
        reparse_points.add(".")
        return DiskSnapshot(
            files, frozenset(dirs), frozenset(reparse_points), frozenset(locked_paths),
            frozenset(unreadable), frozenset(enum_errors),
            install_root_scope, is_elevated, user_context_verified, journal_raw,
        )

    if not install_root.exists():
        return DiskSnapshot(
            files, frozenset(dirs), frozenset(reparse_points), frozenset(locked_paths),
            frozenset(unreadable), frozenset(enum_errors),
            install_root_scope, is_elevated, user_context_verified, journal_raw,
        )

    def _on_walk_error(exc: OSError) -> None:
        bad = getattr(exc, "filename", None) or str(exc)
        try:
            rel = Path(bad).relative_to(install_root).as_posix()
        except Exception:
            rel = str(bad)
        enum_errors.add(rel)

    for dirpath, dirnames, filenames in os.walk(
        install_root, topdown=True, followlinks=False, onerror=_on_walk_error
    ):
        current = Path(dirpath)
        rel_dir = current.relative_to(install_root)
        kept_dirs: list[str] = []
        for name in sorted(dirnames):
            entry = current / name
            rel = (rel_dir / name).as_posix() if rel_dir != Path(".") else name
            if entry.is_symlink():
                reparse_points.add(rel)
            else:
                dirs.add(rel)
                kept_dirs.append(name)
        dirnames[:] = kept_dirs

        for name in sorted(filenames):
            entry = current / name
            rel = (rel_dir / name).as_posix() if rel_dir != Path(".") else name
            if entry.is_symlink():
                reparse_points.add(rel)
            else:
                try:
                    digest, _ = mt.sha256_file(entry)
                    files[rel] = digest
                except OSError:
                    unreadable.add(rel)

    return DiskSnapshot(
        files=files,
        dirs=frozenset(dirs),
        reparse_points=frozenset(reparse_points),
        locked_paths=frozenset(locked_paths),
        unreadable_paths=frozenset(unreadable),
        enumeration_errors=frozenset(enum_errors),
        install_root_scope=install_root_scope,
        is_elevated=is_elevated,
        user_context_verified=user_context_verified,
        journal_raw=journal_raw,
    )


def _to_planner_manifest(manifest: dict[str, Any]) -> Any:
    uninst = manifest.get("uninstaller_evidence")
    uninst_sha = uninst["sha256"] if isinstance(uninst, dict) else None
    return merged_planner.PayloadManifest(
        release_id=manifest["release_id"],
        files={p: meta["sha256"] for p, meta in manifest["files"].items()},
        uninstaller_sha256=uninst_sha,
        baseline_kind=manifest["baseline_kind"],
    )


def _changed_files_for_baseline(
    snapshot: DiskSnapshot,
    baseline_dict: dict[str, Any] | None,
) -> tuple[str, ...]:
    if baseline_dict is None:
        return ()
    disk_by_fold = {cpm.ascii_fold(p): (p, h) for p, h in snapshot.files.items()}
    changed: list[str] = []
    for rel, meta in baseline_dict["files"].items():
        fk = cpm.ascii_fold(rel)
        if fk in disk_by_fold and disk_by_fold[fk][1] != meta["sha256"]:
            changed.append(disk_by_fold[fk][0])
    return tuple(sorted(changed, key=str.casefold))


def build_dry_run_report(
    snapshot: DiskSnapshot,
    baselines: Iterable[dict[str, Any]],
    target: dict[str, Any],
    *,
    production_mode: bool = True,
) -> DryRunReport:
    """Produce a read-only dry-run report backed by the merged #191 planner.

    production_mode defaults to True so QA-only baselines never authorize
    cleanup unless the caller explicitly requests QA mode (production_mode=False).
    """
    # 1. Enumeration errors fail closed before planning.
    if snapshot.enumeration_errors:
        return DryRunReport(
            decision="refuse",
            production_mode=production_mode,
            matched_baseline_id=None,
            uninstaller_status="unknown",
            reason_codes=("enumeration_error",),
            diagnostics=(
                f"directory enumeration failed at: {', '.join(sorted(snapshot.enumeration_errors))}; "
                f"follow {RECOVERY_GUIDE}",
            ),
        )

    # 2. Validate manifests against the strict schema_version 1 validator.
    t_issues = mt.validate_manifest(target)
    if t_issues:
        return DryRunReport(
            decision="refuse",
            production_mode=production_mode,
            matched_baseline_id=None,
            uninstaller_status="unknown",
            reason_codes=("invalid_manifest",),
            diagnostics=tuple(f"target: {i.code}: {i.message}" for i in t_issues),
        )
    baseline_list = list(baselines)
    by_id: dict[str, dict[str, Any]] = {}
    for b in baseline_list:
        b_issues = mt.validate_manifest(b)
        if b_issues:
            return DryRunReport(
                decision="refuse",
                production_mode=production_mode,
                matched_baseline_id=None,
                uninstaller_status="unknown",
                reason_codes=("invalid_manifest",),
                diagnostics=tuple(f"baseline: {i.code}: {i.message}" for i in b_issues),
            )
        by_id[b["release_id"]] = b

    # 3. Delegate authoritative decision to merged tests/upgrade-cleanup/planner.py.
    planner_snap = merged_planner.InstallSnapshot(
        files=dict(snapshot.files),
        dirs=snapshot.dirs,
        reparse_points=snapshot.reparse_points,
        locked_paths=snapshot.locked_paths,
        unreadable_paths=snapshot.unreadable_paths,
        install_root_scope=snapshot.install_root_scope,
        is_elevated=snapshot.is_elevated,
        user_context_verified=snapshot.user_context_verified,
    )
    planner_journal = (
        merged_planner.UpgradeJournal("on-disk", target["release_id"], "detected")
        if snapshot.journal_raw is not None
        else None
    )
    plan = merged_planner.plan_upgrade_cleanup(
        planner_snap,
        [_to_planner_manifest(b) for b in baseline_list],
        _to_planner_manifest(target),
        journal=planner_journal,
        production_mode=production_mode,
    )

    uninst_present = any(cpm.ascii_fold(p) == UNINSTALLER_KEY for p in snapshot.files)
    uninst_unreadable = any(cpm.ascii_fold(p) == UNINSTALLER_KEY for p in snapshot.unreadable_paths)

    if plan.decision == "refuse":
        u_status = (
            "unverified"
            if ("unverified_uninstaller" in plan.reason_codes or uninst_unreadable)
            else "collision"
            if any("Uninstall.exe" in d for d in plan.diagnostics)
            else "unknown"
        )
        changed = (
            _changed_files_for_baseline(snapshot, by_id.get(plan.matched_baseline_id))
            if "hash_mismatch" in plan.reason_codes and plan.matched_baseline_id
            else ()
        )
        # Never expose actionable removals on refusal.
        return DryRunReport(
            decision="refuse",
            production_mode=production_mode,
            matched_baseline_id=plan.matched_baseline_id,
            uninstaller_status=u_status,
            known_owned_stale=(),
            known_owned_kept=(),
            changed_or_tampered=changed,
            unowned_user_files=(),
            unowned_user_dirs=(),
            removable_empty_dirs=(),
            reason_codes=plan.reason_codes,
            diagnostics=plan.diagnostics,
        )

    # Proceed or noop: derive kept files and uninstaller status cleanly.
    t_keys = {cpm.ascii_fold(p) for p in target["files"]}
    kept = sorted(
        (p for p in snapshot.files if cpm.ascii_fold(p) in t_keys),
        key=str.casefold,
    )
    if plan.matched_baseline_id is not None:
        u_status = "verified_baseline"
    elif uninst_present:
        u_status = "verified_target"
    else:
        u_status = "absent"

    return DryRunReport(
        decision=plan.decision,
        production_mode=production_mode,
        matched_baseline_id=plan.matched_baseline_id,
        uninstaller_status=u_status,
        known_owned_stale=plan.delete_files,
        known_owned_kept=tuple(kept),
        changed_or_tampered=(),
        unowned_user_files=plan.preserve_files,
        unowned_user_dirs=plan.preserve_dirs,
        removable_empty_dirs=plan.remove_empty_dirs,
        reason_codes=plan.reason_codes,
        diagnostics=plan.diagnostics,
    )
