# Release notes conventions (#74)

**Status:** conventions only. This page doesn't publish a release, create a tag, set up a release page or add an update channel. It says how to write release notes for a beta, a release candidate (RC) or a final release, and how to check that the notes match the build they describe.

Related pages:
- [Release version audit](release-version-audit.md): where the version comes from.
- [Update verification](update-verification.md): the offline manifest format whose `notes` field these rules also cover.
- [Release evidence checklist](../qa/release-evidence-checklist.md): one place to record the commit, version, installer hash, supported Windows, compatibility and bug-report evidence for a candidate.

## 1. Versions, channels and tags

EITS uses SemVer 2.0 product versions without build metadata. The commit is recorded separately.

| Channel | Version | Tag | Meaning |
| --- | --- | --- | --- |
| Beta | `X.Y.Z-beta.N` (N = 1, 2, …) | `vX.Y.Z-beta.N` | Feature-complete enough to try. Known issues are allowed. Lab files and labs may still change before the final release. |
| Release candidate | `X.Y.Z-rc.N` | `vX.Y.Z-rc.N` | No new features. Fixes only. The notes are complete, and the [installer upgrade checklist](#5-verify-the-notes-against-the-build) has passed. |
| Final | `X.Y.Z` | `vX.Y.Z` | The last RC's code plus the final version and release-note changes. Build and retest the exact final installer before promoting it. Anything more needs a new RC. |

Rules:
- The tag is exactly `v` followed by the product version. There's one tag per version, and a tag is never moved or reused.
- SemVer precedence applies: `1.0.0-beta.2` < `1.0.0-rc.1` < `1.0.0`. `N` counts up from 1 and restarts for each new `X.Y.Z`.
- The product version has one source. Today that's `<Version>` in `src/Eits.Desktop/Eits.Desktop.csproj`. Once the shared product version change lands, it's `VersionPrefix`/`VersionSuffix` in `Directory.Build.props`. Read it with `dotnet msbuild src/Eits.Desktop -getProperty:Version`.
- **Current limit:** the offline update verifier accepts only three numeric parts (`ParseVersion` in `src/Eits.Core/UpdateVerification.cs`). A beta or RC version can't appear in an update manifest until that's extended with SemVer prerelease precedence, which is out of scope here. Beta and RC notes are therefore delivered with the installer only.

## 2. Where notes live

Put the source-controlled changes and compatibility notes at `docs/releases/<version>.md`, for example `docs/releases/1.0.0-beta.1.md`. Create the folder with the first release. Do not put the commit's own SHA or the resulting installer hash in a file that belongs to that commit: editing it changes the SHA and requires a new build. After freezing the source and building the installer, copy these notes into the release record and fill in its commit SHA, date, installer name and SHA-256 there. Publish only after approval. Do not replace released binaries or move tags; amend the next release's notes if needed.

Each beta and RC has its own file. The final release's file repeats everything since the previous final release. Readers of a final release shouldn't need the beta notes.

## 3. Template

Copy the narrative sections into the source-controlled notes. Fill in the metadata table in the release record after building the frozen source. Leave a section in with "None." rather than deleting it, so reviewers can see it was considered.

````markdown
# EITS <version>

| | |
| --- | --- |
| Product version | <version> |
| Channel | Beta / Release candidate / Final |
| Tag | v<version> |
| Source commit | <full 40-character SHA> |
| Release date | YYYY-MM-DD |
| Installer | EITS-Setup-<version>-x64.exe |
| Installer SHA-256 | <64 hex characters, from SHA256SUMS.txt> |
| Platform | <Tested and supported Windows editions/builds>, x64, per-user install. The .NET runtime is included (self-contained). |
| Previous version | <version, or "first release"> |

## Summary
Two or three sentences for someone deciding whether to install.

## New
- What a learner or instructor can now do, in their words. Link the issue or PR: (#NN).

## Changed
- Behaviour that is different from <previous version>.

## Fixed
- What was wrong and what happens now.

## Compatibility notices
- Lab files: …
- Settings: …
- Installer and upgrade: …
- Platform: …

## Known issues
- What still doesn't work, and the workaround if there is one.

## Upgrade, uninstall and rollback
- How to upgrade from <previous version>, what is kept, and how to go back.

## Check your download
Compare the installer's SHA-256 with the value above:
`Get-FileHash .\EITS-Setup-<version>-x64.exe -Algorithm SHA256`

## For instructors
- Labs, tutorials or answer keys that changed. Link files on the tagged commit only. Instructor keys are listed here by name, never quoted.
````

## 4. Writing rules

**Audience.** Write for learners and instructors, not developers. Say what changed in the app ("Grade now checks that a PC resolves a name to the right server"), not in the code ("added `GoalKind.ResolveName`").

**Accuracy.**
- Every entry must be true of the tagged commit. Don't mention planned work, draft PRs or anything in review.
- Repository file links must resolve at the tag. Use relative links in source-controlled notes and tag-pinned links in the release record. General references can link to their official pages.
- Say what is simulated and what isn't. If a feature is partial, say which part, the way [Limitations](../user-guide/limitations.md) does.

**Safety.**
- Learner-facing notes never link into `docs/instructor/`, quote an answer key, or give the fix for a classroom lab's fault.
- No credentials, internal hostnames, personal machines or home-network details.
- Simulated labs are offline. Don't suggest that simulated devices send real traffic, run real commands, or contact external servers.

**Update manifest text.** The `notes` field in an update manifest is shown as plain text. The verifier enforces:
- at most 12 entries;
- each entry at most 384 characters;
- no control characters, so no line breaks.

Use one sentence per entry, with no Markdown. Take them from **Summary** and the most important **Compatibility notices**.

**Compatibility notices.** Always include one line for each of the four areas, even if it's "No change." Use these forms:

| Area | Say when | Example wording |
| --- | --- | --- |
| Lab files | The lab schema, a goal type or a saved field changed | "Labs saved in <version> can't be opened by <previous version> or earlier. EITS shows an open error rather than losing data. Labs from earlier versions open unchanged." |
| Lab files (no change) | Nothing in the file format changed | "Lab files are unchanged. Labs open in both <previous version> and <version>." |
| Settings | `%LOCALAPPDATA%\EITS\settings.json` changed, or the first-run tour version changed | "The first-run tour shows once more after upgrading." |
| Installer and upgrade | The payload dropped files, the install folder changed, or the upgrade path is untested | "In-place upgrade from <previous version> is not supported until the clean-profile upgrade test passes. Follow the verified fallback procedure and back up labs first." |
| Platform | The Windows minimum, architecture or .NET runtime changed | "This version includes .NET 10. Nothing extra needs to be installed." |

Always check the lab-file line against `Persistence` and `GoalKind` in the tagged source. An older build refuses a file with an unknown goal kind or schema, and the notes must say so whenever the newer build can write one.

## 5. Verify the notes against the build

Do this for every beta, RC and final release before the tag is pushed, and record the results in the release PR. Each step only reads.

| # | Check | How | Pass when |
| --- | --- | --- | --- |
| 1 | Product version | `dotnet msbuild src/Eits.Desktop -getProperty:Version` on the release commit | It equals the version in the notes' title, table and file name |
| 2 | Tag | `git rev-parse "v<version>^{commit}"` once the tag exists | The local tag resolves to the exact recorded **Source commit** before any remote tag is pushed |
| 3 | Source commit | `git rev-parse HEAD` and `git status --porcelain --untracked-files=no` in the checkout that was built | HEAD equals **Source commit**, and there are no tracked changes |
| 4 | Assembly | Read the built `EITS.dll` *Product version*: file **Properties → Details** on Windows, or `[System.Diagnostics.FileVersionInfo]::GetVersionInfo(path).ProductVersion` | It equals `<version>+<source commit>` |
| 5 | Installer | The file name and the `SHA256SUMS.txt` uploaded by the Windows workflow run **for the source commit** | The name is `EITS-Setup-<version>-x64.exe`, and its SHA-256 equals the table. Run `Get-FileHash` against the exact signed installer intended for distribution and compare it with the published checksum; don't substitute a rebuild. |
| 6 | Version consistency | The read-only release version checker, once merged (see #143): `python3 scripts/check-release-version.py --tag v<version> --commit <sha> --informational-version <version>+<sha>` | Every check passes. Until it merges, do checks 1–5 by hand. |
| 7 | Links | Every relative link in the notes resolves at the tag. The lab audit tool (#146), once merged, checks this for files under `docs/`. | No broken links, and no learner-facing link into `docs/instructor/` |
| 8 | Compatibility | Open each lab in `docs/labs/` and one lab saved by the previous version in the new build, and compare **Grade** with the previous version for fixtures that both versions support; for candidate-only labs, compare with their documented expected Grade. Record the result of the installer upgrade acceptance checklist (#153) once it merges. | The results match the **Compatibility notices** |
| 9 | Known issues | Re-read [Limitations](../user-guide/limitations.md) and the open issues labelled for this version | Every known blocker is listed under **Known issues** |
| 10 | Review | A second person reads the notes against the diff since the previous tag (`git log --oneline v<previous>..v<version>`) | Every user-visible change is listed, and nothing is listed that isn't in the diff |

If any check fails, fix the build or the notes and start again from check 1. Don't edit notes after the tag. Cut the next beta or RC instead.

## 6. What this page doesn't cover

- Publishing: no GitHub Release, upload, website or update feed is set up, and nothing here creates one.
- Signing: code signing, update manifest signing and key handling are separate decisions.
- The version bump itself, and moving the installer, packaging script and workflow to the shared version source. See the release version audit.
- Prerelease support in the update verifier (section 1).
