#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
repo="$PWD"
dest="$repo/artifacts"
mkdir -p "$dest"
rm -rf "$dest/win-x64"
dotnet run -c Release --project tests/Eits.Tests
dotnet publish src/Eits.Desktop -c Release -r win-x64 --self-contained true \
  -p:DebugType=None -p:DebugSymbols=false -o "$dest/win-x64"
python3 scripts/make-uninstall-manifest.py "$dest/win-x64" "$dest/uninstall.nsh"
"${MAKENSIS:-makensis}" -V3 "-DPUBLISH_DIR=$dest/win-x64" \
  "-DSETUP_EXE=$dest/EITS-Setup-0.1.0-x64.exe" "-DUNINSTALL_FILES=$dest/uninstall.nsh" installer/EITS.nsi
