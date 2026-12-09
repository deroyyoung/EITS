#!/usr/bin/env python3
"""Read-only release version and source-commit check for EITS.

Finds the one product version (Directory.Build.props VersionPrefix/VersionSuffix, or the
app csproj <Version> in the pre-audit layout) and checks every place that repeats it:
project files, the title label, the NSIS script, packaging script, Windows workflow and
docs. Optionally checks a release tag, the exact source commit, the built assembly's
InformationalVersion and a release metadata JSON file.

It never writes, publishes, builds or changes anything. Git is only read
(`rev-parse`, `status`) and only with --check-git.
Exit codes: 0 all checks pass, 1 at least one check failed, 2 usage or unreadable input.
See docs/developer/release-version-audit.md.
"""
from __future__ import annotations

import argparse
import json
import re
import subprocess
import sys
from pathlib import Path

SEMVER = re.compile(
    r"^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)"
    r"(?:-((?:0|[1-9]\d*|\d*[A-Za-z-][0-9A-Za-z-]*)(?:\.(?:0|[1-9]\d*|\d*[A-Za-z-][0-9A-Za-z-]*))*))?$")
COMMIT = re.compile(r"^[0-9a-f]{40}$")
SETUP = re.compile(r"EITS-Setup-([^\s'\"/\\]+?)-x64\.exe")
# Variables a script may use instead of a literal version; they are filled from the one source.
VARIABLE = re.compile(r"^\$\{?[A-Za-z_][A-Za-z0-9_]*\}?$|^\$\(\w+\)$")

PROPS = "Directory.Build.props"
APP = "src/Eits.Desktop/Eits.Desktop.csproj"
CORE = "src/Eits.Core/Eits.Core.csproj"
TITLE = "src/Eits.Desktop/MainWindow.xaml.cs"
NSIS = "installer/EITS.nsi"
PACKAGE = "scripts/package.sh"
WORKFLOW = ".github/workflows/windows-smoke.yml"
README = "README.md"
INSTALL = "docs/install.md"
BUILDING = "docs/developer/building.md"


class Report:
    def __init__(self) -> None:
        self.results: list[tuple[bool, str]] = []

    def check(self, ok: bool, message: str) -> bool:
        self.results.append((ok, message))
        return ok

    @property
    def failed(self) -> list[str]:
        return [m for ok, m in self.results if not ok]


def read(repo: Path, relative: str) -> str | None:
    path = repo / relative
    return path.read_text(encoding="utf-8") if path.is_file() else None


def prop(text: str | None, name: str) -> str | None:
    if text is None:
        return None
    found = re.findall(rf"<{name}>\s*([^<]*?)\s*</{name}>", text)
    return found[-1] if found else None


def file_version_ok(value: str, core: str) -> bool:
    parts = value.split(".")
    return (len(parts) == 4 and all(p.isdigit() and int(p) <= 65535 and str(int(p)) == p for p in parts)
            and ".".join(parts[:3]) == core)


