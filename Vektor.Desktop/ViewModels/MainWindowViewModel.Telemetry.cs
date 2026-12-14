using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

/// <summary>UI telemetry coalescing and live-output presentation. Vehicle transport remains in the main model.</summary>
public sealed partial class MainWindowViewModel
{
    private int _visibleNavigationCards;
    private bool _navigationModeReadPending;
    private DateTimeOffset _nextNavigationModeRead;

    internal void SetNavigationCardVisible(bool visible)
    {
        _visibleNavigationCards += visible ? 1 : -1;
        if (visible) _nextNavigationModeRead = default;
    }

    private async Task PollNavigationModeAsync(DateTimeOffset now)
    {
        if (_visibleNavigationCards == 0 || _navigationModeReadPending || now < _nextNavigationModeRead ||
            !Navigation.IsSupported || !Navigation.HasModeParameter || !CanUseCurrentVehicleSession() ||
            _vehicleSessionSyncing || _parameterDownloadActive || Parameters.IsWriting || Parameters.IsBulkImporting ||
            Routing.IsBusy || Functions.HasPendingChanges || Sequencer.IsBusy || Hardware.Telemetry.IsBusy) return;

        _nextNavigationModeRead = now.AddSeconds(1);
        _navigationModeReadPending = true;
        try
        {
            // The parameter service forwards readbacks through the session-checked update handler.
            await _parameterService.ReadAsync(NavigationViewModel.ModeParameter, TimeSpan.FromMilliseconds(700), retries: 0);
        }
        catch (Exception error) when (error is TimeoutException or IOException or OperationCanceledException or InvalidOperationException)
        {
            // The last reading expires in the navigation model if the vehicle stops responding.
        }
        finally
        {
            _navigationModeReadPending = false;
        }
    }

    private void QueueNavigationSample<T>(ref (T Reading, DateTimeOffset ReceivedAt)? pending, T sample)
    {
        var generation = Volatile.Read(ref _vehicleSessionGeneration);
        lock (_telemetryGate)
            if (_acceptTelemetry && generation == Volatile.Read(ref _vehicleSessionGeneration))
                pending = (sample, DateTimeOffset.UtcNow);
    }

    private void RefreshPhysicalPwmPresentation()
    {
        var effectiveCount = _reportedPhysicalPwmCount ?? _detectedPhysicalPwmCount;
        Hardware.SetPhysicalPwmCount(effectiveCount);
        Routing.SetPhysicalPwmCount(effectiveCount);
        foreach (var output in PwmParameters.Outputs)
            output.SetPhysicalPortCount(effectiveCount);
    }

    private void RegisterPhysicalPwmCountFromStatus(string? statusText)
    {
        if (_reportedPhysicalPwmCount.HasValue) return;
        var detected = PhysicalPwmPorts.FromStatusText(statusText);
        if (!detected.HasValue) return;
        if (_detectedPhysicalPwmCount == detected.Value) return;
        _detectedPhysicalPwmCount = detected.Value;
        RefreshPhysicalPwmPresentation();
    }

