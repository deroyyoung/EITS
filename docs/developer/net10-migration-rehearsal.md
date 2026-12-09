# .NET 10 migration rehearsal (#74)

Status: **rehearsal only**. Nothing in this branch changes a project file, the
workflow or the installer. It records what a move from .NET 8 to .NET 10 touches,
what a local Linux build showed, and the order to cut over in.

Baseline: `main` at `47b6ad2`.

## 1. Dependency inventory

| Area | Where | Today | Change for .NET 10 |
| --- | --- | --- | --- |
| Core library TFM | `src/Eits.Core/Eits.Core.csproj` | `net8.0` | `net10.0` |
| Desktop TFM | `src/Eits.Desktop/Eits.Desktop.csproj` | `net8.0-windows`, `UseWPF`, `EnableWindowsTargeting` | `net10.0-windows` |
| Test runner TFM | `tests/Eits.Tests/Eits.Tests.csproj` | `net8.0` (console `Exe`) | `net10.0` |
| NuGet packages | all projects | none (no `PackageReference`) | none |
| SDK pin | repo root | no `global.json` | add one (see cutover) |
| CI SDK | `.github/workflows/windows-smoke.yml` "Set up .NET 8" | `dotnet-version: 8.0.428` | a Microsoft 10.0.1xx SDK — **workflow owner's change, not made here** |
| Developer docs | `docs/developer/building.md` lines 4–5 | ".NET 8 SDK 8.0.428", `net8.0-windows` | .NET 10 SDK and TFM |
| Architecture doc | `docs/developer/architecture.md` lines 5–6 | `net8.0`, `net8.0-windows` | `net10.0`, `net10.0-windows` |
| Publish | `scripts/package.sh`, workflow | `-r win-x64 --self-contained` | unchanged; the runtime is bundled, so users install nothing |
| Installer | `installer/EITS.nsi` | Windows 10 x64 minimum (`AtLeastWin10`), `SetOverwrite on`, `File /r`, manifest-driven uninstall | minimum to confirm before cutover; see blockers B2 and B5 |
| Uninstall manifest | `scripts/make-uninstall-manifest.py` | generated from the publish folder | regenerated automatically; no code change |
| Update verification | `UpdateVerification` | expects architecture `win-x64` | unchanged |

No source changes were needed in this rehearsal: the build reported no errors or warnings.

### The exact project-file change

```diff
-<TargetFramework>net8.0</TargetFramework>            <!-- Eits.Core, Eits.Tests -->
+<TargetFramework>net10.0</TargetFramework>
-<TargetFramework>net8.0-windows</TargetFramework>    <!-- Eits.Desktop -->
+<TargetFramework>net10.0-windows</TargetFramework>
```

## 2. Local rehearsal results (Linux container)

| Step | .NET 8 (SDK 8.0.415, Microsoft build) | .NET 10 (SDK 10.0.115, Ubuntu source build) |
| --- | --- | --- |
| `dotnet build EITS.sln -c Release --no-incremental` | 0 warnings, 0 errors | 0 warnings, 0 errors |
| `dotnet run --project tests/Eits.Tests -c Release` | 135/135, runtime 8.0.21 | 135/135, runtime 10.0.15 |
| `dotnet publish src/Eits.Desktop -c Release -r win-x64 --self-contained` | 256 files, 162 MB | 257 files, 142 MB |
| Generated uninstall manifest | 477 lines | 413 lines |
| SDK 8 building the `net10.0` TFMs | — | fails with `NETSDK1045` (expected; SDK 10 is required) |

The .NET 10 publish took `Microsoft.NETCore.App` and `Microsoft.WindowsDesktop.App`
10.0.15 from the NuGet `win-x64` runtime packs (`includedFrameworks` in
`EITS.runtimeconfig.json`).

Publish-folder differences, .NET 8 → .NET 10:

- **Gone:** `Microsoft.VisualBasic.Forms`, `System.Design`,
  `System.Drawing.Design`, `System.Windows.Forms`, `.Design`,
  `.Design.Editors`, `.Primitives`, `WindowsFormsIntegration`, and their 65
  localized `*.resources.dll` files. In .NET 10, a WPF-only app no longer
  carries the WinForms assemblies.
- **New:** `PresentationFramework.Fluent`, `System.Formats.Nrbf`,
  `System.IO.Pipelines`, `System.Linq.AsyncEnumerable`,
  `System.Net.ServerSentEvents`, `System.Private.Windows.Core`,
  `System.Private.Windows.GdiPlus`, `System.Windows.Primitives`, `clrgcexp.dll`.
