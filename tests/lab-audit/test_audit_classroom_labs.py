"""Tests for scripts/audit-classroom-labs.py against tiny fixture repositories.

Run from the repository root:  python3 -I -m unittest discover -s tests/lab-audit -v
"""
import contextlib
import hashlib
import importlib.util
import io
import json
import shutil
import sys
import tempfile
import unittest
from pathlib import Path

HERE = Path(__file__).resolve().parent
SCRIPT = HERE.parent.parent / "scripts" / "audit-classroom-labs.py"
FIXTURES = HERE / "fixtures"

spec = importlib.util.spec_from_file_location("audit_classroom_labs", SCRIPT)
audit = importlib.util.module_from_spec(spec)
sys.modules[spec.name] = audit  # dataclasses look the module up by name
spec.loader.exec_module(audit)


def run(*args):
    out = io.StringIO()
    with contextlib.redirect_stdout(out), contextlib.redirect_stderr(io.StringIO()):
        code = audit.main([*map(str, args)])
    return code, out.getvalue()


def findings(repo, *extra):
    code, out = run("--repo", repo, "--json", *extra)
    return code, {(f["check"], f["path"], f["message"]) for f in json.loads(out)}


def snapshot(root):
    return {p.relative_to(root).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest()
            for p in sorted(root.rglob("*")) if p.is_file()}


class CleanFixture(unittest.TestCase):
    def test_clean_repo_has_no_findings(self):
        code, found = findings(FIXTURES / "clean", "--author-only", "base.eits.json")
        self.assertEqual((code, found), (0, set()))

    def test_code_blocks_inline_code_and_external_links_are_ignored(self):
        # alpha-lab.md links missing.md only inside a fence and inline code, plus an https link.
        code, _ = findings(FIXTURES / "clean", "--author-only", "base.eits.json")
        self.assertEqual(code, 0)

    def test_author_file_without_flag_needs_a_handout_and_key(self):
        code, found = findings(FIXTURES / "clean")
        self.assertEqual(code, 1)
        self.assertEqual({f[2] for f in found if f[1] == "docs/labs/base.eits.json"}, {
            "no learner handout in docs/labs or docs/tutorials links this lab file",
            "no instructor answer key (docs/instructor/*-answer-key.md or *-rubric.md) links this lab file or its handout"})

    def test_author_only_name_must_exist(self):
        code, found = findings(FIXTURES / "clean", "--author-only", "base.eits.json", "--author-only", "gone.eits.json")
        self.assertEqual(code, 1)
        self.assertIn(("companion", "docs/labs/gone.eits.json", "--author-only names a lab file that does not exist"), found)


