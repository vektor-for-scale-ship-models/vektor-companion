namespace Vektor.Desktop.Services;

/// <summary>
/// Protocol-only implementation of the two interactive ArduPilot calibration flows used by Vektor.
/// It owns no transport and never opens a MAVLink connection; every command and packet travels through
/// the already-active <see cref="MavlinkConnection"/>.
/// </summary>
public sealed class ArduPilotCalibrationService : IDisposable
{
    public const ushort MavCmdPreflightCalibration = 241;
    public const ushort MavCmdDoStartMagCal = 42424;
    public const ushort MavCmdDoAcceptMagCal = 42425;
    public const ushort MavCmdDoCancelMagCal = 42426;
    public const ushort MavCmdAccelCalVehiclePos = 42429;

    public const uint AccelPosLevel = 1;
    public const uint AccelPosLeft = 2;
    public const uint AccelPosRight = 3;
    public const uint AccelPosNoseDown = 4;
    public const uint AccelPosNoseUp = 5;
    public const uint AccelPosBack = 6;
    public const uint AccelPosSuccess = 16_777_215;
    public const uint AccelPosFailed = 16_777_216;

    private const byte MavResultAccepted = 0;
    private const byte MavResultInProgress = 5;
    private const byte MavModeFlagSafetyArmed = 128;
    private const byte MavDataStreamExtra3 = 12;

    private readonly MavlinkConnection _connection;
    private readonly MavlinkParameterService? _parameters;
    public const string CompassFitnessParameter = "COMPASS_CAL_FIT";
    public double? CompassFitness => _parameters is not null && _parameters.TryGet(CompassFitnessParameter, out var parameter)
        && double.IsFinite(parameter.Value) ? parameter.Value : null;
    private bool _isArmed;
    private bool _disposed;

    public ArduPilotCalibrationService(MavlinkConnection connection, MavlinkParameterService? parameters = null)
    {
        _connection = connection;
        _parameters = parameters;
        _connection.HeartbeatReceived += OnHeartbeat;
        _connection.MagCalProgressReceived += OnMagCalProgress;
        _connection.MagCalReportReceived += OnMagCalReport;
        _connection.CommandLongReceived += OnCommandLong;
        _connection.StatusTextReceived += OnStatusText;
    }

    public bool IsArmed => _isArmed;

    public event Action<bool>? ArmedStateChanged;
    public event Action<ReceivedMagCalProgress>? CompassProgressReceived;
    public event Action<ReceivedMagCalReport>? CompassReportReceived;
    public event Action<uint>? AccelerometerPositionRequested;
    public event Action<ReceivedStatusText>? StatusTextReceived;

    /// <summary>
    /// Starts ArduPilot's onboard compass calibration for all enabled compasses.
    /// Automatic retry, autosave and autoreboot are disabled so the user can inspect
    /// the fit before explicitly accepting it in the UI.
    /// </summary>
    public async Task StartCompassCalibrationAsync(double? fitness = null)
    {
        EnsureDisarmed();
        if (fitness is { } threshold)
        {
            if (!double.IsFinite(threshold) || threshold <= 0)
                throw new ArgumentOutOfRangeException(nameof(fitness), "Fitness threshold must be positive.");
            if (_parameters is null)
                throw new InvalidOperationException("Compass fitness parameters are unavailable.");
            if (CompassFitness != threshold)
            {
                var confirmed = await _parameters.WriteAsync(CompassFitnessParameter, threshold);
                if (Math.Abs(confirmed.Value - threshold) > Math.Max(0.0001, Math.Abs(threshold) * 0.000001))
                    throw new InvalidOperationException("The vehicle did not confirm the requested fitness threshold.");
            }
            EnsureDisarmed();
        }

        // ArduPilot publishes MAG_CAL_PROGRESS and MAG_CAL_REPORT in EXTRA3. Requesting the
        // stream here avoids a calibration that is running correctly on the FC but appears frozen
        // in the GCS because EXTRA3 had previously been disabled.
        await _connection.RequestDataStreamAsync(MavDataStreamExtra3, 5);
        var ack = await _connection.SendCommandLongAsync(
            MavCmdDoStartMagCal,
            param1: 0,       // all compasses
            param2: 0,       // stop on failure so the user can inspect the result before retrying
            param3: 0,       // do not autosave; explicit Accept below
            param4: 0,       // no start delay
            param5: 0,       // no automatic reboot
            timeout: TimeSpan.FromMilliseconds(1200),
            retries: 1,
            returnOnInProgress: true);
        EnsureAccepted(ack, "start compass calibration");
    }

