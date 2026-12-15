using System.Collections.ObjectModel;
using Avalonia.Threading;
using Vektor.Desktop.Localization;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

public readonly record struct FunctionConfiguration(int Number, int Enable, int Type, int Mode, int Low, int High)
{
    public IEnumerable<(string Name, int Value)> Parameters(bool includeEnable = true)
    {
        if (includeEnable) yield return (VektorFunctionProtocol.Parameter(Number, "ENABLE"), Enable);
        yield return (VektorFunctionProtocol.Parameter(Number, "TYPE"), Type);
        yield return (VektorFunctionProtocol.Parameter(Number, "MODE"), Mode);
        yield return (VektorFunctionProtocol.Parameter(Number, "LOW"), Low);
        yield return (VektorFunctionProtocol.Parameter(Number, "HIGH"), High);
    }
}

public readonly record struct FunctionSyncRequest(
    int Number,
    int Revision,
    FunctionConfiguration Before,
    FunctionConfiguration Desired);

public readonly record struct FunctionSyncResult(
    bool Success,
    FunctionConfiguration Confirmed,
    string Message,
    bool ConfirmedKnown = true);

public readonly record struct FunctionTelemetrySyncRequest(int Revision, int Before, int Desired);
public readonly record struct FunctionTelemetrySyncResult(bool Success, int Confirmed, string Message);

public enum FunctionSyncFeedbackKind
{
    Configuration,
    InputRoute
}

public readonly record struct FunctionSyncFeedback(
    int Number,
    bool Success,
    FunctionSyncFeedbackKind Kind);

/// <summary>
/// Firmware-backed VFN1..10 editor. Firmware fields use click-to-commit semantics with
/// latest-value-only write-behind. Display names remain per-user UI preferences.
/// </summary>
public sealed class FunctionsViewModel : ViewModelBase
{
    private static readonly TimeSpan NumericQuietPeriod = TimeSpan.FromMilliseconds(200);
    private readonly ApplicationSettingsStore _store;
    private readonly Dictionary<int, FunctionConfiguration> _vehicle = new();
    private readonly DispatcherTimer _syncTick = new() { Interval = TimeSpan.FromMilliseconds(25) };
    private FunctionSlotViewModel _selected;
    private bool _supported;
    private bool _busy;
    private bool _editingAllowed = true;
    private bool _sending;
    private string _message = "";
    private string _effectiveVrs = "—";
    private string _effectiveHeading = "—";
    private DateTimeOffset _vrsAt;
    private DateTimeOffset _headingAt;
    private decimal _telemetryRateHz = 1;
    private decimal _vehicleTelemetryRateHz = 1;
    private bool _telemetryPending;
    private bool _telemetryInFlight;
    private int _telemetryRevision;
    private DateTimeOffset _telemetryDueAt;
    private string _telemetrySyncKey = "VfnSyncUnavailable";
    private string _telemetrySyncDetail = "";
    private int _epoch;
    private int _routingDraftNumber = 1;

    public event Action? Changed;
    public event Action<int>? AssignInputRequested;
    public event Action<FunctionSyncFeedback>? SyncFeedback;
    public Func<FunctionSyncRequest, Task<FunctionSyncResult>>? SlotSyncRequested { get; set; }
    public Func<FunctionTelemetrySyncRequest, Task<FunctionTelemetrySyncResult>>? TelemetrySyncRequested { get; set; }

    public FunctionsViewModel(ApplicationSettingsStore store)
    {
        _store = store;
        store.MigrateActiveFunctionProfileToDefault();
        var names = store.LoadFunctionDrafts("Default").ToDictionary(x => x.Number);
        Slots = new ObservableCollection<FunctionSlotViewModel>(Enumerable.Range(1, 10)
            .Select(number => new FunctionSlotViewModel(this, number, names.GetValueOrDefault(number))));
        _selected = Slots[0];
        _syncTick.Tick += OnSyncTick;
        UiLanguage.Changed += (_, _) =>
        {
            foreach (var slot in Slots) slot.RefreshLocalized();
            OnPropertyChanged(nameof(ProfileDisplay));
            OnPropertyChanged(nameof(RoutingDraftTitle));
            OnPropertyChanged(nameof(CapabilityStatus));
            OnPropertyChanged(nameof(PendingCountDisplay));
            OnPropertyChanged(nameof(EffectiveStatus));
            OnPropertyChanged(nameof(TelemetrySyncStatus));
            Changed?.Invoke();
        };
    }

    public ObservableCollection<FunctionSlotViewModel> Slots { get; }
    public FunctionSlotViewModel Selected { get => _selected; set { if (value is not null && SetField(ref _selected, value)) OnPropertyChanged(nameof(CanUseSequenceSuggestion)); } }
    public string ProfileDisplay => UiLanguage.ResourceText("FunctionsProfileDefault");
    public int ConfiguredCount => Slots.Count(slot => slot.IsConfigured);
    public string Message { get => _message; private set => SetField(ref _message, value); }
    public bool IsSupported { get => _supported; private set { if (SetField(ref _supported, value)) UpdateEditorState(); } }
    public bool SupportsStartSequence { get; private set; }
    public int SequenceTrackCount { get; private set; }
    internal Func<int, string>? SequenceTrackName { get; set; }
    internal string TrackLabel(int track) => SequenceTrackName?.Invoke(track - 1) ?? $"Track {track}";
    public bool IsBusy { get => _busy; private set { if (SetField(ref _busy, value)) UpdateEditorState(); } }

    public bool CanEdit => _editingAllowed && IsSupported && !IsBusy;
    public void SetEditingAllowed(bool allowed)
    {
        if (_editingAllowed == allowed) return;
        _editingAllowed = allowed;
        OnPropertyChanged(nameof(CanEdit));
        Changed?.Invoke();
    }

    public bool HasPendingChanges => PendingCount > 0;
    public int PendingCount => Slots.Count(slot => slot.HasPendingWrite) + ((_telemetryPending || _telemetryInFlight) ? 1 : 0);
    public int FunctionRouteSyncCount => Slots.Count(slot => slot.RouteSyncInFlight);
    public bool TelemetryRateChanged => IsSupported && _telemetryRateHz != _vehicleTelemetryRateHz;
    public string TelemetrySyncStatus => UiLanguage.ResourceText(_telemetrySyncKey) +
        (string.IsNullOrWhiteSpace(_telemetrySyncDetail) ? "" : $" · {_telemetrySyncDetail}");
    public bool TelemetryFeedbackPending => _telemetryPending || _telemetryInFlight;
    public bool TelemetryFeedbackFailed => !_telemetryPending && !_telemetryInFlight && _telemetrySyncKey == "VfnSyncFailed";
    public bool TelemetryFeedbackVerified => !_telemetryPending && !_telemetryInFlight && _telemetrySyncKey == "VfnSyncSynced";

    public decimal TelemetryRateHz
    {
        get => _telemetryRateHz;
        set => SetTelemetryRate(value, immediate: false);
    }

    /// <summary>
    /// Requests the firmware telemetry rate from application navigation policy. Navigation
    /// changes are not user spinner edits, so they bypass the numeric quiet period while
    /// preserving the same queued/write/readback state machine and visible feedback.
    /// </summary>
    public void RequestTelemetryRate(int hz, bool immediate = true) =>
        SetTelemetryRate(Math.Clamp(hz, 0, 10), immediate);

    private void SetTelemetryRate(decimal value, bool immediate)
    {
        var next = Math.Clamp(value, 0m, 10m);
        if (!SetField(ref _telemetryRateHz, next, nameof(TelemetryRateHz)))
        {
            if (immediate && _telemetryPending)
            {
                _telemetryDueAt = DateTimeOffset.UtcNow;
                _syncTick.Start();
            }
            return;
        }
        if (!IsSupported || IsBusy)
        {
            NotifyPending();
            Changed?.Invoke();
            return;
        }
        ScheduleTelemetrySync(immediate);
    }

