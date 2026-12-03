using Vektor.Desktop.Localization;
using Vektor.Desktop.Services;
using static Vektor.Desktop.Services.VektorTelemetryCatalog;

namespace Vektor.Desktop.ViewModels;

public sealed class VtelSection(VtelProtocol protocol, string labelKey)
{
    public VtelProtocol Protocol { get; } = protocol;
    internal string LabelKey { get; } = labelKey;
    public string Label => UiLanguage.ResourceText(LabelKey);
}

public sealed class VtelSourceChoice(VtelSource? source)
{
    internal VtelSource? Source { get; } = source;
    public short Id => Source?.Id ?? 0;
    public string Label => Source?.Label ?? UiLanguage.ResourceText("VtelUnassigned");
    public string Detail => Source is { } data
        ? $"{UiLanguage.ResourceText(data.GroupKey)} · {data.Name} · #{data.Id} · {DisplayUnit(data.Unit)}"
        : UiLanguage.ResourceText("VtelDisableSlot");
}

public sealed class VtelSourceCategory(string? groupKey)
{
    internal string? GroupKey { get; } = groupKey;
    public string Label => UiLanguage.ResourceText(GroupKey ?? "VtelAllSourceCategories");
}

public sealed class VtelSlotViewModel(VtelSlot slot) : ViewModelBase
{
    private bool _isPreview = true;
    private short _previewSourceId = slot.DefaultSourceId;

    public VtelSlot Slot { get; } = slot;
    public string Label => Slot.Label;
    public string Parameter => Slot.Parameter;
    public short? Confirmed { get; private set; }
    public short? Draft { get; private set; }
    public bool NeedsReadback { get; private set; }
    public bool HasConflict { get; private set; }
    public bool HasChanges => Draft != Confirmed || NeedsReadback;
    public string Assignment => Describe(DisplayedSourceId);
    public string CurrentValue => Text("VtelCurrentSource", Assignment);
    public string ShortAssignment => DisplayedSourceId is { } id && Source(id) is { } source ? source.Label : Assignment;
    public string PickerLabel => Text("VtelMappingPickerLabel", Label, Assignment);
    public string ControllerValue => Text("VtelControllerValue", Describe(Confirmed));
    public string FactoryValue => Text("VtelFactoryValue", Describe(Slot.DefaultSourceId));
    public string AcceptedValues => Slot switch
    {
        { Protocol: VtelProtocol.IBus } => Text("VtelAcceptIBus"),
        { Shape: VtelShape.CoordinateE7 } => Text("VtelAcceptCoordinate"),
        { Number: 53 } => Text("VtelAcceptGpsFix"),
        _ => Text("VtelAcceptNumeric", DisplayUnit(Slot.Unit))
    };
    public string State => _isPreview ? ""
        : NeedsReadback ? Text("VtelNeedsReadback")
        : Confirmed is null ? Text("VtelSlotMissing")
        : HasConflict ? Text("VtelSlotConflict")
        : HasChanges ? Text("VtelPending")
        : Draft is { } id && !IsValid(id) ? Text("VtelSlotIgnored") : "";
    public bool HasState => State.Length != 0;
    public bool FeedbackFailed => !_isPreview &&
        (NeedsReadback || HasConflict || Draft is { } id && !IsValid(id));
    public bool FeedbackPending => !_isPreview && HasChanges && !FeedbackFailed;

    internal short? DisplayedSourceId => _isPreview ? _previewSourceId : Draft;
    internal bool HasPreviewChanges => _previewSourceId != Slot.DefaultSourceId;
    internal bool HasValidAssignment => DisplayedSourceId is > 0 && IsValid(DisplayedSourceId.Value);
    internal bool IsValid(short id) => id == 0 || Source(id) is { } source && Slot.Allows(source);

    internal void Receive(short? value, bool authoritative)
    {
        if (value == Confirmed && !(authoritative && NeedsReadback)) return;
        var pending = HasChanges;
        if (authoritative) NeedsReadback = false;
        Confirmed = value;
        if (!pending) Draft = value;
        HasConflict = pending && Draft != value;
        Notify();
    }

    internal void SetDraft(short? value)
    {
        Draft = value;
        HasConflict = false;
        Notify();
    }

