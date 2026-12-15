using System.Collections.ObjectModel;
using Avalonia.Media;
using Avalonia.Threading;

namespace Vektor.Desktop.ViewModels;

public enum AppNotificationSeverity
{
    Info,
    Success,
    Warning,
    Error
}

public enum AppNotificationMode
{
    Off,
    ImportantOnly,
    All
}

public sealed class AppNotificationViewModel : ViewModelBase
{
    private string _message = string.Empty;
    private double _progressValue;
    private double _progressMaximum = 1;
    private bool _isProgressVisible;
    private bool _isProgressIndeterminate;

    public string Message { get => _message; set => SetField(ref _message, value); }
    public required AppNotificationSeverity Severity { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public string? Key { get; init; }
    public Uri? ReleaseUri { get; init; }
    public bool HasReleaseUri => ReleaseUri is not null;
    public bool IsImportant { get; init; }
    public bool IsPersistent => ExpiresAt is null;
    public string SeverityLabel => Severity.ToString();

    public double ProgressValue { get => _progressValue; set => SetField(ref _progressValue, value); }
    public double ProgressMaximum { get => _progressMaximum; set => SetField(ref _progressMaximum, Math.Max(1, value)); }
    public bool IsProgressVisible { get => _isProgressVisible; set => SetField(ref _isProgressVisible, value); }
    public bool IsProgressIndeterminate { get => _isProgressIndeterminate; set => SetField(ref _isProgressIndeterminate, value); }

    public IBrush IndicatorBrush => Severity switch
    {
        AppNotificationSeverity.Success => Brushes.SeaGreen,
        AppNotificationSeverity.Warning => Brushes.DarkOrange,
        AppNotificationSeverity.Error => Brushes.IndianRed,
        _ => Brushes.SteelBlue
    };
}

public sealed class NotificationCenterViewModel
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly Dictionary<string, AppNotificationViewModel> _progressItems = new(StringComparer.Ordinal);
    private string? _lastMessage;
    private DateTimeOffset _lastPublishedAt;
    private AppNotificationMode _mode = AppNotificationMode.All;
    private bool _persistImportant;
    private int _autoDismissSeconds = 5;

    public NotificationCenterViewModel()
    {
        _timer.Tick += (_, _) => ExpireOldItems();
        _timer.Start();
    }

    public ObservableCollection<AppNotificationViewModel> Items { get; } = [];

    public AppNotificationMode Mode
    {
        get => _mode;
        set
        {
            if (_mode == value) return;
            _mode = value;
            if (value == AppNotificationMode.Off)
            {
                Items.Clear();
                _progressItems.Clear();
            }
            else if (value == AppNotificationMode.ImportantOnly)
            {
                foreach (var item in Items.Where(item => !item.IsImportant && item.Severity is AppNotificationSeverity.Info or AppNotificationSeverity.Success).ToArray())
                {
                    Items.Remove(item);
                    if (item.Key is { } key) _progressItems.Remove(key);
                }
            }
        }
    }

    public bool PersistImportant
    {
        get => _persistImportant;
        set => _persistImportant = value;
    }

    public int AutoDismissSeconds
    {
        get => _autoDismissSeconds;
        set => _autoDismissSeconds = value is 3 or 8 or 10 ? value : 5;
    }

    public bool Enabled
    {
        get => Mode != AppNotificationMode.Off;
        set => Mode = value ? AppNotificationMode.All : AppNotificationMode.Off;
    }

    public void Publish(string message, AppNotificationSeverity severity = AppNotificationSeverity.Info, bool persistent = false, bool important = false,
        Uri? releaseUri = null)
    {
        if (!ShouldShow(severity, important) || string.IsNullOrWhiteSpace(message)) return;
        var now = DateTimeOffset.UtcNow;
        if (string.Equals(_lastMessage, message, StringComparison.Ordinal) &&
            now - _lastPublishedAt < TimeSpan.FromSeconds(2)) return;

        _lastMessage = message;
        _lastPublishedAt = now;
        var lifetime = TimeSpan.FromSeconds(AutoDismissSeconds);

        Items.Insert(0, new AppNotificationViewModel
        {
            Message = message,
            ReleaseUri = releaseUri,
            Severity = severity,
            CreatedAt = now,
            ExpiresAt = persistent || (PersistImportant && (important || severity is AppNotificationSeverity.Warning or AppNotificationSeverity.Error)) ? null : now + lifetime,
            IsImportant = important || severity is AppNotificationSeverity.Warning or AppNotificationSeverity.Error
        });

        Trim();
    }

    /// <summary>
    /// Creates or updates one persistent progress toast in-place. Routine progress is
    /// intentionally hidden by the "Important only" notification level.
    /// </summary>
    public void UpdateProgress(string key, string message, int value, int maximum, bool important = false)
    {
        if (string.IsNullOrWhiteSpace(key)) return;
        if (!ShouldShow(AppNotificationSeverity.Info, important))
        {
            RemoveProgress(key);
            return;
        }

        if (!_progressItems.TryGetValue(key, out var item))
        {
            item = new AppNotificationViewModel
            {
                Key = key,
                Message = message,
                Severity = AppNotificationSeverity.Info,
                CreatedAt = DateTimeOffset.UtcNow,
                ExpiresAt = null,
                IsImportant = important,
                IsProgressVisible = true
            };
            _progressItems[key] = item;
            Items.Insert(0, item);
            Trim();
        }

        item.Message = message;
        item.IsProgressVisible = true;
        item.IsProgressIndeterminate = maximum <= 0;
        item.ProgressMaximum = maximum > 0 ? maximum : 1;
        item.ProgressValue = maximum > 0 ? Math.Clamp(value, 0, maximum) : 0;
    }

    public void BeginProgress(string key, string message, bool important = false) =>
        UpdateProgress(key, message, 0, 0, important);

    public void RemoveProgress(string key)
    {
        if (!_progressItems.Remove(key, out var item)) return;
        Items.Remove(item);
    }

    public void Dismiss(AppNotificationViewModel notification)
    {
        Items.Remove(notification);
        if (notification.Key is { } key) _progressItems.Remove(key);
    }

    public void Clear()
    {
        Items.Clear();
        _progressItems.Clear();
        _timer.Stop();
    }

    private bool ShouldShow(AppNotificationSeverity severity, bool important) =>
        Mode != AppNotificationMode.Off &&
        (Mode == AppNotificationMode.All || important || severity is AppNotificationSeverity.Warning or AppNotificationSeverity.Error);

    private void Trim()
    {
        while (Items.Count > 4)
        {
            var removable = Items.LastOrDefault(item => !item.IsPersistent) ?? Items[^1];
            if (removable.Key is { } key) _progressItems.Remove(key);
            Items.Remove(removable);
        }
    }

    private void ExpireOldItems()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var item in Items.Where(item => item.ExpiresAt is { } expiry && expiry <= now).ToArray())
        {
            Items.Remove(item);
            if (item.Key is { } key) _progressItems.Remove(key);
        }
    }
}
