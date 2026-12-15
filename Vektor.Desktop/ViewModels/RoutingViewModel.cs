using System.Collections.ObjectModel;
using System.ComponentModel;
using Vektor.Desktop.Localization;
using Vektor.Desktop.Models;
using Vektor.Desktop.Services;
using Vektor.Desktop.ViewModels.Graph;

namespace Vektor.Desktop.ViewModels;

public readonly record struct RouteParameterWrite(int Slot, int Source, int Destination);
public readonly record struct RouteChangePreview(int Slot, string Previous, string Next);

public sealed partial class RoutingViewModel : ViewModelBase
{
    private bool _syncing;
    private string _validationSummary = "Configuration valid";
    private string _syncStatus = "Disconnected";
    private int _routeCount;
    private int _modifiedCount;
    private bool _isConnected;
    private bool _editingAllowed = true;
    private bool _isBusy;
    private bool _hasVehicleSnapshot;
    private bool _isConfigurationValid = true;
    private bool _showAllSlots;
    private string _telemetryDisplayMode = "Off";
    private string _experienceMode = "Simple";
    private bool _identifySourceByMovement = true;
    private bool _graphLiveTelemetryEnabled;
    private bool _showCommissioningTab = true;
    private readonly SignalTelemetryRegistry _signals;
    private readonly double[] _pwmMinimum = Enumerable.Repeat(1000d, 32).ToArray();
    private readonly double[] _pwmMaximum = Enumerable.Repeat(2000d, 32).ToArray();
    private readonly HashSet<int> _graphedSlots = [];
    private readonly HashSet<int> _functionAutoCommitSlots = [];
    private readonly int[] _deviceSource = new int[32];
    private readonly int[] _deviceDestination = new int[32];
    private readonly Dictionary<string, string> _endpointAliases = new(StringComparer.OrdinalIgnoreCase);
    private bool _propulsionBootReported;
    private PropulsionFamily? _runningPropulsion;
    private bool _azipodActuatorsSupported;
    private int? _runningAzipodLayout;

    public RoutingViewModel(SignalTelemetryRegistry? signals = null)
    {
        _signals = signals ?? new SignalTelemetryRegistry();
        Routes = [];
        VisibleRoutes = [];
        for (var slot = 1; slot <= 32; slot++)
        {
            var row = new RouteRow { Slot = slot };
            row.PropertyChanged += RouteRowOnPropertyChanged;
            Routes.Add(row);
        }

        Vsp1 = new ComponentNodeContentViewModel("VSP1");
        Vsp2 = new ComponentNodeContentViewModel("VSP2");
        Graph = new RoutingGraphViewModel(Vsp1, Vsp2);
        Graph.CanEditGraph = () => CanEdit;
        Vektor.Desktop.Localization.UiLanguage.Changed += (_, _) =>
        {
            OnPropertyChanged(nameof(PhysicalPwmSummary));
            Graph.RefreshPhysicalHints();
            ValidateRows();
        };
        Graph.ConnectionsChanged += GraphOnConnectionsChanged;

        Graph.IsSlotAvailable = slot => Routes[slot - 1].Source == "--" && Routes[slot - 1].Destination == "--" && !Routes[slot - 1].IsDraft;
        Graph.IsDestinationAvailable = endpoint =>
            (!VektorFunctionProtocol.TrySlot(endpoint, out _) || _functions?.IsSupported == true) && Routes.All(row =>
            !string.Equals(row.Destination, endpoint, StringComparison.OrdinalIgnoreCase));

        var sourceEndpoints = Graph.Nodes
            .SelectMany(node => node.Outputs)
            .Select(connector => connector.Endpoint)
            .ToArray();
        var destinationEndpoints = Graph.Nodes
            .SelectMany(node => node.Inputs)
            .Select(connector => connector.Endpoint)
            .ToArray();
        foreach (var row in Routes)
        {
            row.SetEndpointOptions(sourceEndpoints, destinationEndpoints);
        }

        _syncing = true;
        try
        {
            RebuildGraphFromRows();
            ValidateRows();
            SyncSourcesFromRoutes();
            RefreshVisibleRoutes();
        }
        finally
        {
            _syncing = false;
        }
    }

    public ObservableCollection<RouteRow> Routes { get; }
    public ObservableCollection<RouteRow> VisibleRoutes { get; }
    public RoutingGraphViewModel Graph { get; }
    private SequencerViewModel? _sequencer;
    internal void SetSequencer(SequencerViewModel sequencer)
    {
        _sequencer = sequencer;
        sequencer.Router = this;
        sequencer.DocumentChanged += RefreshSequencerNodes;
        RefreshSequencerNodes();
    }
    private void RefreshSequencerNodes()
    {
        if (_sequencer == null) return;
        Graph.RefreshSequencer(_sequencer.IsConnected && _sequencer.IsSupported ? _sequencer.Document : null,
            _sequencer.Capabilities.LaneCount);
        RefreshEndpointOptions();
    }

    internal void SetAzipodRoutingState(bool available, bool actuatorsSupported, bool bootReported,
        PropulsionFamily? running, int? runningLayout)
    {
        var changed = _propulsionBootReported != bootReported || _runningPropulsion != running ||
            _azipodActuatorsSupported != actuatorsSupported || _runningAzipodLayout != runningLayout;
        _propulsionBootReported = bootReported;
        _runningPropulsion = running;
        _azipodActuatorsSupported = actuatorsSupported;
        _runningAzipodLayout = runningLayout;
        if (changed) ValidateRows();
    }

    private bool _omniConfigured;
    private PropulsionFamily? _visibleFamily = PropulsionFamily.Vsp;
    private static PropulsionFamily? EndpointFamily(string endpoint) => endpoint.StartsWith("VSP",StringComparison.OrdinalIgnoreCase) ? PropulsionFamily.Vsp : endpoint.StartsWith("AZI",StringComparison.OrdinalIgnoreCase) ? PropulsionFamily.Azi : endpoint.StartsWith("OMNI",StringComparison.OrdinalIgnoreCase) ? PropulsionFamily.Omni : null;
    private bool DormantFamily(RouteRow row) => new[]{EndpointFamily(row.Source),EndpointFamily(row.Destination)}.Any(f=>f.HasValue && f!=_visibleFamily);
    internal string[] ConfirmedOmniOutputs(int index) => !HasVehicleSnapshot ? [] : Enumerable.Range(0,32).Where(i=>DecodeSource(_deviceSource[i])==OmniGeometry.OutputEndpoints[index] && _deviceDestination[i]!=0).Select(i=>DecodeDestination(_deviceDestination[i])).ToArray();
    internal string OmniRouteReadiness(bool confirmed)
    {
        if (confirmed && !HasVehicleSnapshot) return "Routes not downloaded";
        var routes=confirmed ? Enumerable.Range(0,32).Select(i=>(Source:DecodeSource(_deviceSource[i]),Destination:DecodeDestination(_deviceDestination[i]))).ToArray() : Routes.Select(r=>(r.Source,r.Destination)).ToArray();
        var inputs=routes.Where(r=>OmniRouteEndpoints.TryEncode(r.Destination,false,out _) && r.Source!="--").ToArray();
        var outputs=routes.Where(r=>OmniGeometry.OutputEndpoints.Contains(r.Source) && r.Destination!="--").ToArray();
        if(inputs.Length!=3 || inputs.Select(r=>r.Destination).Distinct().Count()!=3 || inputs.Select(r=>r.Source).Distinct().Count()!=3 || inputs.Any(r=>!TryEncodeSource(r.Source,out var code)||code<1||code>18)) return "OMNI+: three distinct RC axes required";
        if(outputs.Length!=4 || outputs.Select(r=>r.Source).Distinct().Count()!=4 || outputs.Select(r=>r.Destination).Distinct().Count()!=4 || outputs.Any(r=>!TryEncodeDestination(r.Destination,out var code)||code<1||code>(PhysicalPwmCount??32))) return "OMNI+: four unique local PWM outputs required";
        if(routes.Any(r=>r.Source!="--" && r.Destination is "THRBOW.IN" or "THRSTN.IN")) return "OMNI+: remove independent tunnel inputs";
        if(routes.Any(r=>r.Source!="--" && !OmniGeometry.OutputEndpoints.Contains(r.Source) && outputs.Any(o=>o.Destination==r.Destination))) return "OMNI+: PWM output conflict";
        return PhysicalPwmCount.HasValue ? "OMNI+: 3 RC / 4 PWM routes configured" : "OMNI+: 3 RC / 4 PWM routes mapped; physical port count unknown";
    }
    internal void SetOmniRoutingState(bool available, bool configured = false, PropulsionFamily? visibleFamily = null)
    {
        var changed = _omniConfigured != configured;
        _omniConfigured = configured;
        _visibleFamily = visibleFamily;
        if (Graph.SetPropulsionNodes(visibleFamily)) RefreshEndpointOptions();
        else if (changed) ValidateRows();
    }

