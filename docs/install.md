# Install, first launch and uninstall

This page covers installing EITS on Windows, what you see the first time it opens, and how to remove it.

## Requirements
- Windows 10 or 11, 64-bit (x64).
- No administrator rights, no .NET download and no virtualization are needed. The installer contains everything.

## Install
The supported Windows installer comes from a completed **Windows installer smoke** GitHub Actions run on the `main` branch (workflow `.github/workflows/windows-smoke.yml`). That run builds, tests, packages and verifies the installer, then uploads **one artifact** that contains both of these files:

- `EITS-Setup-0.1.0-x64.exe`
- `SHA256SUMS.txt`

Download both files from **that same run**. Do not use an installer from one run with a checksum from another run, and do not compare against a checksum published somewhere else. Recorded run IDs in [PROGRESS.md](PROGRESS.md) are verification history; artifacts from those runs expire, so always take the installer and `SHA256SUMS.txt` together from one trusted run you can still download.

1. From the trusted run, download the artifact and unzip it so the installer and `SHA256SUMS.txt` are in the same folder.
2. The installer is **unsigned**, so Windows SmartScreen may warn you. Before running it, compare the file's SHA-256 with `SHA256SUMS.txt` from that same artifact. In PowerShell:
   ```powershell
   Get-FileHash .\EITS-Setup-0.1.0-x64.exe -Algorithm SHA256
   Get-Content .\SHA256SUMS.txt
   ```
   Only continue if the hash matches. Follow your organization's policies and do not turn off security features.
3. Run the installer. It installs for your user account only, into `%LOCALAPPDATA%\Programs\EITS`.
4. Open **Start → Enterprise IT Simulator → Enterprise IT Simulator** (the installer creates a Start menu folder with the app and an Uninstall shortcut).

> **Screenshot placeholder (to be captured after the UI redesign):** Start menu entry for Enterprise IT Simulator.

## First launch
EITS opens with the **Sales onboarding** lab already loaded. Its instructions are in the **Practice lab** tab at the bottom of the window. This lab needs Active Directory knowledge, so if you are new, open **Help → Tutorials → Getting started: your first lab** in the app (or the copy in [Tutorial 00: Getting started](tutorials/00-getting-started.md) if you have this repository). It uses the simpler **Routing lab**.

There is no account to create and nothing to sign in to. Nothing is sent over the internet.

## Uninstall
Use **Settings → Apps → Installed apps → Enterprise IT Simulator → Uninstall**, or **Start → Enterprise IT Simulator → Uninstall**. Lab files you saved (`*.eits.json`, by default in your Documents folder) are not removed.

## Build it yourself
See [developer/building.md](developer/building.md).
