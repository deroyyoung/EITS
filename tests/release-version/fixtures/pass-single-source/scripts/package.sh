version="$(dotnet msbuild src/Eits.Desktop -getProperty:Version)"
"${MAKENSIS:-makensis}" -V3 "-DVERSION=$version" "-DSETUP_EXE=$dest/EITS-Setup-${version}-x64.exe" installer/EITS.nsi
