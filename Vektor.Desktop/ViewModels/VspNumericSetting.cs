using Vektor.Desktop.Localization;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

/// <summary>Firmware-backed numeric setting for the VSP vector controls.</summary>
public sealed class VspNumericSetting : ViewModelBase
{
    private readonly VspLiveParametersViewModel _parameters;
    private decimal? _value;
    private bool _isAvailable;
    private readonly Func<bool> _canEdit;
    private readonly Func<decimal?>? _readPreview;
    private readonly Func<decimal, bool>? _editPreview;
    private bool _readingVehicle;
    private string _status = "";

    public VspNumericSetting(VspLiveParametersViewModel parameters, string name, string label,
                              decimal minimum, decimal maximum, decimal step, string format, string units, Func<bool> canEdit,
                              Func<decimal?>? readPreview = null, Func<decimal, bool>? editPreview = null)
    {
        _parameters = parameters;
        _canEdit = canEdit;
        _readPreview = readPreview;
        _editPreview = editPreview;
        Name = name;
        EnglishLabel = label;
        Minimum = minimum;
        Maximum = maximum;
        Step = step;
        Format = format;
        Units = units;
    }

    public string Name { get; }
    public string EnglishLabel { get; }
    public string Label => UiLanguage.Text(EnglishLabel);
    public decimal Minimum { get; }
    public decimal Maximum { get; }
    public decimal Step { get; }
    public string Format { get; }
    public string Units { get; }
    public bool IsAvailable
    {
        get => _isAvailable;
        private set
        {
            if (SetField(ref _isAvailable, value))
            {
                OnPropertyChanged(nameof(ShowFeedback));
                OnPropertyChanged(nameof(CanEdit));
            }
        }
    }
    public bool CanEdit => IsAvailable && _canEdit();
    public void RefreshEditingPermission() => OnPropertyChanged(nameof(CanEdit));
    public string Status
    {
        get => _status;
        private set
        {
            if (SetField(ref _status, value))
            {
                OnPropertyChanged(nameof(ShowFeedback));
                OnPropertyChanged(nameof(IsErrorFeedback));
                OnPropertyChanged(nameof(FeedbackPending));
                OnPropertyChanged(nameof(FeedbackFailed));
                OnPropertyChanged(nameof(FeedbackVerified));
            }
        }
    }
    // Synced vehicle values are not warnings. Show only actionable write feedback.
    public bool ShowFeedback => IsAvailable &&
        Status is not ("" or "Vehicle value" or "Matches vehicle" or "Not reported by firmware");
    public bool IsErrorFeedback => FeedbackFailed;
    public bool FeedbackPending => EditFeedback.Pending(Status);
    public bool FeedbackFailed => EditFeedback.Failed(Status);
    public bool FeedbackVerified => Status == "Applied and verified";
    public string RangeText => $"{Minimum.ToString(System.Globalization.CultureInfo.CurrentCulture)}–{Maximum.ToString(System.Globalization.CultureInfo.CurrentCulture)} {Units}";
    public decimal? Value
    {
        get => _value;
        set
        {
            if (!SetField(ref _value, value) || _readingVehicle) return;
            if (value is not { } number) return;
            var preview = _readPreview?.Invoke() is not null;
            if (!CanEdit || !(preview ? _editPreview?.Invoke(number) == true : _parameters.TryEditGlobal(Name, (double)number)))
            {
                Status = "Invalid setting — not sent";
                return;
            }
            RefreshStatus();
        }
    }

    public void Refresh()
    {
        var preview = _readPreview?.Invoke();
        var hasVehicleValue = _parameters.TryReadGlobal(Name, out var current);
        IsAvailable = preview.HasValue || hasVehicleValue;
        _readingVehicle = true;
        try { Value = preview ?? (hasVehicleValue ? (decimal)current : null); }
        finally { _readingVehicle = false; }
        RefreshStatus();
    }

    private void RefreshStatus()
    {
        if (_readPreview?.Invoke() is not null)
        {
            Status = "";
            return;
        }
        _parameters.TryReadGlobalStatus(Name, out var status);
        Status = status;
    }

    public void RefreshLanguage()
    {
        OnPropertyChanged(nameof(Label));
        OnPropertyChanged(nameof(RangeText));
    }
}
