using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using Eits.Core;

namespace Eits.Desktop;

/// <summary>
/// Swaps the application theme dictionary. Windows that pin Themes/Dark.xaml keep that palette.
/// Windows high contrast replaces the workspace brushes with system colors until it is turned off.
/// </summary>
static class AppThemeHost
{
    static bool watching;
    public static string Preference { get; private set; } = AppTheme.Dark;

    public static void Apply(string theme) => Apply(theme, SystemParameters.HighContrast);

    // Exercise the same palette switch in smoke without changing Windows accessibility settings.
    internal static void Apply(string theme, bool highContrast)

    {
        Preference = AppTheme.Normalize(theme);
        if (!watching)
        {
            watching = true;
            SystemParameters.StaticPropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(SystemParameters.HighContrast))
                    Apply(Preference);
            };
        }
        var app = Application.Current ?? throw new InvalidOperationException("Theme can be applied only while the application is running.");
        var next = highContrast ? HighContrast() : Load(Preference);
        var merged = app.Resources.MergedDictionaries;
        for (int i = 0; i < merged.Count; i++)
        {
            if (merged[i].Contains("Bg"))
            {
                merged[i] = next;
                return;
            }
        }
        merged.Insert(0, next);
    }

    static ResourceDictionary Load(string theme)
    {
        var file = theme == AppTheme.Light ? "Light.xaml" : "Dark.xaml";
        return new ResourceDictionary { Source = new Uri($"Themes/{file}", UriKind.Relative) };
    }

    static ResourceDictionary HighContrast()
    {
        var dictionary = new ResourceDictionary();
        foreach (var (key, role) in AppTheme.HighContrastRoles)
            dictionary.Add(key, Role(role));
        dictionary[SystemColors.HighlightBrushKey] = SystemColors.HighlightBrush;
        dictionary[SystemColors.HighlightTextBrushKey] = SystemColors.HighlightTextBrush;
        dictionary[SystemColors.InactiveSelectionHighlightBrushKey] = SystemColors.HighlightBrush;
        dictionary[SystemColors.InactiveSelectionHighlightTextBrushKey] = SystemColors.HighlightTextBrush;
        return dictionary;
    }

    static Brush Role(string role) => role switch
    {
        "Window" => SystemColors.WindowBrush,
        "WindowText" => SystemColors.WindowTextBrush,
        "Control" => SystemColors.ControlBrush,
        "ControlText" => SystemColors.ControlTextBrush,
        "Highlight" => SystemColors.HighlightBrush,
        "HighlightText" => SystemColors.HighlightTextBrush,
        _ => throw new InvalidOperationException($"Unknown high contrast role {role}.")
    };
}
