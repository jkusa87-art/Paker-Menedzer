; Instalator Menedżera aplikacji Paker – NSIS 3, kodowanie UTF-8
; Instaluje dla bieżącego użytkownika (bez uprawnień administratora).
; /S – instalacja po cichu; /RUN – po instalacji uruchom Menedżera (używane przy jego samoaktualizacji).
Unicode true
ManifestDPIAware true
!define APPNAME "Menedżer aplikacji Paker"
!define EXE "PakerMenedzer.exe"
!ifndef VERSION
  !define VERSION "1.2.3"
!endif
!ifndef SRCDIR
  !define SRCDIR "..\publish"
!endif
!define UNINSTKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\PakerMenedzer"

Name "${APPNAME}"
!ifdef LEGACY ; 32 bity, Windows 7 i nowsze
OutFile "Paker-Menedzer-Windows7.exe"
!else
OutFile "PakerMenedzer-Setup-${VERSION}.exe"
!endif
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
VIAddVersionKey "LegalCopyright" "Copyright © 2026 PakerSoft (pakersoft.com) – licencja GPL v3"
VIAddVersionKey "CompanyName" "Paker"

!include "MUI2.nsh"
!include "FileFunc.nsh"
!include "LogicLib.nsh"
!ifdef LEGACY
  !include "WinVer.nsh"
!endif
!include "nsDialogs.nsh"
!include "skroty.nsh"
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
!ifdef LEGACY
  !define MUI_WELCOMEPAGE_TEXT "$(T_WELCOME_TEXT)$\r$\n$\r$\n$(T_WIN7)"
!else
  !define MUI_WELCOMEPAGE_TEXT "$(T_WELCOME_TEXT)"
!endif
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

!insertmacro MUI_LANGUAGE "English"
!insertmacro MUI_LANGUAGE "Polish"
!insertmacro MUI_LANGUAGE "German"
!insertmacro MUI_LANGUAGE "French"
!insertmacro MUI_LANGUAGE "Spanish"
!insertmacro MUI_LANGUAGE "Italian"
!insertmacro MUI_LANGUAGE "PortugueseBR"
!insertmacro MUI_LANGUAGE "Dutch"
!insertmacro MUI_LANGUAGE "Czech"
!insertmacro MUI_LANGUAGE "Slovak"
!insertmacro MUI_LANGUAGE "Ukrainian"
!insertmacro MUI_LANGUAGE "Russian"
!insertmacro MUI_LANGUAGE "Turkish"
!insertmacro MUI_LANGUAGE "SimpChinese"
!include "langpage.nsh"
!ifdef LEGACY
  !include "win7.nsh"
!endif
!insertmacro MUI_RESERVEFILE_LANGDLL

