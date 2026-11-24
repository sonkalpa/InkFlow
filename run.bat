@echo off
setlocal
cd /d "%~dp0InkFlow"

set "OUTDIR=%CD%\src\InkFlow.App\bin\Release\net9.0-windows"
set "EXE=%OUTDIR%\InkFlow.exe"

where dotnet >nul 2>nul
if errorlevel 1 (
    echo .NET 9 SDK was not found.
    echo Install it from https://dotnet.microsoft.com/download/dotnet/9.0
    pause
    exit /b 1
)

tasklist /FI "IMAGENAME eq InkFlow.exe" 2>nul | find /I "InkFlow.exe" >nul
if not errorlevel 1 (
    echo InkFlow is already running. Bringing it to the front...
    powershell -NoProfile -Command "$p = Get-Process -Name InkFlow -ErrorAction SilentlyContinue | Select-Object -First 1; if ($p) { (New-Object -ComObject WScript.Shell).AppActivate($p.Id) | Out-Null }" >nul 2>nul
    exit /b 0
)

echo Building InkFlow - Release...
dotnet build "InkFlow.sln" -c Release --nologo -v minimal
if errorlevel 1 (
    echo.
    echo Build failed. InkFlow was not launched.
    pause
    exit /b 1
)

if not exist "%EXE%" (
    echo.
    echo Release build not found at:
    echo   %EXE%
    pause
    exit /b 1
)

echo Launching the current Release build...
start "" /D "%OUTDIR%" "%EXE%"
exit /b 0
