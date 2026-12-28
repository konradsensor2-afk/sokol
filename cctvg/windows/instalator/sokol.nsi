; Instalator SOKÓŁ POSZUKIWACZ dla Windows. Te same foldery i wpisy co w 1.4.2, więc zastępuje starą wersję, a dane akcji zostają.
; Buduje: buduj-windows.sh (makensis -DWERSJA=... -DPLIKI=folder -DWYNIK=plik.exe)
Unicode true
SetCompressor /SOLID lzma
RequestExecutionLevel user
!include MUI2.nsh
!include LogicLib.nsh
!include WinVer.nsh
!include Sections.nsh
!include FileFunc.nsh
!include WordFunc.nsh
!define PROGRAMY "$LOCALAPPDATA\Programs\CCTVG Programy"
!define KLUCZ "Software\Microsoft\Windows\CurrentVersion\Uninstall\SokolCCTVG"
Name "SOKÓŁ POSZUKIWACZ ${WERSJA}"
OutFile "${WYNIK}"
!uninstfinalize '"../../../narzedzia/podpisz.sh" "%1"' = 0
InstallDir "$LOCALAPPDATA\Programs\SokolCCTVG"
InstallDirRegKey HKCU "${KLUCZ}" "InstallLocation"
ManifestDPIAware true
VIProductVersion "${WERSJA}.0"
VIAddVersionKey /LANG=1045 "ProductName" "SOKÓŁ POSZUKIWACZ"
VIAddVersionKey /LANG=1045 "FileDescription" "Instalator SOKÓŁ POSZUKIWACZ"
VIAddVersionKey /LANG=1045 "FileVersion" "${WERSJA}.0"
VIAddVersionKey /LANG=1045 "CompanyName" "Adam Burdzy / Konrad Szewc - CCTVG"
VIAddVersionKey /LANG=1045 "LegalCopyright" "CCTVG"

!define MUI_ICON "..\okno\app.ico"
!define MUI_UNICON "..\okno\app.ico"
!define MUI_WELCOMEFINISHPAGE_BITMAP "bok.bmp"
!define MUI_UNWELCOMEFINISHPAGE_BITMAP "bok.bmp"
!define MUI_HEADERIMAGE
!define MUI_HEADERIMAGE_BITMAP "naglowek.bmp"
!define MUI_WELCOMEPAGE_TITLE "Instalacja SOKÓŁ POSZUKIWACZ ${WERSJA}"
!define MUI_WELCOMEPAGE_TEXT "Kreator zainstaluje centrum dowodzenia akcją poszukiwawczą: program z mapą, serwer dla telefonów i aplikację na Androida do pobrania kodem QR.$\r$\n$\r$\nJeśli masz starszą wersję, zostanie zastąpiona. Dane akcji i konta członków zostają.$\r$\n$\r$\nNie aktualizuj w trakcie akcji.$\r$\n$\r$\nNaciśnij Dalej."
!define MUI_FINISHPAGE_TITLE "Gotowe"
!define MUI_FINISHPAGE_TEXT "Przy pierwszym uruchomieniu SOKÓŁ zapyta o pobranie składnika Microsoftu. To jednorazowe i wymaga internetu.$\r$\n$\r$\nNowe przyciski nad mapą: Rozkazy, Służby, Pogoda, Raport."
!define MUI_FINISHPAGE_RUN "$INSTDIR\Sokol.exe"
!define MUI_FINISHPAGE_RUN_TEXT "Uruchom SOKÓŁ POSZUKIWACZ"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Polish"

Var Aktualizacja ; 1 = cicha instalacja na istniejącą wersję: nie ruszamy skrótów, bo może je prowadzić Strażnik licencji

!macro CZY_DZIALA U
Function ${U}CzyDziala
  ponow:
  System::Call 'kernel32::OpenMutex(i 0x100000, i 0, t "SokolCCTVG_CommandCenter") p .r0'
  ${If} $0 P<> 0
    System::Call 'kernel32::CloseHandle(p r0)'
    MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "SOKÓŁ POSZUKIWACZ jest uruchomiony. Zamknij program i naciśnij Ponów próbę." /SD IDCANCEL IDRETRY ponow
    SetErrorLevel 2
    Abort
  ${EndIf}
