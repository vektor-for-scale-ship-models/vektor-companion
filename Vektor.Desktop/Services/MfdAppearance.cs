using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Styling;

namespace Vektor.Desktop.Services;

public static class MfdAppearance
{
    public static readonly ThemeVariant Variant = new("MFD", ThemeVariant.Dark);

    public static void Apply(string accent)
    {
        if (Application.Current is not { } app) return;
        var colors = app.Resources.MergedDictionaries
            .Select(provider => provider is ResourceInclude include ? include.Loaded : provider)
            .OfType<ResourceDictionary>()
            .FirstOrDefault(dictionary => dictionary.ThemeDictionaries.ContainsKey(Variant));
        if (colors?.ThemeDictionaries.TryGetValue(Variant, out var resources) != true ||
            resources is not ResourceDictionary mfd) return;
        var color = Color.Parse(accent switch
        {
            "Amber" => "#FFB347",
            "Violet" => "#C39AFF",
            "Cyan" => "#00D9FF",
            "Coral" => "#FF7F7F",
            _ => "#B7FF36"
        });
        foreach (var key in new[] { "MfdPrimaryBrush", "VektorTextBrush", "VektorSelectionBorderBrush", "VektorGraphAccentBrush" })
            mfd[key] = new SolidColorBrush(color);

        // Secondary settings navigation uses low-opacity accent fills so hover and
        // selected states stay visible without becoming large solid color blocks.
        mfd["MfdTabHoverBrush"] = new SolidColorBrush(Color.FromArgb(0x26, color.R, color.G, color.B));
        mfd["MfdTabSelectedBrush"] = new SolidColorBrush(Color.FromArgb(0x42, color.R, color.G, color.B));
    }
}
