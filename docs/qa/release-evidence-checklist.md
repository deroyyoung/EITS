# EITS 1.0 release evidence checklist (#74)

**Status:** blank checklist. **Nothing on this page has been recorded for a release candidate.** It doesn't build, sign, tag or publish anything, and it isn't a sign-off. It collects, in one place, the evidence that [Release notes conventions](../developer/release-notes.md) section 5 asks for, so that the person accepting the release can see what is proven and what isn't.

Fill it in on the release record or the release PR, not in this file: the commit that contains this page can't contain its own SHA or the hash of an installer built from it.

**Status values:** **Not recorded** (nobody has done it yet), **Recorded** (done, with a link to the evidence), **Failed** (done, and it didn't pass), **Not applicable** (with a reason). Never mark a row Recorded from a different commit, a rebuilt installer, a later run or an automated substitute for a person.

## 1. Identity of the build

| # | Evidence | How to get it | Owner | Status | Evidence link |
| --- | --- | --- | --- | --- | --- |
| E1 | **Exact source commit** (40 characters) | In a fresh checkout, before building: `git rev-parse HEAD`, and `git status --porcelain --untracked-files=all` must print nothing. Untracked files count, because they can become build inputs. Record the same for the checkout the Windows workflow built. | Release owner | Not recorded | |
| E2 | **Product version** | `dotnet msbuild src/Eits.Desktop -getProperty:Version` at E1. On `main` today it reads `0.1.0`; 1.0 needs a separate, reviewed version change. | Release owner | Not recorded | |
| E3 | **Version consistency** | `python3 scripts/check-release-version.py` at E1 (all checks pass) | Release owner | Not recorded | |
| E4 | **Assembly identity** | `EITS.dll` *Product version* equals `<version>+<E1>` (release notes section 5, check 4) | Windows tester | Not recorded | |
| E5 | **Workflow run** | The **Windows installer smoke** run on `main` for E1: run URL, conclusion and artifact name | Release owner | Not recorded | |
| E6 | **Installer file name** | `EITS-Setup-<version>-x64.exe` from E5's artifact | Release owner | Not recorded | |
| E7 | **Installer SHA-256** | `Get-FileHash -Algorithm SHA256` on the exact file intended for distribution, compared with `SHA256SUMS.txt` from the **same** run. Don't substitute a rebuild. | Windows tester | Not recorded | |
| E8 | **Signing** | Whether the installer is signed, and by whom. Today it is **unsigned**; signing is a separate decision. | Release owner | Not recorded | |

## 2. Supported Windows

The install guide describes Windows 10 or 11, 64-bit, per-user, with .NET 10 included, and the installer's minimum check is `AtLeastWin10`. That is what the installer allows, not evidence of support. A platform is supported only once a row below records it; a missing row is never turned into a support claim.

| # | Platform | Evidence needed | Status | Evidence link |
| --- | --- | --- | --- | --- |
| W1 | Windows 11 x64, 100% scale | Clean-profile install, first launch, First Steps, uninstall, from E7's installer | Not recorded | |
| W2 | Windows 11 x64, 150% scale | Same as W1, reopening the app after the scale change | Not recorded | |
| W3 | Windows 10 x64 | Same as W1. Until this is Recorded, the release notes say Windows 10 is untested and don't list it as supported. | Not recorded | |
| W4 | Standard (non-admin) account | Install and run without elevation | Not recorded | |
| W5 | Unsupported platforms | Note what happens on 32-bit or Arm64 Windows, or record "not tested" | Not recorded | |

Record the `winver` build for each row. Earlier focused native checks (#124, #171–#173) were on candidate commits, not on E1, so they support the release but don't fill these rows.

## 3. Compatibility

| # | Evidence | How to get it | Owner | Status | Evidence link |
| --- | --- | --- | --- | --- | --- |
| C1 | Automated suite at E1 | `dotnet run --project tests/Eits.Tests -c Release` with the **pinned** SDK in `global.json`: pass count and SDK version. A result from another SDK is supporting evidence only. | Release owner | Not recorded | |
| C2 | Historical lab fixtures | `LegacyLabFixtures` and `DnsResultGoal` pass in C1 ([lab compatibility matrix](../developer/lab-compatibility.md)) | Release owner | Not recorded | |
| C3 | Classroom labs | Each file in `docs/labs/` opens in the installed build and shows the documented starting Grade (`scripts/audit-classroom-labs.py` checks links; Grade needs the app) | Windows tester | Not recorded | |
| C4 | Clean-profile fixtures | The [clean-profile fixtures](clean-profile-fixtures.md) open with their recorded hashes and grades | Windows tester | Not recorded | |
| C5 | Installer upgrade | Every step of the [installer upgrade acceptance checklist](installer-upgrade-acceptance.md), from the previous installer to E7 | Windows tester | Not recorded | |
| C6 | Settings | `%LOCALAPPDATA%\EITS\settings.json` survives the upgrade, and a missing or damaged one falls back to defaults | Windows tester | Not recorded | |
| C7 | Lab-file notice | The **Compatibility notices** in the notes match `Persistence` and `GoalKind` at E1, including the NTP/Syslog/SNMP notice | Release owner | Not recorded | |

## 4. Classroom acceptance

| # | Evidence | Status | Evidence link |
| --- | --- | --- | --- |
| A1 | [Uncoached classroom acceptance](uncoached-classroom-acceptance.md), First Steps, with a genuine first-time learner on E7's installer | Not recorded | |
| A2 | The same page's Tutorial 12 and mapped-drive assignments | Not recorded | |
| A3 | [Windows UI release acceptance](ui-release-acceptance.md) rows marked as release blockers | Not recorded | |
| A4 | **Packaged offline User Guide** (#181, #186): every G row below, from E7's **installed** build | Not recorded | |

The pre-checks on the uncoached page show that the First Steps text matches `main`. They don't stand in for A1.

### Packaged offline User Guide (A4)

**Help → User Guide** reads the 15 `docs/user-guide` pages bundled inside the app. The integrated portable build of `15addb5` passed Windows `--smoke`, and Deroy confirmed the manual contrast, scaling and Narrator checks. That is supporting evidence only: A4 needs the installed build from E7's installer, on a fresh profile. Record the source SHA, installer SHA-256, `winver`, scale and theme for each row, with PASS, FAIL or BLOCKED and an evidence link.

| # | Check | Passes when |
| --- | --- | --- |
| G1 | **Installed smoke** | `scripts/Verify-Windows.ps1 -SetupPath <E7 installer>` passes. It runs `EITS.exe --smoke` from the installed folder, which covers the guide's rendering, link counts, link clicks and live theme brushes. |
| G2 | **Offline open** | With the network adapter disabled, Help → User Guide (Alt, H, U) shows 15 contents entries (Contents and 14 chapters), every chapter opens, and no network prompt or error appears. |
| G3 | **Scale** | At 100% and 150% (reopen EITS after the change, don't use app zoom), at the default size and at the narrowest restored width: contents, headings and body aren't clipped, wide tables wrap without a horizontal page scrollbar, and Back and Close stay visible. |
| G4 | **Theme** | Dark, Light, and Windows high contrast turned on while the guide is open: the open page follows each change. |
| G5 | **Keyboard and Narrator** | Tab reaches every link, Back and Close with no focus trap; Enter follows a link; Back and Alt+Left restore the previous section; Esc closes the guide. Narrator reads the contents, the page region, each link's help text and the message after an outside link. |
| G6 | **Links** | Contents → Routers, the `#ospf` link on Routers and a cross-page anchor work offline. "(not in app)" links open nothing and show a message. With the network re-enabled for this check only, one ↗ link opens the default browser once, at exactly that address, and Tabbing onto a link opens nothing. |
| G7 | **Unchanged** | Help → Documentation, Tutorials, Start Here and Show tour again behave as before. |

## 5. Release notes

| # | Evidence | Status | Evidence link |
| --- | --- | --- | --- |
| N1 | `docs/releases/1.0-draft.md` renamed to `docs/releases/<version>.md`, with the draft banner removed | Not recorded | |
| N2 | Every entry is true at E1 and every relative link resolves (release notes section 5, checks 7 and 10) | Not recorded | |
| N3 | No learner-facing link into `docs/instructor/` | Not recorded | |
| N4 | The metadata table (commit, date, installer, SHA-256, platform) is filled in on the release record, not in the commit | Not recorded | |

## 6. Bug reports

| # | Evidence | Status | Evidence link |
| --- | --- | --- | --- |
| B1 | Open issues and PRs labelled for this version, each fixed, deferred with a known-issue entry, or closed | Not recorded | |
| B2 | Bugs found during sections 2–4, with their resolution | Not recorded | |
| B3 | **Where learners and instructors report bugs.** The docs don't name a channel today. Decide one before release, add it to the notes, and make sure it asks for no private data. | Not recorded | |

## 7. Decision

| | |
| --- | --- |
| Accepted by | |
| Date | |
| Rows not Recorded, and why that is acceptable | |
| Deroy's release approval (separate from this checklist) | Not recorded |
| Tag created after that approval | Not recorded |
| Publication or distribution after that approval | Not recorded |

Completing this checklist is not approval. Nobody tags, publishes or distributes 1.0, including to a classroom, without Deroy's separate, explicit approval.
