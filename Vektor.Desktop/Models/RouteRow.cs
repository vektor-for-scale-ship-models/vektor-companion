using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Vektor.Desktop.Models;

public sealed class RouteRow : INotifyPropertyChanged
{
    private string _source = "--";
    private string _destination = "--";
    private RouteEndpointOption? _selectedSource;
    private RouteEndpointOption? _selectedDestination;
    private string _status = "Empty";
    private string _statusDetail = "Unused route slot";
    private string _statusGlyph = string.Empty;
    private bool _modified;
    private bool _isDraft;
    private bool _canEdit;

    private bool _sourceHasLiveValue;
    private int _sourceLivePulseValue = 1000;
    private double _sourceLiveMinimum = 1000;
    private double _sourceLiveMaximum = 2000;
    private string _sourceLiveValueText = "—";
    private string _sourceLiveTooltip = "No live source telemetry";
    private bool _destinationHasLiveValue;
    private int _destinationLivePulseValue = 1000;
    private double _destinationLiveMinimum = 1000;
    private double _destinationLiveMaximum = 2000;
    private string _destinationLiveValueText = "—";
    private string _destinationLiveTooltip = "No live destination telemetry";
    private bool _showLiveBar;
    private bool _showLiveValue;

    private IReadOnlyList<RouteEndpointOption> _allSourceOptions = [];
    private IReadOnlyList<RouteEndpointOption> _allDestinationOptions = [];

