namespace Talos.Core;

public static class UsbIdentity
{
    public static (string? Vid, string? Pid) Parse(string? instanceId)
    {
        if (string.IsNullOrWhiteSpace(instanceId)) return (null, null);
        var match = System.Text.RegularExpressions.Regex.Match(instanceId,
            @"VID_([0-9A-F]{4}).*?PID_([0-9A-F]{4})",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
        return match.Success ? (match.Groups[1].Value.ToUpperInvariant(), match.Groups[2].Value.ToUpperInvariant()) : (null, null);
    }
    public static bool IsUsbPrintChild(DeviceInfo d) => d.InstanceId.StartsWith("USBPRINT\\", StringComparison.OrdinalIgnoreCase);
}

public sealed class DiagnosisService(IPrintEnvironment environment)
{
    public async Task<Diagnosis> RunAsync(CancellationToken cancellationToken)
    {
        var snapshot = await environment.CaptureAsync(cancellationToken);
        return new Diagnosis(snapshot, Analyze(snapshot));
    }

    public static IReadOnlyList<Finding> Analyze(Snapshot snapshot)
    {
        var result = new List<Finding>();
        if (!snapshot.SpoolerStatus.Equals("Running", StringComparison.OrdinalIgnoreCase))
            result.Add(new(Severity.Error, "SPOOLER_STOPPED", "Serviço de impressão não está em execução.",
                snapshot.SpoolerStatus, null, "Serviço parado ou com falha.", "Alta", "Iniciar Spooler"));
        foreach (var source in snapshot.UnavailableSources)
            result.Add(new(Severity.Unverified, "SOURCE_UNAVAILABLE", $"Fonte indisponível: {source}",
                source, null, null, "Alta", null));
        if (snapshot.IsAdministrator == false)
            result.Add(new(Severity.Unverified, "ADMIN_REQUIRED_FOR_REPAIR", "Consultas disponíveis; reparos administrativos exigirão elevação.",
                "Processo sem privilégios administrativos", null, null, "Alta", null));
        foreach (var evt in snapshot.Events.Where(e => e.Level == 2 &&
            (e.Log.Contains("PrintService", StringComparison.OrdinalIgnoreCase) || e.Provider.Contains("Spooler", StringComparison.OrdinalIgnoreCase))).Take(20))
            result.Add(new(Severity.Attention, "RECENT_PRINT_EVENT", "Evento recente de erro no subsistema de impressão.",
                $"{evt.Time:O}; {evt.Log}; {evt.Provider}; ID {evt.Id}", null, "Verificar detalhes no Visualizador de Eventos.", "Baixa", "Consultar eventos"));
        var installedDrivers = snapshot.Drivers.Select(d => d.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var port in snapshot.Ports.Where(p => p.Name.StartsWith("USB", StringComparison.OrdinalIgnoreCase) && !p.IsAvailable))
            result.Add(new(Severity.Attention, "USB_PORT_NOT_ENUMERATED", "Porta USB registrada, mas ausente da enumeração do Spooler.",
                port.Name, port.PhysicalDeviceId, "Dispositivo ou monitor USB não enumerado.", "Alta", "Reenumerar dispositivo"));
        foreach (var printer in snapshot.Printers)
        {
            if (!installedDrivers.Contains(printer.Driver))
                result.Add(new(Severity.Attention, "DRIVER_MISSING", "Driver da fila não foi encontrado na enumeração.",
                    printer.Driver, printer.Name, "Driver ausente ou enumeração incompleta.", "Média", "Consultar drivers"));
            if (printer.Port.StartsWith("USB", StringComparison.OrdinalIgnoreCase) &&
                !snapshot.Ports.Any(p => p.Name.Equals(printer.Port, StringComparison.OrdinalIgnoreCase) && p.IsAvailable))
                result.Add(new(Severity.Error, "PORT_MISSING", "Porta USB da fila não está disponível no Spooler.",
                    printer.Port, printer.Name, "Porta ausente ou dispositivo não enumerado.", "Alta", "Diagnosticar USB"));
            if (printer.PendingJobs > 0 && printer.Status.Contains("Error", StringComparison.OrdinalIgnoreCase))
                result.Add(new(Severity.Attention, "JOBS_ERROR", "Fila tem trabalhos pendentes e status de erro.",
                    $"{printer.PendingJobs} trabalho(s)", printer.Name, "Trabalho travado ou dispositivo indisponível.", "Média", "Abrir fila"));
            var port = snapshot.Ports.FirstOrDefault(p => p.Name.Equals(printer.Port, StringComparison.OrdinalIgnoreCase));
            if (port?.PhysicalDeviceId is { } id && printer.PhysicalDeviceId is { } queueId &&
                !id.Equals(queueId, StringComparison.OrdinalIgnoreCase))
                result.Add(new(Severity.Error, "PORT_MISMATCH", "Fila associada a uma porta de outro dispositivo.",
                    $"Fila: {queueId}; porta: {id}", printer.Name, "Associação de porta incorreta.", "Alta", "Reparo guiado"));
        }
        foreach (var device in snapshot.Devices.Where(d => d.InstanceId.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase)
            && d.Service?.Equals("usbprint", StringComparison.OrdinalIgnoreCase) == true))
        {
            if (!device.IsPresent)
            {
                result.Add(new(Severity.Unverified, "USB_DISCONNECTED", "Dispositivo USB não está presente.",
                    device.InstanceId, device.Name, "Dispositivo desconectado ou histórico antigo.", "Alta", null));
                continue;
            }
            if (!snapshot.Devices.Any(d => UsbIdentity.IsUsbPrintChild(d) &&
                (d.ParentId?.Equals(device.InstanceId, StringComparison.OrdinalIgnoreCase) == true ||
                 d.InstanceId.Contains(device.Name.Replace(" ", ""), StringComparison.OrdinalIgnoreCase))))
                result.Add(new(Severity.Attention, "USBPRINT_CHILD_MISSING", "Dispositivo de impressão USB filho não identificado.",
                    device.InstanceId, device.Name, "Enumeração incompleta ou interface não exposta.", "Média", "Reenumerar dispositivo"));
        }
        if (result.Count == 0) result.Add(new(Severity.Normal, "NO_FINDINGS", "Nenhum problema identificado nas fontes consultadas.",
            "Diagnóstico concluído", null, null, "Média", null));
        return result;
    }
}
