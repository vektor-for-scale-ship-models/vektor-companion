using Vektor.Desktop.Localization;
using Vektor.Desktop.Models;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

public sealed partial class MainWindowViewModel
{
    private int _selectedAzipodTest;
    private int _lastAzipodToken = Random.Shared.Next(1, 65536);
    private bool _azipodEditingInUse;
    private bool _azipodAftConfirmed;
    private (ReceivedServoOutputs Reading, DateTimeOffset ReceivedAt)? _azipodServoOutputs;
    public AzipodTestViewModel Azi1Test { get; }
    public AzipodTestViewModel Azi2Test { get; }
    private void RefreshAzipodStatus()
    {
        var rate = _parameterService.TryGet("AZI_TEL_HZ", out var parameter) ? parameter.Value : (double?)null;
        var available = !CanConfigureConnection && IsAziWorkspace && CanUseCurrentVehicleSession() &&
            (_bootPropulsionReported ? _bootPropulsion == PropulsionFamily.Azi && _bootAziLayout == 1 : _initialAziLayout == 1);
        var now = DateTimeOffset.UtcNow;
        Azi1Test.RefreshDiagnostics(_signals, now, rate, available);
        Azi2Test.RefreshDiagnostics(_signals, now, rate, available);
    }
    public AzipodTestViewModel? SelectedAzipodTest => _selectedAzipodTest switch
    {
        1 => Azi1Test,
        2 => Azi2Test,
        _ => null
    };

    internal bool AzipodTestBusy => Azi1Test.Busy || Azi2Test.Busy;
    private bool AzipodDraftSaving => Azi1Test.Saving || Azi2Test.Saving;
    private bool ShowAzipodTests => IsAziWorkspace && SupportsAziCalibration && !CanConfigureConnection &&
        (_bootPropulsionReported ? _bootAziLayout == 1 && _az2BootReported : _initialAziLayout == 1);

    internal CancellationToken AzipodVehicleToken => _connection.VehicleSessionToken;
    internal int NextAzipodToken() => _lastAzipodToken = _lastAzipodToken % 65535 + 1;

    internal void ConfirmAzipodAft()
    {
        if (_azipodAftConfirmed) return;
        _azipodAftConfirmed = true;
        RefreshAzipodTests();
    }

    internal bool CanContinueAzipodTest => ShowAzipodTests && CanUseCurrentVehicleSession() &&
        _connection.CanSendAzipodCalibration && CanEditVehicleConfiguration && !PropulsionRebootRequired &&
        !_updatingVesselLayout && !_vehicleSessionSyncing && !_parameterDownloadActive && !HasPendingChanges &&
        !Routing.IsBusy && !Parameters.IsWriting && !Parameters.IsBulkImporting && !Hardware.Telemetry.IsBusy;

    internal void SelectAzipodTest(int pod)
    {
        if (pod == _selectedAzipodTest) return;
        _selectedAzipodTest = pod;
        Azi1Test.SetSelected(pod == 1);
        Azi2Test.SetSelected(pod == 2);
        OnPropertyChanged(nameof(SelectedAzipodTest));
        RefreshAzipodTests();
    }

    internal Task CloseAzipodTestsAsync() => Task.WhenAll(Azi1Test.CloseAsync(), Azi2Test.CloseAsync());

    internal void ApplyOfflineAzipodSetup(int pod, AzipodCalibrationSetup setup)
    {
        if (!CanConfigureConnection || !IsAziWorkspace || !ConfigurationEditingEnabled ||
            !setup.IsValid) return;
        (pod == 1 ? Azi1Calibration : Azi2Calibration).ApplyOfflineSetup(setup);
        RefreshAzipodTests();
    }

    internal Task<ReceivedCommandAck> SendAzipodTestAsync(
        int operation, int pod, int steering, int motor, int token, CancellationToken vehicle) =>
        _connection.SendAzipodCalibrationAsync(operation, pod, steering, motor, token, vehicle);

    internal void RefreshAzipodTests()
    {
        var editingInUse = AzipodTestBusy || AzipodDraftSaving;
        if (editingInUse != _azipodEditingInUse)
        {
            _azipodEditingInUse = editingInUse;
            RefreshAzipodCalibration();
        }
        var offline = CanConfigureConnection && IsAziWorkspace;
        var visible = offline || ShowAzipodTests;
        var canStart = !offline && visible && !editingInUse && CanContinueAzipodTest;
        var canWrite = visible && !editingInUse && (offline ? ConfigurationEditingEnabled :
            CanWritePropulsionParameter() && CanWritePwmParameter() && !HasPendingChanges);
        var outputs = ReadAzipodServoOutputs();
        Refresh(Azi1Test, Azi1Calibration);
        Refresh(Azi2Test, Azi2Calibration);
        RefreshAzipodStatus();

        void Refresh(AzipodTestViewModel target, AzipodCalibrationViewModel calibration)
        {
            var inputs = offline
                ? new AzipodCalibrationInputs(null, null, calibration.OfflineSetup, calibration.OfflineSetup, null)
                : visible && (_selectedAzipodTest == target.Pod || target.Busy || target.Saving)
                ? ReadAzipodCalibrationInputs(target.Pod) : default;
            var issue = inputs.Issue;
            var start = canStart && (issue is null or "AziTestBootUnconfirmed") && inputs.BootSetup is { IsValid: true };
            target.Refresh(Volatile.Read(ref _vehicleSessionGeneration), visible, offline, inputs, start, canWrite,
                ReportedAzipodPulse(outputs, inputs.SteeringChannel), ReportedAzipodPulse(outputs, inputs.MotorChannel));
            calibration.SetVisualEditorAvailable(inputs.Setup.HasValue);
        }
    }