    public async Task AcceptCompassCalibrationAsync()
    {
        EnsureDisarmed();
        var ack = await _connection.SendCommandLongAsync(
            MavCmdDoAcceptMagCal,
            param1: 0,
            timeout: TimeSpan.FromMilliseconds(1200),
            retries: 1,
            returnOnInProgress: true);
        EnsureAccepted(ack, "save compass calibration");
    }

    public async Task CancelCompassCalibrationAsync()
    {
        var ack = await _connection.SendCommandLongAsync(
            MavCmdDoCancelMagCal,
            param1: 0,
            timeout: TimeSpan.FromMilliseconds(1200),
            retries: 1,
            returnOnInProgress: true);
        EnsureAccepted(ack, "cancel compass calibration");
    }

    /// <summary>Starts ArduPilot's full interactive six-position accelerometer calibration.</summary>
    public async Task StartAccelerometerCalibrationAsync()
    {
        EnsureDisarmed();
        var ack = await _connection.SendCommandLongAsync(
            MavCmdPreflightCalibration,
            param5: 1,
            // ArduPilot performs an internal gyro calibration before it ACKs/starts the
            // six-position wizard, so allow the firmware's documented long calibration delay.
            timeout: TimeSpan.FromSeconds(35),
            retries: 0,
            returnOnInProgress: true);
        EnsureAccepted(ack, "start accelerometer calibration");
    }

    /// <summary>
    /// Confirms to ArduPilot that the requested six-position pose is ready to be sampled.
    /// </summary>
    public async Task CaptureAccelerometerPositionAsync(uint position)
    {
        if (position is < AccelPosLevel or > AccelPosBack)
            throw new ArgumentOutOfRangeException(nameof(position));
        EnsureDisarmed();
        var ack = await _connection.SendCommandLongAsync(
            MavCmdAccelCalVehiclePos,
            param1: position,
            timeout: TimeSpan.FromMilliseconds(2000),
            // Do not retransmit an interactive pose acknowledgement: if the first command
            // was accepted but its ACK was lost, a duplicate can arrive after ArduPilot has
            // already advanced to the next requested pose.
            retries: 0,
            returnOnInProgress: true);
        EnsureAccepted(ack, "capture accelerometer position");
    }

    private void OnHeartbeat(DeviceHeartbeat heartbeat)
    {
        var armed = (heartbeat.BaseMode & MavModeFlagSafetyArmed) != 0;
        if (_isArmed == armed) return;
        _isArmed = armed;
        ArmedStateChanged?.Invoke(armed);
    }

    private void OnMagCalProgress(ReceivedMagCalProgress progress) => CompassProgressReceived?.Invoke(progress);
    private void OnMagCalReport(ReceivedMagCalReport report) => CompassReportReceived?.Invoke(report);
    private void OnStatusText(ReceivedStatusText status) => StatusTextReceived?.Invoke(status);

    private void OnCommandLong(ReceivedCommandLong command)
    {
        if (command.Command != MavCmdAccelCalVehiclePos) return;
        // The enum deliberately uses values at the edge of exact IEEE-754 integer precision.
        // They are exactly representable and ArduPilot sends them through COMMAND_LONG param1.
        var rounded = MathF.Round(command.Param1);
        if (!float.IsFinite(rounded) || rounded < 0 || rounded > uint.MaxValue) return;
        AccelerometerPositionRequested?.Invoke((uint)rounded);
    }

    private void EnsureDisarmed()
    {
        if (_isArmed)
            throw new InvalidOperationException("Disarm the vehicle before starting calibration.");
    }

    private static void EnsureAccepted(ReceivedCommandAck ack, string operation)
    {
        if (ack.Result is MavResultAccepted or MavResultInProgress) return;
        throw new InvalidOperationException($"ArduPilot rejected {operation}: {ResultName(ack.Result)}.");
    }

    private static string ResultName(byte result) => result switch
    {
        0 => "accepted",
        1 => "temporarily rejected",
        2 => "denied",
        3 => "unsupported",
        4 => "failed",
        5 => "in progress",
        6 => "cancelled",
        7 => "COMMAND_LONG required",
        8 => "COMMAND_INT required",
        _ => $"MAV_RESULT {result}"
    };

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _connection.HeartbeatReceived -= OnHeartbeat;
        _connection.MagCalProgressReceived -= OnMagCalProgress;
        _connection.MagCalReportReceived -= OnMagCalReport;
        _connection.CommandLongReceived -= OnCommandLong;
        _connection.StatusTextReceived -= OnStatusText;
    }
}
