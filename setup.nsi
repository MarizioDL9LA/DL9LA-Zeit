; Installer für DL9LA Zeit, Windows 7 bis 11. Bauen: makensis -DQUELLE=<Ordner mit der exe> -DAUS=<Ziel> setup.nsi
Unicode true
ManifestDPIAware true
ManifestSupportedOS all
RequestExecutionLevel admin
SetCompressor /SOLID lzma
!define NAME "DL9LA Zeit"
!define VERSION "1.2"
!define EXE "DL9LA-Zeit.exe"
!define REGWEG "Software\Microsoft\Windows\CurrentVersion\Uninstall\DL9LA-Zeit"
!include MUI2.nsh
!include nsDialogs.nsh
!include LogicLib.nsh
!include WinVer.nsh
!include x64.nsh

Name "${NAME}"
OutFile "${AUS}"
InstallDir "$PROGRAMFILES\${NAME}"
BrandingText "made by DL9LA"
VIProductVersion "1.2.0.0"
VIAddVersionKey /LANG=1031 "ProductName" "${NAME}"
VIAddVersionKey /LANG=1031 "FileDescription" "${NAME} Installation"
VIAddVersionKey /LANG=1031 "FileVersion" "${VERSION}"
VIAddVersionKey /LANG=1031 "ProductVersion" "${VERSION}"
VIAddVersionKey /LANG=1031 "CompanyName" "DL9LA"
VIAddVersionKey /LANG=1031 "LegalCopyright" "made by DL9LA"

!define MUI_ICON "zeit.ico"
!define MUI_UNICON "zeit.ico"
!define MUI_WELCOMEFINISHPAGE_BITMAP "links.bmp"
!define MUI_UNWELCOMEFINISHPAGE_BITMAP "links.bmp"
!define MUI_HEADERIMAGE
!define MUI_HEADERIMAGE_BITMAP "oben.bmp"
!define MUI_HEADERIMAGE_RIGHT
!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TITLE "Genaue Uhr für FT8"
!define MUI_WELCOMEPAGE_TEXT "DL9LA Zeit hält die Uhr dieses PCs im Hintergrund genau, sanft und ohne Sprünge.$\r$\n$\r$\nDer Dienst startet mit dem PC. Neben der Uhr in der Taskleiste zeigt ein Symbol, wie genau die Zeit gerade ist.$\r$\n$\r$\nGeeignet für Windows 7 bis Windows 11."
!insertmacro MUI_PAGE_WELCOME
Page custom SeiteAndere SeiteAndereEnde
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_TITLE "Fertig"
!define MUI_FINISHPAGE_TEXT "DL9LA Zeit ist installiert und gleicht die Uhr jetzt zum ersten Mal ab.$\r$\n$\r$\nmade by DL9LA"
!define MUI_FINISHPAGE_RUN
!define MUI_FINISHPAGE_RUN_TEXT "DL9LA Zeit öffnen"
!define MUI_FINISHPAGE_RUN_FUNCTION Oeffnen
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "German"

Var KastenN
Var KastenW
Var KastenM
Var AusN
Var AusW
Var AusM

Function .onInit
  ${IfNot} ${AtLeastWin7}
    MessageBox MB_OK|MB_ICONSTOP "DL9LA Zeit braucht mindestens Windows 7."
    Abort
  ${EndIf}
  ${If} ${RunningX64}
    SetRegView 64
    StrCpy $INSTDIR "$PROGRAMFILES64\${NAME}"
  ${EndIf}
  ReadRegDWORD $0 HKLM "SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" "Install"
  ReadRegDWORD $1 HKLM "SOFTWARE\Microsoft\NET Framework Setup\NDP\v3.5" "Install"
  ${If} $0 != 1
  ${AndIf} $1 != 1
    MessageBox MB_OK|MB_ICONSTOP "Auf diesem PC ist .NET Framework ausgeschaltet. Bitte unter Systemsteuerung, Programme, Windows-Features das .NET Framework einschalten und die Installation noch einmal starten."
    Abort
  ${EndIf}
  StrCpy $AusN 0
  StrCpy $AusW 0
  StrCpy $AusM 0
FunctionEnd

