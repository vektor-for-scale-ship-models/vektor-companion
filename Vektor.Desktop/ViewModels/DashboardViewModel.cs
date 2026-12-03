using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using Vektor.Desktop.Localization;

namespace Vektor.Desktop.ViewModels;

public readonly record struct DashboardValueBar(
    string Label,
    string ValueText,
    double Minimum,
    double Maximum,
    double Value,
    bool IsActive);

public readonly record struct DashboardVspState(
    int? X,
    int? Y,
    int CenterX,
    int CenterY,
    int LimiterRadius,
    bool DirectionCw)
{
    public bool HasTelemetry => X.HasValue || Y.HasValue;
}

public readonly record struct DashboardHealthSnapshot(
    string ConnectionStatus,
    string HeartbeatStatus,
    string SystemStatus,
    bool LinkDegraded,
    bool VehicleReady,
    string RcProtocol,
    bool RcSignalActive,
    int ActiveRcChannels,
    string RcSummary,
    IReadOnlyList<DashboardValueBar> RcValues,
    int RouteCount,
    int ModifiedRoutes,
    bool RoutingValid,
    int ConfiguredPwmOutputs,
    int ActivePwmOutputs,
    string PwmSummary,
    IReadOnlyList<DashboardValueBar> PwmValues,
    DashboardVspState Vsp1,
    DashboardVspState Vsp2,
    string GpsStatus,
    string GpsPosition,
    string GpsMotion,
    int AvailableSerialPorts,
    int RcInputPorts,
    bool RebootRequired,
    int PendingChanges);

public sealed class DashboardTileViewModel : ViewModelBase
{
    private readonly DashboardTileSettingsViewModel _settings;
    private readonly SettingsViewModel _appearanceSettings;
    private readonly Action _layoutChanged;
    private readonly VspUnitPresentationViewModel _vsp1;
    private readonly VspUnitPresentationViewModel _vsp2;
    private readonly VesselPreviewViewModel _vesselPreview;
    private IReadOnlyList<DashboardValueBar> _allValueRows = [];
    private string _status = "—";
    private string _primary = "—";
    private string _secondary = string.Empty;
    private string _live = string.Empty;
    private string _valueText = "—";
    private string _valueUnit = string.Empty;
    private DashboardValueReading? _lastValueReading;

    public DashboardTileViewModel(DashboardTileSettingsViewModel settings, SettingsViewModel appearanceSettings,
                                  VspUnitPresentationViewModel vsp1, VspUnitPresentationViewModel vsp2,
                                  VesselPreviewViewModel vesselPreview, Action layoutChanged)
    {
        _settings = settings;
        _appearanceSettings = appearanceSettings;
        _vsp1 = vsp1;
        _vsp2 = vsp2;
        _vesselPreview = vesselPreview;
        _layoutChanged = layoutChanged;
        _settings.PropertyChanged += SettingsChanged;
        _appearanceSettings.PropertyChanged += AppearanceSettingsChanged;
        _vsp1.PropertyChanged += VspUnitChanged;
        _vsp2.PropertyChanged += VspUnitChanged;
    }

    public string Id => _settings.Id;
    public string InstanceId => _settings.InstanceId;
    public string Title => _settings.Title;
    public bool IsVisible => _settings.IsVisible;
    public string Size => _settings.Size;
    public int GridSpan => _settings.GridSpan;
    public int GridWidthSpan => _settings.GridWidthSpan;
    public int GridHeightSpan => _settings.GridHeightSpan;
    public int GridPosition => _settings.Position;
    public bool ShowStatus => _settings.ShowStatus;
    public bool ShowDetails => _settings.ShowDetails;
    public bool ShowLiveValues => _settings.ShowLiveValues;
    public bool IsSelected => _appearanceSettings.SelectedDashboardTile?.InstanceId == InstanceId;

    public bool IsRcInput => Id == "RcInput";
    public bool IsPwmOutput => Id == "PwmOutput";
    public bool IsVsp => Id == "Vsp";
    public bool IsVessel => Id == "Vessel";
    public bool IsNavigation => Id == "Navigation";
    public bool IsSystem => Id == "System";
    public bool IsValue => Id == "Value";
    public bool IsValueBarTile => IsRcInput || IsPwmOutput;
    public bool ShowValueBars => IsValueBarTile;
    public bool ShowVspGraphic => IsVsp;
    public string ValueTitle => _settings.Title;
    public string ValueText { get => _valueText; private set => SetField(ref _valueText, value); }
    public string ValueUnit { get => _valueUnit; private set => SetField(ref _valueUnit, value); }
    public string ValueSourceId => _settings.ValueSourceId;
    public VesselPreviewViewModel VesselPreview => _vesselPreview;
    public bool VesselVertical => _settings.IsVesselVertical;
    public bool VesselRotate180 => _settings.VesselRotate180;

