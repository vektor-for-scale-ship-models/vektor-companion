using System.Collections.ObjectModel;
using Avalonia.Media;
using Avalonia.Threading;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

public sealed class HardwareChannelViewModel : ViewModelBase
{
    private string _value = "—";
    private string _state = "No data";
    private int _pulseBarValue = 1000;
    private string _alias = string.Empty;
    private string _aliasDraft = string.Empty;
    private bool _isAliasEditing;
    private ushort _rawValue;
    private bool _active;
    private string _signalDisplayMode = SignalValueFormatter.Microseconds;

    public HardwareChannelViewModel(int number, string label)
    {
        Number = number;
        Label = label;
    }

    public int Number { get; }
    public string Label { get; }
    public string EndpointKey => $"RC{Number}";
    public string Alias { get => _alias; private set { if (SetField(ref _alias, value)) OnPropertyChanged(nameof(DisplayLabel)); } }
    public string DisplayLabel => string.IsNullOrWhiteSpace(Alias) ? Label : $"{Label} ({Alias})";
    public string AliasDraft { get => _aliasDraft; set => SetField(ref _aliasDraft, value); }
    public bool IsAliasEditing { get => _isAliasEditing; private set { if (SetField(ref _isAliasEditing, value)) OnPropertyChanged(nameof(IsAliasDisplayVisible)); } }
    public bool IsAliasDisplayVisible => !IsAliasEditing;

    public void BeginAliasEdit() { AliasDraft = Alias; IsAliasEditing = true; }
    public void CancelAliasEdit() { AliasDraft = Alias; IsAliasEditing = false; }
    public void EndAliasEdit() => IsAliasEditing = false;
    public void SetAlias(string? alias) { Alias = ApplicationSettingsStore.NormalizeEndpointAlias(alias); AliasDraft = Alias; }
    public string Value { get => _value; private set => SetField(ref _value, value); }
    public string State { get => _state; private set => SetField(ref _state, value); }
    public int PulseBarValue { get => _pulseBarValue; private set => SetField(ref _pulseBarValue, value); }

    public void Set(ushort value, bool active, string unit = "µs")
    {
        _rawValue = value;
        _active = active;
        UpdateDisplayedValue();
        State = active ? "Active" : "Unused";
        PulseBarValue = active ? Math.Clamp((int)value, 1000, 2000) : 1000;
    }

    public void SetSignalDisplayMode(string mode)
    {
        _signalDisplayMode = SignalValueFormatter.NormalizeMode(mode);
        UpdateDisplayedValue();
    }

    private void UpdateDisplayedValue() =>
        Value = _active ? SignalValueFormatter.Format(_rawValue, _signalDisplayMode) : "—";

    public void Clear()
    {
        _rawValue = 0;
        _active = false;
        Value = "—";
        State = "No data";
        PulseBarValue = 1000;
    }
}

public sealed record HardwareStatusRow(string Time, string Severity, string Text);
public sealed record SensorStatusRow(string Sensor, bool IsPresent, bool IsEnabled, bool IsHealthy)
{
    public string Present => IsPresent ? "●  Yes" : "○  No";
    public string Enabled => IsEnabled ? "●  Yes" : "○  No";
    public string Healthy => IsHealthy ? "●  Yes" : "●  No";
    public IBrush PresentBrush => IsPresent ? Brushes.SeaGreen : Brushes.Gray;
    public IBrush EnabledBrush => IsEnabled ? Brushes.SeaGreen : Brushes.Gray;
    public IBrush HealthyBrush => IsHealthy ? Brushes.SeaGreen : Brushes.IndianRed;
}

public sealed record HardwareBusDeviceRow(string Device, string Model, string Bus, string Address, string DeviceType, string Source);
public sealed record EkfFlagRow(string Check, string Status);

public sealed class ImuAxisRow(string sensor, string units) : ViewModelBase
{
    public string Sensor { get; } = sensor;
    public string Units { get; } = units;
    public string X { get; private set; } = "—";
    public string Y { get; private set; } = "—";
    public string Z { get; private set; } = "—";
    public void Set(short x, short y, short z)
    {
        X = x.ToString(); Y = y.ToString(); Z = z.ToString(); Notify();
    }
    public void Clear() { X = Y = Z = "—"; Notify(); }
    private void Notify() { OnPropertyChanged(nameof(X)); OnPropertyChanged(nameof(Y)); OnPropertyChanged(nameof(Z)); }
}

public sealed partial class HardwareViewModel : ViewModelBase
{
    public MavlinkInspectorViewModel Mavlink { get; } = new();
    public HardwareEnergyViewModel Energy { get; } = new();
    public RpmViewModel Rpm { get; } = new();
    public CanExplorerViewModel CanExplorer { get; }
    public SerialPortManagerViewModel SerialManager { get; } = new();
    public HardwareTelemetryViewModel Telemetry { get; }
    public FirmwareViewModel FirmwareUpdater { get; } = new();
    public CalibrationViewModel Calibration { get; }
    public StorageBrowserViewModel Storage { get; }
    public ImuTrendHistory ImuTrends { get; } = new();
    public ObservableCollection<ImuAxisRow> ImuAxes { get; } = [new("Accelerometer", "mg"), new("Gyroscope", "mrad/s"), new("Magnetometer", "mG")];
    private bool _showImuTrends;
    private string _signalDisplayMode = SignalValueFormatter.Microseconds;
    private bool _haveAttitude;
    private bool _hasMagnetometer;
    private int _imuTrendWindow = 10;
    private string _imuLastUpdate = "No IMU data received";
    public bool ShowImuTrends
    {
        get => _showImuTrends;
        set { if (SetField(ref _showImuTrends, value)) { ImuTrends.Clear(); OnPropertyChanged(nameof(ImuTrendsPaused)); OnPropertyChanged(nameof(ImuTrendsPauseLabel)); } }
    }
    public string SignalDisplayMode
    {
        get => _signalDisplayMode;
        set
        {
            var normalized = SignalValueFormatter.NormalizeMode(value);
            if (!SetField(ref _signalDisplayMode, normalized)) return;
            foreach (var channel in RcChannels) channel.SetSignalDisplayMode(normalized);
            foreach (var output in PwmOutputs) output.SetSignalDisplayMode(normalized);
        }
    }

    public bool HasMagnetometer { get => _hasMagnetometer; private set => SetField(ref _hasMagnetometer, value); }
    public int[] ImuTrendWindows { get; } = [5, 10, 30];
    public int ImuTrendWindow { get => _imuTrendWindow; set => SetField(ref _imuTrendWindow, value is 5 or 10 or 30 ? value : 10); }
    public bool ImuTrendsPaused
    {
        get => ImuTrends.IsPaused;
        set { ImuTrends.IsPaused = value; OnPropertyChanged(nameof(ImuTrendsPaused)); OnPropertyChanged(nameof(ImuTrendsPauseLabel)); }
    }
    public string ImuTrendsPauseLabel => ImuTrendsPaused ? "Resume trends" : "Pause trends";
    public string ImuLastUpdate { get => _imuLastUpdate; private set => SetField(ref _imuLastUpdate, value); }
    public string RollValue => _haveAttitude ? $"{RollDegrees:F1}°" : "—";
    public string PitchValue => _haveAttitude ? $"{PitchDegrees:F1}°" : "—";
    public string YawValue => _haveAttitude ? $"{YawDegrees:F1}°" : "—";
    public string YawDirection
    {
        get
        {
            if (!_haveAttitude || !double.IsFinite(YawDegrees)) return "—";
            var heading = (YawDegrees % 360 + 360) % 360;
            return new[] { "N", "NE", "E", "SE", "S", "SW", "W", "NW" }[(int)Math.Floor((heading + 22.5) / 45) % 8];
        }
    }
    public string RollRateValue { get; private set; } = "—";
    public string PitchRateValue { get; private set; } = "—";
    public string YawRateValue { get; private set; } = "—";
    private void NotifyAttitudeValues()
    {
        foreach (var name in new[] { nameof(RollValue), nameof(PitchValue), nameof(YawValue), nameof(YawDirection), nameof(RollRateValue), nameof(PitchRateValue), nameof(YawRateValue) }) OnPropertyChanged(name);
    }
    private sealed record HardwareIdentityValue(
        string Parameter, string Role, int Instance, ArduPilotDeviceCategory Category, DecodedArduPilotDeviceId Device);

