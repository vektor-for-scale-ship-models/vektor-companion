using System.Diagnostics;
using System.Text.Json;
using Avalonia.Threading;
using Vektor.Desktop.Models;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

internal sealed partial class SequencerViewModel
{
    private SequencerDeviceService? _device;
    public TimedActionViewModel TimedAction { get; } = new();
    public Func<Task>? RefreshParameterDiscovery { get; set; }
    public SequencerCapabilities BoardCapacity { get; private set; } = SequencerCapabilities.Light;
    public Func<bool>? MayWrite { get; set; }
    private SequencerCapabilities _deviceCapabilities = SequencerCapabilities.Light;
    private SequencerFrame? _frame;
    private long _lastFrame;
    private int _session;
    private bool _activated = true, _loaded;
    public bool BootAutostartPending => IsConnected && !TelemetryStale && _frame is { } frame && (frame.State & 64) != 0;
    public event Action<string, AppNotificationSeverity>? Feedback;
    private Dictionary<string, string>? _committedValues;
    private uint _baseRevision;
    private uint? _awaitDifferentRevision;
    private readonly DispatcherTimer _freshness = new() { Interval = TimeSpan.FromMilliseconds(250) };
    public bool IsConnected { get; private set; }
    public RoutingViewModel? Router { get; set; }
    public FunctionsViewModel? Functions { get; set; }
    public bool CanConfigureDevice => IsSupported;
    public bool IsSupported { get; private set; }
    public bool Activated => IsConnected ? _activated : _offlineActivated;
    private bool _offlineActivated = true;
    public bool IsBusy { get; private set; }
    public bool IsDirty { get; private set; }
    public uint Revision => _baseRevision;
    public bool HasDeviceConfiguration => _frame is { } frame && (frame.State & 4) != 0;
    public bool TelemetryStale => IsConnected && (_frame == null || Stopwatch.GetElapsedTime(_lastFrame).TotalSeconds > 5);
    public bool CanEdit => true;
    public bool CanControl => !IsConnected;
    public bool CanExposeTrack => IsConnected && IsSupported && !IsBusy && Capabilities.LaneCount < BoardCapacity.LaneCount;
    public bool HasRcStartTracks => Document.Lanes.Take(Capabilities.LaneCount).Any(l => l.Enabled && !l.Autostart);
    public string ApplyBlockedReason => !IsConnected ? SequencerText.Get("Offline") :
        !IsSupported ? SequencerText.Get("Unsupported") : IsBusy ? SequencerText.Get("Working") :
        MayWrite?.Invoke() != true ? SequencerText.Get("UnlockToSave") :
        !Fits ? SequencerText.Get("DraftOverCapacity") :
        _committedValues == null ? SequencerText.Get("ReadBeforeSave") :
        !IsDirty ? SequencerText.Get("NoChanges") : "";
    public bool CanApply => ApplyBlockedReason.Length == 0;
    public string ResizeBlockedReason => !IsConnected ? SequencerText.Get("Offline") :
        !IsSupported ? SequencerText.Get("Unsupported") : IsBusy ? SequencerText.Get("Working") :
        MayWrite?.Invoke() != true ? SequencerText.Get("UnlockToSave") :
        IsDirty ? SequencerText.Get("SaveBeforeResize") :
        Activated ? SequencerText.Get("DisableBeforeResize") : "";
    public string CapacityChangeBlockedReason(int tracks, int slots)
    {
        if (!IsConnected) return SequencerText.Get("Offline");
        if (!IsSupported) return SequencerText.Get("Unsupported");
        if (IsBusy) return SequencerText.Get("Working");
        return tracks >= Capabilities.LaneCount && slots >= Capabilities.TotalBlocks ? "" : ResizeBlockedReason;
    }
    private readonly SemaphoreSlim _actions = new(1, 1);
    private int _editVersion;
    public string Message { get; private set; } = "";
    public string FirmwareDiagnostic { get; private set; } = "";
    public void ReceiveStatusText(ReceivedStatusText status)
    {
        if (!IsConnected || !(status.Text.StartsWith("Seq ", StringComparison.Ordinal) ||
            status.Text.StartsWith("Sequencer ", StringComparison.Ordinal))) return;
        FirmwareDiagnostic = status.Text;
        FrameChanged?.Invoke();
    }
    public string ConnectionStatus => !IsConnected ? SequencerText.Get("Offline") : !IsSupported ? SequencerText.Get("Unsupported") :
        $"{SequencerText.Get(TelemetryStale ? "Stale" : "Connected")} · r{_frame?.Revision ?? 0}" +
        (BootAutostartPending ? $" · {SequencerText.Get("AutostartPending")}" : "") + ConfigurationStatus +
        (_frame is { } f && (f.State & 8) == 0 ? $" · {SequencerText.Get("StorageUnavailable")}" : "") +
        (!IsBusy && _loaded && _baseRevision != 0 && _frame is { } current && current.Revision != _baseRevision ? $" · {SequencerText.Get("DeviceChanged")}" : "");
    private string ConfigurationStatus => _frame is { } f && ((f.State >> 16) & 15) is var config && config != 2
        ? " · " + SequencerText.Get(config switch { 0 => "ConfigLoading", 3 => "ConfigCorrupt", _ => "Unsupported" }) : "";
    public bool DocumentMatchesDevice => !IsDirty && (!IsConnected || _baseRevision != 0 && _frame?.Revision == _baseRevision);
    public int ActualBlock(int lane) => !TelemetryStale && DocumentMatchesDevice ? LaneFrame(lane)?.Position ?? 0 : 0;
    public bool HasOutput(int lane) => !IsConnected || !TelemetryStale && LaneFrame(lane)?.Valid == true;
    public string PlaybackReadout(int lane)
    {
        if (!IsConnected || TelemetryStale || LaneFrame(lane) is not { } f) return "";
        return $"{LaneName(lane)} · {SequencerText.Get("Block")} {f.Position} (#{f.BlockSlot}) · " +
            $"PWM {(f.Valid ? f.Pulse + " µs" : "—")} · {SequencerText.Get("Elapsed")} {f.Elapsed / 1000d:0.000} s · " +
            $"{f.Time & 65535}/{f.Time >> 16} ms · {SequencerText.Get(Status(lane).ToString())} · " +
            $"{SequencerText.Get("Run")} {f.Run}" +
            (StopReason(f) is { Length: > 0 } reason ? $" · {reason}" : "");
    }
    public event Action<int, ushort?>? OutputReceived;
    public string DeviceDetails(int lane)
    {
        if (!IsConnected || TelemetryStale || LaneFrame(lane) is not { } f) return "";
        var reason = StopReason(f);
        return $" · B{f.Position} · {f.Time & 65535}/{f.Time >> 16} ms" + (f.Holding ? " · Hold" : "") +
            (!f.Valid ? " · —" : "") + (reason.Length > 0 ? $" · {reason}" : "");
    }
    private static string StopReason(SequencerLaneFrame frame) => frame.Reason switch
    {
        0 => "",
        >= 1 and <= 7 => SequencerText.Get("StopReason" + frame.Reason),
        _ => string.Format(SequencerText.Get("StopReasonUnknown"), frame.Reason)
    };
    private SequencerLaneFrame? LaneFrame(int slot) => _frame != null && slot >= 0 && slot < _frame.Lanes.Length ? _frame.Lanes[slot] : null;

