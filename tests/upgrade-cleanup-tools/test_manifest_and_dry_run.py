"""Synthetic tests for offline manifest builder/validator, dry-run reporter
(backed by merged #191 planner), mixed/interrupted-tree refusal matrix,
and locked-file outcomes.

Strictly read-only against controlled synthetic temp directories; never runs
NSIS, never deletes or modifies real install/user paths, and never opens a
network socket. On unprivileged Windows without Developer Mode, OS symlink
creation skips cleanly while platform-independent reparse-point tests run;
real Windows NTFS/reparse-point acceptance is separate.
"""
from __future__ import annotations

import io
import json
import os
import sys
import tempfile
import unittest
from contextlib import redirect_stderr, redirect_stdout
from pathlib import Path

HERE = Path(__file__).resolve().parent
if str(HERE) not in sys.path:
    sys.path.insert(0, str(HERE))

import dry_run_report as dr
import manifest_tool as mt

SOURCE_SHA_8 = "06f00aae918693aa073291735ab1668d50433201"
SOURCE_SHA_10 = "f00e63e000000000000000000000000000000000"


def write_tree(root: Path, files: dict[str, bytes], empty_dirs: list[str] | None = None) -> None:
    root.mkdir(parents=True, exist_ok=True)
    for rel, data in files.items():
        p = root / rel
        p.parent.mkdir(parents=True, exist_ok=True)
        p.write_bytes(data)
    for d in empty_dirs or []:
        (root / d).mkdir(parents=True, exist_ok=True)


def tree_state(root: Path) -> tuple[list[str], list[tuple[str, bytes]]]:
    dirs: list[str] = []
    files: list[tuple[str, bytes]] = []
    for dp, dns, fns in os.walk(root, topdown=True, followlinks=False):
        dns.sort()
        cur = Path(dp)
        for d in dns:
            dirs.append((cur / d).relative_to(root).as_posix())
        for f in sorted(fns):
            p = cur / f
            files.append((p.relative_to(root).as_posix(), p.read_bytes()))
    return dirs, files


def build_synthetic_pair(tmp: Path) -> tuple[dict, dict, Path, Path]:
    pub8 = tmp / "pub8"
    pub10 = tmp / "pub10"
    write_tree(
        pub8,
        {
            "EITS.exe": b"net8-exe",
            "EITS.dll": b"net8-dll",
            "System.Windows.Forms.dll": b"net8-winforms",
            "mscordaccore_amd64_amd64_8.0.11.dll": b"net8-dac",
            "de/System.Windows.Forms.resources.dll": b"net8-de-res",
            "fr/System.Windows.Forms.resources.dll": b"net8-fr-res",
        },
    )
    write_tree(
        pub10,
        {
            "EITS.exe": b"net10-exe",
            "EITS.dll": b"net10-dll",
            "clrgcexp.dll": b"net10-clrgcexp",
            "mscordaccore_amd64_amd64_10.0.15.dll": b"net10-dac",
        },
    )
    inst8 = tmp / "EITS-Setup-0.1.0-x64.exe"
    inst8.write_bytes(b"synthetic-setup-net8")
    uninst8 = tmp / "Uninstall-net8.exe"
    uninst8.write_bytes(b"synthetic-uninst-net8")

    inst10 = tmp / "EITS-Setup-1.0.0-x64.exe"
    inst10.write_bytes(b"synthetic-setup-net10")
    uninst10 = tmp / "Uninstall-net10.exe"
    uninst10.write_bytes(b"synthetic-uninst-net10")

    m8 = mt.build_manifest(
        pub8,
        release_id="0.1.0-net8-06f00aa",
        baseline_kind="internal_test_baseline",
        source_sha=SOURCE_SHA_8,
        sdk_version="8.0.428",
        target_framework="net8.0-windows",
        installer_path=inst8,
        uninstaller_path=uninst8,
    )
    m10 = mt.build_manifest(
        pub10,
        release_id="1.0.0-net10-candidate",
        baseline_kind="internal_test_baseline",
        source_sha=SOURCE_SHA_10,
        sdk_version="10.0.405",
        target_framework="net10.0-windows",
        installer_path=inst10,
        uninstaller_path=uninst10,
    )
    return m8, m10, uninst8, uninst10


