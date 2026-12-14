using System.Text.Json;

namespace Talos.Core;

public static class ReportService
{
    public static string ToJson(Diagnosis diagnosis, bool anonymize = false)
        => JsonSerializer.Serialize(anonymize ? Anonymize(diagnosis) : diagnosis, new JsonSerializerOptions { WriteIndented = true });

    public static string ToText(Diagnosis diagnosis, bool anonymize = false)
    {
        var source = anonymize ? Anonymize(diagnosis) : diagnosis;
        var lines = new List<string> { "TALOS — DIAGNÓSTICO", $"Data: {source.Snapshot.CapturedAt:O}",
            $"Computador: {source.Snapshot.Computer}", $"Windows: {source.Snapshot.WindowsVersion}",
            $"Arquitetura: {source.Snapshot.Architecture}", $"Administrador: {source.Snapshot.IsAdministrator}",
            $"Spooler: {source.Snapshot.SpoolerStatus}", "", "IMPRESSORAS" };
        lines.AddRange(source.Snapshot.Printers.Select(p => $"{p.Name} | {p.Driver} | {p.Port} | {p.Status} | trabalhos: {p.PendingJobs}"));
        lines.Add("PORTAS");
        lines.AddRange(source.Snapshot.Ports.Select(p => $"{p.Name} | {p.Monitor} | enumerada: {p.IsAvailable} | dispositivo: {p.PhysicalDeviceId}"));
        lines.Add("DISPOSITIVOS");
        lines.AddRange(source.Snapshot.Devices.Select(d => $"{d.Name} | {d.InstanceId} | presente: {d.IsPresent} | erro: {d.ProblemCode}"));
        lines.Add("SERVIÇOS");
        lines.AddRange(source.Snapshot.Services.Select(s => $"{s.Name} | {s.Status} | {s.StartMode}"));
        lines.Add("EVENTOS");
        lines.AddRange(source.Snapshot.Events.Select(e => $"{e.Time:O} | {e.Log} | {e.Provider} | ID {e.Id} | nível {e.Level}"));
        lines.Add("SETUPAPI");
        lines.AddRange(source.Snapshot.SetupApiEvidence);
        lines.Add("RESULTADOS");
        lines.AddRange(source.Findings.Select(f => $"[{f.Severity}] {f.Code}: {f.Description} | {f.Evidence} | {f.Device}"));
        return string.Join(Environment.NewLine, lines) + Environment.NewLine;
    }

    public static string ToCsv(Diagnosis diagnosis, bool anonymize = false)
    {
        var source = anonymize ? Anonymize(diagnosis) : diagnosis;
        var lines = new List<string> { "Nivel;Codigo;Descricao;Evidencia;Dispositivo;Confianca;Acao" };
        lines.AddRange(source.Findings.Select(f => string.Join(';', new[] { f.Severity.ToString(), f.Code,
            f.Description, f.Evidence, f.Device ?? "", f.Confidence, f.Action ?? "" }.Select(Escape))));
        return string.Join(Environment.NewLine, lines) + Environment.NewLine;
    }
    private static string Escape(string value) => "\"" + value.Replace("\"", "\"\"").Replace("\r", " ").Replace("\n", " ") + "\"";
    public static Diagnosis Anonymize(Diagnosis diagnosis)
    {
        var snapshot = diagnosis.Snapshot;
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        void Add(string? original, string label)
        {
            if (!string.IsNullOrWhiteSpace(original) && !map.ContainsKey(original)) map[original] = label;
        }
        Add(snapshot.Computer, "COMPUTADOR-1");
        var number = 0;
        foreach (var device in snapshot.Devices) Add(device.InstanceId, $"DISPOSITIVO-{++number}");
        number = 0;
        foreach (var printer in snapshot.Printers) { Add(printer.Name, $"IMPRESSORA-{++number}"); Add(printer.ShareName, $"COMPARTILHAMENTO-{number}"); }
        string Clean(string? value)
        {
            if (value is null) return "";
            foreach (var item in map.OrderByDescending(x => x.Key.Length)) value = value.Replace(item.Key, item.Value, StringComparison.OrdinalIgnoreCase);
            return value;
        }
        return new Diagnosis(snapshot with
        {
            Computer = Clean(snapshot.Computer),
            Printers = snapshot.Printers.Select(p => p with { Name = Clean(p.Name), ShareName = Clean(p.ShareName), PhysicalDeviceId = Clean(p.PhysicalDeviceId) }).ToArray(),
            Ports = snapshot.Ports.Select(p => p with { PhysicalDeviceId = Clean(p.PhysicalDeviceId) }).ToArray(),
            Devices = snapshot.Devices.Select(d => d with { InstanceId = Clean(d.InstanceId), ParentId = Clean(d.ParentId), Location = Clean(d.Location), HardwareIds = [], Children = [] }).ToArray(),
            SetupApiEvidence = ["Evidências SetupAPI omitidas na versão anonimizada."]
        }, diagnosis.Findings.Select(f => f with { Evidence = Clean(f.Evidence), Device = Clean(f.Device) }).ToArray());
    }
}
