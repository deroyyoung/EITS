# Classroom beta handoff (blank)

**Blank template, not a release.** Copy it to the release record for each classroom beta and fill it in there. It makes no release, support, availability or schedule promise. It doesn't choose a version, and it isn't a sign-off. Everything below describes `main` as it was when this page last changed; check every line again against the exact build you hand over.

## The build

| Field | Record |
| --- | --- |
| Source commit | |
| Product version shown in EITS | |
| Installer file name and SHA-256 (from the same build's `SHA256SUMS.txt`) | |
| Who built it, and how (workflow run or approved local build) | |
| Date handed over | |
| Classroom (code only, no school details) and instructor contact (role, not a personal address) | |

## Run sheets for this beta

| Run | Sheet | Record results in |
| --- | --- | --- |
| First Steps, uncoached | [First Steps observer run sheet](first-steps-observer-run-sheet.md) | [Observer scorecard](uncoached-classroom-acceptance.md#first-steps-observer-scorecard) |
| Sales onboarding, uncoached | [Sales onboarding run sheet](sales-onboarding-run-sheet.md) (prepared, never run) | Its evidence table |
| Any friction seen | [Friction report](friction-report-template.md) | One per point of friction |
| Learner file handling | [Working with lab files](../labs/working-with-lab-files.md) | Give it to learners with any `.eits.json` |

## What remains unverified

Copy each line as it stands, and change a line only when evidence for this exact build is recorded in the [release evidence checklist](release-evidence-checklist.md).

- [ ] **Installed build.** No installed-candidate check is recorded. That includes the offline User Guide rows A4 / G1–G8, installer upgrade, and uninstall.
- [ ] **Uncoached learners.** No uncoached First Steps or Sales onboarding run has been recorded.
- [ ] **Full Windows smoke.** Full `--smoke` fails `SmokeNarrowCanvasToolbar` (an 84 DIP canvas at 730 × 470) on `main` and on every draft retested so far. A short, narrow window can leave the canvas too small to use.
- [ ] **Hands-on accessibility.**
  - 100% and 150% scaling, keyboard-only use and Narrator are still open for the Add Roles and Features Wizard and Lab Builder.
  - The User Guide and Light theme have manual checks on a portable build only.
- [ ] **Windows 10.** Untested. Native checks so far are on Windows 11 only.
- [ ] **Signing.** The installer is unsigned, so SmartScreen may warn.
- [ ] **Sign-in sessions.** They aren't saved: labs that grade a signed-in user (such as Sales onboarding) reopen with those objectives at TODO until the learner signs in again. This is expected behaviour. Tell learners.
- [ ] **Learner-facing wording.** These inconsistencies are known and reported to the UI owner:
  - the menu-bar list in Tutorial 00 and the in-app tutorial text omits **Appearance**;
  - "Devices rail" and "DEVICES rail" are both used;
  - the in-app Sales and Services tutorials say *Click Sales lab* / *Click Services lab* instead of the **Labs** menu items.
- [ ] **Capstone grading.** Grade alone isn't the mark. Seven of the eight rubric items need manual evidence (see the instructor answer key).

## Before handing over

- [ ] Installer SHA-256 checked by the person receiving it.
- [ ] Classroom lab files given as copies, with a master kept read-only.
- [ ] Learners told that EITS is offline and simulated, and what files it creates (install folder, `%LOCALAPPDATA%\EITS\settings.json`, saved labs).
- [ ] No learner names, school details or private data in any record kept with this page.

## Not part of this handoff

No release, tag, signature, download page or distribution. No support commitment, response time or update schedule. No claim that anything above has been verified beyond what the release evidence checklist records for this build.
