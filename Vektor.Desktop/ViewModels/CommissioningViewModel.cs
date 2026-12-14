using System.Collections.ObjectModel;
using Vektor.Desktop.Commissioning;
using Vektor.Desktop.Localization;
using Vektor.Desktop.Models;

namespace Vektor.Desktop.ViewModels;

public enum CommissioningStepState
{
    Waiting,
    Ok,
    Warning,
    NeedsAttention
}

public readonly record struct CommissioningHealthSnapshot(
    bool TransportConnected,
    bool HasHeartbeat,
    bool LinkDegraded,
    bool VehicleReady,
    bool HasParameterSnapshot,
    int AvailableSerialPorts,
    int RcInputPorts,
    string RcProtocol,
    bool RcSignalActive,
    int ActiveRcChannels,
    int ConfiguredPwmOutputs,
    int InvalidPwmOutputs,
    int ActivePwmOutputs,
    int RouteCount,
    bool RoutingValid,
    int ModifiedRoutes,
    bool RebootRequired);

public sealed record CommissioningVesselChoice(string Id, PropulsionFamily Family, int Configuration, string Name, string Description)
{
    public bool IsAzipod => Family == PropulsionFamily.Azi;
    public string DisplayName => $"{(Family == PropulsionFamily.Omni ? "OMNI+" : IsAzipod ? "AZI" : "VSP")} · {Name}";
}

public sealed record CommissioningRoutePresetItem(string Source, string Destination, string Note)
{
    public string RouteText => $"{Source} → {Destination}";
}

public sealed record CommissioningConnectionInstruction(string Title, string Detail);

public sealed class CommissioningStepViewModel : ViewModelBase
{
    private CommissioningStepState _state = CommissioningStepState.Waiting;
    private string _status = UiLanguage.Text("Waiting");
    private string _detail = string.Empty;

    public CommissioningStepState State
    {
        get => _state;
        private set
        {
            if (!SetField(ref _state, value)) return;
            OnPropertyChanged(nameof(IsWaiting));
            OnPropertyChanged(nameof(IsOk));
            OnPropertyChanged(nameof(IsWarning));
            OnPropertyChanged(nameof(NeedsAttention));
        }
    }

    public string Status { get => _status; private set => SetField(ref _status, value); }
    public string Detail { get => _detail; private set => SetField(ref _detail, value); }

    public bool IsWaiting => State == CommissioningStepState.Waiting;
    public bool IsOk => State == CommissioningStepState.Ok;
    public bool IsWarning => State == CommissioningStepState.Warning;
    public bool NeedsAttention => State == CommissioningStepState.NeedsAttention;

    internal void Set(CommissioningStepState state, string status, string detail)
    {
        State = state;
        Status = UiLanguage.Text(status);
        Detail = detail;
    }
}

/// <summary>
/// Shared, presentation-neutral commissioning health model. The first UI pass is
/// intentionally status-only; later guided actions can be added without changing
/// the Router tab/navigation contract.
/// </summary>
public sealed class CommissioningViewModel : ViewModelBase
{
    private readonly IReadOnlyList<CommissioningVesselDefinition> _vesselDefinitions;
    private CommissioningHealthSnapshot _lastSnapshot;
    private bool _hasSnapshot;
    private string _overallSummary = UiLanguage.Text("Waiting for vehicle");
    private CommissioningVesselChoice? _selectedVessel;
    private bool _aftBowThrusterInstalled;
    private string _presetStatus = UiLanguage.Text("Choose a vessel to load its commissioning preset.");

    public CommissioningViewModel()
    {
        _vesselDefinitions = CommissioningPresetCatalog.LoadAll();
        BuildVesselChoices();
    }

    public ObservableCollection<CommissioningVesselChoice> VesselChoices { get; } = [];
    public ObservableCollection<CommissioningRoutePresetItem> PresetRoutes { get; } = [];
    public ObservableCollection<CommissioningConnectionInstruction> ConnectionGuidance { get; } = [];

    public CommissioningVesselChoice? SelectedVessel
    {
        get => _selectedVessel;
        set
        {
            if (!SetField(ref _selectedVessel, value)) return;
            OnPropertyChanged(nameof(HasSelectedVessel));
            OnPropertyChanged(nameof(SelectedVesselName));
            OnPropertyChanged(nameof(SelectedVesselDescription));
            OnPropertyChanged(nameof(IsAftSelected));
            OnPropertyChanged(nameof(IsVwtSelected));
            OnPropertyChanged(nameof(IsFerrySelected));
            LoadSelectedPreset();
        }
    }

