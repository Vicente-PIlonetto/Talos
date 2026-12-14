@echo off
setlocal
cd /d "%~dp0"
dotnet restore Talos.sln || exit /b %errorlevel%
dotnet publish src\Talos.App\Talos.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -m:1 || exit /b %errorlevel%
if not exist "src\Talos.App\bin\Release\net10.0-windows\win-x64\publish\Talos.exe" exit /b 1
exit /b 0
