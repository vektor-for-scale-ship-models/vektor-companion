using System.Collections.ObjectModel;
using Avalonia.Threading;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

public sealed class CompassCalibrationSensorViewModel : ViewModelBase
{
    private int _progress;
    private string _status = "Waiting";
    private string _fitness = "—";
    private string _attempt = "—";
    private bool _saved;
    private bool _hasReport;
    private byte _calStatus;

    public CompassCalibrationSensorViewModel(byte compassId) => CompassId = compassId;

    public byte CompassId { get; }
    public string Name => $"Compass {CompassId + 1}";
    public int Progress { get => _progress; private set => SetField(ref _progress, value); }
    public string ProgressText => $"{Progress}%";
    public string Status { get => _status; private set => SetField(ref _status, value); }
    public string Fitness { get => _fitness; private set => SetField(ref _fitness, value); }
    public string Attempt { get => _attempt; private set => SetField(ref _attempt, value); }
    public bool Saved { get => _saved; private set => SetField(ref _saved, value); }
    public bool HasReport { get => _hasReport; private set => SetField(ref _hasReport, value); }
    public byte CalStatus { get => _calStatus; private set => SetField(ref _calStatus, value); }
    public bool IsSuccess => CalStatus == 4;
    public bool IsFailure => CalStatus >= 5;

    public void Apply(ReceivedMagCalProgress progress)
    {
        Progress = Math.Clamp(progress.CompletionPercent, (byte)0, (byte)100);
        CalStatus = progress.CalStatus;
        Attempt = (progress.Attempt + 1).ToString();
        Status = CalibrationViewModel.MagStatus(progress.CalStatus);
        OnPropertyChanged(nameof(ProgressText));
        OnPropertyChanged(nameof(IsSuccess));
        OnPropertyChanged(nameof(IsFailure));
    }

    public void Apply(ReceivedMagCalReport report)
    {
        CalStatus = report.CalStatus;
        HasReport = true;
        Saved = report.Autosaved;
        Fitness = float.IsFinite(report.Fitness) ? report.Fitness.ToString("F2") : "—";
        if (report.CalStatus == 4) Progress = 100;
        Status = report.CalStatus == 4 && report.Autosaved ? "Saved" : CalibrationViewModel.MagStatus(report.CalStatus);
        OnPropertyChanged(nameof(ProgressText));
        OnPropertyChanged(nameof(IsSuccess));
        OnPropertyChanged(nameof(IsFailure));
    }
}

public sealed class AccelerometerPositionViewModel : ViewModelBase
{
    private string _state = "Waiting";
    private string _glyph = "○";

    public AccelerometerPositionViewModel(uint position, string name)
    {
        Position = position;
        Name = name;
    }

    public uint Position { get; }
    public string Name { get; }
    public string State { get => _state; private set => SetField(ref _state, value); }
    public string Glyph { get => _glyph; private set => SetField(ref _glyph, value); }

    public void Waiting() { State = "Waiting"; Glyph = "○"; }
    public void Requested() { State = "Place vehicle"; Glyph = "●"; }
    public void Capturing() { State = "Capturing"; Glyph = "…"; }
    public void Complete() { State = "Complete"; Glyph = "✓"; }
}

public sealed class CalibrationViewModel : ViewModelBase, IDisposable
{
    private enum CompassPhase { Idle, Starting, Running, AwaitingAcceptance, Saving, Saved, Failed, Cancelled }
    private enum AccelPhase { Idle, Starting, WaitingForPosition, Capturing, Completed, Failed }

    private readonly ArduPilotCalibrationService _service;
    private readonly Dictionary<byte, CompassCalibrationSensorViewModel> _compassById = new();
    private bool _vehicleReady;
    private decimal? _compassFitnessThreshold;
    private bool _hasCompassFitness;
    private bool _isArmed;
    private CompassPhase _compassPhase;
    private AccelPhase _accelPhase;
    private byte _expectedCompassMask;
    private uint? _requestedAccelPosition;
    private uint? _capturingAccelPosition;
    private string _compassStatus = "Ready to calibrate.";
    private string _compassInstruction = "Rotate the vehicle slowly through all orientations until every compass reaches 100%.";
    private string _accelerometerStatus = "Ready to calibrate.";
    private string _accelerometerInstruction = "The controller will request six orientations one at a time.";
    private string _accelerometerStep = "No calibration running";
    private bool _disposed;