    internal bool SlotIsPending(FunctionSlotViewModel slot) => slot.HasPendingWrite;
    public bool CanApply => false; // Retained only for compatibility with older bindings/tests.
    public void SetRoutePending(bool pending)
    {
        // Router owns ordinary staged route state. Function input assignments started from
        // Functions are tracked per slot through BeginRouteSync/CompleteRouteSync.
        NotifyPending();
    }
    public string PendingCountDisplay => PendingCount == 0
        ? UiLanguage.ResourceText("VfnNoPendingWrites")
        : string.Format(UiLanguage.ResourceText("VfnPendingWrites"), PendingCount);
    public string CapabilityStatus => UiLanguage.ResourceText(!IsSupported ? "VfnCapabilityMissing" :
        IsBusy ? "VfnCapabilityBusy" : "VfnCapabilityReady");
    public string EffectiveStatus => !IsSupported ? UiLanguage.ResourceText("VfnGatesStale") :
        string.Format(UiLanguage.ResourceText("VfnGateSummary"),
            DateTimeOffset.UtcNow - _vrsAt < TimeSpan.FromSeconds(4)
                ? UiLanguage.ResourceText(_effectiveVrs == "on" ? "VfnOn" : "VfnOff")
                : UiLanguage.ResourceText("VfnNoLive"),
            DateTimeOffset.UtcNow - _headingAt < TimeSpan.FromSeconds(4)
                ? UiLanguage.ResourceText(_effectiveHeading == "on" ? "VfnOn" : "VfnOff")
                : UiLanguage.ResourceText("VfnNoLive"));
    public bool HasRoutingDraft => false;
    public int RoutingDraftNumber => _routingDraftNumber;
    public string RoutingDraftTitle => $"F{_routingDraftNumber} · {Slots[_routingDraftNumber - 1].DisplayName}";
    public string RoutingDraftSource { get => Slots[_routingDraftNumber - 1].SourceDisplay; set => AssignSource(_routingDraftNumber, value); }
    public IReadOnlyList<string> InputChoices { get; } = ["—", .. Enumerable.Range(1, 18).Select(n => $"RC{n}")];

    private void UpdateEditorState()
    {
        OnPropertyChanged(nameof(CanEdit));
        OnPropertyChanged(nameof(CanApply));
        OnPropertyChanged(nameof(CapabilityStatus));
    }

    public void SetBusy(bool busy, string? status = null)
    {
        IsBusy = busy;
        if (status is not null) Message = status;
    }
    public void Report(string status) => Message = status;

    public void AcceptSnapshot(IEnumerable<ReceivedParameter> parameters)
    {
        ++_epoch;
        _syncTick.Stop();
        _sending = false;
        _telemetryPending = _telemetryInFlight = false;
        var byName = parameters.ToDictionary(p => p.Name, StringComparer.Ordinal);
        SupportsStartSequence = TimedActionSettings.ParameterNames.All(byName.ContainsKey);
        SequenceTrackCount = byName.TryGetValue("SEQ_VER", out var version) && version.Value == 4 && byName.TryGetValue("SEQ_TRACKS", out var tracks) ? Math.Clamp((int)tracks.Value, 0, 16) : 0;
        var complete = byName.ContainsKey("VFN_TEL_HZ") &&
            Enumerable.Range(1, 10).All(n => new[] { "ENABLE", "TYPE", "MODE", "LOW", "HIGH" }
                .All(field => byName.ContainsKey(VektorFunctionProtocol.Parameter(n, field))));
        _vehicle.Clear();
        IsSupported = complete;
        if (!complete)
        {
            _telemetrySyncKey = "VfnSyncUnavailable";
            _telemetrySyncDetail = "";
            Message = byName.ContainsKey("VFN1_TYPE")
                ? "Incomplete VFN parameter snapshot. Refresh parameters before editing."
                : "Firmware does not advertise VFN functions. No function writes are allowed.";
            foreach (var slot in Slots) slot.MarkUnavailable();
            NotifyPending();
            return;
        }
        _vehicleTelemetryRateHz = (decimal)Math.Clamp(byName["VFN_TEL_HZ"].Value, 0d, 10d);
        _telemetryRateHz = _vehicleTelemetryRateHz;
        _telemetrySyncKey = "VfnSyncSynced";
        _telemetrySyncDetail = "";
        OnPropertyChanged(nameof(TelemetryRateHz));
        OnPropertyChanged(nameof(TelemetrySyncStatus));
        foreach (var slot in Slots)
        {
            var n = slot.Number;
            var config = new FunctionConfiguration(n,
                Int(byName[VektorFunctionProtocol.Parameter(n, "ENABLE")]),
                Int(byName[VektorFunctionProtocol.Parameter(n, "TYPE")]),
                Int(byName[VektorFunctionProtocol.Parameter(n, "MODE")]),
                Int(byName[VektorFunctionProtocol.Parameter(n, "LOW")]),
                Int(byName[VektorFunctionProtocol.Parameter(n, "HIGH")]));
            _vehicle[n] = config;
            slot.Load(config);
        }
        Message = UiLanguage.ResourceText("VfnLiveWriteReady");
        NotifyPending();
        Changed?.Invoke();
    }

    private static int Int(ReceivedParameter parameter) => double.IsFinite(parameter.Value) &&
        parameter.Value >= int.MinValue && parameter.Value <= int.MaxValue
        ? (int)Math.Round(parameter.Value) : int.MinValue;

    public void ClearVehicle()
    {
        ++_epoch;
        _syncTick.Stop();
        _sending = false;
        _vehicle.Clear();
        IsSupported = false;
        SupportsStartSequence = false;
        SequenceTrackCount = 0;
        SuggestSequence(0);
        IsBusy = false;
        _vrsAt = _headingAt = default;
        _telemetryPending = _telemetryInFlight = false;
        _telemetryRateHz = _vehicleTelemetryRateHz = 1m;
        _telemetrySyncKey = "VfnSyncUnavailable";
        _telemetrySyncDetail = "";
        OnPropertyChanged(nameof(TelemetryRateHz));
        OnPropertyChanged(nameof(TelemetrySyncStatus));
        _effectiveVrs = _effectiveHeading = "—";
        foreach (var slot in Slots) slot.ClearVehicle();
        Message = UiLanguage.ResourceText("VfnVehicleDisconnected");
        NotifyPending();
        OnPropertyChanged(nameof(EffectiveStatus));
        Changed?.Invoke();
    }

    public void SelectProfile(string profile) { /* Retired: firmware configuration is per vehicle, not a local profile. */ }

    internal void OnSlotConfigurationChanged(FunctionSlotViewModel slot, bool debounce)
    {
        if (!IsSupported || IsBusy)
        {
            slot.SetConfigFailure(UiLanguage.ResourceText("VfnSyncUnavailable"));
            NotifyPending();
            Changed?.Invoke();
            return;
        }
        slot.ScheduleConfigSync(debounce ? NumericQuietPeriod : TimeSpan.Zero);
        _syncTick.Start();
        Message = $"{slot.SlotLabel}: {UiLanguage.ResourceText("VfnSyncPending")}";
        NotifyPending();
        Changed?.Invoke();
    }

    internal void OnSlotDisplayNameChanged(FunctionSlotViewModel slot)
    {
        try
        {
            _store.SaveFunctionDraft(slot.ToStored(), "Default");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Message = $"Unable to save display name: {error.Message}";
        }
        OnPropertyChanged(nameof(RoutingDraftTitle));
        OnPropertyChanged(nameof(ConfiguredCount));
        Changed?.Invoke();
    }