    public int Slot { get; init; }
    // Function-input proposals are local-only table rows; never firmware RT slots.
    public int FunctionNumber { get; init; }
    public bool IsFunctionDraft => FunctionNumber is >= 1 and <= 10;
    public bool CanEditSource => IsFunctionDraft || _canEdit;
    public bool CanEditDestination => !IsFunctionDraft && _canEdit;
    public void SetEditable(bool editable)
    {
        if (_canEdit == editable) return;
        _canEdit = editable;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CanEditSource)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CanEditDestination)));
    }
    public string SlotDisplay => IsFunctionDraft ? $"F{FunctionNumber}" : Slot.ToString();

    // Kept for graph synchronization and backwards compatibility. The table now uses
    // an overlay endpoint picker rather than exposing the raw option lists as ComboBoxes.
    public IReadOnlyList<RouteEndpointOption> SourceOptions => _allSourceOptions;
    public IReadOnlyList<RouteEndpointOption> DestinationOptions => _allDestinationOptions;
    public IReadOnlyList<RouteEndpointOption> AllSourceOptions => _allSourceOptions;
    public IReadOnlyList<RouteEndpointOption> AllDestinationOptions => _allDestinationOptions;

    public RouteEndpointOption? SelectedSource
    {
        get => _selectedSource;
        set
        {
            if (value is null || !value.IsAvailable || ReferenceEquals(_selectedSource, value)) return;
            Source = value.Name;
        }
    }

    public RouteEndpointOption? SelectedDestination
    {
        get => _selectedDestination;
        set
        {
            if (value is null || !value.IsAvailable || ReferenceEquals(_selectedDestination, value)) return;
            Destination = value.Name;
        }
    }

    public void SetEndpointOptions(IEnumerable<string> sources, IEnumerable<string> destinations)
    {
        _allSourceOptions = [new RouteEndpointOption("--"), .. sources.Select(name => new RouteEndpointOption(name))];
        _allDestinationOptions = [new RouteEndpointOption("--"), .. destinations.Select(name => new RouteEndpointOption(name))];
        _selectedSource = FindOption(_allSourceOptions, Source);
        _selectedDestination = FindOption(_allDestinationOptions, Destination);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SourceOptions)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DestinationOptions)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedSource)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedDestination)));
    }

    public void RefreshAvailableOptions()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedSource)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedDestination)));
    }

    public void SetEndpointAliases(IReadOnlyDictionary<string, string> aliases)
    {
        foreach (var option in _allSourceOptions.Concat(_allDestinationOptions))
            option.Alias = aliases.TryGetValue(option.Name, out var alias) ? alias : string.Empty;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedSource)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedDestination)));
    }

    public string Source
    {
        get => _source;
        set
        {
            if (_source == value) return;
            _source = value;
            _selectedSource = FindOption(_allSourceOptions, value);
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Source)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedSource)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasRouteContent)));
        }
    }

    public string Destination
    {
        get => _destination;
        set
        {
            if (_destination == value) return;
            _destination = value;
            _selectedDestination = FindOption(_allDestinationOptions, value);
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Destination)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedDestination)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasRouteContent)));
        }
    }

    public string Status
    {
        get => _status;
        set
        {
            if (!SetField(ref _status, value)) return;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasProblem)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsIncompleteStatus)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsNormalStatus)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(FeedbackPending)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(FeedbackFailed)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(FeedbackVerified)));
        }
    }

    public bool HasProblem => Status is "Invalid" or "Conflict" or "Cycle";
    public bool IsIncompleteStatus => Status is "Draft" or "Incomplete";
    public bool IsNormalStatus => !HasProblem && !IsIncompleteStatus;
    public bool FeedbackFailed => HasProblem;
    public bool FeedbackPending => !HasProblem && (IsIncompleteStatus || Status == "Modified" || Status == "Local draft");
    public bool FeedbackVerified => !HasProblem && Status is "Synced" or "Valid" or "Active";


    public string StatusDetail
    {
        get => _statusDetail;
        set => SetField(ref _statusDetail, value);
    }

    public string StatusGlyph
    {
        get => _statusGlyph;
        set => SetField(ref _statusGlyph, value);
    }

    public bool Modified
    {
        get => _modified;
        set
        {
            if (!SetField(ref _modified, value)) return;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasRouteContent)));
        }
    }

    public bool IsDraft
    {
        get => _isDraft;
        set
        {
            if (!SetField(ref _isDraft, value)) return;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasRouteContent)));
        }
    }

    public bool HasRouteContent => IsDraft || Modified || Source != "--" || Destination != "--";

    public bool SourceHasLiveValue
    {
        get => _sourceHasLiveValue;
        set
        {
            if (!SetField(ref _sourceHasLiveValue, value)) return;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SourceLiveBarVisible)));
        }
    }

    public int SourceLivePulseValue
    {
        get => _sourceLivePulseValue;
        set => SetField(ref _sourceLivePulseValue, Math.Clamp(value, 1000, 2000));
    }

    public double SourceLiveMinimum { get => _sourceLiveMinimum; set => SetField(ref _sourceLiveMinimum, value); }
    public double SourceLiveMaximum { get => _sourceLiveMaximum; set => SetField(ref _sourceLiveMaximum, value); }

    public string SourceLiveValueText
    {
        get => _sourceLiveValueText;
        set => SetField(ref _sourceLiveValueText, value);
    }

    public string SourceLiveTooltip
    {
        get => _sourceLiveTooltip;
        set => SetField(ref _sourceLiveTooltip, value);
    }

    public bool DestinationHasLiveValue
    {
        get => _destinationHasLiveValue;
        set
        {
            if (!SetField(ref _destinationHasLiveValue, value)) return;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DestinationLiveBarVisible)));
        }
    }

    public int DestinationLivePulseValue
    {
        get => _destinationLivePulseValue;
        set => SetField(ref _destinationLivePulseValue, Math.Clamp(value, 1000, 2000));
    }

    public double DestinationLiveMinimum { get => _destinationLiveMinimum; set => SetField(ref _destinationLiveMinimum, value); }
    public double DestinationLiveMaximum { get => _destinationLiveMaximum; set => SetField(ref _destinationLiveMaximum, value); }

    public string DestinationLiveValueText
    {
        get => _destinationLiveValueText;
        set => SetField(ref _destinationLiveValueText, value);
    }

    public string DestinationLiveTooltip
    {
        get => _destinationLiveTooltip;
        set => SetField(ref _destinationLiveTooltip, value);
    }

    public bool ShowLiveBar
    {
        get => _showLiveBar;
        set
        {
            if (!SetField(ref _showLiveBar, value)) return;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SourceLiveBarVisible)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DestinationLiveBarVisible)));
        }
    }

    public bool SourceLiveBarVisible => ShowLiveBar && SourceHasLiveValue;
    public bool DestinationLiveBarVisible => ShowLiveBar && DestinationHasLiveValue;

    public bool ShowLiveValue
    {
        get => _showLiveValue;
        set => SetField(ref _showLiveValue, value);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private static RouteEndpointOption? FindOption(IEnumerable<RouteEndpointOption> options, string name) =>
        options.FirstOrDefault(option => string.Equals(option.Name, name, StringComparison.OrdinalIgnoreCase));

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }
}