class ManifestBuilderAndValidatorTests(unittest.TestCase):
    def test_build_and_validate_synthetic_manifests(self):
        with tempfile.TemporaryDirectory() as tmp:
            m8, m10, _, _ = build_synthetic_pair(Path(tmp))
            self.assertEqual([], mt.validate_manifest(m8))
            self.assertEqual([], mt.validate_manifest(m10))
            self.assertEqual(["de", "fr"], m8["controlled_directories"])
            self.assertEqual([], m10["controlled_directories"])
            self.assertEqual("Uninstall.exe", m8["uninstaller_evidence"]["relative_path"])
            self.assertNotIn("Uninstall.exe", m8["files"])

    def test_cli_build_is_stdout_only_and_read_only(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            pub = root / "pub"
            write_tree(pub, {"EITS.exe": b"exe"})
            before = tree_state(root)
            out, err = io.StringIO(), io.StringIO()
            with redirect_stdout(out), redirect_stderr(err):
                code = mt.main([
                    "build", str(pub),
                    "--release-id", "1.0.0-syn",
                    "--baseline-kind", "synthetic_fixture",
                    "--source-sha", SOURCE_SHA_10,
                    "--sdk-version", "10.0.405",
                    "--target-framework", "net10.0-windows",
                ])
            self.assertEqual(0, code, err.getvalue())
            parsed = json.loads(out.getvalue())
            self.assertEqual("1.0.0-syn", parsed["release_id"])
            self.assertEqual(before, tree_state(root))

    def test_build_rejects_uninstaller_inside_publish_dir(self):
        with tempfile.TemporaryDirectory() as tmp:
            pub = Path(tmp) / "pub"
            write_tree(pub, {"EITS.exe": b"exe", "Uninstall.exe": b"bad"})
            with self.assertRaisesRegex(mt.ManifestBuildError, "uninstaller_in_payload"):
                mt.build_manifest(
                    pub,
                    release_id="1.0.0-bad",
                    baseline_kind="synthetic_fixture",
                    source_sha=SOURCE_SHA_10,
                    sdk_version="10.0.405",
                    target_framework="net10.0-windows",
                )

    def test_build_rejects_symlink_in_publish_dir(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            pub = root / "pub"
            ext = root / "ext"
            ext.mkdir()
            (ext / "secret.txt").write_bytes(b"secret")
            write_tree(pub, {"EITS.exe": b"exe"})
            try:
                (pub / "de").symlink_to(ext, target_is_directory=True)
            except (OSError, NotImplementedError) as exc:
                self.skipTest(
                    f"OS does not permit unprivileged symlink creation ({exc}); "
                    "covered by test_reparse_point_and_enumeration_failures_refuse; "
                    "real Windows reparse-point acceptance is separate."
                )
            with self.assertRaisesRegex(mt.ManifestBuildError, "reparse point"):
                mt.build_manifest(
                    pub,
                    release_id="1.0.0-sym",
                    baseline_kind="synthetic_fixture",
                    source_sha=SOURCE_SHA_10,
                    sdk_version="10.0.405",
                    target_framework="net10.0-windows",
                )

    def test_validator_rejects_non_string_unhashable_baseline_kind_without_typeerror(self):
        base = {
            "schema_version": 1,
            "release_id": "1.0.0-test",
            "source_sha": SOURCE_SHA_10,
            "sdk_version": "10.0.405",
            "target_framework": "net10.0-windows",
            "runtime_identifier": "win-x64",
            "installer_sha256": None,
            "uninstaller_evidence": None,
            "controlled_directories": [],
            "files": {"EITS.exe": {"sha256": "a" * 64, "size_bytes": 10}},
        }
        for bad_kind in (["published_release"], {"kind": "published_release"}, 123, None, True):
            with self.subTest(bad_kind=bad_kind):
                issues = mt.validate_manifest({**base, "baseline_kind": bad_kind})
                self.assertIn("invalid_baseline_kind", [i.code for i in issues])

    def test_validator_rejects_unsafe_ambiguous_and_conflicting_entries(self):
        base = {
            "schema_version": 1,
            "release_id": "1.0.0-test",
            "baseline_kind": "synthetic_fixture",
            "source_sha": SOURCE_SHA_10,
            "sdk_version": "10.0.405",
            "target_framework": "net10.0-windows",
            "runtime_identifier": "win-x64",
            "installer_sha256": None,
            "uninstaller_evidence": None,
            "controlled_directories": [],
            "files": {"EITS.exe": {"sha256": "a" * 64, "size_bytes": 10}},
        }
        self.assertEqual([], mt.validate_manifest(base))

        cases = [
            ("unsafe_path", {**base, "files": {"../escape.dll": {"sha256": "a" * 64, "size_bytes": 1}}}),
            ("unsafe_path", {**base, "files": {"CON.dll": {"sha256": "a" * 64, "size_bytes": 1}}}),
            ("duplicate_identity", {**base, "files": {"a.dll": {"sha256": "a" * 64, "size_bytes": 1}, "A.DLL": {"sha256": "b" * 64, "size_bytes": 1}}}),
            ("ambiguous_identity", {**base, "files": {"caf\u00e9.dll": {"sha256": "a" * 64, "size_bytes": 1}, "cafe\u0301.dll": {"sha256": "b" * 64, "size_bytes": 1}}}),
            ("short_name_alias", {**base, "files": {"EITSSE~2.DLL": {"sha256": "a" * 64, "size_bytes": 1}}}),
            (
                "path_type_collision",
                {
                    **base,
                    "controlled_directories": ["de"],
                    "files": {
                        "de": {"sha256": "a" * 64, "size_bytes": 1},
                        "de/x.dll": {"sha256": "b" * 64, "size_bytes": 1},
                    },
                },
            ),
            ("missing_installer_sha256", {**base, "baseline_kind": "published_release"}),
            ("missing_uninstaller_evidence", {**base, "baseline_kind": "internal_test_baseline", "installer_sha256": "a" * 64}),
        ]
        for expected_code, bad_manifest in cases:
            with self.subTest(expected_code=expected_code):
                codes = [i.code for i in mt.validate_manifest(bad_manifest)]
                self.assertIn(expected_code, codes)


class DryRunReportingAndParityTests(unittest.TestCase):
    def test_production_mode_refuses_qa_only_baseline_with_zero_removals(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            m8, m10, uninst8, _ = build_synthetic_pair(root)
            instdir = root / "instdir"
            write_tree(
                instdir,
                {
                    "EITS.exe": b"net8-exe",
                    "EITS.dll": b"net8-dll",
                    "System.Windows.Forms.dll": b"net8-winforms",
                    "mscordaccore_amd64_amd64_8.0.11.dll": b"net8-dac",
                    "de/System.Windows.Forms.resources.dll": b"net8-de-res",
                    "fr/System.Windows.Forms.resources.dll": b"net8-fr-res",
                    "Uninstall.exe": uninst8.read_bytes(),
                },
            )
            # Default production_mode=True ignores internal_test_baseline (06f00aa is QA-only).
            report = dr.build_dry_run_report(dr.snapshot_folder(instdir), [m8], m10)
            self.assertEqual("refuse", report.decision)
            self.assertTrue(report.production_mode)
            self.assertIn("unknown_baseline", report.reason_codes)
            self.assertEqual((), report.known_owned_stale)
            self.assertEqual((), report.removable_empty_dirs)

    def test_qa_mode_classifies_owned_and_preserves_user_notes_and_empty_folders(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            m8, m10, uninst8, _ = build_synthetic_pair(root)
            instdir = root / "instdir"
            write_tree(
                instdir,
                {
                    "EITS.exe": b"net8-exe",
                    "EITS.dll": b"net8-dll",
                    "System.Windows.Forms.dll": b"net8-winforms",
                    "mscordaccore_amd64_amd64_8.0.11.dll": b"net8-dac",
                    "de/System.Windows.Forms.resources.dll": b"net8-de-res",
                    "fr/System.Windows.Forms.resources.dll": b"net8-fr-res",
                    "Uninstall.exe": uninst8.read_bytes(),
                    "user-note.eits.json": b'{"lab":"root-note"}',
                },
                empty_dirs=["de/notes", "de/notes/sub"],
            )
            before = tree_state(instdir)
            snap = dr.snapshot_folder(instdir)
            report = dr.build_dry_run_report(snap, [m8], m10, production_mode=False)

            self.assertEqual("proceed", report.decision)
            self.assertEqual("verified_baseline", report.uninstaller_status)
            self.assertEqual(
                (
                    "de/System.Windows.Forms.resources.dll",
                    "fr/System.Windows.Forms.resources.dll",
                    "mscordaccore_amd64_amd64_8.0.11.dll",
                    "System.Windows.Forms.dll",
                ),
                report.known_owned_stale,
            )
            self.assertEqual(("EITS.dll", "EITS.exe"), report.known_owned_kept)
            self.assertEqual((), report.changed_or_tampered)
            self.assertEqual(("user-note.eits.json",), report.unowned_user_files)
            self.assertEqual(("de/notes", "de/notes/sub"), report.unowned_user_dirs)
            self.assertEqual(("fr",), report.removable_empty_dirs)
            self.assertIn("decision: proceed", report.to_text())
            self.assertEqual("proceed", json.loads(report.to_json())["decision"])
            self.assertEqual(before, tree_state(instdir))

    def test_missing_unreadable_and_mismatched_uninstaller_refuse_with_zero_removals(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            m8, m10, uninst8, _ = build_synthetic_pair(root)
            base_files = {p: meta["sha256"] for p, meta in m8["files"].items()}

            # Missing Uninstall.exe
            res_missing = dr.build_dry_run_report(dr.DiskSnapshot(files=base_files), [m8], m10, production_mode=False)
            self.assertEqual("refuse", res_missing.decision)
            self.assertIn("unverified_uninstaller", res_missing.reason_codes)
            self.assertEqual((), res_missing.known_owned_stale)
            self.assertEqual((), res_missing.removable_empty_dirs)

            # Unreadable Uninstall.exe
            res_unread = dr.build_dry_run_report(
                dr.DiskSnapshot(files=base_files, unreadable_paths=frozenset({"Uninstall.exe"})),
                [m8], m10, production_mode=False,
            )
            self.assertEqual("refuse", res_unread.decision)
            self.assertIn("unverified_uninstaller", res_unread.reason_codes)
            self.assertEqual((), res_unread.known_owned_stale)

            # Mismatched Uninstall.exe
            res_bad = dr.build_dry_run_report(
                dr.DiskSnapshot(files={**base_files, "Uninstall.exe": "f" * 64}),
                [m8], m10, production_mode=False,
            )
            self.assertEqual("refuse", res_bad.decision)
            self.assertIn("unverified_uninstaller", res_bad.reason_codes)
            self.assertEqual((), res_bad.known_owned_stale)

    def test_ambiguous_baseline_and_out_of_scope_root_or_user_refuse(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            m8, m10, uninst8, _ = build_synthetic_pair(root)
            m8_dup = {**m8, "release_id": "0.1.0-net8-duplicate"}
            base_files = {
                **{p: meta["sha256"] for p, meta in m8["files"].items()},
                "Uninstall.exe": m8["uninstaller_evidence"]["sha256"],
            }

            # Ambiguous baseline identity (two baselines match identically).
            res_amb = dr.build_dry_run_report(dr.DiskSnapshot(files=base_files), [m8, m8_dup], m10, production_mode=False)
            self.assertEqual("refuse", res_amb.decision)
            self.assertIn("ambiguous_baseline", res_amb.reason_codes)
            self.assertEqual((), res_amb.known_owned_stale)

            # Out-of-scope install roots (/D= and machine-wide).
            for scope in ("custom_slash_d", "machine_wide"):
                res_root = dr.build_dry_run_report(
                    dr.DiskSnapshot(files=base_files, install_root_scope=scope),
                    [m8], m10, production_mode=False,
                )
                self.assertEqual("refuse", res_root.decision)
                self.assertIn("out_of_scope_root", res_root.reason_codes)
                self.assertEqual((), res_root.known_owned_stale)

            # Out-of-scope user contexts (elevated or unverified).
            for kwargs in ({"is_elevated": True}, {"user_context_verified": False}):
                res_user = dr.build_dry_run_report(
                    dr.DiskSnapshot(files=base_files, **kwargs),
                    [m8], m10, production_mode=False,
                )
                self.assertEqual("refuse", res_user.decision)
                self.assertIn("out_of_scope_user_context", res_user.reason_codes)
                self.assertEqual((), res_user.known_owned_stale)

    def test_reparse_point_and_enumeration_failures_refuse(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            m8, m10, _, _ = build_synthetic_pair(root)
            base_files = {
                **{p: meta["sha256"] for p, meta in m8["files"].items()},
                "Uninstall.exe": m8["uninstaller_evidence"]["sha256"],
            }

            # Synthetic intermediate reparse point (runs on all OSes including standard Windows 11).
            res_rp = dr.build_dry_run_report(
                dr.DiskSnapshot(files=base_files, reparse_points=frozenset({"de"})),
                [m8], m10, production_mode=False,
            )
            self.assertEqual("refuse", res_rp.decision)
            self.assertIn("reparse_point", res_rp.reason_codes)
            self.assertEqual((), res_rp.known_owned_stale)

            # Directory enumeration failure must refuse and never produce a cleanup plan.
            res_enum = dr.build_dry_run_report(
                dr.DiskSnapshot(files=base_files, enumeration_errors=frozenset({"de"})),
                [m8], m10, production_mode=False,
            )
            self.assertEqual("refuse", res_enum.decision)
            self.assertIn("enumeration_error", res_enum.reason_codes)
            self.assertEqual((), res_enum.known_owned_stale)

            # Unreadable payload file must refuse.
            res_read = dr.build_dry_run_report(
                dr.DiskSnapshot(files=base_files, unreadable_paths=frozenset({"EITS.exe"})),
                [m8], m10, production_mode=False,
            )
            self.assertEqual("refuse", res_read.decision)
            self.assertIn("unreadable_file", res_read.reason_codes)
            self.assertEqual((), res_read.known_owned_stale)

    def test_dry_run_reports_changed_file_and_refuses_with_zero_removals(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            m8, m10, uninst8, _ = build_synthetic_pair(root)
            instdir = root / "instdir"
            write_tree(
                instdir,
                {
                    "EITS.exe": b"net8-exe",
                    "EITS.dll": b"net8-dll",
                    "System.Windows.Forms.dll": b"USER-REPLACED-BYTES",
                    "mscordaccore_amd64_amd64_8.0.11.dll": b"net8-dac",
                    "de/System.Windows.Forms.resources.dll": b"net8-de-res",
                    "fr/System.Windows.Forms.resources.dll": b"net8-fr-res",
                    "Uninstall.exe": uninst8.read_bytes(),
                },
            )
            report = dr.build_dry_run_report(dr.snapshot_folder(instdir), [m8], m10, production_mode=False)
            self.assertEqual("refuse", report.decision)
            self.assertIn("hash_mismatch", report.reason_codes)
            self.assertEqual(("System.Windows.Forms.dll",), report.changed_or_tampered)
            self.assertEqual((), report.known_owned_stale)
            self.assertEqual((), report.removable_empty_dirs)


class MixedInterruptedRefusalMatrixTests(unittest.TestCase):
    def test_no_journal_mixed_payload_refuses(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            m8, m10, _, _ = build_synthetic_pair(root)
            snap = dr.DiskSnapshot(
                files={
                    "EITS.exe": m10["files"]["EITS.exe"]["sha256"],
                    "clrgcexp.dll": m10["files"]["clrgcexp.dll"]["sha256"],
                    "mscordaccore_amd64_amd64_8.0.11.dll": m8["files"]["mscordaccore_amd64_amd64_8.0.11.dll"]["sha256"],
                }
            )
            report = dr.build_dry_run_report(snap, [m8], m10, production_mode=False)
            self.assertEqual("refuse", report.decision)
            self.assertIn("interrupted_upgrade_unverified", report.reason_codes)
            self.assertTrue(any("docs/upgrade-recovery.md" in d for d in report.diagnostics))

    def test_incomplete_malformed_and_valid_journals_all_refuse_in_1_0(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            m8, m10, _, _ = build_synthetic_pair(root)
            base_files = {p: meta["sha256"] for p, meta in m8["files"].items()}
            journals = [
                "{truncated-json",
                json.dumps({"source_baseline_id": m8["release_id"]}),
                json.dumps({"source_baseline_id": m8["release_id"], "target_id": m10["release_id"], "phase": "cleaning"}),
                json.dumps({"source_baseline_id": "unknown-0.0.1", "target_id": m10["release_id"], "phase": "applying"}),
            ]
            for raw_journal in journals:
                with self.subTest(raw_journal=raw_journal):
                    snap = dr.DiskSnapshot(files=base_files, journal_raw=raw_journal)
                    report = dr.build_dry_run_report(snap, [m8], m10, production_mode=False)
                    self.assertEqual("refuse", report.decision)
                    self.assertIn("interrupted_upgrade_refused", report.reason_codes)
                    self.assertEqual((), report.known_owned_stale)
                    self.assertEqual((), report.removable_empty_dirs)
                    self.assertTrue(any("docs/upgrade-recovery.md" in d for d in report.diagnostics))


class RunningAppAndLockedFileTests(unittest.TestCase):
    def _run_locked(self, locked_path: str):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            m8, m10, uninst8, _ = build_synthetic_pair(root)
            instdir = root / "instdir"
            write_tree(
                instdir,
                {
                    "EITS.exe": b"net8-exe",
                    "EITS.dll": b"net8-dll",
                    "System.Windows.Forms.dll": b"net8-winforms",
                    "mscordaccore_amd64_amd64_8.0.11.dll": b"net8-dac",
                    "de/System.Windows.Forms.resources.dll": b"net8-de-res",
                    "fr/System.Windows.Forms.resources.dll": b"net8-fr-res",
                    "Uninstall.exe": uninst8.read_bytes(),
                },
            )
            before = tree_state(instdir)
            snap = dr.snapshot_folder(instdir, locked_paths=[locked_path])
            report = dr.build_dry_run_report(snap, [m8], m10, production_mode=False)
            self.assertEqual("refuse", report.decision)
            self.assertIn("locked_file", report.reason_codes)
            self.assertEqual((), report.known_owned_stale)
            self.assertEqual((), report.removable_empty_dirs)
            self.assertEqual(before, tree_state(instdir))

    def test_locked_eits_exe_refuses(self):
        self._run_locked("EITS.exe")

    def test_locked_eits_dll_refuses(self):
        self._run_locked("EITS.dll")

    def test_locked_stale_dll_refuses(self):
        self._run_locked("System.Windows.Forms.dll")

    def test_locked_uninstaller_refuses(self):
        self._run_locked("Uninstall.exe")

    def test_locked_directory_handle_refuses(self):
        self._run_locked("de")


if __name__ == "__main__":
    unittest.main()
