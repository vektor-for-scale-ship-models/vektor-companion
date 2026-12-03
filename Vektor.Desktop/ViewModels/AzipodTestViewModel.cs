using System.Diagnostics;
using System.Net.Sockets;
using Avalonia;
using Avalonia.Media;
using Vektor.Desktop.Localization;
using Vektor.Desktop.Models;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

public sealed class AzipodTestViewModel : ViewModelBase
{
    internal const double DialCenter = 100;
    private const double TravelArcRadius = 66;
    private static readonly TimeSpan UpdateInterval = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan FirmwareLease = TimeSpan.FromSeconds(1);
    private readonly MainWindowViewModel _owner;
    private AzipodCalibrationInputs _inputs;
    private AzipodCalibrationSetup? _baseline;
    private AzipodCalibrationSetup _draft;
    private (int? Steering, int? Motor) _draftChannels;
    private int _generation = -1;
    private string _statusKey = "AziTestIdle";
    private string? _writeError;
    private string _reportedSteering = "—";
    private string _reportedMotor = "—";
    private bool _selected;
    private bool _visible;
    private bool _offline;
    private bool _canStart;
    private bool _canWrite;
    private bool _active;
    private bool _saving;
    private bool _closing;
    private int _steering = 1500;
    private int _motor;
    private int _acceptedSteering = 1500;
    private int _acceptedMotor;
    private int _positiveRotation;
    private int _negativeRotation;
    private int _expectedThrust;
    private Task _session = Task.CompletedTask;
    private CancellationTokenSource? _closeSignal;

    internal AzipodTestViewModel(MainWindowViewModel owner, int pod)
    {
        _owner = owner;
        Pod = pod;
        Diagnostics = new AzipodStatusViewModel(pod);
    }

    internal int Pod { get; }
    internal bool Busy => _closeSignal is not null;
    internal bool Saving => _saving;
    public bool IsVisible => _visible;
    public bool IsOfflinePreview => _offline;
    public AzipodStatusViewModel Diagnostics { get; }
    internal void RefreshDiagnostics(SignalTelemetryRegistry signals, DateTimeOffset now, double? rate, bool available)
    {
        Diagnostics.Refresh(signals, now, rate, available);
        PublishReadouts();
    }
    public bool IsActive => _active;
    private AzipodCalibrationSetup? ControlSetup => _offline && _draft is { IsValid: true }
        ? _draft : _inputs.BootSetup;
    public bool CanAdjust => ControlSetup is { IsValid: true } && (_active || (_offline && _selected && !Busy));
    public bool CanStart => _selected && _canStart && !Busy && !_saving && !HasDraftChanges &&
        ControlSetup is { IsValid: true };
    public bool CanEnd => Busy && !_closing;
    public bool HasSetup => _inputs.Setup.HasValue;
    public bool Reversible => ControlSetup is { Reversible: true };
    public bool CanReverse => CanAdjust && Reversible;
    public int MinimumMotor => Reversible ? -20 : 0;
    public string Status => UiLanguage.ResourceText(_statusKey);
    public string Issue => _inputs.Issue is not { } issue ? string.Empty : _inputs.SecondIssue is { } second
        ? UiLanguage.ResourceText(issue) + Environment.NewLine + UiLanguage.ResourceText(second)
        : UiLanguage.ResourceText(issue);
    public bool HasIssue => _inputs.Issue is not null;
    public string SteeringChannel => ChannelText(_inputs.SteeringChannel);
    public string MotorChannel => ChannelText(_inputs.MotorChannel);
    public string ReportedSteering => _reportedSteering;
    public string ReportedMotor => _reportedMotor;
    public int PositiveRotation { get => _positiveRotation; set => SetField(ref _positiveRotation, value); }
    public int NegativeRotation { get => _negativeRotation; set => SetField(ref _negativeRotation, value); }
    public int ExpectedThrust { get => _expectedThrust; set => SetField(ref _expectedThrust, value); }

