# Release version audit

**Status:** an audit for [#74](https://github.com/deroyyoung/EITS/issues/74). It is docs only and changes no version. It inventories every place the app, installer and documentation get a version from on `main` at `47b6ad2`, lists the mismatches, and proposes one source of truth. [`scripts/check-release-version.py`](../../scripts/check-release-version.py) checks it (fixtures and usage in [`tests/release-version`](../../tests/release-version/README.md)); the version bump and packaging changes are later work.

**Update (shared product version):** the first step of the proposal below is in place. `Directory.Build.props` now sets `VersionPrefix 0.1.0`, an empty `VersionSuffix`, `AssemblyVersion 0.1.0.0` and `FileVersion 0.1.0.0` for every project, and `Eits.Desktop.csproj` no longer sets `<Version>`. `Eits.Core.dll` now reports 0.1.0 like `EITS.dll` (mismatch 1 below is fixed), and the app's own version metadata is unchanged. The version wasn't bumped. The title label, NSIS, `package.sh`, the workflow and the docs still use literal `0.1.0`, which now matches. Moving them to the single source is later work. The test `shared product version` checks the compiled values.

Method:
- Searched the repository for version strings.
- Built `EITS.sln -c Release` on Linux with .NET SDK 8.0.415.
- Read the built assemblies' version attributes with `System.Reflection.Metadata`.
- Queried MSBuild with `dotnet msbuild -getProperty:Version`.

No installer was built (that needs NSIS on Windows) and no workflow was run.

## Inventory

| # | Location | What it sets or shows | Value on `main` | How it is set |
| --- | --- | --- | --- | --- |
| 1 | `src/Eits.Desktop/Eits.Desktop.csproj` | `<Version>` for the app | `0.1.0` | Hard-coded |
| 2 | Built `EITS.dll` | AssemblyVersion / FileVersion / InformationalVersion | `0.1.0.0` / `0.1.0.0` / `0.1.0+47b6ad2ba67283507dfdca4d0d6e0d18faea03b6` | Derived by the SDK from #1. The SDK appends the full source commit from git (SourceLink) when building from a checkout. |
| 3 | `src/Eits.Core/Eits.Core.csproj` | `<Version>` for the engine | **not set**, so the SDK default `1.0.0` | — |
| 4 | Built `Eits.Core.dll` | AssemblyVersion / FileVersion / InformationalVersion | `1.0.0.0` / `1.0.0.0` / `1.0.0+47b6ad2…` | SDK defaults |
| 5 | `src/Eits.Desktop/MainWindow.xaml.cs:396` | Title bar label `… • v0.1.0` | `v0.1.0` | Hard-coded string, not read from the assembly |
| 6 | (none) | About window | — | **No About window exists**; #74 asks About to show the product version |
| 7 | `installer/EITS.nsi` lines 22–26 | Setup.exe `VIProductVersion`, `ProductVersion`, `FileVersion` | `0.1.0.0`, `0.1.0`, `0.1.0.0` | Hard-coded |
| 8 | `installer/EITS.nsi` line 68 | Apps & features `DisplayVersion` (HKCU uninstall key) | `0.1.0` | Hard-coded |
| 9 | `scripts/package.sh` | Installer filename `EITS-Setup-0.1.0-x64.exe` | `0.1.0` | Hard-coded |
| 10 | `.github/workflows/windows-smoke.yml` lines 32, 48, 60 | Installer filename, hashed and uploaded | `EITS-Setup-0.1.0-x64.exe` (3 times) | Hard-coded |
| 11 | `.github/workflows/windows-smoke.yml` artifact name | Build identity | `EITS-windows-x64-${{ github.sha }}-${{ github.run_attempt }}` | Commit from the workflow; no product version |
| 12 | `README.md` lines 1 and 41 | Title and "Version 0.1.0 is an MVP" | `0.1.0` | Hard-coded |
| 13 | `docs/install.md` lines 12 and 20 | Installer filename and `Get-FileHash` example | `0.1.0` | Hard-coded |
| 14 | `docs/developer/building.md` lines 11 and 31 | Source bundle and installer names | `0.1.0` | Hard-coded |
| 15 | `docs/README.md` line 40 | "EITS 0.1.0 as of commit `c6a12cd`" | `0.1.0`, `c6a12cd` | Hard-coded |
| 16 | `docs/PROGRESS.md` line 3 | Milestone heading `v0.1.0: simulator MVP` | `0.1.0` | Hard-coded (history; fine to keep) |
| 17 | `src/Eits.Core/UpdateVerification.cs` `ParseVersion` | Versions accepted in update manifests and upgrade notices | Exactly three numeric parts | Code rule |
| 18 | `src/Eits.Core/Persistence.cs` `CurrentSchema` (on #131) / `SchemaVersion` | Lab file schema | integer `1` | Separate by design (#74). **Not** the product version. |
| 19 | `src/Eits.Core/FirstRunTour.cs` `Version` | Tour revision | integer `1` | Separate by design. Not the product version. |
| 20 | Release notes | — | **none in the repository** | #74 asks the packaging build to feed them |
| 21 | Git tags | Release tags | none checked here | #74 asks tag and product version to agree |

## Concrete mismatches

1. **Engine and app disagree.** `EITS.dll` says 0.1.0, `Eits.Core.dll` says 1.0.0 (#1–#4). Anyone reading the Core file properties or a crash report sees "1.0.0" for a 0.1.0 product.
2. **Seven hand-typed copies of `0.1.0`** have to change together for a release, and nothing checks that they do:
   - the csproj (#1);
   - the title label (#5);
   - the NSIS version info (#7);
   - the registry `DisplayVersion` (#8);
   - `package.sh` (#9);
   - the workflow, three times (#10).

   A missed one gives an installer named or labelled as one version that installs another.
3. **The title label ignores the assembly** (#5). Even a correct csproj bump leaves the window saying `v0.1.0`.
4. **No About window** (#6), so there is nowhere in the app that shows the exact build or commit a tester is running.
5. **Commit metadata is in the assembly but nowhere a learner or tester can see it.** `InformationalVersion` carries `+<full sha>` (#2), but neither the UI, Setup.exe properties, the registry entry nor `SHA256SUMS.txt` include it. The workflow artifact name has the commit but not the version (#11), and the installer filename has the version but not the commit.
6. **The planned prerelease versions would be rejected by the updater.** #74 plans `1.0.0-beta.1` → `1.0.0-rc.1` → `1.0.0`, but `UpdateVerification.ParseVersion` (#17) accepts only `N.N.N`. Manifests and upgrade notices for a beta or RC fail as "Use a three-part installed version" or "Update version must be newer…". Also, NSIS `VIProductVersion` and Windows FileVersion must be four numeric parts, so a prerelease needs a separate numeric mapping (for example `1.0.0.1` for beta.1).
7. **The docs' commit pin is stale.** `docs/README.md` says the docs describe 0.1.0 "as of commit `c6a12cd`" (#15), but `main` is `47b6ad2`.
8. **No release notes or tag check exists** (#20, #21), so there is nothing to compare a tag with.

Not mismatches, but worth recording:
- The lab schema and tour versions (#18, #19) are integers on purpose and must stay independent of the product version.
- `PROGRESS.md`'s `v0.1.0` heading is history.

## Proposed single source of truth

**One property in `Directory.Build.props`**, so every project (Core, Desktop, Tests) inherits it:

```xml
<PropertyGroup>
  <!-- The product version: SemVer 2.0 without build metadata. Change only here. -->
  <VersionPrefix>0.1.0</VersionPrefix>
  <VersionSuffix></VersionSuffix>               <!-- e.g. beta.1, rc.1; empty for a final release -->
  <AssemblyVersion>0.1.0.0</AssemblyVersion>    <!-- deliberate compatibility choice, changed on purpose only -->
  <FileVersion>0.1.0.0</FileVersion>            <!-- numeric Windows/NSIS mapping of the product version -->
</PropertyGroup>
```

Everything else reads from it:

| Consumer | How it would read the version |
| --- | --- |
| Assemblies (#2, #4) | SDK: `Version` = `VersionPrefix[-VersionSuffix]`. `InformationalVersion` keeps the SDK's `+<full sha>`. Remove `<Version>` from `Eits.Desktop.csproj`. |
| Title label and a future About (#5, #6) | `AssemblyInformationalVersionAttribute` at runtime. Show `0.1.0` plus the short commit. |
| `package.sh` and the workflow (#9, #10) | `dotnet msbuild src/Eits.Desktop -getProperty:Version -getProperty:FileVersion`. This works on SDK 8 for `Version` (checked: it prints `0.1.0`). `FileVersion` and `InformationalVersion` are computed during the build, so set `FileVersion` explicitly as above, or read it from the built assembly. Pass both to `makensis` as `-DVERSION=` / `-DFILE_VERSION=`. |
| NSIS (#7, #8) | `VIProductVersion "${FILE_VERSION}"`, `ProductVersion "${VERSION}"`, `DisplayVersion "${VERSION}"`, with `!ifndef VERSION !error` like the existing defines |
| Installer filename (#9, #10, #13) | `EITS-Setup-${VERSION}-x64.exe` |
| Commit stamp (#5) | The workflow writes `version` and `commit` next to `SHA256SUMS.txt`, from `InformationalVersion` and `github.sha`. The guard checks they agree. |
| Release notes and tags (#20, #21) | Notes file named by version. A tag `v${VERSION}` must equal the product version (item 9's validator). |
| Docs (#12–#15) | Keep prose versions, but have the item 9 validator compare them with the property. Update `docs/README.md`'s commit pin at release time. |
| Updater (#17) | Before the first beta, extend `ParseVersion` to SemVer prereleases with SemVer precedence. This is a Core change for a separate PR, out of scope here. |

Why `Directory.Build.props`:
- MSBuild and the SDK already read it.
- `dotnet msbuild -getProperty` can query it without building.
- It keeps Core and Desktop identical.
- No new tool or dependency is needed.

## What this audit did not do
- No version bump, no edits to the csproj, NSIS, `package.sh`, workflow, UI or Core.
- No installer build, Windows run or hosted workflow run.
