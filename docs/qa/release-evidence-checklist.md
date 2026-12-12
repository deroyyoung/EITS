# EITS 1.0 release evidence checklist (#74)

**Status:** blank checklist. **Nothing on this page has been recorded for a release candidate.** It doesn't build, sign, tag or publish anything, and it isn't a sign-off. It collects, in one place, the evidence that [Release notes conventions](../developer/release-notes.md) section 5 asks for, so that the person accepting the release can see what is proven and what isn't.

Fill it in on the release record or the release PR, not in this file: the commit that contains this page can't contain its own SHA or the hash of an installer built from it.

**Status values:** **Not recorded** (nobody has done it yet), **Recorded** (done, with a link to the evidence), **Failed** (done, and it didn't pass), **Not applicable** (with a reason). Never mark a row Recorded from a different commit, a rebuilt installer, a later run or an automated substitute for a person.

## Open release gates

A map of what still stands between `main` and a beta or release candidate. It links to rows; it doesn't record anything. A gate closes only when every row it lists is **Recorded**, or **Not applicable** with a reason, at the same E1.

| Gate | Rows | Blocked on | Owner | Next step |
| --- | --- | --- | --- | --- |
| Candidate commit | E1 | Open UI drafts still landing; no candidate chosen | Release owner | Choose E1 once the drafts meant for it are on `main`. The build must keep both the installer and its exact publish folder, for C5's `-TargetPayloadDirectory`. |
| Version | E2, E3 | `main` reads `0.1.0`; no version is chosen | Deroy | A separate, reviewed version change. B6 in the installer checklist depends on it. |
| Build identity | E4–E8 | E1 | Release owner, Windows tester | Record from one build: the workflow run, or an approved local build that keeps the installer and its matching publish folder. Use the same installer file throughout. Signing (E8) is a separate decision. |
| Pinned test suite | C1, C2 | E1 | Release owner | Run at E1 on the SDK in `global.json`. Results on other SDKs are supporting evidence only. |
| Windows smoke | E5, and G1 under A4 | E1. In one VM session, full `--smoke` stopped at `SmokeNarrowCanvasToolbar` (84 DIP) on both `5a24e23` and #183 ([#183 smoke comment](https://github.com/deroyyoung/EITS/pull/183#issuecomment-7617073566)). That narrow-window failure is unresolved; no later run has cleared it. | Windows tester | Record whether the installed smoke passes at E1, with the window size. |
| Installer upgrade | C5, C6 | E1, and the stale-file cleanup: [installer checklist](installer-upgrade-acceptance.md) rows B2, B4, D3 and D5 are expected to FAIL until a cleanup passes its gate (design in [#191](https://github.com/deroyyoung/EITS/pull/191)) | Windows tester; cleanup decision by Deroy | Run passes 1–3 and B8 from the previous installer. Decide whether the expected FAILs block release or ship as a known issue. |
| Supported Windows | W1–W5 | E7 | Windows tester | Run each row in Dark, Light and Windows high contrast. Windows 10 stays unsupported until W3 is Recorded. |
| Labs and fixtures | C3, C4, C7 | E7 | Windows tester, Release owner | Open each classroom lab and clean-profile fixture in the installed build. |
| Uncoached learner | A1, A2 | E7 and a genuine first-time learner | Release owner | Don't substitute a team member or an automated run. |
| UI acceptance | A3 | E7; open UI drafts; S06's post-install AD DS notification flag isn't implemented (the wizard itself is on `main`) | Windows tester | Run the release-blocker rows of the [UI acceptance](ui-release-acceptance.md) at 100% and 150%. |
| Offline User Guide | A4 (G1–G8) | E7 | Windows tester | Run on the installed build, offline for G2–G6 and online only for G7. The portable checks after #186 are supporting evidence only. |
| Release notes | N1–N4 | E1 | Release owner | Refresh the draft from `main` at E1 and mark unverified claims. |
| Bug reports | B1–B3 | No reporting channel is documented | Deroy | Choose a channel that asks for no private data (B3), then triage B1 and B2. |
| Approval | Section 7 | Every gate above | Deroy | Separate, explicit approval before any tag, publication or distribution. |

## 1. Identity of the build

| # | Evidence | How to get it | Owner | Status | Evidence link |
| --- | --- | --- | --- | --- | --- |
| E1 | **Exact source commit** (40 characters) | In a fresh checkout, before building: `git rev-parse HEAD`, and `git status --porcelain --untracked-files=all` must print nothing. Untracked files count, because they can become build inputs. Record the same for the checkout the Windows workflow built. | Release owner | Not recorded | |
| E2 | **Product version** | `dotnet msbuild src/Eits.Desktop -getProperty:Version` at E1. On `main` today it reads `0.1.0`; 1.0 needs a separate, reviewed version change. | Release owner | Not recorded | |
| E3 | **Version consistency** | `python3 scripts/check-release-version.py` at E1 (all checks pass) | Release owner | Not recorded | |
| E4 | **Assembly identity** | `EITS.dll` *Product version* equals `<version>+<E1>` (release notes section 5, check 4) | Windows tester | Not recorded | |
| E5 | **Build** | The **Windows installer smoke** run on `main` for E1 (run URL, conclusion and artifact name), or an approved local build of E1 that keeps the installer and its matching publish folder from the same build (who built it, the build log and the SDK) | Release owner | Not recorded | |
| E6 | **Installer file name** | `EITS-Setup-<version>-x64.exe` from E5's build | Release owner | Not recorded | |
| E7 | **Installer SHA-256** | `Get-FileHash -Algorithm SHA256` on the exact file intended for distribution, compared with `SHA256SUMS.txt` from the **same** run or build. Don't substitute a rebuild. | Windows tester | Not recorded | |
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
| A4 | **Packaged offline User Guide** (#181, #186): every G row below (G1–G8), from E7's **installed** build | Not recorded | |

The pre-checks on the uncoached page show that the First Steps text matches `main`. They don't stand in for A1.

### Packaged offline User Guide (A4)

**Help → User Guide** reads the 15 `docs/user-guide` pages bundled inside the app. A portable build of the pre-merge combined #185 and #186 tree passed Windows `--smoke`, and Deroy confirmed the manual contrast, scaling and Narrator checks. That is supporting evidence only, not evidence for `15addb5` or any installed candidate: A4 needs the installed build from E7's installer, on a fresh profile. Record the source SHA, installer SHA-256, `winver`, scale and theme for each row, with PASS, FAIL or BLOCKED and an evidence link.

| # | Check | Passes when |
| --- | --- | --- |
| G1 | **Installed smoke** | `scripts/Verify-Windows.ps1 -SetupPath <E7 installer>` passes. It runs `EITS.exe --smoke` from the installed folder, which covers the guide's rendering, link counts, link clicks and live theme brushes, then **uninstalls EITS**. |
| G2 | **Offline open** | Offline (see below), Help → User Guide (Alt, H, U) shows 15 contents entries (Contents and 14 chapters), every chapter opens, and no network prompt or error appears. |
| G3 | **Scale** | At 100% and 150% (reopen EITS after the change, don't use app zoom), at the default size and at the narrowest restored width: contents, headings and body aren't clipped, wide tables wrap without a horizontal page scrollbar, and Back and Close stay visible. |
| G4 | **Theme and high contrast** | The guide is modal, so choose **Appearance → Dark** before opening it. With the guide open, turn Windows high contrast on, then off: the open page follows both changes. Close the guide, choose **Appearance → Light**, and repeat. |
| G5 | **Keyboard and Narrator** | Tab reaches every link, Back and Close with no focus trap; Enter follows a link; Back and Alt+Left restore the previous section; Esc closes the guide. Narrator reads the contents, the page region, each link's help text and the message after an outside link. |
| G6 | **Offline links** | Offline (see below): Contents → Routers, the `#ospf` link on Routers and a cross-page anchor work, Tabbing onto a link opens nothing, and "(not in app)" links open nothing and show a message. |
| G7 | **External link** | Online, as a separate check after G2–G6: one ↗ link opens the default browser once, at exactly that address. |
| G8 | **Unchanged** | Help → Documentation, Tutorials, Start Here and Show tour again behave as before. |

**After G1**, EITS is no longer installed. For G2–G8, reinstall the same E7 installer, after checking its SHA-256 again, into a clean test profile. Don't assume G1 left it installed.

**Offline** means a VM reached through its console, or another safe isolation with no network path. Don't disable the adapter that carries a remote (RDP) session to the test machine. Keep G7 online and separate from the offline rows.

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
