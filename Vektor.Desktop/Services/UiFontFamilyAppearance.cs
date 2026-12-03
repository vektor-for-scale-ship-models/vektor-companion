using Avalonia;
using Avalonia.Media;

namespace Vektor.Desktop.Services;

public static class UiFontFamilyAppearance
{
    public static readonly IReadOnlyList<string> Choices = ["System", "Monospace"];

    public static string Normalize(string? value) => value == "Monospace" ? "Monospace" : "System";

    public static void Apply(string? value)
    {
        if (Application.Current is not { } app) return;
        var mode = Normalize(value);
        app.Resources["VektorUiFontFamily"] = mode == "Monospace" ? ResolveMonospace() : FontManager.Current.DefaultFontFamily;
    }

    private static FontFamily ResolveMonospace()
    {
        var preferred = new[] { "Cascadia Mono", "Consolas", "Menlo", "DejaVu Sans Mono", "Liberation Mono", "Noto Sans Mono" };
        var systemFonts = FontManager.Current.SystemFonts.ToArray();
        foreach (var name in preferred)
        {
            var font = systemFonts.FirstOrDefault(item => string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase));
            if (font is not null) return font;
        }
        return FontManager.Current.DefaultFontFamily;
    }
}
