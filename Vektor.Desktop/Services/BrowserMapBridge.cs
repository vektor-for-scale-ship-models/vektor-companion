namespace Vektor.Desktop.Services;

/// <summary>Browser-only online map host. Desktop/Android use native Mapsui.</summary>
public static class BrowserMapBridge
{
    public static Action<string, bool>? ShowOnlineMap { get; set; }
    public static Action<double, double, double, double, double, double, double, double, double, double>? UpdateNavigation { get; set; }
}