    private void FlushTelemetryToUi()
    {
        if (!_acceptTelemetry) return;

        ReceivedRawImu? rawImu;
        ReceivedAttitude? attitude;
        ReceivedRcChannels? rc;
        ReceivedNamedValueString? rcProtocol;
        (ReceivedNamedValueFloat Reading, DateTimeOffset ReceivedAt)[] navigation;
        Dictionary<string, ReceivedNamedValueFloat> functionFloats;
        Dictionary<string, ReceivedNamedValueFloat> vspMapperFloats;
        List<(ReceivedNamedValueFloat Reading, DateTimeOffset ReceivedAt)> energyFloats;
        List<(ReceivedNamedValueFloat Reading, DateTimeOffset ReceivedAt)> rpmFloats;
        ReceivedServoOutputs? servo;
        ReceivedGpsRaw? gps;
        (ReceivedGlobalPosition Reading, DateTimeOffset ReceivedAt)? globalPosition;
        ReceivedSystemStatus? system;
        (ReceivedEkfStatusReport Reading, DateTimeOffset ReceivedAt)? ekf;
        (ReceivedEstimatorStatus Reading, DateTimeOffset ReceivedAt)? estimator;
        List<ReceivedStatusText>? statusTexts = null;

        lock (_telemetryGate)
        {
            // An idle flush must not allocate dictionaries or republish unchanged
            // function samples. Freshness is still checked by the status timer.
            if (_pendingRawImu is null && _pendingAttitude is null && _pendingRcChannels is null &&
                _pendingRcProtocol is null && _pendingNavigation.Count == 0 && _pendingFunctionFloats.Count == 0 &&
                _pendingVspMapperFloats.Count == 0 &&
                _pendingEnergyFloats.Count == 0 && _pendingRpmFloats.Count == 0 &&
                _pendingServoOutputs is null && _pendingGpsRaw is null && _pendingGlobalPosition is null &&
                _pendingSystemStatus is null && _pendingEkfStatus is null && _pendingEstimatorStatus is null &&
                _pendingStatusTexts.Count == 0 && _signals.Version == _lastSignalTelemetryVersion) return;
            rawImu = _pendingRawImu; _pendingRawImu = null;
            attitude = _pendingAttitude; _pendingAttitude = null;
            rc = _pendingRcChannels; _pendingRcChannels = null;
            rcProtocol = _pendingRcProtocol; _pendingRcProtocol = null;
            navigation = _pendingNavigation.ToArray();
            _pendingNavigation.Clear();
            functionFloats = new Dictionary<string, ReceivedNamedValueFloat>(_pendingFunctionFloats, StringComparer.Ordinal);
            _pendingFunctionFloats.Clear();
            vspMapperFloats = new Dictionary<string, ReceivedNamedValueFloat>(_pendingVspMapperFloats, StringComparer.Ordinal);
            _pendingVspMapperFloats.Clear();
            rpmFloats = _pendingRpmFloats.ToList();
            energyFloats = _pendingEnergyFloats.Values.ToList();
            _pendingEnergyFloats.Clear();
            _pendingRpmFloats.Clear();
            servo = _pendingServoOutputs; _pendingServoOutputs = null;
            gps = _pendingGpsRaw; _pendingGpsRaw = null;
            globalPosition = _pendingGlobalPosition; _pendingGlobalPosition = null;
            system = _pendingSystemStatus; _pendingSystemStatus = null;
            ekf = _pendingEkfStatus; _pendingEkfStatus = null;
            estimator = _pendingEstimatorStatus; _pendingEstimatorStatus = null;
            if (_pendingStatusTexts.Count > 0)
            {
                statusTexts = new List<ReceivedStatusText>(_pendingStatusTexts.Count);
                while (_pendingStatusTexts.TryDequeue(out var text)) statusTexts.Add(text);
            }
        }

        if (!_acceptTelemetry) return;
        if (rawImu is { } raw) Hardware.Receive(raw);
        if (attitude is { } att) Hardware.Receive(att);
        if (rc is { } channels) Hardware.Receive(channels);
        if (rcProtocol is { } protocol) Hardware.Receive(protocol);
        foreach (var (reading, receivedAt) in energyFloats) Hardware.Energy.Receive(reading, receivedAt);
        Hardware.Energy.RefreshFreshness(DateTimeOffset.UtcNow);
        foreach (var (reading, receivedAt) in rpmFloats)
        {
            if (reading.Name is "VRPM1_STAT" or "VRPM2_STAT")
                (reading.Name == "VRPM1_STAT" ? Vsp1Governor : Vsp2Governor).Receive(reading.Value, receivedAt);
            else Hardware.Rpm.Receive(reading, receivedAt);
        }
        Hardware.Rpm.RefreshFreshness(DateTimeOffset.UtcNow);
        Vsp1Governor.RefreshFreshness(DateTimeOffset.UtcNow);
        Vsp2Governor.RefreshFreshness(DateTimeOffset.UtcNow);
        var headingReceivedAt = DateTimeOffset.UtcNow;
        foreach (var (reading, receivedAt) in navigation) Navigation.Receive(reading, receivedAt);
        foreach (var reading in functionFloats.Values) Functions.ReceiveTelemetry(reading.Name, reading.Value, headingReceivedAt);
        foreach (var reading in vspMapperFloats.Values)
        {
            var target = reading.Name.StartsWith("VSP1_", StringComparison.Ordinal) ? Vsp1 : Vsp2;
            if (reading.Name.EndsWith("_AUTH", StringComparison.Ordinal) ||
                reading.Name.EndsWith("_VST", StringComparison.Ordinal))
                target.ReceiveAuthorityTelemetry(reading.Name, reading.Value, headingReceivedAt);
            else
                target.ReceiveMappedThrustTelemetry(reading.Name, reading.Value, headingReceivedAt);
        }
        for (var number = 1; number <= VektorFunctionProtocol.SlotCount; number++)
        {
            var slot = Functions.Slots[number - 1];
            if (slot.LivePulse is ushort pulse)
                _signals.Set(slot.Endpoint, pulse, "us", headingReceivedAt);
            else _signals.Remove(slot.Endpoint);
        }
        if (servo is { } outputs) Hardware.Receive(outputs);
        if (gps is { } position) Hardware.Receive(position);
        if (globalPosition is { } fusedPosition)
        {
            Hardware.Receive(fusedPosition.Reading);
            Navigation.ReceivePosition(fusedPosition.Reading, fusedPosition.ReceivedAt);
        }
        if (system is { } sys) Hardware.Receive(sys);
        if (ekf is { } ekfStatus) Hardware.Receive(ekfStatus.Reading);
        if (estimator is { } estimatorStatus) Hardware.Receive(estimatorStatus.Reading);
        if (ekf is { } ekfSample && (estimator is null || ekfSample.ReceivedAt >= estimator.Value.ReceivedAt))
            Navigation.ReceiveEstimator(ekfSample.Reading.Flags, ekfSample.ReceivedAt);
        else if (estimator is { } estimatorSample)
            Navigation.ReceiveEstimator(estimatorSample.Reading.Flags, estimatorSample.ReceivedAt);
        Navigation.Publish(DateTimeOffset.UtcNow);
        if (statusTexts is not null)
            foreach (var text in statusTexts)
            {
                Hardware.Receive(text);
                Sequencer.ReceiveStatusText(text);
                ReceivePropulsionBootStatus(text.Text);
                RegisterPhysicalPwmCountFromStatus(text.Text);
            }

        // Move the Functions range indicator as soon as new RC telemetry arrives.
        // The slower status refresh above still clears stale or lost samples.
        if (rc is not null) Functions.RefreshLive(Routing);
        RefreshSignalTelemetryPresentation();
    }

