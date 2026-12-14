using System.Text.Json;

namespace Talos.Core;

public sealed record TalosSettings
{
    public string Theme { get; init; } = "Automático";
    public int RefreshIntervalSeconds { get; init; } = 60;
    public int OperationTimeoutSeconds { get; init; } = 60;
    public int HistoryRetentionDays { get; init; } = 90;
    public bool ConfirmInterruptions { get; init; } = true;

    public TalosSettings Validate()
    {
        if (Theme is not ("Automático" or "Claro" or "Escuro")) throw new ArgumentOutOfRangeException(nameof(Theme));
        if (RefreshIntervalSeconds is < 15 or > 3600) throw new ArgumentOutOfRangeException(nameof(RefreshIntervalSeconds));
        if (OperationTimeoutSeconds is < 5 or > 300) throw new ArgumentOutOfRangeException(nameof(OperationTimeoutSeconds));
        if (HistoryRetentionDays is < 1 or > 3650) throw new ArgumentOutOfRangeException(nameof(HistoryRetentionDays));
        return this;
    }
}

public sealed class SettingsStore(string path)
{
    public TalosSettings Load()
    {
        if (!File.Exists(path)) return new TalosSettings();
        return (JsonSerializer.Deserialize<TalosSettings>(File.ReadAllText(path)) ?? new TalosSettings()).Validate();
    }
    public void Save(TalosSettings settings)
    {
        settings.Validate();
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? throw new ArgumentException("Caminho inválido."));
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temp, path, true);
    }
}
