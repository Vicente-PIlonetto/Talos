$ErrorActionPreference = 'Stop'
$app = Join-Path $PSScriptRoot '..\src\Talos.App\bin\Release\net10.0-windows\win-x64\publish\Talos.exe'
if (-not (Test-Path $app)) { throw 'Talos.exe não encontrado.' }
$process = Start-Process -FilePath $app -PassThru
try {
    $deadline = (Get-Date).AddSeconds(20)
    do {
        Start-Sleep -Milliseconds 500
        $process.Refresh()
        if ($process.HasExited) { throw "Talos encerrou na inicialização: $($process.ExitCode)" }
    } while ($process.MainWindowHandle -eq [IntPtr]::Zero -and (Get-Date) -lt $deadline)
    if ($process.MainWindowHandle -eq [IntPtr]::Zero) { throw 'Janela principal não foi criada em 20 segundos.' }
    if ($process.MainWindowTitle -notlike 'Talos*') { throw "Título inesperado: $($process.MainWindowTitle)" }
    Write-Host 'Janela principal criada com sucesso.'
}
finally {
    if (-not $process.HasExited) {
        $null = $process.CloseMainWindow()
        if (-not $process.WaitForExit(5000)) { Stop-Process -Id $process.Id -Force }
    }
}