    internal void SetPreviewMode(bool isPreview)
    {
        _isPreview = isPreview;
        _previewSourceId = Slot.DefaultSourceId;
        Notify();
    }

    internal void SetPreviewSource(short id)
    {
        _previewSourceId = id;
        Notify();
    }

    internal void BeginAttempt()
    {
        NeedsReadback = true;
        Notify();
    }

    internal void CompleteAttempt(short value, bool conflict)
    {
        Confirmed = value;
        NeedsReadback = false;
        HasConflict = conflict && Draft != value;
        Notify();
    }

    internal void Clear()
    {
        Confirmed = Draft = null;
        NeedsReadback = HasConflict = false;
        SetPreviewMode(true);
    }

    internal void Notify()
    {
        OnPropertyChanged(nameof(Label));
        OnPropertyChanged(nameof(Assignment));
        OnPropertyChanged(nameof(CurrentValue));
        OnPropertyChanged(nameof(ShortAssignment));
        OnPropertyChanged(nameof(PickerLabel));
        OnPropertyChanged(nameof(ControllerValue));
        OnPropertyChanged(nameof(FactoryValue));
        OnPropertyChanged(nameof(AcceptedValues));
        OnPropertyChanged(nameof(State));
        OnPropertyChanged(nameof(HasState));
        OnPropertyChanged(nameof(FeedbackFailed));
        OnPropertyChanged(nameof(FeedbackPending));
    }

    private static string Describe(short? id) => id switch
    {
        null => Text("VtelSlotMissing"),
        0 => Text("VtelUnassigned"),
        short value when Source(value) is { } source => $"{source.Label} · #{source.Id}",
        short value => Text("VtelUnknownSource", value)
    };
}

public sealed partial class HardwareTelemetryViewModel : ViewModelBase
{
    public const int CategoryIndex = 15;
    public ParametersViewModel? RateParameters { get; internal set; }
    private readonly SerialPortManagerViewModel _serial;
    private readonly IReadOnlyDictionary<string, VtelSlotViewModel> _byName;
    private bool _snapshotReceived;
    private bool _connected;
    private bool _canEdit;
    private bool _canRefresh;
    private bool _busy;
    private bool _showCells;
    private IReadOnlyList<VtelSlotViewModel> _visibleRows = [];
    private VtelSection _section;
    private VtelSlotViewModel? _selectedRow;
    private string _sourceSearch = "";
    private string _portStatus = "";
    private IReadOnlyList<VtelSourceChoice> _choices = [];
    private static readonly VtelSourceCategory AllCategories = new(null);
    private VtelSourceCategory _sourceCategory = AllCategories;
    private VtelSourceChoice? _selectedChoice;
    private (string Key, object[] Args)? _operationStatus;
    private IReadOnlyList<VtelSourceChoice> _allChoices = BuildChoices();

    public HardwareTelemetryViewModel(SerialPortManagerViewModel serial)
    {
        _serial = serial;
        Rows = Slots.Select(slot => new VtelSlotViewModel(slot)).ToArray();
        _byName = Rows.ToDictionary(row => row.Parameter, StringComparer.Ordinal);
        _section = Sections[0];
        RefreshRows();
        serial.StateChanged += NotifyPort;
        NotifyPort();
    }

    public IReadOnlyList<VtelSection> Sections { get; private set; } =
    [
        new(VtelProtocol.IBus, "VtelIBus"), new(VtelProtocol.HottEAM, "VtelEam"),
        new(VtelProtocol.HottGPS, "VtelGps"), new(VtelProtocol.HottVario, "VtelVario")
    ];
    public IReadOnlyList<VtelSlotViewModel> Rows { get; }
    public IReadOnlyList<VtelSlotViewModel> VisibleRows { get => _visibleRows; private set => SetField(ref _visibleRows, value); }
    public VtelSection Section
    {
        get => _section;
        set
        {
            if (value is null || !SetField(ref _section, value)) return;
            RefreshRows();
            Notify();
        }
    }

    public bool IsEam => Section.Protocol == VtelProtocol.HottEAM;
    public bool ShowCells
    {
        get => _showCells;
        set
        {
            if (SetField(ref _showCells, value)) RefreshRows();
        }
    }