LangString T_WELCOME ${LANG_POLISH} "Menedżer aplikacji Paker"
LangString T_WELCOME ${LANG_ENGLISH} "Paker App Manager"
LangString T_WELCOME_TEXT ${LANG_POLISH} "Darmowy menedżer programów z rodziny Paker – bez konta.$\r$\n$\r$\nInstaluje programy, których jeszcze nie masz, i sam aktualizuje je z GitHuba przy każdym uruchomieniu. Nowe programy z rodziny pojawią się w nim automatycznie.$\r$\n$\r$\nKliknij Dalej, aby kontynuować."
LangString T_WELCOME_TEXT ${LANG_ENGLISH} "A free app manager for the Paker family – no account needed.$\r$\n$\r$\nIt installs the programs you don't have yet and updates them from GitHub every time it starts. New programs from the family appear in it automatically.$\r$\n$\r$\nClick Next to continue."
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
LangString T_WELCOME ${LANG_GERMAN} "Paker-Manager"
LangString T_WELCOME_TEXT ${LANG_GERMAN} "Kostenloser App-Manager der Paker-Familie – ohne Konto.$\r$\n$\r$\nEr installiert die Programme, die Sie noch nicht haben, und aktualisiert sie bei jedem Start von GitHub. Neue Programme der Familie erscheinen automatisch.$\r$\n$\r$\nKlicken Sie auf Weiter."
LangString T_FINISH ${LANG_GERMAN} "Fertig"
LangString T_FINISH_TEXT ${LANG_GERMAN} "Paker-Manager wurde installiert.$\r$\n$\r$\nVerknüpfungen finden Sie auf dem Desktop und im Startmenü."
LangString T_RUN ${LANG_GERMAN} "Paker-Manager starten"
LangString M_SHORTCUT ${LANG_GERMAN} "Installiert und aktualisiert die Paker-Familie"
LangString T_ARPNAME ${LANG_GERMAN} "Paker-Manager"
LangString T_WELCOME ${LANG_FRENCH} "Gestionnaire Paker"
LangString T_WELCOME_TEXT ${LANG_FRENCH} "Gestionnaire d’applications gratuit de la famille Paker – sans compte.$\r$\n$\r$\nIl installe les programmes que vous n’avez pas encore et les met à jour depuis GitHub à chaque démarrage. Les nouveaux programmes de la famille y apparaissent automatiquement.$\r$\n$\r$\nCliquez sur Suivant pour continuer."
LangString T_FINISH ${LANG_FRENCH} "Terminé"
LangString T_FINISH_TEXT ${LANG_FRENCH} "Gestionnaire Paker est installé.$\r$\n$\r$\nVous trouverez des raccourcis sur le bureau et dans le menu Démarrer."
LangString T_RUN ${LANG_FRENCH} "Lancer Gestionnaire Paker"
LangString M_SHORTCUT ${LANG_FRENCH} "Installe et met à jour la famille Paker"
LangString T_ARPNAME ${LANG_FRENCH} "Gestionnaire Paker"
LangString T_WELCOME ${LANG_SPANISH} "Gestor Paker"
LangString T_WELCOME_TEXT ${LANG_SPANISH} "Gestor de aplicaciones gratuito de la familia Paker, sin cuenta.$\r$\n$\r$\nInstala los programas que aún no tienes y los actualiza desde GitHub cada vez que se inicia. Los programas nuevos de la familia aparecen en él automáticamente.$\r$\n$\r$\nHaz clic en Siguiente para continuar."
LangString T_FINISH ${LANG_SPANISH} "Listo"
LangString T_FINISH_TEXT ${LANG_SPANISH} "Gestor Paker está instalado.$\r$\n$\r$\nEncontrarás accesos directos en el escritorio y en el menú Inicio."
LangString T_RUN ${LANG_SPANISH} "Ejecutar Gestor Paker"
LangString M_SHORTCUT ${LANG_SPANISH} "Instala y actualiza la familia Paker"
LangString T_ARPNAME ${LANG_SPANISH} "Gestor Paker"
LangString T_WELCOME ${LANG_ITALIAN} "Gestore Paker"
LangString T_WELCOME_TEXT ${LANG_ITALIAN} "Gestore di app gratuito della famiglia Paker – senza account.$\r$\n$\r$\nInstalla i programmi che non hai ancora e li aggiorna da GitHub a ogni avvio. I nuovi programmi della famiglia compaiono automaticamente.$\r$\n$\r$\nFai clic su Avanti per continuare."
LangString T_FINISH ${LANG_ITALIAN} "Fine"
LangString T_FINISH_TEXT ${LANG_ITALIAN} "Gestore Paker è installato.$\r$\n$\r$\nTroverai i collegamenti sul desktop e nel menu Start."
LangString T_RUN ${LANG_ITALIAN} "Avvia Gestore Paker"
LangString M_SHORTCUT ${LANG_ITALIAN} "Installa e aggiorna la famiglia Paker"
LangString T_ARPNAME ${LANG_ITALIAN} "Gestore Paker"
LangString T_WELCOME ${LANG_PORTUGUESEBR} "Gerenciador Paker"
LangString T_WELCOME_TEXT ${LANG_PORTUGUESEBR} "Gerenciador de aplicativos gratuito da família Paker – sem conta.$\r$\n$\r$\nInstala os programas que você ainda não tem e os atualiza pelo GitHub a cada inicialização. Os novos programas da família aparecem nele automaticamente.$\r$\n$\r$\nClique em Avançar para continuar."
LangString T_FINISH ${LANG_PORTUGUESEBR} "Concluído"
LangString T_FINISH_TEXT ${LANG_PORTUGUESEBR} "Gerenciador Paker foi instalado.$\r$\n$\r$\nVocê encontrará atalhos na área de trabalho e no menu Iniciar."
LangString T_RUN ${LANG_PORTUGUESEBR} "Executar Gerenciador Paker"
LangString M_SHORTCUT ${LANG_PORTUGUESEBR} "Instala e atualiza a família Paker"
LangString T_ARPNAME ${LANG_PORTUGUESEBR} "Gerenciador Paker"
LangString T_WELCOME ${LANG_DUTCH} "Paker-beheer"
LangString T_WELCOME_TEXT ${LANG_DUTCH} "Gratis app-beheerder voor de Paker-familie – zonder account.$\r$\n$\r$\nHij installeert de programma’s die u nog niet hebt en werkt ze bij elke start bij vanaf GitHub. Nieuwe programma’s van de familie verschijnen er automatisch in.$\r$\n$\r$\nKlik op Volgende om door te gaan."
LangString T_FINISH ${LANG_DUTCH} "Klaar"
LangString T_FINISH_TEXT ${LANG_DUTCH} "Paker-beheer is geïnstalleerd.$\r$\n$\r$\nU vindt snelkoppelingen op het bureaublad en in het Startmenu."
LangString T_RUN ${LANG_DUTCH} "Paker-beheer starten"
LangString M_SHORTCUT ${LANG_DUTCH} "Installeert en update de Paker-familie"
LangString T_ARPNAME ${LANG_DUTCH} "Paker-beheer"
LangString T_WELCOME ${LANG_CZECH} "Správce Paker"
LangString T_WELCOME_TEXT ${LANG_CZECH} "Bezplatný správce aplikací rodiny Paker – bez účtu.$\r$\n$\r$\nNainstaluje programy, které ještě nemáte, a při každém spuštění je aktualizuje z GitHubu. Nové programy z rodiny se v něm objeví automaticky.$\r$\n$\r$\nPokračujte tlačítkem Další."
LangString T_FINISH ${LANG_CZECH} "Hotovo"
LangString T_FINISH_TEXT ${LANG_CZECH} "Správce Paker je nainstalován.$\r$\n$\r$\nZástupce najdete na ploše a v nabídce Start."
LangString T_RUN ${LANG_CZECH} "Spustit Správce Paker"
LangString M_SHORTCUT ${LANG_CZECH} "Instaluje a aktualizuje rodinu Paker"
LangString T_ARPNAME ${LANG_CZECH} "Správce Paker"
LangString T_WELCOME ${LANG_SLOVAK} "Správca Paker"
LangString T_WELCOME_TEXT ${LANG_SLOVAK} "Bezplatný správca aplikácií rodiny Paker – bez účtu.$\r$\n$\r$\nNainštaluje programy, ktoré ešte nemáte, a pri každom spustení ich aktualizuje z GitHubu. Nové programy z rodiny sa v ňom objavia automaticky.$\r$\n$\r$\nPokračujte tlačidlom Ďalej."
LangString T_FINISH ${LANG_SLOVAK} "Hotovo"
LangString T_FINISH_TEXT ${LANG_SLOVAK} "Správca Paker je nainštalovaný.$\r$\n$\r$\nOdkazy nájdete na ploche a v ponuke Štart."
LangString T_RUN ${LANG_SLOVAK} "Spustiť Správca Paker"
LangString M_SHORTCUT ${LANG_SLOVAK} "Inštaluje a aktualizuje rodinu Paker"
LangString T_ARPNAME ${LANG_SLOVAK} "Správca Paker"
LangString T_WELCOME ${LANG_UKRAINIAN} "Менеджер Paker"
LangString T_WELCOME_TEXT ${LANG_UKRAINIAN} "Безкоштовний менеджер програм родини Paker – без облікового запису.$\r$\n$\r$\nВін встановлює програми, яких у вас ще немає, і оновлює їх із GitHub під час кожного запуску. Нові програми родини з’являються в ньому автоматично.$\r$\n$\r$\nНатисніть «Далі», щоб продовжити."
LangString T_FINISH ${LANG_UKRAINIAN} "Готово"
LangString T_FINISH_TEXT ${LANG_UKRAINIAN} "Менеджер Paker встановлено.$\r$\n$\r$\nЯрлики ви знайдете на робочому столі та в меню «Пуск»."
LangString T_RUN ${LANG_UKRAINIAN} "Запустити Менеджер Paker"
LangString M_SHORTCUT ${LANG_UKRAINIAN} "Встановлює й оновлює родину Paker"
LangString T_ARPNAME ${LANG_UKRAINIAN} "Менеджер Paker"
LangString T_WELCOME ${LANG_RUSSIAN} "Менеджер Paker"
LangString T_WELCOME_TEXT ${LANG_RUSSIAN} "Бесплатный менеджер программ семейства Paker – без учётной записи.$\r$\n$\r$\nОн устанавливает программы, которых у вас ещё нет, и обновляет их с GitHub при каждом запуске. Новые программы семейства появляются в нём автоматически.$\r$\n$\r$\nНажмите «Далее», чтобы продолжить."
LangString T_FINISH ${LANG_RUSSIAN} "Готово"
LangString T_FINISH_TEXT ${LANG_RUSSIAN} "Менеджер Paker установлен.$\r$\n$\r$\nЯрлыки вы найдёте на рабочем столе и в меню «Пуск»."
LangString T_RUN ${LANG_RUSSIAN} "Запустить Менеджер Paker"
LangString M_SHORTCUT ${LANG_RUSSIAN} "Устанавливает и обновляет семейство Paker"
LangString T_ARPNAME ${LANG_RUSSIAN} "Менеджер Paker"
LangString T_WELCOME ${LANG_TURKISH} "Paker Yöneticisi"
LangString T_WELCOME_TEXT ${LANG_TURKISH} "Paker ailesi için ücretsiz uygulama yöneticisi – hesap gerekmez.$\r$\n$\r$\nHenüz sahip olmadığınız programları kurar ve her açılışta GitHub’dan güncel tutar. Ailenin yeni programları içinde otomatik olarak görünür.$\r$\n$\r$\nDevam etmek için İleri’ye tıklayın."
LangString T_FINISH ${LANG_TURKISH} "Bitti"
LangString T_FINISH_TEXT ${LANG_TURKISH} "Paker Yöneticisi kuruldu.$\r$\n$\r$\nKısayolları masaüstünde ve Başlat menüsünde bulabilirsiniz."
LangString T_RUN ${LANG_TURKISH} "Paker Yöneticisi uygulamasını çalıştır"
LangString M_SHORTCUT ${LANG_TURKISH} "Paker ailesini kurar ve günceller"
LangString T_ARPNAME ${LANG_TURKISH} "Paker Yöneticisi"
LangString T_WELCOME ${LANG_SIMPCHINESE} "Paker 管理器"
LangString T_WELCOME_TEXT ${LANG_SIMPCHINESE} "Paker 系列的免费应用管理器，无需账户。$\r$\n$\r$\n它会安装您尚未拥有的程序，并在每次启动时从 GitHub 更新。系列中的新程序会自动出现在其中。$\r$\n$\r$\n点击“下一步”继续。"
LangString T_FINISH ${LANG_SIMPCHINESE} "完成"
LangString T_FINISH_TEXT ${LANG_SIMPCHINESE} "Paker 管理器 已安装。$\r$\n$\r$\n您可在桌面和“开始”菜单中找到快捷方式。"
LangString T_RUN ${LANG_SIMPCHINESE} "运行 Paker 管理器"
LangString M_SHORTCUT ${LANG_SIMPCHINESE} "安装并更新 Paker 系列程序"
LangString T_ARPNAME ${LANG_SIMPCHINESE} "Paker 管理器"

