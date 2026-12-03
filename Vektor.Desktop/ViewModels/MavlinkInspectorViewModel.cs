using System.Collections.ObjectModel;
using System.Text.Json;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

public sealed class MavlinkMessageRow : ViewModelBase
{
    public required string Key { get; init; }
    public required int MessageId { get; init; }
    public required string Name { get; init; }
    public required string Category { get; init; }
    public required string Source { get; init; }
    public required string Parameter { get; init; }
    public long Count { get; private set; }
    public string Rate { get; private set; } = "";
    public string LastReceived { get; private set; } = "";
    public string Freshness { get; private set; } = "";
    public string Preview { get; private set; } = "";
    public IncomingMavlinkPacket Latest { get; private set; } = null!;
    public IReadOnlyList<IncomingMavlinkPacket> History { get; private set; } = [];
    public string SearchContent { get; private set; } = "";

    internal void Update(long count, double rate, IncomingMavlinkPacket[] history)
    {
        Count = count;
        Rate = $"{rate:F1} Hz";
        History = history;
        Latest = history[^1];
        LastReceived = Latest.ReceivedAt.ToLocalTime().ToString("HH:mm:ss.fff");
        var age = DateTimeOffset.UtcNow - Latest.ReceivedAt;
        Freshness = age.TotalSeconds > 3 ? $"Quiet · {age.TotalSeconds:F1} s ago" : "Recent";
        var fields = MavlinkMessageInspector.Decode(Latest);
        Preview = string.Join(" · ", fields.Take(3).Select(field => $"{field.Name}={field.Value}"));
        if (fields.Count == 0) Preview = Latest.CrcVerified ? "No complete fields" : "Undecoded · CRC unverified";
        SearchContent = $"{Name} {MessageId} {Category} {Source} {Parameter} "
            + string.Join(" ", fields.Select(field => $"{field.Name} {field.Value}"));
        foreach (var property in new[] { nameof(Count), nameof(Rate), nameof(LastReceived), nameof(Freshness), nameof(Preview) })
            OnPropertyChanged(property);
    }
}

public sealed record MavlinkHistoryRow(IncomingMavlinkPacket Packet, string Time, byte Sequence, string Preview);

/// <summary>Reader-thread capture is bounded; display snapshots are consumed at 4 Hz.</summary>
public sealed partial class MavlinkInspectorViewModel : ViewModelBase
{
    public const int MaxStreams = 512;
    public const int HistoryPerStream = 40;
    public const double RateWindowSeconds = 3;
    private const int RateBuckets = 30;
    private sealed class Capture
    {
        public long Count;
        // Fixed 100 ms buckets keep rate measurement bounded even during packet bursts.
        public long[] BucketTimes { get; } = Enumerable.Repeat(long.MinValue, RateBuckets).ToArray();
        public long[] BucketCounts { get; } = new long[RateBuckets];
        public Queue<IncomingMavlinkPacket> History { get; } = new();

        public void RecordArrival(long bucket)
        {
            var slot = (int)(bucket % RateBuckets);
            if (BucketTimes[slot] != bucket)
            {
                BucketTimes[slot] = bucket;
                BucketCounts[slot] = 0;
            }
            BucketCounts[slot]++;
        }

        public double Rate(long bucket)
        {
            long count = 0;
            for (var slot = 0; slot < RateBuckets; slot++)
                if (BucketTimes[slot] <= bucket && BucketTimes[slot] > bucket - RateBuckets)
                    count += BucketCounts[slot];
            return count / RateWindowSeconds;
        }
    }
    private readonly TimeProvider _timeProvider;
    private readonly long _clockOrigin;
    public MavlinkInspectorViewModel() : this(TimeProvider.System) { }
    internal MavlinkInspectorViewModel(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
        _clockOrigin = timeProvider.GetTimestamp();
    }
    private long CurrentRateBucket => (long)Math.Floor(
        _timeProvider.GetElapsedTime(_clockOrigin).TotalSeconds * RateBuckets / RateWindowSeconds);
    private readonly object _gate = new();
    private readonly Dictionary<string, Capture> _captures = new(StringComparer.Ordinal);
    private readonly Dictionary<string, MavlinkMessageRow> _rows = new(StringComparer.Ordinal);
    private long _total;
    private long _evicted;
    private string _search = "";
    private string _sourceFilter = "";
    private string _category = "All";
    private string? _isolatedKey;
    private int? _isolatedType;
    private string? _parameterFilter;
    private bool _paused;
    private bool _refreshingHistory;
    private MavlinkMessageRow? _selected;
    private MavlinkHistoryRow? _selectedHistory;
    private MavlinkInspectorField? _selectedField;
    private string _summary = "Waiting for incoming MAVLink packets";
    private string _detail = "Select an incoming message to inspect its fields.";
    private string _raw = "";
    private string _isolation = "All message types";
    private string _actionStatus = "";
    private IncomingMavlinkPacket? _displayedPacket;

