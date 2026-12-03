using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Vektor.Desktop.Models;

public sealed class RouteEndpointOption(string name) : INotifyPropertyChanged
{
    private bool _isAvailable = true;
    private bool _showLiveValue;
    private bool _hasLiveValue;
    private string _liveValueText = string.Empty;
    private string _alias = string.Empty;

    public string Name { get; } = name;
    public string Alias
    {
        get => _alias;
        set
        {
            if (!SetField(ref _alias, value)) return;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DisplayName)));
        }
    }
    public string DisplayName => string.IsNullOrWhiteSpace(Alias) ? Name : $"{Name} ({Alias})";

    public bool IsAvailable
    {
        get => _isAvailable;
        set
        {
            if (!SetField(ref _isAvailable, value)) return;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsUnavailable)));
        }
    }

    public bool IsUnavailable => !IsAvailable;

    public bool ShowLiveValue
    {
        get => _showLiveValue && _hasLiveValue && Name != "--";
        set
        {
            if (_showLiveValue == value) return;
            _showLiveValue = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowLiveValue)));
        }
    }

    public bool HasLiveValue
    {
        get => _hasLiveValue;
        set
        {
            if (!SetField(ref _hasLiveValue, value)) return;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowLiveValue)));
        }
    }

    public string LiveValueText
    {
        get => _liveValueText;
        set => SetField(ref _liveValueText, value);
    }

    public void SetLiveTelemetry(bool show, bool hasValue, ushort value)
    {
        _showLiveValue = show;
        HasLiveValue = hasValue;
        LiveValueText = hasValue ? $"{value} µs" : string.Empty;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowLiveValue)));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }
}