    private void RefreshEndpointOptions()
    {
        var sources = Graph.Nodes.SelectMany(n => n.Outputs).Select(c => c.Endpoint).ToArray();
        var destinations = Graph.Nodes.SelectMany(n => n.Inputs).Select(c => c.Endpoint).ToArray();
        foreach (var row in Routes) row.SetEndpointOptions(sources, destinations);
        RebuildGraphFromRows();
        ValidateRows();
    }
    private int? _physicalPwmCount;
    public int? PhysicalPwmCount => _physicalPwmCount;
    public bool HasPhysicalPwmCount => _physicalPwmCount.HasValue;
    public string PhysicalPwmSummary => _physicalPwmCount is int count
        ? string.Format(Vektor.Desktop.Localization.UiLanguage.Text("{0} physical PWM ports · others logical"), count)
        : Vektor.Desktop.Localization.UiLanguage.Text("Physical PWM count not reported");

    public void SetPhysicalPwmCount(int? count)
    {
        if (_physicalPwmCount == count) return;
        _physicalPwmCount = count;
        Graph.SetPhysicalPortCount(count);
        OnPropertyChanged(nameof(PhysicalPwmCount));
        OnPropertyChanged(nameof(HasPhysicalPwmCount));
        OnPropertyChanged(nameof(PhysicalPwmSummary));
        if (_omniConfigured || _runningPropulsion == PropulsionFamily.Omni) ValidateRows();
    }
    private FunctionsViewModel? _functions;
    public RouteRow? FunctionDraftRow => null;
    public bool CanEditRoutesOrFunctionDraft => HasVehicleSnapshot && CanEdit;

    public bool HasModifiedFunctionRoutes => Routes.Any(row => row.Modified &&
        (VektorFunctionProtocol.TrySlot(row.Destination, out _) ||
         _deviceDestination[row.Slot - 1] is >= 201 and <= 210));

    // Assign a real firmware route. Existing FUNC destination takes precedence;
    // otherwise reserve a truly empty RT slot. Never steal a propulsion route.
    public RouteRow? PrepareFunctionInputRow(int number)
    {
        if (_functions?.IsSupported != true || !CanEdit || number is < 1 or > 10) return null;
        _functions.OpenRoutingDraft(number);
        var destination = VektorFunctionProtocol.Endpoint(number);
        var row = Routes.FirstOrDefault(r => r.Destination == destination)
            ?? Routes.FirstOrDefault(r => r.Source == "--" && r.Destination == "--");
        if (row is null) throw new InvalidOperationException("All 32 firmware route slots are occupied.");
        if (row.Destination == "--") row.Destination = destination;
        row.IsDraft = true;
        _functionAutoCommitSlots.Add(row.Slot);
        RefreshVisibleRoutes();
        return row;
    }

    public void ClearFunctionDraftRow() { }

    public void StageFunctionSource(int number, string source)
    {
        if (_functions?.IsSupported != true || !CanEdit) return;
        if (number is < 1 or > 10) return;
        var destination = VektorFunctionProtocol.Endpoint(number);
        var row = Routes.FirstOrDefault(r => r.Destination == destination);
        if (string.IsNullOrWhiteSpace(source) || source == "--")
        {
            if (row is null) return;
            row.Source = "--";
            row.Destination = "--";
            return;
        }
        if (!Graph.ContainsEndpoint(source) || !IsSourceEndpoint(source))
            throw new InvalidOperationException($"{source} is not a valid firmware route source.");
        row ??= PrepareFunctionInputRow(number);
        if (row is null) return;
        row.Source = source;
    }

    private void SyncSourcesFromRoutes()
    {
        if (_functions is null) return;
        for (var number = 1; number <= 10; number++)
        {
            var destination = VektorFunctionProtocol.Endpoint(number);
            var sources = Routes.Where(r => r.Destination == destination && r.Source != "--")
                .Select(r => r.Source).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            _functions.SetSourceFromRoute(number, sources.Length == 1 ? sources[0] : "",
                Routes.Any(r => r.Destination == destination && r.Modified) ||
                Routes.Any(r => r.Modified && _deviceDestination[r.Slot - 1] == 200 + number));
        }
    }

    public void SetFunctionGraphMode(string mode)
    {
        Graph.SetFunctionGraphMode(mode);
        RebuildGraphFromRows();
        ValidateRows();
    }

    public void RevertFunctionRoutes()
    {
        if (!HasVehicleSnapshot || IsBusy) return;
        _syncing = true;
        try
        {
            foreach (var row in Routes.Where(r => r.Modified &&
                (VektorFunctionProtocol.TrySlot(r.Destination, out _) ||
                 _deviceDestination[r.Slot - 1] is >= 201 and <= 210)))
            {
                row.Source = DecodeSource(_deviceSource[row.Slot - 1]);
                row.Destination = DecodeDestination(_deviceDestination[row.Slot - 1]);
                row.Modified = false;
                row.IsDraft = false;
            }
            RebuildGraphFromRows();
            ValidateRows();
            SyncSourcesFromRoutes();
            RefreshVisibleRoutes();
        }
        finally { _syncing = false; }
    }

    public void RefreshFunctionNodes()
    {
        if (_functions is null) return;
        Graph.RefreshFunctions(_functions.Slots);
        var sources = Graph.Nodes.SelectMany(n => n.Outputs).Select(c => c.Endpoint).ToArray();
        var destinations = Graph.Nodes.SelectMany(n => n.Inputs).Select(c => c.Endpoint).ToArray();
        foreach (var row in Routes)
        {
            row.SetEndpointOptions(sources, destinations);
            row.SetEndpointAliases(_endpointAliases);
        }
        RebuildGraphFromRows();
        ValidateRows();
    }

    public FunctionsViewModel? Functions => _functions;
    public void SetFunctions(FunctionsViewModel functions)
    {
        _functions = functions;
        RefreshFunctionNodes();
        Graph.FunctionInputAssigned = StageFunctionSource;
    }
    public CommissioningViewModel Commissioning { get; } = new();
    public ComponentNodeContentViewModel Vsp1 { get; }
    public ComponentNodeContentViewModel Vsp2 { get; }

    public Func<Task>? ReloadRequested { get; set; }
    public Func<Task>? ApplyRequested { get; set; }
    public Func<int, Task>? FunctionRouteCommitRequested { get; set; }
    public event EventHandler? LiveTelemetryUpdated;

    public bool ShowAllSlots
    {
        get => _showAllSlots;
        set
        {
            if (!SetField(ref _showAllSlots, value)) return;
            OnPropertyChanged(nameof(ShowAddRouteButton));
            RefreshVisibleRoutes();
        }
    }

    public bool ShowAddRouteButton => !ShowAllSlots;

    public string TelemetryDisplayMode
    {
        get => _telemetryDisplayMode;
        set
        {
            var normalized = value is "Bar" or "Value" or "Bar + Value" ? value : "Off";
            if (!SetField(ref _telemetryDisplayMode, normalized)) return;
            OnPropertyChanged(nameof(ShowLiveTelemetry));
            ApplyLiveDisplayMode();
        }
    }