    private void RefreshSignalTelemetryPresentation(bool force = false)
    {
        RefreshAzipodStatus();
        BowThruster.RefreshTelemetry(_signals, DateTimeOffset.UtcNow);
        SternThruster.RefreshTelemetry(_signals, DateTimeOffset.UtcNow);
        var version = _signals.Version;
        if (!force && version == _lastSignalTelemetryVersion) return;
        _lastSignalTelemetryVersion = version;

        Vsp1RodXTelemetry = _signals.TryGet("VSP1.OUT1", out var v1x) ? NormalizeVspRodTelemetry((float)v1x.Value) : null;
        Vsp1RodYTelemetry = _signals.TryGet("VSP1.OUT2", out var v1y) ? NormalizeVspRodTelemetry((float)v1y.Value) : null;
        Vsp2RodXTelemetry = _signals.TryGet("VSP2.OUT1", out var v2x) ? NormalizeVspRodTelemetry((float)v2x.Value) : null;
        Vsp2RodYTelemetry = _signals.TryGet("VSP2.OUT2", out var v2y) ? NormalizeVspRodTelemetry((float)v2y.Value) : null;

        Vsp1.RodX = Vsp1RodXTelemetry ?? Vsp1.RodCenterX;
        Vsp1.RodY = Vsp1RodYTelemetry ?? Vsp1.RodCenterY;
        Vsp2.RodX = Vsp2RodXTelemetry ?? Vsp2.RodCenterX;
        Vsp2.RodY = Vsp2RodYTelemetry ?? Vsp2.RodCenterY;

        if (_signals.TryGet("THRBOW.OUT", out var bow)) VesselPreview.ReceiveBowThrusterTelemetry((float)bow.Value);
        else VesselPreview.ClearThrusterTelemetry();

        if (!OperatingSystem.IsBrowser() || _browserActivePage is null or "RoutingTab")
            Routing.RefreshSignalTelemetry();
    }

    private static int? NormalizeVspRodTelemetry(float value)
    {
        if (!float.IsFinite(value)) return null;
        var rounded = (int)Math.Round(value);
        return rounded is >= 0 and <= ushort.MaxValue ? rounded : null;
    }

    private void ClearVspRodTelemetry()
    {
        Vsp1RodXTelemetry = null;
        Vsp1RodYTelemetry = null;
        Vsp2RodXTelemetry = null;
        Vsp2RodYTelemetry = null;
    }

    private void ClearPendingTelemetry()
    {
        _deferredParameterUpdates.Clear();
        lock (_telemetryGate)
        {
            _pendingRawImu = null;
            _pendingAttitude = null;
            _pendingRcChannels = null;
            _pendingRcProtocol = null;
            _pendingNavigation.Clear();
            _pendingFunctionFloats.Clear();
            _pendingVspMapperFloats.Clear();
            _pendingEnergyFloats.Clear();
            _pendingRpmFloats.Clear();
            _pendingServoOutputs = null;
            _azipodServoOutputs = null;
            _pendingGpsRaw = null;
            _pendingGlobalPosition = null;
            _pendingSystemStatus = null;
            _pendingEkfStatus = null;
            _pendingEstimatorStatus = null;
            _pendingStatusTexts.Clear();
        }
        _signals.Clear();
        RefreshAzipodStatus();
        _lastSignalTelemetryVersion = -1;
    }

}
