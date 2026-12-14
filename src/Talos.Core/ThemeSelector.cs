namespace Talos.Core;

public static class ThemeSelector
{
    public static string Resolve(string selection, int? appsUseLightTheme)
        => selection switch
        {
            "Claro" => "Light",
            "Escuro" => "Dark",
            "Automático" => appsUseLightTheme == 1 ? "Light" : "Dark",
            _ => throw new ArgumentOutOfRangeException(nameof(selection))
        };
}