    public ObservableCollection<DashboardValueBar> ValueRows { get; } = [];
    public string Status { get => _status; private set => SetField(ref _status, value); }
    public string Primary { get => _primary; private set => SetField(ref _primary, value); }
    public string Secondary { get => _secondary; private set => SetField(ref _secondary, value); }
    public string Live { get => _live; private set => SetField(ref _live, value); }

    public VspUnitPresentationViewModel VspUnit => _settings.VspUnit == "VSP2" ? _vsp2 : _vsp1;
    public string VspUnitLabel => VspUnit.Name;
    public string VspXDisplay => $"X {VspUnit.RodX}";
    public string VspYDisplay => $"Y {VspUnit.RodY}";
    public bool VspReadoutRods => _settings.VspReadout == "Rods";
    public bool VspReadoutThrust => _settings.VspReadout == "Thrust";
    public bool VspReadoutAuthority => _settings.VspReadout == "Authority";
    public bool VspReadoutVst => _settings.VspReadout == "Vst";
    public string VspMagnitudeText => double.IsFinite(VspUnit.MappedThrustMagnitude)
        ? $"{UiLanguage.ResourceText("DashboardVspMagnitudeShort")} {VspUnit.MappedThrustMagnitude * 100:0}%"
        : $"{UiLanguage.ResourceText("DashboardVspMagnitudeShort")} —";
    public string VspAzimuthText => double.IsFinite(VspUnit.MappedThrustDirectionDegrees)
        ? $"{UiLanguage.ResourceText("DashboardVspAzimuthShort")} {VspUnit.MappedThrustDirectionDegrees:0}°"
        : $"{UiLanguage.ResourceText("DashboardVspAzimuthShort")} —";
    public int VspForceScalePercent => _appearanceSettings.ForceScalePercent;
    public bool VspShowResultantForce => _appearanceSettings.ShowResultantForce;
    public bool VspShowMappedThrust => _appearanceSettings.ShowMappedThrust;
    public bool VspThrustReadoutUseAccent => _appearanceSettings.UseAccentThrustReadouts;

    internal void SetContent(string status, string primary, string secondary, string live)
    {
        Status = status;
        Primary = primary;
        Secondary = secondary;
        Live = live;
    }

    internal void SetValueRows(IReadOnlyList<DashboardValueBar> values)
    {
        _allValueRows = values;
        RefreshVisibleValueRows();
    }


    internal void SetValueReading(DashboardValueReading? reading)
    {
        _lastValueReading = reading;
        if (reading is not { } current)
        {
            ValueText = "—";
            ValueUnit = string.IsNullOrWhiteSpace(_settings.ValueUnitOverride) ? string.Empty : _settings.ValueUnitOverride;
            return;
        }

        var value = string.IsNullOrWhiteSpace(current.Value) ? "—" : current.Value;
        if (_settings.ValueDecimals >= 0 && TryParseNumber(value, out var numeric))
            value = numeric.ToString($"F{_settings.ValueDecimals}", CultureInfo.CurrentCulture);
        ValueText = value;
        ValueUnit = string.IsNullOrWhiteSpace(_settings.ValueUnitOverride) ? current.Unit ?? string.Empty : _settings.ValueUnitOverride;
    }

