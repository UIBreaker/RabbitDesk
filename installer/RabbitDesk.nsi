Unicode true
!include "MUI2.nsh"
!include "x64.nsh"
!include "WinVer.nsh"

Name "RabbitDesk ${APP_VERSION}"
OutFile "${SETUP_EXE}"
InstallDir "$LOCALAPPDATA\Programs\RabbitDesk"
InstallDirRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\RabbitDesk" "InstallLocation"
RequestExecutionLevel user
SetCompressor zlib
SetOverwrite on
Icon "${APP_ICON}"
VIProductVersion "${APP_VERSION}.0"
VIAddVersionKey /LANG=1033 "ProductName" "RabbitDesk"
VIAddVersionKey /LANG=1033 "ProductVersion" "${APP_VERSION}"
VIAddVersionKey /LANG=1033 "FileVersion" "${APP_VERSION}.0"
VIAddVersionKey /LANG=1033 "FileDescription" "RabbitDesk Windows Setup"
VIAddVersionKey /LANG=1033 "LegalCopyright" "RabbitDesk contributors"

!define MUI_ABORTWARNING
!define MUI_FINISHPAGE_RUN "$INSTDIR\RabbitDesk.exe"
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"
!insertmacro MUI_LANGUAGE "Vietnamese"

LangString UnsupportedWindows ${LANG_ENGLISH} "RabbitDesk requires Windows 10 or later on a 64-bit Intel or AMD computer."
LangString UnsupportedWindows ${LANG_VIETNAMESE} "RabbitDesk yêu cầu Windows 10 trở lên trên máy Intel hoặc AMD 64 bit."
LangString FrameworkMissing ${LANG_ENGLISH} "RabbitDesk requires the .NET Framework 4.8 Windows component. Enable or update it, then run Setup again."
LangString FrameworkMissing ${LANG_VIETNAMESE} "RabbitDesk cần thành phần Windows .NET Framework 4.8. Hãy bật hoặc cập nhật thành phần này rồi chạy lại Setup."
LangString CloseApp ${LANG_ENGLISH} "Close RabbitDesk and then try uninstalling again."
LangString CloseApp ${LANG_VIETNAMESE} "Hãy đóng RabbitDesk rồi thử gỡ cài đặt lại."

Function .onInit
    ${IfNot} ${AtLeastWin10}
    ${OrIfNot} ${IsNativeAMD64}
        MessageBox MB_OK|MB_ICONSTOP "$(UnsupportedWindows)" /SD IDOK
        SetErrorLevel 2
        Abort
    ${EndIf}
    ReadRegDWORD $0 HKLM32 "SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" "Release"
    ${If} $0 < 528040
        MessageBox MB_OK|MB_ICONSTOP "$(FrameworkMissing)" /SD IDOK
        SetErrorLevel 2
        Abort
    ${EndIf}
FunctionEnd

Section "RabbitDesk"
    SetShellVarContext current
    SetOutPath "$INSTDIR"
    File /oname=RabbitDesk.exe "${APP_EXE}"
    File /oname=NSIS-LICENSE.txt "${NSIS_LICENSE}"
    WriteUninstaller "$INSTDIR\Uninstall.exe"
    CreateShortcut "$SMPROGRAMS\RabbitDesk.lnk" "$INSTDIR\RabbitDesk.exe"
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\RabbitDesk" "DisplayName" "RabbitDesk"
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\RabbitDesk" "DisplayVersion" "${APP_VERSION}"
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\RabbitDesk" "Publisher" "RabbitDesk"
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\RabbitDesk" "InstallLocation" "$INSTDIR"
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\RabbitDesk" "DisplayIcon" "$INSTDIR\RabbitDesk.exe"
    WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\RabbitDesk" "UninstallString" '"$INSTDIR\Uninstall.exe"'
    WriteRegDWORD HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\RabbitDesk" "NoModify" 1
    WriteRegDWORD HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\RabbitDesk" "NoRepair" 1
SectionEnd

Section "Uninstall"
    SetShellVarContext current
    SetOutPath "$TEMP"
    ClearErrors
    Delete "$INSTDIR\RabbitDesk.exe"
    IfErrors inUse
    Delete "$SMPROGRAMS\RabbitDesk.lnk"
    Delete "$INSTDIR\NSIS-LICENSE.txt"
    ClearErrors
    Delete "$INSTDIR\Uninstall.exe"
    IfErrors 0 removeRegistration
    Sleep 250
    ClearErrors
    Delete "$INSTDIR\Uninstall.exe"
    IfErrors inUse
    removeRegistration:
    DeleteRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\RabbitDesk"
    RMDir "$INSTDIR"
    Goto finish
    inUse:
        MessageBox MB_OK|MB_ICONSTOP "$(CloseApp)" /SD IDOK
        SetErrorLevel 2
        Abort
    finish:
SectionEnd
