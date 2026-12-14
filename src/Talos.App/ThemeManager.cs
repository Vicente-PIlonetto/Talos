using System.Windows;
using Microsoft.Win32;
using Talos.Core;

namespace Talos.App;

public static class ThemeManager
{
    private static string? _current;
    public static string Resolve(string selection, int? appsUseLightTheme = null)
    {
        var value = appsUseLightTheme;
        if (selection == "Automático" && value is null)
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            value = key?.GetValue("AppsUseLightTheme") as int?;
        }
        return ThemeSelector.Resolve(selection, value);
    }
    public static void Apply(string selection)
    {
        var resolved = Resolve(selection);
        if (resolved == _current) return;
        var dictionaries = Application.Current.Resources.MergedDictionaries;
        var old = dictionaries.FirstOrDefault(d => d.Source?.OriginalString.Contains("Themes/Light.xaml") == true ||
            d.Source?.OriginalString.Contains("Themes/Dark.xaml") == true);
        if (old != null) dictionaries.Remove(old);
        dictionaries.Insert(0, new ResourceDictionary { Source = new Uri($"Themes/{resolved}.xaml", UriKind.Relative) });
        _current = resolved;
    }
}
