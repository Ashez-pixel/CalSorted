@echo off
setlocal
cd /d "%~dp0"
where dotnet.exe >nul 2>&1 || goto :sdk
where node.exe >nul 2>&1 || goto :node
node -e "if(+process.versions.node.split('.')[0]<22) process.exit(1)" || goto :node
if not exist "node_modules\@larksuiteoapi\lark-mcp\dist\cli.js" (
  call npm.cmd ci --ignore-scripts --no-audit --no-fund || goto :fail
)
dotnet publish src\CalSorted.csproj -c Release -o build -p:DebugType=None || goto :fail
if /i "%~1"=="--build-only" exit /b 0
start "" "%~dp0build\CalSorted.exe" 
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
