# Internal .NET 8 test baseline inventory

**Status:** read-only provenance inventory for QA and upgrade-cleanup design. **None of the builds listed below is a historically published public release.** As of `2026-12-11`, `gh release list` on `deroyyoung/EITS` returns zero GitHub Releases. Every archived .NET 8 artifact below is an **`internal_test_baseline`** (hosted CI smoke build) and must not be represented as a public release or embedded into a public 1.0 installer without explicit release-owner promotion and audit.

## 1. Primary internal .NET 8 test baseline (`06f00aa`)

| Field | Recorded value |
| --- | --- |
| **Baseline kind** | `internal_test_baseline` (not a public release) |
| **Source commit SHA** | `06f00aae918693aa073291735ab1668d50433201` |
| **Commit subject & date** | `Fix IPv4 startup smoke assertions and report native failures` (`2026-12-08 22:27:33 -0500`) |
| **Target frameworks** | `net8.0` (`Eits.Core`, `Eits.Tests`), `net8.0-windows` (`Eits.Desktop`, `Version=0.1.0`) |
| **Build workflow** | `Windows classroom UI batch` — run [`48228308999`](https://github.com/deroyyoung/EITS/actions/runs/48228308999) (workflow head `b25ef9796dcaa55fc705dd07a7eb7ad660a1e5ae`, completed `2026-12-09T04:27:43Z`, conclusion: `success`) |
| **SDK used** | Microsoft .NET SDK `8.0.428` on hosted `windows-latest` x64 |
| **Automated verification in run** | `135/135 passed` (`tests/Eits.Tests`), Release build, NSIS x64 package, `Verify-Windows.ps1` (install, WPF `--smoke`, uninstall) |
| **Artifact name & ID** | `EITS-windows-x64-06f00aae918693aa073291735ab1668d50433201-1` (Artifact ID `16248422436`, active/non-expired) |
| **Artifact zip size & SHA-256** | `49,720,992` bytes — `c1f1a30b4025a45a47d9ef9b1af5c52391dc6d395523dfd9f1c7b7487083a5c0` |
| **Installer file inside artifact** | `EITS-Setup-0.1.0-x64.exe` (`49,720,618` bytes) |
| **Installer SHA-256 (verified against `SHA256SUMS.txt`)** | `e6c4c408c4ff054f22b191b0fb8e95f5a7bb55a43b34d120f8417f7c741eabd9` |
| **Signing status** | Unsigned |

### What evidence is still missing for `06f00aa` (requires a Windows run)

Run `48228308999` uploaded only `EITS-Setup-0.1.0-x64.exe` and `SHA256SUMS.txt`. It did **not** upload the raw `win-x64` publish directory, `uninstall.nsh`, or the installed `Uninstall.exe` SHA-256. Therefore:

- **Do not** rebuild `06f00aa` and claim the rebuilt publish folder matches `e6c4c408...` (NSIS and `.NET` publish outputs can differ across rebuilds).
- **Windows-only step needed:** On a clean disposable Windows x64 VM, verify `EITS-Setup-0.1.0-x64.exe` against `e6c4c408c4ff054f22b191b0fb8e95f5a7bb55a43b34d120f8417f7c741eabd9`, run silent install (`/S`), record the exact relative paths + SHA-256 hashes of every file in `%LOCALAPPDATA%\Programs\EITS` (separating payload files from `Uninstall.exe`), and feed that list into the offline manifest builder/validator.

## 2. Other active archived internal .NET 8 CI artifacts (same Dec 9, 2026 batch)

All entries below are active (`expired: false`) hosted Windows `.NET 8` QA artifacts from `2026-12-09`, listed for completeness. Each is an `internal_test_baseline` (not a public release) and has the same Windows-only gap (installer + `SHA256SUMS.txt` only, no separate publish-folder archive):

| Run ID | Artifact name | Artifact ID | Zip SHA-256 | Notes |
| --- | --- | --- | --- | --- |
| `48206333677` | `EITS-windows-x64-7a3b546d74a8f29bf62b9fb6b91c9c74a3363cd1-1` | `16238931183` | `6fbc0d03d1678e1d3e5edccfbd5d26af16cca414a395d86c98d768b6a2da1231` | Combined routing Windows smoke |
| `48205757016` | `EITS-windows-x64-f16e95109e0565f658f9b60a14fbf297c712f90c-1` | `16238436047` | `bd4be5ef458031805082888fabb75d9372e95437e9005704120295dcc75b1204` | Static NAT candidate smoke |
| `48205290419` | `EITS-windows-x64-f1698ce844a7a6c1bbaadfe9932068e5949feaf5-1` | `16239595440` | `d57f7871390a1702e496c6b9387fdd6130035972a84a0c67707001869ccadeb4` | OSPF candidate smoke |
| `48200699611` | `EITS-windows-x64-a1996cddf70af1feeda7f0f0f75c0e19d964a56f-1` | `16235902170` | `e9ebfbb5aec72fed09928f81239ddf02b0120471b5149f56a55aae751b1db3b7` | DNS/DHCP integration smoke |
| `48200551814` | `EITS-windows-x64-86aeb8305325a6ebdb94568e209869a279be3924-1` | `16236735697` | `a60a634d9893b0346d44614923336db1cb175828715b21d55450315f2080554c` | DNS Manager New Host smoke |
| `48200333899` | `EITS-windows-x64-f5a6728022a83a1b8e2fcac339d874bccb64aae3-1` | `16234894882` | `8fce88afcf0aa89b3ca20f540be1aed1d2fbc9008a00dd1b00aac24d5d8df7ac` | DHCP lease display smoke |

**Recommendation:** Use **`06f00aa`** (run `48228308999`, installer SHA-256 `e6c4c408c4ff054f22b191b0fb8e95f5a7bb55a43b34d120f8417f7c741eabd9`) as the single primary internal .NET 8 test baseline for disposable-VM upgrade QA, because it is the most recent green .NET 8 classroom candidate and already cited in [`docs/qa/ui-release-acceptance.md`](../qa/ui-release-acceptance.md) and [`docs/qa/ui-redesign-traceability.md`](../qa/ui-redesign-traceability.md).

## 3. Historical public releases

- **Published releases on GitHub:** none (`0` releases as of `2026-12-11`).
- **Implication for 1.0:** Unless an earlier `.NET 8` installer was distributed outside GitHub Releases and archived with its `SHA256SUMS.txt` and installed payload hashes, the first public `.NET 10` release has **zero** `published_release` baselines to clean up in the field, while `06f00aa` remains the `internal_test_baseline` for proving upgrade cleanup in disposable Windows QA.