    private void ScheduleTelemetrySync(bool immediate = false)
    {
        _telemetryRevision++;
        _telemetryPending = true;
        _telemetryDueAt = immediate ? DateTimeOffset.UtcNow : DateTimeOffset.UtcNow + NumericQuietPeriod;
        _telemetrySyncKey = "VfnSyncPending";
        _telemetrySyncDetail = UiLanguage.ResourceText(immediate ? "VfnAutoTelemetryDetail" : "VfnDebounceDetail");
        _syncTick.Start();
        OnPropertyChanged(nameof(TelemetrySyncStatus));
        NotifyPending();
        Changed?.Invoke();
    }

    private async void OnSyncTick(object? sender, EventArgs e)
    {
        if (_sending) return;
        if (!HasPendingChanges)
        {
            _syncTick.Stop();
            return;
        }

        var now = DateTimeOffset.UtcNow;
        var slot = Slots.Where(s => s.ConfigPending && !s.ConfigInFlight && s.ConfigDueAt <= now)
            .OrderBy(s => s.ConfigDueAt).FirstOrDefault();
        if (slot is not null)
        {
            await SendSlotAsync(slot);
            return;
        }
        if (_telemetryPending && !_telemetryInFlight && _telemetryDueAt <= now)
            await SendTelemetryAsync();
    }

    private async Task SendSlotAsync(FunctionSlotViewModel slot)
    {
        if (SlotSyncRequested is null)
        {
            slot.SetConfigFailure("No function write handler is available.");
            NotifyPending();
            SyncFeedback?.Invoke(new FunctionSyncFeedback(slot.Number, false, FunctionSyncFeedbackKind.Configuration));
            return;
        }
        if (!_vehicle.TryGetValue(slot.Number, out var before))
        {
            slot.SetConfigFailure("No synchronized vehicle value is available.");
            NotifyPending();
            SyncFeedback?.Invoke(new FunctionSyncFeedback(slot.Number, false, FunctionSyncFeedbackKind.Configuration));
            return;
        }

        var epoch = _epoch;
        var revision = slot.Revision;
        var desired = slot.Configuration;
        if (ConfigurationError(before, desired) is { } errorKey)
        {
            slot.SetConfigFailure(UiLanguage.ResourceText(errorKey));
            NotifyPending();
            return;
        }
        slot.BeginConfigSync(revision);
        _sending = true;
        NotifyPending();
        try
        {
            var result = await SlotSyncRequested(new FunctionSyncRequest(slot.Number, revision, before, desired));
            if (epoch != _epoch) return;
            if (result.Success)
            {
                _vehicle[slot.Number] = result.Confirmed;
                slot.AcceptConfirmed(result.Confirmed, revision);
                Message = result.Message;
                // Latest-value-wins: only announce success when this result still represents
                // the current user edit. A newer queued edit will produce its own result.
                if (slot.Revision == revision)
                    SyncFeedback?.Invoke(new FunctionSyncFeedback(slot.Number, true, FunctionSyncFeedbackKind.Configuration));
            }
            else if (result.ConfirmedKnown)
            {
                _vehicle[slot.Number] = result.Confirmed;
                slot.RejectToConfirmed(result.Confirmed, revision, result.Message);
                Message = result.Message;
                if (slot.Revision == revision)
                    SyncFeedback?.Invoke(new FunctionSyncFeedback(slot.Number, false, FunctionSyncFeedbackKind.Configuration));
            }
            else
            {
                // Never advance or automatically retry from an unconfirmed vehicle state.
                // The operator must refresh parameters before another write is queued.
                slot.SetUnknownConfigFailure(result.Message);
                Message = result.Message;
                // Unknown vehicle state is important even if a newer edit was queued, because
                // automatic writes stop until a refresh establishes a known state again.
                SyncFeedback?.Invoke(new FunctionSyncFeedback(slot.Number, false, FunctionSyncFeedbackKind.Configuration));
            }
        }
        catch (OperationCanceledException) when (epoch != _epoch) { }
        catch (Exception error)
        {
            if (epoch != _epoch) return;
            slot.SetUnknownConfigFailure($"Write failed — {error.Message}");
            Message = $"{slot.SlotLabel}: {error.Message}";
            SyncFeedback?.Invoke(new FunctionSyncFeedback(slot.Number, false, FunctionSyncFeedbackKind.Configuration));
        }
        finally
        {
            if (epoch == _epoch)
            {
                slot.EndConfigSync(revision);
                _sending = false;
                NotifyPending();
                Changed?.Invoke();
                if (!HasPendingChanges) _syncTick.Stop();
            }
        }
    }

    private async Task SendTelemetryAsync()
    {
        if (TelemetrySyncRequested is null)
        {
            _telemetryPending = false;
            _telemetrySyncKey = "VfnSyncFailed";
            _telemetrySyncDetail = "No telemetry-rate write handler is available.";
            OnPropertyChanged(nameof(TelemetrySyncStatus));
            NotifyPending();
            return;
        }

        var epoch = _epoch;
        var revision = _telemetryRevision;
        var before = (int)_vehicleTelemetryRateHz;
        var desired = (int)_telemetryRateHz;
        _telemetryPending = false;
        _telemetryInFlight = true;
        _telemetrySyncKey = "VfnSyncApplying";
        _telemetrySyncDetail = "";
        _sending = true;
        OnPropertyChanged(nameof(TelemetrySyncStatus));
        NotifyPending();
        try
        {
            var result = await TelemetrySyncRequested(new FunctionTelemetrySyncRequest(revision, before, desired));
            if (epoch != _epoch) return;
            _vehicleTelemetryRateHz = result.Confirmed;
            if (_telemetryRevision == revision)
            {
                _telemetryRateHz = result.Confirmed;
                OnPropertyChanged(nameof(TelemetryRateHz));
                _telemetrySyncKey = result.Success ? "VfnSyncSynced" : "VfnSyncFailed";
                _telemetrySyncDetail = result.Message;
            }
            else
            {
                _telemetryPending = true;
                _telemetrySyncKey = "VfnSyncPending";
                _telemetrySyncDetail = UiLanguage.ResourceText("VfnNewerValuePending");
            }
            Message = result.Message;
        }
        catch (OperationCanceledException) when (epoch != _epoch) { }
        catch (Exception error)
        {
            if (epoch != _epoch) return;
            if (_telemetryRevision == revision)
            {
                _telemetryPending = false;
                _telemetryRateHz = _vehicleTelemetryRateHz;
                OnPropertyChanged(nameof(TelemetryRateHz));
                _telemetrySyncKey = "VfnSyncFailed";
                _telemetrySyncDetail = error.Message;
            }
            Message = $"VFN telemetry rate: {error.Message}";
        }
        finally
        {
            if (epoch == _epoch)
            {
                _telemetryInFlight = false;
                _sending = false;
                OnPropertyChanged(nameof(TelemetrySyncStatus));
                NotifyPending();
                Changed?.Invoke();
                if (!HasPendingChanges) _syncTick.Stop();
            }
        }
    }

    private void NotifyPending()
    {
        OnPropertyChanged(nameof(HasPendingChanges));
        OnPropertyChanged(nameof(PendingCount));
        OnPropertyChanged(nameof(PendingCountDisplay));
        OnPropertyChanged(nameof(TelemetryRateChanged));
        OnPropertyChanged(nameof(TelemetryFeedbackPending));
        OnPropertyChanged(nameof(TelemetryFeedbackFailed));
        OnPropertyChanged(nameof(TelemetryFeedbackVerified));
        OnPropertyChanged(nameof(CanApply));
        foreach (var slot in Slots) slot.NotifySyncState();
        OnPropertyChanged(nameof(ConfiguredCount));
        OnPropertyChanged(nameof(RoutingDraftTitle));
    }

    public FunctionConfiguration VehicleConfiguration(int number) => _vehicle.TryGetValue(number, out var config)
        ? config : throw new InvalidOperationException($"F{number}: no synchronized vehicle configuration.");
    public int VehicleTelemetryRateHz => (int)_vehicleTelemetryRateHz;