    public bool HasSelectedVessel => SelectedVessel is not null;
    public string SelectedVesselName => SelectedVessel?.Name ?? UiLanguage.Text("No vessel selected");
    public string SelectedVesselDescription => SelectedVessel?.Description ?? string.Empty;
    public bool IsAftSelected => SelectedVessel?.Id == "aft";
    public bool IsVwtSelected => SelectedVessel?.Id == "vwt";
    public bool IsFerrySelected => SelectedVessel?.Id == "ferry";
    public CommissioningVesselChoice? AftVesselChoice => VesselChoices.FirstOrDefault(choice => choice.Id == "aft");
    public CommissioningVesselChoice? VwtVesselChoice => VesselChoices.FirstOrDefault(choice => choice.Id == "vwt");
    public CommissioningVesselChoice? FerryVesselChoice => VesselChoices.FirstOrDefault(choice => choice.Id == "ferry");
    public string PresetStatus { get => _presetStatus; private set => SetField(ref _presetStatus, value); }
    public int PresetRouteCount => PresetRoutes.Count;
    public bool HasPresetRoutes => PresetRoutes.Count > 0;

    public event EventHandler? PresetChanged;

    public CommissioningStepViewModel Connection { get; } = new();
    public CommissioningStepViewModel SerialReceiver { get; } = new();
    public CommissioningStepViewModel RcInput { get; } = new();
    public CommissioningStepViewModel PwmOutputs { get; } = new();
    public CommissioningStepViewModel Routing { get; } = new();
    public CommissioningStepViewModel Verification { get; } = new();

    public string OverallSummary { get => _overallSummary; private set => SetField(ref _overallSummary, value); }

    public void Update(CommissioningHealthSnapshot snapshot)
    {
        _lastSnapshot = snapshot;
        _hasSnapshot = true;

        UpdateConnection(snapshot);
        UpdateSerial(snapshot);
        UpdateRc(snapshot);
        UpdatePwm(snapshot);
        UpdateRouting(snapshot);
        UpdateVerification(snapshot);
        UpdateSummary();
    }

    public void RefreshLanguage()
    {
        var selectedId = SelectedVessel?.Id;
        BuildVesselChoices();
        if (!string.IsNullOrWhiteSpace(selectedId))
            SelectedVessel = VesselChoices.FirstOrDefault(choice => choice.Id == selectedId);
        else
            LoadSelectedPreset();

        if (_hasSnapshot) Update(_lastSnapshot);
        else OverallSummary = UiLanguage.Text("Waiting for vehicle");
    }

    public void SetAftBowThrusterInstalled(bool installed)
    {
        if (_aftBowThrusterInstalled == installed) return;
        _aftBowThrusterInstalled = installed;
        if (SelectedVessel?.Id == "aft") LoadSelectedPreset();
    }

    public void SetPresetStageStatus(string englishStatus)
    {
        PresetStatus = UiLanguage.Text(englishStatus);
    }

    private void BuildVesselChoices()
    {
        VesselChoices.Clear();
        foreach (var definition in _vesselDefinitions)
        {
            VesselChoices.Add(new CommissioningVesselChoice(
                definition.Id,
                definition.PropulsionFamily,
                definition.Configuration,
                definition.Strings.Name.Resolve(UiLanguage.Current),
                definition.Strings.Description.Resolve(UiLanguage.Current)));
        }

        OnPropertyChanged(nameof(VesselChoices));
        OnPropertyChanged(nameof(AftVesselChoice));
        OnPropertyChanged(nameof(VwtVesselChoice));
        OnPropertyChanged(nameof(FerryVesselChoice));
    }

    private void LoadSelectedPreset()
    {
        PresetRoutes.Clear();
        ConnectionGuidance.Clear();

        if (SelectedVessel is null)
        {
            PresetStatus = UiLanguage.Text("Choose a vessel to load its commissioning preset.");
            NotifyPresetChanged();
            return;
        }

        var definition = _vesselDefinitions.FirstOrDefault(item =>
            string.Equals(item.Id, SelectedVessel.Id, StringComparison.OrdinalIgnoreCase));
        if (definition is null)
        {
            PresetStatus = $"Missing commissioning definition for '{SelectedVessel.Id}'.";
            NotifyPresetChanged();
            return;
        }

        AddRoutes(definition.Routes);
        AddConnections(definition.Connections);

        foreach (var section in definition.OptionalSections)
        {
            if (!IsOptionalConditionEnabled(section.Condition)) continue;
            AddRoutes(section.Routes);
            AddConnections(section.Connections);
        }

        PresetStatus = UiLanguage.Text("Preset loaded for review. Nothing has been written to the vehicle yet.");
        NotifyPresetChanged();
    }

