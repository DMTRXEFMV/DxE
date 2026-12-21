Unicode true
RequestExecutionLevel user
ManifestDPIAware true
SetCompressor /SOLID lzma
!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "x64.nsh"
!define APPKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\DxE"
!define RUNKEY "Software\Microsoft\Windows\CurrentVersion\Run"
Name "TaktDex"
OutFile "..\dist\DxE-Setup.exe"
InstallDir "$LOCALAPPDATA\Programs\DxE"
BrandingText "TaktDex  /  ${VERSION}"
VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "TaktDex"
VIAddVersionKey "FileDescription" "TaktDex Setup"
VIAddVersionKey "LegalCopyright" "Copyright (c) 2026 DMTRXEFMV"
VIAddVersionKey "ProductVersion" "${VERSION}"
VIAddVersionKey "FileVersion" "${VERSION}.0"
!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TITLE "TaktDex  /  ${VERSION}"
!define MUI_WELCOMEPAGE_TEXT "Сенсорный пульт для Windows.$\r$\n$\r$\nУстановка для текущего пользователя. При необходимости TaktDex загрузит Android Platform Tools с сайта Google (около 8 МБ).$\r$\n$\r$\nПрограмма проверяет GitHub Releases и обновляется автоматически. При подключении по USB она также проверяет установленный APK. Для первой установки воспользуйтесь меню Android в области уведомлений.$\r$\n$\r$\nЗакройте предыдущую версию TaktDex перед продолжением."
!insertmacro MUI_PAGE_WELCOME
!define MUI_LICENSEPAGE_TEXT_TOP "TaktDex — MIT. Условия Android SDK для подключения по USB:$\r$\nhttps://developer.android.com/studio/terms"
!define MUI_LICENSEPAGE_TEXT_BOTTOM "Нажимая «Принимаю», вы соглашаетесь с условиями MIT и Android SDK. Если вы не согласны, отмените установку."
!insertmacro MUI_PAGE_LICENSE "..\LICENSE"
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\DxE.exe"
!define MUI_FINISHPAGE_RUN_TEXT "Запустить TaktDex"
!define MUI_FINISHPAGE_SHOWREADME
!define MUI_FINISHPAGE_SHOWREADME_TEXT "Запускать при входе в Windows"
!define MUI_FINISHPAGE_SHOWREADME_FUNCTION EnableLogin
!define MUI_FINISHPAGE_SHOWREADME_NOTCHECKED
!define MUI_FINISHPAGE_TEXT "Панель доступна в меню «Пуск». Подключите телефон по USB и разрешите отладку только для доверенного ПК.$\r$\n$\r$\nДля первой установки APK откройте значок TaktDex рядом с часами и выберите «Android · APK»."
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Russian"

Function EnableLogin
  WriteRegStr HKCU "${RUNKEY}" "DxE" '"$INSTDIR\DxE.exe"'
FunctionEnd
Function .onInit
  StrCpy $INSTDIR "$LOCALAPPDATA\Programs\DxE"
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP "Нужна 64-разрядная Windows." /SD IDOK
    Abort
  ${EndIf}
FunctionEnd

!macro CheckRunning
  System::Call 'kernel32::OpenMutexW(i 0x100000,i 0,w "Local\DXE.Supervisor.v2")p.r0'
  ${If} $0 == 0
    System::Call 'kernel32::OpenMutexW(i 0x100000,i 0,w "Local\DXE.Window.v2")p.r0'
  ${EndIf}
  ${If} $0 != 0
    System::Call 'kernel32::CloseHandle(p r0)'
    MessageBox MB_ICONSTOP "Закройте TaktDex через «Выход» в области уведомлений и повторите попытку." /SD IDOK
    SetErrorLevel 2
    Abort
  ${EndIf}
!macroend

Section "TaktDex"
  SetShellVarContext current
  !insertmacro CheckRunning
  InitPluginsDir
  SetOutPath "$PLUGINSDIR"
  File "..\dist\DxE.deck"
  SetOutPath "$INSTDIR"
  File "/oname=SetupCheck.exe" "..\dist\WindowsStart.exe"
  DetailPrint "Проверка подписи пакета и подготовка Android Platform Tools…"
  StrCpy $0 1
  ExecWait '"$INSTDIR\SetupCheck.exe" --install "$PLUGINSDIR\DxE.deck"' $0
  ${If} $0 != 0
    Delete "$INSTDIR\SetupCheck.exe"
    ${If} $0 == 3
      MessageBox MB_ICONSTOP "На ПК уже установлена более новая версия TaktDex." /SD IDOK
    ${Else}
      MessageBox MB_ICONSTOP "Установка не завершена. Закройте TaktDex, проверьте доступ к dl.google.com и повторите попытку с официальным установщиком." /SD IDOK
    ${EndIf}
    SetErrorLevel 1
    Abort
  ${EndIf}
  ClearErrors
  File "/oname=DxE.exe" "..\dist\WindowsStart.exe"
  Delete "$INSTDIR\SetupCheck.exe"
  File "/oname=LICENSE.txt" "..\LICENSE"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  Delete "$SMPROGRAMS\D×E.lnk"
  CreateShortcut "$SMPROGRAMS\TaktDex.lnk" "$INSTDIR\DxE.exe"
  WriteRegStr HKCU "${APPKEY}" "DisplayName" "TaktDex"
  WriteRegStr HKCU "${APPKEY}" "Publisher" "DMTRXEFMV"
  WriteRegStr HKCU "${APPKEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${APPKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${APPKEY}" "DisplayIcon" "$INSTDIR\DxE.exe"
  WriteRegStr HKCU "${APPKEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "${APPKEY}" "URLInfoAbout" "https://github.com/DMTRXEFMV/TaktDex"
  WriteRegDWORD HKCU "${APPKEY}" "NoModify" 1
  WriteRegDWORD HKCU "${APPKEY}" "NoRepair" 1
  IfErrors 0 +3
    SetErrorLevel 1
    Abort
SectionEnd

Section "Uninstall"
  SetShellVarContext current
  StrCpy $INSTDIR "$LOCALAPPDATA\Programs\DxE"
  !insertmacro CheckRunning
  Delete "$SMPROGRAMS\D×E.lnk"
  Delete "$SMPROGRAMS\TaktDex.lnk"
  DeleteRegValue HKCU "${RUNKEY}" "DxE"
  DeleteRegKey HKCU "${APPKEY}"
  Delete "$INSTDIR\DxE.exe"
  Delete "$INSTDIR\LICENSE.txt"
  Delete "$INSTDIR\packages\DxE-????????.deck"
  Delete "$INSTDIR\packages\DxE-????????.deck.failed"
  RMDir "$INSTDIR\packages"
  FindFirst $0 $1 "$INSTDIR\build-*"
  ${While} $1 != ""
    Delete "$INSTDIR\$1\DeckApp.exe"
    Delete "$INSTDIR\$1\panel.html"
    Delete "$INSTDIR\$1\DxE.apk"
    RMDir "$INSTDIR\$1"
    FindNext $0 $1
  ${EndWhile}
  FindClose $0
  Delete "$INSTDIR\platform-tools\adb.exe"
  Delete "$INSTDIR\platform-tools\AdbWinApi.dll"
  Delete "$INSTDIR\platform-tools\AdbWinUsbApi.dll"
  Delete "$INSTDIR\platform-tools\NOTICE.txt"
  RMDir "$INSTDIR\platform-tools"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
SectionEnd