    public bool ShowLiveTelemetry => TelemetryDisplayMode != "Off";

    public string ExperienceMode
    {
        get => _experienceMode;
        set
        {
            var normalized = value is "Advanced" or "Pro" ? "Advanced" : "Simple";
            if (!SetField(ref _experienceMode, normalized)) return;
            OnPropertyChanged(nameof(IsAdvancedMode));
            OnPropertyChanged(nameof(IsSimpleMode));
            ApplyLiveDisplayMode();
        }
    }

    public bool IsAdvancedMode => ExperienceMode == "Advanced";
    public bool IsSimpleMode => !IsAdvancedMode;

    public bool IdentifySourceByMovement
    {
        get => _identifySourceByMovement;
        set => SetField(ref _identifySourceByMovement, value);
    }

    public bool GraphLiveTelemetryEnabled
    {
        get => _graphLiveTelemetryEnabled;
        set
        {
            if (!SetField(ref _graphLiveTelemetryEnabled, value)) return;
            Graph.ShowLiveTelemetry = value;
            UpdateGraphLiveTelemetry();
        }
    }

    public bool ShowCommissioningTab
    {
        get => _showCommissioningTab;
        set
        {
            if (!SetField(ref _showCommissioningTab, value)) return;
            OnPropertyChanged(nameof(ShowRoutingTabs));
            OnPropertyChanged(nameof(ShowRoutingWaitingPanel));
        }
    }

    public bool ShowRoutingTabs => ShowCommissioningTab || HasVehicleSnapshot;
    public bool ShowRoutingWaitingPanel => IsWaitingForVehicleSnapshot && !ShowCommissioningTab;

    public void SetEndpointAliases(IReadOnlyDictionary<string, string> aliases)
    {
        _endpointAliases.Clear();
        foreach (var pair in aliases)
            if (!string.IsNullOrWhiteSpace(pair.Value)) _endpointAliases[pair.Key] = pair.Value;
        foreach (var row in Routes) row.SetEndpointAliases(_endpointAliases);
        Graph.SetEndpointAliases(_endpointAliases);
    }

    public void SetEndpointAlias(string endpoint, string? alias)
    {
        var normalized = ApplicationSettingsStore.NormalizeEndpointAlias(alias);
        if (string.IsNullOrWhiteSpace(normalized)) _endpointAliases.Remove(endpoint);
        else _endpointAliases[endpoint] = normalized;
        foreach (var row in Routes) row.SetEndpointAliases(_endpointAliases);
        Graph.SetEndpointAliases(_endpointAliases);
    }

    private string DisplayEndpoint(string endpoint) =>
        _endpointAliases.TryGetValue(endpoint, out var alias) && !string.IsNullOrWhiteSpace(alias)
            ? $"{endpoint} ({alias})"
            : endpoint;

    private void ApplyLiveDisplayMode()
    {
        // The Router intentionally keeps the table compact. Simple mode shows endpoint names only.
        // Advanced mode adds the live value inside the source/destination ComboBoxes.
        foreach (var row in Routes)
        {
            row.ShowLiveBar = false;
            row.ShowLiveValue = false;
            UpdateEndpointOptionTelemetry(row);
        }
    }

    public bool LoadCommissioningPresetIntoRouter(bool replaceExisting)
    {
        if (!CanEdit || !Commissioning.HasPresetRoutes)
        {
            Commissioning.SetPresetStageStatus("Connect and synchronize the vehicle before loading the route preset into Router.");
            return false;
        }

        if (!replaceExisting && (RouteCount > 0 || ModifiedCount > 0))
        {
            Commissioning.SetPresetStageStatus("Existing routes detected. The vessel preset is shown for review but was not loaded automatically.");
            return false;
        }

        var preset = Commissioning.PresetRoutes.ToArray();
        if (preset.Length > Routes.Count)
        {
            Commissioning.SetPresetStageStatus("The selected vessel preset does not fit in the available route slots.");
            return false;
        }

        _syncing = true;
        try
        {
            for (var index = 0; index < Routes.Count; index++)
            {
                var row = Routes[index];
                if (index < preset.Length)
                {
                    row.Source = preset[index].Source;
                    row.Destination = preset[index].Destination;
                }
                else
                {
                    row.Source = "--";
                    row.Destination = "--";
                }
                row.IsDraft = false;
                UpdateModified(row);
            }

            RebuildGraphFromRows();
            ValidateRows();
            SyncSourcesFromRoutes();
            RefreshVisibleRoutes();
            RefreshLiveValues();
        }
        finally
        {
            _syncing = false;
        }

        SyncStatus = $"Commissioning preset loaded locally · {preset.Length} routes";
        Commissioning.SetPresetStageStatus("Preset loaded into Router as local changes. Review it, then use Apply to write it to Vektor.");
        RefreshActionState();
        return true;
    }

    public RouteRow? AddRoute()
    {
        if (!CanEdit) return null;
        var row = Routes.FirstOrDefault(candidate => candidate.Source == "--" && candidate.Destination == "--" && !candidate.IsDraft && !candidate.Modified);
        if (row is null) return null;
        row.IsDraft = true;
        RefreshVisibleRoutes();
        return row;
    }

    public void CancelEmptyDraft(RouteRow? row)
    {
        if (row is null || !row.IsDraft || row.Source != "--" || row.Destination != "--") return;
        row.IsDraft = false;
        ValidateRows();
        RefreshVisibleRoutes();
    }

    public IReadOnlyList<RouteChangePreview> GetModifiedPreviews()
    {
        var previews = new List<RouteChangePreview>();
        foreach (var row in Routes.Where(row => row.Modified).OrderBy(row => row.Slot))
        {
            var index = row.Slot - 1;
            var previousSource = DecodeSource(_deviceSource[index]);
            var previousDestination = DecodeDestination(_deviceDestination[index]);
            var previous = previousSource == "--" && previousDestination == "--"
                ? "Empty"
                : $"{DisplayEndpoint(previousSource)} → {DisplayEndpoint(previousDestination)}";
            var next = row.Source == "--" && row.Destination == "--"
                ? "Removed"
                : $"{DisplayEndpoint(row.Source)} → {DisplayEndpoint(row.Destination)}";
            previews.Add(new RouteChangePreview(row.Slot, previous, next));
        }
        return previews;
    }

    public void RefreshSignalTelemetry() => RefreshLiveValues();

    public void SetPwmRange(int pwm, double minimum, double maximum)
    {
        if (pwm is < 1 or > 32 || !double.IsFinite(minimum) || !double.IsFinite(maximum) || maximum <= minimum) return;
        _pwmMinimum[pwm - 1] = minimum;
        _pwmMaximum[pwm - 1] = maximum;
        foreach (var row in Routes.Where(row =>
                     string.Equals(row.Source, $"PWM{pwm}", StringComparison.OrdinalIgnoreCase)
                     || string.Equals(row.Destination, $"PWM{pwm}", StringComparison.OrdinalIgnoreCase)))
            UpdateLiveValue(row);
        LiveTelemetryUpdated?.Invoke(this, EventArgs.Empty);
    }

    public bool TryGetEndpointLiveTelemetry(
        string endpoint,
        out ushort value,
        out double minimum,
        out double maximum)
    {
        GetEndpointRange(endpoint, out minimum, out maximum);
        return TryGetLiveEndpointValue(endpoint, out value);
    }

    public void ClearLiveTelemetry()
    {
        _signals.Clear();
        RefreshLiveValues();
    }

    public string ValidationSummary
    {
        get => _validationSummary;
        private set => SetField(ref _validationSummary, value);
    }

    public string SyncStatus
    {
        get => _syncStatus;
        private set => SetField(ref _syncStatus, value);
    }

    public int RouteCount
    {
        get => _routeCount;
        private set => SetField(ref _routeCount, value);
    }

