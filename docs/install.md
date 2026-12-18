# Install, first launch and uninstall

This page covers installing EITS on Windows, what you see the first time it opens, and how to remove it.

## Requirements
- Windows x64. The release installers were verified on Windows 11 x64; Windows 10 was not verified for these builds.
- No administrator rights, no .NET download and no virtualization are needed. The installer contains everything.

## Install
Use [EITS 1.0.0 stable](https://github.com/deroyyoung/EITS/releases/tag/v1.0.0) for regular use, or [EITS 1.1 preview.1](https://github.com/deroyyoung/EITS/releases/tag/v1.1.0-preview.1) to try preview features. In-place upgrades are not supported. Back up your lab files and settings before replacing a build; see [upgrade recovery](upgrade-recovery.md).

1. Download `EITS-Setup-<version>-x64.exe` and `SHA256SUMS.txt` from the same release. If you are testing a CI build instead, use both files from one **Windows installer smoke** Actions artifact. Do not mix releases or runs.
2. The installer is **unsigned**, so Windows SmartScreen may warn you. Before running it, compare its SHA-256 with the checksum for that filename. In PowerShell:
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

There is no EITS account to create. Simulated sign-ins and lab network traffic stay inside the app.

## Uninstall
Use **Settings → Apps → Installed apps → Enterprise IT Simulator → Uninstall**, or **Start → Enterprise IT Simulator → Uninstall**. Lab files you saved (`*.eits.json`, by default in your Documents folder) are not removed.

## If an upgrade fails
See [If an upgrade fails](upgrade-recovery.md): save your labs first, uninstall, set aside any leftover app folder without deleting it, and install again.

## Build it yourself
See [developer/building.md](developer/building.md).
