; Instalator SOKÓŁ G-Force (sztab). Tylko rozpakowuje pliki: całą instalację, aktualizację i cofanie zmian robi SokolGForce.exe --instalator.
; Buduje: buduj-gforce.sh (-DWERSJA -DPLIKI -DWYNIK). Parametr --cicho: bez okien, zachowuje rodzaj i folder obecnej instalacji.
Unicode true
SetCompressor /SOLID lzma
RequestExecutionLevel admin
!include LogicLib.nsh
!include WinVer.nsh
!include FileFunc.nsh
Name "SOKÓŁ G-Force ${WERSJA}"
Caption "SOKÓŁ G-Force ${WERSJA}: instalator"
OutFile "${WYNIK}"
Icon "..\usluga\app.ico"
ManifestDPIAware true
VIProductVersion "${WERSJA}.0"
VIAddVersionKey /LANG=1045 "ProductName" "SOKÓŁ G-Force"
VIAddVersionKey /LANG=1045 "FileDescription" "Instalator SOKÓŁ G-Force"
VIAddVersionKey /LANG=1045 "FileVersion" "${WERSJA}.0"
VIAddVersionKey /LANG=1045 "CompanyName" "CCTVG Konrad Szewc"
VIAddVersionKey /LANG=1045 "LegalCopyright" "© 2026 CCTVG Konrad Szewc"
LoadLanguageFile "${NSISDIR}\Contrib\Language files\Polish.nlf"
AddBrandingImage left 120u
BrandingText "SZTAB DOWODZENIA"
ShowInstDetails nevershow
AutoCloseWindow true
SubCaption 3 " "
Page instfiles "" pokaz
Var Cicho

Function .onInit
  ${IfNot} ${AtLeastWin10}
    MessageBox MB_OK|MB_ICONSTOP "SOKÓŁ G-Force wymaga systemu Windows 10 lub 11." /SD IDOK
    SetErrorLevel 2
    Quit
  ${EndIf}
  ${GetParameters} $0
  ClearErrors
  ${GetOptions} $0 "--cicho" $1
  ${IfNot} ${Errors}
    StrCpy $Cicho 1
    SetSilent silent
  ${ElseIf} ${Silent}
    StrCpy $Cicho 1 ; zwykłe /S działa tak samo
  ${EndIf}
  InitPluginsDir
FunctionEnd

Function pokaz
  File "/oname=$PLUGINSDIR\bok.bmp" "bok.bmp"
  SetBrandingImage /RESIZETOFIT "$PLUGINSDIR\bok.bmp"
FunctionEnd

Section
  DetailPrint "Rozpakowuję pliki…"
  ClearErrors
  SetOutPath "$PLUGINSDIR\pakiet"
  File /r "${PLIKI}/*"
  ${If} ${Errors}
    MessageBox MB_OK|MB_ICONSTOP "Nie udało się rozpakować plików. Potrzeba około 1 GB wolnego miejsca na dysku systemowym." /SD IDOK
    SetErrorLevel 2
    Quit
  ${EndIf}
  ; inny folder roboczy, żeby po zakończeniu dało się usunąć rozpakowane pliki
  SetOutPath "$TEMP"
  ${If} $Cicho = 1
    ExecWait '"$PLUGINSDIR\pakiet\SokolGForce.exe" --instalator --cicho' $0
  ${Else}
    HideWindow
    ExecWait '"$PLUGINSDIR\pakiet\SokolGForce.exe" --instalator' $0
  ${EndIf}
  ${If} ${Errors}
    MessageBox MB_OK|MB_ICONSTOP "Nie udało się uruchomić instalatora SOKÓŁ G-Force." /SD IDOK
    StrCpy $0 2
  ${EndIf}
  SetErrorLevel $0
SectionEnd
