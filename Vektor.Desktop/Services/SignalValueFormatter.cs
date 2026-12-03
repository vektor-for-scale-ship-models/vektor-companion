using System.Globalization;

namespace Vektor.Desktop.Services;

/// <summary>
/// Presentation-only formatter for RC/PWM pulse widths. The underlying application,
/// routing and MAVLink data always remain in microseconds.
/// </summary>
public static class SignalValueFormatter
{
    public const string Microseconds = "Microseconds";
    public const string Normalized = "Normalized";

    public static string NormalizeMode(string? mode) =>
        string.Equals(mode, Normalized, StringComparison.Ordinal) ? Normalized : Microseconds;

    public static double ToNormalized(double microseconds) => (microseconds - 1500.0) / 500.0;

    public static string Format(double microseconds, string? mode)
    {
        return NormalizeMode(mode) == Normalized
            ? ToNormalized(microseconds).ToString("F2", CultureInfo.CurrentCulture)
            : $"{microseconds:F0} µs";
    }

    public static string Unit(string? mode) => NormalizeMode(mode) == Normalized ? string.Empty : "µs";

    public static string FormatBare(double microseconds, string? mode) =>
        NormalizeMode(mode) == Normalized
            ? ToNormalized(microseconds).ToString("F2", CultureInfo.InvariantCulture)
            : microseconds.ToString("F0", CultureInfo.InvariantCulture);
}
