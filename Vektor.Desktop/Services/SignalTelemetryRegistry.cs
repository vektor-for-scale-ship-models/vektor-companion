using System.Collections.Concurrent;
using System.Threading;

namespace Vektor.Desktop.Services;

public readonly record struct SignalTelemetrySample(
    string Name,
    double Value,
    string Unit,
    DateTimeOffset ReceivedAt)
{
    public bool IsFresh(DateTimeOffset now, TimeSpan maximumAge) => now - ReceivedAt <= maximumAge;
}

/// <summary>
/// Thread-safe latest-value registry for routed/live vessel signals. Reader-thread
/// MAVLink handlers publish here and UI surfaces consume the same timestamped sample,
/// eliminating independent RC/PWM/VSP/thruster caches that can drift apart.
/// </summary>
public sealed class SignalTelemetryRegistry
{
    public static readonly TimeSpan DefaultFreshness = TimeSpan.FromSeconds(2);
    private readonly ConcurrentDictionary<string, SignalTelemetrySample> _samples = new(StringComparer.OrdinalIgnoreCase);
    private long _version;

    public long Version => Interlocked.Read(ref _version);

    public void Set(string name, double value, string unit = "", DateTimeOffset? receivedAt = null)
    {
        if (string.IsNullOrWhiteSpace(name) || !double.IsFinite(value)) return;
        _samples[name] = new SignalTelemetrySample(name, value, unit, receivedAt ?? DateTimeOffset.UtcNow);
        Interlocked.Increment(ref _version);
    }

    public void Remove(string name)
    {
        if (_samples.TryRemove(name, out _)) Interlocked.Increment(ref _version);
    }

    public bool TryGet(string name, out SignalTelemetrySample sample,
                       TimeSpan? maximumAge = null, DateTimeOffset? now = null)
    {
        if (!_samples.TryGetValue(name, out sample)) return false;
        var maxAge = maximumAge ?? DefaultFreshness;
        if (!sample.IsFresh(now ?? DateTimeOffset.UtcNow, maxAge))
        {
            sample = default;
            return false;
        }
        return true;
    }

    public bool TryGetPulse(string name, out ushort pulse, TimeSpan? maximumAge = null)
    {
        pulse = 0;
        if (!TryGet(name, out var sample, maximumAge) || sample.Value <= 0 || sample.Value > ushort.MaxValue)
            return false;
        pulse = (ushort)Math.Clamp((int)Math.Round(sample.Value), 0, ushort.MaxValue);
        return pulse != 0;
    }

    public IReadOnlyList<SignalTelemetrySample> Snapshot() => _samples.Values
        .OrderBy(sample => sample.Name, StringComparer.OrdinalIgnoreCase)
        .ToArray();

    public void Clear()
    {
        if (_samples.IsEmpty) return;
        _samples.Clear();
        Interlocked.Increment(ref _version);
    }
}
