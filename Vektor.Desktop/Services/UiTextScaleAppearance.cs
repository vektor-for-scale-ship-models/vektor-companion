using Avalonia;

namespace Vektor.Desktop.Services;

public static class UiTextScaleAppearance
{
    public static readonly IReadOnlyList<int> Choices = [90, 100, 110, 125];

    public static int Normalize(int value) => value is 90 or 110 or 125 ? value : 100;

    public static void Apply(int percent)
    {
        if (Application.Current is not { } app) return;
        var scale = Normalize(percent) / 100.0;
        app.Resources["VektorBaseFontSize"] = 12d * scale;
        app.Resources["VektorSmallFontSize"] = 11d * scale;
        app.Resources["VektorFeatureFontSize"] = 11.5d * scale;
        app.Resources["VektorSectionTitleFontSize"] = 13d * scale;
        app.Resources["VektorPageTitleFontSize"] = 19d * scale;
    }
}
