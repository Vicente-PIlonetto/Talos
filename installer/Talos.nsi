Unicode true
!include "MUI2.nsh"
!define APP_NAME "Talos"
!define APP_VERSION "0.1.0"
!define PUBLISH_DIR "..\src\Talos.App\bin\Release\net10.0-windows\win-x64\publish"
Name "${APP_NAME} ${APP_VERSION}"
OutFile "..\dist\TalosSetup.exe"
InstallDir "$PROGRAMFILES64\Talos"
InstallDirRegKey HKLM "Software\Talos" "InstallDir"
RequestExecutionLevel admin
Icon "..\src\Talos.App\Assets\talos.ico"
UninstallIcon "..\src\Talos.App\Assets\talos.ico"
VIProductVersion "0.1.0.0"
VIAddVersionKey "ProductName" "Talos"
VIAddVersionKey "FileDescription" "Gerenciador de impressão"
VIAddVersionKey "FileVersion" "0.1.0"
VIAddVersionKey "LegalCopyright" "Copyright 2026 Vicente"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "PortugueseBR"

Section "Talos" MainSection
  SetRegView 64
  SectionIn RO
  SetOutPath "$INSTDIR"
  File /r /x "*.pdb" "${PUBLISH_DIR}\*"
  WriteRegStr HKLM "Software\Talos" "InstallDir" "$INSTDIR"
  WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\Talos" "DisplayName" "Talos"
  WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\Talos" "DisplayVersion" "${APP_VERSION}"
  WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\Talos" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\Talos" "DisplayIcon" "$INSTDIR\Talos.exe"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateDirectory "$SMPROGRAMS\Talos"
  CreateShortcut "$SMPROGRAMS\Talos\Talos.lnk" "$INSTDIR\Talos.exe"
  CreateShortcut "$SMPROGRAMS\Talos\Desinstalar Talos.lnk" "$INSTDIR\Uninstall.exe"
SectionEnd

Section /o "Atalho na área de trabalho" DesktopShortcut
  CreateShortcut "$DESKTOP\Talos.lnk" "$INSTDIR\Talos.exe"
SectionEnd

Section "Uninstall"
  SetRegView 64
  Delete "$DESKTOP\Talos.lnk"
  Delete "$SMPROGRAMS\Talos\Talos.lnk"
  Delete "$SMPROGRAMS\Talos\Desinstalar Talos.lnk"
  RMDir "$SMPROGRAMS\Talos"
  RMDir /r "$INSTDIR"
  DeleteRegKey HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\Talos"
  DeleteRegKey HKLM "Software\Talos"
SectionEnd
