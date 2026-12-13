"""Synthetic regression tests for installer upgrade cleanup (.NET 8 -> .NET 10).

Strictly read-only: tests use in-memory snapshots or temporary directories under
tempfile.TemporaryDirectory(), verify byte-for-byte preservation of all files
on disk, never run NSIS, and never touch any real install or user folder.

Scope boundary: these synthetic tests verify the planner's classification and
fail-closed refusal rules, not Windows-native NTFS behavior, handle-based
TOCTOU prevention, real NSIS execution, or WPF launch. Real Windows
reparse-point/junction acceptance is separate. See
docs/developer/installer-upgrade-cleanup-design.md Section 6.
"""
from __future__ import annotations

import os
import sys
import tempfile
import unittest
from pathlib import Path

HERE = Path(__file__).resolve().parent
FIXTURES = HERE / "fixtures"
if str(HERE) not in sys.path:
    sys.path.insert(0, str(HERE))

import planner as up

TEST_UNINSTALLER_SHA = "0303030303030303030303030303030303030303030303030303030303030303"


def load_fixtures() -> tuple[up.PayloadManifest, up.PayloadManifest]:
    baseline = up.PayloadManifest.from_json_file(FIXTURES / "baseline-net8.manifest.json")
    target = up.PayloadManifest.from_json_file(FIXTURES / "target-net10.manifest.json")
    return baseline, target


def snapshot_from_manifest(
    manifest: up.PayloadManifest,
    *,
    extra_files: dict[str, str] | None = None,
    extra_dirs: set[str] | None = None,
    include_uninstaller: bool = True,
    uninstaller_sha256: str | None = None,
    locked_paths: set[str] | None = None,
    reparse_points: set[str] | None = None,
    unreadable_paths: set[str] | None = None,
    install_root_scope: str = up.CANONICAL_INSTALL_ROOT_SCOPE,
    is_elevated: bool = False,
    user_context_verified: bool = True,
) -> up.InstallSnapshot:
    files = dict(manifest.files)
    if include_uninstaller:
        digest = uninstaller_sha256 or manifest.uninstaller_sha256
        if digest is not None:
            files["Uninstall.exe"] = digest
    if extra_files:
        files.update(extra_files)
    return up.InstallSnapshot(
        files=files,
        dirs=frozenset(extra_dirs or ()),
        reparse_points=frozenset(reparse_points or ()),
        locked_paths=frozenset(locked_paths or ()),
        unreadable_paths=frozenset(unreadable_paths or ()),
        install_root_scope=install_root_scope,
        is_elevated=is_elevated,
        user_context_verified=user_context_verified,
    )


def tree_digest(root: Path) -> list[tuple[str, bytes]]:
    entries: list[tuple[str, bytes]] = []
    for dirpath, dirnames, filenames in os.walk(root, topdown=True, followlinks=False):
        dirnames.sort()
        for name in sorted(filenames):
            p = Path(dirpath) / name
            rel = p.relative_to(root).as_posix()
            if p.is_symlink():
                entries.append((rel, f"SYMLINK->{os.readlink(p)}".encode("utf-8")))
            else:
                entries.append((rel, p.read_bytes()))
    return entries


