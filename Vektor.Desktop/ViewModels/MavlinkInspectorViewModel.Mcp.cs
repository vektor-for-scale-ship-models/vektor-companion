#if VEKTOR_DESKTOP_HOST
using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

internal sealed record McpMessageStream(string Key, long Count, double RateHz, IncomingMavlinkPacket[] History);
internal sealed record McpMessageCapture(DateTimeOffset CapturedAt, long ReceivedPackets, long EvictedStreams, McpMessageStream[] Streams);

public sealed partial class MavlinkInspectorViewModel
{
    internal McpMessageCapture CaptureMcp()
    {
        // Read capture directly: the UI may be paused, filtered, pinned or not flushed yet.
        lock (_gate)
        {
            var bucket = CurrentRateBucket;
            return new(_timeProvider.GetUtcNow(), _total, _evicted, _captures
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => new McpMessageStream(pair.Key, pair.Value.Count, pair.Value.Rate(bucket), pair.Value.History.ToArray())).ToArray());
        }
    }
}
#endif
