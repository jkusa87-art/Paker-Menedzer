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
!include "nsDialogs.nsh"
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
!define MUI_LANGDLL_REGISTRY_ROOT "HKCU"
!define MUI_LANGDLL_REGISTRY_KEY "Software\Paker\Menedzer"
!define MUI_LANGDLL_REGISTRY_VALUENAME "InstallerLanguage"

!define MUI_WELCOMEPAGE_TITLE "$(T_WELCOME)"
!define MUI_WELCOMEPAGE_TEXT "$(T_WELCOME_TEXT)"
!define MUI_PAGE_CUSTOMFUNCTION_SHOW WelcomeAnimShow
!define MUI_PAGE_CUSTOMFUNCTION_LEAVE WelcomeAnimLeave
!insertmacro MUI_PAGE_WELCOME
Page custom LangPageShow LangPageLeave

; ───── animowany ekran powitalny (36 klatek – karuzela ikon) ─────
Var AnimIdx
Var AnimImg
Function WelcomeAnimShow
  InitPluginsDir
  File "/oname=$PLUGINSDIR\wa1.bmp" "welcome-1.bmp"
  File "/oname=$PLUGINSDIR\wa2.bmp" "welcome-2.bmp"
  File "/oname=$PLUGINSDIR\wa3.bmp" "welcome-3.bmp"
  File "/oname=$PLUGINSDIR\wa4.bmp" "welcome-4.bmp"
  File "/oname=$PLUGINSDIR\wa5.bmp" "welcome-5.bmp"
  File "/oname=$PLUGINSDIR\wa6.bmp" "welcome-6.bmp"
  File "/oname=$PLUGINSDIR\wa7.bmp" "welcome-7.bmp"
  File "/oname=$PLUGINSDIR\wa8.bmp" "welcome-8.bmp"
  File "/oname=$PLUGINSDIR\wa9.bmp" "welcome-9.bmp"
  File "/oname=$PLUGINSDIR\wa10.bmp" "welcome-10.bmp"
  File "/oname=$PLUGINSDIR\wa11.bmp" "welcome-11.bmp"
  File "/oname=$PLUGINSDIR\wa12.bmp" "welcome-12.bmp"
  File "/oname=$PLUGINSDIR\wa13.bmp" "welcome-13.bmp"
  File "/oname=$PLUGINSDIR\wa14.bmp" "welcome-14.bmp"
  File "/oname=$PLUGINSDIR\wa15.bmp" "welcome-15.bmp"
  File "/oname=$PLUGINSDIR\wa16.bmp" "welcome-16.bmp"
  File "/oname=$PLUGINSDIR\wa17.bmp" "welcome-17.bmp"
  File "/oname=$PLUGINSDIR\wa18.bmp" "welcome-18.bmp"
  File "/oname=$PLUGINSDIR\wa19.bmp" "welcome-19.bmp"
  File "/oname=$PLUGINSDIR\wa20.bmp" "welcome-20.bmp"
  File "/oname=$PLUGINSDIR\wa21.bmp" "welcome-21.bmp"
  File "/oname=$PLUGINSDIR\wa22.bmp" "welcome-22.bmp"
  File "/oname=$PLUGINSDIR\wa23.bmp" "welcome-23.bmp"
  File "/oname=$PLUGINSDIR\wa24.bmp" "welcome-24.bmp"
  File "/oname=$PLUGINSDIR\wa25.bmp" "welcome-25.bmp"
  File "/oname=$PLUGINSDIR\wa26.bmp" "welcome-26.bmp"
  File "/oname=$PLUGINSDIR\wa27.bmp" "welcome-27.bmp"
  File "/oname=$PLUGINSDIR\wa28.bmp" "welcome-28.bmp"
  File "/oname=$PLUGINSDIR\wa29.bmp" "welcome-29.bmp"
  File "/oname=$PLUGINSDIR\wa30.bmp" "welcome-30.bmp"
  File "/oname=$PLUGINSDIR\wa31.bmp" "welcome-31.bmp"
  File "/oname=$PLUGINSDIR\wa32.bmp" "welcome-32.bmp"
  File "/oname=$PLUGINSDIR\wa33.bmp" "welcome-33.bmp"
  File "/oname=$PLUGINSDIR\wa34.bmp" "welcome-34.bmp"
  File "/oname=$PLUGINSDIR\wa35.bmp" "welcome-35.bmp"
  File "/oname=$PLUGINSDIR\wa36.bmp" "welcome-36.bmp"
  StrCpy $AnimIdx 0
  StrCpy $AnimImg ""
  ${NSD_CreateTimer} WelcomeAnimTick 100
FunctionEnd
Function WelcomeAnimTick
  Push $0
  IntOp $AnimIdx $AnimIdx + 1
  ${If} $AnimIdx >= 36
    StrCpy $AnimIdx 0
  ${EndIf}
  IntOp $0 $AnimIdx + 1
  ${If} $AnimImg != ""
    ${NSD_FreeImage} $AnimImg
  ${EndIf}
  ${NSD_SetStretchedImage} $mui.WelcomePage.Image "$PLUGINSDIR\wa$0.bmp" $AnimImg
  Pop $0
FunctionEnd
Function WelcomeAnimLeave
  ${NSD_KillTimer} WelcomeAnimTick
