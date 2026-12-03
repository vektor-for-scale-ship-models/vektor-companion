namespace Vektor.Desktop.Services.Can;

public sealed record CanCaptureSnapshot(CanFrame[] Frames, long Total, long Evicted, double FramesPerSecond);

/// <summary>Reader-thread capture with a fixed memory budget; UI pulls bounded snapshots.</summary>
public sealed class CanCaptureService
{
    public const int Capacity = 2048;
    private const int RateBucketCount = 10;
    private readonly object _gate = new();
    private readonly CanFrame?[] _ring = new CanFrame[Capacity];
    private readonly long[] _bucketTimes = new long[RateBucketCount];
    private readonly long[] _bucketCounts = new long[RateBucketCount];
    private int _head, _count;
    private long _total, _evicted;

    public void Accept(CanFrame frame)
    {
        lock (_gate)
        {
            var bucket = frame.ReceivedAt.ToUnixTimeMilliseconds() / 100;
            var slot = (int)((bucket % RateBucketCount + RateBucketCount) % RateBucketCount);
            if (_bucketTimes[slot] != bucket)
            {
                _bucketTimes[slot] = bucket;
                _bucketCounts[slot] = 0;
            }
            _bucketCounts[slot]++;
            _total++;
            if (_count == Capacity)
            {
                _evicted++;
                _ring[_head] = frame;
                _head = (_head + 1) % Capacity;
            }
            else
            {
                _ring[(_head + _count) % Capacity] = frame;
                _count++;
            }
        }
    }

    public CanCaptureSnapshot Snapshot(int latest = 200)
    {
        lock (_gate)
        {
            var length = Math.Min(_count, Math.Max(0, latest));
            var recent = new CanFrame[length];
            for (var i = 0; i < length; i++)
                recent[i] = _ring[(_head + _count - 1 - i + Capacity) % Capacity]!;
            var current = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 100;
            long rate = 0;
            for (var i = 0; i < RateBucketCount; i++)
                if (_bucketTimes[i] <= current && _bucketTimes[i] > current - RateBucketCount)
                    rate += _bucketCounts[i];
            return new(recent, _total, _evicted, rate);
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            Array.Clear(_ring);
            Array.Clear(_bucketTimes);
            Array.Clear(_bucketCounts);
            _head = _count = 0;
            _total = _evicted = 0;
        }
    }
}