- **Renamed:** `mscordaccore_amd64_amd64_8.0.*.dll` becomes
  `mscordaccore_amd64_amd64_10.0.*.dll`.

## 3. Blockers

- **B1 — CI SDK.** The Windows workflow pins 8.0.428, and SDK 8 cannot build
  `net10.0` (`NETSDK1045`). The workflow must move to a Microsoft .NET 10 SDK in
  the same change as the TFMs. This rehearsal makes **no workflow change**; that
  is for the workflow owner.
- **B2 — The installer leaves .NET 8 files behind on upgrade.** `EITS.nsi`
  overwrites in place (`SetOverwrite on`, `File /r`) and never removes files the
  new build doesn't ship. The uninstaller deletes only the files in the *new*
  manifest. After a 0.1.0 (.NET 8) install is upgraded to a .NET 10 build:
  - **74** stale .NET 8 files stay behind: 9 in `$INSTDIR` itself (the
    WinForms assemblies listed above and the old `mscordaccore_*`), plus 65
    WinForms satellite resource DLLs across 13 culture folders (`cs`, `de`,
    `es`, `fr`, `it`, `ja`, `ko`, `pl`, `pt-BR`, `ru`, `tr`, `zh-Hans`,
    `zh-Hant`);
  - `EITS.deps.json` doesn't list them; the effect on a native upgrade and launch was not tested;
  - on uninstall, `RMDir "$INSTDIR"` fails because the folder isn't empty, so
    the install folder, and those culture folders, are left behind.

  To fix it, either delete the previous version's manifest files before
  `File /r`, or keep the old manifest and remove its leftovers on install. Both
  are installer changes for Windows QA.
- **B3 — The upgrade check wouldn't catch B2.** After uninstall,
  `scripts/Verify-WindowsUpgrade.ps1` (lines 102–106) checks only `EITS.exe`,
  the registry key and the shortcuts. It should also assert that `$INSTDIR` is
  gone, or list any files left in it.
- **B4 — Toolchain provenance.** The .NET 10 results above come from Ubuntu's
  source-built SDK, not Microsoft's. The runtime packs came from NuGet, but we did
  not establish byte-for-byte equivalence. Re-run the checks using Microsoft's SDK.
- **B5 — Native validation not done.** No Windows run was made: no WPF launch,
  no rendering check, and no clean-VM install or upgrade with the
  self-contained installer. A Linux build proves only that it compiles and the
  Core tests pass. Validate the proposed Windows minimum against [Microsoft's supported Windows versions](https://learn.microsoft.com/en-us/dotnet/core/install/windows#supported-versions); don't assume the existing installer gate establishes runtime support.
- **B6 — Docs.** Update `building.md` and `architecture.md` in the same change
  (inventory rows above).

## 4. Cutover steps (in order)

1. Add `global.json` pinning the Microsoft .NET 10 SDK version and setting CI to use the same version. Choose a strict roll-forward policy if reproducibility requires an exact match.
2. Change the three TFMs (diff above). No source changes are expected.
3. Update `building.md` (SDK requirement, TFM) and `architecture.md`.
4. Workflow owner: switch "Set up .NET 8" to the same .NET 10 SDK as
   `global.json` (B1).
5. Installer: remove the previous version's files on upgrade (B2), and extend
   `Verify-WindowsUpgrade.ps1` to fail when `$INSTDIR` remains after uninstall
   (B3).
6. Build and package on Windows with the Microsoft SDK. Run the full test suite,
   `Verify-Windows.ps1`, then `Verify-WindowsUpgrade.ps1` from a 0.1.0 install
   on a clean VM (B4, B5).
7. Smoke-test the WPF app by hand: open labs, the inspector, the canvas,
   save/reload, and the update check.
8. Bump the release version per the release-version audit, then merge after
   review.

## 5. Reproducing locally

```bash
git switch -c net10-try
sed -i 's/net8\.0/net10.0/' src/Eits.Core/Eits.Core.csproj src/Eits.Desktop/Eits.Desktop.csproj tests/Eits.Tests/Eits.Tests.csproj
dotnet --version   # must be 10.0.x
dotnet build EITS.sln -c Release --no-incremental
dotnet run --project tests/Eits.Tests -c Release
dotnet publish src/Eits.Desktop -c Release -r win-x64 --self-contained -o out/net10
```

Throw the branch away afterwards. The simulator stays offline throughout: none
of these steps runs the app or sends any network traffic, apart from the NuGet
restore of the runtime packs.