    public CalibrationViewModel(ArduPilotCalibrationService service)
    {
        _service = service;
        _isArmed = service.IsArmed;
        CompassSensors = [];
        AccelerometerPositions =
        [
            new(ArduPilotCalibrationService.AccelPosLevel, "Level"),
            new(ArduPilotCalibrationService.AccelPosLeft, "Left side"),
            new(ArduPilotCalibrationService.AccelPosRight, "Right side"),
            new(ArduPilotCalibrationService.AccelPosNoseDown, "Nose down"),
            new(ArduPilotCalibrationService.AccelPosNoseUp, "Nose up"),
            new(ArduPilotCalibrationService.AccelPosBack, "Back / upside down")
        ];

        _service.ArmedStateChanged += ServiceOnArmedStateChanged;
        _service.CompassProgressReceived += ServiceOnCompassProgress;
        _service.CompassReportReceived += ServiceOnCompassReport;
        _service.AccelerometerPositionRequested += ServiceOnAccelerometerPosition;
        _service.StatusTextReceived += ServiceOnStatusText;
    }

    public ObservableCollection<CompassCalibrationSensorViewModel> CompassSensors { get; }
    public ObservableCollection<AccelerometerPositionViewModel> AccelerometerPositions { get; }

    public bool IsArmed { get => _isArmed; private set { if (SetField(ref _isArmed, value)) NotifyCapabilities(); } }
    public string SafetyStatus => !_vehicleReady ? "Connect and finish vehicle synchronization first." : IsArmed ? "Vehicle is armed · calibration is blocked." : "Vehicle is disarmed · calibration available.";
    public string CompassStatus { get => _compassStatus; private set => SetField(ref _compassStatus, value); }
    public string CompassInstruction { get => _compassInstruction; private set => SetField(ref _compassInstruction, value); }
    public string AccelerometerStatus { get => _accelerometerStatus; private set => SetField(ref _accelerometerStatus, value); }
    public string AccelerometerInstruction { get => _accelerometerInstruction; private set => SetField(ref _accelerometerInstruction, value); }
    public string AccelerometerStep { get => _accelerometerStep; private set => SetField(ref _accelerometerStep, value); }

    public decimal? CompassFitnessThreshold
    {
        get => _compassFitnessThreshold;
        set { if (SetField(ref _compassFitnessThreshold, value)) NotifyCapabilities(); }
    }
    public bool CanEditCompassFitness => _vehicleReady && !IsArmed && !AnyCalibrationActive && _hasCompassFitness;
    public bool CanStartCompass => (!_hasCompassFitness || CompassFitnessThreshold is > 0) && _vehicleReady && !IsArmed && !AnyCalibrationActive;
    public bool CanAcceptCompass => _vehicleReady && !IsArmed && _compassPhase == CompassPhase.AwaitingAcceptance;
    public bool CanCancelCompass => _vehicleReady && _compassPhase is CompassPhase.Starting or CompassPhase.Running or CompassPhase.AwaitingAcceptance;
    public bool CanStartAccelerometer => _vehicleReady && !IsArmed && !AnyCalibrationActive;
    public bool CanCaptureAccelerometer => _vehicleReady && !IsArmed && _accelPhase == AccelPhase.WaitingForPosition && _requestedAccelPosition is { } position && position is >= 1 and <= 6;
    public bool CompassHasSensors => CompassSensors.Count > 0;
    public bool AccelerometerActive => _accelPhase is AccelPhase.Starting or AccelPhase.WaitingForPosition or AccelPhase.Capturing;

    private bool AnyCalibrationActive =>
        _compassPhase is CompassPhase.Starting or CompassPhase.Running or CompassPhase.AwaitingAcceptance or CompassPhase.Saving
        || AccelerometerActive;