    private void AddRoutes(IEnumerable<CommissioningRouteDefinition> routes)
    {
        foreach (var route in routes)
        {
            PresetRoutes.Add(new CommissioningRoutePresetItem(
                route.Source,
                route.Destination,
                route.Note.Resolve(UiLanguage.Current)));
        }
    }

    private void AddConnections(IEnumerable<CommissioningConnectionDefinition> connections)
    {
        foreach (var connection in connections)
        {
            ConnectionGuidance.Add(new CommissioningConnectionInstruction(
                connection.Title.Resolve(UiLanguage.Current),
                connection.Detail.Resolve(UiLanguage.Current)));
        }
    }

    private bool IsOptionalConditionEnabled(string condition) =>
        string.Equals(condition, "aftBowThrusterInstalled", StringComparison.OrdinalIgnoreCase)
        && _aftBowThrusterInstalled;

    private void NotifyPresetChanged()
    {
        OnPropertyChanged(nameof(PresetRouteCount));
        OnPropertyChanged(nameof(HasPresetRoutes));
        PresetChanged?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateConnection(CommissioningHealthSnapshot s)
    {
        if (!s.TransportConnected)
        {
            Connection.Set(CommissioningStepState.Waiting, "Waiting", UiLanguage.Text("Connect to a controller running Vektor to begin commissioning."));
            return;
        }
        if (!s.HasHeartbeat)
        {
            Connection.Set(CommissioningStepState.Waiting, "Waiting", UiLanguage.Text("Transport open · waiting for heartbeat."));
            return;
        }
        if (s.LinkDegraded)
        {
            Connection.Set(CommissioningStepState.Warning, "Warning", UiLanguage.Text("MAVLink active · heartbeat is delayed."));
            return;
        }
        if (!s.VehicleReady)
        {
            Connection.Set(CommissioningStepState.Waiting, "Waiting", UiLanguage.Text("Heartbeat received · synchronizing parameters."));
            return;
        }
        Connection.Set(CommissioningStepState.Ok, "OK", UiLanguage.Text("MAVLink and parameter synchronization ready."));
    }

    private void UpdateSerial(CommissioningHealthSnapshot s)
    {
        if (!s.HasParameterSnapshot)
        {
            SerialReceiver.Set(CommissioningStepState.Waiting, "Waiting", UiLanguage.Text("Waiting for controller serial parameters."));
            return;
        }
        if (s.AvailableSerialPorts == 0)
        {
            SerialReceiver.Set(CommissioningStepState.NeedsAttention, "Needs attention", UiLanguage.Text("No serial ports were reported by the controller."));
            return;
        }
        if (s.RcInputPorts > 1)
        {
            SerialReceiver.Set(CommissioningStepState.NeedsAttention, "Needs attention", UiLanguage.Text("More than one serial port is configured as RC Input."));
            return;
        }
        if (s.RcInputPorts == 0)
        {
            SerialReceiver.Set(CommissioningStepState.Warning, "Warning", UiLanguage.Text("No serial port is configured as RC Input."));
            return;
        }
        if (s.RcSignalActive)
        {
            var protocol = string.IsNullOrWhiteSpace(s.RcProtocol) ? UiLanguage.Text("receiver active") : s.RcProtocol;
            SerialReceiver.Set(CommissioningStepState.Ok, "OK", string.Format(UiLanguage.Text("RC Input configured · {0}."), protocol));
            return;
        }
        SerialReceiver.Set(CommissioningStepState.Warning, "Warning", UiLanguage.Text("RC Input configured · waiting for receiver."));
    }

    private void UpdateRc(CommissioningHealthSnapshot s)
    {
        if (!s.HasParameterSnapshot)
        {
            RcInput.Set(CommissioningStepState.Waiting, "Waiting", UiLanguage.Text("RC input check starts after parameter synchronization."));
            return;
        }
        if (s.RcInputPorts == 0)
        {
            RcInput.Set(CommissioningStepState.NeedsAttention, "Needs attention", UiLanguage.Text("Configure an RC Input serial port first."));
            return;
        }
        if (s.ActiveRcChannels > 0)
        {
            RcInput.Set(CommissioningStepState.Ok, "OK", string.Format(UiLanguage.Text("{0} live RC channel(s) detected."), s.ActiveRcChannels));
            return;
        }
        RcInput.Set(CommissioningStepState.Warning, "Warning", UiLanguage.Text("No live RC channels detected yet."));
    }

    private void UpdatePwm(CommissioningHealthSnapshot s)
    {
        if (!s.HasParameterSnapshot)
        {
            PwmOutputs.Set(CommissioningStepState.Waiting, "Waiting", UiLanguage.Text("PWM checks start after parameter synchronization."));
            return;
        }
        if (s.InvalidPwmOutputs > 0)
        {
            PwmOutputs.Set(CommissioningStepState.NeedsAttention, "Needs attention", string.Format(UiLanguage.Text("{0} PWM output(s) have invalid calibration values."), s.InvalidPwmOutputs));
            return;
        }
        if (s.ConfiguredPwmOutputs == 0)
        {
            PwmOutputs.Set(CommissioningStepState.Warning, "Warning", UiLanguage.Text("No PWM calibration parameters are available."));
            return;
        }
        var detail = s.ActivePwmOutputs > 0
            ? string.Format(UiLanguage.Text("Calibration loaded for {0} output(s) · {1} currently active."), s.ConfiguredPwmOutputs, s.ActivePwmOutputs)
            : string.Format(UiLanguage.Text("Calibration loaded for {0} output(s)."), s.ConfiguredPwmOutputs);
        PwmOutputs.Set(CommissioningStepState.Ok, "OK", detail);
    }

    private void UpdateRouting(CommissioningHealthSnapshot s)
    {
        if (!s.HasParameterSnapshot)
        {
            Routing.Set(CommissioningStepState.Waiting, "Waiting", UiLanguage.Text("Routing check starts after the vehicle route table is loaded."));
            return;
        }
        if (!s.RoutingValid)
        {
            Routing.Set(CommissioningStepState.NeedsAttention, "Needs attention", UiLanguage.Text("Routing validation reports a conflict."));
            return;
        }
        if (s.RouteCount == 0)
        {
            Routing.Set(CommissioningStepState.Warning, "Warning", UiLanguage.Text("No active routes are configured."));
            return;
        }
        if (s.ModifiedRoutes > 0)
        {
            Routing.Set(CommissioningStepState.Warning, "Warning", string.Format(UiLanguage.Text("{0} active route(s) · {1} local change(s) not yet applied."), s.RouteCount, s.ModifiedRoutes));
            return;
        }
        Routing.Set(CommissioningStepState.Ok, "OK", string.Format(UiLanguage.Text("{0} active route(s) · configuration valid."), s.RouteCount));
    }

    private void UpdateVerification(CommissioningHealthSnapshot s)
    {
        var core = new[] { Connection.State, SerialReceiver.State, RcInput.State, PwmOutputs.State, Routing.State };
        if (core.Contains(CommissioningStepState.NeedsAttention))
        {
            Verification.Set(CommissioningStepState.NeedsAttention, "Needs attention", UiLanguage.Text("Resolve the red commissioning checks before final verification."));
            return;
        }
        if (s.RebootRequired)
        {
            Verification.Set(CommissioningStepState.Warning, "Warning", UiLanguage.Text("Saved serial configuration requires a Vektor reboot."));
            return;
        }
        if (core.Contains(CommissioningStepState.Waiting))
        {
            Verification.Set(CommissioningStepState.Waiting, "Waiting", UiLanguage.Text("Complete the preceding checks to unlock final verification."));
            return;
        }
        if (core.Contains(CommissioningStepState.Warning))
        {
            Verification.Set(CommissioningStepState.Warning, "Warning", UiLanguage.Text("Core checks are available, but some commissioning items still need attention."));
            return;
        }
        Verification.Set(CommissioningStepState.Ok, "OK", UiLanguage.Text("Core commissioning checks pass. Final guided verification can be added here."));
    }

    private void UpdateSummary()
    {
        var steps = new[] { Connection, SerialReceiver, RcInput, PwmOutputs, Routing, Verification };
        var ok = steps.Count(step => step.State == CommissioningStepState.Ok);
        var warnings = steps.Count(step => step.State == CommissioningStepState.Warning);
        var attention = steps.Count(step => step.State == CommissioningStepState.NeedsAttention);
        if (attention > 0)
            OverallSummary = string.Format(UiLanguage.Text("{0}/6 checks OK · {1} need attention"), ok, attention);
        else if (warnings > 0)
            OverallSummary = string.Format(UiLanguage.Text("{0}/6 checks OK · {1} warning(s)"), ok, warnings);
        else if (ok == 6)
            OverallSummary = UiLanguage.Text("6/6 checks OK");
        else
            OverallSummary = string.Format(UiLanguage.Text("{0}/6 checks OK"), ok);
    }
}