Function SeiteAndere
  ; nur nachsehen, was in der Registry steht. Start 4 = abgeschaltet
  StrCpy $1 0
  StrCpy $2 0
  StrCpy $3 0
  ReadRegDWORD $0 HKLM "SYSTEM\CurrentControlSet\Services\NetTimeSvc" "Start"
  ${If} $0 != ""
  ${AndIf} $0 != 4
    StrCpy $1 1
  ${EndIf}
  ReadRegDWORD $0 HKLM "SYSTEM\CurrentControlSet\Services\W32Time" "Start"
  ReadRegStr $5 HKLM "SYSTEM\CurrentControlSet\Services\W32Time\Parameters" "Type"
  ${If} $0 != ""
  ${AndIf} $0 != 4
  ${AndIf} $5 != "NoSync"
  ${AndIf} $5 != "NT5DS"
    StrCpy $2 1
  ${EndIf}
  ReadRegDWORD $0 HKLM "SYSTEM\CurrentControlSet\Services\NTP" "Start"
  ${If} $0 != ""
  ${AndIf} $0 != 4
    StrCpy $3 1
  ${EndIf}
  StrCpy $KastenN ""
  StrCpy $KastenW ""
  StrCpy $KastenM ""
  ${If} $1 != 1
  ${AndIf} $2 != 1
  ${AndIf} $3 != 1
    Abort
  ${EndIf}
  !insertmacro MUI_HEADER_TEXT "Wer stellt die Uhr?" "Es darf nur ein Programm die Uhr stellen."
  nsDialogs::Create 1018
  Pop $0
  ${NSD_CreateLabel} 0 0 100% 28u "Auf diesem PC stellt schon jemand die Uhr. Zwei gleichzeitig arbeiten gegeneinander. Was angehakt ist, wird abgeschaltet:"
  Pop $0
  StrCpy $4 34
  ${If} $1 == 1
    ${NSD_CreateCheckbox} 0 $4u 100% 12u "NetTime abschalten"
    Pop $KastenN
    ${NSD_Check} $KastenN
    IntOp $4 $4 + 18
  ${EndIf}
  ${If} $2 == 1
    ${NSD_CreateCheckbox} 0 $4u 100% 12u "Windows-Zeitdienst abschalten"
    Pop $KastenW
    ${NSD_Check} $KastenW
    IntOp $4 $4 + 18
  ${EndIf}
  ${If} $3 == 1
    ${NSD_CreateCheckbox} 0 $4u 100% 12u "Meinberg NTP abschalten"
    Pop $KastenM
    ${NSD_Check} $KastenM
    IntOp $4 $4 + 18
  ${EndIf}
  IntOp $4 $4 + 6
  ${NSD_CreateLabel} 0 $4u 100% 28u "Es wird nichts gelöscht. Beim Deinstallieren von DL9LA Zeit wird alles wieder so eingeschaltet, wie es vorher war."
  Pop $0
  nsDialogs::Show
FunctionEnd

Function SeiteAndereEnde
  ${If} $KastenN != ""
    ${NSD_GetState} $KastenN $AusN
  ${EndIf}
  ${If} $KastenW != ""
    ${NSD_GetState} $KastenW $AusW
  ${EndIf}
  ${If} $KastenM != ""
    ${NSD_GetState} $KastenM $AusM
  ${EndIf}
FunctionEnd

; startet das Fenster ohne Administratorrechte
Function Oeffnen
  Exec '"$WINDIR\explorer.exe" "$INSTDIR\${EXE}"'
FunctionEnd

!macro Schalte wen name
  DetailPrint "${name} wird abgeschaltet"
  nsExec::Exec '"$INSTDIR\${EXE}" --abschalten ${wen}'
  Pop $0
  ${If} $0 != 0
    MessageBox MB_OK|MB_ICONEXCLAMATION "${name} ließ sich nicht abschalten. Bitte selbst beenden, sonst arbeiten beide gegeneinander." /SD IDOK
  ${EndIf}
!macroend

