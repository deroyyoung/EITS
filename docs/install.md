# Install, first launch and uninstall

This page covers installing EITS on Windows, what you see the first time it opens, and how to remove it.

## Requirements
- Windows 10 or 11, 64-bit (x64).
- No administrator rights, no .NET download and no virtualization are needed. The installer contains everything.

## Install
The supported Windows installer comes from a completed **Windows installer smoke** GitHub Actions run on the `main` branch (workflow `.github/workflows/windows-smoke.yml`). That run builds, tests, packages and verifies the installer, then uploads **one artifact** that contains both of these files:

- `EITS-Setup-<version>-x64.exe`
- `SHA256SUMS.txt`

Download both files from **that same run**. Do not use an installer from one run with a checksum from another run, and do not compare against a checksum published somewhere else. Recorded run IDs in [PROGRESS.md](PROGRESS.md) are verification history; artifacts from those runs expire, so always take the installer and `SHA256SUMS.txt` together from one trusted run you can still download.

1. From the trusted run, download the artifact and unzip it so the installer and `SHA256SUMS.txt` are in the same folder.
2. The installer is **unsigned**, so Windows SmartScreen may warn you. Before running it, compare the file's SHA-256 with `SHA256SUMS.txt` from that same artifact. In PowerShell:
   ```powershell
   Get-FileHash -LiteralPath '.\EITS-Setup-<version>-x64.exe' -Algorithm SHA256
   # Replace <version> with the version in the downloaded filename.
   Get-Content .\SHA256SUMS.txt
   ```
   Only continue if the hash matches. Follow your organization's policies and do not turn off security features.
3. Run the installer. It installs for your user account only, into `%LOCALAPPDATA%\Programs\EITS`.
4. Open **Start → Enterprise IT Simulator → Enterprise IT Simulator** (the installer creates a Start menu folder with the app and an Uninstall shortcut).

> **Screenshot placeholder (to be captured after the UI redesign):** Start menu entry for Enterprise IT Simulator.

## First launch
The first time you run EITS, it opens the **First Steps** lab and offers a short guided tour. Later launches open a blank lab. Reopen First Steps from **Help → Start Here** or **Start Here** on the Devices rail (**Labs → First Steps** is the same command). If you have unsaved work, EITS asks before replacing it. The brief is in the **Practice lab** tab. First Steps takes about five minutes and needs no experience: open **Help → Tutorials → First steps: add a PC and ping it** in the app (or [Tutorial 11: First Steps](tutorials/11-first-steps-lab.md) if you have this repository). Then try **Labs → Routing** with **Help → Tutorials → Routing lab: repair the branch link** (or [Tutorial 00: Getting started](tutorials/00-getting-started.md)). **Grade** stays at the top right.

There is no account to create and nothing to sign in to. Nothing is sent over the internet.

## Uninstall
Use **Settings → Apps → Installed apps → Enterprise IT Simulator → Uninstall**, or **Start → Enterprise IT Simulator → Uninstall**. Lab files you saved (`*.eits.json`, by default in your Documents folder) are not removed.

## If an upgrade fails
See [If an upgrade fails](upgrade-recovery.md): save your labs first, uninstall, set aside any leftover app folder without deleting it, and install again.

## Build it yourself
See [developer/building.md](developer/building.md).
