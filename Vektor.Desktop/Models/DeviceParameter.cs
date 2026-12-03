using Vektor.Desktop.Services;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace Vektor.Desktop.Models;

public sealed class DeviceParameter : INotifyPropertyChanged
{
    private string _value = string.Empty;
    private string _confirmedValue = string.Empty;
    private bool _modified;
    private string _status = "Synced";
    private string _statusDetail = "Value matches the controller.";
    private bool _isFavorite;

    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// Editable presentation value. Device-originated updates should use
    /// ApplyDeviceValue so an in-progress/failed local edit is not overwritten.
    /// </summary>
    public string Value
    {
        get => _value;
        set
        {
            if (_value == value) return;
            _value = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ValueMeaning));
        }
    }

    public string ConfirmedValue
    {
        get => _confirmedValue;
        private set
        {
            if (_confirmedValue == value) return;
            _confirmedValue = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsTelemetryActive));
            OnPropertyChanged(nameof(TelemetryState));
            OnPropertyChanged(nameof(TelemetryAction));
        }
    }

    public string Type { get; init; } = string.Empty;
    // Use verified controller state, so a draft or failed write never looks active.
    public bool IsTelemetryActive => double.TryParse(ConfirmedValue, NumberStyles.Float,
        CultureInfo.InvariantCulture, out var rate) && double.IsFinite(rate) && rate > 0;
    public string TelemetryState => Vektor.Desktop.Localization.UiLanguage.ResourceText(
        IsTelemetryActive ? "VtelRateActive" : "VtelRateStopped");
    public string TelemetryAction => Vektor.Desktop.Localization.UiLanguage.ResourceText(
        IsTelemetryActive ? "VtelRateStop" : "VtelRateStart");
    public string DisplayName { get; init; } = string.Empty;
    public string DefaultValue { get; init; } = string.Empty;
    public string Units { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string Range { get; init; } = string.Empty;
    public string Values { get; init; } = string.Empty;
    public string UserLevel { get; init; } = string.Empty;
    public string MetadataStatus { get; init; } = string.Empty;
    public string MetadataLimits { get; init; } = string.Empty;
    public string MetadataLevel { get; init; } = string.Empty;
    public bool HasFirmwareMetadata { get; init; }
    public IReadOnlyDictionary<double, string> EnumValues { get; init; } = new Dictionary<double, string>();
    public bool IsReservedMetadata => string.Equals(MetadataStatus, "reserved", StringComparison.OrdinalIgnoreCase);
    public string MetadataState => !HasFirmwareMetadata ? "—" : IsReservedMetadata ? "Reserved" : "Active";
    public string ValueMeaning
    {
        get
        {
            if (EnumValues.Count == 0 || !double.TryParse(Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var numeric)) return string.Empty;
            foreach (var option in EnumValues)
                if (Math.Abs(option.Key - numeric) < 1e-9) return option.Value;
            return string.Empty;
        }
    }
    public bool IsEditable { get; init; } = true;

    public bool IsFavorite
    {
        get => _isFavorite;
        set
        {
            if (_isFavorite == value) return;
            _isFavorite = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(FavoriteGlyph));
        }
    }

    public string FavoriteGlyph => IsFavorite ? "★" : string.Empty;

    public bool Modified
    {
        get => _modified;
        private set
        {
            if (_modified == value) return;
            _modified = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasPendingChange));
            OnPropertyChanged(nameof(FeedbackPending));
            OnPropertyChanged(nameof(FeedbackVerified));
        }
    }

    public string Status
    {
        get => _status;
        private set
        {
            if (_status == value) return;
            _status = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasPendingChange));
            OnPropertyChanged(nameof(FeedbackPending));
            OnPropertyChanged(nameof(FeedbackFailed));
            OnPropertyChanged(nameof(FeedbackVerified));
        }
    }

    public string StatusDetail
    {
        get => _statusDetail;
        private set
        {
            if (_statusDetail == value) return;
            _statusDetail = value;
            OnPropertyChanged();
        }
    }

    public bool HasPendingChange => Modified || Status == "Writing…";
    public bool FeedbackPending => !FeedbackFailed && (HasPendingChange || EditFeedback.Pending(Status));
    public bool FeedbackFailed => EditFeedback.Failed(Status);
    public bool FeedbackVerified => !Modified && EditFeedback.Verified(Status);


    public void InitializeValue(string value)
    {
        _value = value;
        _confirmedValue = value;
        _modified = false;
        _status = "Synced";
        _statusDetail = "Value matches the controller.";
    }

    public void ApplyDeviceValue(string value)
    {
        ConfirmedValue = value;
        if (!Modified && Status != "Writing…") Value = value;
        if (!Modified && Status != "Writing…")
        {
            Status = IsEditable ? "Synced" : "Read only";
            StatusDetail = IsEditable
                ? "Value matches the controller."
                : "This hardware-identification parameter is display-only in the desktop client.";
        }
    }


    public void MarkReadOnly()
    {
        Modified = false;
        Status = "Read only";
        StatusDetail = "This hardware-identification parameter is display-only in the desktop client.";
    }

    public void MarkModified()
    {
        Modified = !string.Equals(Value.Trim(), ConfirmedValue, StringComparison.Ordinal);
        if (!Modified)
        {
            Status = "Synced";
            StatusDetail = "Value matches the controller.";
            return;
        }

        Status = "Modified";
        StatusDetail = $"Controller: {ConfirmedValue} · Pending: {Value}";
    }

    public void MarkWriting()
    {
        Modified = true;
        Status = "Writing…";
        StatusDetail = $"Writing {Value} and waiting for verified readback.";
    }

    public void MarkFailed(string message)
    {
        Modified = true;
        Status = "Failed";
        StatusDetail = message;
    }

    public void ApplyConfirmed(string value)
    {
        ConfirmedValue = value;
        Value = value;
        Modified = false;
        Status = "Synced";
        StatusDetail = "Value matches the controller.";
    }

    public void RevertToConfirmed()
    {
        Value = ConfirmedValue;
        Modified = false;
        Status = "Synced";
        StatusDetail = "Value matches the controller.";
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
