using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;

namespace Vektor.Browser;

[SupportedOSPlatform("browser")]
internal static partial class BrowserMapInterop
{
    [JSImport("show", "VektorMap")]
    internal static partial void Show(string language, bool dark);

    [JSImport("updateNavigation", "VektorMap")]
    internal static partial void UpdateNavigation(double vesselLat, double vesselLon, double targetLat, double targetLon,
        double radiusMeters, double vesselHeading, double targetHeading, double crossTrackLat, double crossTrackLon, double crossTrackMetres);
}
