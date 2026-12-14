$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
dotnet restore Talos.sln
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
dotnet build Talos.sln -c Debug --no-restore -m:1
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
dotnet build Talos.sln -c Release --no-restore -m:1
exit $LASTEXITCODE