    public int ModifiedCount
    {
        get => _modifiedCount;
        private set
        {
            if (SetField(ref _modifiedCount, value))
            {
                OnPropertyChanged(nameof(HasModifiedRoutes));
                RefreshActionState();
            }
        }
    }

    public bool IsConnected => _isConnected;
    public bool IsBusy => _isBusy;
    public bool HasVehicleSnapshot => _hasVehicleSnapshot;
    public bool IsWaitingForVehicleSnapshot => _isConnected && !_hasVehicleSnapshot;
    public bool CanReload => _isConnected && !_isBusy;
    public bool CanEdit => _editingAllowed && _isConnected && !_isBusy && _hasVehicleSnapshot;
    public bool CanRevert => !_isBusy && _hasVehicleSnapshot && ModifiedCount > 0;
    public bool CanApply => _editingAllowed && _isConnected && !_isBusy && _hasVehicleSnapshot && ModifiedCount > 0 && _isConfigurationValid;
    public bool IsConfigurationValid => _isConfigurationValid;
    public bool HasValidationErrors => !_isConfigurationValid;
    public bool HasModifiedRoutes => ModifiedCount > 0;

    public void SetEditingAllowed(bool allowed)
    {
        if (_editingAllowed == allowed) return;
        _editingAllowed = allowed;
        foreach (var row in Routes) row.SetEditable(CanEdit);
        OnPropertyChanged(nameof(CanEdit));
        OnPropertyChanged(nameof(CanEditRoutesOrFunctionDraft));
        OnPropertyChanged(nameof(CanApply));
    }

    public Task ReloadFromVehicleAsync() => ReloadRequested?.Invoke() ?? Task.CompletedTask;
    public Task ApplyChangesAsync() => ApplyRequested?.Invoke() ?? Task.CompletedTask;

    public void ResetGraphLayout() => Graph.AutoArrange();

    public void SetConnectionState(bool connected)
    {
        if (_isConnected == connected)
        {
            return;
        }

        _isConnected = connected;
        OnPropertyChanged(nameof(IsConnected));
        OnPropertyChanged(nameof(IsWaitingForVehicleSnapshot));
        OnPropertyChanged(nameof(ShowRoutingTabs));
        OnPropertyChanged(nameof(ShowRoutingWaitingPanel));

        if (!connected)
        {
            SetPhysicalPwmCount(null);
            _isBusy = false;
            _hasVehicleSnapshot = false;
            Array.Clear(_deviceSource, 0, _deviceSource.Length);
            Array.Clear(_deviceDestination, 0, _deviceDestination.Length);
            _functionAutoCommitSlots.Clear();
            _syncing = true;
            try
            {
                foreach (var row in Routes)
                {
                    row.Source = "--";
                    row.Destination = "--";
                    row.Modified = false;
                    row.IsDraft = false;
                }
                RebuildGraphFromRows();
                ValidateRows();
                RefreshVisibleRoutes();
                ClearLiveTelemetry();
            }
            finally
            {
                _syncing = false;
            }
            SyncStatus = "Disconnected";
            OnPropertyChanged(nameof(IsBusy));
            OnPropertyChanged(nameof(HasVehicleSnapshot));
            OnPropertyChanged(nameof(CanEditRoutesOrFunctionDraft));
            OnPropertyChanged(nameof(IsWaitingForVehicleSnapshot));
            OnPropertyChanged(nameof(ShowRoutingTabs));
            OnPropertyChanged(nameof(ShowRoutingWaitingPanel));
        }
        else
        {
            SyncStatus = "Connected · routes not read yet";
        }

        RefreshActionState();
    }

    public void BeginVehicleOperation(string status)
    {
        if (!_isBusy)
        {
            _isBusy = true;
            OnPropertyChanged(nameof(IsBusy));
        }
        SyncStatus = status;
        RefreshActionState();
    }

    public void FailVehicleOperation(string status)
    {
        if (_isBusy)
        {
            _isBusy = false;
            OnPropertyChanged(nameof(IsBusy));
        }
        SyncStatus = status;
        RefreshActionState();
    }

    public void AcceptVehicleSnapshot(IEnumerable<ReceivedParameter> parameters, string? status = null)
    {
        var source = new int[32];
        var destination = new int[32];
        var haveSource = new bool[32];
        var haveDestination = new bool[32];

        foreach (var parameter in parameters)
        {
            if (!TryParseRouteParameterName(parameter.Name, out var slot, out var isSource))
            {
                continue;
            }

            var code = ToRouteCode(parameter);
            var index = slot - 1;
            if (isSource)
            {
                source[index] = code;
                haveSource[index] = true;
            }
            else
            {
                destination[index] = code;
                haveDestination[index] = true;
            }
        }

        var missing = new List<string>();
        for (var slot = 1; slot <= 32; slot++)
        {
            if (!haveSource[slot - 1]) missing.Add($"RT{slot}_SRC");
            if (!haveDestination[slot - 1]) missing.Add($"RT{slot}_DST");
        }
        if (missing.Count > 0)
        {
            throw new InvalidOperationException($"Route readback incomplete: missing {string.Join(", ", missing.Take(6))}{(missing.Count > 6 ? "…" : string.Empty)}");
        }

        _syncing = true;
        try
        {
            Array.Copy(source, _deviceSource, 32);
            Array.Copy(destination, _deviceDestination, 32);
            _functionAutoCommitSlots.Clear();
            _hasVehicleSnapshot = true;

            for (var slot = 1; slot <= 32; slot++)
            {
                var row = Routes[slot - 1];
                row.Source = DecodeSource(source[slot - 1]);
                row.Destination = DecodeDestination(destination[slot - 1]);
                row.Modified = false;
                row.IsDraft = false;
            }

            RebuildGraphFromRows();
            ValidateRows();
            SyncSourcesFromRoutes();
            RefreshVisibleRoutes();
            RefreshLiveValues();
        }
        finally
        {
            _syncing = false;
        }

        if (_isBusy)
        {
            _isBusy = false;
            OnPropertyChanged(nameof(IsBusy));
        }
        OnPropertyChanged(nameof(HasVehicleSnapshot));
        OnPropertyChanged(nameof(CanEditRoutesOrFunctionDraft));
        OnPropertyChanged(nameof(IsWaitingForVehicleSnapshot));
        OnPropertyChanged(nameof(ShowRoutingTabs));
        OnPropertyChanged(nameof(ShowRoutingWaitingPanel));
        SyncStatus = status ?? $"Vehicle routes loaded · {RouteCount} active";
        RefreshActionState();
    }

    public (int Source, int Destination) VehicleRouteCodes(int slot)
    {
        if (!HasVehicleSnapshot || slot is < 1 or > 32)
            throw new InvalidOperationException($"RT{slot}: no synchronized vehicle route.");
        return (_deviceSource[slot - 1], _deviceDestination[slot - 1]);
    }

    public IReadOnlyList<RouteParameterWrite> GetModifiedWrites()
    {
        var result = new List<RouteParameterWrite>();
        foreach (var row in Routes.Where(row => row.Modified))
        {
            if (!TryEncodeSource(row.Source, out var source)
                || !TryEncodeDestination(row.Destination, out var destination))
            {
                throw new InvalidOperationException($"RT{row.Slot} contains an endpoint that cannot be encoded.");
            }
            result.Add(new RouteParameterWrite(row.Slot, source, destination));
        }
        return result;
    }