    public double SteeringAngle
    {
        get => ControlSetup is { } setup ? Math.Round(setup.MechanicalAngle(_steering), 1) : 0;
        set
        {
            if (CanAdjust && ControlSetup is { } setup && double.IsFinite(value))
                Steering = setup.LogicalSteeringPulse(value);
        }
    }

    public int MinimumSteeringAngle => ControlSetup?.MinimumAngle ?? 0;
    public int MaximumSteeringAngle => ControlSetup?.MaximumAngle ?? 0;
    public string SteeringAngleText => $"{SteeringAngle:0.#}°";

    internal double AngleForBearing(double bearing)
    {
        if (ControlSetup is not { } setup) return 0;
        var midpoint = (setup.MinimumAngle + setup.MaximumAngle) / 2d;
        return midpoint + AzipodCalibrationSetup.WrapAngle(bearing - setup.Offset - midpoint);
    }

    private int Steering
    {
        get => _steering;
        set
        {
            if (!CanAdjust || !SetField(ref _steering, Math.Clamp(value, 1000, 2000))) return;
            if (_offline) _acceptedSteering = _steering;
            PublishReadouts();
        }
    }

    public int Motor
    {
        get => _motor;
        set
        {
            if (CanAdjust && SetField(ref _motor, Math.Clamp(value, MinimumMotor, 20)) && _offline)
            {
                _acceptedMotor = _motor;
                PublishReadouts();
            }
        }
    }

    internal int CommandedSteering => _acceptedSteering;
    internal int CommandedMotor => _acceptedMotor;
    public string SteeringDemandText => _active || _offline ? PulseText(_acceptedSteering) : "—";
    public string MotorDemandText => _active || _offline ? $"{_acceptedMotor:+0;-0;0}%" : "—";
    public string MechanicalAngle => ControlSetup is { } setup ? $"{setup.MechanicalAngle(_acceptedSteering):0.#}°" : "—";
    public string BodyAngle => ShowDirection ? $"{ForwardDirection.Angle:0.#}°" : "—";
    public string ThrustMagnitude => _active || _offline ? $"{Math.Abs(_acceptedMotor)}%"
        : !HasDraftChanges && Diagnostics.StateValue is > 0 && Diagnostics.MotorCommand is double motor
            ? $"{Math.Abs(motor) * 100:0.#}%" : "—";
    public string SteeringPwm => (_active || _offline) && ControlSetup is { } setup ? PulseText(setup.Steering.PhysicalPulse(_acceptedSteering)) : "—";
    public string LogicalMotorPwm => (_active || _offline) && ControlSetup is { } setup ? PulseText(setup.LogicalMotorPulse(_acceptedMotor)) : "—";
    public string MotorPwm => (_active || _offline) && ControlSetup is { } setup ? PulseText(setup.Motor.PhysicalPulse(setup.LogicalMotorPulse(_acceptedMotor))) : "—";
    public bool HasThrust => _active || _offline ? _acceptedMotor != 0 : !HasDraftChanges && ShowDirection && Diagnostics.HasThrust;
    public bool ShowDirection => _active || _offline || HasDraftChanges || ControlSetup.HasValue && Diagnostics.CanShowCommand;
    private AzipodCalibrationSetup? DialSetup => !_active && !_offline && _draft.IsValid ? _draft : ControlSetup;
    public RotateTransform ForwardDirection => new(!_active && !_offline && !HasDraftChanges
        ? ControlSetup is { } installed && Diagnostics.CanShowCommand
            ? AzipodCalibrationSetup.WrapAngle(Diagnostics.CommandAngle!.Value + installed.Offset) : 0
        : DialSetup is { } setup ? AzipodCalibrationSetup.WrapAngle(setup.MechanicalAngle(_acceptedSteering) + setup.Offset) : 0);
    public RotateTransform ThrustDirection => new(AzipodCalibrationSetup.WrapAngle(
        ForwardDirection.Angle + ((_active || _offline ? _acceptedMotor < 0 : Diagnostics.MotorCommand < 0) ? 180 : 0)));
    public Geometry? TravelArc => DialSetup is { IsValid: true } setup
        ? BuildArc(setup) : null;
    public int ServoRangeIndex
    {
        get => _draft.ServoTravel switch { 180 => 0, 270 => 1, _ => 2 };
        set
        {
            if (value is not (0 or 1)) return;
            var halfTravel = value == 0 ? 90 : 135;
            Edit(_draft with { MinimumAngle = -halfTravel, MaximumAngle = halfTravel });
        }
    }