    public void SetVehicleReady(bool ready)
    {
        if (_vehicleReady == ready) return;
        _vehicleReady = ready;
        if (ready)
        {
            var fitness = _service.CompassFitness;
            _hasCompassFitness = fitness is > 0 and <= (double)decimal.MaxValue;
            CompassFitnessThreshold = _hasCompassFitness ? (decimal)fitness!.Value : null;
        }
        OnPropertyChanged(nameof(SafetyStatus));
        NotifyCapabilities();
    }

    public void ResetForVehicleChange()
    {
        _vehicleReady = false;
        _hasCompassFitness = false;
        CompassFitnessThreshold = null;
        _expectedCompassMask = 0;
        _requestedAccelPosition = null;
        _capturingAccelPosition = null;
        _compassPhase = CompassPhase.Idle;
        _accelPhase = AccelPhase.Idle;
        CompassSensors.Clear();
        _compassById.Clear();
        foreach (var position in AccelerometerPositions) position.Waiting();
        CompassStatus = "Ready to calibrate.";
        CompassInstruction = "Rotate the vehicle slowly through all orientations until every compass reaches 100%.";
        AccelerometerStatus = "Ready to calibrate.";
        AccelerometerInstruction = "The controller will request six orientations one at a time.";
        AccelerometerStep = "No calibration running";
        OnPropertyChanged(nameof(SafetyStatus));
        OnPropertyChanged(nameof(CompassHasSensors));
        OnPropertyChanged(nameof(AccelerometerActive));
        NotifyCapabilities();
    }

    public async Task StartCompassAsync()
    {
        if (!CanStartCompass) return;
        _expectedCompassMask = 0;
        CompassSensors.Clear();
        _compassById.Clear();
        OnPropertyChanged(nameof(CompassHasSensors));
        _compassPhase = CompassPhase.Starting;
        CompassStatus = "Starting onboard compass calibration…";
        CompassInstruction = "Keep the vehicle disarmed. Begin rotating it once progress appears.";
        NotifyCapabilities();
        try
        {
            await _service.StartCompassCalibrationAsync(_hasCompassFitness && CompassFitnessThreshold is { } fitness ? (double)fitness : null);
            if (_compassPhase == CompassPhase.Starting)
            {
                _compassPhase = CompassPhase.Running;
                CompassStatus = "Calibration running · rotate through all orientations.";
                CompassInstruction = "Move slowly through roll, pitch and yaw. Continue until every reported compass reaches 100%.";
            }
        }
        catch (Exception error)
        {
            if (_compassPhase == CompassPhase.Starting)
            {
                _compassPhase = CompassPhase.Failed;
                CompassStatus = $"Could not start compass calibration: {error.Message}";
                CompassInstruction = "Check that the vehicle is connected, disarmed and running ArduPilot.";
            }
            else if (_compassPhase == CompassPhase.Running)
            {
                CompassStatus = "Compass calibration is producing progress, but the start command ACK was not received.";
            }
        }
        finally { NotifyCapabilities(); }
    }

    public async Task AcceptCompassAsync()
    {
        if (!CanAcceptCompass) return;
        _compassPhase = CompassPhase.Saving;
        CompassStatus = "Saving compass calibration…";
        NotifyCapabilities();
        try
        {
            await _service.AcceptCompassCalibrationAsync();
            if (_compassPhase == CompassPhase.Saving)
                CompassStatus = "Save command accepted · waiting for saved calibration report.";
        }
        catch (Exception error)
        {
            if (_compassPhase == CompassPhase.Saving)
            {
                _compassPhase = CompassPhase.AwaitingAcceptance;
                CompassStatus = $"Could not confirm the save command: {error.Message}";
            }
            // If MAG_CAL_REPORT already confirmed autosaved=true, that report is more
            // authoritative than a missing COMMAND_ACK and the Saved state is preserved.
        }
        finally { NotifyCapabilities(); }
    }

    public async Task CancelCompassAsync()
    {
        if (!CanCancelCompass) return;
        try
        {
            await _service.CancelCompassCalibrationAsync();
            _compassPhase = CompassPhase.Cancelled;
            CompassStatus = "Compass calibration cancelled.";
            CompassInstruction = "No calibration is running.";
        }
        catch (Exception error)
        {
            CompassStatus = $"Could not cancel compass calibration: {error.Message}";
        }
        finally { NotifyCapabilities(); }
    }

