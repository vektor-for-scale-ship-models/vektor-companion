using Avalonia.Threading;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

/// <summary>One logical PWM endpoint. A physical connector is marked only when firmware explicitly reports the port count.</summary>
public sealed class PwmOutputViewModel : ViewModelBase
{
    private decimal? _minimum;
    private decimal? _maximum;
    private bool _inverted;
    private decimal _confirmedMinimum = 1000;
    private decimal _confirmedMaximum = 2000;
    private bool _confirmedInverted;
    private bool _hasMinimum, _hasMaximum, _hasInvert;
    private string _status = "Waiting for parameters";
    private string _value = "—", _state = "No data";
    private double _pulse;
    private bool _editingEnabled;
    private DateTimeOffset _dueAt;
    private int _revision;
    private bool _writing;
    private bool _conflict;
    private string _alias = string.Empty;
    private string _aliasDraft = string.Empty;
    private bool _isAliasEditing;
    private int? _physicalCount;
    private string _signalDisplayMode = SignalValueFormatter.Microseconds;

    public PwmOutputViewModel(int number, Action<PwmOutputViewModel> onEdit)
    {
        Number = number;
        Label = $"PWM{number}";
        _onEdit = onEdit;
    }

    private readonly Action<PwmOutputViewModel> _onEdit;
    public int Number { get; }
    public string Label { get; }
    public string EndpointKey => $"PWM{Number}";
    public string MinimumParameterName => $"PWM{Number}_MIN";
    public string MaximumParameterName => $"PWM{Number}_MAX";
    public string InvertParameterName => $"PWM{Number}_INV";
    public bool IsPhysical => PhysicalPwmPorts.IsPhysical(Number, _physicalCount);
    public bool IsVirtual => _physicalCount.HasValue && !IsPhysical;
    public string PhysicalHint => !_physicalCount.HasValue
        ? ""
        : IsPhysical ? Vektor.Desktop.Localization.UiLanguage.Text("Physical output")
                     : Vektor.Desktop.Localization.UiLanguage.Text("Logical endpoint");
    public void RefreshPhysicalHint() => OnPropertyChanged(nameof(PhysicalHint));

    public void SetPhysicalPortCount(int? count)
    {
        if (_physicalCount == count) return;
        _physicalCount = count;
        OnPropertyChanged(nameof(IsPhysical));
        OnPropertyChanged(nameof(IsVirtual));
        OnPropertyChanged(nameof(PhysicalHint));
    }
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
    public double PulseBarMinimum => (double)_confirmedMinimum;
    public double PulseBarMaximum => (double)Math.Max(_confirmedMaximum, _confirmedMinimum + 1);
    public double PulseBarValue => Math.Clamp(_pulse, PulseBarMinimum, PulseBarMaximum);
    public bool CanEdit => _editingEnabled && _hasMinimum && _hasMaximum && _hasInvert;
    public string Status
    {
        get => _status;
        private set
        {
            if (!SetField(ref _status, value)) return;
            OnPropertyChanged(nameof(FeedbackPending));
            OnPropertyChanged(nameof(FeedbackFailed));
            OnPropertyChanged(nameof(FeedbackVerified));
        }
    }
    public bool FeedbackPending => EditFeedback.Pending(Status);
    public bool FeedbackFailed => EditFeedback.Failed(Status);
    public bool FeedbackVerified => EditFeedback.Verified(Status);
    public bool IsInvalid => Minimum is null || Maximum is null ||
        Minimum < 500 || Minimum > 2500 || Maximum < 500 || Maximum > 2500 ||
        Minimum != decimal.Truncate(Minimum.Value) || Maximum != decimal.Truncate(Maximum.Value) || Minimum >= Maximum;
    public bool HasChanges => _hasMinimum && _hasMaximum && _hasInvert &&
        (Minimum != _confirmedMinimum || Maximum != _confirmedMaximum || Inverted != _confirmedInverted);
    public bool HasPendingWrites => _writing || HasChanges;
    internal string ConfirmedSettings => $"MIN {_confirmedMinimum} · MAX {_confirmedMaximum} · INV {(_confirmedInverted ? 1 : 0)}";
    internal bool Writing => _writing;
    internal bool HasConflict => _conflict;
    internal int Revision => _revision;
    internal DateTimeOffset DueAt => _dueAt;

    public decimal? Minimum
    {
        get => _minimum;
        set { if (SetField(ref _minimum, value)) Edited(); }
    }
    public decimal? Maximum
    {
        get => _maximum;
        set { if (SetField(ref _maximum, value)) Edited(); }
    }
    public bool Inverted
    {
        get => _inverted;
        set { if (SetField(ref _inverted, value)) Edited(); }
    }