    public void ReconcileVehicleConfiguration(int number, FunctionConfiguration confirmed)
    {
        if (number is < 1 or > 10) return;
        _vehicle[number] = confirmed;
        Slots[number - 1].ReconcileExternalConfirmed(confirmed);
        NotifyPending();
        Changed?.Invoke();
    }

    // Compatibility helper for diagnostics/tests. Live UI edits are queued automatically.
    public IReadOnlyList<(FunctionConfiguration Before, FunctionConfiguration After)> Pending()
    {
        if (!IsSupported) throw new InvalidOperationException("VFN capability not confirmed by firmware.");
        var changed = new List<(FunctionConfiguration, FunctionConfiguration)>();
        foreach (var slot in Slots)
        {
            var next = slot.Configuration;
            if (!_vehicle.TryGetValue(slot.Number, out var previous))
                throw new InvalidOperationException($"F{slot.Number}: missing firmware readback.");
            if (previous == next) continue;
            if (ConfigurationError(previous, next) is { } errorKey)
                throw new InvalidOperationException(UiLanguage.ResourceText(errorKey));
            changed.Add((previous, next));
        }
        return changed;
    }

    internal string? ConfigurationError(FunctionConfiguration before, FunctionConfiguration next)
    {
        // Keep disabling available for invalid or legacy configurations.
        if (next.Enable == 0 && next == (before with { Enable = 0 })) return null;
        if (next.Type == VektorFunctionProtocol.NavMode)
        {
            if (next.Mode != 0 || !VektorFunctionProtocol.ValidNavThresholds(next.Low, next.High))
                return "VfnNavInvalidThresholds";
            if (_vehicle.Values.Any(other => other.Number != next.Number &&
                    VektorFunctionProtocol.IsNavigationSelector(other.Type)))
                return "VfnNavConflict";
        }
        else if (next.Type == VektorFunctionProtocol.StartSequence)
        {
            if (!SupportsStartSequence) return "FunctionsActionUnsupported";
            if (next.Mode != 0) return "VfnInvalidConfiguration";
        }
        else if (VektorFunctionProtocol.IsSequenceSwitch(next.Type))
        {
            if (SequenceTrackCount == 0 || next.Type > 9 + SequenceTrackCount) return "FunctionsActionUnsupported";
            if (next.Enable == 1 && _vehicle.Values.Any(other => other.Number != next.Number && other.Enable == 1 && other.Type == next.Type))
                return "VfnInvalidConfiguration";
            // v4 intentionally ignores mode and thresholds for switch actions.
            return next.Enable is 0 or 1 ? null : "VfnInvalidConfiguration";
        }
        else if (next.Type is < 0 or > 2) return "FunctionsActionUnsupported";

        return next.Mode is < 0 or > 1 || next.Enable is < 0 or > 1 ||
            next.Low < VektorFunctionProtocol.MinimumPulse || next.High > VektorFunctionProtocol.MaximumPulse ||
            next.Low > next.High || (next.Enable == 1 && next.Type == 0)
            ? "VfnInvalidConfiguration" : null;
    }

    private int _suggestedSequence;
    public string SequenceSuggestion => _suggestedSequence == 0 ? "" : _suggestedSequence == 8 ? UiLanguage.ResourceText("SeqTimedTitle") : _suggestedSequence == 9 ? UiLanguage.ResourceText("SeqSharedStartFunction") : string.Format(UiLanguage.ResourceText("SeqStartTrackFunction"), _suggestedSequence - 9, TrackLabel(_suggestedSequence - 9));
    public bool HasSequenceSuggestion => _suggestedSequence != 0;
    public bool CanUseSequenceSuggestion => CanEdit && HasSequenceSuggestion && Selected.Configuration.Type == 0 && !Selected.Enabled && !Selected.HasPendingWrite;
    public void SuggestSequence(int type)
    {
        _suggestedSequence = type == 0 || Slots.Any(f => f.Configuration.Type == type) ? 0 : type;
        foreach (var slot in Slots) slot.RefreshSequenceLabels();
        OnPropertyChanged(nameof(SequenceSuggestion)); OnPropertyChanged(nameof(HasSequenceSuggestion)); OnPropertyChanged(nameof(CanUseSequenceSuggestion));
    }
    public void UseSuggestedSequence()
    {
        if (!CanUseSequenceSuggestion) return;
        Selected.Action = _suggestedSequence == 8 ? "StartSequence" : _suggestedSequence == 9 ? "SequenceShared" : $"SequenceTrack{_suggestedSequence - 9}";
        _suggestedSequence = 0;
        OnPropertyChanged(nameof(SequenceSuggestion)); OnPropertyChanged(nameof(HasSequenceSuggestion)); OnPropertyChanged(nameof(CanUseSequenceSuggestion));
    }
    public void Revert()
    {
        // Manual page-level revert was retired with click-to-commit. Keep this method as a
        // no-op compatibility surface so old callers cannot roll back a live transaction.
        Message = UiLanguage.ResourceText("VfnLiveWriteReady");
    }

    public Task RequestApplyAsync() => Task.CompletedTask;
    public void RequestAssignInput() { if (IsSupported && !IsBusy) AssignInputRequested?.Invoke(Selected.Number); }
    public void OpenRoutingDraft(int number)
    {
        if (number is < 1 or > 10) return;
        _routingDraftNumber = number;
        Selected = Slots[number - 1];
        OnPropertyChanged(nameof(RoutingDraftTitle));
    }
    public void AssignSource(int number, string? source)
    {
        if (number is >= 1 and <= 10) AssignInputRequested?.Invoke(number);
    }
    public void SetSourceFromRoute(int number, string source, bool staged)
    {
        if (number is < 1 or > 10) return;
        Slots[number - 1].LoadRouteSource(source, staged);
        OnPropertyChanged(nameof(RoutingDraftSource));
    }

    public void BeginRouteSync(int number, string? detail = null)
    {
        if (number is < 1 or > 10) return;
        Slots[number - 1].BeginExternalSync(detail ?? UiLanguage.ResourceText("VfnSyncApplying"));
        NotifyPending();
        Changed?.Invoke();
    }

    public void SetRouteSyncStage(int number, string resourceKey, string? detail = null)
    {
        if (number is < 1 or > 10) return;
        Slots[number - 1].SetExternalSyncStage(resourceKey, detail ?? "");
        Changed?.Invoke();
    }

    public void CompleteRouteSync(int number, bool success, string detail)
    {
        if (number is < 1 or > 10) return;
        Slots[number - 1].CompleteExternalSync(success, detail);
        Message = detail;
        NotifyPending();
        Changed?.Invoke();
        SyncFeedback?.Invoke(new FunctionSyncFeedback(number, success, FunctionSyncFeedbackKind.InputRoute));
    }

    public void SetSlotSyncStage(int number, int revision, string resourceKey, string? detail = null)
    {
        if (number is < 1 or > 10) return;
        Slots[number - 1].SetConfigSyncStage(revision, resourceKey, detail ?? "");
        Changed?.Invoke();
    }

    public void RefreshLive(RoutingViewModel routing)
    {
        if (!IsSupported) return;
        var now = DateTimeOffset.UtcNow;
        foreach (var slot in Slots)
        {
            slot.Expire(now);
            slot.UpdatePulse(routing.TryGetSourcePulse(slot.Source, out var pulse) ? pulse : null);
        }
        OnPropertyChanged(nameof(EffectiveStatus));
    }

    public void ReceiveTelemetry(string name, float value, DateTimeOffset now)
    {
        if (!IsSupported) return;
        if (name is "VFN_VRS" or "VFN_HDG")
        {
            if (!VektorFunctionProtocol.IsIntegral(value, 1)) return;
            if (name == "VFN_VRS")
            {
                _effectiveVrs = value == 1 ? "on" : "off";
                _vrsAt = now;
            }
            else
            {
                _effectiveHeading = value == 1 ? "on" : "off";
                _headingAt = now;
            }
            OnPropertyChanged(nameof(EffectiveStatus));
            return;
        }
        if (VektorFunctionProtocol.TryTelemetry(name, out var slot, out var field))
            Slots[slot - 1].Receive(field, value, now);
    }
}