    public async Task StartAccelerometerAsync()
    {
        if (!CanStartAccelerometer) return;
        foreach (var position in AccelerometerPositions) position.Waiting();
        _requestedAccelPosition = null;
        _capturingAccelPosition = null;
        _accelPhase = AccelPhase.Starting;
        AccelerometerStatus = "Starting six-position accelerometer calibration…";
        AccelerometerInstruction = "Keep the vehicle completely still while ArduPilot performs its initial gyro check.";
        AccelerometerStep = "Starting";
        NotifyCapabilities();
        try
        {
            await _service.StartAccelerometerCalibrationAsync();
            if (_accelPhase == AccelPhase.Starting)
            {
                AccelerometerStatus = "Calibration started · waiting for the first requested orientation.";
                AccelerometerStep = "Waiting for ArduPilot";
            }
        }
        catch (Exception error)
        {
            if (_accelPhase == AccelPhase.Starting)
            {
                _accelPhase = AccelPhase.Failed;
                AccelerometerStatus = $"Could not start accelerometer calibration: {error.Message}";
                AccelerometerInstruction = "Keep the controller still, verify that the vehicle is disarmed, then try again.";
                AccelerometerStep = "Failed";
            }
            else
            {
                AccelerometerStatus = "ArduPilot started the position wizard, but the start command ACK was not received.";
            }
        }
        finally
        {
            OnPropertyChanged(nameof(AccelerometerActive));
            NotifyCapabilities();
        }
    }

    public async Task CaptureAccelerometerAsync()
    {
        if (!CanCaptureAccelerometer || _requestedAccelPosition is not { } position) return;
        _accelPhase = AccelPhase.Capturing;
        _capturingAccelPosition = position;
        FindAccelPosition(position)?.Capturing();
        AccelerometerStatus = $"Capturing {AccelPositionName(position)}… keep the vehicle completely still.";
        AccelerometerInstruction = "Do not move the vehicle until ArduPilot requests the next orientation.";
        NotifyCapabilities();
        OnPropertyChanged(nameof(AccelerometerActive));
        try
        {
            await _service.CaptureAccelerometerPositionAsync(position);
        }
        catch (Exception error)
        {
            if (_accelPhase == AccelPhase.Capturing && _capturingAccelPosition == position)
            {
                _capturingAccelPosition = null;
                _accelPhase = AccelPhase.WaitingForPosition;
                FindAccelPosition(position)?.Requested();
                AccelerometerStatus = $"Position capture was not confirmed: {error.Message}";
                AccelerometerInstruction = "Keep this orientation still and press Capture position again.";
            }
            // If the controller already requested the next pose (or reported success), the
            // protocol state has advanced and is more authoritative than a missing ACK.
        }
        finally
        {
            OnPropertyChanged(nameof(AccelerometerActive));
            NotifyCapabilities();
        }
    }

    private void ServiceOnArmedStateChanged(bool armed) => Dispatcher.UIThread.Post(() =>
    {
        IsArmed = armed;
        OnPropertyChanged(nameof(SafetyStatus));
        if (armed && AnyCalibrationActive)
        {
            if (_compassPhase is CompassPhase.Starting or CompassPhase.Running or CompassPhase.AwaitingAcceptance)
                CompassStatus = "Vehicle became armed · ArduPilot calibration commands may be rejected.";
            if (AccelerometerActive)
                AccelerometerStatus = "Vehicle became armed · accelerometer calibration cannot continue safely.";
        }
    });

    private void ServiceOnCompassProgress(ReceivedMagCalProgress progress) => Dispatcher.UIThread.Post(() =>
    {
        if (_compassPhase is not (CompassPhase.Starting or CompassPhase.Running or CompassPhase.Failed)) return;
        _compassPhase = CompassPhase.Running;
        _expectedCompassMask |= progress.CalMask;
        var sensor = GetCompass(progress.CompassId);
        sensor.Apply(progress);
        CompassStatus = $"Compass calibration running · {sensor.Name} {sensor.Progress}%";
        CompassInstruction = "Rotate the vehicle slowly through orientations not yet covered.";
        NotifyCapabilities();
    });

