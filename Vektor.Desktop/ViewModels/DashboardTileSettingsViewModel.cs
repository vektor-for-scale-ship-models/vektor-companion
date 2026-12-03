using Vektor.Desktop.Localization;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

public sealed record DashboardTileSizeChoice(string Id, string Label)
{
    public override string ToString() => Label;
}

public sealed record DashboardChannelRangeChoice(int Start, string Label)
{
    public override string ToString() => Label;
}

public sealed record DashboardValueDecimalsChoice(int Value, string Label)
{
    public override string ToString() => Label;
}

public sealed record DashboardValueSourceKindChoice(string Id, string Label)
{
    public override string ToString() => Label;
}

public sealed record DashboardVspReadoutChoice(string Id, string Label)
{
    public override string ToString() => Label;
}

/// <summary>
/// Per-widget configuration only. Absolute placement is persisted here for
/// convenience, while collision/placement rules live in DashboardLayoutModel.
/// </summary>
public sealed class DashboardTileSettingsViewModel : ViewModelBase
{
    private static readonly IReadOnlyList<DashboardTileSizeChoice> SquareSizeChoices =
    [
        new("1x1", "1 × 1"),
        new("2x2", "2 × 2")
    ];

    private static readonly IReadOnlyList<DashboardTileSizeChoice> VesselSizeChoices =
    [
        new("2x1", "2 × 1"),
        new("1x2", "1 × 2")
    ];

    private IReadOnlyList<DashboardChannelRangeChoice> _channelRangeChoices = [];
    private bool _isVisible;
    private string _size;
    private bool _showStatus;
    private bool _showDetails;
    private bool _showLiveValues;
    private int _order;
    private int _position;
    private string _vspUnit;
    private string _vspReadout;
    // Keep the same option instances for Avalonia selection matching. Creating
    // new records on every property get leaves the ComboBox selection blank.
    private IReadOnlyList<DashboardVspReadoutChoice> _vspReadoutChoices;
    private int _channelStart;
    private string _valueSourceId;
    private string _valueSourceKind;
    private string _customTitle;
    private string _valueUnitOverride;
    private int _valueDecimals;
    private bool _vesselRotate180;
    private string _valueSearch = string.Empty;
    private IReadOnlyList<DashboardValueSourceChoice> _allValueSourceChoices = [];
    private IReadOnlyList<DashboardValueSourceChoice> _valueSourceChoices = [];

    public DashboardTileSettingsViewModel(ApplicationSettingsStore.StoredDashboardTile stored)
    {
        Id = NormalizeTileId(stored.Id);
        InstanceId = string.IsNullOrWhiteSpace(stored.InstanceId)
            ? $"{Id}-{Guid.NewGuid():N}"
            : stored.InstanceId.Trim();
        _order = stored.Order;
        _position = stored.Position >= 0 ? stored.Position : stored.Order;
        _isVisible = stored.IsVisible;
        _size = NormalizeSize(Id, stored.Size);
        _showStatus = stored.ShowStatus;
        _showDetails = stored.ShowDetails;
        _showLiveValues = stored.ShowLiveValues;
        _vspUnit = NormalizeVspUnit(stored.VspUnit);
        _vspReadout = NormalizeVspReadout(stored.VspReadout);
        _vspReadoutChoices = CreateVspReadoutChoices();
        _channelStart = NormalizeChannelStart(stored.ChannelStart);
        _valueSourceId = NormalizeValueSourceId(stored.ValueSourceId);
        _valueSourceKind = NormalizeValueSourceKind(stored.ValueSourceKind, _valueSourceId);
        _customTitle = (stored.CustomTitle ?? string.Empty).Trim();
        _valueUnitOverride = (stored.ValueUnitOverride ?? string.Empty).Trim();
        _valueDecimals = Math.Clamp(stored.ValueDecimals, -1, 3);
        _vesselRotate180 = stored.VesselRotate180;
        RefreshChannelRangeChoices();
        NormalizePositionForCurrentSize();
    }

