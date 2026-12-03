using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using Avalonia.Threading;
using Vektor.Desktop.Models;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

public sealed class ParameterGroupViewModel
{
    public ParameterGroupViewModel(string name, int count)
    {
        Name = name;
        Count = count;
    }

    public string Name { get; }
    public int Count { get; }
    public string Display => $"{Name} ({Count})";
}

public readonly record struct ParameterWriteResult(bool Success, string ConfirmedValue, string Message)
{
    public static ParameterWriteResult Ok(string confirmedValue, string message) => new(true, confirmedValue, message);
    public static ParameterWriteResult Fail(string message) => new(false, string.Empty, message);
}

public readonly record struct ParameterImportEntry(string Name, string Value);
public readonly record struct ParameterMetadataWarning(string Name, string Value, string Message);

public sealed record ParameterImportPreview(
    int FileEntryCount,
    IReadOnlyList<ParameterImportEntry> Changes,
    int UnchangedCount,
    IReadOnlyList<string> Skipped,
    IReadOnlyList<ParameterMetadataWarning> MetadataWarnings)
{
    public int ChangeCount => Changes.Count;
    public int SkippedCount => Skipped.Count;
    public int MetadataWarningCount => MetadataWarnings.Count;
}

public sealed record ParameterImportResult(
    int AppliedCount,
    int FailedCount,
    IReadOnlyList<string> Failures);

public sealed class ParametersViewModel : ViewModelBase
{
    private readonly Dictionary<string, DeviceParameter> _byName = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ReceivedParameter> _rawByName = new(StringComparer.Ordinal);
    private readonly ApplicationSettingsStore _settingsStore = new();
    private readonly HashSet<string> _favoriteNames;
    private int _expectedCount;
    private string _searchText = string.Empty;
    private ParameterGroupViewModel? _selectedGroup;
    private bool _isDownloading;
    private DeviceParameter? _selectedParameter;
    private string _editValue = string.Empty;
    private string _editStatus = "Double-click a Value cell (or press F2), then press Enter to commit or Esc to cancel.";
    private bool _canEdit;
    private bool _isWriting;
    private bool _favoritesOnly;
    private bool _isBulkImporting;
    private string _operationStatus = string.Empty;
    private int _snapshotRevision;
    private IDisposable? _filterRefresh;
    private readonly bool _browserOptimizations;

    public ParametersViewModel() : this(OperatingSystem.IsBrowser()) { }

    internal ParametersViewModel(bool browserOptimizations)
    {
        _browserOptimizations = browserOptimizations;
        _favoriteNames = new HashSet<string>(_settingsStore.LoadParameterFavorites(), StringComparer.OrdinalIgnoreCase);
    }

    public string EditValue { get => _editValue; set => SetField(ref _editValue, value); }
    public string EditStatus { get => _editStatus; set => SetField(ref _editStatus, value); }
    public string OperationStatus { get => _operationStatus; private set => SetField(ref _operationStatus, value); }
    public bool CanEdit
    {
        get => _canEdit;
        set
        {
            if (!SetField(ref _canEdit, value)) return;
            OnPropertyChanged(nameof(CanWrite));
            OnPropertyChanged(nameof(CanImport));
        }
    }
    public bool IsWriting
    {
        get => _isWriting;
        set
        {
            if (!SetField(ref _isWriting, value)) return;
            OnPropertyChanged(nameof(CanWrite));
            OnPropertyChanged(nameof(CanImport));
        }
    }
    public bool IsBulkImporting
    {
        get => _isBulkImporting;
        private set
        {
            if (!SetField(ref _isBulkImporting, value)) return;
            OnPropertyChanged(nameof(CanWrite));
            OnPropertyChanged(nameof(CanImport));
            OnPropertyChanged(nameof(CanExport));
        }
    }
    public bool FavoritesOnly
    {
        get => _favoritesOnly;
        set
        {
            if (SetField(ref _favoritesOnly, value)) RebuildVisibleParameters();
        }
    }
    public int FavoriteCount => Parameters.Count(parameter => parameter.IsFavorite);
    public string FavoritesFilterLabel => $"Favorites ({FavoriteCount})";
    public bool CanWrite => CanEdit && !IsWriting && !IsBulkImporting && SelectedParameter is not null;
    public bool CanImport => CanEdit && !IsWriting && !IsBulkImporting && !IsDownloading && Parameters.Count > 0;
    public bool CanExport => !IsDownloading && !IsBulkImporting && Parameters.Count > 0;
    public Func<string, string, Task<ParameterWriteResult>>? WriteRequested { get; set; }

