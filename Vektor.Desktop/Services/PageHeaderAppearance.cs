using Avalonia;

namespace Vektor.Desktop.Services;

internal static class PageHeaderAppearance
{
    public static void Apply(bool compact, bool showSpecialistHeaders)
    {
        if (Application.Current is not { } app) return;

        app.Resources["VektorPageHeaderPadding"] = new Thickness(8, compact ? 1 : 5);
        app.Resources["VektorShowSpecialistHeaders"] = showSpecialistHeaders && !compact;
    }
}