    private readonly Dictionary<string, HardwareIdentityValue> _hardwareIdentities = new(StringComparer.Ordinal);
    private bool _hardwareIdentityRequestFinished;
    private int _selectedCategoryIndex;
    private string _device = "Waiting for heartbeat";
    private string _identity = "System — / Component —";
    private string _protocol = "MAVLink —";
    private string _firmware = "—";
    private string _board = "—";
    private string _capabilities = "—";
    private string _systemState = "—";
    private string _systemLoad = "—";
    private string _battery = "—";
    private string _communications = "—";
    private string _packetRate = "RX — pkt/s · TX — pkt/s";
    private string _linkThroughput = "RX — kB/s · TX — kB/s";
    private string _linkIntegrity = "CRC — · sequence gaps —";
    private string _linkTotals = "RX — packets · TX — packets";
    private string _messageRates = "ATT — · IMU — · RC — · PWM — · GPS —";
    private string _attitudeMessageRate = "— Hz";
    private string _imuMessageRate = "— Hz";
    private string _rcMessageRate = "— Hz";
    private string _pwmMessageRate = "— Hz";
    private string _gpsMessageRate = "— Hz";
    private string _globalPositionMessageRate = "— Hz";
    private string _ekfMessageRate = "— Hz";
    private string _overviewHealth = "Waiting for heartbeat";
    private IBrush _overviewHealthBrush = Brushes.Gray;
    private bool _overviewHasHeartbeat;
    private string _imuStatus = "Waiting for RAW_IMU";
    private string _accelerometer = "—";
    private string _gyroscope = "—";
    private string _magnetometer = "—";
    private string _temperature = "—";
    private string _attitude = "Waiting for ATTITUDE";
    private string _angularRates = "—";
    private string _attitudeRate = "ATTITUDE — Hz";
    private string _imuRate = "RAW_IMU — Hz";
    private double _rollDegrees;
    private double _pitchDegrees;
    private double _yawDegrees;
    private string _rollDisplay = "0.0° roll";
    private string _pitchDisplay = "0.0° pitch";
    private string _yawDisplay = "0.0° yaw";
    private string _gpsStatus = "Waiting for GPS_RAW_INT";
    private string _gpsPosition = "—";
    private string _gpsMotion = "—";
    private string _gpsAccuracy = "—";
    private string _gpsFix = "—";
    private string _gpsSatellites = "—";
    private string _gpsLatitude = "—";
    private string _gpsLongitude = "—";
    private string _gpsAltitudeMsl = "—";
    private string _gpsAltitudeEllipsoid = "—";
    private string _gpsGroundSpeed = "—";
    private string _gpsCourseOverGround = "—";
    private string _gpsHdop = "—";
    private string _gpsVdop = "—";
    private string _gpsHorizontalAccuracy = "—";
    private string _gpsVerticalAccuracy = "—";
    private string _gpsSpeedAccuracy = "—";
    private string _gpsHeadingAccuracy = "—";
    private string _gpsYaw = "—";
    private string _gpsTimestamp = "—";
    private string _navEstimateStatus = "Waiting for GLOBAL_POSITION_INT";
    private string _navLatitude = "—";
    private string _navLongitude = "—";
    private string _navAltitudeMsl = "—";
    private string _navRelativeAltitude = "—";
    private string _navVelocityNorth = "—";
    private string _navVelocityEast = "—";
    private string _navVelocityDown = "—";
    private string _navGroundSpeed = "—";
    private string _navHeading = "—";
    private string _rcSummary = "Waiting for RC_CHANNELS";
    private string _rcProtocol = "";
    private bool _hasRcProtocol;
    private string _pwmSummary = "Waiting for SERVO_OUTPUT_RAW";
    private bool _canReboot;
    private bool _vehicleReady;
    private bool _serialConfigurationAvailable;
    private bool _configurationEditingEnabled = true;
    private bool _isRebooting;
    private bool _rebootConfirmationArmed;
    private string _rebootButtonText = "Reboot Vektor";
    private string _rebootStatus = "Reboot is available when the vehicle parameter snapshot is ready.";
    private string _hardwareIdentitySummary = "Waiting for ArduPilot sensor device IDs…";
    private string _statusTextSummary = "No STATUSTEXT received since connection. Startup messages are not replayed by MAVLink.";
    private bool _haveArduPilotEkfStatus;
    private string _ekfSource = "Waiting for EKF status";
    private string _ekfOverall = "No estimator status received";
    private string _ekfMetricTitle = "EKF variance / innovation";
    private string _ekfVelocity = "—";
    private string _ekfHorizontalPosition = "—";
    private string _ekfVerticalPosition = "—";
    private string _ekfCompass = "—";
    private string _ekfTerrain = "—";
    private string _ekfAirspeed = "—";
    private string _ekfHorizontalAccuracy = "—";
    private string _ekfVerticalAccuracy = "—";
    private double _ekfVelocityBar;
    private double _ekfHorizontalPositionBar;
    private double _ekfVerticalPositionBar;
    private double _ekfCompassBar;
    private double _ekfTerrainBar;
    private double _ekfAirspeedBar;

    public HardwareViewModel(CalibrationViewModel calibration, StorageBrowserViewModel storage, CanExplorerViewModel canExplorer)
    {
        CanExplorer = canExplorer;
        Calibration = calibration;
        Storage = storage;
        Telemetry = new HardwareTelemetryViewModel(SerialManager);
        Vektor.Desktop.Localization.UiLanguage.Changed += (_, _) =>
        {
            OnPropertyChanged(nameof(PhysicalPwmSummary));
            foreach (var output in PwmOutputs) output.RefreshPhysicalHint();
        };
        SerialManager.StateChanged += () => SerialStateChanged?.Invoke();
        for (var i = 1; i <= 18; i++) RcChannels.Add(new HardwareChannelViewModel(i, $"RC{i}"));
        // PWM output rows are owned by the parameter editor and assigned by MainWindowViewModel.
    }