    public int DraftMinimumAngle { get => _draft.MinimumAngle; set => Edit(_draft with { MinimumAngle = value }); }
    public int DraftMaximumAngle { get => _draft.MaximumAngle; set => Edit(_draft with { MaximumAngle = value }); }
    public string CustomTravel => $"{UiLanguage.ResourceText("AziTestCustomTravel")} · {DraftMinimumAngle}° … {DraftMaximumAngle}°";
    public int SweepCenterIndex
    {
        get => (_draft.Offset % 360) switch { 180 or -180 => 0, 0 => 1, _ => 2 };
        set
        {
            if (value is 0 or 1) Offset = value == 0 ? 180 : 0;
        }
    }

    public int Offset { get => _draft.Offset; set => Edit(_draft with { Offset = value }); }
    public int EscType
    {
        get => _draft.Reversible ? 1 : 0;
        set { if (value is 0 or 1) Edit(_draft with { Reversible = value == 1 }); }
    }
    public int Rate { get => _draft.Rate; set => Edit(_draft with { Rate = value }); }
    public int ReversalDelay { get => _draft.ReversalDelay; set => Edit(_draft with { ReversalDelay = value }); }
    public int SteeringMin { get => _draft.Steering.Minimum; set => Edit(_draft with { Steering = _draft.Steering with { Minimum = value } }); }
    public int SteeringMax { get => _draft.Steering.Maximum; set => Edit(_draft with { Steering = _draft.Steering with { Maximum = value } }); }
    public bool SteeringInvert { get => _draft.Steering.Inverted; set => Edit(_draft with { Steering = _draft.Steering with { Inverted = value } }); }
    public int MotorMin { get => _draft.Motor.Minimum; set => Edit(_draft with { Motor = _draft.Motor with { Minimum = value } }); }
    public int MotorMax { get => _draft.Motor.Maximum; set => Edit(_draft with { Motor = _draft.Motor with { Maximum = value } }); }
    public bool MotorInvert { get => _draft.Motor.Inverted; set => Edit(_draft with { Motor = _draft.Motor with { Inverted = value } }); }
    public bool CanEditDraft => _selected && _canWrite && HasSetup && !Busy && !_saving &&
        _inputs.Setup == _baseline && _draftChannels == (_inputs.SteeringChannel, _inputs.MotorChannel);
    public bool HasDraftChanges => _baseline is { } baseline && _draft != baseline;
    public bool CanApply => CanEditDraft && HasDraftChanges && _draft.IsValid;
    public bool CanDiscard => HasDraftChanges && !Busy && !_saving;
    public bool ChangesEsc => !_offline && _baseline is { } baseline &&
        (baseline.Reversible != _draft.Reversible || baseline.Motor != _draft.Motor);
    public string DraftChanges
    {
        get
        {
            if (_baseline is not { } old || !HasDraftChanges) return string.Empty;
            var pwm = new List<string>();
            var azi = new List<string>();
            AddMapping(pwm, _offline ? UiLanguage.ResourceText("AziTestSteering") : SteeringChannel, old.Steering, _draft.Steering);
            AddMapping(pwm, _offline ? UiLanguage.ResourceText("AziTestMotor") : MotorChannel, old.Motor, _draft.Motor);
            Add(azi, "AzipodCal_ANG_MIN", old.MinimumAngle, DraftMinimumAngle);
            Add(azi, "AzipodCal_ANG_MAX", old.MaximumAngle, DraftMaximumAngle);
            Add(azi, "AzipodCal_OFFSET", old.Offset, Offset);
            Add(azi, "AzipodCal_RATE", old.Rate, Rate);
            Add(azi, "AzipodCal_REV_DLY", old.ReversalDelay, ReversalDelay);
            if (old.Reversible != _draft.Reversible)
                azi.Add($"{UiLanguage.ResourceText("AziTestEsc")} · {EscLabel(old.Reversible)} → {EscLabel(_draft.Reversible)}");

            if (!_offline && pwm.Count > 0) pwm.Insert(0, UiLanguage.ResourceText("AziTestImmediate"));
            if (!_offline && azi.Count > 0) azi.Insert(0, UiLanguage.ResourceText("AziTestAfterReboot"));
            return string.Join(Environment.NewLine, pwm.Concat(azi));
        }
    }

