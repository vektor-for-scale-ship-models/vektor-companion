using System.Collections.ObjectModel;
using Vektor.Desktop.Services.Can;
using Vektor.Desktop.Localization;

namespace Vektor.Desktop.ViewModels;

public sealed record CanBusChoice(int Number, string Label);

public sealed class CanFrameRow
{
    public required CanFrame Frame { get; init; }
    public string Time => Frame.ReceivedAt.ToLocalTime().ToString("HH:mm:ss.fff");
    public string Bus => Frame.BusLabel;
    public string Id => Frame.IdHex;
    public string Format => Frame.Kind;
    public int Dlc => Frame.Dlc;
    public int Length => Frame.Length;
    public string Bytes => BitConverter.ToString(Frame.Data).Replace('-', ' ');
}

/// <summary>Read-only CAN explorer with a bounded background capture and batched UI snapshots.</summary>
public sealed partial class CanExplorerViewModel : ViewModelBase
{
    public const int CategoryIndex = 12; // Keep synchronized with HardwareView tabs/mobile entries.
    private readonly MavlinkCanLink _link;
    private readonly CanCaptureService _capture = new();
    private CanBusChoice _selectedBus;
    private CanFrameRow? _selectedFrame;
    private string _search = "";
    private string _status = UiLanguage.ResourceText("CanStateDisconnected");
    private string _metrics = "RX 0.0 frames/s · captured 0 · evicted 0";
    private string _detail = UiLanguage.ResourceText("CanSelectFrame");
    private bool _ready;
    private bool _mavlinkV2;
    private bool _arduPilot;
    private bool _busy;
    private bool _paused;
    private int _stopInProgress;
    private long _lastTotal = -1;
    private DateTimeOffset _startedAt;

    public CanExplorerViewModel(MavlinkCanLink link)
    {
        _link = link;
        _link.FrameReceived += _capture.Accept;
        _selectedBus = Buses[0];
    }

    public IReadOnlyList<CanBusChoice> Buses { get; } = [new(1, "CAN1"), new(2, "CAN2")];
    public ObservableCollection<CanFrameRow> Frames { get; } = [];
    public CanBusChoice SelectedBus
    {
        get => _selectedBus;
        set
        {
            if (value is null || !SetField(ref _selectedBus, value)) return;
            if (IsMonitoring) _ = StopAsync();
        }
    }
    public CanFrameRow? SelectedFrame
    {
        get => _selectedFrame;
        set
        {
            if (!SetField(ref _selectedFrame, value)) return;
            Detail = value is null ? UiLanguage.ResourceText("CanSelectFrame")
                : $"{value.Time} · {value.Bus} · {value.Id} · {value.Format}\n" +
                  $"DLC {value.Dlc} · {value.Length} bytes\n{value.Bytes}";
        }
    }
    public string SearchText
    {
        get => _search;
        set { if (SetField(ref _search, value)) { _lastTotal = -1; RefreshFrames(); } }
    }
    public string Status { get => _status; private set => SetField(ref _status, value); }
    public string Metrics { get => _metrics; private set => SetField(ref _metrics, value); }
    public string Detail { get => _detail; private set => SetField(ref _detail, value); }
    public bool IsBusy { get => _busy; private set { if (SetField(ref _busy, value)) NotifyActions(); } }
    public bool IsMonitoring => _link.ActiveBus != 0;
    public bool CanStart => _ready && _mavlinkV2 && _arduPilot && !IsBusy && !IsMonitoring;
    public bool CanStop => IsMonitoring && Volatile.Read(ref _stopInProgress) == 0;
    public string PauseLabel => UiLanguage.ResourceText(_paused ? "CanResume" : "CanPause");

    private void NotifyActions()
    {
        OnPropertyChanged(nameof(CanStart));
        OnPropertyChanged(nameof(CanStop));
        OnPropertyChanged(nameof(IsMonitoring));
    }

    public async Task StartAsync()
    {
        if (!CanStart) return;
        IsBusy = true;
        try
        {
            _capture.Clear();
            _lastTotal = -1;
            Frames.Clear();
            SelectedFrame = null;
            Status = UiLanguage.ResourceText("CanStateStarting");
            await _link.StartAsync(SelectedBus.Number);
            await BeginDroneCanAsync();
            if (!IsMonitoring) throw new OperationCanceledException("CAN forwarding session ended during startup.");
            _startedAt = DateTimeOffset.UtcNow;
            Status = string.Format(UiLanguage.ResourceText("CanStateMonitoring"), SelectedBus.Label);
        }
        catch (OperationCanceledException)
        {
            EndDroneCan();
            await _link.StopAsync();
            Status = UiLanguage.ResourceText("CanStateCancelled");
        }
        catch (Exception error)
        {
            EndDroneCan();
            await _link.StopAsync();
            Status = error is TimeoutException ? UiLanguage.ResourceText("CanStateNoAck") : error.Message;
        }
        finally { IsBusy = false; NotifyActions(); }
    }