def product_version(repo: Path, report: Report) -> tuple[str | None, str | None]:
    """Returns (version, file version) from the one source, after checking projects agree with it."""
    props = read(repo, PROPS)
    app, core = read(repo, APP), read(repo, CORE)
    if not report.check(app is not None and core is not None, f"{APP} and {CORE} exist"):
        return None, None
    prefix = prop(props, "VersionPrefix")
    if prefix is not None:
        suffix = prop(props, "VersionSuffix") or ""
        version = prefix + (f"-{suffix}" if suffix else "")
        source = f"{PROPS} VersionPrefix/VersionSuffix"
        file_version = prop(props, "FileVersion") or f"{prefix}.0"
        for name, text in ((APP, app), (CORE, core)):
            for key in ("Version", "VersionPrefix", "VersionSuffix", "FileVersion"):
                own = prop(text, key)
                report.check(own is None, f"{name} does not override {key} (found {own!r})" if own is not None
                             else f"{name} inherits {key} from {PROPS}")
    else:
        version = prop(app, "Version")
        source = f"{APP} <Version>"
        if not report.check(version is not None, f"product version found in {source}"):
            return None, None
        core_version = prop(core, "Version") or "1.0.0"   # the .NET SDK default when nothing is set
        report.check(core_version == version,
                     f"{CORE} version {core_version} matches the product version {version}"
                     + ("" if prop(core, "Version") else " (Core sets no version; the SDK default is 1.0.0)"))
        file_version = prop(app, "FileVersion") or f"{version.split('-')[0]}.0"
    report.check(bool(SEMVER.match(version)), f"product version {version} from {source} is SemVer 2.0 without build metadata")
    core3 = version.split("-")[0]
    report.check(file_version_ok(file_version, core3),
                 f"numeric file version {file_version} has four parts (0-65535) starting with {core3}")
    assembly = prop(props, "AssemblyVersion") or prop(app, "AssemblyVersion")
    if assembly is not None:
        parts = assembly.split(".")
        report.check(len(parts) == 4 and all(p.isdigit() for p in parts), f"AssemblyVersion {assembly} is four numeric parts")
    return version, file_version


def consumers(repo: Path, version: str, file_version: str, report: Report) -> None:
    def same(value: str, expected: str) -> bool:
        return value == expected or bool(VARIABLE.match(value))

    title = read(repo, TITLE)
    if report.check(title is not None, f"{TITLE} exists"):
        literals = re.findall(r'ProjectLabel\.Text=.*?\bv(\d+\.\d+\.\d+[0-9A-Za-z.\-]*)', title)
        for value in literals:
            report.check(value == version, f"title label shows v{value}, expected v{version}")
        if not literals:
            report.check(True, "title label has no hard-coded version")

    nsis = read(repo, NSIS)
    if report.check(nsis is not None, f"{NSIS} exists"):
        for key, expected, pattern in (
            ("VIProductVersion", file_version, r'^\s*VIProductVersion\s+"([^"]*)"'),
            ("ProductVersion", version, r'^\s*VIAddVersionKey\s+"ProductVersion"\s+"([^"]*)"'),
            ("FileVersion", file_version, r'^\s*VIAddVersionKey\s+"FileVersion"\s+"([^"]*)"'),
            ("DisplayVersion", version, r'"DisplayVersion"\s+"([^"]*)"'),
        ):
            values = re.findall(pattern, nsis, re.MULTILINE)
            if report.check(len(values) == 1, f"{NSIS} sets {key} once"):
                report.check(same(values[0], expected), f"{NSIS} {key} {values[0]} matches {expected}")

    for name in (PACKAGE, WORKFLOW, INSTALL, BUILDING):
        text = read(repo, name)
        if not report.check(text is not None, f"{name} exists"):
            continue
        names = SETUP.findall(text)
        report.check(len(names) > 0, f"{name} names the installer")
        for value in names:
            # Docs may write the documented placeholder <version>; scripts and the workflow must use a real variable.
            placeholder = name in (INSTALL, BUILDING) and value == "<version>"
            report.check(placeholder or same(value, version), f"{name} installer name EITS-Setup-{value}-x64.exe matches {version}")
        for value in re.findall(r"EITS-([^\s/]+?)-source\.bundle", text):
            report.check(same(value, version), f"{name} source bundle EITS-{value}-source.bundle matches {version}")

    readme = read(repo, README)
    if report.check(readme is not None, f"{README} exists"):
        heading = re.match(r"#\s*Enterprise IT Simulator \(EITS\)\s*(\S+)?", readme)
        value = heading.group(1) if heading else None
        if value is not None:
            report.check(value == version, f"{README} heading version {value} matches {version}")