    private AzipodCalibrationInputs ReadAzipodCalibrationInputs(int pod)
    {
        if (!Routing.HasVehicleSnapshot) return new(null, null, null, null, "AziTestWaiting");
        var routes = new (int Source, int Destination)[32];
        for (var i = 0; i < routes.Length; i++)
        {
            var slot = i + 1;
            if (ReadAzipodParameter($"RT{slot}_SRC") is not int source ||
                ReadAzipodParameter($"RT{slot}_DST") is not int destination)
                return new(null, null, null, null, "AziTestWaiting");
            routes[i] = (source, destination);
        }
        var (steering, steeringIssue, motor, motorIssue) = ResolveAzipodRoutes(pod, routes, Routing.PhysicalPwmCount ?? 32);
        if (steering is not int steer || motor is not int drive)
            return new(steering, motor, null, null, steeringIssue ?? motorIssue, steeringIssue is null ? null : motorIssue);

        var prefix = $"AZI{pod}_";
        var steeringMapping = ReadAzipodPwmMapping(steer);
        var motorMapping = ReadAzipodPwmMapping(drive);
        if (steeringMapping is null || motorMapping is null)
            return new(steering, motor, null, null, "AziTestParametersMissing");
        var saved = ReadSetup(ReadAzipodParameter);
        var boot = ReadSetup(name => _initialAziCalibration.TryGetValue(name, out var value) ? WholeNumber(value) : null);
        var issue = (saved, boot) switch
        {
            (null, _) or (_, null) => "AziTestParametersMissing",
            ({ IsValid: false }, _) or (_, { IsValid: false }) => "AziTestInvalid",
            _ when !_connection.CanSendAzipodCalibration => "AziTestMavlink2",
            _ when PropulsionRebootRequired => "AziTestReboot",
            _ when !_bootPropulsionReported && !_azipodAftConfirmed => "AziTestBootUnconfirmed",
            _ => null
        };
        return new(steering, motor, saved, boot, issue);

        AzipodCalibrationSetup? ReadSetup(Func<string, int?> read)
        {
            if (read(prefix + "ANG_MIN") is not int minimum || read(prefix + "ANG_MAX") is not int maximum ||
                read(prefix + "OFFSET") is not int offset || read(prefix + "REV") is not int reverse ||
                reverse is not (0 or 1) ||
                read(prefix + "RATE") is not int rate || read(prefix + "REV_DLY") is not int delay)
                return null;
            return new(minimum, maximum, offset, reverse == 1, rate, delay,
                steeringMapping.Value, motorMapping.Value);
        }
    }

    internal static (int? Steering, string? SteeringIssue, int? Motor, string? MotorIssue) ResolveAzipodRoutes(
        int pod, IReadOnlyList<(int Source, int Destination)> routes, int maximumPwm)
    {
        AzipodRouteEndpoints.TryEncode($"AZI{pod}.AZ_OUT", true, out var steeringSource);
        AzipodRouteEndpoints.TryEncode($"AZI{pod}.MOT_OUT", true, out var motorSource);
        var (steering, steeringIssue) = Output(steeringSource, "AziTestMissingSteering", "AziTestDuplicateSteering");
        var (motor, motorIssue) = Output(motorSource, "AziTestMissingMotor", "AziTestDuplicateMotor");
        return (steering, steeringIssue, motor, motorIssue);

        (int?, string?) Output(int outputSource, string missing, string duplicate)
        {
            var matches = routes.Where(route => route.Source == outputSource &&
                route.Destination > 0 && route.Destination <= maximumPwm).ToArray();
            if (outputSource == 0 || matches.Length == 0) return (null, missing);
            if (matches.Length > 1) return (null, duplicate);
            var channel = matches[0].Destination;
            return routes.Count(route => route.Source != 0 && route.Destination == channel) > 1
                ? (null, duplicate) : (channel, null);
        }
    }

