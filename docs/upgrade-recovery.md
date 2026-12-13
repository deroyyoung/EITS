# If an upgrade fails

Use this page when installing a newer EITS over an older one goes wrong, for example:
- the installer reports an error;
- EITS won't start afterwards;
- it starts but shows the wrong version.

The steps keep **your** files safe first and replace the **app** files second. Nothing here deletes a folder with its contents.

This procedure has **not** been run end to end on Windows. In particular, installing an older EITS package over a newer one hasn't been tested. The checks that will verify upgrades are in the [installer upgrade acceptance checklist](qa/installer-upgrade-acceptance.md).

## What belongs to whom

| What | Where | Owner | An upgrade or uninstall… |
| --- | --- | --- | --- |
| App files | `%LOCALAPPDATA%\Programs\EITS` | The installer | Replaces them. Uninstall removes the files the **current** version installed. |
| Your labs (`*.eits.json`) | Wherever you saved them; **Documents** by default | You | Never touches them |
| Settings | `%LOCALAPPDATA%\EITS\settings.json` | You | Never touches it. It remembers the first-run tour and the Light or Dark appearance for this PC. |
| A lab you saved **inside** the app folder | `%LOCALAPPDATA%\Programs\EITS\…` | You, but it's in the installer's folder | Leaves it, but it's easy to lose. Keep labs elsewhere. |

## Before any upgrade

1. Close EITS.
2. **Copy** (don't move) your `*.eits.json` files to a backup folder outside `%LOCALAPPDATA%\Programs\EITS`, for example `Documents\EITS backup`.
3. Keep the old installer and its `SHA256SUMS.txt`, from the same run, until the new version works.

## When an upgrade has failed

1. **Stop and close EITS.** Don't delete anything yet, and don't run the installer repeatedly.
2. **Save your data first.** Copy these to your backup folder, if they exist:
   - your `*.eits.json` labs;
   - any `*.eits.json` inside `%LOCALAPPDATA%\Programs\EITS`;
   - `%LOCALAPPDATA%\EITS\settings.json`.
3. **Note what happened:**
   - the error text;
   - the installer's file name and SHA-256 (see [Install](install.md#install));
   - your Windows version (`winver`).
4. **Choose the safe path based on your install state:**
   - **If you have a known, intact beta or previously verified install** (no interrupted upgrade, and its original `Uninstall.exe` is intact and verified): uninstall it using **only its verified original uninstaller** (**Settings → Apps → Installed apps → Enterprise IT Simulator → Uninstall** or **Start → Enterprise IT Simulator → Uninstall**). Your labs and settings stay. Then continue to step 5.
   - **If the install is mixed, interrupted, or unknown** (for example, a previous upgrade stopped partway through, files were modified, or `Uninstall.exe` is missing, unreadable, or unverified): **do not run the uninstaller**, **do not overwrite `%LOCALAPPDATA%\Programs\EITS`**, and **do not delete the folder**. Stop here after completing steps 1–3 (your labs and `settings.json` are backed up) and report the issue or contact support with the details from step 3.
5. **Check the app folder (after uninstalling a known intact install).** If `%LOCALAPPDATA%\Programs\EITS` still exists, that's expected when user files remain or when an older version shipped files the newer uninstaller didn't list.
   - Move any of your own `*.eits.json` out of it.
   - **Rename** the folder, for example to `EITS.old-2026-12-09`. Don't delete it with a recursive command such as `Remove-Item -Recurse`, `rd /s` or `rmdir /s`.
   - A renamed folder is harmless and can be checked later.
6. **Install again.** Verify the newer installer's SHA-256 as in [Install](install.md#install), then run it. It installs into an empty `%LOCALAPPDATA%\Programs\EITS`.
7. **Check your data.** Open each lab from your backup copies, not the originals, and **Grade** one you know. The first-run tour may appear once. That's harmless; it means `settings.json` was missing or unreadable. To bring your setting back instead, close EITS and copy your saved `settings.json` back.

If the newer version still fails after a clean install, stop there and report it with the details from step 3. Don't attach your labs unless they hold only invented data.

## Going back to an older version

This isn't tested. If you must, uninstall the newer version first (steps 1–5), then install the older one with its own verified checksum into an empty folder. Labs **saved** by a newer EITS may not open in an older one, or may lose settings the older version doesn't know. Only open **copies** you made before upgrading.

## Settings

`settings.json` holds no lab data. If it's missing or damaged, EITS starts with defaults, shows the first-run tour again, and uses Dark. Nothing else is lost.