    public RouteParameterWrite GetFunctionRouteWrite(int number)
    {
        if (number is < 1 or > 10) throw new ArgumentOutOfRangeException(nameof(number));
        if (!HasVehicleSnapshot) throw new InvalidOperationException("Router has no synchronized vehicle snapshot.");
        var destinationCode = 200 + number;
        var endpoint = VektorFunctionProtocol.Endpoint(number);
        var row = Routes.FirstOrDefault(r => string.Equals(r.Destination, endpoint, StringComparison.OrdinalIgnoreCase))
            ?? Routes.FirstOrDefault(r => r.Modified && _deviceDestination[r.Slot - 1] == destinationCode);
        if (row is null) throw new InvalidOperationException($"F{number} has no route row to synchronize.");

        // Selecting no source from the Functions assignment flow means remove the route,
        // not write an invalid RTn_SRC=0 / RTn_DST=FUNCn.IN pair.
        if (row.Source == "--") return new RouteParameterWrite(row.Slot, 0, 0);
        if (!TryEncodeSource(row.Source, out var source))
            throw new InvalidOperationException($"RT{row.Slot} source cannot be encoded.");
        return new RouteParameterWrite(row.Slot, source, destinationCode);
    }

    public void AcceptFunctionRouteReadback(int slot, int source, int destination, string status)
    {
        if (slot is < 1 or > 32) throw new ArgumentOutOfRangeException(nameof(slot));
        _syncing = true;
        try
        {
            _deviceSource[slot - 1] = source;
            _deviceDestination[slot - 1] = destination;
            _functionAutoCommitSlots.Remove(slot);
            var row = Routes[slot - 1];
            row.Source = DecodeSource(source);
            row.Destination = DecodeDestination(destination);
            row.Modified = false;
            row.IsDraft = false;
            RebuildGraphFromRows();
            ValidateRows();
            SyncSourcesFromRoutes();
            UpdateLiveValue(row);
            RefreshVisibleRoutes();
        }
        finally
        {
            _syncing = false;
        }
        if (_isBusy)
        {
            _isBusy = false;
            OnPropertyChanged(nameof(IsBusy));
        }
        SyncStatus = status;
        RefreshActionState();
    }

    public void Revert()
    {
        if (!_hasVehicleSnapshot || _isBusy)
        {
            return;
        }

        _syncing = true;
        try
        {
            for (var slot = 1; slot <= 32; slot++)
            {
                var row = Routes[slot - 1];
                row.Source = DecodeSource(_deviceSource[slot - 1]);
                row.Destination = DecodeDestination(_deviceDestination[slot - 1]);
                row.Modified = false;
                row.IsDraft = false;
            }
            RebuildGraphFromRows();
            ValidateRows();
            SyncSourcesFromRoutes();
            RefreshVisibleRoutes();
            RefreshLiveValues();
        }
        finally
        {
            _syncing = false;
        }
        SyncStatus = "Local route edits reverted to vehicle values";
        RefreshActionState();
    }

    private void GraphOnConnectionsChanged(object? sender, EventArgs e)
    {
        if (!_syncing)
        {
            SyncRowsFromGraph();
        }
    }