    private static string EscLabel(bool reversible) =>
        UiLanguage.ResourceText(reversible ? "AziTestReversible" : "AziTestForwardOnly");

    private static void Add(List<string> changes, string key, int before, int after, string prefix = "")
    {
        if (before != after) changes.Add($"{prefix}{UiLanguage.ResourceText(key)} · {before} → {after}");
    }

    private static void AddMapping(List<string> changes, string channel, AzipodPwmMapping before, AzipodPwmMapping after)
    {
        var prefix = channel + " · ";
        Add(changes, "AziTestPwmMin", before.Minimum, after.Minimum, prefix);
        Add(changes, "AziTestPwmMax", before.Maximum, after.Maximum, prefix);
        Add(changes, "AziTestInvert", before.Inverted ? 1 : 0, after.Inverted ? 1 : 0, prefix);
    }

    public string DraftAction => UiLanguage.ResourceText(_offline ? "AziTestApplyPreview" : "AziTestSave");
    public string DraftStatus => _writeError ?? UiLanguage.ResourceText(
        HasDraftChanges && (_inputs.Setup != _baseline || _draftChannels != (_inputs.SteeringChannel, _inputs.MotorChannel))
            ? "AziTestDraftConflict"
            : !_draft.IsValid ? "AziTestInvalid" : _saving ? "AziTestSaving" :
            _offline ? "AziTestOfflineDraftHelp" : "AziTestReview");

    internal void SetSelected(bool selected)
    {
        if (_selected == selected) return;
        _selected = selected;
        if (!selected) _ = CloseAsync();
        PublishActions();
    }

    internal void Refresh(int generation, bool visible, bool offline, AzipodCalibrationInputs inputs,
        bool canStart, bool canWrite, string reportedSteering, string reportedMotor)
    {
        var newVehicle = _generation != generation || _offline != offline;
        var contextChanged = newVehicle || _inputs != inputs || _visible != visible;
        var testSetupChanged = newVehicle || !visible || _inputs.BootSetup != inputs.BootSetup ||
            (_inputs.SteeringChannel, _inputs.MotorChannel) != (inputs.SteeringChannel, inputs.MotorChannel);
        var actionsChanged = _canStart != canStart || _canWrite != canWrite;
        var wasDirty = HasDraftChanges;
        _generation = generation;
        _inputs = inputs;
        _visible = visible;
        _offline = offline;
        _canStart = canStart;
        _canWrite = canWrite;
        SetField(ref _reportedSteering, reportedSteering, nameof(ReportedSteering));
        SetField(ref _reportedMotor, reportedMotor, nameof(ReportedMotor));
        if (newVehicle)
        {
            SetStatus("AziTestIdle");
            PositiveRotation = NegativeRotation = ExpectedThrust = 0;
            ResetDemand();
        }
        if (contextChanged)
        {
            if (Busy && testSetupChanged) _ = CloseAsync();
            if (newVehicle || !_saving && !wasDirty) LoadDraft();
            if (_offline && !Reversible && _motor < 0) Motor = 0;
            Notify(nameof(IsVisible), nameof(IsOfflinePreview), nameof(HasSetup), nameof(SteeringChannel), nameof(MotorChannel));
            PublishControls();
            PublishReadouts();
        }
        if (contextChanged || actionsChanged) PublishActions();
    }

