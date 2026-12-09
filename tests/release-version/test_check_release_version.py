"""Pass/fail fixtures for scripts/check-release-version.py. Run: python3 -m unittest discover -s tests/release-version"""
import contextlib
import hashlib
import importlib.util
import io
import shutil
import subprocess
import tempfile
import unittest
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
FIXTURES = HERE / "fixtures"
PASS = FIXTURES / "pass-single-source"
MAIN = FIXTURES / "fail-main-layout"
METADATA = FIXTURES / "metadata"
COMMIT = "0123456789abcdef0123456789abcdef01234567"
spec = importlib.util.spec_from_file_location("check_release_version", ROOT / "scripts" / "check-release-version.py")
checker = importlib.util.module_from_spec(spec)
spec.loader.exec_module(checker)


def run(*argv):
    with contextlib.redirect_stdout(io.StringIO()):
        return checker.run(list(argv))


def tree_hash(path):
    digest = hashlib.sha256()
    for file in sorted(p for p in path.rglob("*") if p.is_file()):
        digest.update(str(file.relative_to(path)).encode())
        digest.update(file.read_bytes())
    return digest.hexdigest()


class ReleaseVersionCheck(unittest.TestCase):
    def mutated(self, relative, old, new):
        """A copy of the pass fixture with one text replacement; the original fixture is never touched."""
        temp = Path(tempfile.mkdtemp())
        self.addCleanup(shutil.rmtree, temp)
        repo = temp / "repo"
        shutil.copytree(PASS, repo)
        path = repo / relative
        text = path.read_text(encoding="utf-8")
        self.assertIn(old, text, f"fixture {relative} lacks {old!r}")
        path.write_text(text.replace(old, new), encoding="utf-8")
        return repo

    def assert_fails(self, repo, expected, *extra):
        code, report = run("--repo", str(repo), *extra)
        self.assertEqual(code, 1, "expected a failure")
        self.assertTrue(any(expected in f for f in report.failed), f"no failure mentions {expected!r}: {report.failed}")
        return report

    def test_pass_fixture_with_full_release_metadata(self):
        before = tree_hash(PASS)
        code, report = run("--repo", str(PASS), "--tag", "v1.0.0-beta.1", "--commit", COMMIT,
                           "--metadata", str(PASS / "release.json"), "--informational-version", f"1.0.0-beta.1+{COMMIT}")
        self.assertEqual((code, report.failed), (0, []))
        self.assertEqual(tree_hash(PASS), before, "the checker must be read-only")

    def test_main_layout_fails_only_on_core_default_version(self):
        code, report = run("--repo", str(MAIN))
        self.assertEqual(code, 1)
        self.assertEqual(len(report.failed), 1, report.failed)
        self.assertIn("Core sets no version; the SDK default is 1.0.0", report.failed[0])

    def test_main_layout_passes_once_core_matches(self):
        temp = Path(tempfile.mkdtemp()); self.addCleanup(shutil.rmtree, temp)
        repo = temp / "repo"; shutil.copytree(MAIN, repo)
        core = repo / "src/Eits.Core/Eits.Core.csproj"
        core.write_text(core.read_text().replace("</TargetFramework>", "</TargetFramework><Version>0.1.0</Version>"))
        self.assertEqual(run("--repo", str(repo))[0], 0)

    # One wrong copy anywhere is caught and named.
    def test_title_literal_mismatch(self):
        repo = self.mutated("src/Eits.Desktop/MainWindow.xaml.cs", "v{AppVersion.Product}", "v1.0.0-beta.0")
        self.assert_fails(repo, "title label shows v1.0.0-beta.0, expected v1.0.0-beta.1")

    def test_nsis_display_version_mismatch(self):
        self.assert_fails(self.mutated("installer/EITS.nsi", '"DisplayVersion" "${VERSION}"', '"DisplayVersion" "1.0.0"'),
                          "DisplayVersion 1.0.0 matches 1.0.0-beta.1")

    def test_nsis_file_version_not_numeric_mapping(self):
        self.assert_fails(self.mutated("installer/EITS.nsi", 'VIProductVersion "${FILE_VERSION}"', 'VIProductVersion "1.0.0.0-beta"'),
                          "VIProductVersion 1.0.0.0-beta matches 1.0.0.1")

    def test_nsis_duplicate_key(self):
        self.assert_fails(self.mutated("installer/EITS.nsi", 'VIAddVersionKey "ProductVersion" "${VERSION}"',
                                       'VIAddVersionKey "ProductVersion" "${VERSION}"\nVIAddVersionKey "ProductVersion" "1.0.0"'),
                          "sets ProductVersion once")

    def test_workflow_installer_name_mismatch(self):
        self.assert_fails(self.mutated(".github/workflows/windows-smoke.yml", "EITS-Setup-$version-x64.exe", "EITS-Setup-0.1.0-x64.exe"),
                          "windows-smoke.yml installer name EITS-Setup-0.1.0-x64.exe")

    def test_package_script_mismatch(self):
        self.assert_fails(self.mutated("scripts/package.sh", "EITS-Setup-${version}-x64.exe", "EITS-Setup-1.0.0-x64.exe"),
                          "package.sh installer name EITS-Setup-1.0.0-x64.exe")

    def test_docs_mismatch(self):
        self.assert_fails(self.mutated("docs/install.md", "1.0.0-beta.1", "1.0.0-beta.2"), "install.md installer name")
        self.assert_fails(self.mutated("docs/developer/building.md", "EITS-1.0.0-beta.1-source.bundle", "EITS-1.0.0-source.bundle"), "source bundle")
        self.assert_fails(self.mutated("README.md", "1.0.0-beta.1", "1.0.0"), "README.md heading version 1.0.0")

    def test_docs_may_use_the_version_placeholder(self):
        repo = self.mutated("docs/install.md", "EITS-Setup-1.0.0-beta.1-x64.exe", "EITS-Setup-<version>-x64.exe")
        code, report = run("--repo", str(repo))
        self.assertEqual(code, 0, report.failed)

    def test_scripts_may_not_use_the_docs_placeholder(self):
        self.assert_fails(self.mutated("scripts/package.sh", "EITS-Setup-${version}-x64.exe", "EITS-Setup-<version>-x64.exe"),
                          "package.sh installer name EITS-Setup-<version>-x64.exe")

    def test_project_override_of_the_single_source(self):
        self.assert_fails(self.mutated("src/Eits.Core/Eits.Core.csproj", "</TargetFramework>", "</TargetFramework><Version>1.0.0</Version>"),
                          "Eits.Core.csproj does not override Version")

    def test_invalid_versions(self):
        self.assert_fails(self.mutated("Directory.Build.props", "<VersionSuffix>beta.1", "<VersionSuffix>beta.01"), "is SemVer 2.0")
        self.assert_fails(self.mutated("Directory.Build.props", "<FileVersion>1.0.0.1", "<FileVersion>1.0.1.1"), "starting with 1.0.0")
        self.assert_fails(self.mutated("Directory.Build.props", "<FileVersion>1.0.0.1", "<FileVersion>1.0.0.70000"), "four parts (0-65535)")

    def test_missing_consumer_file(self):
        temp = Path(tempfile.mkdtemp()); self.addCleanup(shutil.rmtree, temp)
        repo = temp / "repo"; shutil.copytree(PASS, repo); (repo / "installer/EITS.nsi").unlink()
        self.assert_fails(repo, "installer/EITS.nsi exists")

    # Release metadata: tag, commit, InformationalVersion and metadata file.
    def test_tag_mismatch(self):
        self.assert_fails(PASS, "tag v1.0.0 equals v1.0.0-beta.1", "--tag", "v1.0.0")

    def test_short_or_uppercase_commit(self):
        self.assert_fails(PASS, "full 40-character", "--commit", COMMIT[:7])
        self.assert_fails(PASS, "full 40-character", "--commit", COMMIT.upper())

    def test_informational_version_from_another_commit(self):
        self.assert_fails(PASS, "InformationalVersion", "--commit", COMMIT, "--informational-version", "1.0.0-beta.1+" + "f" * 40)
        self.assert_fails(PASS, "needs --commit", "--informational-version", f"1.0.0-beta.1+{COMMIT}")

    def test_metadata_mismatches(self):
        temp = Path(tempfile.mkdtemp()); self.addCleanup(shutil.rmtree, temp)
        cases = {
            '{"version":"1.0.0","commit":"%s"}' % COMMIT: "release metadata version 1.0.0",
            '{"version":"1.0.0-beta.1","commit":"%s"}' % ("e" * 40): "release metadata commit",
            '{"version":"1.0.0-beta.1"}': "has version and commit",
            '{"version":"1.0.0-beta.1","commit":"%s","url":"x"}' % COMMIT: "nothing else",
            'not json': "readable JSON",
        }
        for i, (text, expected) in enumerate(cases.items()):
            path = temp / f"m{i}.json"; path.write_text(text)
            with self.subTest(expected=expected):
                self.assert_fails(PASS, expected, "--commit", COMMIT, "--metadata", str(path))

    def test_metadata_file_version_is_checked(self):
        # Correct product version and commit, but a wrong optional fileVersion: must fail, not pass silently.
        report = self.assert_fails(PASS, "release metadata fileVersion '99.99.99.99' equals the numeric file version 1.0.0.1",
                                   "--commit", COMMIT, "--metadata", str(METADATA / "file-version-mismatch.json"))
        self.assertEqual(len(report.failed), 1, report.failed)
        temp = Path(tempfile.mkdtemp()); self.addCleanup(shutil.rmtree, temp)
        for i, value in enumerate(['"1.0.0"', '"1.0.0.1.0"', '1000001', '"1.0.0.01"', 'null', '"1.0.0.2"']):
            path = temp / f"f{i}.json"
            path.write_text('{"version":"1.0.0-beta.1","commit":"%s","fileVersion":%s}' % (COMMIT, value))
            with self.subTest(fileVersion=value):
                self.assert_fails(PASS, "release metadata fileVersion", "--commit", COMMIT, "--metadata", str(path))

    def test_metadata_file_version_match_passes(self):
        code, report = run("--repo", str(PASS), "--commit", COMMIT, "--metadata", str(METADATA / "file-version-match.json"))
        self.assertEqual((code, report.failed), (0, []))
        self.assertTrue(any("fileVersion '1.0.0.1' equals" in m for ok, m in report.results if ok))

    def test_check_git_exact_commit_and_clean_tree(self):
        if shutil.which("git") is None:
            self.skipTest("git not installed")
        temp = Path(tempfile.mkdtemp()); self.addCleanup(shutil.rmtree, temp)
        repo = temp / "repo"; shutil.copytree(PASS, repo)
        git = lambda *a: subprocess.run(["git", "-C", str(repo), *a], check=True, capture_output=True, text=True).stdout.strip()
        git("init", "-q"); git("add", "-A")
        git("-c", "user.name=fixture", "-c", "user.email=fixture@example.invalid", "commit", "-q", "-m", "fixture")
        head = git("rev-parse", "HEAD")
        self.assertEqual(run("--repo", str(repo), "--commit", head, "--check-git")[0], 0)
        self.assert_fails(repo, "checked-out commit", "--commit", "a" * 40, "--check-git")
        (repo / "README.md").write_text("# Enterprise IT Simulator (EITS) 1.0.0-beta.1\nlocal edit\n")
        self.assert_fails(repo, "tracked files have local changes", "--commit", head, "--check-git")
        self.assert_fails(repo, "--check-git has a --commit", "--check-git")


if __name__ == "__main__":
    unittest.main()