    public VtelSlotViewModel? SelectedRow
    {
        get => _selectedRow;
        set
        {
            if (!SetField(ref _selectedRow, value)) return;
            SelectedChoice = null;
            RefreshSourceCategories();
            NotifyDetail();
        }
    }

    public IReadOnlyList<VtelSourceChoice> Choices { get => _choices; private set => SetField(ref _choices, value); }
    public IReadOnlyList<VtelSourceCategory> SourceCategories { get; private set; } = [AllCategories];
    public VtelSourceCategory SourceCategory
    {
        get => _sourceCategory;
        set
        {
            if (value is not null && SetField(ref _sourceCategory, value)) RefreshChoices();
        }
    }
    public VtelSourceChoice? SelectedChoice
    {
        get => _selectedChoice;
        set
        {
            if (SetField(ref _selectedChoice, value)) NotifyDetail();
        }
    }

    public string SourceSearch
    {
        get => _sourceSearch;
        set
        {
            if (SetField(ref _sourceSearch, value ?? "")) RefreshChoices();
        }
    }

    public bool IsBusy => _busy;
    public bool HasSnapshot => _snapshotReceived;
    public bool HasCompleteCatalog => Rows.All(row => row.Confirmed.HasValue);
    public bool HasReportedSlots => Rows.Any(row => row.Confirmed.HasValue);
    public bool IsPreview => !_connected;
    public bool ShowControllerControls => _connected;
    public bool ShowControllerValue => _connected && SelectedRow?.HasChanges == true;
    public bool ShowApply => _connected && HasPendingChanges;
    public bool ShowMappings => IsPreview || HasReportedSlots;
    public bool CanEditMappings => _connected && _canEdit && HasCompleteCatalog;
    public int PendingWriteCount => Rows.Count(row => row.HasChanges);
    public bool HasPendingChanges => PendingWriteCount > 0 || IsBusy;
    public bool CanRefresh => _connected && _canRefresh && !IsBusy;
    public string ApplyLabel => PendingWriteCount > 0 ? Text("VtelApplyCount", PendingWriteCount) : Text("VtelApply");
    public string AssignLabel => Text(IsPreview ? "VtelAssignPreview" : "VtelAssign");
    public string DefaultsLabel => Text(IsPreview ? "VtelResetPreviewSection" : "VtelDefaults");
    public bool CanApply => CanEditMappings && !IsBusy && PendingWriteCount > 0 &&
        Rows.All(row => !row.HasConflict && !row.NeedsReadback);
    public bool CanRevert => !IsBusy && Rows.Any(CanRevertRow);
    public bool CanRestoreDefaults => (IsPreview || CanEditMappings) && !IsBusy &&
        Rows.Any(row => row.Slot.Protocol == Section.Protocol && !row.NeedsReadback &&
            row.DisplayedSourceId != row.Slot.DefaultSourceId);
    public bool CanChooseSource => (IsPreview || CanEditMappings) && !IsBusy;
    public bool CanAssign => CanChooseSource &&
        SelectedRow is { NeedsReadback: false } row && SelectedChoice is { } choice &&
        row.IsValid(choice.Id) && (row.DisplayedSourceId != choice.Id || row.HasConflict);
    public bool CanRevertSelection => !IsBusy && SelectedRow is { } row && CanRevertRow(row);
    public bool HasNoChoices => Choices.Count == 0;
    public bool HasSelectedChoice => SelectedChoice is not null;

    public string Status => IsPreview ? Text("VtelOfflinePreview")
        : !HasSnapshot ? Text("VtelLoading")
        : !HasReportedSlots ? Text("VtelUnsupported")
        : !HasCompleteCatalog ? Text("VtelIncomplete", Rows.Count(row => row.Confirmed.HasValue), Rows.Count)
        : Text("VtelLoaded", Rows.Count);
    public string OperationStatus => _operationStatus is { } status ? Text(status.Key, status.Args) : "";
    public bool HasOperationStatus => _operationStatus is not null;
    public bool OperationVerified => _operationStatus?.Key == "VtelVerified";
    public bool OperationFailed => _operationStatus?.Key == "VtelWriteStopped";