    internal Task StartAsync()
    {
        _owner.RefreshAzipodTests();
        if (!CanStart || _inputs.BootSetup is not { IsValid: true } setup) return Task.CompletedTask;
        var token = _owner.NextAzipodToken();
        var signal = _closeSignal = new CancellationTokenSource();
        _closing = false;
        ResetDemand();
        SetStatus("AziTestStarting");
        _owner.RefreshAzipodTests();
        PublishActions();
        return _session = RunAsync(setup, token, signal, _owner.AzipodVehicleToken, _generation);
    }

    internal Task CloseAsync()
    {
        if (_closeSignal is { } signal && !_closing)
        {
            _closing = true;
            SetField(ref _motor, 0, nameof(Motor));
            SetActive(false);
            SetStatus("AziTestEnding");
            signal.Cancel();
        }
        return _session;
    }

    private async Task RunAsync(AzipodCalibrationSetup setup, int token, CancellationTokenSource close,
        CancellationToken vehicle, int generation)
    {
        var lastDirection = 0;
        long? zeroAt = null;
        string? failure = null;
        var steering = 1500;
        try
        {
            await SendAsync(1, steering, 0, token, vehicle);
            if (!close.IsCancellationRequested && !vehicle.IsCancellationRequested)
            {
                _owner.ConfirmAzipodAft();
                SetActive(true);
                SetStatus("AziTestActive");
            }
            var lastSend = Stopwatch.GetTimestamp();
            var secureUntil = lastSend;
            while (!close.IsCancellationRequested && !vehicle.IsCancellationRequested)
            {
                var delay = UpdateInterval - Stopwatch.GetElapsedTime(lastSend);
                if (delay > TimeSpan.Zero) await Task.Delay(delay, close.Token);
                _owner.RefreshAzipodTests();
                if (close.IsCancellationRequested || vehicle.IsCancellationRequested) break;
                if (!_owner.CanContinueAzipodTest || Stopwatch.GetElapsedTime(secureUntil) >= FirmwareLease)
                    throw new AzipodTestException("AziTestLost");

                steering = _steering;
                var motor = _motor;
                if (motor != 0 && lastDirection != 0 && Math.Sign(motor) != lastDirection &&
                    (zeroAt is null || Stopwatch.GetElapsedTime(zeroAt.Value).TotalMilliseconds < setup.ReversalDelay))
                    motor = 0;

                lastSend = Stopwatch.GetTimestamp();
                await SendAsync(2, steering, motor, token, vehicle);
                secureUntil = lastSend;
                if (motor == 0) zeroAt ??= Stopwatch.GetTimestamp();
                else
                {
                    lastDirection = Math.Sign(motor);
                    zeroAt = null;
                }
                if (!close.IsCancellationRequested && !vehicle.IsCancellationRequested &&
                    (_acceptedSteering != steering || _acceptedMotor != motor))
                {
                    _acceptedSteering = steering;
                    _acceptedMotor = motor;
                    PublishReadouts();
                }
            }
        }
        catch (OperationCanceledException) when (close.IsCancellationRequested || vehicle.IsCancellationRequested) { }
        catch (Exception error) when (IsCommandError(error))
        {
            failure = ErrorKey(error);
        }
        finally
        {
            _closing = true;
            SetActive(false);
            ResetDemand();
            if (failure is not null && generation == _generation) SetStatus(failure);
            var uncertain = failure == "AziTestNoAck";
            if (!vehicle.IsCancellationRequested)
            {
                try { await SendAsync(2, steering, 0, token, vehicle); }
                catch (Exception error) when (IsCommandError(error)) { uncertain |= error is not AzipodTestException; }
                try { await SendAsync(3, steering, 0, token, vehicle); }
                catch (Exception error) when (IsCommandError(error))
                {
                    uncertain = true;
                    failure ??= ErrorKey(error);
                }
            }
            if (uncertain && !vehicle.IsCancellationRequested)
            {
                try { await Task.Delay(FirmwareLease, vehicle); }
                catch (OperationCanceledException) when (vehicle.IsCancellationRequested) { }
            }
            _closeSignal = null;
            close.Dispose();
            if (generation == _generation) SetStatus(failure ?? "AziTestIdle");
            _owner.RefreshAzipodTests();
            PublishActions();
        }
    }