    public int SelectedCategoryIndex { get => _selectedCategoryIndex; set => SetField(ref _selectedCategoryIndex, value); }
    public string Device { get => _device; private set => SetField(ref _device, value); }
    public string Identity { get => _identity; private set => SetField(ref _identity, value); }
    public string Protocol { get => _protocol; private set => SetField(ref _protocol, value); }
    public string Firmware { get => _firmware; private set => SetField(ref _firmware, value); }
    public string Board { get => _board; private set => SetField(ref _board, value); }
    public string Capabilities { get => _capabilities; private set => SetField(ref _capabilities, value); }
    public string SystemState { get => _systemState; private set => SetField(ref _systemState, value); }
    public string SystemLoad { get => _systemLoad; private set => SetField(ref _systemLoad, value); }
    public string Battery { get => _battery; private set => SetField(ref _battery, value); }
    public string Communications { get => _communications; private set => SetField(ref _communications, value); }
    public string PacketRate { get => _packetRate; private set => SetField(ref _packetRate, value); }
    public string LinkThroughput { get => _linkThroughput; private set => SetField(ref _linkThroughput, value); }
    public string LinkIntegrity { get => _linkIntegrity; private set => SetField(ref _linkIntegrity, value); }
    public string LinkTotals { get => _linkTotals; private set => SetField(ref _linkTotals, value); }
    public string MessageRates { get => _messageRates; private set => SetField(ref _messageRates, value); }
    public string AttitudeMessageRate { get => _attitudeMessageRate; private set => SetField(ref _attitudeMessageRate, value); }
    public string ImuMessageRate { get => _imuMessageRate; private set => SetField(ref _imuMessageRate, value); }
    public string RcMessageRate { get => _rcMessageRate; private set => SetField(ref _rcMessageRate, value); }
    public string PwmMessageRate { get => _pwmMessageRate; private set => SetField(ref _pwmMessageRate, value); }
    public string GpsMessageRate { get => _gpsMessageRate; private set => SetField(ref _gpsMessageRate, value); }
    public string GlobalPositionMessageRate { get => _globalPositionMessageRate; private set => SetField(ref _globalPositionMessageRate, value); }
    public string EkfMessageRate { get => _ekfMessageRate; private set => SetField(ref _ekfMessageRate, value); }
    public string OverviewHealth { get => _overviewHealth; private set => SetField(ref _overviewHealth, value); }
    public IBrush OverviewHealthBrush { get => _overviewHealthBrush; private set => SetField(ref _overviewHealthBrush, value); }
    public string ImuStatus { get => _imuStatus; private set => SetField(ref _imuStatus, value); }
    public string Accelerometer { get => _accelerometer; private set => SetField(ref _accelerometer, value); }
    public string Gyroscope { get => _gyroscope; private set => SetField(ref _gyroscope, value); }
    public string Magnetometer { get => _magnetometer; private set => SetField(ref _magnetometer, value); }
    public string Temperature { get => _temperature; private set => SetField(ref _temperature, value); }
    public string Attitude { get => _attitude; private set => SetField(ref _attitude, value); }
    public string AngularRates { get => _angularRates; private set => SetField(ref _angularRates, value); }
    public string AttitudeRate { get => _attitudeRate; private set => SetField(ref _attitudeRate, value); }
    public string ImuRate { get => _imuRate; private set => SetField(ref _imuRate, value); }
    public double RollDegrees { get => _rollDegrees; private set => SetField(ref _rollDegrees, value); }
    public double PitchDegrees { get => _pitchDegrees; private set => SetField(ref _pitchDegrees, value); }
    public double YawDegrees { get => _yawDegrees; private set => SetField(ref _yawDegrees, value); }
    public string RollDisplay { get => _rollDisplay; private set => SetField(ref _rollDisplay, value); }
    public string PitchDisplay { get => _pitchDisplay; private set => SetField(ref _pitchDisplay, value); }
    public string YawDisplay { get => _yawDisplay; private set => SetField(ref _yawDisplay, value); }
    public string GpsStatus { get => _gpsStatus; private set => SetField(ref _gpsStatus, value); }
    public string GpsPosition { get => _gpsPosition; private set => SetField(ref _gpsPosition, value); }
    public string GpsMotion { get => _gpsMotion; private set => SetField(ref _gpsMotion, value); }
    public string GpsAccuracy { get => _gpsAccuracy; private set => SetField(ref _gpsAccuracy, value); }
    public string GpsFix { get => _gpsFix; private set => SetField(ref _gpsFix, value); }
    public string GpsSatellites { get => _gpsSatellites; private set => SetField(ref _gpsSatellites, value); }
    public string GpsLatitude { get => _gpsLatitude; private set => SetField(ref _gpsLatitude, value); }
    public string GpsLongitude { get => _gpsLongitude; private set => SetField(ref _gpsLongitude, value); }
    public string GpsAltitudeMsl { get => _gpsAltitudeMsl; private set => SetField(ref _gpsAltitudeMsl, value); }
    public string GpsAltitudeEllipsoid { get => _gpsAltitudeEllipsoid; private set => SetField(ref _gpsAltitudeEllipsoid, value); }
    public string GpsGroundSpeed { get => _gpsGroundSpeed; private set => SetField(ref _gpsGroundSpeed, value); }
    public string GpsCourseOverGround { get => _gpsCourseOverGround; private set => SetField(ref _gpsCourseOverGround, value); }
    public string GpsHdop { get => _gpsHdop; private set => SetField(ref _gpsHdop, value); }
    public string GpsVdop { get => _gpsVdop; private set => SetField(ref _gpsVdop, value); }
    public string GpsHorizontalAccuracy { get => _gpsHorizontalAccuracy; private set => SetField(ref _gpsHorizontalAccuracy, value); }
    public string GpsVerticalAccuracy { get => _gpsVerticalAccuracy; private set => SetField(ref _gpsVerticalAccuracy, value); }
    public string GpsSpeedAccuracy { get => _gpsSpeedAccuracy; private set => SetField(ref _gpsSpeedAccuracy, value); }
    public string GpsHeadingAccuracy { get => _gpsHeadingAccuracy; private set => SetField(ref _gpsHeadingAccuracy, value); }
    public string GpsYaw { get => _gpsYaw; private set => SetField(ref _gpsYaw, value); }
    public string GpsTimestamp { get => _gpsTimestamp; private set => SetField(ref _gpsTimestamp, value); }
    public string NavEstimateStatus { get => _navEstimateStatus; private set => SetField(ref _navEstimateStatus, value); }
    public string NavLatitude { get => _navLatitude; private set => SetField(ref _navLatitude, value); }
    public string NavLongitude { get => _navLongitude; private set => SetField(ref _navLongitude, value); }
    public string NavAltitudeMsl { get => _navAltitudeMsl; private set => SetField(ref _navAltitudeMsl, value); }
    public string NavRelativeAltitude { get => _navRelativeAltitude; private set => SetField(ref _navRelativeAltitude, value); }
    public string NavVelocityNorth { get => _navVelocityNorth; private set => SetField(ref _navVelocityNorth, value); }
    public string NavVelocityEast { get => _navVelocityEast; private set => SetField(ref _navVelocityEast, value); }
    public string NavVelocityDown { get => _navVelocityDown; private set => SetField(ref _navVelocityDown, value); }
    public string NavGroundSpeed { get => _navGroundSpeed; private set => SetField(ref _navGroundSpeed, value); }
    public string NavHeading { get => _navHeading; private set => SetField(ref _navHeading, value); }
    public string RcSummary { get => _rcSummary; private set => SetField(ref _rcSummary, value); }
    public string RcProtocol { get => _rcProtocol; private set => SetField(ref _rcProtocol, value); }
    public bool HasRcProtocol { get => _hasRcProtocol; private set => SetField(ref _hasRcProtocol, value); }
    public string PwmSummary { get => _pwmSummary; private set => SetField(ref _pwmSummary, value); }
    public bool CanReboot { get => _canReboot && !_isRebooting; private set { if (SetField(ref _canReboot, value)) OnPropertyChanged(nameof(CanReboot)); } }
    public bool IsRebooting { get => _isRebooting; private set { if (SetField(ref _isRebooting, value)) OnPropertyChanged(nameof(CanReboot)); } }
    public string RebootButtonText { get => _rebootButtonText; private set => SetField(ref _rebootButtonText, value); }
    public string RebootStatus { get => _rebootStatus; private set => SetField(ref _rebootStatus, value); }
    public string HardwareIdentitySummary { get => _hardwareIdentitySummary; private set => SetField(ref _hardwareIdentitySummary, value); }
    public string StatusTextSummary { get => _statusTextSummary; private set => SetField(ref _statusTextSummary, value); }
    public string EkfSource { get => _ekfSource; private set => SetField(ref _ekfSource, value); }
    public string EkfOverall { get => _ekfOverall; private set => SetField(ref _ekfOverall, value); }
    public string EkfMetricTitle { get => _ekfMetricTitle; private set => SetField(ref _ekfMetricTitle, value); }
    public string EkfVelocity { get => _ekfVelocity; private set => SetField(ref _ekfVelocity, value); }
    public string EkfHorizontalPosition { get => _ekfHorizontalPosition; private set => SetField(ref _ekfHorizontalPosition, value); }
    public string EkfVerticalPosition { get => _ekfVerticalPosition; private set => SetField(ref _ekfVerticalPosition, value); }
    public string EkfCompass { get => _ekfCompass; private set => SetField(ref _ekfCompass, value); }
    public string EkfTerrain { get => _ekfTerrain; private set => SetField(ref _ekfTerrain, value); }
    public string EkfAirspeed { get => _ekfAirspeed; private set => SetField(ref _ekfAirspeed, value); }
    public string EkfHorizontalAccuracy { get => _ekfHorizontalAccuracy; private set => SetField(ref _ekfHorizontalAccuracy, value); }
    public string EkfVerticalAccuracy { get => _ekfVerticalAccuracy; private set => SetField(ref _ekfVerticalAccuracy, value); }
    public double EkfVelocityBar { get => _ekfVelocityBar; private set => SetField(ref _ekfVelocityBar, value); }
    public double EkfHorizontalPositionBar { get => _ekfHorizontalPositionBar; private set => SetField(ref _ekfHorizontalPositionBar, value); }
    public double EkfVerticalPositionBar { get => _ekfVerticalPositionBar; private set => SetField(ref _ekfVerticalPositionBar, value); }
    public double EkfCompassBar { get => _ekfCompassBar; private set => SetField(ref _ekfCompassBar, value); }
    public double EkfTerrainBar { get => _ekfTerrainBar; private set => SetField(ref _ekfTerrainBar, value); }
    public double EkfAirspeedBar { get => _ekfAirspeedBar; private set => SetField(ref _ekfAirspeedBar, value); }