FunctionEnd
!macroend
!insertmacro CZY_DZIALA ""
!insertmacro CZY_DZIALA "un."

Function .onInit
  ${IfNot} ${AtLeastWin10}
    MessageBox MB_OK|MB_ICONSTOP "SOKÓŁ POSZUKIWACZ wymaga systemu Windows 10 lub 11." /SD IDOK
    Abort
  ${EndIf}
  Call CzyDziala
  StrCpy $Aktualizacja 0
  ${If} ${Silent}
  ${AndIf} ${FileExists} "$INSTDIR\Sokol.exe"
    StrCpy $Aktualizacja 1
  ${EndIf}
FunctionEnd
Function un.onInit
  Call un.CzyDziala
FunctionEnd

Section "SOKÓŁ POSZUKIWACZ (wymagane)" S1
  SectionIn RO
  ; stare pliki programu; dane akcji są w innym folderze ($LOCALAPPDATA\SokolCCTVG) i nikt ich tu nie rusza
  RMDir /r "$INSTDIR\web\assets"
  RMDir /r "$INSTDIR\web\tel"
  SetOutPath "$INSTDIR"
  File /r "${PLIKI}/*"
  SetOutPath "$INSTDIR"
  ${If} $Aktualizacja = 0
    CreateShortCut "$SMPROGRAMS\Sokół Poszukiwacz.lnk" "$INSTDIR\Sokol.exe"
  ${EndIf}
  WriteUninstaller "$INSTDIR\Odinstaluj.exe"
  WriteRegStr HKCU "${KLUCZ}" "DisplayName" "SOKÓŁ POSZUKIWACZ"
  WriteRegStr HKCU "${KLUCZ}" "DisplayVersion" "${WERSJA}"
  WriteRegStr HKCU "${KLUCZ}" "Publisher" "Adam Burdzy / Konrad Szewc - CCTVG"
  WriteRegStr HKCU "${KLUCZ}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${KLUCZ}" "DisplayIcon" "$INSTDIR\Sokol.exe"
  WriteRegStr HKCU "${KLUCZ}" "UninstallString" '"$INSTDIR\Odinstaluj.exe"'
  WriteRegStr HKCU "${KLUCZ}" "QuietUninstallString" '"$INSTDIR\Odinstaluj.exe" /S'
  WriteRegDWORD HKCU "${KLUCZ}" "NoModify" 1
  WriteRegDWORD HKCU "${KLUCZ}" "NoRepair" 1
  SectionGetSize ${S1} $0
  WriteRegDWORD HKCU "${KLUCZ}" "EstimatedSize" $0
SectionEnd

; Wspólny program do aktualizacji. Nowszej kopii nie ruszamy; jego własny instalator trafia w to samo miejsce.
Section "Zdalne aktualizacje (CCTVG Programy)" S4
  StrCpy $1 "0.0.0.0"
  ${If} ${FileExists} "${PROGRAMY}\CCTVG Programy.exe"
    ${GetFileVersion} "${PROGRAMY}\CCTVG Programy.exe" $1
  ${EndIf}
  SetOutPath "$LOCALAPPDATA\CCTVG\Programy"
  File "..\aktualizator\zespol.json" ; dzięki temu Sokoła widać w CCTVG Programy tylko u zespołu
  ${VersionCompare} "${WERSJA_PROGRAMOW}" "$1" $0
  ${If} $0 = 1
    SetOutPath "${PROGRAMY}"
    SetOverwrite try
    wgraj:
    File "${AKTUALIZATOR}"
    ${GetFileVersion} "${PROGRAMY}\CCTVG Programy.exe" $1
    ${If} $1 != "${WERSJA_PROGRAMOW}"
      MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "Zamknij program CCTVG Programy (także jego ikonę przy zegarze) i naciśnij Ponów próbę. Inaczej Sokół nie dostanie zdalnych aktualizacji." /SD IDCANCEL IDRETRY wgraj
    ${EndIf}
    SetOverwrite on
    CreateDirectory "$SMPROGRAMS\CCTVG"
    CreateShortCut "$SMPROGRAMS\CCTVG\CCTVG Programy.lnk" "${PROGRAMY}\CCTVG Programy.exe"
    SetOutPath "$INSTDIR"
  ${EndIf}
  SetOutPath "$INSTDIR"
