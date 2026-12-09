# Classroom lab audit

`scripts/audit-classroom-labs.py` is a read-only check of the classroom lab files and their docs. It needs only Python 3.9 or later and the standard library. It never writes or deletes anything, never runs EITS, and never opens a network connection.

```bash
python3 scripts/audit-classroom-labs.py --author-only enterprise-capstone-baseline.eits.json
python3 -m unittest discover -s tests/lab-audit -v
```

| Check | Finds |
| --- | --- |
| `companion` | A `docs/labs/*.eits.json` that is missing from `docs/labs/README.md`, that no learner handout links (a page in `docs/labs` or `docs/tutorials`), or that no instructor key links (a page in `docs/instructor` that links the lab file or its handout). A file passed with `--author-only` needs only the README entry. |
| `separation` | A learner handout that links into `docs/instructor`. |
| `duplicate-id` | Two lab files sharing a `CustomExercise.Title` or a lab `Name`, ignoring case and repeated spaces. A missing name or title is also reported. |
| `broken-link` | A relative Markdown link in `README.md` or `docs/**/*.md` to a missing file, to a path outside the repository, or to a `#heading` that doesn't exist. Links in code blocks and inline code are ignored, and external URLs are not fetched. |
| `unreadable` | A lab file that is not a JSON object. |

The tool exits with 0 when clean, 1 when there are findings, and 2 for a usage error. `--json` prints the findings as a list.

The fixtures are tiny repositories:
- `fixtures/clean` should pass with `--author-only base.eits.json`.
- `fixtures/broken` has one of each problem, and the tests expect exactly that set of findings.

The tool does not open or grade lab files. The C# tests (`dotnet run --project tests/Eits.Tests`) check that each lab file loads and grades as documented.
