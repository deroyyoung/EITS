import importlib.util
import io
import json
import os
import subprocess
import sys
import tempfile
import unittest
from contextlib import redirect_stderr, redirect_stdout
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[1]
FIXTURES = HERE / "fixtures"
SCRIPT = REPO / "scripts" / "compare-publish-manifests.py"
MAKER = REPO / "scripts" / "make-uninstall-manifest.py"

spec = importlib.util.spec_from_file_location("compare_publish_manifests", SCRIPT)
cpm = importlib.util.module_from_spec(spec)
sys.modules[spec.name] = cpm
spec.loader.exec_module(cpm)


def run(*args):
    out, err = io.StringIO(), io.StringIO()
    with redirect_stdout(out), redirect_stderr(err):
        code = cpm.main([str(a) for a in args])
    return code, out.getvalue(), err.getvalue()


def make_tree(root: Path, files):
    for rel in files:
        target = root / rel
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(b"x")


def snapshot(root: Path):
    return sorted((p.relative_to(root).as_posix(), p.stat().st_mtime_ns, p.read_bytes())
                  for p in root.rglob("*") if p.is_file())


class Normalize(unittest.TestCase):
    def test_equivalent_spellings(self):
        for raw in ["de\\x.dll", "de/x.dll", ".\\de\\x.dll", "./de/x.dll", "de\\\\x.dll",
                    "de/./x.dll", '"de\\x.dll"', "$INSTDIR\\de\\x.dll", "$instdir/de/x.dll"]:
            with self.subTest(raw=raw):
                self.assertEqual("de/x.dll", cpm.normalize(raw))

    def test_names_are_kept_as_written(self):
        # No Unicode normalization: the precomposed and decomposed spellings stay distinct code points.
        self.assertEqual("caf\u00e9.dll", cpm.normalize("caf\u00e9.dll"))
        self.assertEqual("cafe\u0301.dll", cpm.normalize("cafe\u0301.dll"))

    def test_rejects_paths_outside_the_install_folder(self):
        for raw in ["..\\x.dll", "de/../../x.dll", "C:\\EITS\\x.dll", "c:x.dll", "/etc/x",
                    "\\\\server\\share\\x.dll", "\\x.dll", "", "   ", ".", ".\\", "de\\x.dll.",
                    "de \\x.dll",
                    # validated before anything is trimmed
                    "a.dll ", " a.dll", "a.dll\t", '"a.dll "', '  "de\\x.dll"  ',
                    # a drive, stream or reserved character in any segment
                    "./C:/outside.dll", ".\\C:\\outside.dll", "de/C:x.dll", "a.dll:stream", "a<b.dll", "a|b.dll",
                    "a?.dll", "a*.dll", 'a"b.dll', "a\tb.dll", "a\x00.dll",
                    # an unpaired surrogate (an undecodable byte in a folder name)
                    "bad\udcff.dll",
                    # reserved device names, with or without an extension, in any segment and any case
                    "CON", "con.dll", "NUL.txt", "de/aux.dll", "Com1.dll", "LPT9", "lpt\u00b9.dll", "CONIN$", "PRN/x.dll", "nul .dll"]:
            with self.subTest(raw=raw):
                with self.assertRaises(cpm.ManifestError):
                    cpm.normalize(raw)

    def test_case_is_kept_for_display_and_folded_for_comparison(self):
        self.assertEqual("De/X.DLL", cpm.normalize("De\\X.DLL"))
        report = cpm.compare(["De/X.DLL"], ["de/x.dll"])
        self.assertEqual(0, report["stale_count"])
        self.assertEqual([["De/X.DLL", "de/x.dll"]], report["case_changed"])

    def test_case_sensitive_option(self):
        report = cpm.compare(["De/X.DLL"], ["de/x.dll"], case_sensitive=True)
        self.assertEqual({"De": ["X.DLL"]}, report["stale"])
        self.assertEqual({"de": ["x.dll"]}, report["added"])