SectionEnd

Section "Dostęp dla telefonów w zaporze" S2
SectionEnd

Section "Skrót na pulpicie" S3
  ${If} $Aktualizacja = 0
    CreateShortCut "$DESKTOP\SOKÓŁ POSZUKIWACZ.lnk" "$INSTDIR\Sokol.exe"
  ${EndIf}
SectionEnd

; Jedno pytanie Windows o zgodę na dwie rzeczy: zapora i wpis dla CCTVG Upgradera (tylko administrator może go zmieniać).
; Przy cichej aktualizacji nie pytamy: zapora już jest ustawiona, a wersję we wpisie zmienia sam Upgrader.
Section "-Uprawnienia"
  ${IfNot} ${Silent}
    StrCpy $1 'start "" /wait "$INSTDIR\Sokol.exe" --zarejestruj'
    ${If} ${SectionIsSelected} ${S2}
      DetailPrint "Zapora Windows: zgoda dla telefonów w tej samej sieci (porty 5090 i 5443)"
      StrCpy $1 '$1 & netsh advfirewall firewall delete rule name="SOKOL CCTVG" & netsh advfirewall firewall add rule name="SOKOL CCTVG" dir=in action=allow protocol=TCP localport=5090,5443 remoteip=localsubnet profile=private,domain'
    ${EndIf}
    ClearErrors
    ExecShellWait "runas" "$SYSDIR\cmd.exe" '/s /c "$1"' SW_HIDE
    ${If} ${Errors}
      DetailPrint "Pominięto. Windows zapyta o zgodę przy pierwszym uruchomieniu."
    ${EndIf}
  ${EndIf}
SectionEnd

!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${S1} "Centrum dowodzenia, serwer dla telefonów i aplikacja Android."
  !insertmacro MUI_DESCRIPTION_TEXT ${S2} "Zalecane: telefony połączą się z tym komputerem. Windows zapyta o zgodę."
  !insertmacro MUI_DESCRIPTION_TEXT ${S4} "Program, który sprawdza, pobiera i instaluje nowe wersje Sokoła."
  !insertmacro MUI_DESCRIPTION_TEXT ${S3} "Ikona na pulpicie."
!insertmacro MUI_FUNCTION_DESCRIPTION_END

Section "Uninstall"
  ReadEnvStr $1 "ProgramData"
  ${If} ${FileExists} "$1\CCTVG\Upgrader\programy\sokol-cctvg.json"
  ${AndIfNot} ${Silent}
    ExecShellWait "runas" "$INSTDIR\Sokol.exe" "--wyrejestruj"
  ${EndIf}
  ; tylko pliki programu, po nazwie; dane akcji zostają w $LOCALAPPDATA\SokolCCTVG
  RMDir /r "$INSTDIR\web"
  RMDir /r "$INSTDIR\server"
  Delete "$INSTDIR\Sokol.exe"
  Delete "$INSTDIR\Sokol.exe.config"
  Delete "$INSTDIR\Microsoft.Web.WebView2.Core.dll"
  Delete "$INSTDIR\Microsoft.Web.WebView2.WinForms.dll"
  Delete "$INSTDIR\WebView2Loader.dll"
  Delete "$INSTDIR\LICENCJE.txt"
  Delete "$INSTDIR\Odinstaluj.exe"
  RMDir "$INSTDIR"
  Delete "$SMPROGRAMS\Sokół CCTVG.lnk"
  Delete "$DESKTOP\SOKÓŁ CCTVG.lnk"
  Delete "$SMPROGRAMS\Sokół Poszukiwacz.lnk"
  ; CCTVG Programy zostaje, bo mogą z niego korzystać inne programy CCTVG
  Delete "$DESKTOP\SOKÓŁ POSZUKIWACZ.lnk"
  DeleteRegKey HKCU "${KLUCZ}"
SectionEnd
