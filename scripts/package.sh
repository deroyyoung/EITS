#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
repo="$PWD"
dest="$repo/artifacts"
project=src/Eits.Desktop/Eits.Desktop.csproj
version="$(dotnet msbuild "$project" -nologo -getProperty:Version)"
file_version="$(dotnet msbuild "$project" -nologo -getProperty:FileVersion)"
if [[ ! "$version" =~ ^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)(-[0-9A-Za-z-]+(\.[0-9A-Za-z-]+)*)?$ ||
      ! "$file_version" =~ ^[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+$ ]]; then
  printf 'Invalid product or numeric file version: %s / %s\n' "$version" "$file_version" >&2
  exit 1
fi
mkdir -p "$dest"
rm -rf "$dest/win-x64"
dotnet run -c Release --project tests/Eits.Tests
dotnet publish src/Eits.Desktop -c Release -r win-x64 --self-contained true \
  -p:DebugType=None -p:DebugSymbols=false -o "$dest/win-x64"
python3 scripts/make-uninstall-manifest.py "$dest/win-x64" "$dest/uninstall.nsh"
"${MAKENSIS:-makensis}" -V3 "-DPUBLISH_DIR=$dest/win-x64" \
  "-DSETUP_EXE=$dest/EITS-Setup-${version}-x64.exe" "-DUNINSTALL_FILES=$dest/uninstall.nsh" \
  "-DPRODUCT_VERSION=$version" "-DNUMERIC_FILE_VERSION=$file_version" installer/EITS.nsi