public sealed record FunctionChoice(string Id, string Label)
{
    public override string ToString() => Label;
}

public sealed class FunctionSlotViewModel : ViewModelBase
{
    private readonly FunctionsViewModel _owner;
    private bool _enabled;
    private string _action = "None";
    private string _customName;
    private string _mode = "Level";
    private decimal _low = 1700;
    private decimal _high = 2000;
    private string _source = "";
    private ushort? _pulse;
    private FunctionConfiguration _loaded;
    private bool _enableEdited, _actionEdited, _modeEdited, _lowEdited, _highEdited;
    private bool _routeStaged;
    private int? _statusFlags;
    private int? _errors;
    private DateTimeOffset _statusAt;
    private DateTimeOffset _pulseAt;
    private DateTimeOffset _errorAt;
    private bool _configPending;
    private bool _configInFlight;
    private int _revision;
    private int _inFlightRevision;
    private DateTimeOffset _configDueAt;
    private string _configSyncKey = "VfnSyncUnavailable";
    private string _configSyncDetail = "";
    private bool _externalInFlight;
    private string _externalSyncKey = "VfnSyncApplying";
    private string _externalSyncDetail = "";
    private string _lastFailure = "";
    private bool _requiresRefresh;

    internal FunctionSlotViewModel(FunctionsViewModel owner, int number, ApplicationSettingsStore.StoredFunctionSlot? stored)
    {
        _owner = owner;
        Number = number;
        _customName = stored?.CustomName ?? "";
        _loaded = new FunctionConfiguration(number, 0, 0, 0, 1700, 2000);
    }

    public int Number { get; }
    public string SlotLabel => $"F{Number}";
    public string Endpoint => VektorFunctionProtocol.Endpoint(Number);
    public string Source => _source;
    public string DisplayName => !string.IsNullOrWhiteSpace(CustomName) ? CustomName.Trim() :
        IsSequenceSwitch ? SequenceActionLabel : UiLanguage.ResourceText(Action switch
        {
            "RollStabilization" => "FunctionsActionRoll",
            "HeadingHold" => "FunctionsActionHeading",
            "StartSequence" => "FunctionsActionSequence",
            "NavMode" => "VfnNavMode",
            "RetiredNavMode" => "VfnNavRetired",
            "Unsupported" => "FunctionsActionUnsupported",
            _ => "FunctionsActionNone"
        });
    public string GraphLabel => $"{SlotLabel} · {DisplayName}";
    public string LocalDraftState => SyncState;
    public string SyncState => !_owner.IsSupported ? UiLanguage.ResourceText("VfnSyncUnavailable") :
        _externalInFlight ? UiLanguage.ResourceText(_externalSyncKey) :
        _configInFlight ? UiLanguage.ResourceText(_configSyncKey) :
        _configPending ? UiLanguage.ResourceText("VfnSyncPending") :
        !string.IsNullOrWhiteSpace(_lastFailure) ? UiLanguage.ResourceText("VfnSyncFailed") :
        _routeStaged ? UiLanguage.ResourceText("VfnRoutePending") :
        UiLanguage.ResourceText("VfnSyncSynced");
    public string SyncDetail => _externalInFlight ? _externalSyncDetail :
        _configInFlight ? _configSyncDetail :
        _configPending ? UiLanguage.ResourceText("VfnPendingDetail") :
        !string.IsNullOrWhiteSpace(_lastFailure) ? _lastFailure :
        _routeStaged ? UiLanguage.ResourceText("VfnRoutePendingDetail") :
        UiLanguage.ResourceText("VfnVehicleConfirmed");
    public bool HasPendingWrite => _configPending || _configInFlight || _externalInFlight;
    public bool HasStagedRoute => _routeStaged;
    public bool FeedbackPending => HasPendingWrite || _routeStaged;
    public bool FeedbackFailed => _owner.IsSupported && !HasPendingWrite && !string.IsNullOrWhiteSpace(_lastFailure);
    public bool FeedbackVerified => _owner.IsSupported && !HasPendingWrite && !_routeStaged && string.IsNullOrWhiteSpace(_lastFailure);
    internal bool ConfigPending => _configPending;
    internal bool ConfigInFlight => _configInFlight;
    internal bool RouteSyncInFlight => _externalInFlight;
    internal int Revision => _revision;
    internal DateTimeOffset ConfigDueAt => _configDueAt;

    public bool Enabled { get => _enabled; set { if (SetField(ref _enabled, value)) { _enableEdited = true; ConfigurationChanged(false); } } }
    public string Action
    {
        get => _action;
        set
        {
            if (_action == value) return;
            var clearingRetired = IsRetiredNavMode && value == "None";
            _action = value;
            _actionEdited = true;
            if (clearingRetired)
            {
                _enabled = false;
                _mode = "Level";
                _low = 1700;
                _high = 2000;
                _enableEdited = _modeEdited = _lowEdited = _highEdited = true;
            }
            if (IsNavMode)
            {
                _enabled = false;
                _mode = "Level";
                _low = 1300;
                _high = 1700;
                _enableEdited = _modeEdited = _lowEdited = _highEdited = true;
            }
            if (Action == "StartSequence" || IsSequenceSwitch)
            {
                _mode = "Level";
                _modeEdited = true;
            }
            ConfigurationChanged(false);
        }
    }
    public string CustomName { get => _customName; set { if (SetField(ref _customName, value ?? "")) DisplayNameChanged(); } }
    public string Mode { get => _mode; set { if (SetField(ref _mode, value)) { _modeEdited = true; ConfigurationChanged(false); } } }
    public decimal Low { get => _low; set { if (SetField(ref _low, Math.Clamp(value, 800, _high))) { _lowEdited = true; ConfigurationChanged(true); } } }
    public decimal High { get => _high; set { if (SetField(ref _high, Math.Clamp(value, _low, 2200))) { _highEdited = true; ConfigurationChanged(true); } } }
    private IReadOnlyList<FunctionChoice>? _actionChoices;
    private string _choicesLanguage = UiLanguage.Current;
    private bool _refreshingChoices;
    private bool _choicesIncludeRetired;
    public IReadOnlyList<FunctionChoice> ActionChoices
    {
        get
        {
            if (_actionChoices is not null && _choicesIncludeRetired == IsRetiredNavMode &&
                _choicesIncludeSequence == _owner.SupportsStartSequence && _choicesTrackCount == _owner.SequenceTrackCount) return _actionChoices;
            _choicesIncludeRetired = IsRetiredNavMode;
            _choicesIncludeSequence = _owner.SupportsStartSequence;
            _choicesTrackCount = _owner.SequenceTrackCount;
            return _actionChoices = CreateActionChoices();
        }
    }
    private bool _choicesIncludeSequence;
    private int _choicesTrackCount;
    private IReadOnlyList<FunctionChoice> CreateActionChoices() =>
    [
        new("None", UiLanguage.ResourceText("FunctionsActionNone")),
        new("RollStabilization", UiLanguage.ResourceText("FunctionsActionRoll")),
        new("HeadingHold", UiLanguage.ResourceText("FunctionsActionHeading")),
        .. (_owner.SupportsStartSequence ? new[] { new FunctionChoice("StartSequence", UiLanguage.ResourceText("FunctionsActionSequence")) } : []),
        .. (_owner.SequenceTrackCount > 0 ? new[] { new FunctionChoice("SequenceShared", UiLanguage.ResourceText("SeqSharedStartFunction")) } : []),
        .. Enumerable.Range(1, Math.Max(_owner.SequenceTrackCount, SequenceTrack)).Select(n => new FunctionChoice($"SequenceTrack{n}", string.Format(UiLanguage.ResourceText("SeqStartTrackFunction"), n, _owner.TrackLabel(n)))),
        .. NavModeChoices
    ];
    private IEnumerable<FunctionChoice> NavModeChoices
    {
        get
        {
            yield return new("NavMode", UiLanguage.ResourceText("VfnNavMode"));
            if (IsRetiredNavMode)
                yield return new("RetiredNavMode", UiLanguage.ResourceText("VfnNavRetired"));
        }
    }