    public ObservableCollection<MavlinkMessageRow> Messages { get; } = [];
    public ObservableCollection<MavlinkInspectorField> Fields { get; } = [];
    public ObservableCollection<MavlinkHistoryRow> History { get; } = [];
    public IReadOnlyList<string> Categories { get; } = ["All", "Parameters / key-value", "Telemetry", "Commands / ACKs", "Status text", "Heartbeat", "Unknown"];
    public string SearchText { get => _search; set { if (SetField(ref _search, value)) FilterRows(); } }
    public string SourceFilter { get => _sourceFilter; set { if (SetField(ref _sourceFilter, value)) FilterRows(); } }
    public string SelectedCategory { get => _category; set { if (SetField(ref _category, value)) FilterRows(); } }
    public bool IsPaused { get => _paused; set { if (SetField(ref _paused, value)) OnPropertyChanged(nameof(PauseLabel)); } }
    public string PauseLabel => IsPaused ? "Resume display" : "Pause display";
    public string Summary { get => _summary; private set => SetField(ref _summary, value); }
    public string Detail { get => _detail; private set => SetField(ref _detail, value); }
    public string RawBytes { get => _raw; private set => SetField(ref _raw, value); }
    public string Isolation { get => _isolation; private set => SetField(ref _isolation, value); }
    public string ActionStatus { get => _actionStatus; set => SetField(ref _actionStatus, value); }
    public bool HasMessages => Messages.Count > 0;
    public bool HasSelection => SelectedMessage is not null;
    public bool HasPacket => _displayedPacket is not null;
    public bool CanPlotSelectedField => SelectedMessage is not null && SelectedField?.IsNumeric == true;
    public event Action<IncomingMavlinkPacket>? PacketCaptured;
    public MavlinkInspectorField? SelectedField
    {
        get => _selectedField;
        set
        {
            if (!SetField(ref _selectedField, value)) return;
            OnPropertyChanged(nameof(CanPlotSelectedField));
        }
    }
    public MavlinkMessageRow? SelectedMessage
    {
        get => _selected;
        set
        {
            if (!SetField(ref _selected, value)) return;
            _selectedHistory = null;
            OnPropertyChanged(nameof(SelectedHistory));
            SelectedField = null;
            OnPropertyChanged(nameof(HasSelection));
            OnPropertyChanged(nameof(CanPlotSelectedField));
            RefreshDetails();
        }
    }
    public MavlinkHistoryRow? SelectedHistory
    {
        get => _selectedHistory;
        set
        {
            if (_refreshingHistory || !SetField(ref _selectedHistory, value)) return;
            RefreshDetails();
        }
    }

    public static string StreamKey(IncomingMavlinkPacket packet) =>
        $"{packet.MessageId}:{packet.SystemId}:{packet.ComponentId}:{packet.Peer}:{MavlinkMessageInspector.ParameterName(packet)}";

    public void CapturePacket(IncomingMavlinkPacket packet)
    {
        var key = StreamKey(packet);
        lock (_gate)
        {
            _total++;
            if (!_captures.TryGetValue(key, out var capture))
            {
                if (_captures.Count >= MaxStreams)
                {
                    var oldest = _captures.MinBy(pair => pair.Value.History.Last().ReceivedAt).Key;
                    _captures.Remove(oldest);
                    _evicted++;
                }
                _captures[key] = capture = new Capture();
            }
            capture.Count++;
            capture.RecordArrival(CurrentRateBucket);
            if (capture.History.Count == HistoryPerStream) capture.History.Dequeue();
            capture.History.Enqueue(packet);
        }
        PacketCaptured?.Invoke(packet);
    }