Section "Menedżer" SEC_MAIN
  SectionIn RO
  nsExec::Exec 'taskkill /im ${EXE} /f'
  Sleep 300
  SetOutPath "$INSTDIR"
  File "${SRCDIR}\${EXE}"
  File "menedzer.ico"
  File "license.txt"
  WriteRegStr HKCU "Software\Paker\Menedzer" "InstallerLanguage" $LANGUAGE
  ; skrót na pulpicie powstaje przy pierwszej instalacji; aktualizacja odświeża go tylko wtedy, gdy użytkownik go nie usunął
  StrCpy $R9 1
  ReadRegStr $0 HKCU "${UNINSTKEY}" "UninstallString"
  ${If} $0 != ""
  ${AndIfNot} ${FileExists} "$DESKTOP\$(T_ARPNAME).lnk"
  ${AndIfNot} ${FileExists} "$DESKTOP\Menedżer aplikacji Paker.lnk"
  ${AndIfNot} ${FileExists} "$DESKTOP\Paker App Manager.lnk"
    StrCpy $R9 0
  ${EndIf}
  ; po zmianie języka nie zostawiamy drugiego skrótu pod starą nazwą
  Delete "$DESKTOP\Menedżer aplikacji Paker.lnk"
  Delete "$DESKTOP\Paker App Manager.lnk"
  Delete "$SMPROGRAMS\Menedżer aplikacji Paker.lnk"
  Delete "$SMPROGRAMS\Paker App Manager.lnk"
  WriteUninstaller "$INSTDIR\Odinstaluj.exe"
  ${If} $R9 == 1
    CreateShortCut "$DESKTOP\$(T_ARPNAME).lnk" "$INSTDIR\${EXE}" "" "$INSTDIR\${EXE}" 0 SW_SHOWNORMAL "" "$(M_SHORTCUT)"
  ${EndIf}
  CreateShortCut "$SMPROGRAMS\$(T_ARPNAME).lnk" "$INSTDIR\${EXE}" "" "$INSTDIR\${EXE}" 0 SW_SHOWNORMAL "" "$(M_SHORTCUT)"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayName" "$(T_ARPNAME)"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayIcon" "$INSTDIR\${EXE},0"
  WriteRegStr HKCU "${UNINSTKEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${UNINSTKEY}" "Publisher" "pakersoft.com"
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
!ifdef LEGACY
  ${IfNot} ${AtLeastWin7}
    MessageBox MB_ICONSTOP "$(M_WIN7)"
    Abort
  ${EndIf}
!endif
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
  !insertmacro PakerUsunSkroty "$INSTDIR\${EXE}" current
  Delete "$INSTDIR\${EXE}"
  Delete "$INSTDIR\menedzer.ico"
  Delete "$INSTDIR\license.txt"
  Delete "$INSTDIR\Odinstaluj.exe"
  RMDir "$INSTDIR"
  DeleteRegKey HKCU "${UNINSTKEY}"
  DeleteRegKey HKCU "Software\Paker\Menedzer"
SectionEnd
