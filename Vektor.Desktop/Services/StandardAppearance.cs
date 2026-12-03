using Avalonia;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Styling;

namespace Vektor.Desktop.Services;

/// <summary>Persistent, independent Light and Dark accent palettes, including System theme.</summary>
public static class StandardAppearance
{
    public static readonly string[] Choices = ["Blue", "Teal", "Green", "Amber", "Orange", "Violet", "Rose", "Red"];

    public static string Normalize(string? value) => value is "Blue" or "Teal" or "Green" or "Amber" or "Orange" or "Violet" or "Rose" or "Red" ? value : "Blue";

    public static Color ColorFor(bool dark, string accent)
    {
        string hex = Normalize(accent) switch
        {
            "Teal" => dark ? "#52CABB" : "#168B80",
            "Green" => dark ? "#79C979" : "#348A43",
            "Amber" => dark ? "#E9BA54" : "#A56F0A",
            "Orange" => dark ? "#FFA369" : "#BF6025",
            "Violet" => dark ? "#B69AFF" : "#7852BA",
            "Rose" => dark ? "#F18EAE" : "#B94973",
            "Red" => dark ? "#ED8585" : "#B84343",
            _ => dark ? "#78A6D4" : "#4377A8"
        };
        return Color.Parse(hex);
    }

    public static void Apply(bool dark, string accent)
    {
        if (Application.Current is not { } app) return;
        var dictionary = app.Resources.MergedDictionaries
            .Select(provider => provider is ResourceInclude include ? include.Loaded : provider)
            .OfType<Avalonia.Controls.ResourceDictionary>()
            .FirstOrDefault(provider => provider.ThemeDictionaries.ContainsKey(ThemeVariant.Light)
                && provider.ThemeDictionaries.ContainsKey(ThemeVariant.Dark));
        if (dictionary is null) return;

        var accentColor = ColorFor(dark, accent);
        // Secondary tabs use the accent for both their text and their selection fill.
        var selectionColor = Color.FromArgb(dark ? (byte)40 : (byte)48, accentColor.R, accentColor.G, accentColor.B);
        // Update existing brush instances as well as keys: existing DynamicResource clients update instantly.
        foreach (var variant in dark ? new[] { ThemeVariant.Dark } : new[] { ThemeVariant.Light, ThemeVariant.Default })
        {
            if (!dictionary.ThemeDictionaries.TryGetValue(variant, out var resources) || resources is not Avalonia.Controls.ResourceDictionary palette) continue;
            Set(palette, "VektorGraphAccentBrush", accentColor);
            Set(palette, "VektorSelectionBorderBrush", accentColor);
            Set(palette, "VektorSelectionBrush", selectionColor);
            Set(palette, "PinForegroundBrush", accentColor);
            Set(palette, "PinPointerOverForegroundBrush", accentColor);
            Set(palette, "PinPointerOverBackgroundBrush", Color.FromArgb(dark ? (byte)65 : (byte)35, accentColor.R, accentColor.G, accentColor.B));
        }
    }

    public static void ApplyPitchBlack(bool enabled)
    {
        if (Application.Current is not { } app) return;
        var dictionary = app.Resources.MergedDictionaries
            .Select(provider => provider is ResourceInclude include ? include.Loaded : provider)
            .OfType<Avalonia.Controls.ResourceDictionary>()
            .FirstOrDefault(provider => provider.ThemeDictionaries.ContainsKey(ThemeVariant.Light)
                && provider.ThemeDictionaries.ContainsKey(ThemeVariant.Dark));
        if (dictionary?.ThemeDictionaries.TryGetValue(ThemeVariant.Dark, out var resources) != true
            || resources is not Avalonia.Controls.ResourceDictionary palette) return;

        // Only dark surfaces change; accent, text, borders and status colors stay readable.
        // Updating the dark dictionary also follows the OS when System mode is selected.
        foreach (var (key, standardColor) in new[]
        {
            ("VektorWindowBrush", "#202326"),
            ("VektorPanelBrush", "#292D31"),
            ("VektorPanelAltBrush", "#24282C"),
            ("VektorToolbarBrush", "#25292D"),
            ("VektorHeaderBrush", "#33383D"),
            ("VektorInputBrush", "#1F2327"),
            ("VektorGraphBrush", "#20262B"),
            ("VektorGraphPanelBrush", "#2A3036")
        })
            Set(palette, key, enabled ? Colors.Black : Color.Parse(standardColor));
    }

    private static void Set(Avalonia.Controls.ResourceDictionary palette, string key, Color color)
    {
        if (palette.TryGetValue(key, out var existing) && existing is SolidColorBrush brush) brush.Color = color;
        else palette[key] = new SolidColorBrush(color);
    }
}