    public FunctionChoice SelectedActionChoice
    {
        get => ActionChoices.FirstOrDefault(c => c.Id == Action) ??
            new FunctionChoice("Unsupported", UiLanguage.ResourceText("FunctionsActionUnsupported"));
        set { if (!_refreshingChoices && value is not null) Action = value.Id; }
    }
    private IReadOnlyList<FunctionChoice>? _levelChoices;
    private IReadOnlyList<FunctionChoice>? _triggerChoices;
    private IReadOnlyList<FunctionChoice>? _sequenceChoices;
    public IReadOnlyList<FunctionChoice> TriggerChoices => IsSequenceSwitch ? [new("Level", UiLanguage.ResourceText("SeqRcSwitch"))] : IsStartSequence
        ? _sequenceChoices ??= [new("Level", UiLanguage.ResourceText("FunctionsSequenceEntry"))]
        : IsNavMode && Mode == "Level"
        ? _levelChoices ??= [new("Level", UiLanguage.ResourceText("FunctionsLevel"))]
        : _triggerChoices ??= [new("Level", UiLanguage.ResourceText("FunctionsLevel")), new("Toggle", UiLanguage.ResourceText("FunctionsToggle"))];
    public FunctionChoice SelectedTriggerChoice
    {
        get => TriggerChoices.FirstOrDefault(c => c.Id == Mode) ?? TriggerChoices[0];
        set { if (!_refreshingChoices && value is not null) Mode = value.Id; }
    }
    public bool IsNavMode => Action == "NavMode";
    public bool IsStartSequence => Action == "StartSequence";
    public int SequenceTrack => Action.StartsWith("SequenceTrack", StringComparison.Ordinal) && int.TryParse(Action.AsSpan(13), out var track) && track is >= 1 and <= 16 ? track : 0;
    public bool IsSequenceSwitch => Action == "SequenceShared" || SequenceTrack > 0;
    public bool IsAnySequence => IsStartSequence || IsSequenceSwitch;
    public bool HasEditableRange => !IsSequenceSwitch;
    public string SequenceActionLabel => SequenceTrack == 0 ? UiLanguage.ResourceText("SeqSharedStartFunction") : string.Format(UiLanguage.ResourceText("SeqStartTrackFunction"), SequenceTrack, _owner.TrackLabel(SequenceTrack));
    public string SequenceSwitchState => !Fresh || (_statusFlags & 4) == 0 ? UiLanguage.ResourceText("VfnMissingInput") : (_statusFlags & 16) != 0 ? UiLanguage.ResourceText("SeqOn") : UiLanguage.ResourceText("SeqOff");

    public bool IsRetiredNavMode => Action == "RetiredNavMode";
    public string RangeTitle => UiLanguage.ResourceText(IsSequenceSwitch ? "SeqRcSwitch" : IsNavMode ? "VfnNavThresholds" : "FunctionsRange");
    public string LowLabel => UiLanguage.ResourceText(IsNavMode ? "VfnNavLow" : "FunctionsFrom");
    public string HighLabel => UiLanguage.ResourceText(IsNavMode ? "VfnNavHigh" : "FunctionsTo");
    public string NavRegions => VektorFunctionProtocol.ValidNavThresholds((int)Low, (int)High)
        ? string.Format(UiLanguage.ResourceText("VfnNavRegions"), Low - VektorFunctionProtocol.NavGuard - 1,
            Low + VektorFunctionProtocol.NavGuard, High - VektorFunctionProtocol.NavGuard - 1, High + VektorFunctionProtocol.NavGuard)
        : UiLanguage.ResourceText("VfnNavInvalidThresholds");

    public string SourceDisplay => string.IsNullOrEmpty(_source) ? UiLanguage.ResourceText("FunctionsNoSource") : _source;
    private ushort? _previewPulse;
    public ushort? LivePulse => !_owner.IsSupported ? null :
        _previewPulse ?? (DateTimeOffset.UtcNow - _pulseAt < TimeSpan.FromSeconds(4) &&
        (!Fresh || (_statusFlags & 4) != 0) ? _pulse : null);
    public bool HasPulse => LivePulse.HasValue;
    public string PulseText => LivePulse.HasValue ? $"{LivePulse.Value} µs" : "—";
    public string InputPreview
    {
        get
        {
            if (!IsNavMode || LivePulse is not ushort pulse) return "";
            if (!VektorFunctionProtocol.ValidNavThresholds((int)Low, (int)High))
                return UiLanguage.ResourceText("VfnNavInvalidThresholds");
            var key = pulse < Low - VektorFunctionProtocol.NavGuard ? "NavFree" :
                pulse >= High + VektorFunctionProtocol.NavGuard ? "NavFullDp" :
                pulse >= Low + VektorFunctionProtocol.NavGuard && pulse < High - VektorFunctionProtocol.NavGuard
                    ? "VfnHeadingHold" : "VfnNavGuardPreview";
            return string.Format(UiLanguage.ResourceText("VfnNavInputPreview"), UiLanguage.ResourceText(key));
        }
    }
    public bool IsPulseWithinRange => Fresh && (_statusFlags & 8) != 0;
    public bool RangeMatched => Fresh && (_statusFlags & 8) != 0;
    private bool Fresh => _owner.IsSupported && _statusFlags.HasValue &&
        DateTimeOffset.UtcNow - _statusAt < TimeSpan.FromSeconds(4);
    public string RangePreview => !Fresh ? UiLanguage.ResourceText("VfnNoLive") :
        ErrorFresh && _errors is > 0 ? string.Format(UiLanguage.ResourceText("VfnError"), _errors.Value, ErrorDetails) :
        UiLanguage.ResourceText(IsNavMode
            ? (_statusFlags & 4) == 0 ? "VfnMissingInput" : (_statusFlags & 16) != 0 ? "VfnNavRequested" : "VfnNavFree"
            : (_statusFlags & 16) != 0 ? "VfnRequested" :
        (_statusFlags & 8) != 0 ? "VfnMatchedNoRequest" :
        (_statusFlags & 4) != 0 ? "VfnOutside" : "VfnMissingInput");
    private bool ErrorFresh => Fresh && DateTimeOffset.UtcNow - _errorAt < TimeSpan.FromSeconds(4);
    public string ErrorDetails
    {
        get
        {
            if (!ErrorFresh || !_errors.HasValue) return "—";
            var errors = _errors.Value;
            if (errors == 0) return UiLanguage.ResourceText("VfnErrorNone");
            var parts = new List<string>();
            if ((errors & 1) != 0) parts.Add(UiLanguage.ResourceText("VfnErrorConfig"));
            if ((errors & 2) != 0) parts.Add(UiLanguage.ResourceText("VfnErrorUnrouted"));
            if ((errors & 4) != 0) parts.Add(UiLanguage.ResourceText("VfnErrorRouting"));
            if ((errors & 8) != 0) parts.Add(UiLanguage.ResourceText("VfnErrorInput"));
            if ((errors & 16) != 0) parts.Add(UiLanguage.ResourceText("VfnErrorTiming"));
            return string.Join(", ", parts);
        }
    }
    public string FirmwareFlags => !Fresh ? "—" :
        string.Format(UiLanguage.ResourceText("VfnFirmwareFlags"),
            UiLanguage.ResourceText((_statusFlags & 2) != 0 ? "VfnYes" : "VfnNo"),
            UiLanguage.ResourceText((_statusFlags & 4) != 0 ? "VfnYes" : "VfnNo"),
            UiLanguage.ResourceText((_statusFlags & 32) != 0 ? "VfnYes" : "VfnNo"));
    public string RangeLabel => $"{Low:F0}–{High:F0} µs";
    public double RangeLeftPercent => (double)(Low - 800) / 14;
    public double RangeWidthPercent => (double)(High - Low) / 14;
    public bool IsConfigured => Enabled && (IsSequenceSwitch || Action is "RollStabilization" or "HeadingHold" or "NavMode" or "StartSequence");
    public FunctionConfiguration Configuration => new(Number,
        _enableEdited ? (Enabled ? 1 : 0) : _loaded.Enable,
        _actionEdited ? ActionCode : _loaded.Type,
        _modeEdited ? (Mode == "Toggle" ? 1 : 0) : _loaded.Mode,
        _lowEdited ? (int)Low : _loaded.Low,
        _highEdited ? (int)High : _loaded.High);