    public void AttachDevice(SequencerDeviceService device)
    {
        _device = device;
        TimedAction.Attach(device);
        device.FrameReceived += frame =>
        {
            var session = _session;
            Dispatcher.UIThread.Post(() =>
            {
                if (!IsConnected || session != _session) return;
                if (_frame != null && unchecked((int)(frame.Serial - _frame.Serial)) <= 0) return;
                var changed = _frame?.State != frame.State || _frame?.Lanes.Any(l => l.State == 3) != frame.Lanes.Any(l => l.State == 3);
                if (_baseRevision == 0 && _committedValues != null && !IsDirty && !IsBusy && (frame.State & 4) != 0 &&
                    (!_awaitDifferentRevision.HasValue || frame.Revision != _awaitDifferentRevision.Value))
                { _baseRevision = frame.Revision; _awaitDifferentRevision = null; }
                var oldCount = _frame?.Lanes.Length ?? 0;
                for (var lane = frame.Lanes.Length; lane < oldCount; lane++) OutputReceived?.Invoke(lane + 1, null);
                _frame = frame; _lastFrame = Stopwatch.GetTimestamp(); _activated = (frame.State & 1) != 0;
                for (var lane = 0; lane < frame.Lanes.Length; lane++)
                    OutputReceived?.Invoke(lane + 1, frame.Lanes[lane].Valid ? (ushort)frame.Lanes[lane].Pulse : null);
                if (changed) PlaybackChanged?.Invoke(); else FrameChanged?.Invoke();
            });
        };
        _freshness.Tick += (_, _) => { if (IsConnected) FrameChanged?.Invoke(); };
        _freshness.Start();
    }
    public void SetConnection(bool connected)
    {
        ++_session; IsConnected = connected; IsSupported = false; _loaded = false;
        TimedAction.Reset();
        IsBusy = false; _frame = null; _baseRevision = 0; _awaitDifferentRevision = null; _device?.Reset();
        _committedValues = null;
        _previewPowered = false; _shared = null; _independent.Clear(); _elapsed.Clear(); _completed.Clear(); _timer.Stop();
        Message = FirmwareDiagnostic = ""; DocumentChanged?.Invoke();
    }
    public void AcceptSnapshot(IReadOnlyList<ReceivedParameter> snapshot)
    {
        if (!IsConnected) return;
        TimedAction.AcceptSnapshot(snapshot);
        var values = snapshot.ToDictionary(p => p.Name, p => p.Value, StringComparer.Ordinal);
        int Read(string name, int fallback = 0) => values.TryGetValue(name, out var n) && double.IsFinite(n) && n == Math.Truncate(n) ? (int)n : fallback;
        IsSupported = Read("SEQ_VER") == 4 && Read("SEQ_LANES") is 4 or 16 &&
            Read("SEQ_BLOCKS") is > 0 and <= 256 && Read("SEQ_PER_LANE") is > 0 and <= 32 && Read("SEQ_TYPES") == 7 && Read("SEQ_OUTPUTS") == 3;
        _activated = Read("SEQ_ENABLE") == 1;
        if (IsSupported)
        {
            BoardCapacity = new SequencerCapabilities(Read("SEQ_LANES"), Read("SEQ_PER_LANE"), Read("SEQ_BLOCKS"), 16);
            var caps = new SequencerCapabilities(Math.Clamp(Read("SEQ_TRACKS", 1), 0, BoardCapacity.LaneCount), BoardCapacity.BlocksPerLane, Math.Clamp(Read("SEQ_SLOTS", 8), 0, BoardCapacity.TotalBlocks), 16);
            if (_deviceCapabilities != caps) { _loaded = false; _committedValues = null; _baseRevision = 0; _frame = null; }
            if (_deviceCapabilities != caps || !_loaded) _device?.Reset(caps.LaneCount);
            _deviceCapabilities = caps;
            if (!_loaded || _committedValues == null)
            {
                _loaded = true;
                LoadInitialSnapshot(snapshot);

            }
        }
        DocumentChanged?.Invoke();
    }
    private void LoadInitialSnapshot(IReadOnlyList<ReceivedParameter> snapshot)
    {
        try
        {
            var values = snapshot.Where(p => double.IsFinite(p.Value) && p.Value == Math.Truncate(p.Value) && p.Value is >= 0 and <= 16777215)
                .ToDictionary(p => p.Name, p => (int)p.Value, StringComparer.Ordinal);
            var result = VektorSequencerProtocol.FromParameters(values, _deviceCapabilities);
            _baseRevision = _frame?.Revision ?? 0;
            _committedValues = VektorSequencerProtocol.ParameterValues(result.Document, _deviceCapabilities);
            if (!IsDirty)
            {
                Document = result.Document; Document.Expanded = BoardCapacity.LaneCount > 4; RememberDraft(); _store.SaveSequencerWorkspace(Document);
                Message = SequencerText.Get("ReadComplete");
            }
            else Message = SequencerText.Get("DraftRetained");
        }
        catch (Exception error) when (error is InvalidDataException or OverflowException)
        {
            // Disabled groups may be absent from discovery. Keep the editable local
            // document; Save reads parameter types by name as needed.
            Message = SequencerText.Get("DraftRetained");
        }
    }
    private async Task UpdateStatusAsync()
    {
        var session = _session;
        try { if (_device != null) await _device.StatusAsync(); }
        catch (Exception error) { if (session == _session && IsConnected) { Message = error.Message; FrameChanged?.Invoke(); } }
    }
    public void SetActivated(bool enabled)
    {
        if (IsConnected)
        {
            if (MayWrite?.Invoke() != true || IsBusy) return;
            _ = DeviceActionAsync(async () =>
            {
                await ActivateDeviceAsync(enabled);
                Feedback?.Invoke($"SEQ_ENABLE = {(enabled ? 1 : 0)} · {SequencerText.Get("Verified")}", AppNotificationSeverity.Success);

                if (!_loaded) _loaded = true;
            });
        }
        else
        {
            if (!enabled) SetPower(false);
            _offlineActivated = enabled; PlaybackChanged?.Invoke();
        }
    }
    public void ReadDevice() => _ = DeviceActionAsync(async () =>
    {
        var session = _session;
        var result = await _device!.ReadAsync(_deviceCapabilities);
        if (session != _session || !IsConnected) return;
        Document = result.Document; Document.Expanded = BoardCapacity.LaneCount > 4; _baseRevision = result.Revision; _awaitDifferentRevision = null; IsDirty = false;
        RememberDraft();
        _committedValues = VektorSequencerProtocol.ParameterValues(Document, Capabilities);
        _store.SaveSequencerWorkspace(Document); Message = SequencerText.Get("ReadComplete");
        Feedback?.Invoke(Message, AppNotificationSeverity.Success);
    });
    public void ApplyDevice()
    {
        if (CanApply) _ = DeviceActionAsync(async () => { await SaveToDeviceAsync(); });
    }
    public async Task<int?> ExposeNextTrackAsync()
    {
        if (!CanExposeTrack) return null;
        var slot = Capabilities.LaneCount;
        return await StageCapacityAsync(slot + 1, Capabilities.TotalBlocks) ? slot : null;
    }
    private async Task<bool> StageCapacityAsync(int tracks, int slots)
    {
        var staged = false;
        await DeviceActionAsync(async () =>
        {
            var session = _session;
            var previous = Capabilities;
            var expanded = previous with { LaneCount = tracks, TotalBlocks = slots };
            // Read hidden settings by name without writing or stopping playback.
            // Merge newly exposed blocks into the latest draft after the read, so
            // local edits made during the operation are retained as well.
            var restored = await _device!.ReadAsync(expanded, _deviceCapabilities);
            if (session != _session || !IsConnected) return;
            Document = ExpandedCapacityDraft(Document, restored.Document, previous, expanded);
            SaveEdit();
            Message = SequencerText.Get("CapacityStaged");
            staged = true;
        });
        return staged;
    }
    internal static SequencerDocument ExpandedCapacityDraft(SequencerDocument current, SequencerDocument restored,
        SequencerCapabilities previous, SequencerCapabilities expanded)
    {
        var draft = JsonSerializer.Deserialize<SequencerDocument>(JsonSerializer.Serialize(current))!;
        for (var lane = 0; lane < expanded.LaneCount; lane++)
        {
            if (lane >= previous.LaneCount) draft.Lanes[lane] = restored.Lanes[lane];
            else draft.Lanes[lane].Blocks.AddRange(restored.Lanes[lane].Blocks.Where(b => b.Slot > previous.TotalBlocks));
        }
        draft.RequestedTracks = expanded.LaneCount;
        draft.RequestedBlocks = expanded.TotalBlocks;
        VektorSequencerProtocol.Validate(draft, expanded);
        return draft;
    }
    public void ResizeCapacity(int tracks, int slots)
    {
        if (CapacityChangeBlockedReason(tracks, slots).Length != 0) return;
        if (tracks < 0 || tracks > BoardCapacity.LaneCount || slots < 0 || slots > BoardCapacity.TotalBlocks) return;
        if (tracks >= Capabilities.LaneCount && slots >= Capabilities.TotalBlocks)
        {
            if (tracks != Capabilities.LaneCount || slots != Capabilities.TotalBlocks)
                _ = StageCapacityAsync(tracks, slots);
            return;
        }
        _ = DeviceActionAsync(async () =>
        {
            await _device!.ResizeAsync(tracks, slots);
            _loaded = false; _committedValues = null;
            if (RefreshParameterDiscovery != null) await RefreshParameterDiscovery();
            Message = "Capacity updated. Hidden settings are retained. Read from device before editing.";
        });
    }
    private async Task<uint> SaveToDeviceAsync()
    {
        var session = _session; var version = _editVersion;
        var priorRevision = _frame?.Revision;
        var capacity = Capabilities;
        var capacityChanged = capacity != _deviceCapabilities;
        var result = await _device!.SaveAsync(Document, capacity, _committedValues, _deviceCapabilities);
        if (session != _session || !IsConnected) throw new OperationCanceledException();
        _baseRevision = result.Revision;
        if (capacityChanged)
        {
            _deviceCapabilities = capacity;
            _device.Reset(capacity.LaneCount);
            _frame = null;
            Document.RequestedTracks = Math.Max(Document.RequestedTracks, capacity.LaneCount);
            Document.RequestedBlocks = Math.Max(Document.RequestedBlocks, capacity.TotalBlocks);
        }
        _awaitDifferentRevision = result.Revision == 0 ? priorRevision : null;
        var values = VektorSequencerProtocol.ParameterValues(result.Document, Capabilities);
        var changes = values.Where(p => _committedValues == null || !_committedValues.TryGetValue(p.Key, out var old) || old != p.Value).ToArray();
        _committedValues = values;
        if (version == _editVersion)
        {
            Document = result.Document; Document.Expanded = BoardCapacity.LaneCount > 4; IsDirty = false; RememberDraft(); _store.SaveSequencerWorkspace(Document);
        }
        if (_baseRevision == 0 && _frame is { } frame && (frame.State & 4) != 0 && frame.Revision != priorRevision && !IsDirty)
        { _baseRevision = frame.Revision; _awaitDifferentRevision = null; }
        Message = SequencerText.Get("Applied");
        Feedback?.Invoke($"{Message}\n{DescribeChanges(changes)}", AppNotificationSeverity.Success);
        if (capacityChanged && RefreshParameterDiscovery != null) await RefreshParameterDiscovery();
        return result.Revision;
    }
    private async Task ActivateDeviceAsync(bool enabled)
    {
        var changed = _activated != enabled;
        await _device!.ActivateAsync(enabled);
        _activated = enabled;
        if (changed && RefreshParameterDiscovery != null) await RefreshParameterDiscovery();
    }
    public void RequestStatus() => _ = DeviceActionAsync(async () => { await _device!.StatusAsync(); });
    public void StopAll()
    {
        if (IsConnected) return;
        StopShared(); foreach (var lane in _independent.Keys.ToArray()) StopLane(lane);
    }
    public void NotifyPermissionsChanged() { TimedAction.Notify(); PlaybackChanged?.Invoke(); }
    public void ReportError(string message) { Message = message; Feedback?.Invoke(message, AppNotificationSeverity.Error); FrameChanged?.Invoke(); }
    public void Dispose() { _freshness.Stop(); _timer.Stop(); _device?.Dispose(); }
    public void ReceiveParameter(ReceivedParameter parameter)
    {
        if (!IsConnected || parameter.Name != "SEQ_ENABLE") return;
        var changed = _activated != (parameter.Value == 1);
        _activated = parameter.Value == 1;
        if (changed) DocumentChanged?.Invoke();
    }
    private async Task DeviceActionAsync(Func<Task> action)
    {
        if (!IsConnected || !IsSupported || _device == null || IsBusy) return;
        var session = _session;
        await _actions.WaitAsync();
        if (session != _session || !IsConnected) { _actions.Release(); return; }
        IsBusy = true; Message = SequencerText.Get("Working"); PlaybackChanged?.Invoke();
        try { await action(); if (session == _session && Message == SequencerText.Get("Working")) Message = ""; }
        catch (Exception error) { if (session == _session) { Message = error.Message; Feedback?.Invoke(Message, AppNotificationSeverity.Error); } }
        finally
        {
            if (session == _session) { IsBusy = false; DocumentChanged?.Invoke(); }
            _actions.Release();
        }
    }
    private static string DescribeChanges(IEnumerable<KeyValuePair<string, string>> changes)
    {
        var items = changes.OrderByDescending(p => p.Key.EndsWith("_AUTOSTART", StringComparison.Ordinal)).ToArray();
        return string.Join("; ", items.Take(8).Select(p => $"{p.Key} = {p.Value}")) +
            (items.Length > 8 ? string.Format(SequencerText.Get("MoreParameters"), items.Length - 8) : "");
    }
}
