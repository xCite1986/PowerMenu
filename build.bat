@echo off
setlocal
set "DIR=%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"

if not exist "%CSC%" (
    echo [Fehler] csc.exe nicht gefunden: %CSC%
    exit /b 1
)

set "ICON_ARG="
if exist "%DIR%PowerMenu.ico" (
    set "ICON_ARG=/win32icon:"%DIR%PowerMenu.ico""
)

"%CSC%" /nologo /codepage:65001 /target:winexe /optimize+ /platform:anycpu /out:"%DIR%PowerMenu.exe" %ICON_ARG% /reference:System.dll,System.Drawing.dll,System.Windows.Forms.dll "%DIR%PowerMenu.cs"

if errorlevel 1 (
    echo [Fehler] Kompilierung fehlgeschlagen.
    exit /b 1
)

echo [OK] Erfolgreich erstellt: "%DIR%PowerMenu.exe"
endlocal