    private int ActionCode => Action switch
    {
        "None" => 0, "RollStabilization" => 1, "HeadingHold" => 2,
        "NavMode" => VektorFunctionProtocol.NavMode, "StartSequence" => VektorFunctionProtocol.StartSequence,
        "SequenceShared" => 9, _ when SequenceTrack > 0 => 9 + SequenceTrack, _ => _loaded.Type
    };

    private static string ActionName(int type) => type switch
    {
        0 => "None", 1 => "RollStabilization", 2 => "HeadingHold",
        VektorFunctionProtocol.NavMode => "NavMode", VektorFunctionProtocol.StartSequence => "StartSequence",
        5 or 6 => "RetiredNavMode", 9 => "SequenceShared", >= 10 and <= 25 => $"SequenceTrack{type - 9}", _ => "Unsupported"
    };

    internal void Load(FunctionConfiguration config)
    {
        _loaded = config;
        _enableEdited = _actionEdited = _modeEdited = _lowEdited = _highEdited = false;
        _enabled = config.Enable == 1;
        _action = ActionName(config.Type);
        _mode = config.Mode == 1 ? "Toggle" : "Level";
        _low = Math.Clamp(config.Low, 800, 2200);
        _high = Math.Clamp(config.High, _low, 2200);
        _configPending = _configInFlight = _externalInFlight = false;
        _configSyncKey = "VfnSyncSynced";
        _configSyncDetail = "";
        _lastFailure = "";
        _requiresRefresh = false;
        RefreshLocalized();
        Notify();
    }

    internal void ReconcileExternalConfirmed(FunctionConfiguration config)
    {
        _loaded = config;
        _requiresRefresh = false;
        if (!_configPending && !_configInFlight)
        {
            _enabled = config.Enable == 1;
            _action = ActionName(config.Type);
            _mode = config.Mode == 1 ? "Toggle" : "Level";
            _low = Math.Clamp(config.Low, 800, 2200);
            _high = Math.Clamp(config.High, _low, 2200);
            _enableEdited = _actionEdited = _modeEdited = _lowEdited = _highEdited = false;
        }
        else
        {
            RebaseEditFlags();
        }
        Notify();
    }

    internal void AcceptConfirmed(FunctionConfiguration config, int revision)
    {
        _loaded = config;
        _requiresRefresh = false;
        if (_revision == revision)
        {
            _enabled = config.Enable == 1;
            _action = ActionName(config.Type);
            _mode = config.Mode == 1 ? "Toggle" : "Level";
            _low = Math.Clamp(config.Low, 800, 2200);
            _high = Math.Clamp(config.High, _low, 2200);
            _enableEdited = _actionEdited = _modeEdited = _lowEdited = _highEdited = false;
            _configPending = false;
            _configSyncKey = "VfnSyncSynced";
            _configSyncDetail = "";
            _lastFailure = "";
        }
        else
        {
            RebaseEditFlags();
            _configSyncKey = "VfnSyncPending";
            _configSyncDetail = UiLanguage.ResourceText("VfnNewerValuePending");
        }
        Notify();
    }

    internal void RejectToConfirmed(FunctionConfiguration config, int revision, string message)
    {
        _loaded = config;
        _requiresRefresh = false;
        if (_revision == revision)
        {
            _enabled = config.Enable == 1;
            _action = ActionName(config.Type);
            _mode = config.Mode == 1 ? "Toggle" : "Level";
            _low = Math.Clamp(config.Low, 800, 2200);
            _high = Math.Clamp(config.High, _low, 2200);
            _enableEdited = _actionEdited = _modeEdited = _lowEdited = _highEdited = false;
            _configPending = false;
            _lastFailure = message;
        }
        else
        {
            RebaseEditFlags();
            _configSyncKey = "VfnSyncPending";
            _configSyncDetail = UiLanguage.ResourceText("VfnNewerValuePending");
        }
        Notify();
    }

    private void RebaseEditFlags()
    {
        _enableEdited = (Enabled ? 1 : 0) != _loaded.Enable;
        _actionEdited = ActionCode != _loaded.Type;
        _modeEdited = (Mode == "Toggle" ? 1 : 0) != _loaded.Mode;
        _lowEdited = (int)Low != _loaded.Low;
        _highEdited = (int)High != _loaded.High;
    }

    internal void ScheduleConfigSync(TimeSpan delay)
    {
        if (_requiresRefresh)
        {
            _configPending = false;
            _lastFailure = UiLanguage.ResourceText("VfnRefreshRequired");
            _configSyncKey = "VfnSyncFailed";
            _configSyncDetail = _lastFailure;
            NotifySyncState();
            return;
        }
        _revision++;
        _configPending = true;
        _configDueAt = DateTimeOffset.UtcNow + delay;
        _configSyncKey = "VfnSyncPending";
        _configSyncDetail = delay > TimeSpan.Zero ? UiLanguage.ResourceText("VfnDebounceDetail") : "";
        _lastFailure = "";
        NotifySyncState();
    }

    internal void BeginConfigSync(int revision)
    {
        if (_revision != revision && !_configPending) return;
        _configPending = false;
        _configInFlight = true;
        _inFlightRevision = revision;
        _configSyncKey = "VfnSyncChecking";
        _configSyncDetail = "";
        NotifySyncState();
    }

    internal void EndConfigSync(int revision)
    {
        if (_inFlightRevision == revision) _configInFlight = false;
        NotifySyncState();
    }

    internal void SetConfigSyncStage(int revision, string resourceKey, string detail)
    {
        if (!_configInFlight || _inFlightRevision != revision) return;
        _configSyncKey = resourceKey;
        _configSyncDetail = detail;
        NotifySyncState();
    }

    internal void SetConfigFailure(string detail, int? revision = null)
    {
        if (revision.HasValue && _revision != revision.Value)
        {
            // A newer edit was made while the failed request was in flight. Preserve it
            // and let the queue send only that latest requested value.
            _configPending = true;
            _configSyncKey = "VfnSyncPending";
            _configSyncDetail = UiLanguage.ResourceText("VfnNewerValuePending");
            NotifySyncState();
            return;
        }
        if (revision.HasValue && _configInFlight && _inFlightRevision != revision.Value) return;
        _configPending = false;
        _lastFailure = detail;
        _configSyncKey = "VfnSyncFailed";
        _configSyncDetail = detail;
        NotifySyncState();
    }


    internal void SetUnknownConfigFailure(string detail)
    {
        _configPending = false;
        _configInFlight = false;
        _requiresRefresh = true;
        _lastFailure = detail;
        _configSyncKey = "VfnSyncFailed";
        _configSyncDetail = detail;
        NotifySyncState();
    }

    internal void BeginExternalSync(string detail)
    {
        _externalInFlight = true;
        _externalSyncKey = "VfnSyncPending";
        _externalSyncDetail = detail;
        _lastFailure = "";
        NotifySyncState();
    }