    public string Id { get; }
    public string InstanceId { get; }
    public string Title
    {
        get
        {
            if (Id == "Value")
                return string.IsNullOrWhiteSpace(CustomTitle)
                    ? SelectedValueSourceChoice?.Label ?? UiLanguage.Text("Value")
                    : CustomTitle;
            return UiLanguage.Text(Id switch
            {
                "RcInput" => "RC Input",
                "PwmOutput" => "PWM Output",
                "Vsp" => "VSP",
                "Vessel" => "DashboardVessel",
                "Navigation" => "Navigation",
                "System" => "System",
                _ => Id
            });
        }
    }

    public bool IsVsp => Id == "Vsp";
    public bool IsVessel => Id == "Vessel";
    public bool IsRcInput => Id == "RcInput";
    public bool IsPwmOutput => Id == "PwmOutput";
    public bool IsValue => Id == "Value";
    public bool IsChannelRangeTile => IsRcInput || IsPwmOutput;
    public bool IsHidden => !IsVisible;
    public int GridWidthSpan => Size switch { "2x2" or "2x1" => 2, _ => 1 };
    public int GridHeightSpan => Size switch { "2x2" or "1x2" => 2, _ => 1 };
    public int GridSpan => Math.Max(GridWidthSpan, GridHeightSpan); // compatibility for square-only call sites
    public int ChannelRowCount => Size == "2x2" ? 8 : 4;
    public string SizeLabel => SelectedSizeChoice.Label;
    public bool IsVesselVertical => IsVessel && Size == "1x2";

    public bool VesselRotate180
    {
        get => _vesselRotate180;
        set => SetField(ref _vesselRotate180, value);
    }

    private int MaxChannel => IsPwmOutput ? 32 : IsRcInput ? 18 : 1;
    private string ChannelPrefix => IsPwmOutput ? "PWM" : "RC";

    public int Order
    {
        get => _order;
        internal set => SetField(ref _order, value);
    }

    public int Position
    {
        get => _position;
        set => SetField(ref _position, Math.Max(0, value));
    }

    public bool IsVisible
    {
        get => _isVisible;
        set
        {
            if (!SetField(ref _isVisible, value)) return;
            OnPropertyChanged(nameof(IsHidden));
        }
    }

    public string Size
    {
        get => _size;
        set
        {
            var normalized = NormalizeSize(Id, value);
            if (!SetField(ref _size, normalized)) return;
            RefreshChannelRangeChoices();
            NormalizeRangeForCurrentSize();
            OnPropertyChanged(nameof(GridSpan));
            OnPropertyChanged(nameof(GridWidthSpan));
            OnPropertyChanged(nameof(GridHeightSpan));
            OnPropertyChanged(nameof(ChannelRowCount));
            OnPropertyChanged(nameof(SelectedSizeChoice));
            OnPropertyChanged(nameof(SizeLabel));
            OnPropertyChanged(nameof(IsVesselVertical));
        }
    }

    public IReadOnlyList<DashboardTileSizeChoice> SizeChoices => IsVessel ? VesselSizeChoices : SquareSizeChoices;

    public DashboardTileSizeChoice SelectedSizeChoice
    {
        get => SizeChoices.First(choice => choice.Id == Size);
        set { if (value is not null) Size = value.Id; }
    }

    public IReadOnlyList<DashboardChannelRangeChoice> ChannelRangeChoices => _channelRangeChoices;

    public DashboardChannelRangeChoice? SelectedChannelRangeChoice
    {
        get
        {
            if (_channelRangeChoices.Count == 0) return null;
            return _channelRangeChoices.FirstOrDefault(choice => choice.Start == ChannelStart)
                   ?? _channelRangeChoices.OrderBy(choice => Math.Abs(choice.Start - ChannelStart)).First();
        }
        set
        {
            if (value is not null) ChannelStart = value.Start;
        }
    }

    public int ChannelStart
    {
        get => _channelStart;
        set
        {
            var normalized = NormalizeChannelStart(value);
            if (!SetField(ref _channelStart, normalized)) return;
            OnPropertyChanged(nameof(SelectedChannelRangeChoice));
        }
    }