    private void ServiceOnCompassReport(ReceivedMagCalReport report) => Dispatcher.UIThread.Post(() =>
    {
        if (_compassPhase is CompassPhase.Idle or CompassPhase.Cancelled) return;
        _expectedCompassMask |= report.CalMask;
        var sensor = GetCompass(report.CompassId);
        sensor.Apply(report);
        EvaluateCompassReports();
        NotifyCapabilities();
    });

    private void EvaluateCompassReports()
    {
        var expected = ExpectedCompassIds().ToArray();
        if (expected.Length == 0) expected = _compassById.Keys.OrderBy(value => value).ToArray();
        if (expected.Length == 0) return;

        var sensors = expected.Select(GetCompass).ToArray();
        if (sensors.Any(sensor => !sensor.HasReport)) return;

        if (sensors.All(sensor => sensor.IsSuccess && sensor.Saved))
        {
            _compassPhase = CompassPhase.Saved;
            CompassStatus = "Compass calibration complete and saved.";
            CompassInstruction = "The new compass offsets are stored on the controller.";
            return;
        }

        if (sensors.All(sensor => sensor.IsSuccess))
        {
            if (_compassPhase == CompassPhase.Saving)
            {
                CompassStatus = "Save command accepted · waiting for saved calibration report.";
                CompassInstruction = "ArduPilot has accepted the save command; waiting for MAG_CAL_REPORT to confirm persistence.";
                return;
            }
            _compassPhase = CompassPhase.AwaitingAcceptance;
            CompassStatus = "Compass fit succeeded · review the results, then accept and save.";
            CompassInstruction = "Calibration is not stored until you press Accept & save.";
            return;
        }

        if (sensors.Any(sensor => sensor.IsFailure))
        {
            _compassPhase = CompassPhase.Failed;
            var failures = string.Join(", ", sensors.Where(sensor => sensor.IsFailure).Select(sensor => $"{sensor.Name}: {sensor.Status}"));
            CompassStatus = $"Compass calibration failed · {failures}";
            CompassInstruction = "Move away from magnetic interference and start the calibration again.";
        }
    }

    private void ServiceOnAccelerometerPosition(uint position) => Dispatcher.UIThread.Post(() =>
    {
        if (_accelPhase == AccelPhase.Idle) return;

        if (position == ArduPilotCalibrationService.AccelPosSuccess)
        {
            if (_capturingAccelPosition is { } completed) FindAccelPosition(completed)?.Complete();
            _capturingAccelPosition = null;
            _requestedAccelPosition = null;
            _accelPhase = AccelPhase.Completed;
            AccelerometerStatus = "Accelerometer calibration completed successfully.";
            AccelerometerInstruction = "All six orientations were accepted by ArduPilot.";
            AccelerometerStep = "Complete";
            OnPropertyChanged(nameof(AccelerometerActive));
            NotifyCapabilities();
            return;
        }

        if (position == ArduPilotCalibrationService.AccelPosFailed)
        {
            _capturingAccelPosition = null;
            _requestedAccelPosition = null;
            _accelPhase = AccelPhase.Failed;
            AccelerometerStatus = "Accelerometer calibration failed.";
            AccelerometerInstruction = "Keep the controller still during each capture and restart the six-position calibration.";
            AccelerometerStep = "Failed";
            OnPropertyChanged(nameof(AccelerometerActive));
            NotifyCapabilities();
            return;
        }

        if (position is < 1 or > 6) return;
        if (_capturingAccelPosition is { } previous)
        {
            FindAccelPosition(previous)?.Complete();
            _capturingAccelPosition = null;
        }

        _requestedAccelPosition = position;
        _accelPhase = AccelPhase.WaitingForPosition;
        foreach (var item in AccelerometerPositions)
            if (item.Position == position) item.Requested();
        AccelerometerStatus = $"Place the vehicle: {AccelPositionName(position)}";
        AccelerometerInstruction = AccelInstruction(position);
        AccelerometerStep = $"{CompletedAccelCount() + 1} of 6 · {AccelPositionName(position)}";
        OnPropertyChanged(nameof(AccelerometerActive));
        NotifyCapabilities();
    });