    private void RouteRowOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_syncing || sender is not RouteRow row)
        {
            return;
        }

        if (e.PropertyName is nameof(RouteRow.Source) or nameof(RouteRow.Destination))
        {
            var functionNumber = 0;
            var autoCommitFunction = e.PropertyName == nameof(RouteRow.Source) && row.IsDraft &&
                _functionAutoCommitSlots.Contains(row.Slot) &&
                VektorFunctionProtocol.TrySlot(row.Destination, out functionNumber);
            _syncing = true;
            try
            {
                UpdateModified(row);
                if (row.Source != "--" && row.Destination != "--") row.IsDraft = false;
                RebuildGraphFromRows();
                ValidateRows();
                SyncSourcesFromRoutes();
                UpdateLiveValue(row);
                RefreshVisibleRoutes();
            }
            finally
            {
                _syncing = false;
            }

            // A row opened from Functions is a click-to-commit assignment. Ordinary
            // Router edits still use Router's existing Apply/Revert workflow.
            if (autoCommitFunction && FunctionRouteCommitRequested is not null)
            {
                _functionAutoCommitSlots.Remove(row.Slot);
                _ = FunctionRouteCommitRequested(functionNumber);
            }
        }
    }

    private void SyncRowsFromGraph()
    {
        _syncing = true;
        try
        {
            var assignments = Graph.Connections.ToDictionary(c => c.Slot);

            for (var slot = 1; slot <= Routes.Count; slot++)
            {
                var row = Routes[slot - 1];
                if (assignments.TryGetValue(slot, out var route))
                {
                    row.Source = route.Source.Endpoint;
                    row.Destination = route.Target.Endpoint;
                    UpdateModified(row);
                }
                else if (_graphedSlots.Contains(slot))
                {
                    row.Source = "--";
                    row.Destination = "--";
                    UpdateModified(row);
                }
            }

            _graphedSlots.Clear();
            _graphedSlots.UnionWith(assignments.Keys.Where(slot => slot is >= 1 and <= 32));
            ValidateRows();
            SyncSourcesFromRoutes();
            RefreshVisibleRoutes();
        }
        finally
        {
            _syncing = false;
        }
    }

    private void UpdateModified(RouteRow row)
    {
        if (!_hasVehicleSnapshot)
        {
            row.Modified = true;
            return;
        }

        var index = row.Slot - 1;
        row.Modified = !TryEncodeSource(row.Source, out var source)
                       || !TryEncodeDestination(row.Destination, out var destination)
                       || source != _deviceSource[index]
                       || destination != _deviceDestination[index];
    }

    private void RebuildGraphFromRows()
    {
        var activeRows = Routes.Where(row => row.Source != "--" && row.Destination != "--").ToArray();
        Graph.RebuildConnections(
            activeRows
                .Where(row => Graph.ContainsEndpoint(row.Source) && Graph.ContainsEndpoint(row.Destination))
                .Where(row => IsSourceEndpoint(row.Source) && IsDestinationEndpoint(row.Destination))
                .Where(row => !RouteEndpointRules.IsSameComponent(row.Source, row.Destination))
                .Select(row => (row.Slot, row.Source, row.Destination)));
        _graphedSlots.Clear();
        _graphedSlots.UnionWith(Graph.Connections.Where(connection => connection.Slot <= 32)
                                                .Select(connection => connection.Slot));
    }

    private (int Active, int Invalid, int Conflicts, int Cycles, int Inactive, int IncompletePending) ValidateRouteRows(IReadOnlyList<RouteRow> rows)
    {
        var active = rows.Where(r => r.Source != "--" && r.Destination != "--").ToArray();

        var destinationCounts = active
            .Where(r => IsDestinationEndpoint(r.Destination))
            .GroupBy(r => r.Destination, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
        var azipodOutputCounts = active
            .Where(row => row.Destination.StartsWith("PWM", StringComparison.OrdinalIgnoreCase) &&
                AzipodRouteEndpoints.TryEncode(row.Source, isSource: true, out _))
            .GroupBy(row => row.Source, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.OrdinalIgnoreCase);

        var invalid = 0;
        var conflicts = 0;
        var inactive = 0;
        var incompletePending = 0;
        var structurallyValid = new List<RouteRow>();

        foreach (var row in rows)
        {
            if (row.Source == "--" && row.Destination == "--")
            {
                row.Status = "Empty";
                row.StatusGlyph = string.Empty;
                row.StatusDetail = "Unused route slot";
                continue;
            }

            if (row.Source == "--" || row.Destination == "--")
            {
                row.Status = row.IsDraft ? "Draft" : "Incomplete";
                row.StatusGlyph = "•";
                row.StatusDetail = row.Source == "--" ? "Choose a source endpoint" : "Choose a destination endpoint";
                inactive++;
                if (row.Modified || row.IsDraft) incompletePending++;
                continue;
            }

            if (DormantFamily(row) && IsSourceEndpoint(row.Source) && IsDestinationEndpoint(row.Destination))
            {
                row.Status="Dormant"; row.StatusGlyph=string.Empty; row.StatusDetail=UiLanguage.ResourceText("PropulsionRouteDormant");
                continue;
            }
            if (!Graph.ContainsEndpoint(row.Source) || !IsSourceEndpoint(row.Source))
            {
                row.Status = "Invalid";
                row.StatusGlyph = "!";
                row.StatusDetail = $"Source {row.Source} is not available";
                invalid++;
                continue;
            }

            if (!Graph.ContainsEndpoint(row.Destination) || !IsDestinationEndpoint(row.Destination) ||
                (VektorFunctionProtocol.TrySlot(row.Destination, out _) && _functions?.IsSupported != true))
            {
                row.Status = "Invalid";
                row.StatusGlyph = "!";
                row.StatusDetail = $"Destination {row.Destination} is not available";
                invalid++;
                continue;
            }

            if (RouteEndpointRules.IsSameComponent(row.Source, row.Destination))
            {
                row.Status = "Invalid";
                row.StatusGlyph = "!";
                row.StatusDetail = "A logic component cannot route back into itself";
                invalid++;
                continue;
            }

            var omniOutput = OmniRouteEndpoints.TryEncode(row.Source,true,out _);
            var omniInput = OmniRouteEndpoints.TryEncode(row.Destination,false,out _);
            var tunnelOutput = row.Source is "THRBOW.OUT" or "THRSTN.OUT";
            var omniSelected = _visibleFamily == PropulsionFamily.Omni;
            var localPwm = TryEncodeDestination(row.Destination, out var outputCode) && outputCode >= 1 && outputCode <= (PhysicalPwmCount ?? 32);
            if ((omniInput && (!row.Source.StartsWith("RC",StringComparison.OrdinalIgnoreCase) || active.Count(r=>r.Source==row.Source && OmniRouteEndpoints.TryEncode(r.Destination,false,out _))!=1)) ||
                ((omniOutput || (omniSelected && tunnelOutput)) &&
                 (!localPwm || active.Count(r => string.Equals(r.Source,row.Source,StringComparison.OrdinalIgnoreCase)) != 1)) ||
                (omniSelected && (row.Destination is "THRBOW.IN" or "THRSTN.IN")))
            {
                row.Status = "Invalid"; row.StatusGlyph = "!";
                row.StatusDetail = "OMNI+ requires direct RC inputs and unique local PWM outputs; no independent tunnel input.";
                invalid++; continue;
            }
            var aziOutput = AzipodRouteEndpoints.TryEncode(row.Source, isSource: true, out var aziCode);
            var aziInput = AzipodRouteEndpoints.TryEncode(row.Destination, isSource: false, out _);
            if (_azipodActuatorsSupported && aziOutput &&
                !row.Destination.StartsWith("PWM", StringComparison.OrdinalIgnoreCase))
            {
                row.Status = "Invalid";
                row.StatusGlyph = "!";
                row.StatusDetail = UiLanguage.ResourceText("AzipodRoutePwmRequired");
                invalid++;
                continue;
            }
            if (_azipodActuatorsSupported && aziOutput && azipodOutputCounts.GetValueOrDefault(row.Source) > 1)
            {
                row.Status = "Conflict";
                row.StatusGlyph = "!";
                row.StatusDetail = UiLanguage.ResourceText("AzipodRouteDuplicateOutput");
                conflicts++;
                continue;
            }

            if (destinationCounts.TryGetValue(row.Destination, out var count) && count > 1)
            {
                var other = active.FirstOrDefault(candidate => candidate.Slot != row.Slot
                    && string.Equals(candidate.Destination, row.Destination, StringComparison.OrdinalIgnoreCase));
                row.Status = "Conflict";
                row.StatusGlyph = "!";
                row.StatusDetail = other is null
                    ? $"{row.Destination} is assigned more than once"
                    : $"{row.Destination} is already used by route {other.Slot}";
                conflicts++;
                continue;
            }

            row.Status = "Active";
            row.StatusGlyph = string.Empty;
            row.StatusDetail = row.Modified ? "Valid route · pending local change" : "Valid route · synchronized with vehicle";
            if (aziOutput && !_azipodActuatorsSupported)
            {
                row.Status = "Dormant";
                row.StatusDetail = UiLanguage.ResourceText("AzipodRouteReserved");
            }
            else if (_propulsionBootReported &&
                ((omniInput || omniOutput) && _runningPropulsion != PropulsionFamily.Omni || (row.Source.StartsWith("VSP", StringComparison.OrdinalIgnoreCase) ||
                  row.Destination.StartsWith("VSP", StringComparison.OrdinalIgnoreCase)) && _runningPropulsion != PropulsionFamily.Vsp ||
                 (aziInput || aziOutput) && (_runningPropulsion != PropulsionFamily.Azi || _runningAzipodLayout != 1)))
            {
                row.Status = "Dormant";
                row.StatusDetail = UiLanguage.ResourceText("PropulsionRouteDormant");
            }
            else if (aziOutput)
            {
                var otherOutput = AzipodRouteEndpoints.Decode(aziCode % 10 == 1 ? aziCode + 1 : aziCode - 1, isSource: true)!;
                if (azipodOutputCounts.GetValueOrDefault(otherOutput) != 1)
                {
                    row.Status = "Dormant";
                    row.StatusDetail = UiLanguage.ResourceText("AzipodRouteNeedsPair");
                }
                else if (!_propulsionBootReported)
                {
                    row.Status = "Valid";
                    row.StatusDetail = UiLanguage.ResourceText("PropulsionBootUnconfirmed");
                }
            }
            structurallyValid.Add(row);
        }

        var cycleRows = FindCycleRows(structurallyValid);
        foreach (var row in cycleRows)
        {
            row.Status = "Cycle";
            row.StatusGlyph = "!";
            row.StatusDetail = "This route participates in a logic-component routing cycle";
        }

        return (active.Length, invalid, conflicts, cycleRows.Count, inactive, incompletePending);
    }

    private void ValidateRows()
    {
        var (active, invalid, conflicts, cycles, inactive, incompletePending) = ValidateRouteRows(Routes);
        RouteCount = active;
        var wasConfigurationValid = _isConfigurationValid;
        _isConfigurationValid = invalid == 0 && conflicts == 0 && cycles == 0 && incompletePending == 0;
        if (wasConfigurationValid != _isConfigurationValid)
        {
            OnPropertyChanged(nameof(IsConfigurationValid));
            OnPropertyChanged(nameof(HasValidationErrors));
        }
        ModifiedCount = Routes.Count(r => r.Modified);
        _functions?.SetRoutePending(_hasVehicleSnapshot && HasModifiedFunctionRoutes);

        foreach (var row in Routes)
        {
            foreach (var option in row.AllSourceOptions)
            {
                option.IsAvailable = option.Name == "--"
                    || string.Equals(option.Name, row.Source, StringComparison.OrdinalIgnoreCase)
                    || !RouteEndpointRules.IsSameComponent(option.Name, row.Destination);
            }

            foreach (var option in row.AllDestinationOptions)
            {
                option.IsAvailable = option.Name == "--"
                    || string.Equals(option.Name, row.Destination, StringComparison.OrdinalIgnoreCase)
                    || (!Routes.Any(other => other.Slot != row.Slot && string.Equals(other.Destination, option.Name, StringComparison.OrdinalIgnoreCase))
                        && !RouteEndpointRules.IsSameComponent(row.Source, option.Name));
            }

            row.RefreshAvailableOptions();
        }

        var problems = new List<string>();
        if (invalid > 0) problems.Add($"{invalid} invalid");
        if (conflicts > 0) problems.Add($"{conflicts} conflict");
        if (cycles > 0) problems.Add($"{cycles} cycle route");
        if (incompletePending > 0) problems.Add($"{incompletePending} incomplete");
        ValidationSummary = problems.Count > 0
            ? string.Join(" · ", problems)
            : inactive > 0
                ? $"Configuration valid · {inactive} inactive slot(s)"
                : "Configuration valid";

        if (_visibleFamily == PropulsionFamily.Omni) ValidationSummary += " · " + OmniRouteReadiness(false);
        UpdateGraphRouteStates();
        RefreshActionState();
    }

    private static HashSet<RouteRow> FindCycleRows(IEnumerable<RouteRow> rows)
    {
        var edges = rows
            .Select(row => (Row: row, Source: SourceComponentName(row.Source), Destination: DestinationComponentName(row.Destination)))
            .Where(edge => edge.Source is not null && edge.Destination is not null)
            .Select(edge => (edge.Row, Source: edge.Source!, Destination: edge.Destination!))
            .ToArray();

        var adjacency = edges
            .GroupBy(edge => edge.Source, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                group => group.Key,
                group => group.Select(edge => edge.Destination).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
                StringComparer.OrdinalIgnoreCase);

        var cycleRows = new HashSet<RouteRow>();
        foreach (var edge in edges)
        {
            if (HasPath(edge.Destination, edge.Source, adjacency, new HashSet<string>(StringComparer.OrdinalIgnoreCase)))
            {
                cycleRows.Add(edge.Row);
            }
        }
        return cycleRows;
    }

    private static bool HasPath(
        string current,
        string target,
        IReadOnlyDictionary<string, string[]> adjacency,
        HashSet<string> visited)
    {
        if (string.Equals(current, target, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
        if (!visited.Add(current) || !adjacency.TryGetValue(current, out var next))
        {
            return false;
        }
        return next.Any(node => HasPath(node, target, adjacency, visited));
    }

    private static string? SourceComponentName(string endpoint) =>
        ComponentName(endpoint, isSource: true);

    private static string? DestinationComponentName(string endpoint) =>
        ComponentName(endpoint, isSource: false);

    private static string? ComponentName(string endpoint, bool isSource)
    {
        var separator = endpoint.IndexOf('.');
        if (separator <= 0) return null;

        var port = endpoint[(separator + 1)..];
        var validPort = isSource
            ? port.StartsWith("OUT", StringComparison.OrdinalIgnoreCase)
              || port.Equals("RPM_OUT", StringComparison.OrdinalIgnoreCase)
            : port.StartsWith("IN", StringComparison.OrdinalIgnoreCase)
              || port.Equals("RPM_IN", StringComparison.OrdinalIgnoreCase);
        return (validPort && !endpoint.StartsWith("FUNC", StringComparison.OrdinalIgnoreCase) ||
                AzipodRouteEndpoints.TryEncode(endpoint, isSource, out _) || OmniRouteEndpoints.TryEncode(endpoint,isSource,out _))
            ? endpoint[..separator] : null;
    }


    private void RefreshVisibleRoutes()
    {
        // Do not show device routes or locally prepared function rows until the
        // vehicle has supplied a routing snapshot for this session.
        if (!_hasVehicleSnapshot)
        {
            if (VisibleRoutes.Count > 0) VisibleRoutes.Clear();
            return;
        }
        var desired = Routes
            .Where(row => ShowAllSlots || row.IsDraft || row.Source != "--" || row.Destination != "--" || row.Modified)
            .OrderBy(row => row.Slot)
            .ToList();

        if (VisibleRoutes.Count == desired.Count && VisibleRoutes.SequenceEqual(desired)) return;
        VisibleRoutes.Clear();
        foreach (var row in desired) VisibleRoutes.Add(row);
    }

    private void RefreshLiveValues()
    {
        foreach (var row in Routes)
        {
            UpdateLiveValue(row);
            UpdateEndpointOptionTelemetry(row);
        }
        UpdateGraphLiveTelemetry();
        LiveTelemetryUpdated?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateGraphLiveTelemetry()
    {
        Graph.ShowLiveTelemetry = GraphLiveTelemetryEnabled;
        if (!GraphLiveTelemetryEnabled) return;
        Graph.UpdateLiveTelemetry(endpoint => TryGetLiveEndpointValue(endpoint, out var value) ? value : null);
    }

    private void UpdateGraphRouteStates()
    {
        foreach (var connection in Graph.Connections)
        {
            if (connection.Slot is < 1 or > 32) continue;
            var row = Routes[connection.Slot - 1];
            var index = connection.Slot - 1;
            var wasEmpty = _hasVehicleSnapshot
                           && DecodeSource(_deviceSource[index]) == "--"
                           && DecodeDestination(_deviceDestination[index]) == "--";
            var isNew = row.Modified && wasEmpty && row.Source != "--" && row.Destination != "--";
            Graph.SetConnectionState(row.Slot, row.Modified, isNew, row.HasProblem, row.Status);
        }
    }

    private void UpdateEndpointOptionTelemetry(RouteRow row)
    {
        var show = IsAdvancedMode;
        foreach (var option in row.AllSourceOptions)
        {
            var hasValue = TryGetLiveEndpointValue(option.Name, out var value);
            option.SetLiveTelemetry(show, hasValue, value);
        }

        foreach (var option in row.AllDestinationOptions)
        {
            var hasValue = TryGetLiveEndpointValue(option.Name, out var value);
            option.SetLiveTelemetry(show, hasValue, value);
        }
    }

    private void UpdateLiveValue(RouteRow row)
    {
        var sourceValid = TryGetLiveEndpointValue(row.Source, out var sourceValue);
        row.SourceHasLiveValue = sourceValid;
        row.SourceLivePulseValue = sourceValid ? sourceValue : 1000;
        GetEndpointRange(row.Source, out var sourceMinimum, out var sourceMaximum);
        row.SourceLiveMinimum = sourceMinimum;
        row.SourceLiveMaximum = sourceMaximum;
        row.SourceLiveValueText = sourceValid ? $"{sourceValue} µs" : "—";
        row.SourceLiveTooltip = sourceValid
            ? $"Live source · {row.Source}: {sourceValue} µs"
            : row.Source == "--" ? "No source selected" : $"No live telemetry for {row.Source}";

        var destinationValid = TryGetLiveEndpointValue(row.Destination, out var destinationValue);
        row.DestinationHasLiveValue = destinationValid;
        row.DestinationLivePulseValue = destinationValid ? destinationValue : 1000;
        GetEndpointRange(row.Destination, out var destinationMinimum, out var destinationMaximum);
        row.DestinationLiveMinimum = destinationMinimum;
        row.DestinationLiveMaximum = destinationMaximum;
        row.DestinationLiveValueText = destinationValid ? $"{destinationValue} µs" : "—";
        row.DestinationLiveTooltip = destinationValid
            ? $"Live destination · {row.Destination}: {destinationValue} µs"
            : row.Destination == "--" ? "No destination selected" : $"No live telemetry for {row.Destination}";
    }

    private void GetEndpointRange(string endpoint, out double minimum, out double maximum)
    {
        minimum = 1000;
        maximum = 2000;
        if (VektorFunctionProtocol.TrySlot(endpoint, out _))
        {
            minimum = VektorFunctionProtocol.MinimumPulse;
            maximum = VektorFunctionProtocol.MaximumPulse;
            return;
        }
        if (endpoint.StartsWith("PWM", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(endpoint.AsSpan(3), out var pwm)
            && pwm is >= 1 and <= 32)
        {
            minimum = _pwmMinimum[pwm - 1];
            maximum = _pwmMaximum[pwm - 1];
        }
    }

    internal bool TryGetSourcePulse(string source, out ushort value) => _signals.TryGetPulse(source, out value);

    private bool TryGetLiveEndpointValue(string endpoint, out ushort value)
    {
        if (_signals.TryGetPulse(endpoint, out value)) return true;

        // Component inputs are not separately telemetered by Vektor. When an input
        // has exactly one configured route, its routed source sample is nevertheless
        // known and can be shown as an inferred live input. Measured endpoint values
        // above always take priority over this route-derived fallback.
        if (endpoint.Contains(".IN", StringComparison.OrdinalIgnoreCase))
        {
            var route = Routes.FirstOrDefault(row =>
                string.Equals(row.Destination, endpoint, StringComparison.OrdinalIgnoreCase) &&
                row.Source != "--");
            if (route is not null && _signals.TryGetPulse(route.Source, out value)) return true;
        }

        value = 0;
        return false;
    }

    private void RefreshActionState()
    {
        foreach (var row in Routes) row.SetEditable(CanEdit);
        OnPropertyChanged(nameof(CanEditRoutesOrFunctionDraft));
        OnPropertyChanged(nameof(CanReload));
        OnPropertyChanged(nameof(CanEdit));
        OnPropertyChanged(nameof(CanRevert));
        OnPropertyChanged(nameof(CanApply));
    }

    private static int ToRouteCode(ReceivedParameter parameter)
    {
        var rounded = (int)Math.Round(parameter.Value);
        if (Math.Abs(parameter.Value - rounded) > 0.01f)
        {
            throw new InvalidOperationException($"{parameter.Name} returned non-integer value {parameter.Value:G9}.");
        }
        return rounded;
    }

    private static bool TryParseRouteParameterName(string name, out int slot, out bool isSource)
    {
        slot = 0;
        isSource = false;
        if (!name.StartsWith("RT", StringComparison.Ordinal) || name.Length < 7)
        {
            return false;
        }

        var underscore = name.IndexOf('_', 2);
        if (underscore < 3 || !int.TryParse(name.AsSpan(2, underscore - 2), out slot) || slot is < 1 or > 32)
        {
            slot = 0;
            return false;
        }

        var suffix = name[(underscore + 1)..];
        if (suffix == "SRC")
        {
            isSource = true;
            return true;
        }
        if (suffix == "DST")
        {
            isSource = false;
            return true;
        }

        slot = 0;
        return false;
    }

    private static string DecodeSource(int value)
    {
        if (value == 0) return "--";
        if (value is >= 1 and <= 18) return $"RC{value}";
        if (value is 101 or 102) return $"VSP1.OUT{value - 100}";
        if (value == 103) return "VSP1.RPM_OUT";
        if (value is 111 or 112) return $"VSP2.OUT{value - 110}";
        if (value == 113) return "VSP2.RPM_OUT";
        if (value == 121) return "THRBOW.OUT";
        if (value == 131) return "THRSTN.OUT";
        if (OmniRouteEndpoints.Decode(value, true) is { } omni) return omni;
        if (AzipodRouteEndpoints.Decode(value, isSource: true) is { } azipod) return azipod;
        if (value is >= 301 and <= 316) return VektorSequencerProtocol.Output(value - 300);
        return $"UNKNOWN_SRC_{value}";
    }

    private static string DecodeDestination(int value)
    {
        if (value == 0) return "--";
        if (value is >= 1 and <= 32) return $"PWM{value}";
        if (value is 101 or 102) return $"VSP1.IN{value - 100}";
        if (value == 103) return "VSP1.RPM_IN";
        if (value is 111 or 112) return $"VSP2.IN{value - 110}";
        if (value == 113) return "VSP2.RPM_IN";
        if (value == 121) return "THRBOW.IN";
        if (value == 131) return "THRSTN.IN";
        if (OmniRouteEndpoints.Decode(value, false) is { } omni) return omni;
        if (AzipodRouteEndpoints.Decode(value, isSource: false) is { } azipod) return azipod;
        if (value is >= 201 and <= 210) return VektorFunctionProtocol.Endpoint(value - 200);
        return $"UNKNOWN_DST_{value}";
    }

    private static bool TryEncodeSource(string value, out int code)
    {
        code = 0;
        if (value == "--") return true;
        if (TryEncodeSequencer(value, ".OUT", 300, out code)) return true;
        if (value.StartsWith("RC", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(value.AsSpan(2), out var rc)
            && rc is >= 1 and <= 18)
        {
            code = rc;
            return true;
        }
        if (TryEncodeRpmEndpoint(value, "RPM_OUT", out code)) return true;
        if (TryEncodeThrusterEndpoint(value, isSource: true, out code)) return true;
        if (OmniRouteEndpoints.TryEncode(value, true, out code)) return true;
        if (AzipodRouteEndpoints.TryEncode(value, isSource: true, out code)) return true;
        return TryEncodeComponent(value, ".OUT", out code);
    }

    private static bool TryEncodeDestination(string value, out int code)
    {
        code = 0;
        if (value == "--") return true;
        if (value.StartsWith("PWM", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(value.AsSpan(3), out var pwm)
            && pwm is >= 1 and <= 32)
        {
            code = pwm;
            return true;
        }
        if (VektorFunctionProtocol.TrySlot(value, out var functionSlot))
        {
            code = VektorFunctionProtocol.Destination(functionSlot);
            return true;
        }
        if (TryEncodeRpmEndpoint(value, "RPM_IN", out code)) return true;
        if (TryEncodeThrusterEndpoint(value, isSource: false, out code)) return true;
        if (OmniRouteEndpoints.TryEncode(value, false, out code)) return true;
        if (AzipodRouteEndpoints.TryEncode(value, isSource: false, out code)) return true;
        return TryEncodeComponent(value, ".IN", out code);
    }

    private static bool TryEncodeSequencer(string value, string suffix, int basis, out int code)
    {
        code = 0;
        if (!value.StartsWith("SEQ", StringComparison.Ordinal) || !value.EndsWith(suffix, StringComparison.Ordinal) ||
            !int.TryParse(value.AsSpan(3, value.Length - 3 - suffix.Length), out var lane) || lane is < 1 or > 16) return false;
        code = basis + lane; return true;
    }

    private static bool TryEncodeThrusterEndpoint(string value, bool isSource, out int code)
    {
        code = 0;
        var suffix = isSource ? ".OUT" : ".IN";
        if (value.Equals($"THRBOW{suffix}", StringComparison.OrdinalIgnoreCase))
        {
            code = 121;
            return true;
        }
        if (value.Equals($"THRSTN{suffix}", StringComparison.OrdinalIgnoreCase))
        {
            code = 131;
            return true;
        }
        return false;
    }

    private static bool TryEncodeRpmEndpoint(string value, string suffix, out int code)
    {
        code = 0;
        if (!value.StartsWith("VSP", StringComparison.OrdinalIgnoreCase)
            || !value.EndsWith($".{suffix}", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var separator = value.IndexOf('.');
        if (separator <= 3
            || !int.TryParse(value.AsSpan(3, separator - 3), out var component)
            || component is < 1 or > 2)
        {
            return false;
        }

        // Firmware route codes use zero-based component/port packing:
        // VSP1 port 3 -> 103, VSP2 port 3 -> 113.
        code = 103 + (component - 1) * 10;
        return true;
    }

    private static bool TryEncodeComponent(string value, string marker, out int code)
    {
        code = 0;
        var markerIndex = value.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (markerIndex <= 3 || !value.StartsWith("VSP", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!int.TryParse(value.AsSpan(3, markerIndex - 3), out var component)
            || component is < 1 or > 2
            || !int.TryParse(value.AsSpan(markerIndex + marker.Length), out var port)
            || port is < 1 or > 2)
        {
            return false;
        }

        code = 101 + (component - 1) * 10 + (port - 1);
        return true;
    }

    private static bool IsSourceEndpoint(string value) =>
        value.StartsWith("RC", StringComparison.OrdinalIgnoreCase)
        || value.Contains(".OUT", StringComparison.OrdinalIgnoreCase)
        || OmniRouteEndpoints.TryEncode(value,true,out _)
        || AzipodRouteEndpoints.TryEncode(value, isSource: true, out _)
        || value.EndsWith(".RPM_OUT", StringComparison.OrdinalIgnoreCase);

    private static bool IsDestinationEndpoint(string value) =>
        value.StartsWith("PWM", StringComparison.OrdinalIgnoreCase)
        || value.StartsWith("SEQ", StringComparison.Ordinal) && value.EndsWith(".TRIGGER", StringComparison.Ordinal)
        || value.Contains(".IN", StringComparison.OrdinalIgnoreCase)
        || OmniRouteEndpoints.TryEncode(value,false,out _)
        || AzipodRouteEndpoints.TryEncode(value, isSource: false, out _)
        || value.EndsWith(".RPM_IN", StringComparison.OrdinalIgnoreCase);
}
