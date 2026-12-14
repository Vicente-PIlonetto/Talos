@echo off
setlocal
cd /d "%~dp0"
dotnet restore Talos.sln || exit /b %errorlevel%
dotnet build Talos.sln -c Debug --no-restore -m:1 || exit /b %errorlevel%
dotnet test Talos.sln -c Debug --no-build -m:1 || exit /b %errorlevel%
dotnet build Talos.sln -c Release --no-restore -m:1 || exit /b %errorlevel%
dotnet test Talos.sln -c Release --no-build -m:1 || exit /b %errorlevel%
exit /b 0