    public IReadOnlyList<DeviceParameter> TelemetryRates => Parameters
        .Where(parameter => parameter.Name.EndsWith("_TEL_HZ", StringComparison.Ordinal))
        .OrderBy(parameter => parameter.Name, StringComparer.Ordinal).ToArray();
    public bool HasNoTelemetryRates => TelemetryRates.Count == 0;
    public void PrefillTelemetryRates(bool fastUpdate)
    {
        if (!CanImport) return;
        foreach (var parameter in TelemetryRates.Where(parameter => parameter.IsEditable))
        {
            var rate = (parameter.Name, fastUpdate) switch
            {
                ("MP_TEL_HZ", _) => 1,
                ("DP_TEL_HZ" or "VFN_TEL_HZ", false) => 2,
                ("DP_TEL_HZ" or "VFN_TEL_HZ", true) => 10,
                ("VRPM_TEL_HZ" or "THR_TEL_HZ" or "VSP_TEL_HZ", false) => 3,
                ("VRPM_TEL_HZ" or "THR_TEL_HZ" or "VSP_TEL_HZ", true) => 25,
                (_, false) => 1,
                (_, true) => 5
            };
            parameter.Value = rate.ToString(CultureInfo.InvariantCulture);
            parameter.MarkModified();
        }
    }
    public int PendingWriteCount => Parameters.Count(parameter => parameter.HasPendingChange);
    public bool HasPendingChanges => PendingWriteCount > 0;

    public bool TryGetMetadataAdvisory(string name, string value, out string warning) =>
        ParameterMetadataCatalog.TryGetAdvisoryViolation(name, value, out warning);

    public async Task CommitInlineEditAsync(DeviceParameter parameter, bool allowMetadataOverride = false)
    {
        if (!CanEdit || !parameter.IsEditable || IsWriting || IsBulkImporting)
        {
            parameter.RevertToConfirmed();
            NotifyPendingChanged();
            return;
        }

        parameter.MarkModified();
        NotifyPendingChanged();
        if (!parameter.Modified) return;

        if (ParameterMetadataCatalog.TryGetAdvisoryViolation(parameter.Name, parameter.Value, out var metadataWarning)
            && !allowMetadataOverride)
        {
            parameter.MarkFailed($"Confirmation required before overriding metadata guidance. {metadataWarning}");
            NotifyPendingChanged();
            return;
        }

        if (WriteRequested is null)
        {
            parameter.MarkFailed("Parameter writer is not available.");
            NotifyPendingChanged();
            return;
        }

        parameter.MarkWriting();
        NotifyPendingChanged();
        var result = await WriteRequested(parameter.Name, parameter.Value);
        if (result.Success) parameter.ApplyConfirmed(result.ConfirmedValue);
        else parameter.MarkFailed(result.Message);
        NotifyPendingChanged();
    }