    private async Task SendAsync(int operation, int steering, int motor, int token, CancellationToken vehicle)
    {
        var ack = await _owner.SendAzipodTestAsync(operation, Pod, steering, motor, token, vehicle);
        if (ack.Result == 0 && ack.ResultParam2 == 0) return;
        throw new AzipodTestException(ack.ResultParam2 switch
        {
            1 => "AziTestDenied",
            2 => "AziTestBusy",
            3 => "AziTestUnavailable",
            4 => "AziTestLost",
            _ => "AziTestRejected"
        });
    }

    private static bool IsCommandError(Exception error) => error is AzipodTestException or
        TimeoutException or IOException or SocketException or InvalidOperationException or OperationCanceledException;

    private static string ErrorKey(Exception error) => error switch
    {
        AzipodTestException errorWithKey => errorWithKey.Message,
        TimeoutException => "AziTestNoAck",
        _ => "AziTestLost"
    };

    private sealed class AzipodTestException(string key) : Exception(key);

    internal void LoadDraft()
    {
        _baseline = _inputs.Setup;
        _draftChannels = (_inputs.SteeringChannel, _inputs.MotorChannel);
        _writeError = null;
        ReplaceDraft(_baseline.GetValueOrDefault());
    }

    internal async Task ApplyDraftAsync()
    {
        _owner.RefreshAzipodTests();
        if (_offline)
        {
            if (!CanApply) return;
            _owner.ApplyOfflineAzipodSetup(Pod, _draft);
            LoadDraft();
            return;
        }
        if (!CanApply || _baseline is not { } baseline ||
            _draftChannels is not (int steeringChannel, int motorChannel)) return;
        var generation = _generation;
        var draft = _draft;
        _saving = true;
        _writeError = null;
        _owner.RefreshAzipodTests();
        PublishActions();
        try
        {
            await _owner.SaveAzipodTestDraftAsync(Pod, generation, steeringChannel, motorChannel, baseline, draft);
            if (generation == _generation) SetStatus("AziTestSaved");
        }
        catch (Exception error) when (IsCommandError(error))
        {
            if (generation == _generation) _writeError = error.Message;
        }
        finally
        {
            _owner.RefreshAzipodTests();
            _saving = false;
            if (generation == _generation && _draftChannels == (_inputs.SteeringChannel, _inputs.MotorChannel))
            {
                if (_writeError is null) LoadDraft();
                else _baseline = _inputs.Setup;
            }
            _owner.RefreshAzipodTests();
            PublishDraft();
        }
    }

    internal void RefreshLanguage()
    {
        Diagnostics.Publish();
        Notify(nameof(Status), nameof(Issue), nameof(DraftStatus), nameof(DraftAction));
        PublishReadouts();
    }

    private void Edit(AzipodCalibrationSetup draft)
    {
        if (!CanEditDraft || _draft == draft) return;
        _writeError = null;
        ReplaceDraft(draft);
    }