class CleanUpgradeAndPreservation(unittest.TestCase):
    def setUp(self):
        self.baseline, self.target = load_fixtures()

    def test_net8_to_net10_clean_upgrade_plans_only_stale_files_and_empty_dirs(self):
        snap = snapshot_from_manifest(self.baseline)
        result = up.plan_upgrade_cleanup(snap, [self.baseline], self.target)

        self.assertEqual("proceed", result.decision)
        self.assertEqual("0.1.0-net8-synthetic", result.matched_baseline_id)
        self.assertEqual((), result.reason_codes)
        self.assertEqual(
            (
                "de/System.Windows.Forms.resources.dll",
                "fr/System.Windows.Forms.resources.dll",
                "Microsoft.VisualBasic.Forms.dll",
                "mscordaccore_amd64_amd64_8.0.11.dll",
                "System.Windows.Forms.dll",
                "WindowsFormsIntegration.dll",
                "zh-Hans/System.Windows.Forms.resources.dll",
            ),
            result.delete_files,
        )
        self.assertEqual(("de", "fr", "zh-Hans"), result.remove_empty_dirs)
        self.assertEqual((), result.preserve_files)
        self.assertEqual((), result.preserve_dirs)
        self.assertNotIn("Uninstall.exe", result.delete_files)
        self.assertNotIn("EITS.exe", result.delete_files)

    def test_user_file_in_install_root_is_preserved(self):
        user_hash = up.sha256_bytes(b'{"lab":"user-note"}')
        snap = snapshot_from_manifest(
            self.baseline,
            extra_files={"user-note.eits.json": user_hash},
        )
        result = up.plan_upgrade_cleanup(snap, [self.baseline], self.target)

        self.assertEqual("proceed", result.decision)
        self.assertEqual(("user-note.eits.json",), result.preserve_files)
        self.assertNotIn("user-note.eits.json", result.delete_files)
        self.assertEqual(("de", "fr", "zh-Hans"), result.remove_empty_dirs)

    def test_user_file_in_culture_dir_keeps_dir_non_empty(self):
        user_hash = up.sha256_bytes(b'{"lab":"stored-inside-de"}')
        snap = snapshot_from_manifest(
            self.baseline,
            extra_files={"de/my-notes.eits.json": user_hash},
        )
        result = up.plan_upgrade_cleanup(snap, [self.baseline], self.target)

        self.assertEqual("proceed", result.decision)
        self.assertIn("de/System.Windows.Forms.resources.dll", result.delete_files)
        self.assertEqual(("de/my-notes.eits.json",), result.preserve_files)
        self.assertEqual(("fr", "zh-Hans"), result.remove_empty_dirs)

    def test_unowned_empty_subdirectory_prevents_parent_dir_removal(self):
        snap = snapshot_from_manifest(
            self.baseline,
            extra_dirs={"de/notes", "de/notes/sub"},
        )
        result = up.plan_upgrade_cleanup(snap, [self.baseline], self.target)

        self.assertEqual("proceed", result.decision)
        self.assertIn("de/System.Windows.Forms.resources.dll", result.delete_files)
        self.assertNotIn("de", result.remove_empty_dirs)
        self.assertEqual(("fr", "zh-Hans"), result.remove_empty_dirs)
        self.assertEqual(("de/notes", "de/notes/sub"), result.preserve_dirs)

    def test_unowned_empty_subdirectory_on_disk_snapshot(self):
        with tempfile.TemporaryDirectory() as tmp:
            instdir = Path(tmp) / "EITS"
            baseline_files: dict[str, str] = {}
            for rel in ("EITS.exe", "de/System.Windows.Forms.resources.dll", "fr/System.Windows.Forms.resources.dll"):
                p = instdir / rel
                p.parent.mkdir(parents=True, exist_ok=True)
                data = f"data:{rel}".encode("utf-8")
                p.write_bytes(data)
                baseline_files[rel] = up.sha256_bytes(data)
            uninst_bytes = b"verified-uninstaller"
            (instdir / "Uninstall.exe").write_bytes(uninst_bytes)
            (instdir / "de" / "notes").mkdir(parents=True, exist_ok=True)

            baseline = up.PayloadManifest(
                "0.1.0-net8-synthetic",
                baseline_files,
                uninstaller_sha256=up.sha256_bytes(uninst_bytes),
            )
            target = up.PayloadManifest("1.0.0-net10-synthetic", {"EITS.exe": "c" * 64})
            result = up.plan_upgrade_cleanup(up.snapshot_directory(instdir), [baseline], target)

            self.assertEqual("proceed", result.decision)
            self.assertIn("de/System.Windows.Forms.resources.dll", result.delete_files)
            self.assertEqual(("fr",), result.remove_empty_dirs)
            self.assertEqual(("de/notes",), result.preserve_dirs)

    def test_external_user_labs_and_settings_are_never_touched(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            instdir = root / "LocalAppData" / "Programs" / "EITS"
            settings_file = root / "LocalAppData" / "EITS" / "settings.json"
            docs_lab = root / "Documents" / "EITS labs" / "baseline-saved.eits.json"

            baseline_files: dict[str, str] = {}
            for rel in self.baseline.files:
                p = instdir / rel
                p.parent.mkdir(parents=True, exist_ok=True)
                content = f"baseline-bytes:{rel}".encode("utf-8")
                p.write_bytes(content)
                baseline_files[rel] = up.sha256_bytes(content)
            uninst_bytes = b"nsis-uninstaller-0.1.0"
            (instdir / "Uninstall.exe").write_bytes(uninst_bytes)

            settings_file.parent.mkdir(parents=True, exist_ok=True)
            settings_file.write_text('{"tourCompleted": true}\n', encoding="utf-8")
            docs_lab.parent.mkdir(parents=True, exist_ok=True)
            docs_lab.write_text('{"name": "Sales Lab"}\n', encoding="utf-8")

            before_settings = up.sha256_bytes(settings_file.read_bytes())
            before_lab = up.sha256_bytes(docs_lab.read_bytes())
            before_tree = tree_digest(root)

            baseline = up.PayloadManifest(
                "0.1.0-net8-synthetic",
                baseline_files,
                uninstaller_sha256=up.sha256_bytes(uninst_bytes),
            )
            snap = up.snapshot_directory(instdir)
            result = up.plan_upgrade_cleanup(snap, [baseline], self.target)

            self.assertEqual("proceed", result.decision)
            self.assertEqual(7, len(result.delete_files))
            self.assertEqual(before_settings, up.sha256_bytes(settings_file.read_bytes()))
            self.assertEqual(before_lab, up.sha256_bytes(docs_lab.read_bytes()))
            self.assertEqual(before_tree, tree_digest(root))

    def test_clean_install_into_empty_dir_is_noop(self):
        snap = up.InstallSnapshot()
        result = up.plan_upgrade_cleanup(snap, [], self.target, production_mode=True)

        self.assertEqual("noop", result.decision)
        self.assertEqual((), result.delete_files)
        self.assertEqual((), result.remove_empty_dirs)

    def test_repeat_upgrade_over_target_is_noop(self):
        user_hash = up.sha256_bytes(b"user-note")
        snap = snapshot_from_manifest(self.target, extra_files={"user-note.eits.json": user_hash})
        result = up.plan_upgrade_cleanup(snap, [self.baseline], self.target)

        self.assertEqual("noop", result.decision)
        self.assertEqual((), result.delete_files)
        self.assertEqual((), result.remove_empty_dirs)
        self.assertEqual(("user-note.eits.json",), result.preserve_files)

    def test_nested_empty_directories_ordered_deepest_first(self):
        baseline = up.PayloadManifest(
            "0.1.0-nested",
            {
                "EITS.exe": "1" * 64,
                "a/b/c/old1.dll": "2" * 64,
                "a/b/old2.dll": "3" * 64,
                "z/old3.dll": "4" * 64,
            },
            uninstaller_sha256=TEST_UNINSTALLER_SHA,
        )
        target = up.PayloadManifest("1.0.0-nested", {"EITS.exe": "a" * 64})
        snap = snapshot_from_manifest(baseline)
        result = up.plan_upgrade_cleanup(snap, [baseline], target)

        self.assertEqual("proceed", result.decision)
        self.assertEqual(("a/b/c", "a/b", "a", "z"), result.remove_empty_dirs)

    def test_planner_is_strictly_read_only_on_disk(self):
        with tempfile.TemporaryDirectory() as tmp:
            instdir = Path(tmp) / "EITS"
            files: dict[str, str] = {}
            for rel in ("EITS.exe", "System.Windows.Forms.dll", "de/System.Windows.Forms.resources.dll"):
                p = instdir / rel
                p.parent.mkdir(parents=True, exist_ok=True)
                data = f"data:{rel}".encode("utf-8")
                p.write_bytes(data)
                files[rel] = up.sha256_bytes(data)
            uninst_bytes = b"verified-uninstaller"
            (instdir / "Uninstall.exe").write_bytes(uninst_bytes)

            before = tree_digest(instdir)
            baseline = up.PayloadManifest(
                "0.1.0-net8-synthetic",
                files,
                uninstaller_sha256=up.sha256_bytes(uninst_bytes),
            )
            target = up.PayloadManifest("1.0.0-net10-synthetic", {"EITS.exe": "c" * 64})
            result = up.plan_upgrade_cleanup(up.snapshot_directory(instdir), [baseline], target)

            self.assertEqual("proceed", result.decision)
            self.assertEqual(2, len(result.delete_files))
            self.assertEqual(("de",), result.remove_empty_dirs)
            self.assertEqual(before, tree_digest(instdir))


class OwnershipUninstallerAndScopeSafety(unittest.TestCase):
    def setUp(self):
        self.baseline, self.target = load_fixtures()

    def test_empty_production_trust_list_refuses_existing_install_and_plans_zero_changes(self):
        # 1.0 production trust list has no published baseline: an existing .NET 8 install
        # refuses with zero mutations and points to docs/upgrade-recovery.md.
        snap = snapshot_from_manifest(self.baseline)
        result = up.plan_upgrade_cleanup(snap, [], self.target, production_mode=True)
        self.assertEqual("refuse", result.decision)
        self.assertIn("unknown_baseline", result.reason_codes)
        self.assertEqual((), result.delete_files)
        self.assertEqual((), result.remove_empty_dirs)
        self.assertTrue(any("docs/upgrade-recovery.md" in d for d in result.diagnostics))

    def test_internal_beta_baseline_excluded_in_production_mode(self):
        # Archived 06f00aa and classroom betas are QA-only (internal_test_baseline);
        # production_mode ignores them so 1.0 automatic cleanup plans zero changes.
        beta_manifest = up.PayloadManifest(
            "0.1.0-net8-06f00aa",
            dict(self.baseline.files),
            uninstaller_sha256=self.baseline.uninstaller_sha256,
            baseline_kind="internal_test_baseline",
        )
        snap = snapshot_from_manifest(beta_manifest)
        result = up.plan_upgrade_cleanup(snap, [beta_manifest], self.target, production_mode=True)
        self.assertEqual("refuse", result.decision)
        self.assertIn("unknown_baseline", result.reason_codes)
        self.assertEqual((), result.delete_files)
        self.assertEqual((), result.remove_empty_dirs)

    def test_out_of_scope_install_root_refuses(self):
        for bad_scope in ("custom_slash_d", "machine_wide"):
            with self.subTest(bad_scope=bad_scope):
                snap = snapshot_from_manifest(self.baseline, install_root_scope=bad_scope)
                result = up.plan_upgrade_cleanup(snap, [self.baseline], self.target)
                self.assertEqual("refuse", result.decision)
                self.assertIn("out_of_scope_root", result.reason_codes)
                self.assertEqual((), result.delete_files)
                self.assertEqual((), result.remove_empty_dirs)

    def test_out_of_scope_user_context_refuses(self):
        for kwargs in ({"is_elevated": True}, {"user_context_verified": False}):
            with self.subTest(kwargs=kwargs):
                snap = snapshot_from_manifest(self.baseline, **kwargs)
                result = up.plan_upgrade_cleanup(snap, [self.baseline], self.target)
                self.assertEqual("refuse", result.decision)
                self.assertIn("out_of_scope_user_context", result.reason_codes)
                self.assertEqual((), result.delete_files)
                self.assertEqual((), result.remove_empty_dirs)

    def test_missing_uninstaller_on_trusted_baseline_refuses(self):
        # All payload files match, but Uninstall.exe is missing -> refuse with zero mutations.
        snap = snapshot_from_manifest(self.baseline, include_uninstaller=False)
        result = up.plan_upgrade_cleanup(snap, [self.baseline], self.target)
        self.assertEqual("refuse", result.decision)
        self.assertIn("unverified_uninstaller", result.reason_codes)
        self.assertEqual((), result.delete_files)
        self.assertEqual((), result.remove_empty_dirs)

    def test_unreadable_uninstaller_refuses(self):
        snap = snapshot_from_manifest(
            self.baseline,
            include_uninstaller=False,
            unreadable_paths={"Uninstall.exe"},
        )
        result = up.plan_upgrade_cleanup(snap, [self.baseline], self.target)
        self.assertEqual("refuse", result.decision)
        self.assertIn("unverified_uninstaller", result.reason_codes)
        self.assertEqual((), result.delete_files)
        self.assertEqual((), result.remove_empty_dirs)

    def test_modified_stale_file_refuses_with_hash_mismatch(self):
        files = dict(self.baseline.files)
        files["System.Windows.Forms.dll"] = up.sha256_bytes(b"user-replacement-bytes")
        snap = up.InstallSnapshot(files=files)

        result = up.plan_upgrade_cleanup(snap, [self.baseline], self.target)
        self.assertEqual("refuse", result.decision)
        self.assertIn("hash_mismatch", result.reason_codes)
        self.assertEqual((), result.delete_files)
        self.assertEqual((), result.remove_empty_dirs)

    def test_modified_kept_file_refuses_with_hash_mismatch(self):
        files = dict(self.baseline.files)
        files["EITS.dll"] = up.sha256_bytes(b"modified-eits-dll")
        snap = up.InstallSnapshot(files=files)

        result = up.plan_upgrade_cleanup(snap, [self.baseline], self.target)
        self.assertEqual("refuse", result.decision)
        self.assertIn("hash_mismatch", result.reason_codes)
        self.assertEqual((), result.delete_files)

    def test_unknown_baseline_is_refused(self):
        snap = up.InstallSnapshot(
            files={
                "EITS.exe": up.sha256_bytes(b"unreleased-dev-build"),
                "CustomTool.dll": up.sha256_bytes(b"unknown-binary"),
            }
        )
        result = up.plan_upgrade_cleanup(snap, [self.baseline], self.target)
        self.assertEqual("refuse", result.decision)
        self.assertIn("unknown_baseline", result.reason_codes)
        self.assertEqual((), result.delete_files)

    def test_unknown_uninstaller_during_upgrade_is_refused(self):
        snap = snapshot_from_manifest(
            self.baseline,
            uninstaller_sha256=up.sha256_bytes(b"unknown-user-or-tampered-uninstaller"),
        )
        result = up.plan_upgrade_cleanup(snap, [self.baseline], self.target)
        self.assertEqual("refuse", result.decision)
        self.assertIn("unverified_uninstaller", result.reason_codes)
        self.assertEqual((), result.delete_files)
        self.assertEqual((), result.remove_empty_dirs)

    def test_uninstaller_present_when_manifest_has_no_uninstaller_hash_is_refused(self):
        baseline_no_uninst = up.PayloadManifest(
            self.baseline.release_id,
            dict(self.baseline.files),
            uninstaller_sha256=None,
        )
        snap = snapshot_from_manifest(
            self.baseline,
            uninstaller_sha256=up.sha256_bytes(b"some-uninstaller"),
        )
        result = up.plan_upgrade_cleanup(snap, [baseline_no_uninst], self.target)
        self.assertEqual("refuse", result.decision)
        self.assertIn("unverified_uninstaller", result.reason_codes)
        self.assertEqual((), result.delete_files)

    def test_unknown_uninstaller_in_empty_dir_refuses_clean_install(self):
        snap = up.InstallSnapshot(
            files={"Uninstall.exe": up.sha256_bytes(b"unknown-occupant")}
        )
        result = up.plan_upgrade_cleanup(snap, [self.baseline], self.target)
        self.assertEqual("refuse", result.decision)
        self.assertIn("unverified_uninstaller", result.reason_codes)
        self.assertEqual((), result.delete_files)

    def test_unknown_uninstaller_during_repeat_target_upgrade_is_refused(self):
        snap = snapshot_from_manifest(
            self.target,
            uninstaller_sha256=up.sha256_bytes(b"modified-target-uninstaller"),
        )
        result = up.plan_upgrade_cleanup(snap, [self.baseline], self.target)
        self.assertEqual("refuse", result.decision)
        self.assertIn("unverified_uninstaller", result.reason_codes)
        self.assertEqual((), result.delete_files)


class ContainmentAmbiguityAndCollisions(unittest.TestCase):
    def setUp(self):
        self.baseline, self.target = load_fixtures()

    def test_ascii_case_change_is_kept_not_stale(self):
        baseline = up.PayloadManifest(
            "0.1.0",
            {"EITS.dll": "1" * 64, "Old.dll": "2" * 64},
            uninstaller_sha256=TEST_UNINSTALLER_SHA,
        )
        target = up.PayloadManifest("1.0.0", {"eits.DLL": "a" * 64})
        snap = snapshot_from_manifest(baseline)
        result = up.plan_upgrade_cleanup(snap, [baseline], target)

        self.assertEqual("proceed", result.decision)
        self.assertEqual(("Old.dll",), result.delete_files)
        self.assertEqual((), result.ambiguous_paths)

    def test_non_ascii_case_pair_refuses_as_ambiguous(self):
        baseline = up.PayloadManifest("0.1.0", {"\u00c4rger.dll": "1" * 64}, uninstaller_sha256=TEST_UNINSTALLER_SHA)
        target = up.PayloadManifest("1.0.0", {"\u00e4rger.dll": "a" * 64})
        snap = snapshot_from_manifest(baseline)

        result = up.plan_upgrade_cleanup(snap, [baseline], target)
        self.assertEqual("refuse", result.decision)
        self.assertIn("ambiguous_path", result.reason_codes)
        self.assertEqual((("\u00c4rger.dll", "\u00e4rger.dll"),), result.ambiguous_paths)
        self.assertEqual((), result.delete_files)

    def test_unicode_nfc_nfd_pair_refuses_as_ambiguous(self):
        baseline = up.PayloadManifest("0.1.0", {"caf\u00e9.dll": "1" * 64}, uninstaller_sha256=TEST_UNINSTALLER_SHA)
        target = up.PayloadManifest("1.0.0", {"cafe\u0301.dll": "a" * 64})
        snap = snapshot_from_manifest(baseline)

        result = up.plan_upgrade_cleanup(snap, [baseline], target)
        self.assertEqual("refuse", result.decision)
        self.assertIn("ambiguous_path", result.reason_codes)
        self.assertEqual((("cafe\u0301.dll", "caf\u00e9.dll"),), result.ambiguous_paths)
        self.assertEqual((), result.delete_files)

    def test_expanding_case_fold_is_kept_distinct(self):
        baseline = up.PayloadManifest("0.1.0", {"Stra\u00dfe.dll": "1" * 64}, uninstaller_sha256=TEST_UNINSTALLER_SHA)
        target = up.PayloadManifest("1.0.0", {"Strasse.dll": "a" * 64})
        snap = snapshot_from_manifest(baseline)

        result = up.plan_upgrade_cleanup(snap, [baseline], target)
        self.assertEqual("proceed", result.decision)
        self.assertEqual(("Stra\u00dfe.dll",), result.delete_files)
        self.assertEqual((), result.ambiguous_paths)

    def test_short_name_alias_refuses(self):
        for bad_name in ("EITSSE~2.DLL", "PROGRA~1/x.dll"):
            with self.subTest(bad_name=bad_name):
                baseline = up.PayloadManifest("0.1.0", {bad_name: "1" * 64}, uninstaller_sha256=TEST_UNINSTALLER_SHA)
                target = up.PayloadManifest("1.0.0", {"EITS.exe": "a" * 64})
                snap = snapshot_from_manifest(baseline)
                result = up.plan_upgrade_cleanup(snap, [baseline], target)
                self.assertEqual("refuse", result.decision)
                self.assertIn("short_name_alias", result.reason_codes)
                self.assertIn(bad_name, result.short_names)
                self.assertEqual((), result.delete_files)

    def test_duplicate_ascii_folded_directory_names_on_disk_refuses(self):
        snap = snapshot_from_manifest(self.baseline, extra_dirs={"de", "DE"})
        result = up.plan_upgrade_cleanup(snap, [self.baseline], self.target)
        self.assertEqual("refuse", result.decision)
        self.assertIn("ambiguous_path", result.reason_codes)
        self.assertEqual((("DE", "de"),), result.ambiguous_paths)
        self.assertEqual((), result.delete_files)
        self.assertEqual((), result.remove_empty_dirs)

    def test_ambiguous_unicode_and_short_name_directories_refuse(self):
        snap_unicode = snapshot_from_manifest(self.baseline, extra_dirs={"caf\u00e9", "cafe\u0301"})
        res_unicode = up.plan_upgrade_cleanup(snap_unicode, [self.baseline], self.target)
        self.assertEqual("refuse", res_unicode.decision)
        self.assertIn("ambiguous_path", res_unicode.reason_codes)
        self.assertEqual((), res_unicode.delete_files)

        snap_short = snapshot_from_manifest(self.baseline, extra_dirs={"PROGRA~1"})
        res_short = up.plan_upgrade_cleanup(snap_short, [self.baseline], self.target)
        self.assertEqual("refuse", res_short.decision)
        self.assertIn("short_name_alias", res_short.reason_codes)
        self.assertIn("PROGRA~1", res_short.short_names)
        self.assertEqual((), res_short.delete_files)

    def test_user_directory_at_target_file_path_refuses_with_zero_mutations(self):
        snap = snapshot_from_manifest(self.baseline, extra_dirs={"clrgcexp.dll"})
        result = up.plan_upgrade_cleanup(snap, [self.baseline], self.target)
        self.assertEqual("refuse", result.decision)
        self.assertIn("path_type_collision", result.reason_codes)
        self.assertEqual((), result.delete_files)
        self.assertEqual((), result.remove_empty_dirs)

    def test_user_file_at_target_parent_directory_path_refuses_with_zero_mutations(self):
        target_with_dir = up.PayloadManifest(
            "1.0.0-with-dir",
            {**self.target.files, "locales/en.dll": "5" * 64},
            uninstaller_sha256=self.target.uninstaller_sha256,
        )
        snap = snapshot_from_manifest(
            self.baseline,
            extra_files={"locales": up.sha256_bytes(b"user-file-blocking-dir")},
        )
        result = up.plan_upgrade_cleanup(snap, [self.baseline], target_with_dir)
        self.assertEqual("refuse", result.decision)
        self.assertIn("path_type_collision", result.reason_codes)
        self.assertEqual((), result.delete_files)
        self.assertEqual((), result.remove_empty_dirs)

    def test_directory_at_stale_baseline_file_or_uninstaller_refuses(self):
        files = dict(self.baseline.files)
        files.pop("System.Windows.Forms.dll")
        snap_stale = up.InstallSnapshot(
            files=files,
            dirs=frozenset({"System.Windows.Forms.dll"}),
        )
        res_stale = up.plan_upgrade_cleanup(snap_stale, [self.baseline], self.target)
        self.assertEqual("refuse", res_stale.decision)
        self.assertIn("path_type_collision", res_stale.reason_codes)
        self.assertEqual((), res_stale.delete_files)

        snap_uninst = snapshot_from_manifest(
            self.baseline,
            include_uninstaller=False,
            extra_dirs={"Uninstall.exe"},
        )
        res_uninst = up.plan_upgrade_cleanup(snap_uninst, [self.baseline], self.target)
        self.assertEqual("refuse", res_uninst.decision)
        self.assertIn("path_type_collision", res_uninst.reason_codes)
        self.assertEqual((), res_uninst.delete_files)

    def test_manifest_internal_file_directory_collision_refuses(self):
        bad_target = up.PayloadManifest(
            "1.0.0-bad",
            {"locales": "1" * 64, "locales/en.dll": "2" * 64},
        )
        result = up.plan_upgrade_cleanup(up.InstallSnapshot(), [self.baseline], bad_target)
        self.assertEqual("refuse", result.decision)
        self.assertIn("path_type_collision", result.reason_codes)
        self.assertEqual((), result.delete_files)

    def test_invalid_manifest_paths_refused(self):
        bad_paths = [
            "..\\outside.dll",
            "de/../../outside.dll",
            "C:\\Windows\\System32\\x.dll",
            "./C:/outside.dll",
            "\\\\server\\share\\x.dll",
            "a.dll:ads",
            "a*.dll",
            "CON.dll",
            "de/NUL.txt",
            "de/x.dll.",
            " x.dll",
        ]
        target = up.PayloadManifest("1.0.0", {"EITS.exe": "a" * 64})
        for raw in bad_paths:
            with self.subTest(raw=raw):
                baseline = up.PayloadManifest("0.1.0", {raw: "1" * 64})
                result = up.plan_upgrade_cleanup(up.InstallSnapshot(), [baseline], target)
                self.assertEqual("refuse", result.decision)
                self.assertIn("invalid_manifest_path", result.reason_codes)
                self.assertEqual((), result.delete_files)

    def test_duplicate_manifest_entries_refused(self):
        baseline = up.PayloadManifest("0.1.0", {"de/x.dll": "1" * 64, "DE\\X.DLL": "2" * 64})
        target = up.PayloadManifest("1.0.0", {"EITS.exe": "a" * 64})
        result = up.plan_upgrade_cleanup(up.InstallSnapshot(), [baseline], target)
        self.assertEqual("refuse", result.decision)
        self.assertIn("duplicate_manifest_entry", result.reason_codes)
        self.assertEqual((), result.delete_files)

    def test_reparse_point_in_intermediate_dir_synthetic_refuses(self):
        # Platform-independent representation (runs on standard Windows without Developer Mode
        # or elevation). Real Windows NTFS junction/reparse-point acceptance is separate.
        snap = snapshot_from_manifest(self.baseline, reparse_points={"de"})
        result = up.plan_upgrade_cleanup(snap, [self.baseline], self.target)
        self.assertEqual("refuse", result.decision)
        self.assertIn("reparse_point", result.reason_codes)
        self.assertEqual((), result.delete_files)
        self.assertEqual((), result.remove_empty_dirs)

    def test_reparse_point_in_intermediate_dir_refuses_and_protects_external_target(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            instdir = root / "EITS"
            external = root / "ExternalTarget"
            external.mkdir()
            sentinel = external / "important.txt"
            sentinel.write_text("do-not-delete\n", encoding="utf-8")
            sentinel_hash = up.sha256_bytes(sentinel.read_bytes())

            instdir.mkdir()
            exe = instdir / "EITS.exe"
            exe.write_bytes(b"exe")
            try:
                (instdir / "de").symlink_to(external, target_is_directory=True)
            except (OSError, NotImplementedError) as exc:
                self.skipTest(
                    f"OS does not permit unprivileged symlink creation ({exc}); "
                    "covered by test_reparse_point_in_intermediate_dir_synthetic_refuses; "
                    "real Windows reparse-point acceptance is separate."
                )

            baseline = up.PayloadManifest(
                "0.1.0",
                {
                    "EITS.exe": up.sha256_bytes(b"exe"),
                    "de/important.txt": sentinel_hash,
                },
                uninstaller_sha256=TEST_UNINSTALLER_SHA,
            )
            target = up.PayloadManifest("1.0.0", {"EITS.exe": "a" * 64})
            snap = up.snapshot_directory(instdir)
            result = up.plan_upgrade_cleanup(snap, [baseline], target)

            self.assertEqual("refuse", result.decision)
            self.assertIn("reparse_point", result.reason_codes)
            self.assertEqual((), result.delete_files)
            self.assertEqual((), result.remove_empty_dirs)
            self.assertTrue(sentinel.exists())
            self.assertEqual(sentinel_hash, up.sha256_bytes(sentinel.read_bytes()))

    def test_reparse_point_at_install_root_refuses(self):
        snap = snapshot_from_manifest(self.baseline, reparse_points={"."})
        result = up.plan_upgrade_cleanup(snap, [self.baseline], self.target)
        self.assertEqual("refuse", result.decision)
        self.assertIn("reparse_point", result.reason_codes)
        self.assertEqual((), result.delete_files)

    def test_reparse_point_at_stale_file_refuses(self):
        snap = snapshot_from_manifest(
            self.baseline,
            reparse_points={"System.Windows.Forms.dll"},
        )
        result = up.plan_upgrade_cleanup(snap, [self.baseline], self.target)
        self.assertEqual("refuse", result.decision)
        self.assertIn("reparse_point", result.reason_codes)
        self.assertEqual((), result.delete_files)


class InterruptedUpgradesAndLocks(unittest.TestCase):
    def setUp(self):
        self.baseline, self.target = load_fixtures()

    def test_locked_file_refuses_upgrade_with_zero_deletions(self):
        snap = snapshot_from_manifest(self.baseline, locked_paths={"EITS.exe"})
        result = up.plan_upgrade_cleanup(snap, [self.baseline], self.target)
        self.assertEqual("refuse", result.decision)
        self.assertIn("locked_file", result.reason_codes)
        self.assertEqual((), result.delete_files)
        self.assertEqual((), result.remove_empty_dirs)

    def test_unjournaled_mixed_payload_is_refused_with_recovery_guidance(self):
        mixed = dict(self.target.files)
        mixed["mscordaccore_amd64_amd64_8.0.11.dll"] = self.baseline.files["mscordaccore_amd64_amd64_8.0.11.dll"]
        mixed["de/System.Windows.Forms.resources.dll"] = self.baseline.files["de/System.Windows.Forms.resources.dll"]
        snap = up.InstallSnapshot(files=mixed)

        result = up.plan_upgrade_cleanup(snap, [self.baseline], self.target, journal=None)
        self.assertEqual("refuse", result.decision)
        self.assertIn("interrupted_upgrade_unverified", result.reason_codes)
        self.assertEqual((), result.delete_files)
        self.assertEqual((), result.remove_empty_dirs)
        self.assertTrue(any("docs/upgrade-recovery.md" in d for d in result.diagnostics))

    def test_journal_naming_valid_ids_still_refuses_under_1_0_policy(self):
        mixed = dict(self.target.files)
        mixed["mscordaccore_amd64_amd64_8.0.11.dll"] = self.baseline.files["mscordaccore_amd64_amd64_8.0.11.dll"]
        snap = up.InstallSnapshot(files=mixed)

        for phase in ("staging", "applying", "cleaning"):
            with self.subTest(phase=phase):
                journal = up.UpgradeJournal(
                    source_baseline_id=self.baseline.release_id,
                    target_id=self.target.release_id,
                    phase=phase,
                )
                result = up.plan_upgrade_cleanup(snap, [self.baseline], self.target, journal=journal)
                self.assertEqual("refuse", result.decision)
                self.assertIn("interrupted_upgrade_refused", result.reason_codes)
                self.assertEqual((), result.delete_files)
                self.assertEqual((), result.remove_empty_dirs)
                self.assertTrue(any("docs/upgrade-recovery.md" in d for d in result.diagnostics))

    def test_partial_baseline_missing_files_refuses(self):
        partial = dict(self.baseline.files)
        partial.pop("EITS.deps.json")
        snap = up.InstallSnapshot(files=partial)

        result = up.plan_upgrade_cleanup(snap, [self.baseline], self.target)
        self.assertEqual("refuse", result.decision)
        self.assertIn("unknown_baseline", result.reason_codes)
        self.assertEqual((), result.delete_files)


if __name__ == "__main__":
    unittest.main()