    private int SelectedPortProtocol => Section.Protocol == VtelProtocol.IBus
        ? SerialPortViewModel.IBusTelemetryProtocol : SerialPortViewModel.HottTelemetryProtocol;
    private SerialPortViewModel[] ConfiguredPorts => _serial.Ports.Where(port =>
        port.IsAvailable && port.ConfirmedProtocol == SelectedPortProtocol).ToArray();
    public string PortStatus => _portStatus;
    public bool HasPortStatus => PortStatus.Length > 0;
    public string PortInstructions => Text(Section.Protocol == VtelProtocol.IBus ? "VtelIBusPortInstructions" : "VtelHottPortInstructions");

    public string DiscoveryWarning
    {
        get
        {
            if (Section.Protocol != VtelProtocol.IBus || !(IsPreview || HasCompleteCatalog)) return "";
            var addresses = Rows.Where(row => row.Slot.Protocol == VtelProtocol.IBus).ToArray();
            var gap = Array.FindIndex(addresses, row => !row.HasValidAssignment);
            if (gap < 0) return "";
            var affected = addresses.Skip(gap + 1).Where(row => row.HasValidAssignment)
                .Select(row => row.Slot.Number).ToArray();
            return affected.Length > 0
                ? Text("VtelDiscoveryGap", addresses[gap].Slot.Number, string.Join(", ", affected)) : "";
        }
    }

    public bool HasDiscoveryWarning => DiscoveryWarning.Length > 0;
    public string DestinationDetail
    {
        get
        {
            if (SelectedRow is not { } row) return "";
            var slot = row.Slot;
            if (slot.Protocol == VtelProtocol.IBus)
            {
                var source = SelectedChoice is { } choice ? choice.Source
                    : row.DisplayedSourceId is { } id ? Source(id) : null;
                return source is null ? Text("VtelIBusDetail")
                    : Text("VtelIBusEncoding", $"0x{source.SensorType:X2}", source.Width);
            }
            return slot.Shape == VtelShape.CoordinateE7 ? Text("VtelCoordinateDetail") : "";
        }
    }
    public bool HasDestinationDetail => DestinationDetail.Length > 0;

    public string AssignmentWarning
    {
        get
        {
            if (SelectedRow is not { } row || SelectedChoice?.Source is not { } source ||
                row.Slot.Protocol == VtelProtocol.IBus) return "";
            if ((row.Slot.Number == 46 && source.Id == 7) || (row.Slot.Number == 47 && source.Id == 6))
                return Text("VtelCoordinateWarning");
            return row.Slot.Unit == source.Unit ? "" :
                Text("VtelUnitWarning", DisplayUnit(source.Unit), DisplayUnit(row.Slot.Unit));
        }
    }

    public bool HasAssignmentWarning => AssignmentWarning.Length > 0;
    public string SourceRequirement => SelectedChoice?.Id switch
    {
        1 or 2 or 3 or 6 or 7 => Text("VtelSourceFix2D"),
        8 => Text("VtelSourceFix3D"),
        90 or 91 => Text("VtelSourceRequiresRpm"),
        >= 100 and <= 103 => Text("VtelSourceRequiresAdc"),
        >= 154 and <= 165 or >= 174 and <= 185 => Text("VtelSourceRequiresLane"),
        >= 200 and <= 231 => Text("VtelSourceRequiresPwm"),
        _ => ""
    };
    public bool HasSourceRequirement => SourceRequirement.Length != 0;
    public event Action? StateChanged;
    internal Func<Task>? ApplyRequested { get; set; }
    internal Func<Task>? RefreshRequested { get; set; }

    internal Task ApplyAsync() => CanApply && ApplyRequested is { } apply ? apply() : Task.CompletedTask;
    internal Task RefreshAsync() => CanRefresh && RefreshRequested is { } refresh ? refresh() : Task.CompletedTask;

    internal void OpenSourcePicker(VtelSlotViewModel row)
    {
        _selectedRow = row;
        _sourceSearch = "";
        OnPropertyChanged(nameof(SelectedRow));
        OnPropertyChanged(nameof(SourceSearch));
        SelectedChoice = null;
        RefreshSourceCategories();
        NotifyDetail();
    }

    internal void SetPermissions(bool connected, bool canEdit, bool canRefresh)
    {
        if ((_connected, _canEdit, _canRefresh) == (connected, canEdit, canRefresh)) return;
        var modeChanged = _connected != connected;
        _connected = connected;
        _canEdit = canEdit;
        _canRefresh = canRefresh;
        if (modeChanged)
        {
            foreach (var row in Rows) row.SetPreviewMode(IsPreview);
            RefreshChoices();
        }
        Notify();
    }

