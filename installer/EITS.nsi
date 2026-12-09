Unicode true
ManifestDPIAware true
!include "MUI2.nsh"
!include "x64.nsh"
!include "WinVer.nsh"
!ifndef PUBLISH_DIR
  !error "Set PUBLISH_DIR to the self-contained win-x64 publish directory."
!endif
!ifndef SETUP_EXE
  !error "Set SETUP_EXE to the desired output path."
!endif
!ifndef UNINSTALL_FILES
  !error "Set UNINSTALL_FILES to the generated NSIS manifest."
!endif
!ifndef PRODUCT_VERSION
  !error "Set PRODUCT_VERSION to the evaluated EITS product version."
!endif
!ifndef NUMERIC_FILE_VERSION
  !error "Set NUMERIC_FILE_VERSION to the evaluated four-part EITS file version."
!endif
!define PRODUCT "Enterprise IT Simulator"
!define APP_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\EITS"
Name "${PRODUCT}"
OutFile "${SETUP_EXE}"
InstallDir "$LOCALAPPDATA\Programs\EITS"
RequestExecutionLevel user
SetCompressor /SOLID lzma
VIProductVersion "${NUMERIC_FILE_VERSION}"
VIAddVersionKey "ProductName" "${PRODUCT}"
VIAddVersionKey "FileDescription" "Enterprise IT Simulator Setup"
VIAddVersionKey "ProductVersion" "${PRODUCT_VERSION}"
VIAddVersionKey "FileVersion" "${NUMERIC_FILE_VERSION}"
VIAddVersionKey "LegalCopyright" "EITS project"
!define MUI_ICON "../src/Eits.Desktop/Assets/eits.ico"
!define MUI_UNICON "../src/Eits.Desktop/Assets/eits.ico"
!define MUI_ABORTWARNING
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\EITS.exe"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"

Function .onInit
  SetShellVarContext current
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP "Enterprise IT Simulator requires 64-bit Windows." /SD IDOK
    SetErrorLevel 1
    Quit
  ${EndIf}
  ${IfNot} ${AtLeastWin10}
    MessageBox MB_ICONSTOP "Enterprise IT Simulator requires Windows 10 or later." /SD IDOK
    SetErrorLevel 1
    Quit
  ${EndIf}
FunctionEnd

Section "Enterprise IT Simulator"
  SetShellVarContext current
  SetOutPath "$INSTDIR"
  SetOverwrite on
  ; Use the build host's separator when MakeNSIS enumerates the payload.
  !ifdef NSIS_WIN32_MAKENSIS
    File /r "${PUBLISH_DIR}\*"
  !else
    File /r "${PUBLISH_DIR}/*"
  !endif
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateDirectory "$SMPROGRAMS\Enterprise IT Simulator"
  CreateShortCut "$SMPROGRAMS\Enterprise IT Simulator\Enterprise IT Simulator.lnk" "$INSTDIR\EITS.exe"
  CreateShortCut "$SMPROGRAMS\Enterprise IT Simulator\Uninstall.lnk" "$INSTDIR\Uninstall.exe"
  WriteRegStr HKCU "${APP_KEY}" "DisplayName" "${PRODUCT}"
  WriteRegStr HKCU "${APP_KEY}" "DisplayVersion" "${PRODUCT_VERSION}"
  WriteRegStr HKCU "${APP_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${APP_KEY}" "DisplayIcon" "$INSTDIR\EITS.exe"
  WriteRegStr HKCU "${APP_KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegDWORD HKCU "${APP_KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${APP_KEY}" "NoRepair" 1
SectionEnd

Section "Uninstall"
  SetShellVarContext current
  !include "${UNINSTALL_FILES}"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  Delete "$SMPROGRAMS\Enterprise IT Simulator\Enterprise IT Simulator.lnk"
  Delete "$SMPROGRAMS\Enterprise IT Simulator\Uninstall.lnk"
  RMDir "$SMPROGRAMS\Enterprise IT Simulator"
  DeleteRegKey HKCU "${APP_KEY}"
SectionEnd