def release(repo: Path, version: str, file_version: str, args: argparse.Namespace, report: Report) -> None:
    if args.tag is not None:
        report.check(args.tag == f"v{version}", f"tag {args.tag} equals v{version}")
    commit = args.commit
    if commit is not None:
        report.check(bool(COMMIT.match(commit)), f"commit {commit} is a full 40-character lowercase SHA-1")
    if args.check_git:
        if not report.check(commit is not None, "--check-git has a --commit to compare"):
            return
        head = git(repo, "rev-parse", "HEAD")
        report.check(head == commit, f"checked-out commit {head} is {commit}")
        dirty = git(repo, "status", "--porcelain", "--untracked-files=no")
        report.check(dirty == "", "tracked files have no local changes" if dirty == "" else f"tracked files have local changes:\n{dirty}")
    if args.informational_version is not None:
        expected = f"{version}+{commit}" if commit else None
        report.check(expected is not None and args.informational_version == expected,
                     f"InformationalVersion {args.informational_version} equals {expected or '<version>+<commit> (needs --commit)'}")
    if args.metadata is not None:
        try:
            data = json.loads(Path(args.metadata).read_text(encoding="utf-8"))
        except (OSError, ValueError) as error:
            report.check(False, f"release metadata {args.metadata} is readable JSON ({error})")
            return
        if not report.check(isinstance(data, dict) and set(data) <= {"version", "commit", "fileVersion"} and {"version", "commit"} <= set(data),
                            "release metadata has version and commit (and optionally fileVersion), nothing else"):
            return
        report.check(data["version"] == version, f"release metadata version {data['version']} equals {version}")
        report.check(isinstance(data["commit"], str) and bool(COMMIT.match(data["commit"])), "release metadata commit is a full SHA-1")
        if commit is not None:
            report.check(data["commit"] == commit, f"release metadata commit {data['commit']} equals {commit}")
        if "fileVersion" in data:
            value = data["fileVersion"]
            report.check(isinstance(value, str) and value == file_version,
                         f"release metadata fileVersion {value!r} equals the numeric file version {file_version}")


def git(repo: Path, *arguments: str) -> str:
    done = subprocess.run(["git", "-C", str(repo), *arguments], capture_output=True, text=True, check=False)
    return done.stdout.strip() if done.returncode == 0 else f"<git {' '.join(arguments)} failed: {done.stderr.strip()}>"


def run(argv: list[str]) -> tuple[int, Report]:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--repo", default=str(Path(__file__).resolve().parent.parent), help="repository root (default: this checkout)")
    parser.add_argument("--tag", help="release tag to compare, e.g. v1.0.0-beta.1")
    parser.add_argument("--commit", help="exact 40-character source commit of the release")
    parser.add_argument("--check-git", action="store_true", help="also require --repo's HEAD to be --commit with no tracked changes")
    parser.add_argument("--informational-version", help="the built EITS.dll AssemblyInformationalVersion, e.g. 0.1.0+<commit>")
    parser.add_argument("--metadata", help="release metadata JSON with version and commit")
    parser.add_argument("--json", action="store_true", help="print results as JSON")
    args = parser.parse_args(argv)
    repo = Path(args.repo)
    report = Report()
    if not repo.is_dir():
        print(f"Repository not found: {repo}", file=sys.stderr)
        return 2, report
    version, file_version = product_version(repo, report)
    if version is not None and file_version is not None:
        consumers(repo, version, file_version, report)
        release(repo, version, file_version, args, report)
    if args.json:
        print(json.dumps({"version": version, "fileVersion": file_version, "passed": not report.failed,
                          "results": [{"ok": ok, "check": m} for ok, m in report.results]}, indent=2))
    else:
        for ok, message in report.results:
            print(("PASS  " if ok else "FAIL  ") + message)
        print(f"{len(report.results) - len(report.failed)}/{len(report.results)} checks passed for version {version}.")
    return (1 if report.failed else 0), report


if __name__ == "__main__":
    sys.exit(run(sys.argv[1:])[0])