    // Retained for settings export compatibility with the first dashboard prototype.
    public bool ShowStatus { get => _showStatus; set => SetField(ref _showStatus, value); }
    public bool ShowDetails { get => _showDetails; set => SetField(ref _showDetails, value); }
    public bool ShowLiveValues { get => _showLiveValues; set => SetField(ref _showLiveValues, value); }

    public IReadOnlyList<DashboardValueSourceKindChoice> ValueSourceKindChoices =>
    [
        new("App", UiLanguage.ResourceText("DashboardValueApp")),
        new("Mavlink", UiLanguage.ResourceText("DashboardValueMavlink"))
    ];

    public string ValueSourceKind
    {
        get => _valueSourceKind;
        set
        {
            var normalized = value == "Mavlink" ? "Mavlink" : "App";
            if (!SetField(ref _valueSourceKind, normalized)) return;
            ValueSearch = string.Empty;
            FilterValueSources(selectFirstIfCurrentMissing: true);
            if (!_valueSourceChoices.Any(choice => choice.Id == _valueSourceId))
            {
                _valueSourceId = normalized == "Mavlink" ? "mav:none" : "app:heartbeat";
                OnPropertyChanged(nameof(ValueSourceId));
                FilterValueSources();
            }
            OnPropertyChanged(nameof(SelectedValueSourceKindChoice));
        }
    }

    public DashboardValueSourceKindChoice SelectedValueSourceKindChoice
    {
        get => ValueSourceKindChoices.First(choice => choice.Id == ValueSourceKind);
        set { if (value is not null) ValueSourceKind = value.Id; }
    }

    public IReadOnlyList<DashboardValueSourceChoice> ValueSourceChoices => _valueSourceChoices;
    public bool HasValueSourceChoices => _valueSourceChoices.Count > 0;

    public DashboardValueSourceChoice? SelectedValueSourceChoice
    {
        get
        {
            if (_valueSourceChoices.Count == 0) return null;
            return _valueSourceChoices.FirstOrDefault(choice => choice.Id == ValueSourceId) ?? _valueSourceChoices[0];
        }
        set
        {
            if (value is not null) ValueSourceId = value.Id;
        }
    }

    public string ValueSearch
    {
        get => _valueSearch;
        set
        {
            if (!SetField(ref _valueSearch, value ?? string.Empty)) return;
            FilterValueSources();
        }
    }

    public string ValueSourceId
    {
        get => _valueSourceId;
        set
        {
            var normalized = NormalizeValueSourceId(value);
            if (!SetField(ref _valueSourceId, normalized)) return;
            var inferredKind = KindForSourceId(normalized);
            if (_valueSourceKind != inferredKind)
            {
                _valueSourceKind = inferredKind;
                OnPropertyChanged(nameof(ValueSourceKind));
                OnPropertyChanged(nameof(SelectedValueSourceKindChoice));
            }
            OnPropertyChanged(nameof(SelectedValueSourceChoice));
            OnPropertyChanged(nameof(Title));
        }
    }

    public string CustomTitle
    {
        get => _customTitle;
        set
        {
            var normalized = (value ?? string.Empty).Trim();
            if (!SetField(ref _customTitle, normalized)) return;
            OnPropertyChanged(nameof(Title));
        }
    }

    public string ValueUnitOverride
    {
        get => _valueUnitOverride;
        set => SetField(ref _valueUnitOverride, (value ?? string.Empty).Trim());
    }

    public IReadOnlyList<DashboardValueDecimalsChoice> ValueDecimalsChoices { get; } =
    [
        new(-1, "Auto"),
        new(0, "0"),
        new(1, "1"),
        new(2, "2"),
        new(3, "3")
    ];

    public int ValueDecimals
    {
        get => _valueDecimals;
        set
        {
            var normalized = Math.Clamp(value, -1, 3);
            if (!SetField(ref _valueDecimals, normalized)) return;
            OnPropertyChanged(nameof(SelectedValueDecimalsChoice));
        }
    }