    private AzipodPwmMapping? ReadAzipodPwmMapping(int channel)
    {
        var prefix = $"PWM{channel}_";
        if (ReadAzipodParameter(prefix + "MIN") is not int minimum ||
            ReadAzipodParameter(prefix + "MAX") is not int maximum ||
            ReadAzipodParameter(prefix + "INV") is not int inversion || inversion is not (0 or 1)) return null;
        return new(minimum, maximum, inversion == 1);
    }

    private int? ReadAzipodParameter(string name) =>
        _parameterService.TryGet(name, out var parameter) ? WholeNumber(parameter.Value) : null;

    private static int? WholeNumber(double value) =>
        value is >= int.MinValue and <= int.MaxValue && value == Math.Truncate(value) ? (int)value : null;

    private ushort[]? ReadAzipodServoOutputs()
    {
        lock (_telemetryGate)
            return _azipodServoOutputs is { } sample && DateTimeOffset.UtcNow - sample.ReceivedAt <= SignalTelemetryRegistry.DefaultFreshness
                ? sample.Reading.Outputs : null;
    }

    private static string ReportedAzipodPulse(ushort[]? outputs, int? channel)
    {
        if (channel is not (>= 1 and <= 16) || outputs is null || channel.Value > outputs.Length)
            return "—";
        var pulse = outputs[channel.Value - 1];
        return pulse == 0 ? UiLanguage.ResourceText("AziTestOutputDisabled") : AzipodTestViewModel.PulseText(pulse);
    }

    internal async Task SaveAzipodTestDraftAsync(int pod, int generation, int steeringChannel, int motorChannel,
        AzipodCalibrationSetup baseline, AzipodCalibrationSetup draft)
    {
        if (!draft.IsValid || !IsCurrentVehicleSession(generation) || AzipodTestBusy || HasPendingChanges ||
            ReadAzipodCalibrationInputs(pod) is not { Setup: { } current } input ||
            input.SteeringChannel != steeringChannel || input.MotorChannel != motorChannel || current != baseline)
            throw new InvalidOperationException(UiLanguage.ResourceText("AziTestDraftConflict"));

        var prefix = $"AZI{pod}_";
        var minimumFirst = baseline.MaximumAngle - draft.MinimumAngle is > 0 and < 360;
        if (!minimumFirst) await WriteAzi("ANG_MAX", baseline.MaximumAngle, draft.MaximumAngle);
        await WriteAzi("ANG_MIN", baseline.MinimumAngle, draft.MinimumAngle);
        if (minimumFirst) await WriteAzi("ANG_MAX", baseline.MaximumAngle, draft.MaximumAngle);
        await WriteAzi("OFFSET", baseline.Offset, draft.Offset);
        await WriteAzi("RATE", baseline.Rate, draft.Rate);
        await WriteAzi("REV_DLY", baseline.ReversalDelay, draft.ReversalDelay);
        await WriteMapping(steeringChannel, baseline.Steering, draft.Steering);
        await WriteMapping(motorChannel, baseline.Motor, draft.Motor);
        await WriteAzi("REV", baseline.Reversible ? 1 : 0, draft.Reversible ? 1 : 0);

        async Task WriteAzi(string suffix, int previous, int value)
        {
            if (previous == value) return;
            CheckRoutes();
            CheckValue(prefix + suffix, previous, value);
            VspParameters.Receive(await WriteVspParameterAsync(prefix + suffix, value));
        }

        async Task WriteMapping(int channel, AzipodPwmMapping previous, AzipodPwmMapping next)
        {
            var pwmPrefix = $"PWM{channel}_";
            // Keep the live PWM range valid while updating both endpoints.
            if (next.Minimum >= previous.Maximum)
            {
                await WritePwm("MAX", previous.Maximum, next.Maximum);
                await WritePwm("MIN", previous.Minimum, next.Minimum);
            }
            else
            {
                await WritePwm("MIN", previous.Minimum, next.Minimum);
                await WritePwm("MAX", previous.Maximum, next.Maximum);
            }
            await WritePwm("INV", previous.Inverted ? 1 : 0, next.Inverted ? 1 : 0);

            async Task WritePwm(string suffix, int oldValue, int value)
            {
                if (oldValue == value) return;
                CheckRoutes();
                CheckValue(pwmPrefix + suffix, oldValue, value);
                PwmParameters.Receive(await WritePwmParameterAsync(pwmPrefix + suffix, value));
            }
        }

        void CheckRoutes()
        {
            if (!IsCurrentVehicleSession(generation)) throw new OperationCanceledException();
            var routes = ReadAzipodCalibrationInputs(pod);
            if (routes.SteeringChannel != steeringChannel || routes.MotorChannel != motorChannel)
                throw new InvalidOperationException(UiLanguage.ResourceText("AziTestDraftConflict"));
        }

        void CheckValue(string name, int previous, int desired)
        {
            var actual = ReadAzipodParameter(name);
            if (actual != previous && actual != desired)
                throw new InvalidOperationException(UiLanguage.ResourceText("AziTestDraftConflict"));
        }
    }
}
