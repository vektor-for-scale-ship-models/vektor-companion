namespace Vektor.Desktop.Services;

public sealed record ImuTrendSample(double Seconds, short[] Acceleration, short[] Gyroscope, short[] Magnetometer);

/// <summary>UI-thread trend storage; pause freezes trends while other telemetry stays live.</summary>
public sealed class ImuTrendHistory
{
    public const int MaxSamples = 1800;
    public const double RetentionSeconds = 30;
    private readonly TimeProvider _clock;
    private readonly long _origin;
    private readonly Queue<ImuTrendSample> _samples = new();
    private byte? _sensor;
    private bool _paused;
    private double _pauseAt;
    public ImuTrendHistory() : this(TimeProvider.System) { }
    internal ImuTrendHistory(TimeProvider clock) { _clock = clock; _origin = clock.GetTimestamp(); }
    public double EndSeconds => _paused ? _pauseAt : _clock.GetElapsedTime(_origin).TotalSeconds;
    public bool IsPaused
    {
        get => _paused;
        set { if (value && !_paused) _pauseAt = EndSeconds; _paused = value; }
    }
    public void Add(ReceivedRawImu imu)
    {
        if (_paused) return;
        if (_sensor != imu.SensorId) { _samples.Clear(); _sensor = imu.SensorId; }
        var now = EndSeconds;
        while (_samples.Count > 0 && (_samples.Count >= MaxSamples || _samples.Peek().Seconds < now - RetentionSeconds)) _samples.Dequeue();
        _samples.Enqueue(new(now, [imu.XAcc, imu.YAcc, imu.ZAcc], [imu.XGyro, imu.YGyro, imu.ZGyro], [imu.XMag, imu.YMag, imu.ZMag]));
    }
    public IReadOnlyList<ImuTrendSample> Snapshot(double windowSeconds) => _samples
        .Where(sample => sample.Seconds >= EndSeconds - Math.Clamp(windowSeconds, 5, RetentionSeconds)).ToArray();
    public void Clear() { _samples.Clear(); _sensor = null; IsPaused = false; }
}