    private void ReplaceDraft(AzipodCalibrationSetup draft)
    {
        var previous = ControlSetup;
        var angle = SteeringAngle;
        _draft = draft;
        if (_offline && ControlSetup is { IsValid: true } setup && previous is { } old)
        {
            if (old.MinimumAngle != setup.MinimumAngle || old.MaximumAngle != setup.MaximumAngle)
                _acceptedSteering = _steering = setup.LogicalSteeringPulse(angle);
            if (old.Reversible != setup.Reversible)
            {
                SetField(ref _motor, 0, nameof(Motor));
                _acceptedMotor = 0;
            }
        }
        PublishDraft();
    }

    private void SetActive(bool value)
    {
        if (_active == value) return;
        _active = value;
        Notify(nameof(IsActive), nameof(HasThrust), nameof(TravelArc));
        PublishReadouts();
        PublishActions();
    }

    private void SetStatus(string key) => SetField(ref _statusKey, key, nameof(Status));

    private void ResetDemand()
    {
        SetField(ref _steering, 1500, nameof(Steering));
        SetField(ref _motor, 0, nameof(Motor));
        _acceptedSteering = 1500;
        _acceptedMotor = 0;
        PublishReadouts();
    }

    private void PublishActions() => Notify(nameof(CanStart), nameof(CanEnd), nameof(CanAdjust), nameof(CanReverse),
        nameof(CanEditDraft), nameof(HasDraftChanges), nameof(CanDiscard), nameof(CanApply), nameof(DraftStatus),
        nameof(DraftAction), nameof(DraftChanges), nameof(ChangesEsc));

    private void PublishDraft()
    {
        PublishControls();
        Notify(nameof(Offset), nameof(Rate), nameof(ReversalDelay), nameof(SteeringMin), nameof(SteeringMax),
            nameof(SteeringInvert), nameof(MotorMin), nameof(MotorMax), nameof(MotorInvert));
        PublishReadouts();
        PublishActions();
    }

    private void PublishControls() => Notify(nameof(ServoRangeIndex), nameof(EscType), nameof(DraftMinimumAngle), nameof(DraftMaximumAngle), nameof(CustomTravel), nameof(SweepCenterIndex),
        nameof(MinimumSteeringAngle), nameof(MaximumSteeringAngle), nameof(Reversible), nameof(MinimumMotor),
        nameof(TravelArc), nameof(Issue), nameof(HasIssue));

    private void PublishReadouts() => Notify(nameof(SteeringDemandText), nameof(MotorDemandText), nameof(MechanicalAngle),
        nameof(BodyAngle), nameof(ThrustMagnitude), nameof(SteeringPwm), nameof(LogicalMotorPwm), nameof(MotorPwm), nameof(HasThrust),
        nameof(ForwardDirection), nameof(ThrustDirection), nameof(ShowDirection), nameof(SteeringAngle), nameof(SteeringAngleText));

    private void Notify(params string[] names)
    {
        foreach (var name in names) OnPropertyChanged(name);
    }

    private static string ChannelText(int? channel) => channel is int value ? $"PWM{value}" : "—";
    internal static string PulseText(int pulse) => $"{pulse} µs";

    private static Geometry BuildArc(AzipodCalibrationSetup setup)
    {
        var geometry = new StreamGeometry();
        using var path = geometry.Open();
        path.BeginFigure(new Point(DialCenter, DialCenter), true);
        var travel = setup.MaximumAngle - setup.MinimumAngle;
        var segments = Math.Max(1, (travel + 4) / 5);
        for (var i = 0; i <= segments; i++)
        {
            var angle = setup.MinimumAngle + setup.Offset + (double)travel * i / segments;
            path.LineTo(DialPoint(angle, TravelArcRadius));
        }
        path.EndFigure(true);
        return geometry;
    }

    private static Point DialPoint(double angle, double radius)
    {
        var radians = angle * Math.PI / 180;
        return new(DialCenter + radius * Math.Sin(radians), DialCenter - radius * Math.Cos(radians));
    }
}
