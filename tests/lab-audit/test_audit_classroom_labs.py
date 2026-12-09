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

    def key_text(self, body):
        def change(instructor):
            (instructor / "alpha-answer-key.md").write_text("# Alpha answer key\n\n" + body + "\n\n## Marking\n\nFull marks.\n", encoding="utf-8")
        return self.audit_copy(change)

    def test_unused_definitions_do_not_link_the_key(self):
        code, found = self.key_text("For the alpha lab.\n\n[lab]: ../labs/alpha.eits.json\n[handout]: ../labs/alpha-lab.md")
        self.assertEqual((code, found), (1, {("companion", "docs/labs/alpha.eits.json", "no instructor answer key (docs/instructor/*-answer-key.md or *-rubric.md) links this lab file or its handout")}))

    def test_used_references_link_the_key(self):
        for body in ("For [the alpha lab][lab].\n\n[lab]: ../labs/alpha.eits.json",       # full
                     "For [Handout][].\n\n[handout]: ../labs/alpha-lab.md",                # collapsed, label case differs
                     "For the [handout].\n\n[handout]: <../labs/alpha-lab.md> \"Alpha\"",  # shortcut
                     "For [the lab][lab].\n\n[lab]:\n   ../labs/alpha.eits.json\n   \"title\""):  # multiline definition
            with self.subTest(body=body):
                self.assertEqual(self.key_text(body), (0, set()))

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

    def test_html_links_and_unused_definitions(self):
        # Definitions nothing uses are not links; HTML attributes are.
        path = self.page('[a]: one.md\n  [B c]: <two words.md> "title"\n<a href="three.md">x</a> <img src="four.png">\n'
                         '```\n[x]: fenced.md\n```\n')
        self.assertEqual([t for _, t in audit.links(path)], ["three.md", "four.png"])

    def test_references_resolve_on_use(self):
        path = self.page("Intro.\n[full][a] and [B   C][] and [shortcut] and [unknown] and [inline](z.md)\n"
                         "![img][a] `[code][a]`\n\n[a]: one.md\n[b c]: <two words.md>\n[shortcut]: three.md\n[A]: ignored.md\n")
        self.assertEqual(audit.links(path), [(2, "z.md"), (2, "one.md"), (2, "two words.md"), (2, "three.md"), (3, "one.md")])

    def test_multiline_definitions(self):
        # The target may sit alone on the next line; a title after it is ignored.
        path = self.page("[x][next] [y][angle] [z][gap]\n\n[next]:\n  next.md\n[angle]:\n<a b.md> 'title'\n[gap]:\n\nnot-a-target.md\n")
        self.assertEqual(audit.links(path), [(1, "next.md"), (1, "a b.md")])
        self.assertEqual(audit.undefined_references(path), [(1, "gap")])

    def test_unsupported_definition_syntax_is_not_counted(self):
        # A label spanning lines, or a definition indented four spaces (a code block), is not a definition.
        path = self.page("[x][two lines] [y][indented]\n\n[two\nlines]: two.md\n    [indented]: four.md\n")
        self.assertEqual(audit.links(path), [])
        self.assertEqual(audit.undefined_references(path), [(1, "two lines"), (1, "indented")])

    def test_inline_destinations_and_titles(self):
        # Every CommonMark title form, angle destinations with spaces, and balanced parentheses.
        path = self.page("[a](one.md \"T\") [b](two.md 'T') [c](three.md (T)) [d](<four words.md>)\n"
                         "[e](<five.md> 'T') ![i](<six words.png> \"T\") [f](seven_(x).md)\n")
        self.assertEqual([t for _, t in audit.links(path)],
                         ["one.md", "two.md", "three.md", "four words.md", "five.md", "seven_(x).md", "six words.png"])

    def test_escaped_brackets_and_comments_are_not_links(self):
        path = self.page("\\[a](one.md) \\![b](two.png) <!-- [c](three.md) -->\n<!--\n[d](four.md)\n-->\n[e](five.md)\n")
        self.assertEqual(audit.links(path), [(5, "five.md")])

    def test_percent_encoding_names_the_same_file(self):
        path = self.page("x")
        dest, anchor = audit.resolve(path, "a%20b.md#part")
        self.assertEqual((dest.name, anchor), ("a b.md", "part"))

    def test_undefined_references(self):
        path = self.page("[x][a] [y][Missing] [b c][] [shortcut] [inline](z.md) `[q][r]`\n\n[a]: 1.md\n[B  C]: 2.md\n")
        self.assertEqual(audit.undefined_references(path), [(1, "Missing")])


class SeparationReferences(unittest.TestCase):
    """A learner handout breaks separation only when it uses a reference into docs/instructor."""

    def audit_handout(self, extra):
        with tempfile.TemporaryDirectory() as tmp:
            repo = Path(tmp) / "repo"
            shutil.copytree(FIXTURES / "clean", repo)
            page = repo / "docs" / "labs" / "alpha-lab.md"
            page.write_text(page.read_text(encoding="utf-8") + extra, encoding="utf-8")
            return findings(repo, "--author-only", "base.eits.json")

    def test_unused_instructor_definition_is_not_a_violation(self):
        self.assertEqual(self.audit_handout("[key]: ../instructor/alpha-answer-key.md\n"), (0, set()))

    def test_used_instructor_reference_is_a_violation(self):
        code, found = self.audit_handout("\nAsk for [the key][key].\n\n[key]: ../instructor/alpha-answer-key.md\n")
        self.assertEqual((code, found), (1, {("separation", "docs/labs/alpha-lab.md", "learner handout links instructor material: ../instructor/alpha-answer-key.md")}))

    def test_instructor_link_with_any_title_form_is_a_violation(self):
        violation = (1, {("separation", "docs/labs/alpha-lab.md", "learner handout links instructor material: ../instructor/alpha-answer-key.md")})
        for extra in ("\n[key](../instructor/alpha-answer-key.md 'Key')\n",
                      "\n[key](../instructor/alpha-answer-key.md (Key))\n",
                      "\n[key](<../instructor/alpha-answer-key.md> \"Key\")\n"):
            with self.subTest(extra=extra):
                self.assertEqual(self.audit_handout(extra), violation)

    def test_missing_angle_destination_with_spaces_is_reported(self):
        code, found = self.audit_handout("\n[x](<no such file.md>)\n")
        self.assertEqual(code, 1)
        self.assertEqual({f[2] for f in found}, {"no such file.md: file not found"})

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