    public DashboardValueDecimalsChoice SelectedValueDecimalsChoice
    {
        get => ValueDecimalsChoices.First(choice => choice.Value == ValueDecimals);
        set { if (value is not null) ValueDecimals = value.Value; }
    }

    public void SetValueSourceChoices(IReadOnlyList<DashboardValueSourceChoice> choices)
    {
        var source = choices ?? [];
        if (IsValue && !source.Any(choice => choice.Id == ValueSourceId))
        {
            var fallbackLabel = ValueSourceId == "mav:none" ? "No MAVLink value received yet" : ValueSourceId;
            _allValueSourceChoices = [new DashboardValueSourceChoice(ValueSourceId, fallbackLabel, ValueSourceKind == "Mavlink" ? "MAVLink" : "Other", KindForSourceId(ValueSourceId)), .. source];
        }
        else
            _allValueSourceChoices = source;
        FilterValueSources();
        OnPropertyChanged(nameof(SelectedValueSourceChoice));
        OnPropertyChanged(nameof(Title));
    }

    private void FilterValueSources(bool selectFirstIfCurrentMissing = false)
    {
        var kindFiltered = _allValueSourceChoices.Where(choice => choice.Kind == ValueSourceKind).ToArray();
        var query = (ValueSearch ?? string.Empty).Trim();
        var filtered = string.IsNullOrWhiteSpace(query)
            ? kindFiltered
            : kindFiltered.Where(choice =>
                choice.Label.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                choice.Group.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                choice.Id.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();

        _valueSourceChoices = filtered;
        var sourceChanged = false;
        if (selectFirstIfCurrentMissing && !_valueSourceChoices.Any(choice => choice.Id == ValueSourceId) && _valueSourceChoices.Count > 0)
        {
            _valueSourceId = _valueSourceChoices[0].Id;
            sourceChanged = true;
        }
        if (sourceChanged) OnPropertyChanged(nameof(ValueSourceId));
        OnPropertyChanged(nameof(ValueSourceChoices));
        OnPropertyChanged(nameof(HasValueSourceChoices));
        OnPropertyChanged(nameof(SelectedValueSourceChoice));
        OnPropertyChanged(nameof(Title));
    }

    public IReadOnlyList<string> VspUnitChoices { get; } = ["VSP1", "VSP2"];
    public string VspUnit
    {
        get => _vspUnit;
        set => SetField(ref _vspUnit, NormalizeVspUnit(value));
    }

    // Per-tile overlay mode. The VSP animation and both force vectors stay visible
    // independently of the selected readout. Rods is the old-client default.
    private static IReadOnlyList<DashboardVspReadoutChoice> CreateVspReadoutChoices() =>
    [
        new("Rods", UiLanguage.ResourceText("DashboardVspReadoutRods")),
        new("Thrust", UiLanguage.ResourceText("DashboardVspReadoutThrust")),
        new("Authority", UiLanguage.ResourceText("DashboardVspReadoutAuthority")),
        new("Vst", UiLanguage.ResourceText("DashboardVspReadoutVst")),
        new("None", UiLanguage.ResourceText("DashboardVspReadoutNone"))
    ];

    public IReadOnlyList<DashboardVspReadoutChoice> VspReadoutChoices => _vspReadoutChoices;

    public string VspReadout
    {
        get => _vspReadout;
        set
        {
            if (!SetField(ref _vspReadout, NormalizeVspReadout(value))) return;
            OnPropertyChanged(nameof(SelectedVspReadoutChoice));
        }
    }

    public DashboardVspReadoutChoice SelectedVspReadoutChoice
    {
        get => VspReadoutChoices.First(choice => choice.Id == VspReadout);
        set { if (value is not null) VspReadout = value.Id; }
    }

    public ApplicationSettingsStore.StoredDashboardTile ToStored() => new()
    {
        Id = Id,
        InstanceId = InstanceId,
        Order = Order,
        Position = Position,
        IsVisible = IsVisible,
        Size = Size,
        ShowStatus = ShowStatus,
        ShowDetails = ShowDetails,
        ShowLiveValues = ShowLiveValues,
        VspUnit = VspUnit,
        VspReadout = VspReadout,
        ChannelStart = ChannelStart,
        ValueSourceId = ValueSourceId,
        ValueSourceKind = ValueSourceKind,
        CustomTitle = CustomTitle,
        ValueUnitOverride = ValueUnitOverride,
        ValueDecimals = ValueDecimals,
        VesselRotate180 = VesselRotate180
    };

    public void RefreshLanguage()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(SizeChoices));
        OnPropertyChanged(nameof(SelectedSizeChoice));
        OnPropertyChanged(nameof(SizeLabel));
        _vspReadoutChoices = CreateVspReadoutChoices();
        OnPropertyChanged(nameof(VspReadoutChoices));
        OnPropertyChanged(nameof(SelectedVspReadoutChoice));
        OnPropertyChanged(nameof(ValueSourceKindChoices));
        OnPropertyChanged(nameof(SelectedValueSourceKindChoice));
        RefreshChannelRangeChoices();
    }

    private void RefreshChannelRangeChoices()
    {
        _channelRangeChoices = CreateChannelRangeChoices();
        OnPropertyChanged(nameof(ChannelRangeChoices));
        OnPropertyChanged(nameof(SelectedChannelRangeChoice));
    }

    private IReadOnlyList<DashboardChannelRangeChoice> CreateChannelRangeChoices()
    {
        if (!IsChannelRangeTile) return [];
        var count = Math.Min(ChannelRowCount, MaxChannel);
        var choices = new List<DashboardChannelRangeChoice>();
        for (var start = 1; start <= MaxChannel; start += count)
        {
            var end = Math.Min(MaxChannel, start + count - 1);
            choices.Add(new DashboardChannelRangeChoice(start, $"{ChannelPrefix}{start}–{ChannelPrefix}{end}"));
        }
        return choices;
    }

    private void NormalizePositionForCurrentSize()
    {
        var normalized = DashboardLayoutModel.NormalizePosition(_position, GridWidthSpan, GridHeightSpan);
        if (_position == normalized) return;
        _position = normalized;
        OnPropertyChanged(nameof(Position));
    }

    private void NormalizeRangeForCurrentSize()
    {
        if (!IsChannelRangeTile || _channelRangeChoices.Count == 0) return;
        if (_channelRangeChoices.Any(choice => choice.Start == _channelStart)) return;
        var nearest = _channelRangeChoices.OrderBy(choice => Math.Abs(choice.Start - _channelStart)).First();
        if (_channelStart == nearest.Start) return;
        _channelStart = nearest.Start;
        OnPropertyChanged(nameof(ChannelStart));
        OnPropertyChanged(nameof(SelectedChannelRangeChoice));
    }

    private int NormalizeChannelStart(int start) => Math.Clamp(start <= 0 ? 1 : start, 1, MaxChannel);

    private static string NormalizeTileId(string? id) => id switch
    {
        "PwmOutput" => "PwmOutput",
        "Vsp" => "Vsp",
        "Vessel" => "Vessel",
        "Navigation" => "Navigation",
        "System" => "System",
        "Value" => "Value",
        _ => "RcInput"
    };

    private static string NormalizeSize(string id, string? size)
    {
        if (id == "Vessel") return size == "1x2" ? "1x2" : "2x1";
        return size is "2x2" or "3x3" or "4x4" or "Large" ? "2x2" : "1x1";
    }

    private static string NormalizeVspUnit(string? unit) => unit == "VSP2" ? "VSP2" : "VSP1";

    internal static string NormalizeVspReadout(string? mode) => mode is "Thrust" or "Authority" or "Vst" or "None"
        ? mode : "Rods";
    private static string NormalizeValueSourceId(string? id) => string.IsNullOrWhiteSpace(id) ? "app:heartbeat" : id.Trim();
    private static string NormalizeValueSourceKind(string? kind, string sourceId) =>
        kind == "Mavlink" || sourceId.StartsWith("mav:", StringComparison.Ordinal) ? "Mavlink" : "App";
    private static string KindForSourceId(string id) => id.StartsWith("mav:", StringComparison.Ordinal) ? "Mavlink" : "App";
}