    public ObservableCollection<HardwareChannelViewModel> RcChannels { get; } = [];
    public Func<SerialPortViewModel, Task>? SerialApplyRequested { get; set; }
    public Func<Task>? RebootRequested { get; set; }
    public event Action? SerialStateChanged;
    public ObservableCollection<PwmOutputViewModel> PwmOutputs { get; } = [];
    private int? _physicalPwmCount;
    public bool HasPhysicalPwmCount => _physicalPwmCount.HasValue;
    public string PhysicalPwmSummary => _physicalPwmCount is int count
        ? string.Format(Vektor.Desktop.Localization.UiLanguage.Text("{0} physical PWM ports · others logical"), count)
        : Vektor.Desktop.Localization.UiLanguage.Text("Physical PWM count not reported");

    public void SetPhysicalPwmCount(int? count)
    {
        if (_physicalPwmCount == count) return;
        _physicalPwmCount = count;
        OnPropertyChanged(nameof(HasPhysicalPwmCount));
        OnPropertyChanged(nameof(PhysicalPwmSummary));
    }
    public event Action<string, string, string>? EndpointAliasChanged;

    public void ApplyEndpointAliases(IReadOnlyDictionary<string, string> aliases)
    {
        foreach (var channel in RcChannels)
            channel.SetAlias(aliases.TryGetValue(channel.EndpointKey, out var alias) ? alias : string.Empty);
        foreach (var output in PwmOutputs)
            output.SetAlias(aliases.TryGetValue(output.EndpointKey, out var alias) ? alias : string.Empty);
    }

