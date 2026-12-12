; Instalator Menedżera aplikacji Paker – NSIS 3, kodowanie UTF-8
; Instaluje dla bieżącego użytkownika (bez uprawnień administratora).
; /S – instalacja po cichu; /RUN – po instalacji uruchom Menedżera (używane przy jego samoaktualizacji).
Unicode true
ManifestDPIAware true
!define APPNAME "Menedżer aplikacji Paker"
!define EXE "PakerMenedzer.exe"
!ifndef VERSION
  !define VERSION "1.0.0"
!endif
!ifndef SRCDIR
  !define SRCDIR "..\publish"
!endif
!define UNINSTKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\PakerMenedzer"

Name "${APPNAME}"
OutFile "PakerMenedzer-Setup-${VERSION}.exe"
InstallDir "$LOCALAPPDATA\Programs\Paker Menedzer"
InstallDirRegKey HKCU "${UNINSTKEY}" "InstallLocation"
RequestExecutionLevel user
SetCompressor /SOLID lzma
BrandingText "${APPNAME} ${VERSION}"
VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "${APPNAME}"
VIAddVersionKey "FileDescription" "Instalator Menedżera aplikacji Paker"
VIAddVersionKey "FileVersion" "${VERSION}"
VIAddVersionKey "ProductVersion" "${VERSION}"
VIAddVersionKey "LegalCopyright" "Copyright © 2026 jkusa87-art – licencja GPL v3"
VIAddVersionKey "CompanyName" "Paker"

!include "MUI2.nsh"
!include "FileFunc.nsh"
!include "LogicLib.nsh"
!insertmacro GetParameters
!insertmacro GetOptions
!insertmacro GetSize

!define MUI_ICON "menedzer.ico"
!define MUI_UNICON "menedzer.ico"
!define MUI_WELCOMEFINISHPAGE_BITMAP "welcome.bmp"
!define MUI_UNWELCOMEFINISHPAGE_BITMAP "welcome.bmp"
!define MUI_HEADERIMAGE
!define MUI_HEADERIMAGE_RIGHT
!define MUI_HEADERIMAGE_BITMAP "header.bmp"
!define MUI_ABORTWARNING

!define MUI_WELCOMEPAGE_TITLE "$(T_WELCOME)"
!define MUI_WELCOMEPAGE_TEXT "$(T_WELCOME_TEXT)"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\${EXE}"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "Polish"
!insertmacro MUI_LANGUAGE "English"

LangString T_WELCOME      ${LANG_POLISH}  "Menedżer aplikacji Paker"
LangString T_WELCOME_TEXT ${LANG_POLISH}  "Menedżer instaluje programy z rodziny Paker, których jeszcze nie masz, i sam aktualizuje je z GitHuba przy każdym uruchomieniu.$\r$\n$\r$\nNowe programy z rodziny pojawią się w nim automatycznie."
LangString T_WELCOME      ${LANG_ENGLISH} "Paker App Manager"
LangString T_WELCOME_TEXT ${LANG_ENGLISH} "The Manager installs the Paker family programs you don't have yet and updates them from GitHub every time it starts.$\r$\n$\r$\nNew programs from the family appear in it automatically."
LangString T_ARPNAME      ${LANG_POLISH}  "Menedżer aplikacji Paker"
LangString T_ARPNAME      ${LANG_ENGLISH} "Paker App Manager"

Section "Menedżer" SEC_MAIN
  SectionIn RO
  nsExec::Exec 'taskkill /im ${EXE} /f'
  Sleep 300
  SetOutPath "$INSTDIR"
  File "${SRCDIR}\${EXE}"
  File "menedzer.ico"
  WriteUninstaller "$INSTDIR\Odinstaluj.exe"
  CreateShortCut "$DESKTOP\$(T_ARPNAME).lnk" "$INSTDIR\${EXE}" "" "$INSTDIR\${EXE}" 0
  CreateShortCut "$SMPROGRAMS\$(T_ARPNAME).lnk" "$INSTDIR\${EXE}" "" "$INSTDIR\${EXE}" 0
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayName" "$(T_ARPNAME)"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayIcon" "$INSTDIR\${EXE},0"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${UNINSTKEY}" "Publisher" "Jacek Kusa"
  WriteRegStr HKCU "${UNINSTKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINSTKEY}" "URLInfoAbout" "https://jkusa87-art.github.io/"
  WriteRegStr HKCU "${UNINSTKEY}" "UninstallString" '"$INSTDIR\Odinstaluj.exe"'
  WriteRegStr HKCU "${UNINSTKEY}" "QuietUninstallString" '"$INSTDIR\Odinstaluj.exe" /S'
  WriteRegDWORD HKCU "${UNINSTKEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTKEY}" "NoRepair" 1
  ${GetSize} "$INSTDIR" "/S=0K" $0 $1 $2
  WriteRegDWORD HKCU "${UNINSTKEY}" "EstimatedSize" $0
SectionEnd

Function .onInstSuccess
  ${GetParameters} $R0
  ClearErrors
  ${GetOptions} $R0 "/RUN" $R1
  ${IfNot} ${Errors}
    Exec '"$INSTDIR\${EXE}" --updated'
  ${EndIf}
FunctionEnd

Section "Uninstall"
  nsExec::Exec 'taskkill /im ${EXE} /f'
  Delete "$DESKTOP\$(T_ARPNAME).lnk"
  Delete "$SMPROGRAMS\$(T_ARPNAME).lnk"
  Delete "$INSTDIR\${EXE}"
  Delete "$INSTDIR\menedzer.ico"
  Delete "$INSTDIR\Odinstaluj.exe"
  RMDir "$INSTDIR"
  DeleteRegKey HKCU "${UNINSTKEY}"
  DeleteRegKey HKCU "Software\Paker\Menedzer"
SectionEnd