    private void Edited()
    {
        ++_revision;
        _conflict = false; // a new user edit explicitly supersedes the refresh conflict
        _dueAt = DateTimeOffset.UtcNow.AddMilliseconds(350);
        UpdateStatus();
        _onEdit(this);
    }

    private void UpdateStatus()
    {
        OnPropertyChanged(nameof(IsInvalid));
        OnPropertyChanged(nameof(HasChanges));
        OnPropertyChanged(nameof(HasPendingWrites));
        if (!CanEdit) Status = "Waiting for parameters";
        else if (IsInvalid) Status = "Invalid: MIN must be < MAX (500–2500 µs)";
        else if (_writing) Status = "Writing…";
        else if (_conflict && HasChanges) Status = "Refresh conflict · edit again to write";
        else Status = HasChanges ? "Modified" : "Synced";
    }

    public void SetEditable(bool editable)
    {
        _editingEnabled = editable;
        OnPropertyChanged(nameof(CanEdit));
        UpdateStatus();
    }

    internal void Receive(ReceivedParameter parameter)
    {
        var prefix = $"PWM{Number}_";
        if (!parameter.Name.StartsWith(prefix, StringComparison.Ordinal)) return;
        var suffix = parameter.Name[prefix.Length..];
        if (!double.IsFinite(parameter.Value)) return;
        if (suffix is "MIN" or "MAX" && (parameter.Value < 500 || parameter.Value > 2500 || parameter.Value != Math.Round(parameter.Value))) return;
        if (suffix == "INV" && parameter.Value is not (0 or 1)) return;
        var wasDirty = HasChanges || _writing;
        var changedOnDevice = false;
        switch (suffix)
        {
            case "MIN":
                var minDraftDirty = _hasMinimum && _minimum != _confirmedMinimum;
                changedOnDevice = _hasMinimum && _confirmedMinimum != (decimal)parameter.Value;
                _confirmedMinimum = (decimal)parameter.Value;
                _hasMinimum = true;
                if (!minDraftDirty) SetDraftMinimum(_confirmedMinimum);
                break;
            case "MAX":
                var maxDraftDirty = _hasMaximum && _maximum != _confirmedMaximum;
                changedOnDevice = _hasMaximum && _confirmedMaximum != (decimal)parameter.Value;
                _confirmedMaximum = (decimal)parameter.Value;
                _hasMaximum = true;
                if (!maxDraftDirty) SetDraftMaximum(_confirmedMaximum);
                break;
            case "INV":
                var invertDraftDirty = _hasInvert && _inverted != _confirmedInverted;
                changedOnDevice = _hasInvert && _confirmedInverted != (parameter.Value == 1);
                _confirmedInverted = parameter.Value == 1;
                _hasInvert = true;
                if (!invertDraftDirty) SetDraftInvert(_confirmedInverted);
                break;
            default: return;
        }
        if (wasDirty && changedOnDevice && HasChanges && !_writing) _conflict = true;
        if (!HasChanges) _conflict = false;
        OnPropertyChanged(nameof(PulseBarMinimum));
        OnPropertyChanged(nameof(PulseBarMaximum));
        OnPropertyChanged(nameof(PulseBarValue));
        OnPropertyChanged(nameof(CanEdit));
        UpdateStatus();
    }

    private void SetDraftMinimum(decimal value) { if (SetField(ref _minimum, value, nameof(Minimum))) OnPropertyChanged(nameof(IsInvalid)); }
    private void SetDraftMaximum(decimal value) { if (SetField(ref _maximum, value, nameof(Maximum))) OnPropertyChanged(nameof(IsInvalid)); }
    private void SetDraftInvert(bool value) => SetField(ref _inverted, value, nameof(Inverted));

    internal (string Name, double Value)? NextChange()
    {
        if (!CanEdit || IsInvalid || _writing || _conflict || !HasChanges) return null;
        // Send a new bound only when it remains valid against the CURRENT device bound.
        // This allows changing both bounds without ever briefly creating an invalid device range.
        if (Minimum != _confirmedMinimum && Minimum < _confirmedMaximum)
            return ($"PWM{Number}_MIN", (double)Minimum!.Value);
        if (Maximum != _confirmedMaximum && Maximum > _confirmedMinimum)
            return ($"PWM{Number}_MAX", (double)Maximum!.Value);
        if (Inverted != _confirmedInverted)
            return ($"PWM{Number}_INV", Inverted ? 1 : 0);
        // The pair is valid but neither first write is safe (moving non-overlapping ranges).
        Status = "Cannot change to a disjoint range directly; use an overlapping intermediate range";
        return null;
    }