    public void SetEndpointAlias(string endpointKey, string? alias)
    {
        var normalized = ApplicationSettingsStore.NormalizeEndpointAlias(alias);
        if (endpointKey.StartsWith("RC", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(endpointKey.AsSpan(2), out var rc) && rc is >= 1 and <= 18)
        {
            var row = RcChannels[rc - 1];
            var previous = row.Alias;
            row.SetAlias(normalized);
            row.EndAliasEdit();
            if (!string.Equals(previous, row.Alias, StringComparison.Ordinal))
                EndpointAliasChanged?.Invoke(row.EndpointKey, previous, row.Alias);
            return;
        }

        if (endpointKey.StartsWith("PWM", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(endpointKey.AsSpan(3), out var pwm) && pwm is >= 1 and <= 32)
        {
            var row = PwmOutputs.FirstOrDefault(output => output.Number == pwm);
            if (row is null) return;
            var previous = row.Alias;
            row.SetAlias(normalized);
            row.EndAliasEdit();
            if (!string.Equals(previous, row.Alias, StringComparison.Ordinal))
                EndpointAliasChanged?.Invoke(row.EndpointKey, previous, row.Alias);
        }
    }
    public ObservableCollection<HardwareStatusRow> StatusMessages { get; } = [];
    public ObservableCollection<SensorStatusRow> Sensors { get; } = [];
    public ObservableCollection<HardwareBusDeviceRow> BusDevices { get; } = [];
    public ObservableCollection<EkfFlagRow> EkfFlags { get; } = [];

    public void Receive(DeviceHeartbeat heartbeat)
    {
        Device = $"{MavTypeName(heartbeat.Type)} · {AutopilotName(heartbeat.Autopilot)}";
        Identity = $"System {heartbeat.SystemId} / Component {heartbeat.ComponentId}";
        Protocol = $"MAVLink {heartbeat.Version} · dialect v{heartbeat.MavlinkVersion}";
        SystemState = StateName(heartbeat.SystemStatus);
        _overviewHasHeartbeat = true;
        UpdateOverviewHealth();
    }

    public void Receive(ReceivedAutopilotVersion version)
    {
        Firmware = FormatFirmwareVersion(version.FlightSoftware);
        Board = version.BoardVersion == 0
            ? $"Vendor {version.VendorId} / Product {version.ProductId}"
            : $"0x{version.BoardVersion:X8} · Vendor {version.VendorId} / Product {version.ProductId}";
        Capabilities = $"0x{version.Capabilities:X16}" + ((version.Capabilities & 8192UL) != 0 ? " · MAVLink 2" : "");
    }

    public void Receive(ReceivedSystemStatus status)
    {
        SystemLoad = status.Load == ushort.MaxValue ? "Unknown" : $"{status.Load / 10.0:F1}%";
        var voltage = status.VoltageMv == ushort.MaxValue ? "unknown voltage" : $"{status.VoltageMv / 1000.0:F2} V";
        var current = status.CurrentCentiAmp == -1 ? "unknown current" : $"{status.CurrentCentiAmp / 100.0:F2} A";
        var remaining = status.BatteryRemaining < 0 ? "unknown remaining" : $"{status.BatteryRemaining}%";
        Battery = $"{voltage} · {current} · {remaining}";
        Communications = $"drop {status.DropRate / 100.0:F2}% · {status.CommErrors} errors";
        // MAV_SYS_STATUS_SENSOR_3D_MAG / MAG2 are the controller's authoritative report.
        // Features that require heading reference stay disabled until either magnetometer is present.
        HasMagnetometer = (status.Present & ((1u << 2) | (1u << 19))) != 0;

        Sensors.Clear();
        foreach (var (bit, name) in SensorBits)
        {
            if ((status.Present & bit) == 0) continue;
            Sensors.Add(new SensorStatusRow(name, true, (status.Enabled & bit) != 0, (status.Healthy & bit) != 0));
        }
        UpdateOverviewHealth();
    }

    public void AcceptParameterSnapshot(IEnumerable<ReceivedParameter> parameters)
    {
        var snapshot = parameters as IReadOnlyList<ReceivedParameter> ?? parameters.ToArray();
        SerialManager.AcceptSnapshot(snapshot);
        Telemetry.AcceptSnapshot(snapshot);
        _hardwareIdentities.Clear();
        _hardwareIdentityRequestFinished = false;
        foreach (var parameter in snapshot)
        {
            Energy.Receive(parameter);
            Rpm.Receive(parameter);
            if (!HardwareIdParameters.ContainsKey(parameter.Name)) continue;
            Receive(parameter);
        }
        RebuildBusDevices();
    }

    public void Receive(ReceivedParameter parameter)
    {
        Energy.Receive(parameter);
        Rpm.Receive(parameter);
        SerialManager.Receive(parameter);
        Telemetry.Receive(parameter);
        if (!HardwareIdParameters.TryGetValue(parameter.Name, out var descriptor)) return;

        if (!ArduPilotDeviceId.TryDecode(parameter.Value, descriptor.Category, out var decoded))
        {
            _hardwareIdentities.Remove(parameter.Name);
            RebuildBusDevices();
            return;
        }

        _hardwareIdentities[parameter.Name] = new HardwareIdentityValue(
            parameter.Name, descriptor.Role, descriptor.Instance, descriptor.Category, decoded);
        RebuildBusDevices();
    }

    public void FinishHardwareIdentityRequest()
    {
        _hardwareIdentityRequestFinished = true;
        if (BusDevices.Count == 0)
            HardwareIdentitySummary = "No detected sensor device IDs were returned. The list updates automatically if one appears later.";
    }

    private void RebuildBusDevices()
    {
        BusDevices.Clear();

        var imuGroups = _hardwareIdentities.Values
            .Where(value => value.Category == ArduPilotDeviceCategory.Imu)
            .GroupBy(value => (value.Device.BusType, value.Device.Bus, value.Device.Address))
            .OrderBy(group => group.Min(value => value.Instance));

        foreach (var group in imuGroups)
        {
            var items = group.OrderBy(value => value.Instance).ThenBy(value => value.Role).ToArray();
            var instanceText = string.Join(", ", items.Select(value => value.Instance).Distinct());
            var roles = items.Select(value => value.Role).Distinct().ToArray();
            var device = roles.Length >= 2 && items.Select(value => value.Instance).Distinct().Count() == 1
                ? $"IMU {instanceText} · accel + gyro"
                : string.Join(" + ", items.Select(value => $"{value.Role} {value.Instance}").Distinct());
            var models = string.Join(" / ", items.Select(value => value.Device.Model).Distinct());
            var types = string.Join(" / ", items.Select(value => value.Device.DeviceTypeDisplay).Distinct());
            var source = string.Join(" · ", items.Select(value => $"{value.Parameter}={value.Device.RawId}"));
            var first = items[0].Device;
            BusDevices.Add(new HardwareBusDeviceRow(device, models, first.BusDisplay, first.AddressDisplay, types, source));
        }

        foreach (var value in _hardwareIdentities.Values
                     .Where(value => value.Category == ArduPilotDeviceCategory.Compass)
                     .OrderBy(value => value.Instance))
        {
            BusDevices.Add(new HardwareBusDeviceRow(
                $"Magnetometer {value.Instance}", value.Device.Model, value.Device.BusDisplay, value.Device.AddressDisplay,
                value.Device.DeviceTypeDisplay, $"{value.Parameter}={value.Device.RawId}"));
        }

        HardwareIdentitySummary = BusDevices.Count == 0
            ? _hardwareIdentityRequestFinished
                ? "No detected sensor device IDs were returned. The list updates automatically if one appears later."
                : "Waiting for ArduPilot sensor device IDs…"
            : $"{BusDevices.Count} physical sensor device{(BusDevices.Count == 1 ? "" : "s")} decoded from {_hardwareIdentities.Count} hardware ID parameter{(_hardwareIdentities.Count == 1 ? "" : "s")}.";
    }

    public void Receive(ReceivedRawImu imu)
    {
        ImuAxes[0].Set(imu.XAcc, imu.YAcc, imu.ZAcc);
        ImuAxes[1].Set(imu.XGyro, imu.YGyro, imu.ZGyro);
        ImuAxes[2].Set(imu.XMag, imu.YMag, imu.ZMag);
        ImuLastUpdate = $"Last IMU update · {DateTime.Now:HH:mm:ss.fff}";
        if (ShowImuTrends) ImuTrends.Add(imu);
        ImuStatus = $"RAW_IMU sensor {imu.SensorId}";
        Accelerometer = $"X {imu.XAcc} · Y {imu.YAcc} · Z {imu.ZAcc} mg";
        Gyroscope = $"X {imu.XGyro} · Y {imu.YGyro} · Z {imu.ZGyro} mrad/s";
        Magnetometer = $"X {imu.XMag} · Y {imu.YMag} · Z {imu.ZMag} mG";
        Temperature = imu.Temperature is { } t && t != 0 ? $"{t / 100.0:F1} °C" : "Not reported";
    }

    public void Receive(ReceivedAttitude attitude)
    {
        const double r2d = 180.0 / Math.PI;
        RollDegrees = attitude.Roll * r2d;
        PitchDegrees = attitude.Pitch * r2d;
        YawDegrees = attitude.Yaw * r2d;
        RollDisplay = $"{RollDegrees:F1}° roll";
        PitchDisplay = $"{PitchDegrees:F1}° pitch";
        YawDisplay = $"{YawDegrees:F1}° yaw";
        Attitude = $"Roll {RollDegrees:F1}° · Pitch {PitchDegrees:F1}° · Yaw {YawDegrees:F1}°";
        AngularRates = $"Roll {attitude.RollSpeed * r2d:F1} · Pitch {attitude.PitchSpeed * r2d:F1} · Yaw {attitude.YawSpeed * r2d:F1} °/s";
        _haveAttitude = true;
        RollRateValue = $"{attitude.RollSpeed * r2d:F1} °/s";
        PitchRateValue = $"{attitude.PitchSpeed * r2d:F1} °/s";
        YawRateValue = $"{attitude.YawSpeed * r2d:F1} °/s";
        NotifyAttitudeValues();
    }

    public void UpdateLinkStatistics(LinkStatisticsSnapshot stats)
    {
        PacketRate = $"RX {stats.RxPacketsPerSecond:F0} pkt/s · TX {stats.TxPacketsPerSecond:F1} pkt/s";
        LinkThroughput = $"RX {stats.RxBytesPerSecond / 1024.0:F1} kB/s · TX {stats.TxBytesPerSecond / 1024.0:F1} kB/s";
        LinkIntegrity = $"CRC {stats.CrcErrors} · sequence gaps {stats.SequenceGaps} · est. loss {stats.EstimatedLossPercent:F2}%";
        LinkTotals = $"RX {stats.RxPacketsTotal:N0} packets · TX {stats.TxPacketsTotal:N0} packets";
        var attitudeHz = stats.MessageRate(30);
        var imuHz = stats.MessageRate(27);
        var rcHz = stats.MessageRate(65);
        var pwmHz = stats.MessageRate(36);
        var gpsHz = stats.MessageRate(24);
        var globalPositionHz = stats.MessageRate(33);
        var ekfHz = Math.Max(stats.MessageRate(193), stats.MessageRate(230));
        MessageRates = $"ATT {attitudeHz:F1} · IMU {imuHz:F1} · RC {rcHz:F1} · PWM {pwmHz:F1} · GPS {gpsHz:F1} · POS {globalPositionHz:F1} · EKF {ekfHz:F1} Hz";
        AttitudeMessageRate = attitudeHz > 0 ? $"{attitudeHz:F1} Hz" : "— Hz";
        ImuMessageRate = imuHz > 0 ? $"{imuHz:F1} Hz" : "— Hz";
        RcMessageRate = rcHz > 0 ? $"{rcHz:F1} Hz" : "— Hz";
        PwmMessageRate = pwmHz > 0 ? $"{pwmHz:F1} Hz" : "— Hz";
        GpsMessageRate = gpsHz > 0 ? $"{gpsHz:F1} Hz" : "— Hz";
        GlobalPositionMessageRate = globalPositionHz > 0 ? $"{globalPositionHz:F1} Hz" : "— Hz";
        EkfMessageRate = ekfHz > 0 ? $"{ekfHz:F1} Hz" : "— Hz";
        AttitudeRate = attitudeHz > 0 ? $"ATTITUDE {attitudeHz:F1} Hz" : "ATTITUDE — Hz";
        ImuRate = imuHz > 0 ? $"RAW_IMU {imuHz:F1} Hz" : "RAW_IMU — Hz";
    }

    public void Receive(ReceivedEkfStatusReport status)
    {
        _haveArduPilotEkfStatus = true;
        EkfSource = "ArduPilot EKF_STATUS_REPORT";
        EkfMetricTitle = "EKF variances (Mission Planner style)";
        EkfVelocity = Metric(status.VelocityVariance);
        EkfHorizontalPosition = Metric(status.PositionHorizontalVariance);
        EkfVerticalPosition = Metric(status.PositionVerticalVariance);
        EkfCompass = Metric(status.CompassVariance);
        EkfTerrain = Metric(status.TerrainAltitudeVariance);
        EkfAirspeed = status.AirspeedVariance is { } airspeed ? Metric(airspeed) : "Not reported";
        EkfVelocityBar = MetricBar(status.VelocityVariance);
        EkfHorizontalPositionBar = MetricBar(status.PositionHorizontalVariance);
        EkfVerticalPositionBar = MetricBar(status.PositionVerticalVariance);
        EkfCompassBar = MetricBar(status.CompassVariance);
        EkfTerrainBar = MetricBar(status.TerrainAltitudeVariance);
        EkfAirspeedBar = status.AirspeedVariance is { } airspeedBar ? MetricBar(airspeedBar) : 0;
        EkfHorizontalAccuracy = "—";
        EkfVerticalAccuracy = "—";
        EkfOverall = (status.Flags & 1024) != 0 ? "EKF uninitialized"
            : (status.Flags & 32768) != 0 ? "GPS glitch detected by EKF"
            : (status.Flags & 1) == 0 ? "Attitude estimate invalid"
            : "EKF active";
        PopulateArduPilotEkfFlags(status.Flags);
    }

    public void Receive(ReceivedEstimatorStatus status)
    {
        // ArduPilot's EKF_STATUS_REPORT is the source Mission Planner exposes.
        // Keep ESTIMATOR_STATUS as a standards-based fallback for other stacks.
        if (_haveArduPilotEkfStatus) return;
        EkfSource = "MAVLink ESTIMATOR_STATUS";
        EkfMetricTitle = "Innovation test ratios";
        EkfVelocity = Metric(status.VelocityRatio);
        EkfHorizontalPosition = Metric(status.PositionHorizontalRatio);
        EkfVerticalPosition = Metric(status.PositionVerticalRatio);
        EkfCompass = Metric(status.MagnetometerRatio);
        EkfTerrain = Metric(status.HeightAboveGroundRatio);
        EkfAirspeed = Metric(status.TrueAirspeedRatio);
        EkfVelocityBar = MetricBar(status.VelocityRatio);
        EkfHorizontalPositionBar = MetricBar(status.PositionHorizontalRatio);
        EkfVerticalPositionBar = MetricBar(status.PositionVerticalRatio);
        EkfCompassBar = MetricBar(status.MagnetometerRatio);
        EkfTerrainBar = MetricBar(status.HeightAboveGroundRatio);
        EkfAirspeedBar = MetricBar(status.TrueAirspeedRatio);
        EkfHorizontalAccuracy = $"{status.PositionHorizontalAccuracy:F2} m";
        EkfVerticalAccuracy = $"{status.PositionVerticalAccuracy:F2} m";
        EkfOverall = (status.Flags & 2048) != 0 ? "Accelerometer error reported"
            : (status.Flags & 1024) != 0 ? "GPS glitch detected by estimator"
            : (status.Flags & 1) == 0 ? "Attitude estimate invalid"
            : "Estimator active";
        PopulateCommonEstimatorFlags(status.Flags);
    }

    private void PopulateArduPilotEkfFlags(ushort flags)
    {
        EkfFlags.Clear();
        AddEkfFlag("Attitude", flags, 1, false);
        AddEkfFlag("Horizontal velocity", flags, 2, false);
        AddEkfFlag("Vertical velocity", flags, 4, false);
        AddEkfFlag("Relative horizontal position", flags, 8, false);
        AddEkfFlag("Absolute horizontal position", flags, 16, false);
        AddEkfFlag("Absolute vertical position", flags, 32, false);
        AddEkfFlag("Height above ground", flags, 64, false);
        AddEkfFlag("Constant-position mode", flags, 128, true);
        AddEkfFlag("Predicted relative position", flags, 256, false);
        AddEkfFlag("Predicted absolute position", flags, 512, false);
        AddEkfFlag("Uninitialized", flags, 1024, true);
        AddEkfFlag("GPS glitch", flags, 32768, true);
    }

    private void PopulateCommonEstimatorFlags(ushort flags)
    {
        EkfFlags.Clear();
        AddEkfFlag("Attitude", flags, 1, false);
        AddEkfFlag("Horizontal velocity", flags, 2, false);
        AddEkfFlag("Vertical velocity", flags, 4, false);
        AddEkfFlag("Relative horizontal position", flags, 8, false);
        AddEkfFlag("Absolute horizontal position", flags, 16, false);
        AddEkfFlag("Absolute vertical position", flags, 32, false);
        AddEkfFlag("Height above ground", flags, 64, false);
        AddEkfFlag("Constant-position mode", flags, 128, true);
        AddEkfFlag("Predicted relative position", flags, 256, false);
        AddEkfFlag("Predicted absolute position", flags, 512, false);
        AddEkfFlag("GPS glitch", flags, 1024, true);
        AddEkfFlag("Accelerometer error", flags, 2048, true);
    }

    private void AddEkfFlag(string name, ushort flags, int bit, bool conditionFlag)
    {
        var set = (flags & bit) != 0;
        EkfFlags.Add(new EkfFlagRow(name, conditionFlag ? (set ? "Active" : "No") : (set ? "Valid" : "Invalid")));
    }

    private static string Metric(float value) => float.IsFinite(value) ? value.ToString("F3") : "—";
    private static double MetricBar(float value) => float.IsFinite(value) ? Math.Clamp(Math.Abs(value), 0.0f, 1.0f) : 0.0;

    public void Receive(ReceivedRcChannels rc)
    {
        SerialManager.SetRcSignalActive(rc.Count > 0);
        RcSummary = rc.Count == 0 ? "No active RC receiver" : $"{rc.Count} channels · RSSI {(rc.Rssi == byte.MaxValue ? "unknown" : rc.Rssi.ToString())}";
        for (var i = 0; i < RcChannels.Count; i++) RcChannels[i].Set(rc.Channels[i], i < rc.Count && rc.Channels[i] != ushort.MaxValue);
    }

    public void Receive(ReceivedNamedValueString value)
    {
        if (value.Name != "RC_PROTO" || string.IsNullOrWhiteSpace(value.Value)) return;
        RcProtocol = $"RC protocol: {value.Value}";
        HasRcProtocol = true;
        SerialManager.SetRcProtocol(value.Value);
    }

    public void Receive(ReceivedServoOutputs servo)
    {
        var active = 0;
        var offset = servo.Port * 16;
        for (var i = 0; i < servo.Outputs.Length && offset + i < PwmOutputs.Count; i++)
        {
            if (servo.Outputs[i] != 0) active++;
            PwmOutputs[offset + i].SetPulse(servo.Outputs[i]);
        }
        PwmSummary = $"Port {servo.Port} · {active} active outputs";
    }

    public void Clear()
    {
        Calibration.ResetForVehicleChange();
        Energy.Clear();
        Rpm.Clear();
        ImuTrends.Clear();
        foreach (var row in ImuAxes) row.Clear();
        ImuLastUpdate = "No IMU data received";
        _haveAttitude = false;
        HasMagnetometer = false;
        RollRateValue = PitchRateValue = YawRateValue = "—";
        NotifyAttitudeValues();
        OnPropertyChanged(nameof(ImuTrendsPaused)); OnPropertyChanged(nameof(ImuTrendsPauseLabel));
        Device = "Waiting for heartbeat"; Identity = "System — / Component —"; Protocol = "MAVLink —"; Firmware = "—"; Board = "—"; Capabilities = "—"; SystemState = "—";
        SystemLoad = "—"; Battery = "—"; Communications = "—"; PacketRate = "RX — pkt/s · TX — pkt/s"; LinkThroughput = "RX — kB/s · TX — kB/s"; LinkIntegrity = "CRC — · sequence gaps —"; LinkTotals = "RX — packets · TX — packets"; MessageRates = "ATT — · IMU — · RC — · PWM — · GPS —";
        AttitudeMessageRate = ImuMessageRate = RcMessageRate = PwmMessageRate = GpsMessageRate = GlobalPositionMessageRate = EkfMessageRate = "— Hz";
        _overviewHasHeartbeat = false; OverviewHealth = "Waiting for heartbeat"; OverviewHealthBrush = Brushes.Gray;
        ImuStatus = "Waiting for RAW_IMU"; Accelerometer = Gyroscope = Magnetometer = Temperature = "—";
        Attitude = "Waiting for ATTITUDE"; AngularRates = "—"; AttitudeRate = "ATTITUDE — Hz"; ImuRate = "RAW_IMU — Hz"; RollDegrees = PitchDegrees = YawDegrees = 0;
        RollDisplay = "0.0° roll"; PitchDisplay = "0.0° pitch"; YawDisplay = "0.0° yaw";
        GpsStatus = "Waiting for GPS_RAW_INT"; GpsPosition = GpsMotion = GpsAccuracy = "—";
        GpsFix = GpsSatellites = GpsLatitude = GpsLongitude = GpsAltitudeMsl = GpsAltitudeEllipsoid = "—";
        GpsGroundSpeed = GpsCourseOverGround = GpsHdop = GpsVdop = GpsHorizontalAccuracy = GpsVerticalAccuracy = "—";
        GpsSpeedAccuracy = GpsHeadingAccuracy = GpsYaw = GpsTimestamp = "—";
        NavEstimateStatus = "Waiting for GLOBAL_POSITION_INT";
        NavLatitude = NavLongitude = NavAltitudeMsl = NavRelativeAltitude = "—";
        NavVelocityNorth = NavVelocityEast = NavVelocityDown = NavGroundSpeed = NavHeading = "—";
        RcSummary = "Waiting for RC_CHANNELS"; RcProtocol = ""; HasRcProtocol = false; PwmSummary = "Waiting for SERVO_OUTPUT_RAW";
        SetPhysicalPwmCount(null);
        SerialManager.Clear();
        Telemetry.Clear();
        _serialConfigurationAvailable = false;
        SetVehicleReady(false);
        ResetRebootConfirmation("Reboot is available when the vehicle parameter snapshot is ready.");
        HardwareIdentitySummary = "Waiting for ArduPilot sensor device IDs…";
        StatusTextSummary = "No STATUSTEXT received since connection. Startup messages are not replayed by MAVLink.";
        _haveArduPilotEkfStatus = false; EkfSource = "Waiting for EKF status"; EkfOverall = "No estimator status received"; EkfMetricTitle = "EKF variance / innovation";
        EkfVelocity = EkfHorizontalPosition = EkfVerticalPosition = EkfCompass = EkfTerrain = EkfAirspeed = "—";
        EkfHorizontalAccuracy = EkfVerticalAccuracy = "—"; EkfVelocityBar = EkfHorizontalPositionBar = EkfVerticalPositionBar = EkfCompassBar = EkfTerrainBar = EkfAirspeedBar = 0;
        EkfFlags.Clear();
        _hardwareIdentityRequestFinished = false;
        _hardwareIdentities.Clear();
        foreach (var c in RcChannels) c.Clear(); foreach (var c in PwmOutputs) c.Clear(); Sensors.Clear(); BusDevices.Clear(); StatusMessages.Clear();
    }


    public void SetVehicleReady(bool ready)
    {
        _vehicleReady = ready;
        ApplyEditingAvailability();
    }

    public void SetConfigurationEditingEnabled(bool enabled)
    {
        if (_configurationEditingEnabled == enabled) return;
        _configurationEditingEnabled = enabled;
        ApplyEditingAvailability();
    }

    public void SetSerialConfigurationAvailable(bool available)
    {
        _serialConfigurationAvailable = available;
        ApplyEditingAvailability();
        if (!available && !IsRebooting) ResetRebootConfirmation("Reboot is available when the vehicle parameter snapshot is ready.");
        else if (available && !_rebootConfirmationArmed && !IsRebooting) RebootStatus = "Reboot the controller after saved serial changes to activate them.";
    }

    private void ApplyEditingAvailability()
    {
        var editable = _vehicleReady && _configurationEditingEnabled;
        Calibration.SetVehicleReady(editable);
        SerialManager.SetEditingEnabled(_serialConfigurationAvailable && _configurationEditingEnabled);
        _canReboot = _serialConfigurationAvailable && _configurationEditingEnabled;
        OnPropertyChanged(nameof(CanReboot));
    }

    public async Task ApplySelectedSerialPortAsync()
    {
        var port = SerialManager.SelectedPort;
        if (port is null || !port.CanApply || SerialApplyRequested is null) return;
        await SerialApplyRequested(port);
    }

    public void RevertSelectedSerialPort() => SerialManager.RevertSelected();

    public async Task RequestRebootAsync()
    {
        if (!CanReboot || RebootRequested is null) return;
        if (SerialManager.HasPendingChanges)
        {
            ResetRebootConfirmation("Apply or revert pending serial edits before rebooting.");
            return;
        }

        if (!_rebootConfirmationArmed)
        {
            _rebootConfirmationArmed = true;
            RebootButtonText = "Confirm reboot";
            RebootStatus = "Press again to reboot Vektor. The MAVLink link will drop temporarily.";
            DispatcherTimer.RunOnce(() =>
            {
                if (_rebootConfirmationArmed && !IsRebooting)
                    ResetRebootConfirmation("Reboot confirmation expired. Press Reboot Vektor to start again.");
            }, TimeSpan.FromSeconds(6));
            return;
        }

        _rebootConfirmationArmed = false;
        IsRebooting = true;
        RebootButtonText = "Rebooting…";
        RebootStatus = "Sending MAV_CMD_PREFLIGHT_REBOOT_SHUTDOWN…";
        try
        {
            await RebootRequested();
            RebootStatus = "Reboot command sent · waiting for the controller to restart.";
        }
        catch (Exception error)
        {
            RebootStatus = $"Reboot failed: {error.Message}";
        }
        finally
        {
            IsRebooting = false;
            RebootButtonText = "Reboot Vektor";
        }
    }

    private void ResetRebootConfirmation(string status)
    {
        _rebootConfirmationArmed = false;
        RebootButtonText = "Reboot Vektor";
        RebootStatus = status;
    }

    private void UpdateOverviewHealth()
    {
        if (!_overviewHasHeartbeat)
        {
            OverviewHealth = "Waiting for heartbeat";
            OverviewHealthBrush = Brushes.Gray;
            return;
        }

        var unhealthy = Sensors.Count(sensor => sensor.IsPresent && sensor.IsEnabled && !sensor.IsHealthy);
        if (unhealthy > 0)
        {
            OverviewHealth = $"{SystemState} · {unhealthy} subsystem warning{(unhealthy == 1 ? "" : "s")}";
            OverviewHealthBrush = Brushes.DarkOrange;
            return;
        }

        OverviewHealth = Sensors.Count == 0
            ? $"{SystemState} · Waiting for subsystem health"
            : $"{SystemState} · All reported systems healthy";
        OverviewHealthBrush = Sensors.Count == 0 ? Brushes.Gray : Brushes.SeaGreen;
    }

    private static string FormatFirmwareVersion(uint value) => value == 0 ? "Not reported" : $"{(value >> 24) & 0xff}.{(value >> 16) & 0xff}.{(value >> 8) & 0xff} ({FirmwareType((byte)value)})";
    private static string FirmwareType(byte value) => value switch { 0 => "dev", 64 => "alpha", 128 => "beta", 192 => "RC", 255 => "official", _ => $"type {value}" };
    private static string MavTypeName(byte value) => value switch { 11 => "Surface boat", 2 => "Quadrotor", 10 => "Ground rover", 18 => "Onboard controller", _ => $"MAV_TYPE {value}" };
    private static string AutopilotName(byte value) => value switch { 3 => "ArduPilot", 12 => "PX4", 8 => "Invalid autopilot", _ => $"MAV_AUTOPILOT {value}" };
    private static string StateName(byte value) => value switch { 0 => "Uninitialized", 1 => "Booting", 2 => "Calibrating", 3 => "Standby", 4 => "Active", 5 => "Critical", 6 => "Emergency", 7 => "Power-off", 8 => "Flight termination", _ => $"State {value}" };
    private static string FormatGpsYaw(ushort? yawCdeg)
    {
        if (yawCdeg is null or 0 or ushort.MaxValue) return "—";
        var normalized = yawCdeg.Value == 36000 ? 0.0 : yawCdeg.Value / 100.0;
        return $"{normalized:F1}°";
    }

    private static string FormatGpsTimestamp(long timeUsec)
    {
        if (timeUsec <= 0) return "—";
        // MAVLink permits either Unix epoch microseconds or time since system boot.
        if (timeUsec >= 1_000_000_000_000_000L)
        {
            try
            {
                var instant = DateTimeOffset.FromUnixTimeMilliseconds(timeUsec / 1000);
                return instant.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss.fff");
            }
            catch (ArgumentOutOfRangeException) { }
        }
        return $"boot +{timeUsec / 1_000_000.0:F3} s";
    }

    private static string FixName(byte value) => value switch { 0 => "No GPS", 1 => "No fix", 2 => "2D fix", 3 => "3D fix", 4 => "DGPS", 5 => "RTK float", 6 => "RTK fixed", 7 => "Static", 8 => "PPP", _ => $"Fix {value}" };
    private static string SeverityName(byte value) => value switch { 0 => "Emergency", 1 => "Alert", 2 => "Critical", 3 => "Error", 4 => "Warning", 5 => "Notice", 6 => "Info", 7 => "Debug", _ => value.ToString() };

    private static readonly Dictionary<string, (string Role, int Instance, ArduPilotDeviceCategory Category)> HardwareIdParameters =
        new(StringComparer.Ordinal)
        {
            ["INS_ACC_ID"] = ("Accelerometer", 1, ArduPilotDeviceCategory.Imu),
            ["INS_GYR_ID"] = ("Gyroscope", 1, ArduPilotDeviceCategory.Imu),
            ["INS_ACC2_ID"] = ("Accelerometer", 2, ArduPilotDeviceCategory.Imu),
            ["INS_GYR2_ID"] = ("Gyroscope", 2, ArduPilotDeviceCategory.Imu),
            ["INS_ACC3_ID"] = ("Accelerometer", 3, ArduPilotDeviceCategory.Imu),
            ["INS_GYR3_ID"] = ("Gyroscope", 3, ArduPilotDeviceCategory.Imu),
            ["COMPASS_DEV_ID"] = ("Magnetometer", 1, ArduPilotDeviceCategory.Compass),
            ["COMPASS_DEV_ID2"] = ("Magnetometer", 2, ArduPilotDeviceCategory.Compass),
            ["COMPASS_DEV_ID3"] = ("Magnetometer", 3, ArduPilotDeviceCategory.Compass),
            ["COMPASS_DEV_ID4"] = ("Magnetometer", 4, ArduPilotDeviceCategory.Compass),
            ["COMPASS_DEV_ID5"] = ("Magnetometer", 5, ArduPilotDeviceCategory.Compass),
            ["COMPASS_DEV_ID6"] = ("Magnetometer", 6, ArduPilotDeviceCategory.Compass),
            ["COMPASS_DEV_ID7"] = ("Magnetometer", 7, ArduPilotDeviceCategory.Compass),
            ["COMPASS_DEV_ID8"] = ("Magnetometer", 8, ArduPilotDeviceCategory.Compass)
        };

    private static readonly (uint Bit, string Name)[] SensorBits =
    [
        (1u << 0, "3D gyro"), (1u << 1, "3D accelerometer"), (1u << 2, "3D magnetometer"), (1u << 3, "Absolute pressure"),
        (1u << 5, "GPS"), (1u << 15, "Motor outputs"), (1u << 16, "RC receiver"), (1u << 17, "Gyro 2"), (1u << 18, "Accelerometer 2"),
        (1u << 19, "Magnetometer 2"), (1u << 21, "AHRS"), (1u << 25, "Battery"), (1u << 30, "Propulsion")
    ];
}
