namespace Talos.Core;

public sealed class RecoveryService(IPrintEnvironment environment)
{
    public async Task<RecoveryResult> RecoverUsbAsync(string printerName, string deviceId, string expectedPort,
        bool cancelJobs, TimeSpan timeout, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(printerName) || string.IsNullOrWhiteSpace(deviceId) ||
            !deviceId.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(expectedPort) || !expectedPort.StartsWith("USB", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Identificadores de impressora, dispositivo e porta USB são obrigatórios.");
        if (timeout <= TimeSpan.Zero || timeout > TimeSpan.FromMinutes(5)) throw new ArgumentOutOfRangeException(nameof(timeout));
        var steps = new List<RecoveryStep>();
        string? original = null;
        try
        {
            var before = await environment.CaptureAsync(cancellationToken);
            var queue = before.Printers.SingleOrDefault(p => p.Name.Equals(printerName, StringComparison.OrdinalIgnoreCase));
            var device = before.Devices.SingleOrDefault(d => d.InstanceId.Equals(deviceId, StringComparison.OrdinalIgnoreCase));
            if (queue is null || device is null || !device.IsPresent || !string.Equals(device.Service, "usbprint", StringComparison.OrdinalIgnoreCase))
                return Fail("Identificação", "Fila ou dispositivo usbprint presente não confirmado.");
            original = queue.Port;
            // A identidade da porta deve vir do monitor USB, nunca apenas do nome USB00x.
            if (before.Ports.Any(p => p.Name.Equals(expectedPort, StringComparison.OrdinalIgnoreCase) &&
                p.PhysicalDeviceId is not null && !p.PhysicalDeviceId.Equals(deviceId, StringComparison.OrdinalIgnoreCase)))
                return Fail("Identificação", "A porta esperada pertence a outro dispositivo.");
            steps.Add(new("Identificação", true, $"{deviceId}; porta esperada {expectedPort}"));
            if (cancelJobs && queue.PendingJobs > 0)
            {
                await environment.CancelJobsAsync(printerName, cancellationToken);
                steps.Add(new("Trabalhos", true, $"Cancelados somente os {queue.PendingJobs} trabalho(s) de {printerName}."));
            }
            await environment.RestartDeviceAsync(deviceId, cancellationToken);
            steps.Add(new("Dispositivo", true, "Reinicialização seletiva concluída."));
            await environment.ScanHardwareAsync(deviceId, cancellationToken);
            steps.Add(new("Enumeração", true, "Verificação de alterações concluída."));
            var scanned = await environment.CaptureAsync(cancellationToken);
            if (!HasConfirmedPort(scanned))
            {
                await environment.RestartSpoolerAsync(cancellationToken);
                steps.Add(new("Spooler", true, "Serviço reiniciado para recuperar a porta."));
            }
            else steps.Add(new("Spooler", true, "Reinício dispensado; porta já confirmada."));
            var deadline = DateTimeOffset.UtcNow + timeout;
            Snapshot after;
            do
            {
                cancellationToken.ThrowIfCancellationRequested();
                after = await environment.CaptureAsync(cancellationToken);
                if (HasConfirmedPort(after)) break;
                var remaining = deadline - DateTimeOffset.UtcNow;
                if (remaining > TimeSpan.Zero) await Task.Delay(remaining < TimeSpan.FromMilliseconds(300) ? remaining : TimeSpan.FromMilliseconds(300), cancellationToken);
            } while (DateTimeOffset.UtcNow < deadline);
            if (!HasConfirmedPort(after))
                return Fail("Porta", "Porta não recuperada com identidade confirmada dentro do prazo.");
            steps.Add(new("Porta", true, $"{expectedPort} confirmada para {deviceId}."));
            if (!queue.Port.Equals(expectedPort, StringComparison.OrdinalIgnoreCase))
            {
                await environment.SetPrinterPortAsync(printerName, expectedPort, cancellationToken);
                steps.Add(new("Associação", true, $"{printerName}: {queue.Port} → {expectedPort}."));
            }
            var final = await environment.CaptureAsync(cancellationToken);
            if (final.Printers.FirstOrDefault(p => p.Name.Equals(printerName, StringComparison.OrdinalIgnoreCase))?.Port
                    .Equals(expectedPort, StringComparison.OrdinalIgnoreCase) != true ||
                !final.Ports.Any(p => p.Name.Equals(expectedPort, StringComparison.OrdinalIgnoreCase) && p.IsAvailable &&
                    p.PhysicalDeviceId?.Equals(deviceId, StringComparison.OrdinalIgnoreCase) == true) ||
                !final.Devices.Any(d => d.InstanceId.Equals(deviceId, StringComparison.OrdinalIgnoreCase) && d.IsPresent) ||
                !final.SpoolerStatus.Equals("Running", StringComparison.OrdinalIgnoreCase))
                return Fail("Validação", "Fila, porta, dispositivo e Spooler não foram confirmados em conjunto.");
            steps.Add(new("Validação", true, "Associação confirmada; impressão física requer confirmação do usuário."));
            return new(true, steps, original, expectedPort);
        }
        catch (OperationCanceledException) { steps.Add(new("Cancelamento", false, "Operação cancelada.")); return new(false, steps, original, null); }
        catch (Exception ex) { return Fail("Falha", ex.Message); }

        RecoveryResult Fail(string name, string detail)
        {
            steps.Add(new(name, false, detail));
            return new(false, steps, original, null);
        }
        bool HasConfirmedPort(Snapshot snapshot) => snapshot.Ports.Any(p =>
            p.Name.Equals(expectedPort, StringComparison.OrdinalIgnoreCase) && p.IsAvailable &&
            p.PhysicalDeviceId?.Equals(deviceId, StringComparison.OrdinalIgnoreCase) == true);
    }
}
