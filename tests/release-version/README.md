# Release version check fixtures

Tests for [`scripts/check-release-version.py`](../../scripts/check-release-version.py), a local, read-only check that the product version and exact source commit agree everywhere a release repeats them. The [release version audit](../../docs/developer/release-version-audit.md) explains the sources it checks.

```bash
python3 -m unittest discover -s tests/release-version
python3 scripts/check-release-version.py                       # this checkout
python3 scripts/check-release-version.py --tag v0.1.0 --commit <40-hex> --check-git \
    --informational-version "0.1.0+<40-hex>" --metadata release.json
```

The checker only reads files. It runs `git rev-parse` and `git status`, and only when given `--check-git`. It never builds, publishes or changes anything. This is a source check, not release-artifact verification: it does not evaluate MSBuild conditions or run the shell, workflow, or NSIS. For the generated installer pipeline it checks the known evaluated property queries, compiler flags and shared output path. Passing those checks is not evidence of the generated installer name or metadata. Check actual artifacts separately before release.

**Exit codes:**
- `0`: every check passed.
- `1`: at least one check failed (each is printed as `FAIL`).
- `2`: bad arguments or no repository.

## Fixtures

| Fixture | Layout | Expected |
| --- | --- | --- |
| `fixtures/pass-single-source/` | The audit's proposal: `VersionPrefix 1.0.0` + `VersionSuffix beta.1` and `FileVersion 1.0.0.1` in `Directory.Build.props`. NSIS, `package.sh` and the workflow use variables; the title reads the assembly; docs say `1.0.0-beta.1`; `release.json` has the version and commit. | Pass, including tag `v1.0.0-beta.1`, commit, InformationalVersion and metadata |
| `fixtures/metadata/` | Release metadata for the pass fixture with the optional `fileVersion`: `file-version-match.json` (`1.0.0.1`) and `file-version-mismatch.json` (`99.99.99.99`, with the correct version and commit) | The match passes. The mismatch fails with exactly one failure: the file version. |
| `fixtures/fail-main-layout/` | Like `main` at `47b6ad2`: `<Version>0.1.0</Version>` in the app csproj only, literal `0.1.0` everywhere else | Exactly one failure: `Eits.Core` has no version, so the SDK default `1.0.0` disagrees. It passes once Core sets `0.1.0`. |

The unit tests also make one-line changes to a copy of the pass fixture to show that each copy is checked:
- title label;
- each NSIS key, including a duplicate;
- installer names in the packaging script, workflow and docs;
- source bundle name and README heading;
- a project overriding the shared version;
- invalid SemVer or file versions;
- a missing file;
- wrong tag, short or uppercase commit, InformationalVersion from another commit;
- each malformed or mismatched metadata file, including a `fileVersion` that is wrong, has three or five parts, has a leading zero, or isn't a string. When present, `fileVersion` must equal the computed numeric file version exactly.
- `--check-git` with the wrong HEAD or local edits.

The fixture `.github/workflows/windows-smoke.yml` files are plain text inputs. GitHub only runs workflows from the repository root's `.github/workflows`.
