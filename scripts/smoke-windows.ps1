$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName System.Windows.Forms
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
    $window = [System.Windows.Automation.AutomationElement]::FromHandle($process.MainWindowHandle)
    $idProperty = [System.Windows.Automation.AutomationElement]::AutomationIdProperty
    $controlProperty = [System.Windows.Automation.AutomationElement]::ControlTypeProperty
    $tabs = $window.FindFirst([System.Windows.Automation.TreeScope]::Descendants,
        [System.Windows.Automation.PropertyCondition]::new($idProperty, 'MainTabs'))
    if ($null -eq $tabs) { throw 'Controle de abas não encontrado.' }
    $items = $tabs.FindAll([System.Windows.Automation.TreeScope]::Descendants,
        [System.Windows.Automation.PropertyCondition]::new($controlProperty, [System.Windows.Automation.ControlType]::TabItem))
    if ($items.Count -ne 14) { throw "Esperadas 14 telas; encontradas $($items.Count)." }
    foreach ($item in $items) {
        $selection = $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern)
        $selection.Select()
        Start-Sleep -Milliseconds 150
        if (-not $selection.Current.IsSelected) { throw "Falha ao abrir a tela $($item.Current.Name)." }
        if ($process.HasExited) { throw "Talos encerrou ao abrir $($item.Current.Name)." }
    }
    Write-Host 'As 14 telas foram abertas pela automação de interface.'
    $settingsTab = @($items | Where-Object { $_.Current.Name -eq 'Configurações' })[0]
    if ($null -eq $settingsTab) { throw 'A aba Configurações não foi localizada.' }
    $settingsTab.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    $theme = $window.FindFirst([System.Windows.Automation.TreeScope]::Descendants,
        [System.Windows.Automation.PropertyCondition]::new($idProperty, 'ThemeSelector'))
    if ($null -eq $theme) { throw 'Seletor de tema não encontrado.' }
    $theme.SetFocus()
    [System.Windows.Forms.SendKeys]::SendWait('{HOME}')
    foreach ($name in @('Automático', 'Claro', 'Escuro')) {
        $current = $theme.GetCurrentPattern([System.Windows.Automation.SelectionPattern]::Pattern).Current.GetSelection()
        if ($current.Count -ne 1 -or $current[0].Current.Name -ne $name) {
            throw "Tema esperado: $name; tema exibido: $($current[0].Current.Name)."
        }
        if ($process.HasExited) { throw "Talos encerrou ao escolher o tema $name." }
        if ($name -ne 'Escuro') { [System.Windows.Forms.SendKeys]::SendWait('{DOWN}'); Start-Sleep -Milliseconds 200 }
    }
    Write-Host 'Os modos Automático, Claro e Escuro foram selecionados.'
}
finally {
    if (-not $process.HasExited) {
        $null = $process.CloseMainWindow()
        if (-not $process.WaitForExit(5000)) { Stop-Process -Id $process.Id -Force }
    }
}
