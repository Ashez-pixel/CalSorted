@echo off
setlocal
cd /d "%~dp0"
where dotnet.exe >nul 2>&1 || goto :sdk
dotnet publish src\CalSorted.csproj -c Release -o build -p:DebugType=None || goto :fail
if /i "%~1"=="--build-only" exit /b 0
start "" "%~dp0build\CalSorted.exe" --demo
exit /b 0
:sdk
echo Install the .NET 9 SDK from https://dotnet.microsoft.com/download/dotnet/9.0
goto :fail
:node
echo Install Node.js 22 or 24 from https://nodejs.org/
:fail
echo Check README.md for setup instructions.
pause
exit /b 1