    private static bool TryParseNumber(string value, out double numeric) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out numeric) ||
        double.TryParse(value, NumberStyles.Float, CultureInfo.CurrentCulture, out numeric);

    internal void RefreshLanguage()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(ValueTitle));
        OnPropertyChanged(nameof(VspUnitLabel));
        OnPropertyChanged(nameof(VspMagnitudeText));
        OnPropertyChanged(nameof(VspAzimuthText));
    }

    internal void Detach()
    {
        _settings.PropertyChanged -= SettingsChanged;
        _appearanceSettings.PropertyChanged -= AppearanceSettingsChanged;
        _vsp1.PropertyChanged -= VspUnitChanged;
        _vsp2.PropertyChanged -= VspUnitChanged;
    }

    private void VspUnitChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!ReferenceEquals(sender, VspUnit)) return;
        if (e.PropertyName == nameof(VspUnitPresentationViewModel.RodX))
            OnPropertyChanged(nameof(VspXDisplay));
        else if (e.PropertyName == nameof(VspUnitPresentationViewModel.RodY))
            OnPropertyChanged(nameof(VspYDisplay));
        else if (e.PropertyName == nameof(VspUnitPresentationViewModel.MappedThrustMagnitude))
            OnPropertyChanged(nameof(VspMagnitudeText));
        else if (e.PropertyName == nameof(VspUnitPresentationViewModel.MappedThrustDirectionDegrees))
            OnPropertyChanged(nameof(VspAzimuthText));
    }

    private void NotifyVspReadoutChanged()
    {
        OnPropertyChanged(nameof(VspReadoutRods));
        OnPropertyChanged(nameof(VspReadoutThrust));
        OnPropertyChanged(nameof(VspReadoutAuthority));
        OnPropertyChanged(nameof(VspReadoutVst));
    }

    private int VisibleRowCount => GridSpan == 2 ? 8 : 4;

    private void RefreshVisibleValueRows()
    {
        ValueRows.Clear();
        var skip = IsValueBarTile ? Math.Max(0, _settings.ChannelStart - 1) : 0;
        foreach (var value in _allValueRows.Skip(skip).Take(VisibleRowCount)) ValueRows.Add(value);
    }

    private void SettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(DashboardTileSettingsViewModel.IsVisible))
        {
            OnPropertyChanged(nameof(IsVisible));
            _layoutChanged();
        }
        if (e.PropertyName is nameof(DashboardTileSettingsViewModel.Position))
        {
            OnPropertyChanged(nameof(GridPosition));
            _layoutChanged();
        }
        if (e.PropertyName is nameof(DashboardTileSettingsViewModel.Size))
        {
            OnPropertyChanged(nameof(Size));
            OnPropertyChanged(nameof(GridSpan));
            OnPropertyChanged(nameof(GridWidthSpan));
            OnPropertyChanged(nameof(GridHeightSpan));
            OnPropertyChanged(nameof(VesselVertical));
            RefreshVisibleValueRows();
            _layoutChanged();
        }
        if (e.PropertyName is nameof(DashboardTileSettingsViewModel.ShowStatus)) OnPropertyChanged(nameof(ShowStatus));
        if (e.PropertyName is nameof(DashboardTileSettingsViewModel.ShowDetails)) OnPropertyChanged(nameof(ShowDetails));
        if (e.PropertyName is nameof(DashboardTileSettingsViewModel.ShowLiveValues))
        {
            OnPropertyChanged(nameof(ShowLiveValues));
            OnPropertyChanged(nameof(ShowValueBars));
            OnPropertyChanged(nameof(ShowVspGraphic));
        }
        if (e.PropertyName is nameof(DashboardTileSettingsViewModel.ChannelStart)) RefreshVisibleValueRows();
        if (e.PropertyName is nameof(DashboardTileSettingsViewModel.VesselRotate180))
            OnPropertyChanged(nameof(VesselRotate180));
        if (e.PropertyName is nameof(DashboardTileSettingsViewModel.VspUnit))
        {
            OnPropertyChanged(nameof(VspUnit));
            OnPropertyChanged(nameof(VspUnitLabel));
            OnPropertyChanged(nameof(VspXDisplay));
            OnPropertyChanged(nameof(VspYDisplay));
            OnPropertyChanged(nameof(VspMagnitudeText));
            OnPropertyChanged(nameof(VspAzimuthText));
        }
        if (e.PropertyName == nameof(DashboardTileSettingsViewModel.VspReadout)) NotifyVspReadoutChanged();
        if (e.PropertyName is nameof(DashboardTileSettingsViewModel.Title) or nameof(DashboardTileSettingsViewModel.CustomTitle))
        {
            OnPropertyChanged(nameof(Title));
            OnPropertyChanged(nameof(ValueTitle));
        }
        if (e.PropertyName == nameof(DashboardTileSettingsViewModel.ValueSourceId))
        {
            OnPropertyChanged(nameof(ValueSourceId));
            OnPropertyChanged(nameof(ValueTitle));
        }
        if (e.PropertyName is nameof(DashboardTileSettingsViewModel.ValueUnitOverride)
            or nameof(DashboardTileSettingsViewModel.ValueDecimals))
        {
            OnPropertyChanged(nameof(ValueTitle));
            SetValueReading(_lastValueReading);
        }
    }

    private void AppearanceSettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SettingsViewModel.ForceScalePercent)) OnPropertyChanged(nameof(VspForceScalePercent));
        if (e.PropertyName == nameof(SettingsViewModel.ShowResultantForce)) OnPropertyChanged(nameof(VspShowResultantForce));
        if (e.PropertyName == nameof(SettingsViewModel.ShowMappedThrust)) OnPropertyChanged(nameof(VspShowMappedThrust));
        if (e.PropertyName == nameof(SettingsViewModel.UseAccentThrustReadouts)) OnPropertyChanged(nameof(VspThrustReadoutUseAccent));
        if (e.PropertyName == nameof(SettingsViewModel.SelectedDashboardTile)) OnPropertyChanged(nameof(IsSelected));
    }
}

