using System.Collections.ObjectModel;
using Avalonia.Threading;
using Avalonia.Media;
using Vektor.Desktop.Models;
using Vektor.Desktop.Services;
using Vektor.Desktop.Services.Can;
using Vektor.Desktop.Localization;

namespace Vektor.Desktop.ViewModels;

public sealed partial class MainWindowViewModel : ViewModelBase, IAsyncDisposable
{
    private static readonly TimeSpan HeartbeatDegradedAfter = TimeSpan.FromSeconds(1.5);
    private static readonly TimeSpan PoorLinkHeartbeatDegradedAfter = TimeSpan.FromSeconds(3.0);
    private static readonly TimeSpan HeartbeatLostAfter = TimeSpan.FromSeconds(3.0);
    private static readonly TimeSpan PoorLinkHeartbeatLostAfter = TimeSpan.FromSeconds(30.0);

    private readonly MavlinkConnection _connection = new();
    private readonly MavlinkCanLink _canLink;
    private readonly ApplicationSettingsStore _appSettings = new();
    private readonly MavlinkParameterService _parameterService;
    private readonly ArduPilotCalibrationService _calibrationService;
    private readonly DispatcherTimer _statusTimer = new() { Interval = TimeSpan.FromMilliseconds(OperatingSystem.IsBrowser() ? 500 : 250) };
    private readonly DispatcherTimer _telemetryUiTimer = new() { Interval = TimeSpan.FromMilliseconds(OperatingSystem.IsBrowser() ? 33 : 16) };
    private readonly object _telemetryGate = new();
    private readonly Queue<ReceivedStatusText> _pendingStatusTexts = new();
    private readonly DashboardValueRegistry _dashboardValues = new();
    private readonly SignalTelemetryRegistry _signals = new();
    private long _lastSignalTelemetryVersion = -1;
    private string? _browserActivePage;
    private readonly Dictionary<string, ReceivedParameter> _deferredParameterUpdates = new(StringComparer.Ordinal);
    private int _dashboardValueCatalogVersion = -1;

    private ReceivedRawImu? _pendingRawImu;
    private ReceivedAttitude? _pendingAttitude;
    private ReceivedRcChannels? _pendingRcChannels;
    private ReceivedNamedValueString? _pendingRcProtocol;
    private readonly Queue<(ReceivedNamedValueFloat Reading, DateTimeOffset ReceivedAt)> _pendingNavigation = new();
    private readonly Dictionary<string, ReceivedNamedValueFloat> _pendingFunctionFloats = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ReceivedNamedValueFloat> _pendingVspMapperFloats = new(StringComparer.Ordinal);
    private readonly Queue<(ReceivedNamedValueFloat Reading, DateTimeOffset ReceivedAt)> _pendingRpmFloats = new();
    private readonly Dictionary<string, (ReceivedNamedValueFloat Reading, DateTimeOffset ReceivedAt)> _pendingEnergyFloats = new(StringComparer.Ordinal);
    private ReceivedServoOutputs? _pendingServoOutputs;
    private ReceivedGpsRaw? _pendingGpsRaw;
    private (ReceivedGlobalPosition Reading, DateTimeOffset ReceivedAt)? _pendingGlobalPosition;
    private ReceivedSystemStatus? _pendingSystemStatus;
    private (ReceivedEkfStatusReport Reading, DateTimeOffset ReceivedAt)? _pendingEkfStatus;
    private (ReceivedEstimatorStatus Reading, DateTimeOffset ReceivedAt)? _pendingEstimatorStatus;

    private SerialEndpointInfo _selectedPort = new("udp:14550", "UDP · 14550");
    private int _selectedBaud = 115200;
    private VehicleConnectionState _connectionState = VehicleConnectionState.Disconnected;
    private string _heartbeatStatus = "HB: none";
    private string _protocolStatus = "MAVLink: —";
    private string _systemStatus = "Sys — / Comp —";
    private string _packetRateStatus = "RX — pkt/s · TX — pkt/s";
    private string _message = "Ready";
    private bool _isConnected;
    private bool _hasHeartbeat;
    private int? _vsp1RodXTelemetry;
    private int? _vsp1RodYTelemetry;
    private int? _vsp2RodXTelemetry;
    private int? _vsp2RodYTelemetry;
    private bool _parameterDownloadActive;
    private bool _vehicleSessionReady;
    private bool _vehicleSessionSyncing;
    private bool _heartbeatDegraded;
    private bool _sessionFaulted;
    private volatile bool _acceptTelemetry;
    private int _vehicleSessionGeneration;
    private int _heartbeatCount;
    private DateTimeOffset? _lastHeartbeat;
    private int _pendingChangesCount;
    private string _pendingChangesSummary = "No pending changes";
    private DateTimeOffset _disconnectConfirmationUntil;
    private bool _applyingThrusterParameterState;
    private decimal? _thrusterTelemetryRateHz;
    private bool _hasThrusterTelemetryRateParameter;
    private readonly Dictionary<string, string> _settingsHistoryValues = new(StringComparer.Ordinal);
    private int? _reportedPhysicalPwmCount;
    private int? _detectedPhysicalPwmCount;
    private bool _functionsSectionActive;
    private bool _isConfigurationLocked;
    private CancellationTokenSource? _autoReconnectCts;
    private bool _isAutoReconnecting;

    public string WindowTitle => AppInfo.WindowTitle + (Settings.McpEnabled ? " · MCP enabled" : "");

    public MainWindowViewModel()
    {
        UiLanguage.Changed += LanguageChanged;
        _isConfigurationLocked = Settings.ShowConfigurationLock && Settings.StartWithConfigurationLocked;
        _parameterService = new MavlinkParameterService(_connection);
        _calibrationService = new ArduPilotCalibrationService(_connection, _parameterService);
        _canLink = new MavlinkCanLink(_connection);
        Hardware = new HardwareViewModel(new CalibrationViewModel(_calibrationService),
            new StorageBrowserViewModel(new MavlinkFtpClient(_connection)), new CanExplorerViewModel(_canLink));
        Hardware.FirmwareUpdater.PrepareFlash = PrepareFirmwareFlashAsync;
        Hardware.FirmwareUpdater.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(FirmwareViewModel.IsFlashing))
                OnPropertyChanged(nameof(CanToggleConnection));
        };
        Hardware.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(HardwareViewModel.SelectedCategoryIndex))
                OnPropertyChanged(nameof(HardwareEditingStatus));
            if (change.PropertyName == nameof(HardwareViewModel.SelectedCategoryIndex) &&
                Hardware.SelectedCategoryIndex != CanExplorerViewModel.CategoryIndex)
                _ = Hardware.CanExplorer.StopAsync();
        };
        Routing = new RoutingViewModel(_signals);
        Sequencer = new SequencerViewModel(new ApplicationSettingsStore());
        Sequencer.MayWrite = () => CanEditVehicleConfiguration;
        Sequencer.TimedAction.CanEditConfiguration = () => CanEditVehicleConfiguration;
        Sequencer.TimedAction.Router = () => Routing;
        Sequencer.RefreshParameterDiscovery = RefreshSequencerParameterDiscoveryAsync;
        Routing.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName is nameof(RoutingViewModel.HasVehicleSnapshot) or nameof(RoutingViewModel.PhysicalPwmCount))
                Sequencer.TimedAction.Notify();
        };
        foreach (var route in Routing.Routes)
            route.PropertyChanged += (_, change) =>
            {
                if (change.PropertyName is "Source" or "Destination" or "Modified") Sequencer.TimedAction.Notify();
            };
        Sequencer.AttachDevice(new SequencerDeviceService(_connection, _parameterService, _appSettings.NextSequencerOperationToken));
        Routing.SetSequencer(Sequencer);
        Sequencer.Feedback += (message, severity) => Notifications.Publish(message, severity,
            important: severity == AppNotificationSeverity.Error);
        Sequencer.OutputReceived += (lane, pulse) =>
        {
            var endpoint = VektorSequencerProtocol.Output(lane);
            if (pulse.HasValue) _signals.Set(endpoint, pulse.Value, "us"); else _signals.Remove(endpoint);
        };
        Functions = new FunctionsViewModel(new ApplicationSettingsStore());
        Sequencer.Functions = Functions;
        Functions.SequenceTrackName = Sequencer.LaneName;
        Functions.SlotSyncRequested = SyncFunctionSlotAsync;
        Functions.TelemetrySyncRequested = SyncFunctionTelemetryRateAsync;
        Routing.SetFunctions(Functions);
        Routing.FunctionRouteCommitRequested = SyncFunctionRouteAsync;
        Routing.SetFunctionGraphMode(Settings.FunctionGraphMode);
        Functions.Changed += () =>
        {
            Routing.RefreshFunctionNodes();
            UpdatePendingChanges();
        };
        Functions.SyncFeedback += feedback =>
        {
            var key = feedback.Kind switch
            {
                FunctionSyncFeedbackKind.InputRoute => feedback.Success
                    ? "FunctionRouteUpdatedToast"
                    : "FunctionRouteUpdateFailedToast",
                _ => feedback.Success
                    ? "FunctionUpdatedToast"
                    : "FunctionUpdateFailedToast"
            };
            Notifications.Publish(
                string.Format(UiLanguage.ResourceText(key), feedback.Number),
                feedback.Success ? AppNotificationSeverity.Success : AppNotificationSeverity.Error,
                important: !feedback.Success);
        };
        Azi1Test = new AzipodTestViewModel(this, 1);
        Azi2Test = new AzipodTestViewModel(this, 2);
        VspParameters = new VspLiveParametersViewModel(CanWriteVspParameter, WriteVspParameterAsync);
        VspAllocatorSettings = new VspAllocatorSettingsViewModel(VspParameters, () => CanEditVehicleConfiguration);
        Azi1Calibration = new AzipodCalibrationViewModel(1, VspParameters, CanEditAzipodCalibration, () => CanConfigureConnection);
        Azi2Calibration = new AzipodCalibrationViewModel(2, VspParameters, CanEditAzipodCalibration, () => CanConfigureConnection);
        BowThruster = new ThrusterViewModel(true, VspParameters, () => CanEditVehicleConfiguration, Routing);
        SternThruster = new ThrusterViewModel(false, VspParameters, () => CanEditVehicleConfiguration, Routing);
        VspGovernor = new VspGovernorViewModel(VspParameters, () => CanEditVehicleConfiguration);
        Vsp1Vector = new VspVectorSettingsViewModel(1, VspParameters);
        Vsp2Vector = new VspVectorSettingsViewModel(2, VspParameters);
        Vsp1Vector.SetEditingAllowed(CanEditVehicleConfiguration);
        Vsp2Vector.SetEditingAllowed(CanEditVehicleConfiguration);
        PwmParameters = new PwmOutputParametersViewModel(CanWritePwmParameter, WritePwmParameterAsync);
        VesselPreview = new VesselPreviewViewModel(Settings, Vsp1, Vsp2);
        VesselPreview.OmniGeometryProvider = () => IsOmniWorkspace && !CanConfigureConnection ? ReadOmniDraft() : null;
        VesselPreview.OmniPulseProvider = i => ReadOmniTelemetry(OmniGeometry.TelemetryNames[i]);
        VesselPreview.OmniOfflineProvider = () => CanConfigureConnection;
        CommissioningAftPreview = new VesselPreviewViewModel(Settings, Vsp1, Vsp2) { VesselConfiguration = 1 };
        CommissioningVwtPreview = new VesselPreviewViewModel(Settings, Vsp1, Vsp2) { VesselConfiguration = 2 };
        CommissioningFerryPreview = new VesselPreviewViewModel(Settings, Vsp1, Vsp2) { VesselConfiguration = 3 };
        Dashboard = new DashboardViewModel(Settings, _dashboardValues, Vsp1, Vsp2, VesselPreview);
        RefreshDashboardValueChoices(force: true);
        foreach (var output in PwmParameters.Outputs)
        {
            Hardware.PwmOutputs.Add(output);
            Routing.SetPwmRange(output.Number, output.PulseBarMinimum, output.PulseBarMaximum);
            output.PropertyChanged += (_, change) =>
            {
                if (change.PropertyName is nameof(PwmOutputViewModel.HasPendingWrites) or nameof(PwmOutputViewModel.HasChanges) or nameof(PwmOutputViewModel.Status))
                    UpdatePendingChanges();
                if (change.PropertyName is nameof(PwmOutputViewModel.PulseBarMinimum) or nameof(PwmOutputViewModel.PulseBarMaximum))
                    Routing.SetPwmRange(output.Number, output.PulseBarMinimum, output.PulseBarMaximum);
            };
        }
        var endpointAliases = _appSettings.LoadEndpointAliases();
        Hardware.ApplyEndpointAliases(endpointAliases);
        Routing.SetEndpointAliases(endpointAliases);
        Hardware.EndpointAliasChanged += (endpoint, previous, next) =>
        {
            _appSettings.SaveEndpointAlias(endpoint, next);
            Routing.SetEndpointAlias(endpoint, next);
            ChangeHistory.Record("Hardware", $"{endpoint} alias", previous, next);
        };
        VspParameters.ValuesChanged += () =>
        {
            RefreshVesselSelection();
            ApplyThrusterParameterPresentation();
            ApplyVrsParameterPresentation();
            UpdatePendingChanges();
            UpdateDashboard();
        };
        VspParameters.WriteFailed += status => Message = status;
        _offlineVesselLayout = _appSettings.LoadOfflineVesselLayout();
        Navigation.ConfigureTrack(Settings.DpMap.Options);
        Settings.DpMap.Changed += (_, _) => Navigation.ConfigureTrack(Settings.DpMap.Options);
        RefreshVesselSelection();
        Settings.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(SettingsViewModel.ShowVspPage) or nameof(SettingsViewModel.ShowAziPage))
                RefreshPropulsionPresentation();
            if (e.PropertyName == nameof(SettingsViewModel.FunctionGraphMode))
                Routing.SetFunctionGraphMode(Settings.FunctionGraphMode);
        };
        Routing.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(RoutingViewModel.ModifiedCount))
            {
                Functions.SetRoutePending(Routing.HasModifiedFunctionRoutes);
                UpdatePendingChanges();
            }
        };
        Parameters.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName is nameof(ParametersViewModel.IsWriting) or nameof(ParametersViewModel.PendingWriteCount))
                UpdatePendingChanges();
        };
        Hardware.ShowImuTrends = Settings.ImuTrendsEnabled;
        Hardware.SignalDisplayMode = Settings.SignalDisplayMode;
        Hardware.SerialManager.ShowUnavailablePorts = Settings.ShowUnavailableSerialPorts;
        Routing.TelemetryDisplayMode = Settings.RouterTelemetryDisplayMode;
        Routing.ShowAllSlots = Settings.RouterShowAllSlots;
        Routing.ExperienceMode = Settings.RouterExperienceMode;
        Routing.IdentifySourceByMovement = Settings.RouterIdentifySourceByMovement;
        Routing.GraphLiveTelemetryEnabled = Settings.RouterGraphLiveTelemetry;
        Routing.Commissioning.SetAftBowThrusterInstalled(Settings.AftBowThrusterInstalled);
        Notifications.Mode = ParseNotificationMode(Settings.ToastNotificationLevel);
        Notifications.PersistImportant = Settings.PersistImportantNotifications;
        Notifications.AutoDismissSeconds = Settings.NotificationDurationSeconds;
        DisplayAwakeService.Update(Settings.KeepDisplayAwakeMode, IsConnected);
        InitializeSettingsHistory();
        Settings.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(SettingsViewModel.ImuTrendsEnabled))
                Hardware.ShowImuTrends = Settings.ImuTrendsEnabled;
            else if (change.PropertyName == nameof(SettingsViewModel.SignalDisplayMode))
            {
                Hardware.SignalDisplayMode = Settings.SignalDisplayMode;
                UpdateDashboard();
            }
            else if (change.PropertyName == nameof(SettingsViewModel.ShowUnavailableSerialPorts))
                Hardware.SerialManager.ShowUnavailablePorts = Settings.ShowUnavailableSerialPorts;
            else if (change.PropertyName == nameof(SettingsViewModel.PoorLinkToleranceEnabled))
                UpdateHeartbeatStatus();
            else if (change.PropertyName == nameof(SettingsViewModel.ToastNotificationLevel))
                Notifications.Mode = ParseNotificationMode(Settings.ToastNotificationLevel);
            else if (change.PropertyName == nameof(SettingsViewModel.PersistImportantNotifications))
                Notifications.PersistImportant = Settings.PersistImportantNotifications;
            else if (change.PropertyName == nameof(SettingsViewModel.NotificationDurationSeconds))
                Notifications.AutoDismissSeconds = Settings.NotificationDurationSeconds;
            else if (change.PropertyName == nameof(SettingsViewModel.KeepDisplayAwakeMode))
                DisplayAwakeService.Update(Settings.KeepDisplayAwakeMode, IsConnected);
            else if (change.PropertyName == nameof(SettingsViewModel.AutoReconnect) && !Settings.AutoReconnect)
                CancelAutoReconnect();
            else if (change.PropertyName == nameof(SettingsViewModel.RememberLastConnection) && Settings.RememberLastConnection)
                _appSettings.SaveLastConnection(SelectedPort.Endpoint, SelectedBaud);
            else if (change.PropertyName == nameof(SettingsViewModel.ShowConfigurationLock) && !Settings.ShowConfigurationLock && IsConfigurationLocked)
                IsConfigurationLocked = false;
            else if (change.PropertyName == nameof(SettingsViewModel.RouterTelemetryDisplayMode))
                Routing.TelemetryDisplayMode = Settings.RouterTelemetryDisplayMode;
            else if (change.PropertyName == nameof(SettingsViewModel.RouterShowAllSlots))
                Routing.ShowAllSlots = Settings.RouterShowAllSlots;
            else if (change.PropertyName == nameof(SettingsViewModel.RouterExperienceMode))
                Routing.ExperienceMode = Settings.RouterExperienceMode;
            else if (change.PropertyName == nameof(SettingsViewModel.RouterIdentifySourceByMovement))
                Routing.IdentifySourceByMovement = Settings.RouterIdentifySourceByMovement;
            else if (change.PropertyName == nameof(SettingsViewModel.RouterGraphLiveTelemetry))
                Routing.GraphLiveTelemetryEnabled = Settings.RouterGraphLiveTelemetry;
            else if (change.PropertyName == nameof(SettingsViewModel.AftBowThrusterInstalled))
                Routing.Commissioning.SetAftBowThrusterInstalled(Settings.AftBowThrusterInstalled);
            else if (change.PropertyName is nameof(SettingsViewModel.AutoControlVfnTelemetry) or nameof(SettingsViewModel.DefaultVfnTelemetryRateHz))
                ApplyFunctionTelemetrySectionPolicy();
            TrackSettingsChange(change.PropertyName);
        };
        _connection.PacketReceived += packet =>
        {
            // Bulk parameter responses are still processed by the connection's
            // dedicated ParameterReceived event. On single-threaded WebAssembly,
            // feeding thousands of PARAM_VALUE frames into the inspector *and*
            // generic dashboard decoder separately builds thousands of histories,
            // decodes and dynamic UI choices, starving the actual sync and UI.
            // Suppress only those duplicate diagnostic consumers during browser
            // bulk sync; live PARAM_VALUE messages outside sync still work.
            if (OperatingSystem.IsBrowser() && _parameterService.IsSynchronizing && packet.MessageId == 22)
                return;
            Hardware.Mavlink.CapturePacket(packet);
            if (_acceptTelemetry) _dashboardValues.CaptureMavlink(packet);
        };
        Parameters.RefreshRequested = RefreshParametersAsync;
        Parameters.WriteRequested = WriteParameterAsync;
        Routing.ReloadRequested = ReloadRoutesAsync;
        Routing.ApplyRequested = ApplyRoutesAsync;
        Hardware.SerialApplyRequested = ApplySerialPortAsync;
        Hardware.Telemetry.ApplyRequested = ApplyTelemetryAsync;
        Hardware.Telemetry.RateParameters = Parameters;
        Hardware.Telemetry.RefreshRequested = RefreshTelemetryAsync;
        Hardware.RebootRequested = RebootVehicleAsync;
        Hardware.SerialStateChanged += UpdatePendingChanges;
        Sequencer.TimedAction.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName is nameof(TimedActionViewModel.IsDirty) or nameof(TimedActionViewModel.IsBusy))
                UpdatePendingChanges();
        };
        Hardware.Telemetry.StateChanged += () =>
        {
            UpdatePendingChanges();
            if (Hardware.SelectedCategoryIndex == HardwareTelemetryViewModel.CategoryIndex)
                OnPropertyChanged(nameof(HardwareEditingStatus));
        };
        if (Settings.RememberLastConnection)
        {
            _selectedPort = new SerialEndpointInfo(_appSettings.LoadLastConnectionEndpoint(), _appSettings.LoadLastConnectionEndpoint());
            _selectedBaud = _appSettings.LoadLastConnectionBaud();
        }
        RefreshPorts();
        UpdateConfigurationEditingState();
        UpdatePendingChanges();
        UpdateCommissioningHealth();
        UpdateDashboard();

