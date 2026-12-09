!ifndef VERSION
  !error "Set VERSION to the product version."
!endif
!ifndef FILE_VERSION
  !error "Set FILE_VERSION to the numeric file version."
!endif
VIProductVersion "${FILE_VERSION}"
VIAddVersionKey "ProductVersion" "${VERSION}"
VIAddVersionKey "FileVersion" "${FILE_VERSION}"
  WriteRegStr HKCU "${APP_KEY}" "DisplayVersion" "${VERSION}"