/// <summary>
/// Dashboard presentation model. It consumes existing controller state and persisted
/// Settings -> Dashboard configuration; no MAVLink parsing or duplicate device state lives here.
/// </summary>
public sealed class DashboardViewModel : ViewModelBase
{
    private readonly SettingsViewModel _settings;
    private readonly DashboardValueRegistry _values;
    private readonly VspUnitPresentationViewModel _vsp1;
    private readonly VspUnitPresentationViewModel _vsp2;
    private readonly VesselPreviewViewModel _vesselPreview;
    private DashboardHealthSnapshot _lastSnapshot;
    private bool _hasSnapshot;
    private int _layoutVersion;

    public DashboardViewModel(SettingsViewModel settings, DashboardValueRegistry values,
                              VspUnitPresentationViewModel vsp1, VspUnitPresentationViewModel vsp2,
                              VesselPreviewViewModel vesselPreview)
    {
        _settings = settings;
        _values = values;
        _vsp1 = vsp1;
        _vsp2 = vsp2;
        _vesselPreview = vesselPreview;
        RebuildTiles();
        _settings.DashboardTiles.CollectionChanged += (_, _) => RebuildTiles();
        _settings.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SettingsViewModel.DashboardTileSpacing))
            {
                OnPropertyChanged(nameof(TileSpacing));
                InvalidateLayout();
            }
        };
    }

    public ObservableCollection<DashboardTileViewModel> Tiles { get; } = [];
    public SettingsViewModel LayoutSettings => _settings;
    public int LayoutVersion { get => _layoutVersion; private set => SetField(ref _layoutVersion, value); }
    public double TileSpacing => _settings.DashboardTileSpacing switch
    {
        "Compact" => 8d,
        "Spacious" => 20d,
        _ => 12d
    };

    public void Update(DashboardHealthSnapshot snapshot)
    {
        _lastSnapshot = snapshot;
        _hasSnapshot = true;

        foreach (var rcTile in FindAll("RcInput"))
        {
            rcTile.SetContent(
                snapshot.RcSignalActive ? snapshot.RcProtocol : string.Empty,
                snapshot.ActiveRcChannels.ToString(),
                string.Empty,
                string.Empty);
            rcTile.SetValueRows(snapshot.RcValues);
        }

        foreach (var pwmTile in FindAll("PwmOutput"))
        {
            pwmTile.SetContent(string.Empty, snapshot.ActivePwmOutputs.ToString(), string.Empty, string.Empty);
            pwmTile.SetValueRows(snapshot.PwmValues);
        }

        foreach (var vspTile in FindAll("Vsp"))
            vspTile.SetContent(string.Empty, string.Empty, string.Empty, string.Empty);

        SetAll("Navigation", snapshot.GpsStatus, snapshot.GpsPosition, snapshot.GpsMotion, string.Empty);

        var systemState = snapshot.RebootRequired ? UiLanguage.Text("Reboot required")
            : snapshot.PendingChanges > 0 ? string.Format(UiLanguage.Text("{0} pending change(s)"), snapshot.PendingChanges)
            : string.Empty;
        SetAll("System", snapshot.ConnectionStatus, snapshot.HeartbeatStatus, snapshot.SystemStatus, systemState);

        foreach (var valueTile in FindAll("Value"))
            valueTile.SetValueReading(_values.TryGet(valueTile.ValueSourceId, out var reading) ? reading : null);
    }

    public void RefreshLanguage()
    {
        foreach (var tile in Tiles) tile.RefreshLanguage();
        if (_hasSnapshot) Update(_lastSnapshot);
    }

    public void InvalidateLayout() => LayoutVersion++;

    private void RebuildTiles()
    {
        foreach (var tile in Tiles) tile.Detach();
        Tiles.Clear();
        foreach (var setting in _settings.DashboardTiles.OrderBy(tile => tile.Order))
            Tiles.Add(new DashboardTileViewModel(setting, _settings, _vsp1, _vsp2, _vesselPreview, InvalidateLayout));
        InvalidateLayout();
        if (_hasSnapshot) Update(_lastSnapshot);
    }

    private IEnumerable<DashboardTileViewModel> FindAll(string id) => Tiles.Where(tile => tile.Id == id);

    private void SetAll(string id, string status, string primary, string secondary, string live)
    {
        foreach (var tile in FindAll(id)) tile.SetContent(status, primary, secondary, live);
    }
}
