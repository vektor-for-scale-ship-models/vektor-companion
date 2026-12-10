using System.Diagnostics;
using Avalonia.Threading;
using Vektor.Desktop.Models;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

internal sealed partial class SequencerViewModel
{
    private SequencerDeviceService? _device;
    public TimedActionViewModel TimedAction { get; } = new();
    public Func<Task>? RefreshParameterDiscovery { get; set; }
    private SequencerCapabilities _deviceCapabilities = SequencerCapabilities.Light;
    private SequencerFrame? _frame;
    private long _lastFrame;
    private int _session;
    private bool _activated = true, _loaded;
    public bool BootAutostartPending => IsConnected && !TelemetryStale && _frame is { } frame && (frame.State & 64) != 0;
    public event Action<string, AppNotificationSeverity>? Feedback;
    private Dictionary<string, string>? _committedValues;
    private uint _baseRevision;
    private readonly DispatcherTimer _freshness = new() { Interval = TimeSpan.FromMilliseconds(250) };
    public bool IsConnected { get; private set; }
    public RoutingViewModel? Router { get; set; }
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
    public bool CanControl => !IsConnected || IsSupported;
    public bool CanApply => IsConnected && IsSupported;
    private readonly SemaphoreSlim _actions = new(1, 1);
    private int _editVersion;
    public string Message { get; private set; } = "";
    public string ConnectionStatus => !IsConnected ? SequencerText.Get("Offline") : !IsSupported ? SequencerText.Get("Unsupported") :
        $"{SequencerText.Get(TelemetryStale ? "Stale" : "Connected")} · r{_frame?.Revision ?? 0}" +
        (BootAutostartPending ? $" · {SequencerText.Get("AutostartPending")}" : "") + ConfigurationStatus +
        (_frame is { } f && (f.State & 8) == 0 ? $" · {SequencerText.Get("StorageUnavailable")}" : "") +
        (!IsBusy && _loaded && _frame is { } current && current.Revision != _baseRevision ? $" · {SequencerText.Get("DeviceChanged")}" : "");
    private string ConfigurationStatus => _frame is { } f && ((f.State >> 16) & 15) is var config && config != 2
        ? " · " + SequencerText.Get(config switch { 0 => "ConfigLoading", 3 => "ConfigCorrupt", _ => "Unsupported" }) : "";
    public bool DocumentMatchesDevice => !IsDirty && (!IsConnected || _frame?.Revision == _baseRevision);
    public int ActualBlock(int lane) => !TelemetryStale && DocumentMatchesDevice ? LaneFrame(lane)?.Position ?? 0 : 0;
    public bool HasOutput(int lane) => !IsConnected || !TelemetryStale && LaneFrame(lane)?.Valid == true;
    public string PlaybackReadout(int lane)
    {
        if (!IsConnected || TelemetryStale || LaneFrame(lane) is not { } f) return "";
        return $"{LaneName(lane)} · {SequencerText.Get("Block")} {f.Position} (#{f.BlockSlot}) · " +
            $"PWM {(f.Valid ? f.Pulse + " µs" : "—")} · {SequencerText.Get("Elapsed")} {f.Elapsed / 1000d:0.000} s · " +
            $"{f.Time & 65535}/{f.Time >> 16} ms";
    }
    public event Action<int, ushort?>? OutputReceived;
    public string DeviceDetails(int lane)
    {
        if (!IsConnected || TelemetryStale || LaneFrame(lane) is not { } f) return "";
        var reason = f.Reason switch { 1 => "Stopped", 2 => "Power off", 3 => "Input lost", 4 => "Route changed", 5 => "Loop gap", 6 => "Configuration", 7 => "Deactivated", _ => "" };
        return $" · B{f.Position} · {f.Time & 65535}/{f.Time >> 16} ms" + (f.Holding ? " · Hold" : "") +
            (!f.Valid ? " · —" : "") + (reason.Length > 0 ? $" · {reason}" : "");
    }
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
        IsBusy = false; _frame = null; _baseRevision = 0; _device?.Reset();
        _committedValues = null;
        _previewPowered = false; _shared = null; _independent.Clear(); _elapsed.Clear(); _completed.Clear(); _timer.Stop();
        Message = ""; DocumentChanged?.Invoke();
    }
    public void AcceptSnapshot(IReadOnlyList<ReceivedParameter> snapshot)
    {
        if (!IsConnected) return;
        TimedAction.AcceptSnapshot(snapshot);
        var values = snapshot.ToDictionary(p => p.Name, p => p.Value, StringComparer.Ordinal);
        int Read(string name, int fallback = 0) => values.TryGetValue(name, out var n) && double.IsFinite(n) && n == Math.Truncate(n) ? (int)n : fallback;
        var schema = Read("SEQ_SCHEMA");
        IsSupported = Read("SEQ_VER") == 2 && schema == 3 && Read("SEQ_LANES") is 4 or 16 &&
            Read("SEQ_BLOCKS") is > 0 and <= 256 && Read("SEQ_PER_LANE") is > 0 and <= 32 && Read("SEQ_TYPES") == 7 && Read("SEQ_OUTPUTS") == 3;
        _activated = Read("SEQ_ENABLE") == 1;
        if (IsSupported)
        {
            var caps = new SequencerCapabilities(Read("SEQ_LANES"), Read("SEQ_PER_LANE"), Read("SEQ_BLOCKS"), 18);
            if (_deviceCapabilities != caps || !_loaded) _device?.Reset(caps.LaneCount);
            _deviceCapabilities = caps;
            if (!_loaded)
            {
                _loaded = true;
                LoadInitialSnapshot(snapshot);
                _ = UpdateStatusAsync();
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
            var result = VektorSequencerProtocol.FromParameters(values, Capabilities);
            _baseRevision = result.Revision;
            _committedValues = VektorSequencerProtocol.ParameterValues(result.Document, Capabilities);
            if (!IsDirty)
            {
                Document = result.Document; RememberDraft(); _store.SaveSequencerWorkspace(Document);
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
            _ = DeviceActionAsync(async () =>
            {
                await ActivateDeviceAsync(enabled);
                Feedback?.Invoke($"SEQ_ENABLE = {(enabled ? 1 : 0)} · {SequencerText.Get("Verified")}", AppNotificationSeverity.Success);
                _ = UpdateStatusAsync();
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
        var result = await _device!.ReadAsync(Capabilities);
        if (session != _session || !IsConnected) return;
        Document = result.Document; _baseRevision = result.Revision; IsDirty = false;
        RememberDraft();
        _committedValues = VektorSequencerProtocol.ParameterValues(Document, Capabilities);
        _store.SaveSequencerWorkspace(Document); Message = SequencerText.Get("ReadComplete");
        Feedback?.Invoke(Message, AppNotificationSeverity.Success);
    });
    public void ApplyDevice() => _ = DeviceActionAsync(async () => { await SaveToDeviceAsync(); _ = UpdateStatusAsync(); });
    private async Task<uint> SaveToDeviceAsync()
    {
        var session = _session; var version = _editVersion;
        var result = await _device!.SaveAsync(Document, Capabilities);
        if (session != _session || !IsConnected) throw new OperationCanceledException();
        _baseRevision = result.Revision;
        var values = VektorSequencerProtocol.ParameterValues(result.Document, Capabilities);
        var changes = values.Where(p => _committedValues == null || !_committedValues.TryGetValue(p.Key, out var old) || old != p.Value).ToArray();
        _committedValues = values;
        if (version == _editVersion)
        {
            Document = result.Document; IsDirty = false; RememberDraft(); _store.SaveSequencerWorkspace(Document);
        }
        Message = SequencerText.Get("Applied");
        Feedback?.Invoke($"{Message}\n{DescribeChanges(changes)}", AppNotificationSeverity.Success);
        return result.Revision;
    }
    private async Task StartDeviceAsync(int? lane, bool start = true)
    {
        var revision = await SaveToDeviceAsync();
        await ActivateDeviceAsync(true);
        await _device!.ControlAsync(1, 0, revision);
        if (start) await _device.ControlAsync(lane.HasValue && Document.Lanes[lane.Value].Independent ? 5 : 3,
            lane.HasValue && Document.Lanes[lane.Value].Independent ? lane.Value + 1 : 0, revision);
        _ = UpdateStatusAsync();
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
        if (IsConnected) { _ = DeviceActionAsync(() => _device!.ControlAsync(7, 0, 0)); return; }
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
        if (!IsConnected || !IsSupported || _device == null) return;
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