    internal void SetExternalSyncStage(string resourceKey, string detail)
    {
        if (!_externalInFlight) return;
        _externalSyncKey = resourceKey;
        _externalSyncDetail = detail;
        NotifySyncState();
    }

    internal void CompleteExternalSync(bool success, string detail)
    {
        _externalInFlight = false;
        if (success)
        {
            _lastFailure = "";
            _externalSyncKey = "VfnSyncSynced";
            _externalSyncDetail = detail;
        }
        else
        {
            _lastFailure = detail;
            _externalSyncKey = "VfnSyncFailed";
            _externalSyncDetail = detail;
        }
        NotifySyncState();
    }

    internal void LoadRouteSource(string source, bool staged)
    {
        var normalized = source == "--" ? "" : source;
        if (_source == normalized && _routeStaged == staged) return;
        _source = normalized;
        _previewPulse = null;
        _routeStaged = staged;
        OnPropertyChanged(nameof(Source));
        OnPropertyChanged(nameof(SourceDisplay));
        NotifyTelemetry();
        NotifySyncState();
    }

    internal void ClearVehicle()
    {
        _loaded = new FunctionConfiguration(Number, 0, 0, 0, 1700, 2000);
        _enableEdited = _actionEdited = _modeEdited = _lowEdited = _highEdited = false;
        _enabled = false;
        _action = "None";
        _mode = "Level";
        _low = 1700;
        _high = 2000;
        _source = "";
        _routeStaged = false;
        _pulse = null;
        _previewPulse = null;
        _statusFlags = null;
        _errors = null;
        _statusAt = _pulseAt = _errorAt = default;
        _configPending = _configInFlight = _externalInFlight = false;
        _configSyncKey = "VfnSyncUnavailable";
        _configSyncDetail = "";
        _lastFailure = "";
        _requiresRefresh = false;
        Notify();
        OnPropertyChanged(nameof(SourceDisplay));
    }

    internal void MarkUnavailable()
    {
        _configPending = _configInFlight = _externalInFlight = false;
        _requiresRefresh = false;
        _configSyncKey = "VfnSyncUnavailable";
        _configSyncDetail = "";
        NotifySyncState();
    }

    internal void Receive(string field, float value, DateTimeOffset now)
    {
        if (field == "IN")
        {
            _pulse = VektorFunctionProtocol.IsIntegral(value, 2200) && value >= 800
                ? (ushort)value : null;
            _pulseAt = now;
        }
        else if (field == "ST" && VektorFunctionProtocol.IsIntegral(value, 63))
        {
            _statusFlags = (int)value;
            _statusAt = now;
        }
        else if (field == "ERR" && VektorFunctionProtocol.IsIntegral(value, 31))
        {
            _errors = (int)value;
            _errorAt = now;
        }
        else return;
        NotifyTelemetry();
    }

    internal void Expire(DateTimeOffset now)
    {
        if (_statusAt == default || now - _statusAt < TimeSpan.FromSeconds(4)) return;
        _statusAt = default;
        _statusFlags = null;
        _errors = null;
        _pulse = null;
        _pulseAt = _errorAt = default;
        NotifyTelemetry();
    }

    internal void UpdatePulse(ushort? pulse)
    {
        _previewPulse = pulse is >= 800 and <= 2200 ? pulse : null;
        NotifyTelemetry();
    }
    internal void NotifyPendingState() => NotifySyncState();
    internal void NotifySyncState()
    {
        OnPropertyChanged(nameof(LocalDraftState));
        OnPropertyChanged(nameof(SyncState));
        OnPropertyChanged(nameof(SyncDetail));
        OnPropertyChanged(nameof(HasPendingWrite));
        OnPropertyChanged(nameof(HasStagedRoute));
        OnPropertyChanged(nameof(FeedbackPending));
        OnPropertyChanged(nameof(FeedbackFailed));
        OnPropertyChanged(nameof(FeedbackVerified));
    }

    private void ConfigurationChanged(bool debounce)
    {
        Notify();
        _owner.OnSlotConfigurationChanged(this, debounce);
    }

    private void DisplayNameChanged()
    {
        Notify();
        _owner.OnSlotDisplayNameChanged(this);
    }

    private void Notify()
    {
        OnPropertyChanged(nameof(Enabled));
        OnPropertyChanged(nameof(Action));
        OnPropertyChanged(nameof(Mode));
        OnPropertyChanged(nameof(Low));
        OnPropertyChanged(nameof(High));
        OnPropertyChanged(nameof(DisplayName));
        OnPropertyChanged(nameof(GraphLabel));
        NotifySyncState();
        OnPropertyChanged(nameof(RangeLabel));
        OnPropertyChanged(nameof(IsNavMode));
        OnPropertyChanged(nameof(IsStartSequence));
        OnPropertyChanged(nameof(IsSequenceSwitch));
        OnPropertyChanged(nameof(IsAnySequence));
        OnPropertyChanged(nameof(HasEditableRange));
        OnPropertyChanged(nameof(SequenceTrack));
        OnPropertyChanged(nameof(SequenceActionLabel));
        OnPropertyChanged(nameof(SequenceSwitchState));
        OnPropertyChanged(nameof(IsRetiredNavMode));
        OnPropertyChanged(nameof(ActionChoices));
        NotifyRangeLabels();
        OnPropertyChanged(nameof(IsConfigured));
        OnPropertyChanged(nameof(SelectedActionChoice));
        OnPropertyChanged(nameof(TriggerChoices));
        OnPropertyChanged(nameof(SelectedTriggerChoice));
        NotifyTelemetry();
    }

    private void NotifyTelemetry()
    {
        OnPropertyChanged(nameof(HasPulse));
        OnPropertyChanged(nameof(LivePulse));
        OnPropertyChanged(nameof(PulseText));
        OnPropertyChanged(nameof(InputPreview));
        OnPropertyChanged(nameof(IsPulseWithinRange));
        OnPropertyChanged(nameof(RangeMatched));
        OnPropertyChanged(nameof(RangePreview));
        OnPropertyChanged(nameof(SequenceSwitchState));
        OnPropertyChanged(nameof(ErrorDetails));
        OnPropertyChanged(nameof(FirmwareFlags));
    }

    private void NotifyRangeLabels()
    {
        OnPropertyChanged(nameof(RangeTitle));
        OnPropertyChanged(nameof(LowLabel));
        OnPropertyChanged(nameof(HighLabel));
        OnPropertyChanged(nameof(NavRegions));
    }

    internal void RefreshSequenceLabels()
    {
        _actionChoices = null;
        RefreshLocalized();
    }
    internal void RefreshLocalized()
    {
        // Keep item identities stable during readback and editor refreshes. Replacing
        // ItemsSource during a two-way selection update can send the default back as an edit.
        if (_choicesLanguage != UiLanguage.Current)
        {
            _choicesLanguage = UiLanguage.Current;
            _actionChoices = _levelChoices = _triggerChoices = null;
            _sequenceChoices = null;
        }
        NotifyRangeLabels();
        _refreshingChoices = true;
        try
        {
            OnPropertyChanged(nameof(ActionChoices));
            OnPropertyChanged(nameof(SelectedActionChoice));
            OnPropertyChanged(nameof(TriggerChoices));
            OnPropertyChanged(nameof(SelectedTriggerChoice));
        }
        finally { _refreshingChoices = false; }
        OnPropertyChanged(nameof(DisplayName));
        OnPropertyChanged(nameof(GraphLabel));
        OnPropertyChanged(nameof(SourceDisplay));
        NotifySyncState();
        NotifyTelemetry();
    }

    internal ApplicationSettingsStore.StoredFunctionSlot ToStored() => new()
    {
        Number = Number, Enabled = Enabled, Action = Action, CustomName = CustomName,
        Mode = Mode, Low = (int)Low, High = (int)High, Source = Source
    };
}