    public async Task StopAsync()
    {
        if (!IsMonitoring && !IsBusy) return;
        if (Interlocked.Exchange(ref _stopInProgress, 1) != 0) return;
        // Disable controls while the best-effort stop packet is sent.
        EndDroneCan();
        IsBusy = true;
        try
        {
            await _link.StopAsync();
            Status = _link.LastError.Length > 0 && _link.LastError.StartsWith("Could not disable", StringComparison.Ordinal)
                ? _link.LastError : UiLanguage.ResourceText("CanStateStopped");
        }
        catch (Exception error) { Status = error.Message; }
        finally { IsBusy = false; Volatile.Write(ref _stopInProgress, 0); NotifyActions(); }
    }

    public void ResetSession()
    {
        EndDroneCan();
        _link.CancelSession();
        _capture.Clear();
        Frames.Clear();
        SelectedFrame = null;
        _lastTotal = -1;
        _ready = false;
        _mavlinkV2 = false;
        _arduPilot = false;
        _paused = false;
        IsBusy = false;
        Metrics = "RX 0.0 frames/s · captured 0 · evicted 0";
        Status = UiLanguage.ResourceText("CanStateDisconnected");
        OnPropertyChanged(nameof(PauseLabel));
        NotifyActions();
    }

    public void RefreshLanguage()
    {
        OnPropertyChanged(nameof(PauseLabel));
        if (SelectedFrame is null) Detail = UiLanguage.ResourceText("CanSelectFrame");
        if (!_ready) Status = UiLanguage.ResourceText("CanStateAwaiting");
    }

    public void Clear()
    {
        ClearDroneCanTraffic();
        _capture.Clear();
        _lastTotal = -1;
        Frames.Clear();
        SelectedFrame = null;
        RefreshFrames();
    }

    public void TogglePause()
    {
        _paused = !_paused;
        OnPropertyChanged(nameof(PauseLabel));
        if (!_paused) { _lastTotal = -1; RefreshFrames(); }
    }

    /// <summary>Invoked on UI thread by the existing shared 250/500 ms timer.</summary>
    public void Refresh(bool sessionReady, int protocolVersion, int autopilot)
    {
        _ready = sessionReady;
        _mavlinkV2 = protocolVersion >= 2;
        _arduPilot = autopilot == 3;
        if (!sessionReady && IsMonitoring)
        {
            EndDroneCan();
            _link.CancelSession();
        }
        var snapshot = _capture.Snapshot();
        Metrics = $"RX {snapshot.FramesPerSecond:F1} frames/s · captured {snapshot.Total:N0} · evicted {snapshot.Evicted:N0}";
        if (IsMonitoring)
        {
            var quiet = snapshot.FramesPerSecond == 0 && (DateTimeOffset.UtcNow - _startedAt).TotalSeconds > 3;
            Status = quiet ? string.Format(UiLanguage.ResourceText("CanStateQuiet"), SelectedBus.Label) : string.Format(UiLanguage.ResourceText("CanStateMonitoring"), SelectedBus.Label);
        }
        else if (!string.IsNullOrEmpty(_link.LastError) && _link.LastError.StartsWith("CAN forwarding refresh", StringComparison.Ordinal))
            Status = _link.LastError;
        else if (!sessionReady) Status = UiLanguage.ResourceText("CanStateAwaiting");
        else if (!_mavlinkV2) Status = UiLanguage.ResourceText("CanStateNeedV2");
        else if (!_arduPilot) Status = UiLanguage.ResourceText("CanStateNeedArduPilot");
        else if (Status.StartsWith(UiLanguage.ResourceText("CanStateDisconnected"), StringComparison.Ordinal)) Status = UiLanguage.ResourceText("CanStateAvailable");
        NotifyActions();
        RefreshDroneCan();
        if (_decodedListDirty) RefreshDecodedList();
        if (!_paused && snapshot.Total != _lastTotal) RefreshFrames(snapshot);
    }

    private void RefreshFrames(CanCaptureSnapshot? snapshot = null)
    {
        if (_paused) return;
        var query = SearchText.Trim();
        // Search the entire bounded capture history, not just the latest 200 rows.
        snapshot = query.Length > 0 ? _capture.Snapshot(CanCaptureService.Capacity)
            : snapshot ?? _capture.Snapshot();
        _lastTotal = snapshot.Total;
        var rows = snapshot.Frames.Where(frame => query.Length == 0 ||
            frame.IdHex.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            frame.BytesHex.Contains(query.Replace(" ", "", StringComparison.Ordinal), StringComparison.OrdinalIgnoreCase) ||
            frame.BusLabel.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            frame.Kind.Contains(query, StringComparison.OrdinalIgnoreCase)).Take(200).ToArray();
        var selected = SelectedFrame?.Frame;
        Frames.Clear();
        CanFrameRow? match = null;
        foreach (var frame in rows)
        {
            var row = new CanFrameRow { Frame = frame };
            Frames.Add(row);
            if (ReferenceEquals(frame, selected)) match = row;
        }
        if (selected is not null) SelectedFrame = match;
    }
}
