using Avalonia;

namespace Vektor.Desktop.Services;

public static class UiDensityAppearance
{
    public static readonly IReadOnlyList<string> Choices = ["Compact", "Comfortable", "Large"];

    public static string Normalize(string? value) => value is "Compact" or "Large" ? value : "Comfortable";

    public static void Apply(string? density)
    {
        if (Application.Current is not { } app) return;

        var values = Normalize(density) switch
        {
            "Compact" => new DensityValues(24, 22, 24, 26, 29, 23, 15, 38),
            "Large" => new DensityValues(32, 29, 34, 34, 38, 32, 24, 50),
            _ => new DensityValues(27, 25, 27, 28, 32, 26, 18, 44)
        };

        app.Resources["VektorControlHeight"] = values.ControlHeight;
        app.Resources["VektorCompactControlHeight"] = values.CompactControlHeight;
        app.Resources["VektorDataGridRowHeight"] = values.DataGridRowHeight;
        app.Resources["VektorDataGridHeaderHeight"] = values.DataGridHeaderHeight;
        app.Resources["VektorPwmRowHeight"] = values.PwmRowHeight;
        app.Resources["VektorPwmEditorHeight"] = values.PwmEditorHeight;
        app.Resources["VektorPwmEditorInnerHeight"] = values.PwmEditorInnerHeight;
        app.Resources["VektorMfdControlHeight"] = values.MfdControlHeight;
    }

    private readonly record struct DensityValues(
        double ControlHeight,
        double CompactControlHeight,
        double DataGridRowHeight,
        double DataGridHeaderHeight,
        double PwmRowHeight,
        double PwmEditorHeight,
        double PwmEditorInnerHeight,
        double MfdControlHeight);
}