    internal static bool TryDecode(ReceivedParameter parameter, out short id)
    {
        id = 0;
        if (parameter.Type != MavlinkParamType.Int16 || parameter.Value is < short.MinValue or > short.MaxValue ||
            !double.IsFinite(parameter.Value) || parameter.Value != Math.Truncate(parameter.Value)) return false;
        id = (short)parameter.Value;
        return true;
    }

    internal void AcceptSnapshot(IEnumerable<ReceivedParameter> snapshot)
    {
        var values = snapshot.Where(parameter => _byName.ContainsKey(parameter.Name))
            .ToDictionary(parameter => parameter.Name, StringComparer.Ordinal);
        foreach (var row in Rows)
            row.Receive(values.TryGetValue(row.Parameter, out var value) && TryDecode(value, out var id) ? id : null, authoritative: true);
        _snapshotReceived = true;
        ClearFeedback();
        RefreshChoices();
        Notify();
    }

    internal void Receive(ReceivedParameter parameter)
    {
        if (!_byName.TryGetValue(parameter.Name, out var row) || !TryDecode(parameter, out var id) ||
            row.Confirmed == id) return;
        row.Receive(id, authoritative: false);
        if (row == SelectedRow) RefreshChoices();
        Notify();
    }

    internal void AssignSelection()
    {
        if (!CanAssign) return;
        if (IsPreview) SelectedRow!.SetPreviewSource(SelectedChoice!.Id);
        else SelectedRow!.SetDraft(SelectedChoice!.Id);
        ClearFeedback();
        Notify();
    }

    internal void RevertSelection()
    {
        if (!CanRevertSelection) return;
        RevertRow(SelectedRow!);
        RefreshChoices();
        ClearFeedback();
        Notify();
    }

    internal void RevertAll()
    {
        if (!CanRevert) return;
        foreach (var row in Rows.Where(CanRevertRow)) RevertRow(row);
        RefreshChoices();
        ClearFeedback();
        Notify();
    }

    internal void RestoreDefaults()
    {
        if (!CanRestoreDefaults) return;
        foreach (var row in Rows.Where(row => row.Slot.Protocol == Section.Protocol && !row.NeedsReadback))
        {
            if (IsPreview) row.SetPreviewSource(row.Slot.DefaultSourceId);
            else row.SetDraft(row.Slot.DefaultSourceId);
        }
        RefreshChoices();
        ClearFeedback();
        Notify();
    }

    internal void BeginWrite()
    {
        _busy = true;
        SetFeedback("VtelWriting");
    }

    internal void EndWrite(string key, params object[] args)
    {
        _busy = false;
        RefreshChoices();
        SetFeedback(key, args);
    }

    internal void SetFeedback(string key, params object[] args)
    {
        _operationStatus = (key, args);
        Notify();
    }

    internal void Clear()
    {
        _connected = _canEdit = _canRefresh = _busy = _snapshotReceived = false;
        ClearFeedback();
        foreach (var row in Rows) row.Clear();
        RefreshChoices();
        Notify();
    }

    internal void RefreshLanguage()
    {
        var protocol = Section.Protocol;
        var sections = Sections.Select(section => new VtelSection(section.Protocol, section.LabelKey)).ToArray();
        Sections = sections;
        OnPropertyChanged(nameof(Sections));
        Section = sections.Single(section => section.Protocol == protocol);
        foreach (var row in Rows) row.Notify();
        _allChoices = BuildChoices();
        RefreshSourceCategories(preserveSelection: true);
        Notify();
    }

    private void ClearFeedback() => _operationStatus = null;

    private bool CanRevertRow(VtelSlotViewModel row) => IsPreview
        ? row.HasPreviewChanges
        : !row.NeedsReadback && (row.Draft != row.Confirmed || row.HasConflict);

    private void RevertRow(VtelSlotViewModel row)
    {
        if (IsPreview) row.SetPreviewSource(row.Slot.DefaultSourceId);
        else row.SetDraft(row.Confirmed);
    }

    private static IReadOnlyList<VtelSourceChoice> BuildChoices() =>
        [new(null), .. Sources.Select(source => new VtelSourceChoice(source))];

