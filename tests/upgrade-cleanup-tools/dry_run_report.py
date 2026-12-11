"""Read-only dry-run reporter for EITS installer upgrade cleanup.

Classifies every file and directory in a synthetic install tree into:
  - known_owned_stale     (verified baseline-only files eligible for removal)
  - known_owned_kept      (verified shared/kept files)
  - changed_or_tampered   (known paths with unexpected SHA-256)
  - unowned_user_files    (user notes/labs inside $INSTDIR, preserved)
  - unowned_user_dirs     (user directories inside $INSTDIR, even empty, preserved)
  - removable_empty_dirs  (controlled baseline dirs that become empty, deepest-first)
  - uninstaller_status    (verified_baseline | verified_target | absent | unverified | collision)

Enforces the 1.0 refuse-only policy for any mixed/interrupted tree (with or
without an on-disk journal) and for running-app / locked-file scenarios.
Strictly read-only: never deletes, moves, or modifies any file on disk.
"""
from __future__ import annotations

import json
import os
from dataclasses import asdict, dataclass
from pathlib import Path
from typing import Any, Iterable

import manifest_tool as mt

cpm = mt.cpm
RECOVERY_GUIDE = "docs/upgrade-recovery.md"
UNINSTALLER_KEY = mt.UNINSTALLER_KEY


@dataclass(frozen=True)
class DiskSnapshot:
    files: dict[str, str]
    dirs: frozenset[str] = frozenset()
    reparse_points: frozenset[str] = frozenset()
    locked_paths: frozenset[str] = frozenset()
    journal_raw: str | None = None


@dataclass(frozen=True)
class DryRunReport:
    decision: str  # "proceed" | "noop" | "refuse"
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
) -> DiskSnapshot:
    """Walk a real directory read-only (never following symlinks)."""
    files: dict[str, str] = {}
    dirs: set[str] = set()
    reparse_points: set[str] = set()
    journal_raw: str | None = None

    if journal_path is not None and journal_path.exists():
        journal_raw = journal_path.read_text(encoding="utf-8", errors="replace")

    if install_root.is_symlink():
        reparse_points.add(".")
        return DiskSnapshot(files, frozenset(dirs), frozenset(reparse_points), frozenset(locked_paths), journal_raw)

    if not install_root.exists():
        return DiskSnapshot(files, frozenset(dirs), frozenset(reparse_points), frozenset(locked_paths), journal_raw)

    for dirpath, dirnames, filenames in os.walk(install_root, topdown=True, followlinks=False):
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
                digest, _ = mt.sha256_file(entry)
                files[rel] = digest

    return DiskSnapshot(
        files=files,
        dirs=frozenset(dirs),
        reparse_points=frozenset(reparse_points),
        locked_paths=frozenset(locked_paths),
        journal_raw=journal_raw,
    )


def _index_manifest(manifest: dict[str, Any]) -> tuple[dict[str, tuple[str, str]], dict[str, str], str | None]:
    files = {cpm.ascii_fold(p): (p, meta["sha256"]) for p, meta in manifest["files"].items()}
    dirs = {cpm.ascii_fold(d): d for d in manifest["controlled_directories"]}
    uninst = manifest.get("uninstaller_evidence")
    uninst_sha = uninst["sha256"] if isinstance(uninst, dict) else None
    return files, dirs, uninst_sha