class UnicodeIdentity(unittest.TestCase):
    """Distinct Unicode names are never collapsed; only ASCII case is folded."""

    def test_precomposed_and_decomposed_are_different_files(self):
        report = cpm.compare(["caf\u00e9.dll"], ["cafe\u0301.dll"])
        self.assertEqual((1, 1, 0), (report["stale_count"], report["added_count"], report["kept_count"]))
        self.assertEqual([["cafe\u0301.dll", "caf\u00e9.dll"]], report["ambiguous"])

    def test_no_expanding_case_folding(self):
        report = cpm.compare(["Stra\u00dfe.dll"], ["Strasse.dll"])
        self.assertEqual({".": ["Stra\u00dfe.dll"]}, report["stale"])
        self.assertEqual([], report["ambiguous"])

    def test_non_ascii_case_is_kept_apart_and_flagged(self):
        report = cpm.compare(["\u00c4rger.dll", "de/X.dll"], ["\u00e4rger.dll", "de/x.dll"])
        self.assertEqual({".": ["\u00c4rger.dll"]}, report["stale"])
        self.assertEqual([["\u00c4rger.dll", "\u00e4rger.dll"]], report["ambiguous"])
        self.assertEqual([["de/X.dll", "de/x.dll"]], report["case_changed"])

    def test_device_like_names_that_are_allowed(self):
        for raw in ["console.dll", "CON1.dll", "COM10.dll", "LPT.dll", "nullable.dll", "de/auxiliary.txt", "x.con"]:
            with self.subTest(raw=raw):
                self.assertEqual(raw, cpm.normalize(raw))

    def test_short_names_are_kept_apart_and_flagged(self):
        report = cpm.compare(["PROGRA~1/x.dll", "EITSSE~2.DLL", "keep.dll"], ["Program Files/x.dll", "keep.dll", "a~b.dll"])
        self.assertEqual({"PROGRA~1": ["x.dll"], ".": ["EITSSE~2.DLL"]}, report["stale"])
        self.assertEqual(["EITSSE~2.DLL", "PROGRA~1/x.dll"], report["short_names"])
        self.assertIn("Possible 8.3 short names", cpm.render(report, False))
        self.assertNotIn("Possible 8.3 short names", cpm.render(cpm.compare(["a.dll"], ["b.dll"]), False))

    def test_fail_on_stale_sees_unicode_differences(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            for old, new in [("caf\u00e9.dll", "cafe\u0301.dll"), ("Stra\u00dfe.dll", "Strasse.dll")]:
                with self.subTest(old=old):
                    (root / "old.txt").write_text(old + "\n", encoding="utf-8")
                    (root / "new.txt").write_text(new + "\n", encoding="utf-8")
                    code, out, _ = run(root / "old.txt", root / "new.txt", "--fail-on-stale")
                    self.assertEqual(1, code, out)
                    self.assertIn("stale: 1", out)
            (root / "new.txt").write_text("caf\u00c9.dll\n", encoding="utf-8")
            (root / "old.txt").write_text("caf\u00e9.dll\n", encoding="utf-8")
            code, out, _ = run(root / "old.txt", root / "new.txt", "--fail-on-stale")
            self.assertEqual(1, code)
            self.assertIn("Ambiguous names, kept as different files (check by hand on Windows):\n  caf\u00c9.dll | caf\u00e9.dll", out)


class InputErrors(unittest.TestCase):
    """Bad input exits 2 with a message, never 1 and never a traceback."""

    def check(self, data: bytes, message: str):
        with tempfile.TemporaryDirectory() as tmp:
            bad, good = Path(tmp) / "bad.txt", Path(tmp) / "good.txt"
            bad.write_bytes(data)
            good.write_text("a.dll\n", encoding="utf-8")
            for args in ([bad, good], [good, bad], [bad, good, "--fail-on-stale"]):
                code, out, err = run(*args)
                self.assertEqual((2, ""), (code, out), err)
                self.assertIn(message, err)
                self.assertNotIn("Traceback", err)

    def test_invalid_bytes(self):
        self.check(b"a.dll\n\x80bad.dll\n", "not valid UTF-8 or UTF-16 text")
        self.check(b"\xff\xfea\x00.\x00d", "not valid UTF-8 or UTF-16 text")   # UTF-16 with an odd byte count
        self.check(b"\xef\xbb\xbf\xc3(\n", "not valid UTF-8 or UTF-16 text")

    def test_whitespace_is_not_trimmed(self):
        self.check(b"a.dll \n", ":1: leading or trailing whitespace")
        self.check(b"b.dll\n  a.dll\n", ":2: leading or trailing whitespace")

    def test_drive_after_dot_segment(self):
        self.check(b"./C:/outside.dll\n", ":1: character not allowed in a Windows name")

    def test_malformed_delete_directives(self):
        for line in [b"Delete\t$INSTDIR\\x.dll", b'Delete\t"$INSTDIR\\x.dll', b'Delete /REBOOTOK "$INSTDIR\\x.dll"',
                     b'Delete "$INSTDIR\\x.dll" extra', b"Delete"]:
            with self.subTest(line=line):
                self.check(line + b"\n", ":1: malformed Delete line")
        self.check(b'delete\t"x.dll"\n', ":1: Delete line outside $INSTDIR")

    def test_tab_delimited_delete_is_read(self):
        path = Compare._list(self, 'Delete\t"$INSTDIR\\de\\x.dll"\n\tRMDir\t"$INSTDIR\\de"\n')
        self.assertEqual(["de/x.dll"], cpm.read_text_manifest(path))

    def test_folder_names_are_validated(self):
        with tempfile.TemporaryDirectory() as tmp:
            for name in ["a.dll ", b"bad\xff.dll"]:
                with self.subTest(name=name):
                    folder = Path(tmp) / ("f" + str(len(list(Path(tmp).iterdir()))))
                    folder.mkdir()
                    target = os.path.join(os.fsencode(folder), name) if isinstance(name, bytes) else folder / name
                    open(target, "wb").close()
                    code, out, err = run(folder, folder)
                    self.assertEqual((2, ""), (code, out), err)
                    self.assertNotIn("Traceback", err)


class Compare(unittest.TestCase):
    def test_fixture_manifests(self):
        report = cpm.compare(cpm.load(FIXTURES / "old-uninstall.nsh"),
                             cpm.load(FIXTURES / "new-paths.txt"))
        self.assertEqual(7, report["old_count"])
        self.assertEqual(6, report["new_count"])
        self.assertEqual({
            ".": ["mscordaccore_amd64_amd64_8.0.11.dll"],
            "de": ["System.Windows.Forms.resources.dll"],
            "fr": ["System.Windows.Forms.resources.dll"],
        }, report["stale"])
        self.assertEqual({".": ["mscordaccore_amd64_amd64_10.0.0.dll",
                                "System.Private.CoreLib.dll"]}, report["added"])
        self.assertEqual([["EITS.dll", "eits.DLL"],
                          ["Labs/Starter.eits.json", "labs/Starter.eits.json"]],
                         report["case_changed"])

    def test_root_group_first_then_directories_sorted(self):
        report = cpm.compare(["z/a", "B/c/d", "a/e", "root.dll"], [])
        self.assertEqual([".", "a", "B/c", "z"], list(report["stale"]))

    def test_duplicates_after_normalization_are_reported_not_counted(self):
        report = cpm.compare(cpm.read_text_manifest(self._list(".\\a.dll\n.\\A.DLL\na.dll\n")), [])
        self.assertEqual(1, report["stale_count"])
        self.assertEqual(["A.DLL", "a.dll"], report["duplicates"]["old"])

    def test_identical_inputs(self):
        files = ["EITS.exe", "de/x.dll"]
        report = cpm.compare(files, list(reversed(files)))
        self.assertEqual((0, 0, 2), (report["stale_count"], report["added_count"], report["kept_count"]))

    def _list(self, text, encoding="utf-8"):
        tmp = tempfile.NamedTemporaryFile("wb", suffix=".txt", delete=False)
        tmp.write(text.encode(encoding))
        tmp.close()
        self.addCleanup(Path(tmp.name).unlink)
        return Path(tmp.name)


class Inputs(unittest.TestCase):
    def test_folder_matches_generated_uninstall_manifest(self):
        with tempfile.TemporaryDirectory() as tmp:
            publish = Path(tmp) / "publish"
            make_tree(publish, ["EITS.exe", "de/x.resources.dll", "zh-Hans/y.resources.dll"])
            manifest = Path(tmp) / "uninstall.nsh"
            subprocess.run([sys.executable, "-I", str(MAKER), str(publish), str(manifest)], check=True)
            self.assertEqual(sorted(cpm.load(publish)), sorted(cpm.load(manifest)))

    def test_text_encodings_bom_and_comments(self):
        body = "# comment\r\n; nsis comment\r\n\r\n.\\a.dll\r\nRMDir \"$INSTDIR\\de\"\r\n"
        for encoding in ["utf-8", "utf-8-sig", "utf-16"]:
            with self.subTest(encoding=encoding):
                path = Compare._list(self, body, encoding)
                self.assertEqual(["a.dll"], cpm.read_text_manifest(path))

    def test_bad_line_reports_file_and_line(self):
        path = Compare._list(self, "a.dll\n..\\evil.dll\n")
        with self.assertRaisesRegex(cpm.ManifestError, r":2: '\.\.' not allowed"):
            cpm.read_text_manifest(path)

    def test_delete_outside_instdir_is_rejected(self):
        path = Compare._list(self, 'Delete "$PROFILE\\x.dll"\n')
        with self.assertRaisesRegex(cpm.ManifestError, "outside"):
            cpm.read_text_manifest(path)


class Cli(unittest.TestCase):
    def test_text_report_groups_by_directory(self):
        code, out, _ = run(FIXTURES / "old-uninstall.nsh", FIXTURES / "new-paths.txt")
        self.assertEqual(0, code)
        self.assertIn("stale: 3", out)
        self.assertIn("  (install root)  [1]\n    mscordaccore_amd64_amd64_8.0.11.dll", out)
        self.assertIn("  de/  [1]\n    System.Windows.Forms.resources.dll", out)
        self.assertNotIn("Added (in new", out)
        self.assertIn("EITS.dll -> eits.DLL", out)

    def test_added_json_and_exit_codes(self):
        code, out, _ = run(FIXTURES / "old-uninstall.nsh", FIXTURES / "new-paths.txt",
                           "--json", "--fail-on-stale")
        self.assertEqual(1, code)
        self.assertEqual(3, json.loads(out)["stale_count"])
        code, out, _ = run(FIXTURES / "new-paths.txt", FIXTURES / "new-paths.txt", "--fail-on-stale", "--added")
        self.assertEqual(0, code)
        self.assertIn("Added (in new, not in old):\n  (none)", out)

    def test_errors_exit_2(self):
        code, _, err = run(FIXTURES / "missing.txt", FIXTURES / "new-paths.txt")
        self.assertEqual(2, code)
        self.assertIn("not found", err)

    def test_read_only(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            make_tree(root / "old", ["EITS.exe", "de/x.dll", "fr/y.dll"])
            make_tree(root / "new", ["EITS.exe"])
            before = snapshot(root)
            code, out, _ = run(root / "old", root / "new", "--json")
            self.assertEqual(0, code)
            self.assertEqual({"de": ["x.dll"], "fr": ["y.dll"]}, json.loads(out)["stale"])
            self.assertEqual(before, snapshot(root))


if __name__ == "__main__":
    unittest.main()
