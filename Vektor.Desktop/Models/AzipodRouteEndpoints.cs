namespace Vektor.Desktop.Models;

internal static class AzipodRouteEndpoints
{
    private static readonly (int Code, string Input, string Output)[] Endpoints =
    [
        (141, "AZI1.X_IN", "AZI1.AZ_OUT"),
        (142, "AZI1.Y_IN", "AZI1.MOT_OUT"),
        (151, "AZI2.X_IN", "AZI2.AZ_OUT"),
        (152, "AZI2.Y_IN", "AZI2.MOT_OUT")
    ];

    internal static string? Decode(int code, bool isSource)
    {
        foreach (var endpoint in Endpoints)
            if (endpoint.Code == code) return isSource ? endpoint.Output : endpoint.Input;
        return null;
    }

    internal static bool TryEncode(string name, bool isSource, out int code)
    {
        foreach (var endpoint in Endpoints)
        {
            if (!string.Equals(name, isSource ? endpoint.Output : endpoint.Input, StringComparison.OrdinalIgnoreCase)) continue;
            code = endpoint.Code;
            return true;
        }
        code = 0;
        return false;
    }
}