class BrokenFixture(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.code, cls.found = findings(FIXTURES / "broken")

    def test_exit_status_is_one(self):
        self.assertEqual(self.code, 1)

    def test_every_expected_finding_and_nothing_else(self):
        expected = {
            ("broken-link", "README.md", "../../../../outside.md points outside the repository"),
            ("broken-link", "README.md", "docs/nope.md: file not found"),
            ("broken-link", "docs/README.md", "labs/README.md#no-such-heading: no heading for #no-such-heading"),
            ("companion", "docs/labs/beta.eits.json", "no instructor answer key (docs/instructor/*-answer-key.md or *-rubric.md) links this lab file or its handout"),
            ("companion", "docs/labs/beta.eits.json", "no learner handout in docs/labs or docs/tutorials links this lab file"),
            ("companion", "docs/labs/gamma.eits.json", "no instructor answer key (docs/instructor/*-answer-key.md or *-rubric.md) links this lab file or its handout"),
            ("companion", "docs/labs/gamma.eits.json", "not listed in docs/labs/README.md"),
            ("duplicate-id", "docs/labs/beta.eits.json", "lab name 'ALPHA  lab' is also used by docs/labs/alpha.eits.json"),
            ("duplicate-id", "docs/labs/gamma.eits.json", "exercise title 'alpha: FIX the link' is also used by docs/labs/alpha.eits.json"),
            ("separation", "docs/labs/alpha-lab.md", "learner handout links instructor material: ../instructor/alpha-answer-key.md"),
            # Reference-style and HTML links get the same checks as inline links.
            ("broken-link", "README.md", "docs/gone.md: file not found"),
            ("broken-link", "README.md", "docs/also-gone.md: file not found"),
            ("broken-link", "README.md", "[nowhere]: reference has no definition on this page"),
            ("separation", "docs/labs/gamma-lab.md", "learner handout links instructor material: ../instructor/alpha-answer-key.md"),
        }
        unreadable = {f for f in self.found if f[0] == "unreadable"}
        self.assertEqual(self.found - unreadable, expected)
        self.assertEqual({f[1] for f in unreadable}, {"docs/labs/broken.eits.json"})

    def test_text_output_lists_line_numbers(self):
        _, out = run("--repo", FIXTURES / "broken")
        self.assertIn("separation: docs/labs/alpha-lab.md:3: learner handout links instructor material", out)
        self.assertTrue(out.rstrip().endswith("15 finding(s)"))


class AnswerKeyIdentity(unittest.TestCase):
    """Only docs/instructor/*-answer-key.md or *-rubric.md counts as a lab's key."""

    def audit_copy(self, change):
        with tempfile.TemporaryDirectory() as tmp:
            repo = Path(tmp) / "repo"
            shutil.copytree(FIXTURES / "clean", repo)
            change(repo / "docs" / "instructor")
            return findings(repo, "--author-only", "base.eits.json")

    def test_catalog_does_not_replace_a_missing_answer_key(self):
        def remove_key(instructor):
            (instructor / "alpha-answer-key.md").unlink()
            # The catalog still links the handout; it must not stand in for the key.
            catalog = instructor / "lab-catalog.md"
            catalog.write_text(catalog.read_text(encoding="utf-8").replace("[key](alpha-answer-key.md)", "pending"), encoding="utf-8")
            readme = instructor.parent / "README.md"
            readme.write_text(readme.read_text(encoding="utf-8").replace("- [Instructor key](instructor/alpha-answer-key.md#marking)\n", ""), encoding="utf-8")
        code, found = self.audit_copy(remove_key)
        self.assertEqual(code, 1)
        self.assertEqual(found, {("companion", "docs/labs/alpha.eits.json", "no instructor answer key (docs/instructor/*-answer-key.md or *-rubric.md) links this lab file or its handout")})

    def test_any_instructor_page_name_is_not_enough(self):
        code, found = self.audit_copy(lambda d: (d / "alpha-answer-key.md").rename(d / "alpha-notes.md"))
        self.assertIn(("companion", "docs/labs/alpha.eits.json", "no instructor answer key (docs/instructor/*-answer-key.md or *-rubric.md) links this lab file or its handout"), found)

    def test_rubric_name_counts_as_a_key(self):
        def to_rubric(instructor):
            (instructor / "alpha-answer-key.md").rename(instructor / "alpha-rubric.md")
            for page in (instructor / "lab-catalog.md", instructor.parent / "README.md"):
                page.write_text(page.read_text(encoding="utf-8").replace("alpha-answer-key.md", "alpha-rubric.md"), encoding="utf-8")
        self.assertEqual(self.audit_copy(to_rubric), (0, set()))


class ReferenceLinks(unittest.TestCase):
    def page(self, text):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        path = Path(tmp.name) / "page.md"
        path.write_text(text, encoding="utf-8")
        return path

    def test_definitions_and_html_are_links(self):
        path = self.page('[a]: one.md\n  [B c]: <two words.md> "title"\n<a href="three.md">x</a> <img src="four.png">\n'
                         '```\n[x]: fenced.md\n```\n')
        self.assertEqual([t for _, t in audit.links(path)], ["one.md", "two words.md", "three.md", "four.png"])

    def test_undefined_references(self):
        path = self.page("[x][a] [y][Missing] [b c][] [shortcut] [inline](z.md) `[q][r]`\n\n[a]: 1.md\n[B  C]: 2.md\n")
        self.assertEqual(audit.undefined_references(path), [(1, "Missing")])


class Slugs(unittest.TestCase):
    def test_github_style_anchors(self):
        cases = {
            "D. DHCP relay across VLANs (15 minutes)": "d-dhcp-relay-across-vlans-15-minutes",
            "Starter lab: skip the build": "starter-lab-skip-the-build",
            "Routers → OSPF": "routers--ospf",
            "What `Grade` checks, and what it **cannot**": "what-grade-checks-and-what-it-cannot",
            "See [the key](key.md) first": "see-the-key-first",
        }
        for heading, anchor in cases.items():
            self.assertEqual(audit.slug(heading), anchor, heading)


class ReadOnly(unittest.TestCase):
    def test_audit_changes_no_file(self):
        with tempfile.TemporaryDirectory() as tmp:
            repo = Path(tmp) / "repo"
            shutil.copytree(FIXTURES / "broken", repo)
            before = snapshot(repo)
            findings(repo)
            run("--repo", repo)
            self.assertEqual(snapshot(repo), before)

    def test_missing_docs_folder_is_a_usage_error(self):
        with tempfile.TemporaryDirectory() as tmp:
            self.assertEqual(run("--repo", tmp)[0], 2)


if __name__ == "__main__":
    unittest.main()