    public void RevertInlineEdit(DeviceParameter parameter)
    {
        parameter.RevertToConfirmed();
        NotifyPendingChanged();
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetField(ref _searchText, value)) RebuildVisibleParameters();
        }
    }

    public ParameterGroupViewModel? SelectedGroup
    {
        get => _selectedGroup;
        set
        {
            if (SetField(ref _selectedGroup, value)) RebuildVisibleParameters();
        }
    }

    public bool IsDownloading
    {
        get => _isDownloading;
        private set
        {
            if (!SetField(ref _isDownloading, value)) return;
            OnPropertyChanged(nameof(CanImport));
            OnPropertyChanged(nameof(CanExport));
        }
    }


    public DeviceParameter? SelectedParameter
    {
        get => _selectedParameter;
        set
        {
            if (SetField(ref _selectedParameter, value))
            {
                EditValue = value?.Value ?? string.Empty;
                OnPropertyChanged(nameof(CanWrite));
                OnPropertyChanged(nameof(SelectedParameterContext));
            }
        }
    }

    public string SelectedParameterContext => SelectedParameter is null
        ? "Select a parameter to see its family context and wire type."
        : $"{SelectedParameter.Name}{(string.IsNullOrWhiteSpace(SelectedParameter.DisplayName) ? string.Empty : $" · {SelectedParameter.DisplayName}")} · {SelectedParameter.Type}" +
          $"{(string.IsNullOrWhiteSpace(SelectedParameter.Units) ? string.Empty : $" · {SelectedParameter.Units}")}" +
          $"{(string.IsNullOrWhiteSpace(SelectedParameter.MetadataLimits) ? string.Empty : $" · {SelectedParameter.MetadataLimits}")}" +
          $"{(string.IsNullOrWhiteSpace(SelectedParameter.MetadataLevel) ? string.Empty : $" · {SelectedParameter.MetadataLevel}")}" +
          $"{(SelectedParameter.IsReservedMetadata ? " · RESERVED / NOT ACTIVE" : string.Empty)} · {SelectedParameter.Description}";

    public ObservableCollection<DeviceParameter> Parameters { get; private set; } = [];
    public ObservableCollection<DeviceParameter> VisibleParameters { get; private set; } = [];
    public ObservableCollection<ParameterGroupViewModel> Groups { get; } = [];
    public Func<Task>? RefreshRequested { get; set; }

    public Task RefreshAsync() => RefreshRequested?.Invoke() ?? Task.CompletedTask;

    public void ToggleFavorite(DeviceParameter parameter)
    {
        parameter.IsFavorite = !parameter.IsFavorite;
        if (parameter.IsFavorite) _favoriteNames.Add(parameter.Name);
        else _favoriteNames.Remove(parameter.Name);
        _settingsStore.SaveParameterFavorites(_favoriteNames);
        OnPropertyChanged(nameof(FavoriteCount));
        OnPropertyChanged(nameof(FavoritesFilterLabel));
        if (FavoritesOnly) RebuildVisibleParameters();
    }

    public bool TryGetConfirmedValue(string name, out string value)
    {
        if (_byName.TryGetValue(name, out var parameter))
        {
            value = parameter.ConfirmedValue;
            return true;
        }
        value = string.Empty;
        return false;
    }

    public ParameterImportPreview PrepareImport(IEnumerable<ParameterImportEntry> entries)
    {
        var source = entries.ToArray();
        var unique = new Dictionary<string, ParameterImportEntry>(StringComparer.OrdinalIgnoreCase);
        var skipped = new List<string>();
        foreach (var entry in source)
        {
            var name = entry.Name.Trim();
            var valueText = entry.Value.Trim();
            if (name.Length == 0 || valueText.Length == 0)
            {
                skipped.Add("Ignored an entry with a blank parameter name or value.");
                continue;
            }
            if (unique.ContainsKey(name)) skipped.Add($"{name}: duplicate entry; the last value is used.");
            unique[name] = new ParameterImportEntry(name, valueText);
        }

        var changes = new List<ParameterImportEntry>();
        var metadataWarnings = new List<ParameterMetadataWarning>();
        var unchanged = 0;
        foreach (var entry in unique.Values.OrderBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase))
        {
            if (!_byName.TryGetValue(entry.Name, out var item) || !_rawByName.TryGetValue(entry.Name, out var current))
            {
                skipped.Add($"{entry.Name}: not present in the connected vehicle snapshot.");
                continue;
            }
            if (!item.IsEditable)
            {
                skipped.Add($"{item.Name}: read-only in the desktop client.");
                continue;
            }
            if (!double.TryParse(entry.Value, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var value) || !double.IsFinite(value))
            {
                skipped.Add($"{item.Name}: '{entry.Value}' is not a finite invariant-culture number.");
                continue;
            }
            var hasMetadataWarning = ParameterMetadataCatalog.TryGetAdvisoryViolation(item.Name, entry.Value, out var metadataWarning);
            try
            {
                MavlinkParameterCodec.Encode(value, current.Type, current.Encoding);
            }
            catch (Exception error) when (error is ArgumentOutOfRangeException or InvalidOperationException or NotSupportedException)
            {
                skipped.Add($"{item.Name}: {error.Message}");
                continue;
            }

            if (MavlinkParameterCodec.Equivalent(current.Value, value, current.Type))
            {
                unchanged++;
                continue;
            }

            var formatted = MavlinkParameterCodec.Format(value, current.Type);
            changes.Add(new ParameterImportEntry(item.Name, formatted));
            if (hasMetadataWarning) metadataWarnings.Add(new ParameterMetadataWarning(item.Name, formatted, metadataWarning));
        }

        return new ParameterImportPreview(source.Length, changes, unchanged, skipped, metadataWarnings);
    }

    public async Task<ParameterImportResult> ApplyImportAsync(IReadOnlyList<ParameterImportEntry> changes, bool allowMetadataOverride = false)
    {
        if (!CanImport || WriteRequested is null)
            return new ParameterImportResult(0, changes.Count, ["Vehicle is not ready for parameter import."]);

        IsBulkImporting = true;
        var applied = 0;
        var failures = new List<string>();
        try
        {
            for (var index = 0; index < changes.Count; index++)
            {
                if (!CanEdit)
                {
                    failures.Add("Import stopped because the vehicle is no longer ready.");
                    break;
                }

                var change = changes[index];
                if (!_byName.TryGetValue(change.Name, out var parameter))
                {
                    failures.Add($"{change.Name}: parameter disappeared from the current snapshot.");
                    continue;
                }

                OperationStatus = $"Importing {index + 1} / {changes.Count} · {parameter.Name}";
                parameter.Value = change.Value;
                parameter.MarkModified();
                NotifyPendingChanged();
                if (ParameterMetadataCatalog.TryGetAdvisoryViolation(parameter.Name, parameter.Value, out var metadataWarning)
                    && !allowMetadataOverride)
                {
                    var message = $"{parameter.Name}: metadata override confirmation is required. {metadataWarning}";
                    parameter.MarkFailed(message);
                    failures.Add(message);
                    NotifyPendingChanged();
                    continue;
                }
                if (!parameter.Modified)
                {
                    applied++;
                    continue;
                }

                parameter.MarkWriting();
                NotifyPendingChanged();
                var result = await WriteRequested(parameter.Name, parameter.Value);
                if (result.Success)
                {
                    parameter.ApplyConfirmed(result.ConfirmedValue);
                    applied++;
                }
                else
                {
                    parameter.MarkFailed(result.Message);
                    failures.Add(result.Message);
                    if (IsTerminalImportFailure(result.Message))
                    {
                        NotifyPendingChanged();
                        break;
                    }
                }
                NotifyPendingChanged();
            }
        }
        finally
        {
            IsBulkImporting = false;
            var failed = Math.Max(failures.Count, changes.Count - applied);
            OperationStatus = failed == 0
                ? $"Import complete · {applied} values applied and verified"
                : $"Import complete · {applied} applied · {failed} not applied";
        }

        var failedCount = Math.Max(failures.Count, changes.Count - applied);
        return new ParameterImportResult(applied, failedCount, failures);
    }

    private int _downloadReceived;
    private int _downloadExpected;

    public string Summary => IsDownloading
        ? _downloadExpected > 0
            ? $"Downloading {_downloadReceived} / {_downloadExpected} parameters"
            : $"Downloading parameters · {_downloadReceived} received"
        : _expectedCount > 0
            ? $"Loaded {Parameters.Count} / {_expectedCount} parameters"
            : $"Loaded {Parameters.Count} parameters";

    public bool IsComplete => _expectedCount > 0 && Parameters.Count >= _expectedCount;

    public IReadOnlyList<ReceivedParameter> Snapshot => _rawByName.Values
        .OrderBy(parameter => parameter.Index)
        .ThenBy(parameter => parameter.Name, StringComparer.Ordinal)
        .ToArray();

    public void BeginDownload()
    {
        Clear();
        IsDownloading = true;
        OnPropertyChanged(nameof(Summary));
    }

    // Called only by the throttled UI progress dispatcher; unlike a partial
    // parameter collection this does not expose unverified/incomplete values.
    public void ReportDownloadProgress(int received, int expected)
    {
        if (!IsDownloading || (received == _downloadReceived && expected == _downloadExpected)) return;
        _downloadReceived = received;
        _downloadExpected = expected;
        OnPropertyChanged(nameof(Summary));
    }

    public void FailDownload()
    {
        IsDownloading = false;
        RebuildGroups();
        RebuildVisibleParameters();
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(IsComplete));
    }

    public void CompleteDownload(IEnumerable<ReceivedParameter> parameters)
    {
        ++_snapshotRevision;
        var ordered = parameters
            .OrderBy(parameter => parameter.Index)
            .ThenBy(parameter => parameter.Name, StringComparer.Ordinal)
            .ToArray();

        PublishSnapshot(ordered, ordered.Select(ToDeviceParameter).ToArray());
    }

    /// <summary>Stage a verified snapshot cooperatively, then publish only if its session is still current.</summary>
    public async Task<bool> CompleteDownloadAsync(IEnumerable<ReceivedParameter> parameters, Func<bool> isCurrentSession)
    {
        var revision = ++_snapshotRevision;
        var ordered = parameters.OrderBy(parameter => parameter.Index)
            .ThenBy(parameter => parameter.Name, StringComparer.Ordinal).ToArray();
        var items = new DeviceParameter[ordered.Length];
        var slice = Stopwatch.StartNew();
        for (var i = 0; i < ordered.Length; i++)
        {
            if (revision != _snapshotRevision || !isCurrentSession()) return false;
            items[i] = ToDeviceParameter(ordered[i]);
            if ((i + 1) % 64 == 0 || slice.ElapsedMilliseconds >= 4)
            {
                // A real timer yield lets browser input/paint run; Task.Yield alone
                // can keep draining continuations without giving the browser a frame.
                await Task.Delay(1);
                slice.Restart();
            }
        }
        if (revision != _snapshotRevision || !isCurrentSession()) return false;
        PublishSnapshot(ordered, items);
        return true;
    }

    private void PublishSnapshot(ReceivedParameter[] ordered, DeviceParameter[] items)
    {
        _byName.Clear();
        _rawByName.Clear();
        if (!_browserOptimizations) Parameters.Clear();
        _expectedCount = ordered.Length > 0 ? ordered.Max(parameter => (int)parameter.Count) : 0;
        for (var i = 0; i < ordered.Length; i++)
        {
            var parameter = ordered[i];
            _rawByName[parameter.Name] = parameter;
            var item = items[i];
            _byName[parameter.Name] = item;
            if (!_browserOptimizations) Parameters.Add(item);
        }

        if (_browserOptimizations)
        {
            Parameters = new ObservableCollection<DeviceParameter>(items);
            OnPropertyChanged(nameof(Parameters));
        }

        IsDownloading = false;
        RebuildGroups();
        RebuildVisibleParameters();
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(IsComplete));
        OnPropertyChanged(nameof(FavoriteCount));
        OnPropertyChanged(nameof(FavoritesFilterLabel));
        OnPropertyChanged(nameof(CanImport));
        OnPropertyChanged(nameof(CanExport));
        NotifyPendingChanged();
    }

    public void Clear()
    {
        ++_snapshotRevision;
        _filterRefresh?.Dispose();
        _filterRefresh = null;
        IsWriting = false;
        _byName.Clear();
        _rawByName.Clear();
        Parameters.Clear();
        VisibleParameters.Clear();
        Groups.Clear();
        _selectedGroup = null;
        _selectedParameter = null;
        EditValue = string.Empty;
        OnPropertyChanged(nameof(CanWrite));
        _expectedCount = 0;
        _downloadReceived = 0;
        _downloadExpected = 0;
        IsDownloading = false;
        OnPropertyChanged(nameof(SelectedGroup));
        OnPropertyChanged(nameof(SelectedParameter));
        OnPropertyChanged(nameof(SelectedParameterContext));
        OperationStatus = string.Empty;
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(IsComplete));
        OnPropertyChanged(nameof(FavoriteCount));
        OnPropertyChanged(nameof(FavoritesFilterLabel));
        OnPropertyChanged(nameof(CanImport));
        OnPropertyChanged(nameof(CanExport));
        NotifyPendingChanged();
    }

    public void Receive(ReceivedParameter parameter)
    {
        if (parameter.Count > _expectedCount) _expectedCount = parameter.Count;
        _rawByName[parameter.Name] = parameter;
        var value = MavlinkParameterCodec.Format(parameter.Value, parameter.Type);

        if (_byName.TryGetValue(parameter.Name, out var existing))
        {
            existing.ApplyDeviceValue(value);
        }
        else
        {
            var item = ToDeviceParameter(parameter);
            _byName.Add(parameter.Name, item);
            Parameters.Add(item);
            OnPropertyChanged(nameof(FavoriteCount));
            OnPropertyChanged(nameof(FavoritesFilterLabel));
            OnPropertyChanged(nameof(CanImport));
            OnPropertyChanged(nameof(CanExport));
            if (!IsDownloading)
            {
                RebuildGroups();
                RebuildVisibleParameters();
            }
        }

        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(IsComplete));
    }

    private DeviceParameter ToDeviceParameter(ReceivedParameter parameter)
    {
        ParameterMetadataCatalog.TryGet(parameter.Name, out var metadata);
        var item = new DeviceParameter
        {
            Name = parameter.Name,
            Type = MavlinkParameterCodec.TypeName(parameter.Type),
            DisplayName = metadata?.DisplayName ?? string.Empty,
            DefaultValue = metadata?.Default ?? string.Empty,
            Units = metadata?.Units ?? string.Empty,
            Range = metadata?.Range ?? string.Empty,
            Values = metadata?.Values ?? string.Empty,
            UserLevel = metadata?.User ?? string.Empty,
            MetadataStatus = metadata?.Status ?? string.Empty,
            MetadataLimits = metadata?.LimitSummary ?? string.Empty,
            MetadataLevel = metadata?.User ?? string.Empty,
            HasFirmwareMetadata = metadata is not null,
            EnumValues = metadata?.ParseValues() ?? new Dictionary<double, string>(),
            Description = metadata?.DescriptionForUi ?? DescribeParameter(parameter.Name),
            IsEditable = IsParameterEditable(parameter.Name),
            IsFavorite = _favoriteNames.Contains(parameter.Name)
        };
        item.InitializeValue(MavlinkParameterCodec.Format(parameter.Value, parameter.Type));
        if (!item.IsEditable) item.MarkReadOnly();
        item.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName is nameof(DeviceParameter.Modified) or nameof(DeviceParameter.Status) or nameof(DeviceParameter.HasPendingChange))
                NotifyPendingChanged();
        };
        return item;
    }

    private static bool IsTerminalImportFailure(string message) =>
        message.StartsWith("Vehicle is busy or not ready", StringComparison.OrdinalIgnoreCase) ||
        message.StartsWith("Apply or revert local route edits", StringComparison.OrdinalIgnoreCase) ||
        message.StartsWith("Vehicle session changed", StringComparison.OrdinalIgnoreCase);

    private void NotifyPendingChanged()
    {
        OnPropertyChanged(nameof(TelemetryRates));
        OnPropertyChanged(nameof(HasNoTelemetryRates));
        OnPropertyChanged(nameof(PendingWriteCount));
        OnPropertyChanged(nameof(HasPendingChanges));
    }

    private static bool IsParameterEditable(string name) =>
        !name.StartsWith("INS_ACC_ID", StringComparison.OrdinalIgnoreCase) &&
        !name.StartsWith("INS_GYR_ID", StringComparison.OrdinalIgnoreCase) &&
        !name.StartsWith("COMPASS_DEV_ID", StringComparison.OrdinalIgnoreCase);

    private void RebuildGroups()
    {
        var selectedName = SelectedGroup?.Name;
        var counts = Parameters
            .GroupBy(parameter => GroupName(parameter.Name), StringComparer.OrdinalIgnoreCase)
            .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
            .Select(group => new ParameterGroupViewModel(group.Key, group.Count()))
            .ToArray();

        Groups.Clear();
        Groups.Add(new ParameterGroupViewModel("All Parameters", Parameters.Count));
        foreach (var group in counts) Groups.Add(group);

        SelectedGroup = Groups.FirstOrDefault(group => string.Equals(group.Name, selectedName, StringComparison.OrdinalIgnoreCase))
                        ?? Groups.FirstOrDefault();
    }

    private void RebuildVisibleParameters()
    {
        if (_browserOptimizations)
        {
            _filterRefresh?.Dispose();
            _filterRefresh = DispatcherTimer.RunOnce(() =>
            {
                _filterRefresh = null;
                RebuildVisibleParametersNow();
            }, TimeSpan.FromMilliseconds(100));
            return;
        }
        RebuildVisibleParametersNow();
    }

    private void RebuildVisibleParametersNow()
    {
        if (_browserOptimizations)
        {
            VisibleParameters = new ObservableCollection<DeviceParameter>(
                Parameters.Where(IsVisible).OrderBy(parameter => parameter.Name, StringComparer.OrdinalIgnoreCase));
            OnPropertyChanged(nameof(VisibleParameters));
            return;
        }
        VisibleParameters.Clear();
        foreach (var parameter in Parameters.Where(IsVisible).OrderBy(parameter => parameter.Name, StringComparer.OrdinalIgnoreCase))
        {
            VisibleParameters.Add(parameter);
        }
    }

    private bool IsVisible(DeviceParameter parameter)
    {
        if (FavoritesOnly && !parameter.IsFavorite) return false;

        var group = SelectedGroup?.Name;
        if (!string.IsNullOrEmpty(group) && group != "All Parameters"
            && !string.Equals(GroupName(parameter.Name), group, StringComparison.OrdinalIgnoreCase))
            return false;

        return string.IsNullOrWhiteSpace(SearchText)
               || parameter.Name.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase)
               || parameter.DisplayName.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase)
               || parameter.Type.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase)
               || parameter.Description.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private static string DescribeParameter(string name)
    {
        if (name.StartsWith("RT", StringComparison.OrdinalIgnoreCase) && name.EndsWith("_SRC", StringComparison.OrdinalIgnoreCase))
            return "Router source endpoint code for this route slot. It is paired with the matching RTn_DST value.";
        if (name.StartsWith("RT", StringComparison.OrdinalIgnoreCase) && name.EndsWith("_DST", StringComparison.OrdinalIgnoreCase))
            return "Router destination endpoint code for this route slot. The router is inactive when source or destination is zero.";
        if (name.StartsWith("VSP", StringComparison.OrdinalIgnoreCase))
            return "VSP component configuration. Prefer the dedicated Routing/VSP controls when that setting is exposed there.";
        if (name.StartsWith("INS_ACC_ID", StringComparison.OrdinalIgnoreCase))
            return "Read-only accelerometer device identifier used to decode the physical sensor and bus attachment.";
        if (name.StartsWith("INS_GYR_ID", StringComparison.OrdinalIgnoreCase))
            return "Read-only gyroscope device identifier used to decode the physical sensor and bus attachment.";
        if (name.StartsWith("COMPASS_DEV_ID", StringComparison.OrdinalIgnoreCase))
            return "Read-only compass device identifier containing sensor type and bus identity.";
        if (name.StartsWith("INS_", StringComparison.OrdinalIgnoreCase))
            return "Inertial-sensor configuration or calibration parameter.";
        if (name.StartsWith("COMPASS_", StringComparison.OrdinalIgnoreCase))
            return "Compass configuration, calibration, or hardware-identification parameter.";
        if (name.StartsWith("EK3_", StringComparison.OrdinalIgnoreCase) || name.StartsWith("EKF", StringComparison.OrdinalIgnoreCase))
            return "Estimator/EKF configuration parameter. Changes can materially affect navigation estimation.";
        if (name.StartsWith("SERVO", StringComparison.OrdinalIgnoreCase))
            return "Servo/PWM output configuration parameter.";
        if (name.StartsWith("RC", StringComparison.OrdinalIgnoreCase))
            return "RC input/channel configuration parameter.";

        return $"Live MAVLink parameter in the {GroupName(name)} family. Full firmware parameter metadata is not embedded in this desktop build.";
    }

    private static string GroupName(string parameterName)
    {
        var separator = parameterName.IndexOf('_');
        var prefix = separator > 0 ? parameterName[..separator] : parameterName;
        var end = prefix.Length;
        while (end > 0 && char.IsDigit(prefix[end - 1])) end--;
        return end > 0 ? prefix[..end] : prefix;
    }
}
