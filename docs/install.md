# Install, first launch and uninstall

This page covers installing EITS on Windows, what you see the first time it opens, and how to remove it.

## Requirements
- Windows 10 or 11, 64-bit (x64).
- No administrator rights, no .NET download and no virtualization are needed. The installer contains everything.

## Install
1. Download the release and unzip it. It contains **EITS-Setup-0.1.0-x64.exe** and a SHA-256 checksum.
2. The installer is **unsigned**, so Windows SmartScreen may warn you. Before running it, compare the file's SHA-256 with the published checksum. In PowerShell:
   ```powershell
   Get-FileHash .\EITS-Setup-0.1.0-x64.exe -Algorithm SHA256
   ```
   Only continue if the hash matches. Follow your organization's policies and do not turn off security features.
3. Run the installer. It installs for your user account only, into `%LOCALAPPDATA%\Programs\EITS`.
4. Open **Start → Enterprise IT Simulator → Enterprise IT Simulator** (the installer creates a Start menu folder with the app and an Uninstall shortcut).

![TODO screenshot: Start menu entry for Enterprise IT Simulator](images/install-start-menu.png)

## First launch
EITS opens with the **Sales onboarding** lab already loaded. Its instructions are in the **Practice lab** tab at the bottom of the window. This lab needs Active Directory knowledge, so if you are new, go straight to [Tutorial 00: Getting started](tutorials/00-getting-started.md), which uses the simpler **Routing lab**.

There is no account to create and nothing to sign in to. Nothing is sent over the internet.

## Uninstall
Use **Settings → Apps → Installed apps → Enterprise IT Simulator → Uninstall**, or **Start → Enterprise IT Simulator → Uninstall**. Lab files you saved (`*.eits.json`, by default in your Documents folder) are not removed.

## Build it yourself
See [developer/building.md](developer/building.md).
