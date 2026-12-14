using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using Talos.Core;

namespace Talos.Windows;

public sealed class WindowsEnvironment : IPrintEnvironment
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(60);
    public WindowsEnvironment(TimeSpan? timeout = null) { if (timeout is not null) Timeout = timeout.Value; }

    public async Task<Snapshot> CaptureAsync(CancellationToken cancellationToken)
    {
        var json = await PowerShellAsync(CaptureScript, null, cancellationToken);
        var dto = JsonSerializer.Deserialize<CaptureDto>(json, JsonOptions)
            ?? throw new InvalidDataException("Resposta vazia do inventário de impressão.");
        var devices = dto.Devices ?? [];
        IReadOnlyList<PrinterInfo> nativePrinters;
        IReadOnlyList<PortInfo> nativePorts;
        try { nativePrinters = await Task.Run(NativeSpooler.Printers, cancellationToken).WaitAsync(TimeSpan.FromSeconds(5), cancellationToken); }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch { nativePrinters = []; }
        try { nativePorts = await Task.Run(NativeSpooler.Ports, cancellationToken).WaitAsync(TimeSpan.FromSeconds(5), cancellationToken); }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch { nativePorts = []; }
        var availablePorts = nativePorts.Count > 0 ? nativePorts : (dto.Ports ?? []).Select(p => new PortInfo(p.Name ?? "", p.Monitor ?? "", null, true, p.Description, p.Address, p.TcpPort)).ToArray();
        var ports = availablePorts.Select(p => new PortInfo(p.Name, p.Monitor,
            devices.FirstOrDefault(d => d.ParentId is not null && d.InstanceId?.StartsWith("USBPRINT\\", StringComparison.OrdinalIgnoreCase) == true &&
                d.InstanceId.Contains("&" + p.Name, StringComparison.OrdinalIgnoreCase))?.ParentId,
            true, p.Description,
            (dto.Ports ?? []).FirstOrDefault(x => x.Name?.Equals(p.Name, StringComparison.OrdinalIgnoreCase) == true)?.Address,
            (dto.Ports ?? []).FirstOrDefault(x => x.Name?.Equals(p.Name, StringComparison.OrdinalIgnoreCase) == true)?.TcpPort)).Concat((dto.RegistryPorts ?? []).Where(name => !availablePorts.Any(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                .Select(name => new PortInfo(name, "USB Monitor (registro)", null, false, "Registrada, ausente no Spooler"))).ToArray();
        var printers = nativePrinters.Count > 0 ? nativePrinters : (dto.Printers ?? []).Select(p => new PrinterInfo(p.Name ?? "", p.Driver ?? "", p.Port ?? "", p.Status ?? "Desconhecido",
            p.IsDefault, p.IsShared, p.PendingJobs, p.ShareName)).ToArray();
        printers = printers.Select(p =>
        {
            var port = ports.FirstOrDefault(x => x.Name.Equals(p.Port, StringComparison.OrdinalIgnoreCase));
            var pnp = (dto.PrinterPnp ?? []).FirstOrDefault(x => x.Name?.Equals(p.Name, StringComparison.OrdinalIgnoreCase) == true)?.PnpDeviceId;
            var physicalId = pnp?.StartsWith("USBPRINT\\", StringComparison.OrdinalIgnoreCase) == true
                ? devices.FirstOrDefault(d => d.InstanceId?.Equals(pnp, StringComparison.OrdinalIgnoreCase) == true)?.ParentId
                : pnp?.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase) == true ? pnp : null;
            return p with { PhysicalDeviceId = physicalId,
                ConnectionOverride = port?.Address is not null ? ConnectionKind.Network : p.ConnectionOverride };
        }).ToArray();
        return new Snapshot(DateTimeOffset.Now, Environment.MachineName, dto.WindowsVersion ?? Environment.OSVersion.VersionString,
            printers,
            ports, devices.Select(d => new DeviceInfo(d.InstanceId ?? "", d.Name ?? "", d.Manufacturer, d.IsPresent,
                d.Service, d.ProblemCode, d.ParentId, d.Location, d.ClassName, d.Driver, d.HardwareIds, d.Children)).ToArray(),
            (dto.Drivers ?? []).Select(d => new DriverInfo(d.Name ?? "", d.Environment ?? "", d.Manufacturer, d.Version)).ToArray(),
            dto.SpoolerStatus ?? "Desconhecido", dto.UnavailableSources ?? [])
        {
            Architecture = dto.Architecture ?? "",
            IsAdministrator = dto.IsAdministrator,
            Events = dto.Events ?? [],
            Services = dto.Services ?? [],
            SetupApiEvidence = dto.SetupApiEvidence ?? []
        };
    }

    public async Task CancelJobsAsync(string printer, CancellationToken cancellationToken)
        => await PowerShellAsync("Get-PrintJob -PrinterName $v.printer -ErrorAction Stop | Remove-PrintJob -ErrorAction Stop", new { printer }, cancellationToken);

    public async Task RestartDeviceAsync(string instanceId, CancellationToken cancellationToken)
    {
        if (!instanceId.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("Somente dispositivo USB específico.");
        await NativeCommandAsync("pnputil.exe", ["/restart-device", instanceId], cancellationToken);
    }
    public async Task ScanHardwareAsync(string instanceId, CancellationToken cancellationToken)
        => await NativeCommandAsync("pnputil.exe", ["/scan-devices", "/instanceid", instanceId], cancellationToken);
    public async Task RestartSpoolerAsync(CancellationToken cancellationToken)
        => await PowerShellAsync("Restart-Service -Name Spooler -ErrorAction Stop; (Get-Service Spooler).WaitForStatus('Running', [timespan]::FromSeconds(20))", null, cancellationToken);
    public async Task SetPrinterPortAsync(string printer, string port, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(printer) || string.IsNullOrWhiteSpace(port)) throw new ArgumentException("Impressora e porta são obrigatórias.");
        await PowerShellAsync("Set-Printer -Name $v.printer -PortName $v.port -ErrorAction Stop", new { printer, port }, cancellationToken);
    }

    public async Task<IReadOnlyList<JobInfo>> JobsAsync(string printer, CancellationToken cancellationToken)
    {
        var json = await PowerShellAsync("@(Get-PrintJob -PrinterName $v.printer -ErrorAction Stop | ForEach-Object { @{ Printer=$v.printer; Id=$_.ID; Document=$_.DocumentName; User=$_.UserName; Submitted=$_.SubmittedTime; Pages=$_.TotalPages; Status=$_.JobStatus.ToString() } }) | ConvertTo-Json -Compress -Depth 4", new { printer }, cancellationToken);
        return ParseArray<JobInfo>(json);
    }
    public Task CancelJobAsync(string printer, int id, CancellationToken cancellationToken)
    {
        if (id < 1) throw new ArgumentOutOfRangeException(nameof(id));
        return PowerShellAsync("Remove-PrintJob -PrinterName $v.printer -ID $v.id -ErrorAction Stop", new { printer, id }, cancellationToken);
    }
    public Task PrintWindowsTestPageAsync(string printer, CancellationToken cancellationToken)
        => PowerShellAsync("$p=Get-CimInstance Win32_Printer -ErrorAction Stop | Where-Object { $_.Name -eq $v.printer } | Select-Object -First 1; if (!$p) { throw 'Impressora não encontrada' }; $r=Invoke-CimMethod -InputObject $p -MethodName PrintTestPage -ErrorAction Stop; if ($r.ReturnValue -ne 0) { throw ('PrintTestPage: ' + $r.ReturnValue) }", new { printer }, cancellationToken);
    public Task SetDefaultPrinterAsync(string printer, CancellationToken cancellationToken)
        => Task.Run(() => NativeSpooler.SetDefaultPrinter(printer), cancellationToken);
    public Task RemovePrinterAsync(string printer, CancellationToken cancellationToken)
        => PowerShellAsync("Remove-Printer -Name $v.printer -ErrorAction Stop", new { printer }, cancellationToken);
    public Task AddTcpPortAsync(string name, string host, int port, CancellationToken cancellationToken)
    {
        PortValidation.ValidateTcp(name, host, port);
        return PowerShellAsync("Add-PrinterPort -Name $v.name -PrinterHostAddress $v.host -PortNumber $v.port -ErrorAction Stop", new { name, host, port }, cancellationToken);
    }
    public Task RemovePortAsync(string name, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Porta obrigatória.");
        return PowerShellAsync("Remove-PrinterPort -Name $v.name -ErrorAction Stop", new { name }, cancellationToken);
    }
    public Task EnableOperationalLogAsync(CancellationToken cancellationToken)
        => NativeCommandAsync("wevtutil.exe", ["sl", "Microsoft-Windows-PrintService/Operational", "/e:true"], cancellationToken);
    public static void OpenPrinterDialog(string action, string? printer = null)
    {
        var switchName = action switch { "add" => "/il", "properties" => "/p", "preferences" => "/e", "queue" => "/o", _ => throw new ArgumentException("Ação inválida.") };
        if (action != "add" && string.IsNullOrWhiteSpace(printer)) throw new ArgumentException("Impressora obrigatória.");
        var start = new ProcessStartInfo("rundll32.exe") { UseShellExecute = false };
        start.ArgumentList.Add("printui.dll,PrintUIEntry");
        start.ArgumentList.Add(switchName);
        if (printer is not null) { start.ArgumentList.Add("/n"); start.ArgumentList.Add(printer); }
        Process.Start(start)?.Dispose();
    }

    private async Task<string> PowerShellAsync(string script, object? values, CancellationToken cancellationToken)
    {
        var payload = Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(values ?? new { })));
        var preamble = "$ErrorActionPreference='Stop'; $v=[text.encoding]::UTF8.GetString([Convert]::FromBase64String('" + payload + "')) | ConvertFrom-Json; ";
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(preamble + script));
        return await RunAsync("powershell.exe", ["-NoProfile", "-NonInteractive", "-EncodedCommand", encoded], cancellationToken);
    }
    private Task<string> NativeCommandAsync(string file, IReadOnlyList<string> args, CancellationToken cancellationToken)
        => RunAsync(file, args, cancellationToken);
    private async Task<string> RunAsync(string file, IReadOnlyList<string> args, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo(file) { UseShellExecute = false, RedirectStandardOutput = true,
            RedirectStandardError = true, CreateNoWindow = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8 };
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var process = Process.Start(start) ?? throw new InvalidOperationException($"Não foi possível iniciar {file}.");
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(Timeout);
        try
        {
            var stdout = process.StandardOutput.ReadToEndAsync(limit.Token);
            var stderr = process.StandardError.ReadToEndAsync(limit.Token);
            await process.WaitForExitAsync(limit.Token);
            var output = await stdout;
            var error = await stderr;
            if (process.ExitCode != 0) throw new InvalidOperationException($"{file} retornou {process.ExitCode}: {error.Trim()}");
            return output.Trim();
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            if (cancellationToken.IsCancellationRequested) throw;
            throw new TimeoutException($"{file} excedeu o prazo de {Timeout.TotalSeconds:0} s.");
        }
    }
    private static IReadOnlyList<T> ParseArray<T>(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        using var document = JsonDocument.Parse(json);
        return document.RootElement.ValueKind == JsonValueKind.Array
            ? JsonSerializer.Deserialize<T[]>(json, JsonOptions) ?? []
            : [JsonSerializer.Deserialize<T>(json, JsonOptions)!];
    }

    private sealed class CaptureDto
    {
        public PrinterDto[]? Printers { get; set; }
        public PortDto[]? Ports { get; set; }
        public DeviceDto[]? Devices { get; set; }
        public DriverDto[]? Drivers { get; set; }
        public string? SpoolerStatus { get; set; }
        public string[]? UnavailableSources { get; set; }
        public string[]? RegistryPorts { get; set; }
        public PrinterPnpDto[]? PrinterPnp { get; set; }
        public string? WindowsVersion { get; set; }
        public string? Architecture { get; set; }
        public bool? IsAdministrator { get; set; }
        public EventInfo[]? Events { get; set; }
        public ServiceInfo[]? Services { get; set; }
        public string[]? SetupApiEvidence { get; set; }
    }
    private sealed class PrinterDto { public string? Name { get; set; } public string? Driver { get; set; } public string? Port { get; set; }
        public string? Status { get; set; } public bool IsDefault { get; set; } public bool IsShared { get; set; }
        public int PendingJobs { get; set; } public string? ShareName { get; set; } }
    private sealed class PrinterPnpDto { public string? Name { get; set; } public string? PnpDeviceId { get; set; } }
    private sealed class PortDto { public string? Name { get; set; } public string? Monitor { get; set; } public string? Description { get; set; }
        public string? Address { get; set; } public int? TcpPort { get; set; } }
    private sealed class DeviceDto { public string? InstanceId { get; set; } public string? Name { get; set; } public string? Manufacturer { get; set; }
        public bool IsPresent { get; set; } public string? Service { get; set; } public int ProblemCode { get; set; }
        public string? ParentId { get; set; } public string? Location { get; set; } public string? ClassName { get; set; }
        public string? Driver { get; set; } public string[]? HardwareIds { get; set; } public string[]? Children { get; set; } }
    private sealed class DriverDto { public string? Name { get; set; } public string? Environment { get; set; }
        public string? Manufacturer { get; set; } public string? Version { get; set; } }

    private const string CaptureScript = """
        $unavailable = [System.Collections.Generic.List[string]]::new()
        $printers = @(); $printerPnp = @(); $ports = @(); $drivers = @(); $devices = @(); $registryPorts = @(); $events = @(); $services = @(); $setupApi = @()
        try { $printers = @(Get-Printer -ErrorAction Stop | ForEach-Object { @{ Name=$_.Name; Driver=$_.DriverName; Port=$_.PortName; Status=$_.PrinterStatus.ToString(); IsDefault=([bool]$_.IsDefault); IsShared=([bool]$_.Shared); PendingJobs=([int]$_.JobCount); ShareName=$_.ShareName } }) } catch { $unavailable.Add('Impressoras: ' + $_.Exception.Message) }
        try { $printerPnp = @(Get-CimInstance Win32_Printer -ErrorAction Stop | ForEach-Object { @{ Name=$_.Name; PnpDeviceId=$_.PNPDeviceID } }) } catch { $unavailable.Add('Identidade PnP das impressoras: ' + $_.Exception.Message) }
        try { $ports = @(Get-PrinterPort -ErrorAction Stop | ForEach-Object { @{ Name=$_.Name; Monitor=$_.PortMonitor; Description=$_.Description; Address=$_.PrinterHostAddress; TcpPort=$_.PortNumber } }) } catch { $unavailable.Add('Portas: ' + $_.Exception.Message) }
        try {
          $monitor = 'HKLM:\SYSTEM\CurrentControlSet\Control\Print\Monitors\USB Monitor'
          if (Test-Path $monitor) {
            $registryPorts = @((Get-ItemProperty -Path ($monitor + '\Ports') -ErrorAction SilentlyContinue).PSObject.Properties.Name | Where-Object { $_ -match '^USB[0-9]{3,}$' })
            $registryPorts += @(Get-ChildItem -Path $monitor -Recurse -ErrorAction SilentlyContinue | Where-Object { $_.PSChildName -match '^USB[0-9]{3,}$' } | ForEach-Object { $_.PSChildName })
            $registryPorts = @($registryPorts | Sort-Object -Unique)
          }
        } catch { $unavailable.Add('Registro USB Monitor: ' + $_.Exception.Message) }
        try { $drivers = @(Get-PrinterDriver -ErrorAction Stop | ForEach-Object { @{ Name=$_.Name; Environment=$_.PrinterEnvironment; Manufacturer=$_.Manufacturer; Version=$_.MajorVersion.ToString() } }) } catch { $unavailable.Add('Drivers: ' + $_.Exception.Message) }
        try {
          $devices = @(Get-PnpDevice -ErrorAction Stop | Where-Object { $_.InstanceId -like 'USB\*' -or $_.InstanceId -like 'USBPRINT\*' } | ForEach-Object {
            $id=$_.InstanceId; $props=@{}; foreach($key in @('DEVPKEY_Device_Parent','DEVPKEY_Device_Service','DEVPKEY_Device_LocationInfo','DEVPKEY_Device_ProblemCode','DEVPKEY_Device_DriverInfPath','DEVPKEY_Device_HardwareIds','DEVPKEY_Device_Children')) { try { $props[$key]=(Get-PnpDeviceProperty -InstanceId $id -KeyName $key -ErrorAction Stop).Data } catch {} }
            @{ InstanceId=$id; Name=$_.FriendlyName; Manufacturer=$_.Manufacturer; IsPresent=($_.Present -eq $true); Service=$props['DEVPKEY_Device_Service']; ProblemCode=([int]$props['DEVPKEY_Device_ProblemCode']); ParentId=$props['DEVPKEY_Device_Parent']; Location=$props['DEVPKEY_Device_LocationInfo']; ClassName=$_.Class; Driver=$props['DEVPKEY_Device_DriverInfPath']; HardwareIds=@($props['DEVPKEY_Device_HardwareIds']); Children=@($props['DEVPKEY_Device_Children']) }
          })
        } catch { $unavailable.Add('Dispositivos PnP: ' + $_.Exception.Message) }
        $spooler = try { (Get-Service -Name Spooler -ErrorAction Stop).Status.ToString() } catch { $unavailable.Add('Spooler: ' + $_.Exception.Message); 'Desconhecido' }
        try { $os=Get-CimInstance Win32_OperatingSystem -ErrorAction Stop; $windowsVersion=$os.Caption + ' ' + $os.Version + ' (build ' + $os.BuildNumber + ')'; $architecture=$os.OSArchitecture } catch { $unavailable.Add('Versão do Windows: ' + $_.Exception.Message); $windowsVersion=[Environment]::OSVersion.VersionString; $architecture=[Environment]::Is64BitOperatingSystem.ToString() }
        $isAdmin=([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
        try { $services=@(Get-CimInstance Win32_Service -Filter "Name='Spooler' OR Name='PrintNotify'" -ErrorAction Stop | ForEach-Object { @{ Name=$_.Name; Status=$_.State; StartMode=$_.StartMode } }) } catch { $unavailable.Add('Serviços: ' + $_.Exception.Message) }
        foreach($log in @('Microsoft-Windows-PrintService/Admin','Microsoft-Windows-PrintService/Operational','System')) {
          try {
            $logInfo=Get-WinEvent -ListLog $log -ErrorAction Stop
            if (!$logInfo.IsEnabled) { $unavailable.Add($log + ' desativado'); continue }
            $items=Get-WinEvent -FilterHashtable @{ LogName=$log; StartTime=(Get-Date).AddDays(-7); Level=2,3 } -MaxEvents 30 -ErrorAction SilentlyContinue
            foreach($item in @($items)) {
              if (!$item) { continue }
              if ($log -eq 'System' -and $item.ProviderName -notmatch 'Spooler|Kernel-PnP|UserPnp|USB|Service Control Manager') { continue }
              $events += @{ Time=$item.TimeCreated.ToString('o'); Log=$log; Provider=$item.ProviderName; Id=$item.Id; Level=$item.Level }
            }
          } catch { $unavailable.Add('Eventos ' + $log + ': ' + $_.Exception.Message) }
        }
        try {
          $setupPath=Join-Path $env:windir 'inf\setupapi.dev.log'
          if (Test-Path $setupPath) { $setupApi=@(Get-Content $setupPath -Tail 1500 -ErrorAction Stop | Where-Object { $_ -match 'USBPRINT|usbprint|VID_[0-9A-F]{4}|!!!' } | Select-Object -Last 30) }
          else { $unavailable.Add('SetupAPI.dev.log ausente') }
        } catch { $unavailable.Add('SetupAPI.dev.log: ' + $_.Exception.Message) }
        @{ Printers=$printers; PrinterPnp=$printerPnp; Ports=$ports; RegistryPorts=$registryPorts; Devices=$devices; Drivers=$drivers; SpoolerStatus=$spooler; WindowsVersion=$windowsVersion; Architecture=$architecture; IsAdministrator=$isAdmin; Events=$events; Services=$services; SetupApiEvidence=$setupApi; UnavailableSources=@($unavailable) } | ConvertTo-Json -Compress -Depth 7
        """;
}
