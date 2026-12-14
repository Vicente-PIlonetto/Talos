@echo off
setlocal
cd /d "%~dp0"
call publish.bat || exit /b %errorlevel%
if not exist dist mkdir dist
powershell.exe -NoProfile -NonInteractive -Command "$files=Get-ChildItem -LiteralPath 'src\Talos.App\bin\Release\net10.0-windows\win-x64\publish' -File | Where-Object { $_.Extension -ne '.pdb' }; Compress-Archive -Path $files.FullName -DestinationPath 'dist\TalosPortable.zip' -Force"
if errorlevel 1 exit /b %errorlevel%
where makensis >nul 2>&1
if %errorlevel% equ 0 (
  makensis installer\Talos.nsi
) else (
  "C:\Program Files (x86)\NSIS\makensis.exe" installer\Talos.nsi
)
if errorlevel 1 exit /b %errorlevel%
if not exist dist\TalosSetup.exe exit /b 1
if not exist dist\TalosPortable.zip exit /b 1
exit /b 0