    internal void BeginWrite() { _writing = true; UpdateStatus(); }
    internal void EndWrite(string? error)
    {
        _writing = false;
        if (error is not null) Status = $"Failed: {error}";
        else UpdateStatus();
        OnPropertyChanged(nameof(HasPendingWrites));
    }

    public void SetPulse(ushort value)
    {
        _pulse = value == 0 ? PulseBarMinimum : value;
        UpdateDisplayedValue(value != 0);
        State = value == 0 ? "Unused" : "Active";
        OnPropertyChanged(nameof(PulseBarValue));
    }

    public void SetSignalDisplayMode(string mode)
    {
        _signalDisplayMode = SignalValueFormatter.NormalizeMode(mode);
        UpdateDisplayedValue(State == "Active");
    }

    private void UpdateDisplayedValue(bool active) =>
        Value = active ? SignalValueFormatter.Format(_pulse, _signalDisplayMode) : "—";

    public void Clear()
    {
        SetPhysicalPortCount(null);
        _revision++;
        _hasMinimum = _hasMaximum = _hasInvert = false;
        _editingEnabled = _writing = _conflict = false;
        _confirmedMinimum = 1000; _confirmedMaximum = 2000; _confirmedInverted = false;
        SetDraftMinimum(1000); SetDraftMaximum(2000); SetDraftInvert(false);
        Value = "—"; State = "No data"; _pulse = 1000;
        OnPropertyChanged(nameof(PulseBarMinimum)); OnPropertyChanged(nameof(PulseBarMaximum));
        OnPropertyChanged(nameof(PulseBarValue)); OnPropertyChanged(nameof(CanEdit)); UpdateStatus();
    }
}

/// <summary>Serialized, latest-draft automatic PWM writes using the shared typed parameter service.</summary>
public sealed class PwmOutputParametersViewModel
{
    private readonly Func<bool> _canWrite;
    private readonly Func<string, double, Task<ReceivedParameter>> _write;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(50) };
    private bool _sending;
    private int _epoch;
    public PwmOutputParametersViewModel(Func<bool> canWrite, Func<string, double, Task<ReceivedParameter>> write)
    {
        _canWrite = canWrite; _write = write;
        Outputs = Enumerable.Range(1, 32).Select(i => new PwmOutputViewModel(i, _ => _timer.Start())).ToArray();
        _timer.Tick += OnTick;
    }
    public PwmOutputViewModel[] Outputs { get; }
    public bool IsWriting => _sending;
    public bool HasPendingWrites => _sending || Outputs.Any(p => p.HasPendingWrites);
    public int PendingWriteCount => Outputs.Count(p => p.HasPendingWrites);
    public void Clear()
    {
        ++_epoch; _timer.Stop(); _sending = false;
        foreach (var row in Outputs) row.Clear();
    }
    public void SetEditable(bool enabled)
    {
        foreach (var row in Outputs) row.SetEditable(enabled);
        if (enabled && HasPendingWrites) _timer.Start();
    }
    public void AcceptSnapshot(IEnumerable<ReceivedParameter> snapshot)
    {
        foreach (var p in snapshot) Receive(p);
    }
    public void Receive(ReceivedParameter p)
    {
        if (!p.Name.StartsWith("PWM", StringComparison.Ordinal)) return;
        var underscore = p.Name.IndexOf('_', 3);
        if (underscore < 4 || !int.TryParse(p.Name.AsSpan(3, underscore - 3), out var channel) || channel is < 1 or > 32) return;
        Outputs[channel - 1].Receive(p);
    }
    private async void OnTick(object? sender, EventArgs e)
    {
        if (_sending || !_canWrite()) return;
        var row = Outputs.FirstOrDefault(p => p.HasChanges && !p.IsInvalid && !p.Writing && !p.HasConflict && p.DueAt <= DateTimeOffset.UtcNow);
        if (row is null) { if (!Outputs.Any(p => p.HasChanges && !p.IsInvalid && !p.HasConflict)) _timer.Stop(); return; }
        var next = row.NextChange();
        if (next is null) { _timer.Stop(); return; }
        var epoch = _epoch;
        _sending = true;
        row.BeginWrite();
        try
        {
            var confirmed = await _write(next.Value.Name, next.Value.Value);
            if (epoch != _epoch) return;
            row.Receive(confirmed);
            row.EndWrite(null);
        }
        catch (OperationCanceledException) when (epoch != _epoch) { }
        catch (Exception error)
        {
            if (epoch == _epoch) { row.EndWrite(error.Message); _timer.Stop(); }
        }
        finally
        {
            if (epoch == _epoch) _sending = false;
        }
    }
}