    private void RefreshRows()
    {
        var selection = SelectedRow;
        VisibleRows = Rows.Where(row => row.Slot.Protocol == Section.Protocol && (ShowCells || !row.Slot.IsCell)).ToArray();
        SelectedRow = selection is not null && VisibleRows.Contains(selection) ? selection : VisibleRows.FirstOrDefault();
    }

    private void RefreshChoices()
    {
        var query = SourceSearch.Trim();
        var group = SourceCategory.GroupKey;
        var previous = SelectedChoice;
        Choices = !ShowMappings || SelectedRow is not { } row ? [] : _allChoices.Where(choice =>
            (choice.Source is null || row.Slot.Allows(choice.Source)) &&
            (group is null || choice.Source?.GroupKey == group) &&
            (query.Length == 0 || choice.Label.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
             choice.Detail.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
             choice.Id.ToString(System.Globalization.CultureInfo.InvariantCulture) == query)).ToArray();
        SelectedChoice = previous is not null && Choices.Contains(previous) ? previous : null;
        OnPropertyChanged(nameof(HasNoChoices));
    }

    private void RefreshSourceCategories(bool preserveSelection = false)
    {
        var oldGroup = preserveSelection ? SourceCategory.GroupKey : null;
        SourceCategories = SelectedRow is { } row
            ? [AllCategories, .. Sources.Where(row.Slot.Allows).Select(source => source.GroupKey).Distinct()
                .Select(group => new VtelSourceCategory(group))]
            : [AllCategories];
        _sourceCategory = SourceCategories.FirstOrDefault(category => category.GroupKey == oldGroup) ?? AllCategories;
        OnPropertyChanged(nameof(SourceCategories));
        OnPropertyChanged(nameof(SourceCategory));
        RefreshChoices();
    }

    private void NotifyPort()
    {
        var ports = HasSnapshot && _connected ? ConfiguredPorts : [];
        var status = !HasSnapshot || !_connected ? ""
            : ports.Length switch
            {
                0 => Text(_serial.Ports.Any(port => port.NeedsReboot && port.ProtocolBeforeWrite == SelectedPortProtocol)
                    ? "VtelPortRemovedReboot" : "VtelPortMissing"),
                1 => Text(ports[0].NeedsReboot ? "VtelPortReboot" : "VtelPortConfigured", ports[0].Label),
                _ => Text("VtelPortDuplicate", string.Join(", ", ports.Select(port => port.Label)))
            };
        if (SetField(ref _portStatus, status, nameof(PortStatus))) OnPropertyChanged(nameof(HasPortStatus));
    }

    private void NotifyDetail()
    {
        OnPropertyChanged(nameof(CanAssign));
        OnPropertyChanged(nameof(CanChooseSource));
        OnPropertyChanged(nameof(ShowControllerValue));
        OnPropertyChanged(nameof(CanRevertSelection));
        OnPropertyChanged(nameof(DestinationDetail));
        OnPropertyChanged(nameof(HasDestinationDetail));
        OnPropertyChanged(nameof(AssignmentWarning));
        OnPropertyChanged(nameof(HasAssignmentWarning));
        OnPropertyChanged(nameof(HasSelectedChoice));
        OnPropertyChanged(nameof(SourceRequirement));
        OnPropertyChanged(nameof(HasSourceRequirement));
    }

    private void Notify()
    {
        foreach (var name in new[] { nameof(IsBusy), nameof(IsEam), nameof(HasSnapshot),
                     nameof(HasCompleteCatalog), nameof(HasReportedSlots), nameof(Status), nameof(IsPreview),
                     nameof(ShowMappings), nameof(ShowControllerControls), nameof(ShowApply), nameof(PortInstructions),
                     nameof(AssignLabel), nameof(DefaultsLabel),
                     nameof(CanRefresh), nameof(ApplyLabel), nameof(CanApply), nameof(CanRevert), nameof(CanRestoreDefaults),
                     nameof(DiscoveryWarning), nameof(HasDiscoveryWarning),
                     nameof(OperationStatus), nameof(HasOperationStatus), nameof(OperationVerified), nameof(OperationFailed) })
            OnPropertyChanged(name);
        NotifyPort();
        NotifyDetail();
        StateChanged?.Invoke();
    }
}