    public void Flush()
    {
        if (IsPaused) return;
        List<(string Key, long Count, double Rate, IncomingMavlinkPacket[] History)> snapshots = [];
        long total, evicted;
        lock (_gate)
        {
            var bucket = CurrentRateBucket;
            total = _total; evicted = _evicted;
            foreach (var (key, capture) in _captures)
            {
                var rate = capture.Rate(bucket);
                snapshots.Add((key, capture.Count, rate, capture.History.ToArray()));
            }
        }
        var retained = snapshots.Select(snapshot => snapshot.Key).ToHashSet(StringComparer.Ordinal);
        foreach (var key in _rows.Keys.Where(key => !retained.Contains(key)).ToArray()) _rows.Remove(key);
        foreach (var snapshot in snapshots)
        {
            if (!_rows.TryGetValue(snapshot.Key, out var row))
            {
                var packet = snapshot.History[^1];
                _rows[snapshot.Key] = row = new MavlinkMessageRow
                {
                    Key = snapshot.Key, MessageId = packet.MessageId,
                    Name = MavlinkMessageInspector.Name(packet.MessageId), Category = MavlinkMessageInspector.Category(packet.MessageId),
                    Source = MavlinkMessageInspector.Source(packet), Parameter = MavlinkMessageInspector.ParameterName(packet)
                };
            }
            row.Update(snapshot.Count, snapshot.Rate, snapshot.History);
        }
        FilterRows();
        RefreshDetails();
        Summary = $"{total:N0} received · {Messages.Count} shown / {_rows.Count} streams · latest {HistoryPerStream} packets per stream"
            + (evicted > 0 ? $" · {evicted:N0} streams evicted (limit {MaxStreams})" : "");
    }

