"""Synthetic regression tests for installer upgrade cleanup (.NET 8 -> .NET 10).

Strictly read-only: tests use in-memory snapshots or temporary directories under
tempfile.TemporaryDirectory(), verify byte-for-byte preservation of all files
on disk, never run NSIS, and never touch any real install or user folder.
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


def load_fixtures() -> tuple[up.PayloadManifest, up.PayloadManifest]:
    baseline = up.PayloadManifest.from_json_file(FIXTURES / "baseline-net8.manifest.json")
    target = up.PayloadManifest.from_json_file(FIXTURES / "target-net10.manifest.json")
    return baseline, target


def snapshot_from_manifest(
    manifest: up.PayloadManifest,
    *,
    extra_files: dict[str, str] | None = None,
    include_uninstaller: bool = True,
    locked_paths: set[str] | None = None,
    reparse_points: set[str] | None = None,
) -> up.InstallSnapshot:
    files = dict(manifest.files)
    if include_uninstaller:
        files["Uninstall.exe"] = up.sha256_bytes(b"synthetic-nsis-uninstaller")
    if extra_files:
        files.update(extra_files)
    return up.InstallSnapshot(
        files=files,
        dirs=frozenset(),
        reparse_points=frozenset(reparse_points or ()),
        locked_paths=frozenset(locked_paths or ()),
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
        self.assertEqual("0.1.0-net8", result.matched_baseline_id)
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
        # de/ still holds a preserved user file, so it must NOT be scheduled for removal.
        self.assertEqual(("fr", "zh-Hans"), result.remove_empty_dirs)

    def test_external_user_labs_and_settings_are_never_touched(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            instdir = root / "LocalAppData" / "Programs" / "EITS"
            settings_file = root / "LocalAppData" / "EITS" / "settings.json"
            docs_lab = root / "Documents" / "EITS labs" / "baseline-saved.eits.json"

            # Populate real temp files matching real SHA-256 digests.
            baseline_files: dict[str, str] = {}
            for rel, _ in self.baseline.files.items():
                p = instdir / rel
                p.parent.mkdir(parents=True, exist_ok=True)
                content = f"baseline-bytes:{rel}".encode("utf-8")
                p.write_bytes(content)
                baseline_files[rel] = up.sha256_bytes(content)
            (instdir / "Uninstall.exe").write_bytes(b"nsis-uninstaller")

            settings_file.parent.mkdir(parents=True, exist_ok=True)
            settings_file.write_text('{"tourCompleted": true}\n', encoding="utf-8")
            docs_lab.parent.mkdir(parents=True, exist_ok=True)
            docs_lab.write_text('{"name": "Sales Lab"}\n', encoding="utf-8")

            before_settings = up.sha256_bytes(settings_file.read_bytes())
            before_lab = up.sha256_bytes(docs_lab.read_bytes())
            before_tree = tree_digest(root)

            baseline = up.PayloadManifest("0.1.0-net8", baseline_files)
            snap = up.snapshot_directory(instdir)
            result = up.plan_upgrade_cleanup(snap, [baseline], self.target)

            self.assertEqual("proceed", result.decision)
            self.assertEqual(7, len(result.delete_files))
            self.assertEqual(before_settings, up.sha256_bytes(settings_file.read_bytes()))
            self.assertEqual(before_lab, up.sha256_bytes(docs_lab.read_bytes()))
            self.assertEqual(before_tree, tree_digest(root))

    def test_clean_install_into_empty_dir_is_noop(self):
        snap = up.InstallSnapshot()
        result = up.plan_upgrade_cleanup(snap, [self.baseline], self.target)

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

            before = tree_digest(instdir)
            baseline = up.PayloadManifest("0.1.0-net8", files)
            target = up.PayloadManifest("1.0.0-net10", {"EITS.exe": "c" * 64})
            result = up.plan_upgrade_cleanup(up.snapshot_directory(instdir), [baseline], target)

            self.assertEqual("proceed", result.decision)
            self.assertEqual(2, len(result.delete_files))
            self.assertEqual(("de",), result.remove_empty_dirs)
            self.assertEqual(before, tree_digest(instdir))


class OwnershipAndTamperSafety(unittest.TestCase):
    def setUp(self):
        self.baseline, self.target = load_fixtures()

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


class ContainmentAndAmbiguousPaths(unittest.TestCase):
    def test_ascii_case_change_is_kept_not_stale(self):
        baseline = up.PayloadManifest(
            "0.1.0",
            {"EITS.dll": "1" * 64, "Old.dll": "2" * 64},
        )
        target = up.PayloadManifest(
            "1.0.0",
            {"eits.DLL": "a" * 64},
        )
        snap = snapshot_from_manifest(baseline)
        result = up.plan_upgrade_cleanup(snap, [baseline], target)

        self.assertEqual("proceed", result.decision)
        self.assertEqual(("Old.dll",), result.delete_files)
        self.assertEqual((), result.ambiguous_paths)

    def test_non_ascii_case_pair_refuses_as_ambiguous(self):
        baseline = up.PayloadManifest("0.1.0", {"\u00c4rger.dll": "1" * 64})
        target = up.PayloadManifest("1.0.0", {"\u00e4rger.dll": "a" * 64})
        snap = snapshot_from_manifest(baseline)

        result = up.plan_upgrade_cleanup(snap, [baseline], target)
        self.assertEqual("refuse", result.decision)
        self.assertIn("ambiguous_path", result.reason_codes)
        self.assertEqual((("\u00c4rger.dll", "\u00e4rger.dll"),), result.ambiguous_paths)
        self.assertEqual((), result.delete_files)

    def test_unicode_nfc_nfd_pair_refuses_as_ambiguous(self):
        baseline = up.PayloadManifest("0.1.0", {"caf\u00e9.dll": "1" * 64})
        target = up.PayloadManifest("1.0.0", {"cafe\u0301.dll": "a" * 64})
        snap = snapshot_from_manifest(baseline)

        result = up.plan_upgrade_cleanup(snap, [baseline], target)
        self.assertEqual("refuse", result.decision)
        self.assertIn("ambiguous_path", result.reason_codes)
        self.assertEqual((("cafe\u0301.dll", "caf\u00e9.dll"),), result.ambiguous_paths)
        self.assertEqual((), result.delete_files)

    def test_expanding_case_fold_is_kept_distinct(self):
        baseline = up.PayloadManifest("0.1.0", {"Stra\u00dfe.dll": "1" * 64})
        target = up.PayloadManifest("1.0.0", {"Strasse.dll": "a" * 64})
        snap = snapshot_from_manifest(baseline)

        result = up.plan_upgrade_cleanup(snap, [baseline], target)
        self.assertEqual("proceed", result.decision)
        self.assertEqual(("Stra\u00dfe.dll",), result.delete_files)
        self.assertEqual((), result.ambiguous_paths)

    def test_short_name_alias_refuses(self):
        for bad_name in ("EITSSE~2.DLL", "PROGRA~1/x.dll"):
            with self.subTest(bad_name=bad_name):
                baseline = up.PayloadManifest("0.1.0", {bad_name: "1" * 64})
                target = up.PayloadManifest("1.0.0", {"EITS.exe": "a" * 64})
                snap = snapshot_from_manifest(baseline)
                result = up.plan_upgrade_cleanup(snap, [baseline], target)
                self.assertEqual("refuse", result.decision)
                self.assertIn("short_name_alias", result.reason_codes)
                self.assertIn(bad_name, result.short_names)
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
        baseline = up.PayloadManifest(
            "0.1.0",
            {"de/x.dll": "1" * 64, "DE\\X.DLL": "2" * 64},
        )
        target = up.PayloadManifest("1.0.0", {"EITS.exe": "a" * 64})
        result = up.plan_upgrade_cleanup(up.InstallSnapshot(), [baseline], target)
        self.assertEqual("refuse", result.decision)
        self.assertIn("duplicate_manifest_entry", result.reason_codes)
        self.assertEqual((), result.delete_files)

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
            # Symlink models a Windows directory junction inside $INSTDIR.
            (instdir / "de").symlink_to(external, target_is_directory=True)

            baseline = up.PayloadManifest(
                "0.1.0",
                {
                    "EITS.exe": up.sha256_bytes(b"exe"),
                    "de/important.txt": sentinel_hash,
                },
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
        baseline, target = load_fixtures()
        snap = snapshot_from_manifest(baseline, reparse_points={"."})
        result = up.plan_upgrade_cleanup(snap, [baseline], target)
        self.assertEqual("refuse", result.decision)
        self.assertIn("reparse_point", result.reason_codes)
        self.assertEqual((), result.delete_files)

    def test_reparse_point_at_stale_file_refuses(self):
        baseline, target = load_fixtures()
        snap = snapshot_from_manifest(
            baseline,
            reparse_points={"System.Windows.Forms.dll"},
        )
        result = up.plan_upgrade_cleanup(snap, [baseline], target)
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

    def test_unjournaled_mixed_payload_is_refused(self):
        # Mix of target-only (.NET 10) and baseline-only (.NET 8) files without a journal.
        mixed = dict(self.target.files)
        mixed["mscordaccore_amd64_amd64_8.0.11.dll"] = self.baseline.files["mscordaccore_amd64_amd64_8.0.11.dll"]
        mixed["de/System.Windows.Forms.resources.dll"] = self.baseline.files["de/System.Windows.Forms.resources.dll"]
        snap = up.InstallSnapshot(files=mixed)

        result = up.plan_upgrade_cleanup(snap, [self.baseline], self.target, journal=None)
        self.assertEqual("refuse", result.decision)
        self.assertIn("interrupted_upgrade_unverified", result.reason_codes)
        self.assertEqual((), result.delete_files)

    def test_journaled_cleaning_phase_resumes_idempotently(self):
        # All target files are present; some stale .NET 8 files were already deleted,
        # while two remain alongside a user-created lab.
        files = dict(self.target.files)
        files["mscordaccore_amd64_amd64_8.0.11.dll"] = self.baseline.files["mscordaccore_amd64_amd64_8.0.11.dll"]
        files["fr/System.Windows.Forms.resources.dll"] = self.baseline.files["fr/System.Windows.Forms.resources.dll"]
        files["user-note.eits.json"] = up.sha256_bytes(b"user-lab")
        snap = up.InstallSnapshot(files=files, dirs=frozenset({"fr", "de"}))
        journal = up.UpgradeJournal(
            source_baseline_id="0.1.0-net8",
            target_id="1.0.0-net10",
            phase="cleaning",
        )

        result = up.plan_upgrade_cleanup(snap, [self.baseline], self.target, journal=journal)
        self.assertEqual("proceed", result.decision)
        self.assertEqual("0.1.0-net8", result.matched_baseline_id)
        self.assertEqual("cleaning", result.resumed_from_phase)
        self.assertEqual(
            (
                "fr/System.Windows.Forms.resources.dll",
                "mscordaccore_amd64_amd64_8.0.11.dll",
            ),
            result.delete_files,
        )
        self.assertEqual(("de", "fr"), result.remove_empty_dirs)
        self.assertEqual(("user-note.eits.json",), result.preserve_files)

    def test_journaled_applying_phase_with_valid_hashes_resumes(self):
        # Mid-apply interruption: some shared files already updated to .NET 10,
        # others still at .NET 8, plus one new .NET 10 file and remaining stale .NET 8 files.
        files = dict(self.baseline.files)
        files["EITS.exe"] = self.target.files["EITS.exe"]
        files["clrgcexp.dll"] = self.target.files["clrgcexp.dll"]
        snap = up.InstallSnapshot(files=files)
        journal = up.UpgradeJournal(
            source_baseline_id="0.1.0-net8",
            target_id="1.0.0-net10",
            phase="applying",
        )

        result = up.plan_upgrade_cleanup(snap, [self.baseline], self.target, journal=journal)
        self.assertEqual("proceed", result.decision)
        self.assertEqual("applying", result.resumed_from_phase)
        self.assertEqual(7, len(result.delete_files))
        self.assertEqual(("de", "fr", "zh-Hans"), result.remove_empty_dirs)

    def test_journaled_interrupted_upgrade_with_corrupted_file_refuses(self):
        # Mid-apply interruption where EITS.dll was truncated/corrupted on disk.
        files = dict(self.baseline.files)
        files["EITS.dll"] = up.sha256_bytes(b"truncated-corrupt-bytes")
        snap = up.InstallSnapshot(files=files)
        journal = up.UpgradeJournal(
            source_baseline_id="0.1.0-net8",
            target_id="1.0.0-net10",
            phase="applying",
        )

        result = up.plan_upgrade_cleanup(snap, [self.baseline], self.target, journal=journal)
        self.assertEqual("refuse", result.decision)
        self.assertIn("hash_mismatch", result.reason_codes)
        self.assertEqual((), result.delete_files)

    def test_journaled_upgrade_with_unknown_baseline_or_target_mismatch_refuses(self):
        snap = snapshot_from_manifest(self.baseline)
        bad_journals = [
            up.UpgradeJournal("0.0.9-unknown", "1.0.0-net10", "cleaning"),
            up.UpgradeJournal("0.1.0-net8", "1.1.0-other", "cleaning"),
            up.UpgradeJournal("0.1.0-net8", "1.0.0-net10", "unknown-phase"),
        ]
        for journal in bad_journals:
            with self.subTest(journal=journal):
                result = up.plan_upgrade_cleanup(snap, [self.baseline], self.target, journal=journal)
                self.assertEqual("refuse", result.decision)
                self.assertIn("journal_mismatch", result.reason_codes)
                self.assertEqual((), result.delete_files)


if __name__ == "__main__":
    unittest.main()