def build_dry_run_report(
    snapshot: DiskSnapshot,
    baselines: Iterable[dict[str, Any]],
    target: dict[str, Any],
) -> DryRunReport:
    """Produce a read-only dry-run classification and decision report."""
    # 1. Validate manifests first.
    t_issues = mt.validate_manifest(target)
    if t_issues:
        return DryRunReport(
            decision="refuse",
            matched_baseline_id=None,
            uninstaller_status="unknown",
            reason_codes=("invalid_manifest",),
            diagnostics=tuple(f"target: {i.code}: {i.message}" for i in t_issues),
        )
    baseline_list = list(baselines)
    for b in baseline_list:
        b_issues = mt.validate_manifest(b)
        if b_issues:
            return DryRunReport(
                decision="refuse",
                matched_baseline_id=None,
                uninstaller_status="unknown",
                reason_codes=("invalid_manifest",),
                diagnostics=tuple(f"baseline: {i.code}: {i.message}" for i in b_issues),
            )

    t_files, t_dirs, t_uninst_sha = _index_manifest(target)
    b_indexed = {
        b["release_id"]: _index_manifest(b) for b in baseline_list
    }

    # 2. Reparse points.
    if snapshot.reparse_points:
        return DryRunReport(
            decision="refuse",
            matched_baseline_id=None,
            uninstaller_status="unknown",
            reason_codes=("reparse_point",),
            diagnostics=(f"reparse points detected: {', '.join(sorted(snapshot.reparse_points))}",),
        )

    # 3. Normalize on-disk files and dirs without silent folding.
    disk_files: dict[str, tuple[str, str]] = {}
    for raw_p, digest in sorted(snapshot.files.items()):
        try:
            norm = cpm.normalize(raw_p)
        except cpm.ManifestError as exc:
            return DryRunReport(
                decision="refuse",
                matched_baseline_id=None,
                uninstaller_status="unknown",
                reason_codes=("invalid_disk_path",),
                diagnostics=(str(exc),),
            )
        folded = cpm.ascii_fold(norm)
        if folded in disk_files:
            return DryRunReport(
                decision="refuse",
                matched_baseline_id=None,
                uninstaller_status="unknown",
                reason_codes=("ambiguous_path",),
                diagnostics=(f"duplicate folded file on disk: {disk_files[folded][0]!r} vs {norm!r}",),
            )
        disk_files[folded] = (norm, digest)

    disk_dirs: dict[str, str] = {}
    dir_candidates: list[str] = []
    for raw_d in sorted(snapshot.dirs):
        try:
            norm_d = cpm.normalize(raw_d)
        except cpm.ManifestError as exc:
            return DryRunReport(
                decision="refuse",
                matched_baseline_id=None,
                uninstaller_status="unknown",
                reason_codes=("invalid_disk_path",),
                diagnostics=(str(exc),),
            )
        dir_candidates.append(norm_d)
        dir_candidates.extend(mt._ancestors(norm_d))
    for disp, _ in disk_files.values():
        dir_candidates.extend(mt._ancestors(disp))
    for d in sorted(set(dir_candidates)):
        folded = cpm.ascii_fold(d)
        if folded in disk_dirs and disk_dirs[folded] != d:
            return DryRunReport(
                decision="refuse",
                matched_baseline_id=None,
                uninstaller_status="unknown",
                reason_codes=("ambiguous_path",),
                diagnostics=(f"duplicate folded dir on disk: {disk_dirs[folded]!r} vs {d!r}",),
            )
        disk_dirs[folded] = d

    # 4. File/directory collisions.
    if UNINSTALLER_KEY in disk_dirs:
        return DryRunReport(
            decision="refuse",
            matched_baseline_id=None,
            uninstaller_status="collision",
            reason_codes=("path_type_collision",),
            diagnostics=(f"directory {disk_dirs[UNINSTALLER_KEY]!r} collides with Uninstall.exe",),
        )
    for k in sorted(set(disk_files) & set(disk_dirs)):
        return DryRunReport(
            decision="refuse",
            matched_baseline_id=None,
            uninstaller_status="unknown",
            reason_codes=("path_type_collision",),
            diagnostics=(f"path {disk_files[k][0]!r} is both file and directory on disk",),
        )
    for k, (tp, _) in sorted(t_files.items()):
        if k in disk_dirs:
            return DryRunReport(
                decision="refuse",
                matched_baseline_id=None,
                uninstaller_status="unknown",
                reason_codes=("path_type_collision",),
                diagnostics=(f"directory {disk_dirs[k]!r} collides with target file {tp!r}",),
            )
    for k, td in sorted(t_dirs.items()):
        if k in disk_files:
            return DryRunReport(
                decision="refuse",
                matched_baseline_id=None,
                uninstaller_status="unknown",
                reason_codes=("path_type_collision",),
                diagnostics=(f"file {disk_files[k][0]!r} collides with target parent directory {td!r}",),
            )

    # 5. Locked files or directory handles (running app, Defender, Explorer).
    if snapshot.locked_paths:
        locked_hits: list[str] = []
        for raw_l in sorted(snapshot.locked_paths):
            try:
                norm_l = cpm.normalize(raw_l)
            except cpm.ManifestError:
                locked_hits.append(raw_l)
                continue
            fl = cpm.ascii_fold(norm_l)
            if fl in disk_files or fl in disk_dirs:
                locked_hits.append(norm_l)
        if locked_hits:
            return DryRunReport(
                decision="refuse",
                matched_baseline_id=None,
                uninstaller_status="unknown",
                reason_codes=("locked_file",),
                diagnostics=(f"locked path(s): {', '.join(locked_hits)}; close EITS and retry",),
            )

    # 6. Ambiguous Unicode and 8.3 short-name check across files + dirs.
    all_paths = [p for p, _ in t_files.values()] + list(t_dirs.values())
    for bf, bd, _ in b_indexed.values():
        all_paths.extend(p for p, _ in bf.values())
        all_paths.extend(bd.values())
    all_paths.extend(p for p, _ in disk_files.values())
    all_paths.extend(disk_dirs.values())
    ambiguous, short_names = mt._detect_ambiguous_and_short(all_paths)
    if ambiguous or short_names:
        rc = []
        diag = []
        if ambiguous:
            rc.append("ambiguous_path")
            diag.append("ambiguous pairs: " + "; ".join(" | ".join(p) for p in ambiguous))
        if short_names:
            rc.append("short_name_alias")
            diag.append(f"short names: {', '.join(short_names)}")
        return DryRunReport(
            decision="refuse",
            matched_baseline_id=None,
            uninstaller_status="unknown",
            reason_codes=tuple(rc),
            diagnostics=tuple(diag),
        )

    # 7. 1.0 refuse-only policy: ANY on-disk journal (valid, incomplete, or malformed) refuses.
    if snapshot.journal_raw is not None:
        return DryRunReport(
            decision="refuse",
            matched_baseline_id=None,
            uninstaller_status="unknown",
            reason_codes=("interrupted_upgrade_refused",),
            diagnostics=(
                f"on-disk upgrade journal detected; 1.0 refuses automatic resume — follow {RECOVERY_GUIDE}",
            ),
        )

    uninst_entry = disk_files.get(UNINSTALLER_KEY)
    payload_disk = {k: v for k, v in disk_files.items() if k != UNINSTALLER_KEY}

    # 8. Unjournaled mixed baseline + target payload.
    all_base_only = {
        k for bf, _, _ in b_indexed.values() for k in bf if k not in t_files
    }
    target_only = {
        k for k in t_files if all(k not in bf for bf, _, _ in b_indexed.values())
    }
    if any(k in target_only for k in payload_disk) and any(k in all_base_only for k in payload_disk):
        return DryRunReport(
            decision="refuse",
            matched_baseline_id=None,
            uninstaller_status="unknown",
            reason_codes=("interrupted_upgrade_unverified",),
            diagnostics=(f"mixed baseline and target payload without journal; follow {RECOVERY_GUIDE}",),
        )

    # 9. Clean install.
    all_known = set(t_files) | {k for bf, _, _ in b_indexed.values() for k in bf}
    if not any(k in all_known for k in payload_disk):
        if uninst_entry is not None:
            return DryRunReport(
                decision="refuse",
                matched_baseline_id=None,
                uninstaller_status="unverified",
                reason_codes=("unverified_uninstaller",),
                diagnostics=("unknown Uninstall.exe present in clean install folder",),
            )
        return DryRunReport(
            decision="noop",
            matched_baseline_id=None,
            uninstaller_status="absent",
            unowned_user_files=tuple(sorted((p for p, _ in payload_disk.values()), key=str.casefold)),
            unowned_user_dirs=tuple(sorted(disk_dirs.values(), key=str.casefold)),
            diagnostics=("clean install: no existing app payload",),
        )

    # 10. Repeat upgrade over target.
    if (
        all(k in payload_disk and payload_disk[k][1] == h for k, (_, h) in t_files.items())
        and not any(k in all_base_only for k in payload_disk)
    ):
        if uninst_entry is not None:
            if t_uninst_sha is None or uninst_entry[1] != t_uninst_sha:
                return DryRunReport(
                    decision="refuse",
                    matched_baseline_id=None,
                    uninstaller_status="unverified",
                    reason_codes=("unverified_uninstaller",),
                    diagnostics=("Uninstall.exe does not match target uninstaller_evidence",),
                )
            u_status = "verified_target"
        else:
            u_status = "absent"
        return DryRunReport(
            decision="noop",
            matched_baseline_id=None,
            uninstaller_status=u_status,
            known_owned_kept=tuple(sorted((payload_disk[k][0] for k in t_files), key=str.casefold)),
            unowned_user_files=tuple(sorted((p for k, (p, _) in payload_disk.items() if k not in t_files), key=str.casefold)),
            unowned_user_dirs=tuple(sorted((d for k, d in disk_dirs.items() if k not in t_dirs), key=str.casefold)),
            diagnostics=("target payload already installed cleanly",),
        )

    # 11. Match baseline and classify known-owned, changed, and unowned paths.
    for release_id, (bf, bd, b_uninst_sha) in b_indexed.items():
        if all(k in payload_disk for k in bf):
            stale: list[str] = []
            kept: list[str] = []
            changed: list[str] = []
            for k, (_, expected_sha) in bf.items():
                d_path, actual_sha = payload_disk[k]
                if actual_sha != expected_sha:
                    changed.append(d_path)
                elif k not in t_files:
                    stale.append(d_path)
                else:
                    kept.append(d_path)

            unowned_files = sorted(
                (p for k, (p, _) in payload_disk.items() if k not in bf and k not in t_files),
                key=str.casefold,
            )
            unowned_dirs = sorted(
                (d for k, d in disk_dirs.items() if k not in bd and k not in t_dirs),
                key=str.casefold,
            )

            if changed:
                return DryRunReport(
                    decision="refuse",
                    matched_baseline_id=release_id,
                    uninstaller_status="unknown",
                    known_owned_stale=tuple(sorted(stale, key=str.casefold)),
                    known_owned_kept=tuple(sorted(kept, key=str.casefold)),
                    changed_or_tampered=tuple(sorted(changed, key=str.casefold)),
                    unowned_user_files=tuple(unowned_files),
                    unowned_user_dirs=tuple(unowned_dirs),
                    reason_codes=("hash_mismatch",),
                    diagnostics=(
                        f"modified baseline file(s): {', '.join(sorted(changed))}; follow {RECOVERY_GUIDE}",
                    ),
                )

            if uninst_entry is not None:
                if b_uninst_sha is None or uninst_entry[1] != b_uninst_sha:
                    return DryRunReport(
                        decision="refuse",
                        matched_baseline_id=release_id,
                        uninstaller_status="unverified",
                        known_owned_stale=tuple(sorted(stale, key=str.casefold)),
                        known_owned_kept=tuple(sorted(kept, key=str.casefold)),
                        unowned_user_files=tuple(unowned_files),
                        unowned_user_dirs=tuple(unowned_dirs),
                        reason_codes=("unverified_uninstaller",),
                        diagnostics=("Uninstall.exe does not match baseline uninstaller_evidence",),
                    )
                u_status = "verified_baseline"
            else:
                u_status = "absent"

            occupied: set[str] = set(t_dirs.keys())
            for upath in unowned_files:
                for anc in mt._ancestors(upath):
                    occupied.add(cpm.ascii_fold(anc))
            for udir in unowned_dirs:
                occupied.add(cpm.ascii_fold(udir))
                for anc in mt._ancestors(udir):
                    occupied.add(cpm.ascii_fold(anc))

            removable = sorted(
                (disk_dirs[k] for k in bd if k not in occupied and k in disk_dirs),
                key=lambda p: (-p.count("/"), p.casefold(), p),
            )
            return DryRunReport(
                decision="proceed" if (stale or removable) else "noop",
                matched_baseline_id=release_id,
                uninstaller_status=u_status,
                known_owned_stale=tuple(sorted(stale, key=str.casefold)),
                known_owned_kept=tuple(sorted(kept, key=str.casefold)),
                unowned_user_files=tuple(unowned_files),
                unowned_user_dirs=tuple(unowned_dirs),
                removable_empty_dirs=tuple(removable),
            )

    return DryRunReport(
        decision="refuse",
        matched_baseline_id=None,
        uninstaller_status="unknown",
        reason_codes=("unknown_baseline",),
        diagnostics=(f"installed tree does not match any trusted baseline; follow {RECOVERY_GUIDE}",),
    )
