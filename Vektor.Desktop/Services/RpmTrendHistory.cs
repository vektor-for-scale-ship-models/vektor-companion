namespace Vektor.Desktop.Services;

public readonly record struct RpmTrendSample(DateTimeOffset ReceivedAt, float? Value);

/// <summary>UI-thread history of actual received samples, including invalid values as gaps.</summary>
public sealed class RpmTrendHistory
{
    public const int WindowSeconds = 30;
    public const int MaxSamples = 1600; // 30 seconds at the firmware maximum of 50 Hz, plus margin.
    private readonly Queue<RpmTrendSample> _samples = new();
    public IReadOnlyCollection<RpmTrendSample> Samples => _samples;
    public void Add(DateTimeOffset receivedAt, float? value)
    {
        Trim(receivedAt);
        while (_samples.Count >= MaxSamples) _samples.Dequeue();
        _samples.Enqueue(new(receivedAt, value));
    }
    public void Trim(DateTimeOffset now)
    {
        while (_samples.TryPeek(out var sample) && now - sample.ReceivedAt > TimeSpan.FromSeconds(WindowSeconds))
            _samples.Dequeue();
    }
    public void Clear() => _samples.Clear();
}
