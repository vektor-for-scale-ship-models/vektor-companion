namespace Vektor.Desktop.Services;

/// <summary>A scalar observation with explicit validity; expired values are never presented as live.</summary>
internal sealed record TelemetryReadingSnapshot(
    string Source, string Unit, double? Value, DateTimeOffset? ReceivedAt,
    double? AgeSeconds, double StaleAfterSeconds, string State)
{
    internal static TelemetryReadingSnapshot Create(string source, string unit, double? value,
        DateTimeOffset? receivedAt, DateTimeOffset now, TimeSpan lifetime, bool sessionReady, bool enabled = true)
    {
        var age = receivedAt is { } at ? Math.Max(0, (now - at).TotalSeconds) : (double?)null;
        var finite = value is double number && double.IsFinite(number);
        var state = !sessionReady ? "session_not_ready" : !enabled ? "disabled" : age is null ? "waiting"
            : age >= lifetime.TotalSeconds ? "stale" : !finite ? "invalid" : "live";
        return new(source, unit, state == "live" ? value : null, receivedAt, age, lifetime.TotalSeconds, state);
    }
}