Section "DL9LA Zeit"
  SetShellVarContext all
  DetailPrint "Eine ältere Fassung wird beendet, falls vorhanden"
  ${If} ${FileExists} "$INSTDIR\${EXE}"
    nsExec::Exec '"$INSTDIR\${EXE}" --beenden'
    Pop $0
    nsExec::Exec '"$INSTDIR\${EXE}" --anhalten'
    Pop $0
  ${EndIf}
  SetOutPath "$INSTDIR"
  ; die alte Datei ist noch einen Moment gesperrt, nachdem Dienst und Fenster beendet sind
  StrCpy $5 0
  ${Do}
    ${IfNot} ${FileExists} "$INSTDIR\${EXE}"
      ${ExitDo}
    ${EndIf}
    ClearErrors
    Delete "$INSTDIR\${EXE}"
    ${IfNot} ${Errors}
      ${ExitDo}
    ${EndIf}
    IntOp $5 $5 + 1
    ${If} $5 > 30
      MessageBox MB_OK|MB_ICONSTOP "Die alte Fassung läuft noch und lässt sich nicht ersetzen. Bitte den PC neu starten und die Installation noch einmal starten." /SD IDOK
      SetErrorLevel 4
      Quit
    ${EndIf}
    Sleep 500
  ${Loop}
  File "${QUELLE}\${EXE}"
  File "${QUELLE}\${EXE}.config"
  WriteUninstaller "$INSTDIR\Deinstallieren.exe"
  ${If} $AusN == 1
    !insertmacro Schalte nettime "NetTime"
  ${EndIf}
  ${If} $AusW == 1
    !insertmacro Schalte windows "Windows-Zeitdienst"
  ${EndIf}
  ${If} $AusM == 1
    !insertmacro Schalte ntp "Meinberg NTP"
  ${EndIf}
  DetailPrint "Dienst wird eingerichtet und gestartet"
  nsExec::Exec '"$INSTDIR\${EXE}" --einrichten'
  Pop $0
  ${If} $0 != 0
    MessageBox MB_OK|MB_ICONEXCLAMATION "Der Dienst ließ sich nicht starten (Nummer $0). Meist hilft ein Neustart des PCs." /SD IDOK
  ${EndIf}
  CreateShortcut "$SMPROGRAMS\${NAME}.lnk" "$INSTDIR\${EXE}"
  ; bis 1.1 stand hier ein Autostart für alle Benutzer. Das regelt jetzt der Schalter im Programm
  DeleteRegValue HKLM "Software\Microsoft\Windows\CurrentVersion\Run" "DL9LA-Zeit"
  WriteRegStr HKLM "${REGWEG}" "DisplayName" "${NAME}"
  WriteRegStr HKLM "${REGWEG}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKLM "${REGWEG}" "Publisher" "DL9LA"
  WriteRegStr HKLM "${REGWEG}" "DisplayIcon" "$INSTDIR\${EXE}"
  WriteRegStr HKLM "${REGWEG}" "UninstallString" '"$INSTDIR\Deinstallieren.exe"'
  WriteRegStr HKLM "${REGWEG}" "QuietUninstallString" '"$INSTDIR\Deinstallieren.exe" /S'
  WriteRegStr HKLM "${REGWEG}" "InstallLocation" "$INSTDIR"
  WriteRegDWORD HKLM "${REGWEG}" "NoModify" 1
  WriteRegDWORD HKLM "${REGWEG}" "NoRepair" 1
  WriteRegDWORD HKLM "${REGWEG}" "EstimatedSize" 300
SectionEnd

Function un.onInit
  ${If} ${RunningX64}
    SetRegView 64
  ${EndIf}
FunctionEnd

Section "Uninstall"
  SetShellVarContext all
  DetailPrint "Dienst wird entfernt, die alten Uhr-Programme werden wieder eingeschaltet"
  nsExec::Exec '"$INSTDIR\${EXE}" --beenden'
  Pop $0
  nsExec::Exec '"$INSTDIR\${EXE}" --entfernen'
  Pop $0
  StrCpy $5 0
  ${Do}
    ClearErrors
    Delete "$INSTDIR\${EXE}"
    ${IfNot} ${Errors}
      ${ExitDo}
    ${EndIf}
    IntOp $5 $5 + 1
    ${If} $5 > 30
      ${ExitDo}
    ${EndIf}
    Sleep 500
  ${Loop}
  Delete "$INSTDIR\${EXE}.config"
  Delete "$INSTDIR\protokoll.txt"
  Delete "$INSTDIR\protokoll.txt.alt"
  Delete "$INSTDIR\Deinstallieren.exe"
  RMDir "$INSTDIR"
  Delete "$SMPROGRAMS\${NAME}.lnk"
  DeleteRegValue HKLM "Software\Microsoft\Windows\CurrentVersion\Run" "DL9LA-Zeit"
  DeleteRegKey HKLM "${REGWEG}"
  DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "DL9LA-Zeit"
  DeleteRegKey HKCU "Software\DL9LA-Zeit"
  SetShellVarContext current
  Delete "$LOCALAPPDATA\DL9LA-Zeit\fehler.txt"
  RMDir "$LOCALAPPDATA\DL9LA-Zeit"
SectionEnd
