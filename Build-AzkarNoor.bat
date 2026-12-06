@echo off
setlocal
cd /d "%~dp0"
title Azkar Noor - Build
echo.
echo  ==========================================
echo    Azkar Noor - building AzkarNoor.exe
echo  ==========================================
echo.

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo  [X] The C# compiler that ships with Windows was not found.
  echo      Turn on ".NET Framework 4.8" from "Turn Windows features on or off".
  echo.
  pause
  exit /b 1
)

"%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 ^
  /out:"AzkarNoor.exe" ^
  /win32icon:"src\app.ico" ^
  /win32manifest:"src\app.manifest" ^
  /resource:"src\app.ico",AzkarNoor.app.ico ^
  /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll ^
  "src\AzkarNoor.cs"

if errorlevel 1 (
  echo.
  echo  [X] Build failed. Take a screenshot of the messages above and send it.
  echo.
  pause
  exit /b 1
)

echo.
echo  [OK] Done! AzkarNoor.exe is ready in this folder.
echo       You can now delete the "src" folder and this file if you like.
echo.
pause