FunctionEnd

!insertmacro MUI_PAGE_LICENSE "license.txt"
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES

!define MUI_FINISHPAGE_TITLE "$(T_FINISH)"
!define MUI_FINISHPAGE_TEXT "$(T_FINISH_TEXT)"
!define MUI_FINISHPAGE_RUN "$INSTDIR\${EXE}"
!define MUI_FINISHPAGE_RUN_TEXT "$(T_RUN)"
!define MUI_PAGE_CUSTOMFUNCTION_SHOW FinishImgShow
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "Polish"
!insertmacro MUI_LANGUAGE "English"
!include "langpage.nsh"
!insertmacro MUI_RESERVEFILE_LANGDLL

LangString T_WELCOME ${LANG_POLISH} "Menedżer aplikacji Paker"
LangString T_WELCOME ${LANG_ENGLISH} "Paker App Manager"
LangString T_WELCOME_TEXT ${LANG_POLISH} "Darmowy menedżer programów z rodziny Paker – bez reklam, bez konta i bez śledzenia.$\r$\n$\r$\nInstaluje programy, których jeszcze nie masz, i sam aktualizuje je z GitHuba przy każdym uruchomieniu. Nowe programy z rodziny pojawią się w nim automatycznie.$\r$\n$\r$\nKliknij Dalej, aby kontynuować."
LangString T_WELCOME_TEXT ${LANG_ENGLISH} "A free app manager for the Paker family – no ads, no account and no tracking.$\r$\n$\r$\nIt installs the programs you don't have yet and updates them from GitHub every time it starts. New programs from the family appear in it automatically.$\r$\n$\r$\nClick Next to continue."
LangString T_FINISH ${LANG_POLISH} "Gotowe"
LangString T_FINISH ${LANG_ENGLISH} "Done"
LangString T_FINISH_TEXT ${LANG_POLISH} "Menedżer aplikacji Paker jest zainstalowany.$\r$\n$\r$\nSkróty znajdziesz na pulpicie i w menu Start."
LangString T_FINISH_TEXT ${LANG_ENGLISH} "Paker App Manager is installed.$\r$\n$\r$\nYou will find shortcuts on the desktop and in the Start menu."
LangString T_RUN ${LANG_POLISH} "Uruchom Menedżera aplikacji Paker"
LangString T_RUN ${LANG_ENGLISH} "Run Paker App Manager"
LangString M_SHORTCUT ${LANG_POLISH} "Instaluje i aktualizuje rodzinę Paker"
LangString M_SHORTCUT ${LANG_ENGLISH} "Installs and updates the Paker family"
LangString T_ARPNAME      ${LANG_POLISH}  "Menedżer aplikacji Paker"
LangString T_ARPNAME      ${LANG_ENGLISH} "Paker App Manager"

Section "Menedżer" SEC_MAIN
  SectionIn RO
  nsExec::Exec 'taskkill /im ${EXE} /f'
  Sleep 300
  SetOutPath "$INSTDIR"
  File "${SRCDIR}\${EXE}"
  File "menedzer.ico"
  File "license.txt"
  WriteRegStr HKCU "Software\Paker\Menedzer" "InstallerLanguage" $LANGUAGE
  ; po zmianie języka nie zostawiamy drugiego skrótu pod starą nazwą
  Delete "$DESKTOP\Menedżer aplikacji Paker.lnk"
  Delete "$DESKTOP\Paker App Manager.lnk"
  Delete "$SMPROGRAMS\Menedżer aplikacji Paker.lnk"
  Delete "$SMPROGRAMS\Paker App Manager.lnk"
  WriteUninstaller "$INSTDIR\Odinstaluj.exe"
  CreateShortCut "$DESKTOP\$(T_ARPNAME).lnk" "$INSTDIR\${EXE}" "" "$INSTDIR\${EXE}" 0 SW_SHOWNORMAL "" "$(M_SHORTCUT)"
  CreateShortCut "$SMPROGRAMS\$(T_ARPNAME).lnk" "$INSTDIR\${EXE}" "" "$INSTDIR\${EXE}" 0 SW_SHOWNORMAL "" "$(M_SHORTCUT)"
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

Var FinImg
Function FinishImgShow
  InitPluginsDir
  File "/oname=$PLUGINSDIR\fin.bmp" "welcome.bmp"
  ${NSD_SetStretchedImage} $mui.FinishPage.Image "$PLUGINSDIR\fin.bmp" $FinImg
FunctionEnd

Function .onInit
  Call LangParse
  ; aktualizacja: zachowaj wcześniej wybrany język (także przy cichej /S)
  ${If} $LpId == ""
    ReadRegStr $0 HKCU "Software\Paker\Menedzer" "InstallerLanguage"
    ${If} $0 != ""
      StrCpy $LANGUAGE $0
    ${EndIf}
  ${EndIf}
FunctionEnd

Function un.onInit
  !insertmacro MUI_UNGETLANGUAGE
FunctionEnd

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
  Delete "$INSTDIR\license.txt"
  Delete "$INSTDIR\Odinstaluj.exe"
  RMDir "$INSTDIR"
  DeleteRegKey HKCU "${UNINSTKEY}"
  DeleteRegKey HKCU "Software\Paker\Menedzer"
SectionEnd