    private void ServiceOnStatusText(ReceivedStatusText status) => Dispatcher.UIThread.Post(() =>
    {
        if (string.IsNullOrWhiteSpace(status.Text) || !AnyCalibrationActive) return;
        var text = status.Text.Trim();
        if (!text.Contains("cal", StringComparison.OrdinalIgnoreCase)
            && !text.Contains("accel", StringComparison.OrdinalIgnoreCase)
            && !text.Contains("compass", StringComparison.OrdinalIgnoreCase)
            && !text.Contains("disarm", StringComparison.OrdinalIgnoreCase)) return;

        if (_compassPhase is CompassPhase.Starting or CompassPhase.Running or CompassPhase.AwaitingAcceptance or CompassPhase.Saving)
            CompassStatus = text;
        if (AccelerometerActive)
            AccelerometerStatus = text;
    });

    private CompassCalibrationSensorViewModel GetCompass(byte id)
    {
        if (_compassById.TryGetValue(id, out var existing)) return existing;
        var sensor = new CompassCalibrationSensorViewModel(id);
        _compassById[id] = sensor;
        var insert = 0;
        while (insert < CompassSensors.Count && CompassSensors[insert].CompassId < id) insert++;
        CompassSensors.Insert(insert, sensor);
        OnPropertyChanged(nameof(CompassHasSensors));
        return sensor;
    }

    private IEnumerable<byte> ExpectedCompassIds()
    {
        for (byte id = 0; id < 8; id++)
            if ((_expectedCompassMask & (1 << id)) != 0)
                yield return id;
    }

    private AccelerometerPositionViewModel? FindAccelPosition(uint position) =>
        AccelerometerPositions.FirstOrDefault(item => item.Position == position);

    private int CompletedAccelCount() => AccelerometerPositions.Count(item => item.State == "Complete");

    public static string MagStatus(byte status) => status switch
    {
        0 => "Not started",
        1 => "Waiting to start",
        2 => "Running · step 1",
        3 => "Running · step 2",
        4 => "Fit successful",
        5 => "Failed",
        6 => "Failed · orientation",
        7 => "Failed · radius",
        8 => "Failed · offsets",
        9 => "Failed · diagonal scaling",
        10 => "Failed · residuals high",
        _ => $"Status {status}"
    };

    private static string AccelPositionName(uint position) => position switch
    {
        1 => "LEVEL",
        2 => "LEFT SIDE",
        3 => "RIGHT SIDE",
        4 => "NOSE DOWN",
        5 => "NOSE UP",
        6 => "BACK / UPSIDE DOWN",
        _ => "UNKNOWN"
    };

    private static string AccelInstruction(uint position) => position switch
    {
        1 => "Place the vehicle level on a stable surface. Do not hold it. When it is completely still, press Capture position.",
        2 => "Place the vehicle on its left side. Let it rest without movement, then press Capture position.",
        3 => "Place the vehicle on its right side. Let it rest without movement, then press Capture position.",
        4 => "Point the vehicle nose straight down and support it so it cannot move, then press Capture position.",
        5 => "Point the vehicle nose straight up and support it so it cannot move, then press Capture position.",
        6 => "Place the vehicle on its back / upside down. Let it rest without movement, then press Capture position.",
        _ => "Follow the orientation requested by ArduPilot."
    };

    private void NotifyCapabilities()
    {
        foreach (var property in new[]
                 {
                     nameof(CanEditCompassFitness), nameof(CanStartCompass), nameof(CanAcceptCompass), nameof(CanCancelCompass),
                     nameof(CanStartAccelerometer), nameof(CanCaptureAccelerometer), nameof(SafetyStatus)
                 })
            OnPropertyChanged(property);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _service.ArmedStateChanged -= ServiceOnArmedStateChanged;
        _service.CompassProgressReceived -= ServiceOnCompassProgress;
        _service.CompassReportReceived -= ServiceOnCompassReport;
        _service.AccelerometerPositionRequested -= ServiceOnAccelerometerPosition;
        _service.StatusTextReceived -= ServiceOnStatusText;
    }
}
