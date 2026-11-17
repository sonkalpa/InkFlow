@echo off
setlocal
cd /d "%~dp0\InkFlow"

set EXE=src\InkFlow.App\bin\Debug\net9.0-windows\InkFlow.exe

if not exist "%EXE%" (
    echo Building InkFlow...
    dotnet build InkFlow.sln -c Debug
    if errorlevel 1 (
        echo Build failed.
        pause
        exit /b 1
    )
)

echo Launching InkFlow...
start "" "%EXE%" -WorkingDirectory "src\InkFlow.App\bin\Debug\net9.0-windows"
