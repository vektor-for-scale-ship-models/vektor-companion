namespace Vektor.Desktop.Models;
internal static class OmniRouteEndpoints
{
    internal static string? Decode(int code, bool isSource) => (code, isSource) switch
    {
        (161, true) => "OMNI1.MOT_OUT", (171, true) => "OMNI2.MOT_OUT",
        (161, false) => "OMNI1.SURGE_IN", (162, false) => "OMNI1.SWAY_IN", (163, false) => "OMNI1.YAW_IN",
        _ => null
    };
    internal static bool TryEncode(string name, bool isSource, out int code)
    {
        foreach (var candidate in new[] {161,162,163,171})
            if (string.Equals(name, Decode(candidate,isSource), StringComparison.OrdinalIgnoreCase)) { code = candidate; return true; }
        code = 0; return false;
    }
}
