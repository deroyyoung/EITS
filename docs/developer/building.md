# Building, testing and packaging

## Prerequisites
- [**Microsoft .NET 10 LTS SDK**](https://dotnet.microsoft.com/en-us/download/dotnet/10.0). Install the exact SDK in [`global.json`](../../global.json); local builds and Windows CI use the same pin.
- The core library and tests run on Windows, Linux or macOS. The WPF desktop app (`net10.0-windows`, `EnableWindowsTargeting`) **compiles** on Linux but only **runs** on Windows.
- For packaging: Bash, Python 3 and NSIS 3 (`makensis`), or PowerShell on Windows.

## Get the source
Clone the repository, or restore a release source bundle:
```bash
git clone EITS-0.1.0-source.bundle EITS
cd EITS
```

## Test and build
```bash
dotnet run --project tests/Eits.Tests -c Release   # acceptance tests; non-zero exit on failure
dotnet build EITS.sln -c Release                   # whole solution, warnings are errors
dotnet run --project src/Eits.Desktop -c Release   # run the app (Windows only)
```
The test runner is a plain console program (`tests/Eits.Tests/Program.cs`) that prints `PASS`/`FAIL` per scenario and a total.

### WPF startup smoke
`EITS.exe --smoke` starts the real main window, drives toolbar buttons, the inspector, every device workspace, the study window, Lab Builder and tickets through their handlers, then exits with 0 (pass) or 1 (failure, details on stderr). It does not prove mouse, drag-and-drop or DPI behaviour. The smoke code lives in the `Smoke…` methods of `MainWindow.xaml.cs` and each window.

## Package the installer
### Bash (Linux or Windows with Git Bash)
```bash
scripts/package.sh
```
Runs the tests, publishes a self-contained `win-x64` build to `artifacts/win-x64`, writes the uninstall manifest with `scripts/make-uninstall-manifest.py`, and compiles `installer/EITS.nsi` into `artifacts/EITS-Setup-<version>-x64.exe`. The workflow and local script both get the product and four-part Windows file versions from the evaluated Desktop project. Set `MAKENSIS` to override the NSIS path. To list files an older build shipped that this build no longer does (they survive an in-place upgrade), run `python3 scripts/compare-publish-manifests.py OLD NEW` on the two publish folders or uninstall manifests; see [tests/manifest-diff](../../tests/manifest-diff/README.md).

The installer is per-user (`RequestExecutionLevel user`), installs to `%LOCALAPPDATA%\Programs\EITS`, creates **Start → Enterprise IT Simulator** shortcuts (app and uninstall), and registers an uninstall entry under `HKCU`. It is unsigned.

## Verify on Windows
> These scripts really install and uninstall EITS. Use a **disposable Windows VM**, not your everyday account.

- `scripts/Verify-Windows.ps1 -SetupPath <installer>` — refuses to run if `%LOCALAPPDATA%\Programs\EITS` exists, installs silently, runs `EITS.exe --smoke`, uninstalls, and checks the executable is gone.
- `scripts/Verify-WindowsUpgrade.ps1` — upgrade check between two pre-supplied installers with independently known SHA-256 digests, a sample lab and the `-DisposableWindowsProfile` switch. See [update-verification.md](update-verification.md). Not run by CI.

## Continuous integration
`.github/workflows/windows-smoke.yml` (**Windows installer smoke**) runs only on manual dispatch on `windows-2025`: tests, Release build, publish, NSIS packaging (installs NSIS 3.11 with Chocolatey if missing), `Verify-Windows.ps1`, an installer hash check before/after verification, and uploads one artifact that contains both the installer and `SHA256SUMS.txt` for 3 days. Anyone installing from CI should take both files from that same run.

## Local Windows smoke script (proposed, not on main)
A standalone script that mirrors the CI job locally, `scripts/Run-WindowsSmoke.ps1` with `scripts/WINDOWS-SMOKE.md`, is under review on branch `tofu/windows-smoke-script` (patch `0001-Add-standalone-Windows-smoke-test-script-and-doc.patch`). It is not merged and has not yet been run on Windows. Review feedback requested a fresh output folder per run, an end-of-run source check, and disposable-VM-only instructions. Document it here once it lands.
