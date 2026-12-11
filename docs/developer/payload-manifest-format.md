# Read-only payload manifest format (baseline and target)

**Status:** specification for build-time baseline and target payload manifests (read-only design; no installer changes).

## 1. Purpose and trust boundary

A payload manifest is the **only** source of ownership authority for upgrade cleanup. It is generated at build time from the exact `win-x64` publish directory (and the installed `Uninstall.exe` from the same build), reviewed, and embedded into the trusted target installer binary. Pathnames alone — including `Uninstall.exe` — never grant ownership.

## 2. JSON schema (`schema_version: 1`)

```json
{
  "schema_version": 1,
  "release_id": "0.1.0-net8-06f00aa",
  "baseline_kind": "internal_test_baseline",
  "source_sha": "06f00aae918693aa073291735ab1668d50433201",
  "sdk_version": "8.0.428",
  "target_framework": "net8.0-windows",
  "runtime_identifier": "win-x64",
  "installer_sha256": "e6c4c408c4ff054f22b191b0fb8e95f5a7bb55a43b34d120f8417f7c741eabd9",
  "uninstaller_evidence": {
    "relative_path": "Uninstall.exe",
    "sha256": "<64-char-lowercase-hex>",
    "size_bytes": 73133
  },
  "controlled_directories": [
    "de",
    "fr",
    "zh-Hans"
  ],
  "files": {
    "EITS.exe": {
      "sha256": "<64-char-lowercase-hex>",
      "size_bytes": 152064
    },
    "de/System.Windows.Forms.resources.dll": {
      "sha256": "<64-char-lowercase-hex>",
      "size_bytes": 68096
    }
  }
}
```

## 3. Field rules

| Field | Type | Rules |
| --- | --- | --- |
| `schema_version` | integer | Must be `1`. Unknown versions are rejected. |
| `release_id` | string | Non-empty identifier (`[A-Za-z0-9._-]+`). Unique across embedded manifests. |
| `baseline_kind` | string | One of `"published_release"`, `"internal_test_baseline"`, `"synthetic_fixture"`. Public 1.0 installers may embed only `"published_release"`. |
| `source_sha` | string | Exact 40-character lowercase hex Git commit SHA. |
| `sdk_version` | string | Exact `.NET` SDK version from the build (e.g., `"8.0.428"` or `"10.0.405"`). |
| `target_framework` | string | Non-empty TFM (e.g., `"net8.0-windows"` or `"net10.0-windows"`). |
| `runtime_identifier` | string | Must be `"win-x64"`. |
| `installer_sha256` | string or `null` | 64-char lowercase hex SHA-256 of the exact same-build `EITS-Setup-*.exe`. **Required** (non-null) for `"published_release"` and `"internal_test_baseline"`; `null` allowed only for `"synthetic_fixture"`. |
| `uninstaller_evidence` | object or `null` | Evidence for the build's generated `Uninstall.exe`: `{ "relative_path": "Uninstall.exe", "sha256": "<64-hex>", "size_bytes": <int >= 0> }`. **Required** for `"published_release"` and `"internal_test_baseline"`. Never inferred by pathname alone. |
| `controlled_directories` | array of strings | Sorted list of normalized relative directories owned by the payload. Must equal the exact set of ancestor directories of `files` (excluding `.`). Only these directories may ever be considered for non-recursive empty-directory removal. |
| `files` | object | Non-empty map of normalized relative path → `{ "sha256": "<64-hex>", "size_bytes": <int >= 0> }`. Must **not** contain `Uninstall.exe` (any case). |

## 4. Path and identity validation rules

All paths in `files` and `controlled_directories` are validated using the exact rules in `scripts/compare-publish-manifests.py`:
- Relative paths with `/` separators only; no leading/trailing whitespace, no `.` root, no `..`, no absolute/drive/UNC paths, no NTFS alternate streams (`:`), no wildcards (`*`, `?`), no control or forbidden Windows characters, no trailing dot/space segments, no unpaired surrogates, no reserved Windows device names (`CON`, `NUL`, `COM0`–`COM9`, `LPT0`–`LPT9`, etc.).
- **No duplicate folded identities:** no two paths in `files` (or in `controlled_directories`) may collide under ASCII case folding.
- **No ambiguous Unicode or 8.3 short names:** reject non-ASCII case pairs (`Ärger`/`ärger`), NFC/NFD pairs (`café`/`cafe\u0301`), and 8.3 short-name shapes (`PROGRA~1`, `EITSSE~2.DLL`) across both files and directories.
- **No file/directory collisions:** no path may appear as both a file and a directory (or ancestor of a file), and `Uninstall.exe` may not collide with any directory.
- **Canonical serialization:** UTF-8 without BOM, `sort_keys=True` for `files`, sorted `controlled_directories`, trailing newline.