#if VEKTOR_DESKTOP_HOST
        InitializeMcp();
#endif

        _connection.HeartbeatReceived += heartbeat => Dispatcher.UIThread.Post(() => ReceiveHeartbeat(heartbeat));
        _connection.VehicleRebootDetected += evidence =>
        {
            // The connection has already quarantined non-heartbeat traffic by the time
            // this callback runs on the reader thread. Stop accepting queued telemetry too.
            _acceptTelemetry = false;
            Dispatcher.UIThread.Post(() => HandleVehicleReboot(evidence));
        };

        // Bulk PARAM_VALUE traffic never floods the dispatcher. MavlinkParameterService
        // suppresses per-value notifications while synchronizing and publishes live
        // readbacks/updates only after the authoritative snapshot exists.
        _parameterService.ParameterUpdated += parameter =>
        {
            var generation = Volatile.Read(ref _vehicleSessionGeneration);
            Dispatcher.UIThread.Post(() =>
            {
                if (generation != _vehicleSessionGeneration || !_acceptTelemetry || !_connection.IsVehicleSessionActive) return;
                if (OperatingSystem.IsBrowser() && _parameterDownloadActive)
                {
                    _deferredParameterUpdates[parameter.Name] = parameter;
                    return;
                }
                ApplyParameterUpdate(parameter);
            });
        };

        // High-rate telemetry never posts one dispatcher work item per MAVLink packet.
        // Reader-thread handlers only replace the latest sample. A ~60 Hz UI timer
        // consumes that state, keeping the serial decoder independent of rendering load.
        _connection.RawImuReceived += value => { if (_acceptTelemetry) lock (_telemetryGate) _pendingRawImu = value; };
        _connection.AttitudeReceived += value => { if (_acceptTelemetry) lock (_telemetryGate) _pendingAttitude = value; };
        _connection.RcChannelsReceived += value =>
        {
            if (!_acceptTelemetry) return;
            var now = DateTimeOffset.UtcNow;
            for (var i = 0; i < 18; i++)
            {
                var valid = i < value.Count && i < value.Channels.Length && value.Channels[i] != 0 && value.Channels[i] != ushort.MaxValue;
                if (valid) _signals.Set($"RC{i + 1}", value.Channels[i], "us", now);
                else _signals.Remove($"RC{i + 1}");
            }
            lock (_telemetryGate) _pendingRcChannels = value;
        };
        _connection.NamedValueStringReceived += value =>
        {
            if (!_acceptTelemetry) return;
            if (value.Name == "RC_PROTO")
                lock (_telemetryGate) _pendingRcProtocol = value;
        };
        _connection.NamedValueFloatReceived += value =>
        {
            var generation = Volatile.Read(ref _vehicleSessionGeneration);
            if (!_acceptTelemetry) return;
            if (RpmViewModel.IsRpmKey(value.Name) || value.Name is "VRPM1_STAT" or "VRPM2_STAT")
            {
                lock (_telemetryGate)
                {
                    // Preserve sampled level changes between UI refreshes; bound a stalled UI backlog.
                    while (_pendingRpmFloats.Count >= 2048) _pendingRpmFloats.Dequeue();
                    _pendingRpmFloats.Enqueue((value, DateTimeOffset.UtcNow));
                }
                return;
            }
            if (HardwareEnergyViewModel.IsVoltageKey(value.Name))
            {
                // Preserve NaN and reception time while coalescing each rail independently.
                lock (_telemetryGate) _pendingEnergyFloats[value.Name] = (value, DateTimeOffset.UtcNow);
                return;
            }
            if (value.Name is "VSP1_TDIR" or "VSP1_TMAG" or "VSP2_TDIR" or "VSP2_TMAG" or
                "VSP1_AUTH" or "VSP2_AUTH" or "VSP1_VST" or "VSP2_VST")
            {
                // Preserve NaN. The mapper deliberately reports NaN direction at
                // neutral and NaN for both fields when the estimate is invalid.
                lock (_telemetryGate) _pendingVspMapperFloats[value.Name] = value;
                return;
            }
            if (value.Name.StartsWith("VFN", StringComparison.Ordinal))
            {
                // Keep NaN: VFNn_IN=NaN indicates missing/invalid input.
                lock (_telemetryGate) _pendingFunctionFloats[value.Name] = value;
                return;
            }
            if (NavigationViewModel.IsNavigationKey(value.Name))
            {
                lock (_telemetryGate)
                {
                    if (!_acceptTelemetry || generation != Volatile.Read(ref _vehicleSessionGeneration)) return;
                    if (_pendingNavigation.Count >= 1024) _pendingNavigation.Clear();
                    _pendingNavigation.Enqueue((value, DateTimeOffset.UtcNow));
                }
                return;
            }
            if (AzipodStatusViewModel.IsTelemetryKey(value.Name))
            {
                lock (_telemetryGate)
                {
                    if (!_acceptTelemetry || generation != Volatile.Read(ref _vehicleSessionGeneration)) return;
                    if (AzipodStatusViewModel.ValidTelemetry(value.Name, value.Value)) _signals.Set(value.Name, value.Value);
                    else _signals.Remove(value.Name);
                }
                return;
            }
            if (ThrusterViewModel.IsTelemetryKey(value.Name))
            {
                if (ThrusterViewModel.ValidTelemetry(value.Name, value.Value)) _signals.Set(value.Name, value.Value);
                else
                {
                    _signals.Remove(value.Name);
                    if (value.Name.EndsWith("_PWM", StringComparison.Ordinal)) _signals.Remove(value.Name[..6] + ".OUT");
                    return;
                }
            }
            if (value.Name is "OMNI1_PWM" or "OMNI2_PWM" or "OMNI_ARM")
            {
                lock (_telemetryGate)
                {
                    if (!_acceptTelemetry || generation != Volatile.Read(ref _vehicleSessionGeneration)) return;
                    if (float.IsFinite(value.Value)) _signals.Set(value.Name,value.Value);
                    else _signals.Remove(value.Name);
                }
            }
            if (!float.IsFinite(value.Value)) return;
            var endpoint = value.Name switch
            {
                "VSP1_XA" => "VSP1.OUT1",
                "VSP1_YA" => "VSP1.OUT2",
                "VSP2_XA" => "VSP2.OUT1",
                "VSP2_YA" => "VSP2.OUT2",
                "OMNI1_PWM" => "OMNI1.MOT_OUT",
                "OMNI2_PWM" => "OMNI2.MOT_OUT",
                "THRBOW_PWM" => "THRBOW.OUT",
                "THRSTN_PWM" => "THRSTN.OUT",
                _ => null
            };
            if (endpoint is not null) _signals.Set(endpoint, value.Value, "us");
        };
        _connection.ServoOutputsReceived += value =>
        {
            if (!_acceptTelemetry) return;
            var now = DateTimeOffset.UtcNow;
            var offset = value.Port * 16;
            for (var i = 0; i < value.Outputs.Length && offset + i < 32; i++)
            {
                var name = $"PWM{offset + i + 1}";
                if (value.Outputs[i] != 0) _signals.Set(name, value.Outputs[i], "us", now);
                else _signals.Remove(name);
            }
            lock (_telemetryGate)
            {
                if (!_acceptTelemetry) return;
                _pendingServoOutputs = value;
                if (value.IsVehicleComponent && value.Port == 0) _azipodServoOutputs = (value, now);
            }
        };
        _connection.GpsRawReceived += value => { if (_acceptTelemetry) lock (_telemetryGate) _pendingGpsRaw = value; };
        _connection.GlobalPositionReceived += value => QueueNavigationSample(ref _pendingGlobalPosition, value);
        _connection.SystemStatusReceived += value => { if (_acceptTelemetry) lock (_telemetryGate) _pendingSystemStatus = value; };
        _connection.EkfStatusReportReceived += value => QueueNavigationSample(ref _pendingEkfStatus, value);
        _connection.EstimatorStatusReceived += value => QueueNavigationSample(ref _pendingEstimatorStatus, value);
        _connection.StatusTextReceived += value =>
        {
            if (!_acceptTelemetry) return;
            lock (_telemetryGate) _pendingStatusTexts.Enqueue(value);
        };

        // These are low-rate state changes and can update immediately, but still belong
        // to the active vehicle epoch and must not leak across a session reset.
        _connection.AutopilotVersionReceived += value =>
        {
            var generation = Volatile.Read(ref _vehicleSessionGeneration);
            Dispatcher.UIThread.Post(() =>
            {
                if (generation == _vehicleSessionGeneration && _acceptTelemetry && _connection.IsVehicleSessionActive)
                {
                    Hardware.Receive(value);
                    Hardware.Storage.UpdateVehicleSupport(true, value.Capabilities);
                }
            });
        };
        _connection.ConnectionEnded += message => Dispatcher.UIThread.Post(async () =>
        {
            var endpoint = SelectedPort.Endpoint;
            var baud = SelectedBaud;
            Message = $"Transport ended · {message}";
            await DisconnectAsync(force: true, cancelAutoReconnect: false);
            if (Settings.AutoReconnect) BeginAutoReconnect(endpoint, baud);
        });

        _statusTimer.Tick += (_, _) =>
        {
            Hardware.Mavlink.Flush();
            Hardware.CanExplorer.Refresh(_connection.IsVehicleSessionActive && HasHeartbeat,
                _connection.SelectedVehicle?.Version ?? 0, _connection.SelectedVehicle?.Autopilot ?? 0);
            UpdateHeartbeatStatus();
            if (_selectedAzipodTest != 0 || AzipodTestBusy) RefreshAzipodTests();
            UpdateLinkStatistics();
            var now = DateTimeOffset.UtcNow;
            Hardware.Energy.RefreshFreshness(now);
            Hardware.Rpm.RefreshFreshness(now);
            VesselPreview.RefreshTelemetryFreshness(now);
            RefreshOmniNavigationSummary();
            Vsp1.RefreshMappedThrustFreshness(now);
            Vsp1.RefreshAuthorityFreshness(now);
            Vsp1Governor.RefreshFreshness(now);
            Vsp2Governor.RefreshFreshness(now);
            Vsp2.RefreshMappedThrustFreshness(now);
            Vsp2.RefreshAuthorityFreshness(now);
            Navigation.Publish(now);
            _ = PollNavigationModeAsync(now);
            Functions.RefreshLive(Routing);
            RefreshSignalTelemetryPresentation(force: true);
            UpdateCommissioningHealth();
            UpdateDashboard();
        };
        _telemetryUiTimer.Tick += (_, _) => FlushTelemetryToUi();
        _statusTimer.Start();
        if (!OperatingSystem.IsBrowser() || IsConnected) _telemetryUiTimer.Start();
    }

    public ThrusterViewModel BowThruster { get; }
    public ThrusterViewModel SternThruster { get; }
    public FunctionsViewModel Functions { get; }
    public RoutingViewModel Routing { get; }
    internal SequencerViewModel Sequencer { get; }
    public ParametersViewModel Parameters { get; } = new();
    public HardwareViewModel Hardware { get; }
    public SettingsViewModel Settings { get; } = new();
    public DashboardViewModel Dashboard { get; }
    public VspUnitPresentationViewModel Vsp1 { get; } = new("VSP1");
    public VspUnitPresentationViewModel Vsp2 { get; } = new("VSP2");
    public VesselPreviewViewModel VesselPreview { get; }
    public VesselPreviewViewModel CommissioningAftPreview { get; }
    public VesselPreviewViewModel CommissioningVwtPreview { get; }
    public VesselPreviewViewModel CommissioningFerryPreview { get; }
    public PwmOutputParametersViewModel PwmParameters { get; }
    public VspLiveParametersViewModel VspParameters { get; }
    public VspAllocatorSettingsViewModel VspAllocatorSettings { get; }
    public VspGovernorViewModel VspGovernor { get; }
    public VspGovernorStatusViewModel Vsp1Governor { get; } = new();
    public VspGovernorStatusViewModel Vsp2Governor { get; } = new();
    public VspVectorSettingsViewModel Vsp1Vector { get; }
    public VspVectorSettingsViewModel Vsp2Vector { get; }
    // The detached virtual RC window may send ONLY while the current vehicle
    // session is active. No transmitter timer is owned by this application VM.
    public bool CanSendVirtualRc => IsConnected && HasHeartbeat && _connection.CanSendVirtualRc;
    public Task SendVirtualRcAsync(ushort[] channels, CancellationToken cancellationToken)
    {
        if (!CanSendVirtualRc) throw new InvalidOperationException("Virtual RC requires a connected vehicle.");
        return _connection.SendRcChannelsOverrideAsync(channels, cancellationToken);
    }

    public NavigationViewModel Navigation { get; } = new();
    public NotificationCenterViewModel Notifications { get; } = new();
    public ChangeHistoryViewModel ChangeHistory { get; } = new();

    public int PendingChangesCount
    {
        get => _pendingChangesCount;
        private set
        {
            if (!SetField(ref _pendingChangesCount, value)) return;
            OnPropertyChanged(nameof(HasPendingChanges));
            OnPropertyChanged(nameof(PendingChangesText));
            OnPropertyChanged(nameof(SpecialistPendingStatus));
        }
    }

    public bool HasPendingChanges => PendingChangesCount > 0;
    public string PendingChangesText => PendingChangesCount == 1 ? "1 pending" : $"{PendingChangesCount} pending";
    public string PendingChangesSummary { get => _pendingChangesSummary; private set => SetField(ref _pendingChangesSummary, value); }

    public ObservableCollection<SerialEndpointInfo> Ports { get; } = [];
    public int[] BaudRates { get; } = [115200, 57600, 921600, 38400];

    public SerialEndpointInfo SelectedPort
    {
        get => _selectedPort;
        set
        {
            if (value is null || !SetField(ref _selectedPort, value)) return;
            OnPropertyChanged(nameof(IsSerialConnection));
            if (Settings.RememberLastConnection) _appSettings.SaveLastConnection(value.Endpoint, SelectedBaud);
        }
    }
    public int SelectedBaud
    {
        get => _selectedBaud;
        set
        {
            if (!SetField(ref _selectedBaud, value)) return;
            if (Settings.RememberLastConnection) _appSettings.SaveLastConnection(SelectedPort.Endpoint, value);
        }
    }
    public bool IsSerialConnection => !SelectedPort.Endpoint.StartsWith("udp:", StringComparison.OrdinalIgnoreCase);
    public VehicleConnectionState ConnectionState
    {
        get => _connectionState;
        private set
        {
            if (!SetField(ref _connectionState, value)) return;
            RefreshAzipodCalibration();
            RefreshVesselSelection();
            OnPropertyChanged(nameof(ConnectionStatus));
            OnPropertyChanged(nameof(ConnectionIndicatorBrush));
            OnPropertyChanged(nameof(IsVehicleReady));
            OnPropertyChanged(nameof(ConnectionStatus));
            OnPropertyChanged(nameof(ConnectionIndicatorBrush));
            OnPropertyChanged(nameof(ConnectionActionLabel));
            OnPropertyChanged(nameof(ConnectionActionTooltip));
            OnPropertyChanged(nameof(CanToggleConnection));
            OnPropertyChanged(nameof(CanConfigureConnection));
            OnPropertyChanged(nameof(CanEditVehicleConfiguration));
            OnPropertyChanged(nameof(SpecialistEditingStatus));
            OnPropertyChanged(nameof(CanEditThrusterTelemetry));
            Parameters.CanEdit = value == VehicleConnectionState.Ready && !IsConfigurationLocked;
            PwmParameters.SetEditable(value == VehicleConnectionState.Ready && !IsConfigurationLocked);
        }
    }
    public string ConnectionStatus => IsAutoReconnecting ? UiLanguage.Text("Reconnecting") : UiLanguage.Text(ConnectionState switch
    {
        VehicleConnectionState.Disconnected => "Disconnected",
        VehicleConnectionState.Connecting => "Connecting",
        VehicleConnectionState.AwaitingHeartbeat => "Waiting for heartbeat",
        VehicleConnectionState.HeartbeatAcquired => "Heartbeat acquired",
        VehicleConnectionState.SyncingParameters => "Syncing parameters",
        VehicleConnectionState.Ready => "Ready",
        VehicleConnectionState.Degraded => "Degraded",
        VehicleConnectionState.Lost => "Heartbeat lost",
        _ => ConnectionState.ToString()
    });
    public IBrush ConnectionIndicatorBrush => IsAutoReconnecting ? Brushes.SteelBlue : ConnectionState switch
    {
        VehicleConnectionState.Ready => Brushes.SeaGreen,
        VehicleConnectionState.Degraded => Brushes.DarkOrange,
        VehicleConnectionState.Lost => Brushes.IndianRed,
        VehicleConnectionState.Disconnected => Brushes.Gray,
        _ => Brushes.SteelBlue
    };

    public bool IsAutoReconnecting
    {
        get => _isAutoReconnecting;
        private set
        {
            if (!SetField(ref _isAutoReconnecting, value)) return;
            RefreshAzipodCalibration();
            RefreshVesselSelection();
            OnPropertyChanged(nameof(ConnectionStatus));
            OnPropertyChanged(nameof(ConnectionIndicatorBrush));
            OnPropertyChanged(nameof(ConnectionActionLabel));
            OnPropertyChanged(nameof(ConnectionActionTooltip));
            OnPropertyChanged(nameof(CanToggleConnection));
            OnPropertyChanged(nameof(CanConfigureConnection));
        }
    }
    public string ConnectionActionLabel => IsAutoReconnecting ? UiLanguage.Text("Cancel reconnect") : UiLanguage.Text(ConnectionState switch
    {
        VehicleConnectionState.Disconnected => "Connect",
        VehicleConnectionState.Connecting => "Connecting",
        _ => "Disconnect"
    });
    public string ConnectionActionTooltip => IsAutoReconnecting ? UiLanguage.Text("Cancel automatic reconnect") : UiLanguage.Text(ConnectionState == VehicleConnectionState.Disconnected
        ? "Connect to the selected endpoint"
        : "Disconnect the current link");
    public bool CanToggleConnection => !Hardware.FirmwareUpdater.IsFlashing &&
        (IsAutoReconnecting || ConnectionState != VehicleConnectionState.Connecting);
    public bool CanConfigureConnection => ConnectionState == VehicleConnectionState.Disconnected && !IsAutoReconnecting;
    public string HeartbeatStatus { get => _heartbeatStatus; private set => SetField(ref _heartbeatStatus, value); }
    public string ProtocolStatus { get => _protocolStatus; private set => SetField(ref _protocolStatus, value); }
    public string SystemStatus { get => _systemStatus; private set => SetField(ref _systemStatus, value); }
    public string PacketRateStatus { get => _packetRateStatus; private set => SetField(ref _packetRateStatus, value); }
    public string Message
    {
        get => UiLanguage.Text(_message);
        private set
        {
            if (!SetField(ref _message, value)) return;
            // Parameter synchronization has its own single progress toast. Avoid a second
            // plain "Downloading..." toast beside it while still updating the status bar.
            if (_parameterDownloadActive && value.StartsWith("Downloading", StringComparison.OrdinalIgnoreCase)) return;
            Notifications.Publish(value, ClassifyNotification(value), IsPersistentNotification(value));
        }
    }

    public void ReportStatus(string message)
    {
        if (!string.IsNullOrWhiteSpace(message)) Message = message;
    }

    private void LanguageChanged(object? sender, EventArgs e)
    {
        Hardware.FirmwareUpdater.RefreshLanguage();
        OnPropertyChanged(nameof(ConnectionStatus));
        OnPropertyChanged(nameof(ConnectionActionLabel));
        OnPropertyChanged(nameof(ConnectionActionTooltip));
        OnPropertyChanged(nameof(Message));
        OnPropertyChanged(nameof(ConfigurationLockLabel));
        OnPropertyChanged(nameof(ConfigurationLockTooltip));
        OnPropertyChanged(nameof(SpecialistEditingStatus));
        OnPropertyChanged(nameof(HardwareEditingStatus));
        OnPropertyChanged(nameof(AzipodEditingStatus));
        Azi1Test.RefreshLanguage();
        Azi2Test.RefreshLanguage();
        RefreshAzipodTests();
        OnPropertyChanged(nameof(SpecialistPendingStatus));
        Routing.Commissioning.RefreshLanguage();
        RefreshPropulsionPresentation();
        Dashboard.RefreshLanguage();
        Hardware.CanExplorer.RefreshLanguage();
        Hardware.Energy.RefreshLanguage();
        Hardware.Rpm.RefreshLanguage();
        Hardware.Telemetry.RefreshLanguage();
        Navigation.RefreshLanguage();
    }
    public bool IsConnected
    {
        get => _isConnected;
        private set
        {
            if (!SetField(ref _isConnected, value)) return;
            if (OperatingSystem.IsBrowser())
            {
                if (value) _telemetryUiTimer.Start();
                else _telemetryUiTimer.Stop();
            }
            DisplayAwakeService.Update(Settings.KeepDisplayAwakeMode, value);
        }
    }
    public bool HasHeartbeat { get => _hasHeartbeat; private set => SetField(ref _hasHeartbeat, value); }
    public int? Vsp1RodXTelemetry { get => _vsp1RodXTelemetry; private set => SetField(ref _vsp1RodXTelemetry, value); }
    public int? Vsp1RodYTelemetry { get => _vsp1RodYTelemetry; private set => SetField(ref _vsp1RodYTelemetry, value); }
    public int? Vsp2RodXTelemetry { get => _vsp2RodXTelemetry; private set => SetField(ref _vsp2RodXTelemetry, value); }
    public int? Vsp2RodYTelemetry { get => _vsp2RodYTelemetry; private set => SetField(ref _vsp2RodYTelemetry, value); }
    public decimal? ThrusterTelemetryRateHz
    {
        get => _thrusterTelemetryRateHz;
        set
        {
            if (!SetField(ref _thrusterTelemetryRateHz, value) || _applyingThrusterParameterState || value is null) return;
            VspParameters.TryEditGlobal("THR_TEL_HZ", (double)value.Value);
        }
    }
    public bool HasThrusterTelemetryRateParameter
    {
        get => _hasThrusterTelemetryRateParameter;
        private set
        {
            if (!SetField(ref _hasThrusterTelemetryRateParameter, value)) return;
            OnPropertyChanged(nameof(CanEditThrusterTelemetry));
        }
    }
    public string ThrusterTelemetryFeedback => VspParameters.TryReadGlobalStatus("THR_TEL_HZ", out var status) &&
        status is not ("Vehicle value" or "Matches vehicle" or "Not reported by firmware") ? UiLanguage.Text(status) : "";
    public bool IsVehicleReady => ConnectionState == VehicleConnectionState.Ready;
    public bool IsConfigurationLocked
    {
        get => _isConfigurationLocked;
        private set
        {
            if (!SetField(ref _isConfigurationLocked, value)) return;
            OnPropertyChanged(nameof(ConfigurationEditingEnabled));
            OnPropertyChanged(nameof(ConfigurationLockLabel));
            OnPropertyChanged(nameof(ConfigurationLockTooltip));
            OnPropertyChanged(nameof(CanEditVehicleConfiguration));
            OnPropertyChanged(nameof(SpecialistEditingStatus));
            OnPropertyChanged(nameof(CanEditThrusterTelemetry));
            UpdateConfigurationEditingState();
        }
    }
    public bool ConfigurationEditingEnabled => !IsConfigurationLocked;
    public bool CanEditVehicleConfiguration => ConfigurationEditingEnabled && IsVehicleReady;
    public string SpecialistEditingStatus => IsConfigurationLocked
        ? UiLanguage.ResourceText("SpecialistEditingLocked")
        : IsVehicleReady ? UiLanguage.ResourceText("SpecialistEditingAvailable")
                         : UiLanguage.ResourceText("SpecialistEditingOffline");
    // Serial configuration needs a synchronized parameter set, independent of
    // whether optional router/function initialization succeeded.
    private bool CanConfigureSerialPorts => !IsConfigurationLocked && CanUseCurrentVehicleSession() &&
        Parameters.IsComplete && !_vehicleSessionSyncing && !_parameterDownloadActive;
    public string HardwareEditingStatus => Hardware.SelectedCategoryIndex switch
    {
        SerialPortManagerViewModel.CategoryIndex => HardwareParameterEditingStatus(CanConfigureSerialPorts),
        HardwareTelemetryViewModel.CategoryIndex => HardwareParameterEditingStatus(Hardware.Telemetry.CanEditMappings),
        _ => SpecialistEditingStatus
    };
    private string HardwareParameterEditingStatus(bool available) => UiLanguage.ResourceText(IsConfigurationLocked
        ? "SpecialistEditingLocked" : available ? "SpecialistEditingAvailable" : "SpecialistEditingOffline");
    public string SpecialistPendingStatus => HasPendingChanges ? PendingChangesText : UiLanguage.ResourceText("SpecialistHeaderNoChanges");
    public bool CanEditThrusterTelemetry => CanEditVehicleConfiguration && HasThrusterTelemetryRateParameter;
    public string ConfigurationLockLabel => IsConfigurationLocked ? UiLanguage.Text("Locked") : UiLanguage.Text("Edit");
    public string ConfigurationLockTooltip => IsConfigurationLocked
        ? UiLanguage.Text("Configuration editing is locked. Click to unlock for this session.")
        : UiLanguage.Text("Configuration editing is unlocked. Click to lock edits for this session.");

    public void ToggleConfigurationLock()
    {
        if (!IsConfigurationLocked && HasPendingChanges)
        {
            Message = "Apply or finish pending changes before locking configuration editing";
            return;
        }
        IsConfigurationLocked = !IsConfigurationLocked;
        Message = IsConfigurationLocked ? "Configuration editing locked" : "Configuration editing unlocked";
    }

    public bool ShouldWarnBeforeExit => Settings.WarnBeforeExit && (IsConnected || HasPendingChanges);
    public string ExitWarningText => IsConnected && HasPendingChanges
        ? UiLanguage.ResourceText("ExitVektorConnectedPending")
        : HasPendingChanges ? UiLanguage.ResourceText("ExitVektorPending")
        : UiLanguage.ResourceText("ExitVektorConnected");

    private void UpdateConfigurationEditingState()
    {
        var enabled = !IsConfigurationLocked;
        Routing.SetEditingAllowed(enabled);
        Sequencer.NotifyPermissionsChanged();
        Functions.SetEditingAllowed(enabled);
        Parameters.CanEdit = IsVehicleReady && enabled;
        PwmParameters.SetEditable(IsVehicleReady && enabled);
        Hardware.SetConfigurationEditingEnabled(enabled);
        Hardware.SetSerialConfigurationAvailable(CanConfigureSerialPorts);
        Hardware.Telemetry.SetPermissions(IsConnected, CanConfigureSerialPorts && !_heartbeatDegraded,
            CanUseCurrentVehicleSession() && !_vehicleSessionSyncing && !_parameterDownloadActive);
        OnPropertyChanged(nameof(HardwareEditingStatus));
        Vsp1Vector.SetEditingAllowed(CanEditVehicleConfiguration);
        Vsp2Vector.SetEditingAllowed(CanEditVehicleConfiguration);
        BowThruster.RefreshSettings();
        VspAllocatorSettings.Refresh();
        VspGovernor.Refresh();
        SternThruster.RefreshSettings();
        RefreshAzipodCalibration();
        RefreshAzipodTests();
    }

    private void UpdatePendingChanges()
    {
        // A Functions-origin input assignment temporarily exists as both a modified RT row
        // and an in-flight function synchronization. Count it once in the global indicator.
        var routeCount = Math.Max(0, Routing.ModifiedCount - Functions.FunctionRouteSyncCount);
        var pwmCount = PwmParameters.PendingWriteCount;
        var vspCount = VspParameters.PendingWriteCount;
        var parameterCount = Parameters.PendingWriteCount;
        var serialCount = Hardware.SerialManager.PendingWriteCount;
        var telemetryCount = Hardware.Telemetry.PendingWriteCount;
        var functionCount = Functions.PendingCount;
        var timedActionCount = Sequencer.TimedAction.IsDirty || Sequencer.TimedAction.IsBusy ? 1 : 0;
        PendingChangesCount = routeCount + pwmCount + vspCount + parameterCount + serialCount + functionCount + telemetryCount + timedActionCount;

        var parts = new List<string>(5);
        if (routeCount > 0) parts.Add($"{routeCount} route change{(routeCount == 1 ? "" : "s")}");
        if (functionCount > 0) parts.Add($"{functionCount} function edit{(functionCount == 1 ? "" : "s")}");
        if (pwmCount > 0) parts.Add($"{pwmCount} PWM edit{(pwmCount == 1 ? "" : "s")}");
        if (vspCount > 0) parts.Add($"{vspCount} propulsion write{(vspCount == 1 ? "" : "s")}");
        if (parameterCount > 0) parts.Add($"{parameterCount} parameter edit{(parameterCount == 1 ? "" : "s")}");
        if (serialCount > 0) parts.Add($"{serialCount} serial edit{(serialCount == 1 ? "" : "s")}");
        if (telemetryCount > 0) parts.Add(VektorTelemetryCatalog.Text("VtelPendingCount", telemetryCount));
        if (timedActionCount > 0) parts.Add(UiLanguage.ResourceText("SeqTimedPending"));
        PendingChangesSummary = parts.Count == 0 ? "No pending changes" : "Pending: " + string.Join(" · ", parts);
    }

    private void UpdateCommissioningHealth()
    {
        var serial = Hardware.SerialManager;
        var activeRcChannels = Hardware.RcChannels.Count(channel => string.Equals(channel.State, "Active", StringComparison.Ordinal));
        var configuredPwm = PwmParameters.Outputs.Count(output => output.CanEdit);
        var invalidPwm = PwmParameters.Outputs.Count(output => output.CanEdit && output.IsInvalid);
        var activePwm = PwmParameters.Outputs.Count(output => string.Equals(output.State, "Active", StringComparison.Ordinal));

        Routing.Commissioning.Update(new CommissioningHealthSnapshot(
            TransportConnected: IsConnected,
            HasHeartbeat: HasHeartbeat,
            LinkDegraded: ConnectionState == VehicleConnectionState.Degraded,
            VehicleReady: IsVehicleReady,
            HasParameterSnapshot: Routing.HasVehicleSnapshot,
            AvailableSerialPorts: serial.AvailablePortCount,
            RcInputPorts: serial.ConfiguredRcInputCount,
            RcProtocol: serial.DetectedRcProtocol,
            RcSignalActive: serial.RcSignalActive,
            ActiveRcChannels: activeRcChannels,
            ConfiguredPwmOutputs: configuredPwm,
            InvalidPwmOutputs: invalidPwm,
            ActivePwmOutputs: activePwm,
            RouteCount: Routing.RouteCount,
            RoutingValid: Routing.IsConfigurationValid,
            ModifiedRoutes: Routing.ModifiedCount,
            RebootRequired: serial.HasRebootRequired || PropulsionRebootRequired));
    }

    /// <summary>
    /// Called by the main navigation shell whenever the Functions tab becomes active or
    /// inactive. When automatic VFN telemetry management is disabled, navigation is
    /// deliberately side-effect free and the vehicle parameter is left untouched.
    /// </summary>
    public void SetFunctionsSectionActive(bool active)
    {
        if (_functionsSectionActive == active)
        {
            // Re-apply on initial binding/vehicle refresh without manufacturing a tab
            // transition; this is a no-op when automatic control is disabled.
            ApplyFunctionTelemetrySectionPolicy();
            return;
        }

        _functionsSectionActive = active;
        ApplyFunctionTelemetrySectionPolicy();
    }

    private void ApplyFunctionTelemetrySectionPolicy()
    {
        if (!Settings.AutoControlVfnTelemetry) return;
        var requestedHz = _functionsSectionActive ? Settings.DefaultVfnTelemetryRateHz : 0;
        Functions.RequestTelemetryRate(requestedHz, immediate: true);
    }

    private void UpdateDashboard()
    {
        var serial = Hardware.SerialManager;
        var activeRcChannels = Hardware.RcChannels.Count(channel => string.Equals(channel.State, "Active", StringComparison.Ordinal));
        var configuredPwm = PwmParameters.Outputs.Count(output => output.CanEdit);
        var activePwm = PwmParameters.Outputs.Count(output => string.Equals(output.State, "Active", StringComparison.Ordinal));
        var rcValues = Hardware.RcChannels
            .Select(channel => new DashboardValueBar(
                channel.DisplayLabel, channel.Value, 1000, 2000, channel.PulseBarValue,
                string.Equals(channel.State, "Active", StringComparison.Ordinal)))
            .ToArray();
        var pwmValues = PwmParameters.Outputs
            .Select(output => new DashboardValueBar(
                output.DisplayLabel, output.Value, output.PulseBarMinimum, output.PulseBarMaximum, output.PulseBarValue,
                string.Equals(output.State, "Active", StringComparison.Ordinal)))
            .ToArray();

        var vsp1State = BuildDashboardVspState(1, Vsp1RodXTelemetry, Vsp1RodYTelemetry);
        var vsp2State = BuildDashboardVspState(2, Vsp2RodXTelemetry, Vsp2RodYTelemetry);
        if (HasHeartbeat)
        {
            ApplyVspPresentation(Vsp1, vsp1State);
            ApplyVspPresentation(Vsp2, vsp2State);
        }

        var snapshot = new DashboardHealthSnapshot(
            ConnectionStatus: ConnectionStatus,
            HeartbeatStatus: HeartbeatStatus,
            SystemStatus: SystemStatus,
            LinkDegraded: ConnectionState == VehicleConnectionState.Degraded,
            VehicleReady: IsVehicleReady,
            RcProtocol: Hardware.RcProtocol,
            RcSignalActive: serial.RcSignalActive,
            ActiveRcChannels: activeRcChannels,
            RcSummary: Hardware.RcSummary,
            RcValues: rcValues,
            RouteCount: Routing.RouteCount,
            ModifiedRoutes: Routing.ModifiedCount,
            RoutingValid: Routing.IsConfigurationValid,
            ConfiguredPwmOutputs: configuredPwm,
            ActivePwmOutputs: activePwm,
            PwmSummary: Hardware.PwmSummary,
            PwmValues: pwmValues,
            Vsp1: vsp1State,
            Vsp2: vsp2State,
            GpsStatus: Hardware.GpsStatus,
            GpsPosition: Hardware.GpsPosition,
            GpsMotion: Hardware.GpsMotion,
            AvailableSerialPorts: serial.AvailablePortCount,
            RcInputPorts: serial.ConfiguredRcInputCount,
            RebootRequired: serial.HasRebootRequired || PropulsionRebootRequired,
            PendingChanges: PendingChangesCount);

        PublishDashboardValues(snapshot);
        _dashboardValues.FlushMavlink();
        RefreshDashboardValueChoices();
        if (!OperatingSystem.IsBrowser() || _browserActivePage is null or "DashboardTab")
            Dashboard.Update(snapshot);
    }

    private void PublishDashboardValues(DashboardHealthSnapshot snapshot)
    {
        _dashboardValues.Publish("app:connection", "Connection state", snapshot.ConnectionStatus);
        _dashboardValues.Publish("app:heartbeat", "Heartbeat", snapshot.HeartbeatStatus);
        _dashboardValues.Publish("app:system", "System state", snapshot.SystemStatus);
        _dashboardValues.Publish("app:rc-protocol", "RC protocol", snapshot.RcProtocol);
        _dashboardValues.Publish("app:rc-active", "Active RC channels", snapshot.ActiveRcChannels.ToString());
        _dashboardValues.Publish("app:routes", "Active routes", snapshot.RouteCount.ToString());
        _dashboardValues.Publish("app:route-pending", "Pending route changes", snapshot.ModifiedRoutes.ToString());
        _dashboardValues.Publish("app:pwm-active", "Active PWM outputs", snapshot.ActivePwmOutputs.ToString());
        _dashboardValues.Publish("app:pwm-configured", "Configured PWM outputs", snapshot.ConfiguredPwmOutputs.ToString());
        _dashboardValues.Publish("app:gps-status", "GPS status", snapshot.GpsStatus);
        _dashboardValues.Publish("app:gps-position", "GPS position", snapshot.GpsPosition);
        _dashboardValues.Publish("app:gps-motion", "GPS motion", snapshot.GpsMotion);
        _dashboardValues.Publish("app:serial-ports", "Available serial ports", snapshot.AvailableSerialPorts.ToString());
        _dashboardValues.Publish("app:rc-input-ports", "RC input ports", snapshot.RcInputPorts.ToString());
        _dashboardValues.Publish("app:pending-changes", "Pending changes", snapshot.PendingChanges.ToString());
        _dashboardValues.Publish("app:reboot-required", "Reboot required", snapshot.RebootRequired ? "YES" : "NO");
        _dashboardValues.Publish("app:vsp1-x", "VSP1 X", snapshot.Vsp1.X?.ToString() ?? "—");
        _dashboardValues.Publish("app:vsp1-y", "VSP1 Y", snapshot.Vsp1.Y?.ToString() ?? "—");
        _dashboardValues.Publish("app:vsp2-x", "VSP2 X", snapshot.Vsp2.X?.ToString() ?? "—");
        _dashboardValues.Publish("app:vsp2-y", "VSP2 Y", snapshot.Vsp2.Y?.ToString() ?? "—");

        var signalUnit = SignalValueFormatter.Unit(Settings.SignalDisplayMode);
        for (var index = 0; index < snapshot.RcValues.Count; index++)
        {
            var value = snapshot.RcValues[index];
            _dashboardValues.Publish($"app:rc:{index + 1}", value.Label,
                value.IsActive ? SignalValueFormatter.FormatBare(value.Value, Settings.SignalDisplayMode) : "—", signalUnit);
        }
        for (var index = 0; index < snapshot.PwmValues.Count; index++)
        {
            var value = snapshot.PwmValues[index];
            _dashboardValues.Publish($"app:pwm:{index + 1}", value.Label,
                value.IsActive ? SignalValueFormatter.FormatBare(value.Value, Settings.SignalDisplayMode) : "—", signalUnit);
        }
    }

    private void RefreshDashboardValueChoices(bool force = false)
    {
        var version = _dashboardValues.Version;
        if (!force && version == _dashboardValueCatalogVersion) return;
        _dashboardValueCatalogVersion = version;
        Settings.SetDashboardValueSourceChoices(_dashboardValues.GetChoices());
    }

    private static void ApplyVspPresentation(VspUnitPresentationViewModel target, DashboardVspState state)
    {
        target.RodCenterX = state.CenterX;
        target.RodCenterY = state.CenterY;
        target.LimiterRadius = state.LimiterRadius;
        target.DirectionCw = state.DirectionCw;
        target.RodX = state.X ?? state.CenterX;
        target.RodY = state.Y ?? state.CenterY;
    }

    private void ApplyVrsParameterPresentation()
    {
        var active = IsVspWorkspace && VspParameters.TryReadGlobal("VRS_ENABLE", out var enabled) && enabled != 0;
        Vsp1.RollStabilizationActive = active;
        Vsp2.RollStabilizationActive = active;
        if (VspParameters.TryReadGlobal("VSP1_RS_ANG", out var vsp1Angle))
            Vsp1.RollStabilizationAngleDegrees = vsp1Angle;
        if (VspParameters.TryReadGlobal("VSP2_RS_ANG", out var vsp2Angle))
            Vsp2.RollStabilizationAngleDegrees = vsp2Angle;
    }

    private void ApplyThrusterParameterPresentation()
    {
        _applyingThrusterParameterState = true;
        try
        {
            if (VspParameters.TryReadThruster(bow: true, "Midpoint", out var midpoint) &&
                midpoint >= 1000 && midpoint <= 2000)
            {
                VesselPreview.BowThrusterMidpoint = (int)Math.Round(midpoint);
            }

            if (VspParameters.TryReadThruster(bow: true, "Distance", out var distance) &&
                distance >= 0 && distance <= short.MaxValue)
            {
                VesselPreview.BowThrusterDistanceCm = (int)Math.Round(distance);
            }
            HasThrusterTelemetryRateParameter = VspParameters.HasParameter("THR_TEL_HZ");
            OnPropertyChanged(nameof(ThrusterTelemetryFeedback));
            ThrusterTelemetryRateHz = VspParameters.TryReadGlobal("THR_TEL_HZ", out var telemetryRate)
                ? Convert.ToDecimal(telemetryRate)
                : null;
        }
        finally { _applyingThrusterParameterState = false; }
    }

    private DashboardVspState BuildDashboardVspState(int vsp, int? x, int? y)
    {
        var centerX = 1500;
        var centerY = 1500;
        var limiter = 10;
        var directionCw = true;
        if (VspParameters.TryReadKnown(vsp, "RodCenterX", out var cx) && cx is >= 1000 and <= 2000) centerX = (int)Math.Round(cx);
        if (VspParameters.TryReadKnown(vsp, "RodCenterY", out var cy) && cy is >= 1000 and <= 2000) centerY = (int)Math.Round(cy);
        if (VspParameters.TryReadKnown(vsp, "LimiterRadius", out var lim) && lim is >= 10 and <= 250) limiter = (int)Math.Round(lim);
        if (VspParameters.TryReadKnown(vsp, "Direction", out var dir) && dir is 0 or 1) directionCw = dir == 0;
        return new DashboardVspState(x, y, centerX, centerY, limiter, directionCw);
    }

    private static AppNotificationMode ParseNotificationMode(string level) => level switch
    {
        "Important only" => AppNotificationMode.ImportantOnly,
        "All" => AppNotificationMode.All,
        _ => AppNotificationMode.Off
    };

    private static string ParameterDownloadToastKey(int generation) => $"parameter-download-{generation}";

    private void BeginParameterDownloadToast(int generation)
    {
        Notifications.BeginProgress(ParameterDownloadToastKey(generation), "Downloading parameters…");
    }

    private void ReportParameterDownloadProgress(int generation, int received, int expected)
    {
        // The downloader coalesces progress to at most 10 Hz plus completion.

        Dispatcher.UIThread.Post(() =>
        {
            if (!IsCurrentVehicleSession(generation) || !_parameterDownloadActive) return;
            var message = expected > 0
                ? $"Downloading parameters · {received} / {expected} · {(int)Math.Round(received * 100.0 / expected)}%"
                : $"Downloading parameters · {received} received";
            Parameters.ReportDownloadProgress(received, expected);
            Notifications.UpdateProgress(ParameterDownloadToastKey(generation), message, received, expected);
        });
    }

    private void EndParameterDownloadToast(int generation) =>
        Notifications.RemoveProgress(ParameterDownloadToastKey(generation));


    private static AppNotificationSeverity ClassifyNotification(string message)
    {
        if (message.Contains("fail", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("error", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("lost", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("ended", StringComparison.OrdinalIgnoreCase))
            return AppNotificationSeverity.Error;
        if (message.Contains("degraded", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("delayed", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("reboot", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("unavailable", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("pending", StringComparison.OrdinalIgnoreCase))
            return AppNotificationSeverity.Warning;
        if (message.Contains("loaded", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("applied", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("verified", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("recovered", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("complete", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("configured", StringComparison.OrdinalIgnoreCase))
            return AppNotificationSeverity.Success;
        return AppNotificationSeverity.Info;
    }

    private static bool IsPersistentNotification(string message) =>
        message.Contains("heartbeat lost", StringComparison.OrdinalIgnoreCase) ||
        message.Contains("vehicle reboot detected", StringComparison.OrdinalIgnoreCase);

    public void RefreshPorts()
    {
        var selectedEndpoint = SelectedPort.Endpoint;
        Ports.Clear();
        // Browsers have no raw UDP sockets. Only offer the consent-based Web Serial transport.
        if (!OperatingSystem.IsBrowser())
            Ports.Add(new SerialEndpointInfo("udp:14550", "UDP · 14550"));
        foreach (var port in MavlinkConnection.AvailablePorts())
        {
            if (Ports.All(existing => !string.Equals(existing.Endpoint, port.Endpoint, StringComparison.OrdinalIgnoreCase)))
                Ports.Add(port);
        }

        var selected = Ports.FirstOrDefault(port =>
            string.Equals(port.Endpoint, selectedEndpoint, StringComparison.OrdinalIgnoreCase));
        if (selected is null)
        {
            if (OperatingSystem.IsBrowser())
            {
                // Desktop remembers UDP as its default endpoint. Never put it back
                // into Chrome's picker: the browser cannot create UDP sockets.
                selected = Ports.FirstOrDefault();
                if (selected is null)
                {
                    selected = new SerialEndpointInfo("webserial:unavailable", "Web Serial unavailable · Use desktop Chrome / localhost");
                    Ports.Add(selected);
                }
            }
            else
            {
                selected = new SerialEndpointInfo(selectedEndpoint, selectedEndpoint);
                Ports.Add(selected);
            }
        }
        SelectedPort = selected;
    }

    public async Task ToggleConnectionAsync()
    {
        if (!CanToggleConnection) return;
        if (IsAutoReconnecting)
        {
            CancelAutoReconnect();
            if (_connection.IsOpen || IsConnected) await DisconnectAsync(force: true);
            else TransitionTo(VehicleConnectionState.Disconnected);
            Message = UiLanguage.Text("Automatic reconnect cancelled");
            return;
        }
        if (ConnectionState == VehicleConnectionState.Disconnected)
            await ConnectAsync();
        else
            await DisconnectAsync();
    }

    public async Task ConnectAsync()
    {
        if (IsConnected || Hardware.FirmwareUpdater.IsFlashing) return;

        TransitionTo(VehicleConnectionState.Connecting);
        Hardware.Mavlink.Clear();
        ResetVehiclePresentation();
        _heartbeatCount = 0;
        _lastHeartbeat = null;
        PacketRateStatus = "RX — pkt/s · TX — pkt/s";

        try
        {
            var endpoint = SelectedPort.Endpoint.Trim();
            await _connection.ConnectAsync(endpoint, SelectedBaud);
            IsConnected = true;
            TransitionTo(VehicleConnectionState.AwaitingHeartbeat);
            Message = endpoint.StartsWith("udp:", StringComparison.OrdinalIgnoreCase)
                ? $"Listening on {SelectedPort.DisplayName} · waiting for vehicle heartbeat"
                : $"{SelectedPort.DisplayName} at {SelectedBaud} baud · waiting for vehicle heartbeat";
        }
        catch (Exception error)
        {
            IsConnected = false;
            TransitionTo(VehicleConnectionState.Disconnected);
            Message = error.Message;
        }
    }

    private async Task<string?> PrepareFirmwareFlashAsync()
    {
        if (ConnectionState == VehicleConnectionState.Connecting)
            return "FirmwareConnectionBusy";
        if (HasPendingChanges)
            return "FirmwarePendingChanges";

        CancelAutoReconnect();
        if (IsConnected || _connection.IsOpen)
            await DisconnectAsync(force: true);
        else if (ConnectionState != VehicleConnectionState.Disconnected)
            TransitionTo(VehicleConnectionState.Disconnected);
        return null;
    }

    public async Task DisconnectAsync(bool force = false, bool cancelAutoReconnect = true)
    {
        if (cancelAutoReconnect) CancelAutoReconnect();
        if (!force && HasPendingChanges && DateTimeOffset.UtcNow > _disconnectConfirmationUntil)
        {
            _disconnectConfirmationUntil = DateTimeOffset.UtcNow.AddSeconds(5);
            Message = $"{PendingChangesSummary}. Press Disconnect again within 5 seconds to disconnect anyway.";
            return;
        }
        _disconnectConfirmationUntil = default;
        await CloseAzipodTestsAsync();
        // Disable forwarding before the shared MAVLink session is torn down.
        await Hardware.CanExplorer.StopAsync();

        // Increment first so any continuation already queued from the old vehicle epoch
        // becomes a no-op before transport teardown awaits complete.
        Interlocked.Increment(ref _vehicleSessionGeneration);
        _acceptTelemetry = false;
        _vehicleSessionReady = false;
        _vehicleSessionSyncing = false;
        _heartbeatDegraded = false;
        _sessionFaulted = false;
        _parameterDownloadActive = false;
        IsConnected = false;

        await _connection.DisconnectAsync();
        _lastHeartbeat = null;
        _heartbeatCount = 0;
        HasHeartbeat = false;
        ResetVehiclePresentation();
        TransitionTo(VehicleConnectionState.Disconnected);
        HeartbeatStatus = "HB: none";
        PacketRateStatus = "RX — pkt/s · TX — pkt/s";
    }

    private void BeginAutoReconnect(string endpoint, int baud)
    {
        CancelAutoReconnect();
        _autoReconnectCts = new CancellationTokenSource();
        _ = AutoReconnectLoopAsync(endpoint, baud, _autoReconnectCts.Token);
    }

    private void CancelAutoReconnect()
    {
        var cts = _autoReconnectCts;
        _autoReconnectCts = null;
        if (cts is not null)
        {
            try { cts.Cancel(); } catch (ObjectDisposedException) { }
            cts.Dispose();
        }
        IsAutoReconnecting = false;
    }

    private async Task AutoReconnectLoopAsync(string endpoint, int baud, CancellationToken token)
    {
        var delays = new[] { 1, 2, 5, 10, 30 };
        var attempt = 0;
        try
        {
            IsAutoReconnecting = true;
            while (!token.IsCancellationRequested && !IsConnected && Settings.AutoReconnect)
            {
                var seconds = delays[Math.Min(attempt, delays.Length - 1)];
                Message = UiLanguage.Current == "de" ? $"Wiederverbinden in {seconds} s…" : $"Reconnecting in {seconds} s…";
                await Task.Delay(TimeSpan.FromSeconds(seconds), token);
                token.ThrowIfCancellationRequested();

                var existing = Ports.FirstOrDefault(port => string.Equals(port.Endpoint, endpoint, StringComparison.OrdinalIgnoreCase));
                if (existing is null)
                {
                    existing = new SerialEndpointInfo(endpoint, endpoint);
                    Ports.Add(existing);
                }
                SelectedPort = existing;
                SelectedBaud = baud;
                Message = UiLanguage.Current == "de" ? $"Wiederverbinden mit {SelectedPort.DisplayName}…" : $"Reconnecting to {SelectedPort.DisplayName}…";
                await ConnectAsync();
                if (IsConnected)
                {
                    Message = UiLanguage.Current == "de" ? $"Wieder verbunden mit {SelectedPort.DisplayName}" : $"Reconnected to {SelectedPort.DisplayName}";
                    break;
                }
                attempt++;
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            if (_autoReconnectCts is { } current && current.Token == token)
            {
                _autoReconnectCts = null;
                current.Dispose();
                IsAutoReconnecting = false;
            }
        }
    }

    public async Task RefreshParametersAsync()
    {
        if (!CanRefreshParameterSnapshot()) return;
        var generation = Volatile.Read(ref _vehicleSessionGeneration);

        _vehicleSessionSyncing = true;
        _vehicleSessionReady = false;
        _heartbeatDegraded = false;
        _sessionFaulted = false;
        TransitionTo(VehicleConnectionState.SyncingParameters);
        Routing.BeginVehicleOperation("Refreshing complete parameter set");
        _deferredParameterUpdates.Clear();
        Parameters.BeginDownload();
        PwmParameters.SetEditable(false);
        VspParameters.Clear();
        _parameterDownloadActive = true;
        Message = "Downloading complete parameter set";
        BeginParameterDownloadToast(generation);

        try
        {
            var snapshot = await _parameterService.SynchronizeAsync(
                TimeSpan.FromSeconds(OperatingSystem.IsBrowser() ? 45 : 24), recoveryPasses: 4,
                progress: (received, expected) => ReportParameterDownloadProgress(generation, received, expected));
            if (!IsCurrentVehicleSession(generation)) return;

            if (OperatingSystem.IsBrowser())
            {
                if (!await Parameters.CompleteDownloadAsync(snapshot, () => IsCurrentVehicleSession(generation))) return;
            }
            else Parameters.CompleteDownload(snapshot);

            _parameterDownloadActive = false;
            _vehicleSessionSyncing = false;
            _vehicleSessionReady = true;
            _sessionFaulted = false;
            VspParameters.AcceptSnapshot(snapshot);
            Hardware.AcceptParameterSnapshot(snapshot);
            Navigation.AcceptSnapshot(snapshot);
            Navigation.Publish(DateTimeOffset.UtcNow);
            PwmParameters.AcceptSnapshot(snapshot);
            PwmParameters.SetEditable(!IsConfigurationLocked);
            // Only an explicit firmware capability parameter may designate physical pins.
            // PWM1..PWM32 configuration exists on all boards and is NOT a port count.
            _reportedPhysicalPwmCount = PhysicalPwmPorts.FromSnapshot(snapshot);
            RefreshPhysicalPwmPresentation();
            Hardware.FinishHardwareIdentityRequest();
            Sequencer.AcceptSnapshot(snapshot);
            Routing.AcceptVehicleSnapshot(snapshot);
            Functions.AcceptSnapshot(snapshot);
            FlushDeferredParameterUpdates();
            Functions.SetRoutePending(Routing.HasModifiedFunctionRoutes);
            ApplyFunctionTelemetrySectionPolicy();
            TransitionTo(_heartbeatDegraded ? VehicleConnectionState.Degraded : VehicleConnectionState.Ready);
            Message = $"Loaded {snapshot.Count} typed parameters · router rebuilt from vehicle values";
        }
        catch (OperationCanceledException) when (!IsCurrentVehicleSession(generation))
        {
            // Expected when the link is lost, the vehicle reboots, or the user disconnects.
        }
        catch (Exception error)
        {
            if (!IsCurrentVehicleSession(generation)) return;
            _parameterDownloadActive = false;
            _vehicleSessionSyncing = false;
            _vehicleSessionReady = false;
            _sessionFaulted = true;
            Parameters.FailDownload();
            Routing.FailVehicleOperation($"Parameter refresh failed · {error.Message}");
            TransitionTo(VehicleConnectionState.Degraded);
            Message = $"Parameter download failed: {error.Message}";
        }
        finally
        {
            EndParameterDownloadToast(generation);
        }
    }

    private void ReceiveHeartbeat(DeviceHeartbeat heartbeat)
    {
        if (!IsConnected) return;
        _lastHeartbeat = heartbeat.ReceivedAt;
        _heartbeatCount++;
        HasHeartbeat = true;
        ProtocolStatus = $"MAVLink {heartbeat.Version}";
        SystemStatus = $"Sys {heartbeat.SystemId} / Comp {heartbeat.ComponentId}";
        HeartbeatStatus = $"HB #{_heartbeatCount} · 0.0 s ago";

        if (ConnectionState is VehicleConnectionState.AwaitingHeartbeat or VehicleConnectionState.Lost)
        {
            StartVehicleSession(heartbeat, ConnectionState == VehicleConnectionState.Lost
                ? "Heartbeat restored · starting a fresh vehicle session"
                : "Vehicle heartbeat acquired");
            return;
        }

        Hardware.Receive(heartbeat);

        if (ConnectionState == VehicleConnectionState.Degraded && _heartbeatDegraded)
        {
            _heartbeatDegraded = false;
            RestoreActiveSessionState();
            if (!Settings.PoorLinkToleranceEnabled)
                Message = "Heartbeat recovered";
        }
    }

    private void StartVehicleSession(DeviceHeartbeat heartbeat, string reason)
    {
        var generation = Interlocked.Increment(ref _vehicleSessionGeneration);
        _vehicleSessionReady = false;
        _vehicleSessionSyncing = false;
        _heartbeatDegraded = false;
        _sessionFaulted = false;
        _parameterDownloadActive = false;
        _acceptTelemetry = false;

        // This cancels every PARAM/COMMAND transaction from the previous epoch while
        // preserving the open serial/UDP transport and locked target identity.
        _canLink.CancelSession();
        _connection.BeginVehicleSession();
        ResetVehiclePresentation(heartbeat);
        Routing.SetConnectionState(true);
        Sequencer.SetConnection(true);
        _acceptTelemetry = true;
        TransitionTo(VehicleConnectionState.HeartbeatAcquired);
        Message = reason;

        _ = InitializeVehicleAsync(generation);
    }

    private async Task InitializeVehicleAsync(int generation)
    {
        if (!IsCurrentVehicleSession(generation)) return;

        _vehicleSessionSyncing = true;
        TransitionTo(VehicleConnectionState.SyncingParameters);

        // Prime AUTOPILOT_VERSION before parameter decoding when possible. ArduPilot is
        // already known to use C-cast encoding, but other stacks can advertise byte-wise.
        try
        {
            Message = "Reading MAVLink capabilities";
            await _connection.PrimeAutopilotCapabilitiesAsync();
            if (!IsCurrentVehicleSession(generation)) return;
        }
        catch (OperationCanceledException) when (!IsCurrentVehicleSession(generation))
        {
            return;
        }
        catch (Exception error)
        {
            if (!IsCurrentVehicleSession(generation)) return;
            Message = $"Capabilities unavailable ({error.Message}) · continuing with vehicle fallback";
        }

        Routing.BeginVehicleOperation("Downloading parameters before drawing router");
        _deferredParameterUpdates.Clear();
        Parameters.BeginDownload();
        _parameterDownloadActive = true;
        Message = $"Downloading typed parameters ({_connection.ParameterEncoding}) before loading router";
        BeginParameterDownloadToast(generation);

        try
        {
            var snapshot = await _parameterService.SynchronizeAsync(
                TimeSpan.FromSeconds(OperatingSystem.IsBrowser() ? 45 : 24), recoveryPasses: 4,
                progress: (received, expected) => ReportParameterDownloadProgress(generation, received, expected));
            if (!IsCurrentVehicleSession(generation)) return;

            if (OperatingSystem.IsBrowser())
            {
                if (!await Parameters.CompleteDownloadAsync(snapshot, () => IsCurrentVehicleSession(generation))) return;
            }
            else Parameters.CompleteDownload(snapshot);

            _parameterDownloadActive = false;
            _vehicleSessionSyncing = false;
            _vehicleSessionReady = true;
            _sessionFaulted = false;
            VspParameters.AcceptSnapshot(snapshot);
            Hardware.AcceptParameterSnapshot(snapshot);
            Navigation.AcceptSnapshot(snapshot);
            Navigation.Publish(DateTimeOffset.UtcNow);
            PwmParameters.AcceptSnapshot(snapshot);
            PwmParameters.SetEditable(!IsConfigurationLocked);
            Hardware.FinishHardwareIdentityRequest();
            Sequencer.AcceptSnapshot(snapshot);
            Routing.AcceptVehicleSnapshot(snapshot);
            Functions.AcceptSnapshot(snapshot);
            FlushDeferredParameterUpdates();
            Functions.SetRoutePending(Routing.HasModifiedFunctionRoutes);
            ApplyFunctionTelemetrySectionPolicy();
            TransitionTo(_heartbeatDegraded ? VehicleConnectionState.Degraded : VehicleConnectionState.Ready);
            Message = $"Loaded {snapshot.Count} parameters · router ready · {_connection.ParameterEncoding}";
        }
        catch (OperationCanceledException) when (!IsCurrentVehicleSession(generation))
        {
            return;
        }
        catch (Exception error)
        {
            if (!IsCurrentVehicleSession(generation)) return;
            _parameterDownloadActive = false;
            _vehicleSessionSyncing = false;
            _vehicleSessionReady = false;
            _sessionFaulted = true;
            Parameters.FailDownload();
            Hardware.FinishHardwareIdentityRequest();
            Routing.FailVehicleOperation($"Parameter download failed · router not drawn · {error.Message}");
            TransitionTo(VehicleConnectionState.Degraded);
            Message = $"Parameter download failed: {error.Message}";
        }
        finally
        {
            EndParameterDownloadToast(generation);
        }

        if (IsCurrentVehicleSession(generation)) _ = RequestHardwareTelemetryAsync(generation);
    }

    private void HandleVehicleReboot(VehicleRebootEvidence evidence)
    {
        if (!IsConnected) return;

        // MavlinkConnection already suspended the old epoch synchronously on the reader
        // thread. Invalidate the UI/cache too, then wait for a new heartbeat before opening
        // another session. This guarantees that startup traffic cannot be mixed with old data.
        Interlocked.Increment(ref _vehicleSessionGeneration);
        _vehicleSessionReady = false;
        _vehicleSessionSyncing = false;
        _heartbeatDegraded = false;
        _sessionFaulted = false;
        _parameterDownloadActive = false;
        _acceptTelemetry = false;
        HasHeartbeat = false;
        ResetVehiclePresentation();
        TransitionTo(VehicleConnectionState.Lost);
        HeartbeatStatus = $"HB: reboot detected · boot time {evidence.PreviousTimeBootMs} → {evidence.CurrentTimeBootMs} ms";
        Message = "Vehicle reboot detected · old session discarded · waiting for fresh heartbeat";
    }

    private void EnterHeartbeatLost(DateTimeOffset lastHeartbeat)
    {
        if (ConnectionState is VehicleConnectionState.Lost or VehicleConnectionState.Disconnected) return;

        Interlocked.Increment(ref _vehicleSessionGeneration);
        _vehicleSessionReady = false;
        _vehicleSessionSyncing = false;
        _heartbeatDegraded = false;
        _sessionFaulted = false;
        _parameterDownloadActive = false;
        _acceptTelemetry = false;
        HasHeartbeat = false;

        _connection.SuspendVehicleSession();
        ResetVehiclePresentation();
        TransitionTo(VehicleConnectionState.Lost);
        var age = DateTimeOffset.UtcNow - lastHeartbeat;
        HeartbeatStatus = $"HB lost · last seen {age.TotalSeconds:F1} s ago";
        Message = "Heartbeat lost · vehicle session canceled and cached vehicle data invalidated";
    }

    internal async Task ApplyNavigationRateAsync()
    {
        if (!Navigation.HasRateParameter || Navigation.RateDraft is not decimal rate ||
            rate != decimal.Truncate(rate) || rate is < 0 or > 50)
        {
            Navigation.RateWriteStatus = UiLanguage.ResourceText("NavInvalidRate");
            return;
        }

        var generation = Volatile.Read(ref _vehicleSessionGeneration);
        var result = await WriteParameterAsync(NavigationViewModel.RateParameter, rate.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (IsCurrentVehicleSession(generation)) Navigation.RateWriteStatus = result.Message;
    }

    private async Task<ParameterWriteResult> WriteParameterAsync(string name, string text)
    {
        if (AzipodTestBusy || AzipodDraftSaving || _updatingVesselLayout || IsConfigurationLocked || !IsVehicleReady || Routing.IsBusy || Functions.HasPendingChanges || Parameters.IsWriting || VspParameters.HasPendingWrites || PwmParameters.HasPendingWrites || Hardware.SerialManager.HasPendingChanges || Hardware.Telemetry.IsBusy)
        {
            Parameters.EditStatus = "Vehicle is busy or not ready for a parameter write.";
            if (!Parameters.IsBulkImporting) Message = Parameters.EditStatus;
            return ParameterWriteResult.Fail(Parameters.EditStatus);
        }
        if (Routing.HasModifiedRoutes)
        {
            Parameters.EditStatus = "Apply or revert local route edits before writing raw parameters.";
            if (!Parameters.IsBulkImporting) Message = Parameters.EditStatus;
            return ParameterWriteResult.Fail(Parameters.EditStatus);
        }

        var generation = Volatile.Read(ref _vehicleSessionGeneration);
        try
        {
            if (!double.TryParse(text, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var value) || !double.IsFinite(value))
                throw new ArgumentException("Enter a finite number using a decimal point.");
            if (!_parameterService.TryGet(name, out var current))
                throw new InvalidOperationException("Refresh parameters before writing this value.");

            ValidateRawOmniWrite(name,value);
            // Validate type, range and transport precision before sending anything.
            MavlinkParameterCodec.Encode(value, current.Type, current.Encoding);
            var currentText = MavlinkParameterCodec.Format(current.Value, current.Type);
            if (MavlinkParameterCodec.Equivalent(current.Value, value, current.Type))
            {
                Parameters.EditStatus = $"{name} already matches the controller: {currentText}";
                return ParameterWriteResult.Ok(currentText, Parameters.EditStatus);
            }

            Parameters.IsWriting = true;
            Routing.BeginVehicleOperation($"Writing {name}");
            Parameters.EditStatus = $"Writing {name} and verifying readback…";
            var confirmed = await _parameterService.WriteAsync(name, value);
            if (!IsCurrentVehicleSession(generation))
                return ParameterWriteResult.Fail("Vehicle session changed before the parameter write could be verified.");

            Parameters.Receive(confirmed);
            Navigation.ReceiveParameter(confirmed);
            Navigation.Publish(DateTimeOffset.UtcNow);
            if (name.StartsWith("RT", StringComparison.Ordinal)
                && (name.EndsWith("_SRC", StringComparison.Ordinal) || name.EndsWith("_DST", StringComparison.Ordinal)))
                Routing.AcceptVehicleSnapshot(_parameterService.Snapshot);

            var confirmedText = MavlinkParameterCodec.Format(confirmed.Value, confirmed.Type);
            ChangeHistory.Record(ParameterArea(name), name, currentText, confirmedText);
            Parameters.EditStatus = $"{name} written and verified: {confirmedText}";
            if (!Parameters.IsBulkImporting) Message = Parameters.EditStatus;
            return ParameterWriteResult.Ok(confirmedText, Parameters.EditStatus);
        }
        catch (OperationCanceledException) when (!IsCurrentVehicleSession(generation))
        {
            return ParameterWriteResult.Fail("Vehicle session changed while writing the parameter.");
        }
        catch (Exception error)
        {
            var status = $"{name} write failed: {error.Message}";
            if (IsCurrentVehicleSession(generation))
            {
                Parameters.EditStatus = status;
                if (!Parameters.IsBulkImporting) Message = status;
            }
            return ParameterWriteResult.Fail(status);
        }
        finally
        {
            if (generation == Volatile.Read(ref _vehicleSessionGeneration))
            {
                if (Parameters.IsWriting) Routing.FailVehicleOperation(Parameters.EditStatus);
                Parameters.IsWriting = false;
            }
        }
    }

    private bool CanWriteVspParameter() => !_updatingVesselLayout && CanWritePropulsionParameter();

    private bool CanWritePropulsionParameter() =>
        !AzipodTestBusy && !IsConfigurationLocked && IsVehicleReady && CanUseCurrentVehicleSession() && !_vehicleSessionSyncing &&
        !_parameterDownloadActive && !Routing.IsBusy && !Routing.HasModifiedRoutes && !Functions.HasPendingChanges &&
        !Parameters.IsWriting && !Parameters.IsBulkImporting && !PwmParameters.HasPendingWrites && !Hardware.SerialManager.HasPendingChanges && !Hardware.Telemetry.IsBusy;

    private async Task<ReceivedParameter> WriteVspParameterAsync(string name, double value)
    {
        if (!CanWriteVspParameter())
            throw new InvalidOperationException("Vehicle not ready for a propulsion parameter write.");
        ValidateRawOmniWrite(name,value);
        return await WritePropulsionParameterAsync(name, value);
    }

    private async Task<ReceivedParameter> WritePropulsionParameterAsync(string name, double value)
    {
        if (!CanWritePropulsionParameter())
            throw new InvalidOperationException("Vehicle not ready for a propulsion parameter write.");
        if (!_parameterService.TryGet(name, out var current))
            throw new InvalidOperationException($"{name} is not in the current vehicle parameter snapshot.");
        // Do not build raw MAVLink packets here; share the authoritative typed cache,
        // session token, write/readback verification and serialized transaction service.
        MavlinkParameterCodec.Encode(value, current.Type, current.Encoding);
        var generation = Volatile.Read(ref _vehicleSessionGeneration);
        var confirmed = await _parameterService.WriteAsync(name, value);
        if (!IsCurrentVehicleSession(generation)) throw new OperationCanceledException();
        if (confirmed.Type != current.Type ||
            !MavlinkParameterCodec.Equivalent(confirmed.Value, value, current.Type))
            throw new IOException($"{name}: device returned {confirmed.Value:G9}, expected {value:G9}.");
        Parameters.Receive(confirmed);
        var previousText = MavlinkParameterCodec.Format(current.Value, current.Type);
        var confirmedText = MavlinkParameterCodec.Format(confirmed.Value, confirmed.Type);
        ChangeHistory.Record(ParameterArea(name), name, previousText, confirmedText);
        Message = $"{name} applied and verified: {confirmedText}";
        return confirmed;
    }

    private bool CanWritePwmParameter() =>
        !AzipodTestBusy && !IsConfigurationLocked && IsVehicleReady && CanUseCurrentVehicleSession() && !_vehicleSessionSyncing &&
        !_parameterDownloadActive && !Routing.IsBusy && !Routing.HasModifiedRoutes && !Functions.HasPendingChanges &&
        !Parameters.IsWriting && !Parameters.IsBulkImporting && !VspParameters.HasPendingWrites && !Hardware.SerialManager.HasPendingChanges && !Hardware.Telemetry.IsBusy;

    private async Task<ReceivedParameter> WritePwmParameterAsync(string name, double value)
    {
        if (!CanWritePwmParameter())
            throw new InvalidOperationException("Vehicle is not ready for a PWM parameter write.");
        if (!_parameterService.TryGet(name, out var current))
            throw new InvalidOperationException($"{name} is not in the current parameter snapshot.");
        MavlinkParameterCodec.Encode(value, current.Type, current.Encoding);
        var generation = Volatile.Read(ref _vehicleSessionGeneration);
        var confirmed = await _parameterService.WriteAsync(name, value);
        if (!IsCurrentVehicleSession(generation)) throw new OperationCanceledException();
        if (confirmed.Type != current.Type ||
            !MavlinkParameterCodec.Equivalent(confirmed.Value, value, current.Type))
            throw new IOException($"{name}: device returned {confirmed.Value:G9}, expected {value:G9}.");
        Parameters.Receive(confirmed);
        var previousText = MavlinkParameterCodec.Format(current.Value, current.Type);
        var confirmedText = MavlinkParameterCodec.Format(confirmed.Value, confirmed.Type);
        ChangeHistory.Record("PWM", name, previousText, confirmedText);
        Message = $"{name} written and verified: {confirmedText}";
        return confirmed;
    }

    private bool CanWriteSerialParameter() =>
        CanConfigureSerialPorts && !Routing.IsBusy && !Routing.HasModifiedRoutes && !Functions.HasPendingChanges &&
        !Parameters.IsWriting && !Parameters.IsBulkImporting && !VspParameters.HasPendingWrites &&
        !PwmParameters.HasPendingWrites && !Hardware.SerialManager.IsWriting && !Hardware.Telemetry.IsBusy;

    private async Task ApplySerialPortAsync(SerialPortViewModel port)
    {
        if (!CanWriteSerialParameter())
            throw new InvalidOperationException("Serial configuration requires an active session, loaded parameters, unlocked editing and no other configuration writes.");

        var writes = port.GetPendingWrites();
        if (writes.Count == 0) return;
        var generation = Volatile.Read(ref _vehicleSessionGeneration);
        var wroteAny = false;
        string? failure = null;
        Hardware.SerialManager.BeginWrite(port);
        try
        {
            foreach (var (name, value) in writes)
            {
                if (!_parameterService.TryGet(name, out var current))
                    throw new InvalidOperationException($"{name} is not in the current vehicle parameter snapshot.");
                MavlinkParameterCodec.Encode(value, current.Type, current.Encoding);
                var confirmed = await _parameterService.WriteAsync(name, value);
                if (!IsCurrentVehicleSession(generation)) throw new OperationCanceledException();
                if (confirmed.Type != current.Type || !MavlinkParameterCodec.Equivalent(confirmed.Value, value, current.Type))
                    throw new IOException($"{name}: device returned {confirmed.Value:G9}, expected {value:G9}.");

                wroteAny = true;
                Parameters.Receive(confirmed);
                Hardware.Receive(confirmed);
                ChangeHistory.Record("Serial", name,
                    MavlinkParameterCodec.Format(current.Value, current.Type),
                    MavlinkParameterCodec.Format(confirmed.Value, confirmed.Type));
            }
            Message = $"{port.Label} serial configuration saved and verified · reboot required";
        }
        catch (OperationCanceledException) when (!IsCurrentVehicleSession(generation))
        {
            failure = "Vehicle session changed during the write.";
            throw;
        }
        catch (Exception error)
        {
            failure = error.Message;
            Message = $"{port.Label} serial write failed: {error.Message}";
            throw;
        }
        finally
        {
            Hardware.SerialManager.EndWrite(port, failure, wroteAny);
            UpdatePendingChanges();
        }
    }

    private async Task RebootVehicleAsync()
    {
        if (!CanConfigureSerialPorts)
            throw new InvalidOperationException("Reboot requires an active session, loaded parameters and unlocked editing.");
        if (AzipodDraftSaving || _updatingVesselLayout || Routing.HasModifiedRoutes || Functions.HasPendingChanges || Parameters.PendingWriteCount > 0 || VspParameters.HasPendingWrites ||
            PwmParameters.HasPendingWrites || Hardware.SerialManager.HasPendingChanges || Hardware.Telemetry.HasPendingChanges)
            throw new InvalidOperationException("Apply or revert pending changes before rebooting the controller.");

        var generation = Volatile.Read(ref _vehicleSessionGeneration);
        await CloseAzipodTestsAsync();
        if (!IsCurrentVehicleSession(generation)) throw new OperationCanceledException();
        await _connection.SendRebootAsync();
        Message = "Reboot command sent · waiting for Vektor to restart";
    }

    private async Task ReloadRoutesAsync()
    {
        if (Routing.IsBusy || Parameters.IsWriting || Parameters.IsBulkImporting || VspParameters.HasPendingWrites ||
            Hardware.SerialManager.HasPendingChanges || Hardware.Telemetry.IsBusy) return;
        if (!_vehicleSessionReady || !CanUseCurrentVehicleSession())
        {
            Message = "Router is unavailable until the vehicle parameter snapshot is ready";
            return;
        }

        var generation = Volatile.Read(ref _vehicleSessionGeneration);
        Routing.BeginVehicleOperation("Reading RT1…RT32 from vehicle");
        try
        {
            var snapshot = await ReadRouteParametersAsync();
            if (!IsCurrentVehicleSession(generation)) return;
            // Route-only reads are not a sequencer capability snapshot.
            Routing.AcceptVehicleSnapshot(snapshot);
            Message = $"Routes loaded from vehicle · {Routing.RouteCount} active";
        }
        catch (OperationCanceledException) when (!IsCurrentVehicleSession(generation))
        {
        }
        catch (Exception error)
        {
            if (!IsCurrentVehicleSession(generation)) return;
            Routing.FailVehicleOperation($"Route read failed · {error.Message}");
            Message = $"Route read failed: {error.Message}";
        }
    }

    private async Task ApplyRoutesAsync()
    {
        if (AzipodTestBusy || AzipodDraftSaving || _updatingVesselLayout || !_vehicleSessionReady || !CanUseCurrentVehicleSession() || !Routing.CanApply || Hardware.Telemetry.IsBusy)
        {
            Message = UiLanguage.Text("Route update is no longer available; refresh the vehicle state and try again.");
            return;
        }

        // Router-origin edits are applied directly. Do not wait for, disable, re-enable,
        // preflight, or otherwise coordinate function state here. Router validation is the
        // only gate: the requested graph must be structurally valid before this method runs.
        var changes = Routing.GetModifiedWrites();
        if (changes.Count == 0) return;

        var generation = Volatile.Read(ref _vehicleSessionGeneration);
        var routeHistory = new List<(string Name, string Previous, string Next)>();
        foreach (var route in changes)
        {
            CaptureRouteChange($"RT{route.Slot}_SRC", route.Source, routeHistory);
            CaptureRouteChange($"RT{route.Slot}_DST", route.Destination, routeHistory);
        }

        Routing.BeginVehicleOperation($"Applying {changes.Count} modified route(s)");
        Message = string.Format(UiLanguage.Text("Applying route changes… ({0})"), changes.Count);
        try
        {
            // Clear modified destinations first so a valid destination swap does not create
            // a temporary duplicate-input assignment while the batch is being written.
            foreach (var route in changes)
            {
                await WriteRouteParameterAsync($"RT{route.Slot}_DST", 0);
                if (!IsCurrentVehicleSession(generation)) return;
            }

            foreach (var route in changes)
            {
                await WriteRouteParameterAsync($"RT{route.Slot}_SRC", route.Source);
                if (!IsCurrentVehicleSession(generation)) return;
            }

            foreach (var route in changes)
            {
                await WriteRouteParameterAsync($"RT{route.Slot}_DST", route.Destination);
                if (!IsCurrentVehicleSession(generation)) return;
            }

            var snapshot = await ReadRouteParametersAsync();
            if (!IsCurrentVehicleSession(generation)) return;
            var byName = snapshot.ToDictionary(parameter => parameter.Name, StringComparer.Ordinal);
            foreach (var route in changes)
            {
                VerifyRouteReadback(byName, $"RT{route.Slot}_SRC", route.Source);
                VerifyRouteReadback(byName, $"RT{route.Slot}_DST", route.Destination);
            }

            Routing.AcceptVehicleSnapshot(snapshot, $"Applied and verified {changes.Count} route(s)");
            foreach (var change in routeHistory)
                ChangeHistory.Record("Routing", change.Name, change.Previous, change.Next);
            Message = string.Format(UiLanguage.Text("Route update complete · {0} route(s) applied and verified"), changes.Count);
        }
        catch (OperationCanceledException) when (!IsCurrentVehicleSession(generation))
        {
            // Never perform recovery readback against a replacement vehicle session.
        }
        catch (Exception error)
        {
            if (!IsCurrentVehicleSession(generation)) return;
            try
            {
                var actual = await ReadRouteParametersAsync();
                if (!IsCurrentVehicleSession(generation)) return;
                var outcome = DescribeRouteApplyOutcome(changes, actual);
                RecordPartialRouteHistory(routeHistory, actual);
                Routing.AcceptVehicleSnapshot(actual, outcome);
                Message = $"{outcome}: {error.Message}";
            }
            catch (OperationCanceledException) when (!IsCurrentVehicleSession(generation))
            {
            }
            catch (Exception readbackError)
            {
                if (!IsCurrentVehicleSession(generation)) return;
                Routing.FailVehicleOperation($"Route update failed · readback failed · {readbackError.Message}");
                Message = string.Format(UiLanguage.Text("Route update failed: {0} · readback failed: {1}"), error.Message, readbackError.Message);
            }
        }
        finally
        {
            UpdatePendingChanges();
        }
    }

    private void RecordPartialRouteHistory(
        IEnumerable<(string Name, string Previous, string Next)> desiredChanges,
        IEnumerable<ReceivedParameter> actualParameters)
    {
        var actual = actualParameters.ToDictionary(parameter => parameter.Name, StringComparer.Ordinal);
        foreach (var change in desiredChanges)
        {
            if (!actual.TryGetValue(change.Name, out var parameter)) continue;
            var actualText = MavlinkParameterCodec.Format(parameter.Value, parameter.Type);
            if (string.Equals(change.Previous, actualText, StringComparison.Ordinal)) continue;
            var result = string.Equals(change.Next, actualText, StringComparison.Ordinal)
                ? "Applied before failure"
                : "Changed before failure";
            ChangeHistory.Record("Routing", change.Name, change.Previous, actualText, result);
        }
    }

    private static string DescribeRouteApplyOutcome(
        IReadOnlyList<RouteParameterWrite> desired,
        IEnumerable<ReceivedParameter> actualParameters)
    {
        var actual = actualParameters.ToDictionary(parameter => parameter.Name, StringComparer.Ordinal);
        var applied = new List<int>();
        var failed = new List<int>();

        foreach (var route in desired)
        {
            var sourceName = $"RT{route.Slot}_SRC";
            var destinationName = $"RT{route.Slot}_DST";
            var sourceMatches = actual.TryGetValue(sourceName, out var source)
                && (int)Math.Round(source.Value) == route.Source
                && Math.Abs(source.Value - Math.Round(source.Value)) <= 0.01;
            var destinationMatches = actual.TryGetValue(destinationName, out var destination)
                && (int)Math.Round(destination.Value) == route.Destination
                && Math.Abs(destination.Value - Math.Round(destination.Value)) <= 0.01;

            if (sourceMatches && destinationMatches) applied.Add(route.Slot);
            else failed.Add(route.Slot);
        }

        static string Slots(IReadOnlyList<int> slots)
        {
            if (slots.Count == 0) return "none";
            var shown = string.Join(", ", slots.Take(6).Select(slot => $"RT{slot}"));
            return slots.Count > 6 ? $"{shown} +{slots.Count - 6}" : shown;
        }

        return $"Route update incomplete · applied {Slots(applied)} · not applied {Slots(failed)}";
    }

    private void CaptureRouteChange(string name, int desired, ICollection<(string Name, string Previous, string Next)> history)
    {
        if (!_parameterService.TryGet(name, out var current)) return;
        if (MavlinkParameterCodec.Equivalent(current.Value, desired, current.Type)) return;
        history.Add((
            name,
            MavlinkParameterCodec.Format(current.Value, current.Type),
            MavlinkParameterCodec.Format(desired, current.Type)));
    }

    private async Task<List<ReceivedParameter>> ReadRouteParametersAsync()
    {
        var result = new List<ReceivedParameter>(64);
        for (var slot = 1; slot <= 32; slot++)
        {
            result.Add(await _parameterService.ReadAsync($"RT{slot}_SRC"));
            result.Add(await _parameterService.ReadAsync($"RT{slot}_DST"));
        }
        return result;
    }

    private async Task WriteRouteParameterAsync(string name, int value)
    {
        // Type comes from the synchronized parameter cache. Never hard-code an outgoing
        // MAV_PARAM_TYPE here: the parameter service validates and encodes the true type.
        var confirmed = await _parameterService.WriteAsync(name, value);
        var confirmedValue = (int)Math.Round(confirmed.Value);
        if (confirmedValue != value || Math.Abs(confirmed.Value - confirmedValue) > 0.01)
            throw new IOException($"{name} read back {confirmed.Value:G17}, expected {value}.");
    }

    private static void VerifyRouteReadback(
        IReadOnlyDictionary<string, ReceivedParameter> parameters,
        string name,
        int expected)
    {
        if (!parameters.TryGetValue(name, out var parameter))
            throw new IOException($"Missing readback for {name}.");

        var actual = (int)Math.Round(parameter.Value);
        if (actual != expected || Math.Abs(parameter.Value - actual) > 0.01)
            throw new IOException($"{name} read back {parameter.Value:G17}, expected {expected}.");
    }

    private async Task RequestHardwareTelemetryAsync(int generation)
    {
        try
        {
            var summary = await _connection.RequestHardwareTelemetryAsync();
            if (!IsCurrentVehicleSession(generation)) return;
            Message = $"Realtime telemetry configured · {summary.Display}";
        }
        catch (OperationCanceledException) when (!IsCurrentVehicleSession(generation))
        {
        }
        catch (Exception error)
        {
            if (!IsCurrentVehicleSession(generation)) return;
            Message = $"Hardware telemetry request: {error.Message}";
        }
    }


    private void ResetVehiclePresentation(DeviceHeartbeat? heartbeat = null)
    {
        _acceptTelemetry = false;
        _reportedPhysicalPwmCount = null;
        _detectedPhysicalPwmCount = null;
        ResetPropulsionBootState();
        Parameters.Clear();
        VspParameters.Clear();
        Navigation.Reset();
        PwmParameters.Clear(); // Also invalidates delayed edits from the old vehicle.
        _parameterService.Clear();
        Hardware.Clear();
        Hardware.CanExplorer.ResetSession();
        Hardware.Storage.UpdateVehicleSupport(heartbeat is not null, _connection.AutopilotCapabilities);
        Routing.SetConnectionState(false);
        Functions.ClearVehicle();
        Sequencer.SetConnection(false);
        ClearPendingTelemetry();
        ClearVspRodTelemetry();
        Vsp1.ClearMappedThrustTelemetry();
        Vsp1.ClearAuthorityTelemetry();
        Vsp1Governor.Clear();
        Vsp2Governor.Clear();
        Vsp2.ClearMappedThrustTelemetry();
        Vsp2.ClearAuthorityTelemetry();
        Vsp1.RollStabilizationActive = false;
        Vsp2.RollStabilizationActive = false;
        Vsp1.RollStabilizationAngleDegrees = 0;
        Vsp2.RollStabilizationAngleDegrees = 0;
        _applyingThrusterParameterState = true;
        try
        {
            VesselPreview.ResetThrusterVehicleParameters();
            HasThrusterTelemetryRateParameter = false;
            ThrusterTelemetryRateHz = null;
        }
        finally { _applyingThrusterParameterState = false; }
        _dashboardValues.ResetMavlinkReadings();

        if (heartbeat is { } value)
        {
            Hardware.Receive(value);
            ProtocolStatus = $"MAVLink {value.Version}";
            SystemStatus = $"Sys {value.SystemId} / Comp {value.ComponentId}";
        }
        else
        {
            ProtocolStatus = "MAVLink: —";
            SystemStatus = "Sys — / Comp —";
        }
    }

    private void UpdateLinkStatistics()
    {
        if (!IsConnected) return;
        var stats = _connection.GetLinkStatistics();
        PacketRateStatus = $"RX {stats.RxPacketsPerSecond:F0} pkt/s · TX {stats.TxPacketsPerSecond:F1} pkt/s";
        Hardware.UpdateLinkStatistics(stats);
    }

    private void UpdateHeartbeatStatus()
    {
        if (!IsConnected) return;
        if (_lastHeartbeat is not { } last)
        {
            HeartbeatStatus = "HB: waiting";
            return;
        }

        // Heartbeat presentation is posted to the dispatcher. Use the decoder's
        // timestamp if a newer heartbeat is waiting behind other UI work.
        if (_connection.LastHeartbeatReceivedAt is { } received && received > last)
            last = received;
        var age = DateTimeOffset.UtcNow - last;
        if (ConnectionState == VehicleConnectionState.Lost)
        {
            HasHeartbeat = false;
            return;
        }

        var poorLinkMode = Settings.PoorLinkToleranceEnabled;
        var degradedAfter = poorLinkMode ? PoorLinkHeartbeatDegradedAfter : HeartbeatDegradedAfter;
        var lostAfter = poorLinkMode ? PoorLinkHeartbeatLostAfter : HeartbeatLostAfter;
        HeartbeatStatus = poorLinkMode && age > degradedAfter
            ? $"HB #{_heartbeatCount} · {age.TotalSeconds:F1} s ago · grace {Math.Max(0, lostAfter.TotalSeconds - age.TotalSeconds):F0} s"
            : $"HB #{_heartbeatCount} · {age.TotalSeconds:F1} s ago";

        if (age > lostAfter)
        {
            HasHeartbeat = false;
            EnterHeartbeatLost(last);
            return;
        }

        HasHeartbeat = true;
        if (age > degradedAfter
            && ConnectionState is not VehicleConnectionState.Degraded
            && ConnectionState is not VehicleConnectionState.Lost
            && ConnectionState is not VehicleConnectionState.AwaitingHeartbeat)
        {
            _heartbeatDegraded = true;
            TransitionTo(VehicleConnectionState.Degraded);
            if (!poorLinkMode)
                Message = $"Heartbeat delayed · {age.TotalSeconds:F1} s since last heartbeat";
        }
    }

    private void RestoreActiveSessionState()
    {
        if (_sessionFaulted)
            TransitionTo(VehicleConnectionState.Degraded);
        else if (_vehicleSessionSyncing)
            TransitionTo(VehicleConnectionState.SyncingParameters);
        else if (_vehicleSessionReady)
            TransitionTo(VehicleConnectionState.Ready);
        else
            TransitionTo(VehicleConnectionState.HeartbeatAcquired);
    }

    private bool CanUseCurrentVehicleSession() =>
        IsConnected
        && HasHeartbeat
        && ConnectionState is not VehicleConnectionState.Lost
        && ConnectionState is not VehicleConnectionState.Disconnected
        && _connection.IsVehicleSessionActive;

    private bool IsCurrentVehicleSession(int generation) =>
        generation == Volatile.Read(ref _vehicleSessionGeneration) && CanUseCurrentVehicleSession();

    private void TransitionTo(VehicleConnectionState state)
    {
        ConnectionState = state;
        Hardware.SetVehicleReady(state == VehicleConnectionState.Ready);
        UpdateConfigurationEditingState();
    }

    private static readonly string[] TrackedSettingNames =
    [
        nameof(SettingsViewModel.Language), nameof(SettingsViewModel.DetailedStatusBar),
        nameof(SettingsViewModel.StatusShowConnection), nameof(SettingsViewModel.StatusShowPacketRate), nameof(SettingsViewModel.StatusShowHeartbeat),
        nameof(SettingsViewModel.StatusShowProtocol), nameof(SettingsViewModel.StatusShowSystem), nameof(SettingsViewModel.StatusShowParameters), nameof(SettingsViewModel.StatusShowShortcuts),
        nameof(SettingsViewModel.ToastNotificationLevel), nameof(SettingsViewModel.PersistImportantNotifications), nameof(SettingsViewModel.NotificationPosition), nameof(SettingsViewModel.NotificationDurationSeconds),
        nameof(SettingsViewModel.RememberLastConnection), nameof(SettingsViewModel.AutoReconnect), nameof(SettingsViewModel.WarnBeforeExit), nameof(SettingsViewModel.ShowConfigurationLock), nameof(SettingsViewModel.StartWithConfigurationLocked), nameof(SettingsViewModel.StartupPage),
        nameof(SettingsViewModel.RouterTelemetryDisplayMode),
        nameof(SettingsViewModel.AutoControlVfnTelemetry), nameof(SettingsViewModel.DefaultVfnTelemetryRateHz), nameof(SettingsViewModel.RouterShowAllSlots),
        nameof(SettingsViewModel.RouterExperienceMode), nameof(SettingsViewModel.RouterIdentifySourceByMovement), nameof(SettingsViewModel.RouterGraphLiveTelemetry),
        nameof(SettingsViewModel.ShowCommissioningTool), nameof(SettingsViewModel.DashboardEnabled), nameof(SettingsViewModel.ShowRoutingPage),
        nameof(SettingsViewModel.ShowFunctionsPage), nameof(SettingsViewModel.ShowVspPage), nameof(SettingsViewModel.ShowAziPage), nameof(SettingsViewModel.ShowThrustersPage),
        nameof(SettingsViewModel.ShowParametersPage), nameof(SettingsViewModel.ShowHardwarePage), nameof(SettingsViewModel.DashboardTileSpacing), nameof(SettingsViewModel.ImuTrendsEnabled),
        nameof(SettingsViewModel.ShowUnavailableSerialPorts), nameof(SettingsViewModel.SignalDisplayMode), nameof(SettingsViewModel.PoorLinkToleranceEnabled), nameof(SettingsViewModel.ChangesHistoryEnabled), nameof(SettingsViewModel.ThemeMode),
        nameof(SettingsViewModel.MfdAccent), nameof(SettingsViewModel.LightAccent), nameof(SettingsViewModel.DarkAccent),
        nameof(SettingsViewModel.UiDensity), nameof(SettingsViewModel.UiTextScalePercent), nameof(SettingsViewModel.UiFontFamilyMode), nameof(SettingsViewModel.StandardSidebarSize), nameof(SettingsViewModel.SettingsOutlineMode), nameof(SettingsViewModel.ShowChangedOnlyControl), nameof(SettingsViewModel.KeepDisplayAwakeMode), nameof(SettingsViewModel.RememberMainWindow), nameof(SettingsViewModel.StartFullscreen), nameof(SettingsViewModel.TabBarPosition),
        nameof(SettingsViewModel.CompactPageHeaders),
        nameof(SettingsViewModel.ConnectionBarPosition), nameof(SettingsViewModel.DpSidebarPosition),
        nameof(SettingsViewModel.AutomaticMapCaching), nameof(SettingsViewModel.ShowCacheControlsOnDpMap),
        nameof(SettingsViewModel.ShowDpPage), nameof(SettingsViewModel.MapCacheLimitMb),
        nameof(SettingsViewModel.TileDownloadDelayMs), nameof(SettingsViewModel.RememberMapPosition),
        nameof(SettingsViewModel.DefaultCacheArea), nameof(SettingsViewModel.DefaultDownloadDetail),
        nameof(SettingsViewModel.ForceScalePercent), nameof(SettingsViewModel.PreviewForceVectorLengthPercent),
        nameof(SettingsViewModel.PreviewForceVectorThicknessPercent), nameof(SettingsViewModel.ShowResultantForce), nameof(SettingsViewModel.ShowMappedThrust),
        nameof(SettingsViewModel.ThrustReadoutColorIndex)
    ];

    private void InitializeSettingsHistory()
    {
        foreach (var name in TrackedSettingNames)
            _settingsHistoryValues[name] = ReadSettingValue(name);
    }

    private void TrackSettingsChange(string? propertyName)
    {
        if (string.IsNullOrWhiteSpace(propertyName) || !TrackedSettingNames.Contains(propertyName, StringComparer.Ordinal)) return;
        var next = ReadSettingValue(propertyName);
        if (!_settingsHistoryValues.TryGetValue(propertyName, out var previous))
        {
            _settingsHistoryValues[propertyName] = next;
            return;
        }
        if (string.Equals(previous, next, StringComparison.Ordinal)) return;
        _settingsHistoryValues[propertyName] = next;
        ChangeHistory.Record("Settings", FriendlySettingName(propertyName), previous, next);
    }

    private string ReadSettingValue(string propertyName) => propertyName switch
    {
        nameof(SettingsViewModel.Language) => Settings.Language,
        nameof(SettingsViewModel.DetailedStatusBar) => Settings.DetailedStatusBar ? "On" : "Off",
        nameof(SettingsViewModel.StatusShowConnection) => Settings.StatusShowConnection ? "On" : "Off",
        nameof(SettingsViewModel.StatusShowPacketRate) => Settings.StatusShowPacketRate ? "On" : "Off",
        nameof(SettingsViewModel.StatusShowHeartbeat) => Settings.StatusShowHeartbeat ? "On" : "Off",
        nameof(SettingsViewModel.StatusShowProtocol) => Settings.StatusShowProtocol ? "On" : "Off",
        nameof(SettingsViewModel.StatusShowSystem) => Settings.StatusShowSystem ? "On" : "Off",
        nameof(SettingsViewModel.StatusShowParameters) => Settings.StatusShowParameters ? "On" : "Off",
        nameof(SettingsViewModel.StatusShowShortcuts) => Settings.StatusShowShortcuts ? "On" : "Off",
        nameof(SettingsViewModel.ToastNotificationLevel) => Settings.ToastNotificationLevel,
        nameof(SettingsViewModel.PersistImportantNotifications) => Settings.PersistImportantNotifications ? "On" : "Off",
        nameof(SettingsViewModel.NotificationPosition) => Settings.NotificationPosition,
        nameof(SettingsViewModel.NotificationDurationSeconds) => $"{Settings.NotificationDurationSeconds} s",
        nameof(SettingsViewModel.RememberLastConnection) => Settings.RememberLastConnection ? "On" : "Off",
        nameof(SettingsViewModel.AutoReconnect) => Settings.AutoReconnect ? "On" : "Off",
        nameof(SettingsViewModel.WarnBeforeExit) => Settings.WarnBeforeExit ? "On" : "Off",
        nameof(SettingsViewModel.ShowConfigurationLock) => Settings.ShowConfigurationLock ? "On" : "Off",
        nameof(SettingsViewModel.StartWithConfigurationLocked) => Settings.StartWithConfigurationLocked ? "On" : "Off",
        nameof(SettingsViewModel.StartupPage) => Settings.StartupPage,
        nameof(SettingsViewModel.RouterTelemetryDisplayMode) => Settings.RouterTelemetryDisplayMode,
        nameof(SettingsViewModel.AutoControlVfnTelemetry) => Settings.AutoControlVfnTelemetry ? "On" : "Off",
        nameof(SettingsViewModel.DefaultVfnTelemetryRateHz) => $"{Settings.DefaultVfnTelemetryRateHz} Hz",
        nameof(SettingsViewModel.RouterShowAllSlots) => Settings.RouterShowAllSlots ? "On" : "Off",
        nameof(SettingsViewModel.RouterExperienceMode) => Settings.RouterExperienceMode,
        nameof(SettingsViewModel.RouterIdentifySourceByMovement) => Settings.RouterIdentifySourceByMovement ? "On" : "Off",
        nameof(SettingsViewModel.RouterGraphLiveTelemetry) => Settings.RouterGraphLiveTelemetry ? "On" : "Off",
        nameof(SettingsViewModel.ShowCommissioningTool) => Settings.ShowCommissioningTool ? "On" : "Off",
        nameof(SettingsViewModel.DashboardEnabled) => Settings.DashboardEnabled ? "On" : "Off",
        nameof(SettingsViewModel.ShowRoutingPage) => Settings.ShowRoutingPage ? "On" : "Off",
        nameof(SettingsViewModel.ShowFunctionsPage) => Settings.ShowFunctionsPage ? "On" : "Off",
        nameof(SettingsViewModel.ShowVspPage) => Settings.ShowVspPage ? "On" : "Off",
        nameof(SettingsViewModel.ShowAziPage) => Settings.ShowAziPage ? "On" : "Off",
        nameof(SettingsViewModel.ShowThrustersPage) => Settings.ShowThrustersPage ? "On" : "Off",
        nameof(SettingsViewModel.ShowParametersPage) => Settings.ShowParametersPage ? "On" : "Off",
        nameof(SettingsViewModel.ShowHardwarePage) => Settings.ShowHardwarePage ? "On" : "Off",
        nameof(SettingsViewModel.DashboardTileSpacing) => Settings.DashboardTileSpacing,
        nameof(SettingsViewModel.ImuTrendsEnabled) => Settings.ImuTrendsEnabled ? "On" : "Off",
        nameof(SettingsViewModel.ShowUnavailableSerialPorts) => Settings.ShowUnavailableSerialPorts ? "On" : "Off",
        nameof(SettingsViewModel.SignalDisplayMode) => Settings.SignalDisplayMode,
        nameof(SettingsViewModel.PoorLinkToleranceEnabled) => Settings.PoorLinkToleranceEnabled ? "On" : "Off",
        nameof(SettingsViewModel.ChangesHistoryEnabled) => Settings.ChangesHistoryEnabled ? "On" : "Off",
        nameof(SettingsViewModel.ThemeMode) => Settings.ThemeMode,
        nameof(SettingsViewModel.MfdAccent) => Settings.MfdAccent,
        nameof(SettingsViewModel.LightAccent) => Settings.LightAccent,
        nameof(SettingsViewModel.DarkAccent) => Settings.DarkAccent,
        nameof(SettingsViewModel.UiDensity) => Settings.UiDensity,
        nameof(SettingsViewModel.CompactPageHeaders) => Settings.CompactPageHeaders ? "On" : "Off",
        nameof(SettingsViewModel.UiTextScalePercent) => $"{Settings.UiTextScalePercent}%",
        nameof(SettingsViewModel.UiFontFamilyMode) => Settings.UiFontFamilyMode,
        nameof(SettingsViewModel.StandardSidebarSize) => Settings.StandardSidebarSize,
        nameof(SettingsViewModel.SettingsOutlineMode) => Settings.SettingsOutlineMode,
        nameof(SettingsViewModel.ShowChangedOnlyControl) => Settings.ShowChangedOnlyControl ? "On" : "Off",
        nameof(SettingsViewModel.KeepDisplayAwakeMode) => Settings.KeepDisplayAwakeMode,
        nameof(SettingsViewModel.RememberMainWindow) => Settings.RememberMainWindow ? "On" : "Off",
        nameof(SettingsViewModel.StartFullscreen) => Settings.StartFullscreen ? "On" : "Off",
        nameof(SettingsViewModel.TabBarPosition) => Settings.TabBarPosition,
        nameof(SettingsViewModel.ConnectionBarPosition) => Settings.ConnectionBarPosition,
        nameof(SettingsViewModel.DpSidebarPosition) => Settings.DpSidebarPosition,
        nameof(SettingsViewModel.AutomaticMapCaching) => Settings.AutomaticMapCaching ? "On" : "Off",
        nameof(SettingsViewModel.ShowCacheControlsOnDpMap) => Settings.ShowCacheControlsOnDpMap ? "On" : "Off",
        nameof(SettingsViewModel.ShowDpPage) => Settings.ShowDpPage ? "On" : "Off",
        nameof(SettingsViewModel.MapCacheLimitMb) => Settings.MapCacheLimitMb.ToString(),
        nameof(SettingsViewModel.TileDownloadDelayMs) => Settings.TileDownloadDelayMs.ToString(),
        nameof(SettingsViewModel.RememberMapPosition) => Settings.RememberMapPosition ? "On" : "Off",
        nameof(SettingsViewModel.DefaultCacheArea) => Settings.DefaultCacheArea,
        nameof(SettingsViewModel.DefaultDownloadDetail) => Settings.DefaultDownloadDetail,
        nameof(SettingsViewModel.ForceScalePercent) => Settings.ForceScalePercent.ToString(),
        nameof(SettingsViewModel.PreviewForceVectorLengthPercent) => Settings.PreviewForceVectorLengthPercent.ToString(),
        nameof(SettingsViewModel.PreviewForceVectorThicknessPercent) => Settings.PreviewForceVectorThicknessPercent.ToString(),
        nameof(SettingsViewModel.ShowResultantForce) => Settings.ShowResultantForce ? "On" : "Off",
        nameof(SettingsViewModel.ShowMappedThrust) => Settings.ShowMappedThrust ? "On" : "Off",
        nameof(SettingsViewModel.ThrustReadoutColorIndex) => Settings.ThrustReadoutColorIndex == 1 ? "Accent" : "Violet",
        _ => "—"
    };

    private static string FriendlySettingName(string propertyName) => propertyName switch
    {
        nameof(SettingsViewModel.DetailedStatusBar) => "Detailed status bar",
        nameof(SettingsViewModel.StatusShowConnection) => "Status bar connection",
        nameof(SettingsViewModel.StatusShowPacketRate) => "Status bar packet rate",
        nameof(SettingsViewModel.StatusShowHeartbeat) => "Status bar heartbeat",
        nameof(SettingsViewModel.StatusShowProtocol) => "Status bar protocol",
        nameof(SettingsViewModel.StatusShowSystem) => "Status bar system",
        nameof(SettingsViewModel.StatusShowParameters) => "Status bar parameters",
        nameof(SettingsViewModel.StatusShowShortcuts) => "Status bar shortcuts",
        nameof(SettingsViewModel.ToastNotificationLevel) => "Toast notifications",
        nameof(SettingsViewModel.PersistImportantNotifications) => "Persistent warnings and errors",
        nameof(SettingsViewModel.NotificationPosition) => "Notification position",
        nameof(SettingsViewModel.NotificationDurationSeconds) => "Notification duration",
        nameof(SettingsViewModel.RememberLastConnection) => "Remember last connection",
        nameof(SettingsViewModel.AutoReconnect) => "Automatic reconnect",
        nameof(SettingsViewModel.WarnBeforeExit) => "Exit warning",
        nameof(SettingsViewModel.ShowConfigurationLock) => "Show configuration lock",
        nameof(SettingsViewModel.StartWithConfigurationLocked) => "Start configuration locked",
        nameof(SettingsViewModel.StartupPage) => "Startup page",
        nameof(SettingsViewModel.RouterTelemetryDisplayMode) => "Router live telemetry",
        nameof(SettingsViewModel.AutoControlVfnTelemetry) => "Automatic VFN telemetry",
        nameof(SettingsViewModel.DefaultVfnTelemetryRateHz) => "Default VFN telemetry rate",
        nameof(SettingsViewModel.RouterShowAllSlots) => "Router show all slots",
        nameof(SettingsViewModel.RouterExperienceMode) => "Router experience",
        nameof(SettingsViewModel.RouterIdentifySourceByMovement) => "Router source identification",
        nameof(SettingsViewModel.RouterGraphLiveTelemetry) => "Routing graph live values",
        nameof(SettingsViewModel.ShowCommissioningTool) => "Show Start commissioning page",
        nameof(SettingsViewModel.DashboardEnabled) => "Show Dashboard",
        nameof(SettingsViewModel.ShowRoutingPage) => "Show Routing",
        nameof(SettingsViewModel.ShowFunctionsPage) => "Show Functions",
        nameof(SettingsViewModel.ShowVspPage) => "Show VSP",
        nameof(SettingsViewModel.ShowAziPage) => "Show AZI",
        nameof(SettingsViewModel.ShowThrustersPage) => "Show Tunnel Thrusters",
        nameof(SettingsViewModel.ShowParametersPage) => "Show Parameters",
        nameof(SettingsViewModel.ShowHardwarePage) => "Show Hardware",
        nameof(SettingsViewModel.DashboardTileSpacing) => "Dashboard tile spacing",
        nameof(SettingsViewModel.ImuTrendsEnabled) => "IMU trends",
        nameof(SettingsViewModel.ShowUnavailableSerialPorts) => "Show unavailable serial ports",
        nameof(SettingsViewModel.SignalDisplayMode) => "RC/PWM signal display",
        nameof(SettingsViewModel.PoorLinkToleranceEnabled) => "Poor-link MAVLink tolerance",
        nameof(SettingsViewModel.ChangesHistoryEnabled) => "Changes history",
        nameof(SettingsViewModel.ThemeMode) => "Theme",
        nameof(SettingsViewModel.MfdAccent) => "MFD colour",
        nameof(SettingsViewModel.LightAccent) => "Light accent",
        nameof(SettingsViewModel.DarkAccent) => "Dark accent",
        nameof(SettingsViewModel.UiDensity) => "UI density",
        nameof(SettingsViewModel.CompactPageHeaders) => "Compact page headers",
        nameof(SettingsViewModel.UiTextScalePercent) => "Text size",
        nameof(SettingsViewModel.UiFontFamilyMode) => "UI font",
        nameof(SettingsViewModel.StandardSidebarSize) => "Standard sidebar size",
        nameof(SettingsViewModel.SettingsOutlineMode) => "Settings page outline",
        nameof(SettingsViewModel.ShowChangedOnlyControl) => "Show Changed-only filter",
        nameof(SettingsViewModel.KeepDisplayAwakeMode) => "Keep display awake",
        nameof(SettingsViewModel.RememberMainWindow) => "Remember main window",
        nameof(SettingsViewModel.StartFullscreen) => "Start fullscreen",
        nameof(SettingsViewModel.TabBarPosition) => "Tab bar position",
        nameof(SettingsViewModel.ConnectionBarPosition) => "Connection bar position",
        nameof(SettingsViewModel.DpSidebarPosition) => "DP sidebar position",
        nameof(SettingsViewModel.AutomaticMapCaching) => "Automatic map caching",
        nameof(SettingsViewModel.ShowCacheControlsOnDpMap) => "DP cache controls",
        nameof(SettingsViewModel.ShowDpPage) => "Show DP",
        nameof(SettingsViewModel.MapCacheLimitMb) => "Map cache limit",
        nameof(SettingsViewModel.TileDownloadDelayMs) => "Tile download delay",
        nameof(SettingsViewModel.RememberMapPosition) => "Remember map position",
        nameof(SettingsViewModel.DefaultCacheArea) => "Default cache area",
        nameof(SettingsViewModel.DefaultDownloadDetail) => "Download detail",
        nameof(SettingsViewModel.ForceScalePercent) => "VSP force scale",
        nameof(SettingsViewModel.PreviewForceVectorLengthPercent) => "VSP preview vector length",
        nameof(SettingsViewModel.PreviewForceVectorThicknessPercent) => "VSP preview vector thickness",
        nameof(SettingsViewModel.ShowResultantForce) => "VSP resultant force",
        nameof(SettingsViewModel.ShowMappedThrust) => "VSP mapper thrust",
        nameof(SettingsViewModel.ThrustReadoutColorIndex) => "VSP thrust readout colour",
        nameof(SettingsViewModel.AftBowThrusterInstalled) => "AFT bow thruster installed",
        _ => propertyName
    };

    private static string ParameterArea(string name)
    {
        if (name.StartsWith("PWM", StringComparison.OrdinalIgnoreCase)) return "PWM";
        if (name.StartsWith("VSP", StringComparison.OrdinalIgnoreCase)) return "VSP";
        if (name is MainPropulsionParameter or AziLayoutParameter or OmniLayoutParameter || name.StartsWith("AZI", StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith("OMNI", StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith("THR_", StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith("THRBOW", StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith("THRSTN", StringComparison.OrdinalIgnoreCase)) return "Propulsion";
        if (name.StartsWith("RT", StringComparison.OrdinalIgnoreCase)) return "Routing";
        return "Parameters";
    }

    public void SetCanExplorerPageActive(bool active)
    {
        if (!active) _ = Hardware.CanExplorer.StopAsync();
    }

    public void SetActivePresentationPage(string? page)
    {
        if (!OperatingSystem.IsBrowser() || page == _browserActivePage) return;
        _browserActivePage = page;
        // A hidden view receives the current state immediately when opened.
        if (page == "RoutingTab") Routing.RefreshSignalTelemetry();
        if (page == "DashboardTab") UpdateDashboard();
    }

    private void ApplyParameterUpdate(ReceivedParameter parameter)
    {
        Navigation.ReceiveParameter(parameter);
        Navigation.Publish(DateTimeOffset.UtcNow);
        Hardware.Receive(parameter);
        PwmParameters.Receive(parameter);
        if (Parameters.Parameters.Count > 0) Parameters.Receive(parameter);
        VspParameters.Receive(parameter);
        Sequencer.ReceiveParameter(parameter);
    }

    private void FlushDeferredParameterUpdates()
    {
        foreach (var parameter in _deferredParameterUpdates.Values) ApplyParameterUpdate(parameter);
        _deferredParameterUpdates.Clear();
    }

    public async ValueTask DisposeAsync()
    {
#if VEKTOR_DESKTOP_HOST
        Settings.McpEnabled = false;
#endif
        UiLanguage.Changed -= LanguageChanged;
        CancelAutoReconnect();
        DisplayAwakeService.Release();
        _statusTimer.Stop();
        _telemetryUiTimer.Stop();
        await CloseAzipodTestsAsync();
        Notifications.Clear();
        _acceptTelemetry = false;
        Parameters.Clear();
        _deferredParameterUpdates.Clear();
        await Hardware.CanExplorer.StopAsync();
        _canLink.Dispose();
        VspParameters.Clear();
        PwmParameters.Clear();
        Hardware.Calibration.Dispose();
        Hardware.Storage.Dispose();
        _calibrationService.Dispose();
        Sequencer.Dispose();
        _parameterService.Dispose();
        await _connection.DisposeAsync();
    }
}