    private void FilterRows()
    {
        var visible = _rows.Values.Where(row =>
            (SelectedCategory == "All" || row.Category == SelectedCategory)
            && row.SearchContent.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase)
            && row.Source.Contains(SourceFilter.Trim(), StringComparison.OrdinalIgnoreCase)
            && (_isolatedKey is null || row.Key == _isolatedKey)
            && (_parameterFilter is null || row.Parameter == _parameterFilter)
            && (_isolatedType is null || row.MessageId == _isolatedType))
            .OrderBy(row => row.MessageId).ThenBy(row => row.Source).ThenBy(row => row.Parameter).ToArray();
        var selected = SelectedMessage;
        // Keep existing row objects and selection stable as live counters change.
        for (var index = Messages.Count - 1; index >= 0; index--)
            if (!visible.Contains(Messages[index])) Messages.RemoveAt(index);
        for (var index = 0; index < visible.Length; index++)
        {
            var existing = Messages.IndexOf(visible[index]);
            if (existing < 0) Messages.Insert(index, visible[index]);
            else if (existing != index) Messages.Move(existing, index);
        }
        if (selected is not null && !visible.Contains(selected)) SelectedMessage = null;
        OnPropertyChanged(nameof(HasMessages));
    }

    private void RefreshDetails()
    {
        _refreshingHistory = true;
        try
        {
            var packets = SelectedMessage?.History.Reverse().ToArray() ?? [];
            for (var index = History.Count - 1; index >= 0; index--)
                if (!packets.Contains(History[index].Packet)) History.RemoveAt(index);
            for (var index = 0; index < packets.Length; index++)
            {
                var packet = packets[index];
                var existing = History.FirstOrDefault(row => ReferenceEquals(row.Packet, packet));
                if (existing is null)
                    History.Insert(index, new(packet, packet.ReceivedAt.ToLocalTime().ToString("HH:mm:ss.fff"), packet.Sequence,
                        string.Join(" · ", MavlinkMessageInspector.Decode(packet).Take(3).Select(field => $"{field.Name}={field.Value}"))));
                else if (History.IndexOf(existing) != index) History.Move(History.IndexOf(existing), index);
            }
        }
        finally { _refreshingHistory = false; }
        OnPropertyChanged(nameof(SelectedHistory));

        var current = SelectedHistory?.Packet ?? SelectedMessage?.Latest;
        _displayedPacket = current;
        OnPropertyChanged(nameof(HasPacket));
        var selectedFieldName = SelectedField?.Name;
        Fields.Clear();
        if (current is null)
        {
            SelectedField = null;
            Detail = "Select an incoming message to inspect its fields.";
            RawBytes = "";
            return;
        }
        var stream = SelectedMessage!.History;
        var packetIndex = Array.IndexOf(stream.ToArray(), current);
        var previous = packetIndex > 0 ? MavlinkMessageInspector.Decode(stream[packetIndex - 1]).ToDictionary(field => field.Name, field => field.Value) : null;
        foreach (var field in MavlinkMessageInspector.Decode(current))
            Fields.Add(field with { Change = previous is not null && previous.TryGetValue(field.Name, out var old) && old != field.Value ? $"Changed · was {old}" : "" });
        SelectedField = selectedFieldName is null ? null : Fields.FirstOrDefault(field => field.Name == selectedFieldName);
        Detail = $"{(SelectedHistory is null ? "Live" : "Pinned history")} · {MavlinkMessageInspector.Name(current.MessageId)} ({current.MessageId}) · {MavlinkMessageInspector.Source(current)} · MAVLink {current.Version} · seq {current.Sequence}"
            + $" · {current.ReceivedAt.ToLocalTime():HH:mm:ss.fff} · {(current.CrcVerified ? "CRC verified" : "CRC unverified; undecoded")}";
        RawBytes = Convert.ToHexString(current.RawPacket);
    }

    public void Isolate(bool wholeType)
    {
        if (SelectedMessage is not { } row) return;
        _isolatedKey = wholeType ? null : row.Key;
        _isolatedType = wholeType ? row.MessageId : null;
        _parameterFilter = null;
        Isolation = wholeType ? $"Type: {row.Name}" : $"Stream: {row.Name} {row.Parameter} · {row.Source}";
        SearchText = ""; SourceFilter = ""; SelectedCategory = "All";
        FilterRows();
    }

    public void Similar(bool sameSource)
    {
        if (SelectedMessage is not { } row) return;
        ResetFilters();
        if (sameSource) SourceFilter = row.Source;
        else SelectedCategory = row.Category;
    }

    public void ResetFilters()
    {
        _isolatedKey = null; _isolatedType = null; _parameterFilter = null; Isolation = "All message types";
        SearchText = ""; SourceFilter = ""; SelectedCategory = "All";
        FilterRows();
    }
    public void SameParameter()
    {
        if (SelectedMessage is not { Parameter.Length: > 0 } row) return;
        ResetFilters();
        _parameterFilter = row.Parameter;
        Isolation = $"Parameter: {row.Parameter} · all sources";
        FilterRows();
    }
    public void ShowLatest() { SelectedHistory = null; RefreshDetails(); }
    public void Clear()
    {
        lock (_gate) { _captures.Clear(); _total = 0; _evicted = 0; }
        _rows.Clear(); Messages.Clear(); SelectedMessage = null;
        _selectedHistory = null; OnPropertyChanged(nameof(SelectedHistory));
        RefreshDetails(); ResetFilters();
        Summary = "Waiting for incoming MAVLink packets";
        ActionStatus = "";
    }

    public IReadOnlyList<IncomingMavlinkPacket> FilteredHistorySnapshot() => Messages
        .SelectMany(row => row.History).OrderBy(packet => packet.ReceivedAt).ToArray();

    public static object ExportPacket(IncomingMavlinkPacket packet) => new
    {
        packet.ReceivedAt, packet.MessageId, Name = MavlinkMessageInspector.Name(packet.MessageId),
        packet.SystemId, packet.ComponentId, packet.Peer, packet.Sequence, packet.Version, packet.CrcVerified,
        Fields = MavlinkMessageInspector.Decode(packet), RawPacket = Convert.ToHexString(packet.RawPacket)
    };
    public string CopySelectedJson() => _displayedPacket is { } packet ? JsonSerializer.Serialize(ExportPacket(packet),
        new JsonSerializerOptions { WriteIndented = true }) : "";
}
