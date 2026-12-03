using System.Collections.ObjectModel;

namespace Vektor.Desktop.ViewModels;

public sealed class ChangeHistoryEntry
{
    public required DateTimeOffset Timestamp { get; init; }
    public required string Area { get; init; }
    public required string Item { get; init; }
    public required string PreviousValue { get; init; }
    public required string NewValue { get; init; }
    public string Result { get; init; } = "Applied";
    public string Time => Timestamp.ToLocalTime().ToString("HH:mm:ss");
}

/// <summary>
/// Session-only audit trail of settings and verified controller changes.
/// The collection is intentionally never persisted to disk.
/// </summary>
public sealed class ChangeHistoryViewModel : ViewModelBase
{
    public ObservableCollection<ChangeHistoryEntry> Entries { get; } = [];
    public int Count => Entries.Count;
    public string Summary => Count == 0 ? "No changes recorded in this session." : $"{Count} change{(Count == 1 ? "" : "s")} recorded this session.";

    public void Record(string area, string item, object? previousValue, object? newValue, string result = "Applied")
    {
        var previous = Format(previousValue);
        var next = Format(newValue);
        if (string.Equals(previous, next, StringComparison.Ordinal)) return;

        Entries.Insert(0, new ChangeHistoryEntry
        {
            Timestamp = DateTimeOffset.Now,
            Area = area,
            Item = item,
            PreviousValue = previous,
            NewValue = next,
            Result = result
        });
        OnPropertyChanged(nameof(Count));
        OnPropertyChanged(nameof(Summary));
    }

    public void Clear()
    {
        Entries.Clear();
        OnPropertyChanged(nameof(Count));
        OnPropertyChanged(nameof(Summary));
    }

    private static string Format(object? value) => value switch
    {
        null => "—",
        bool boolean => boolean ? "On" : "Off",
        double number => number.ToString("G9", System.Globalization.CultureInfo.InvariantCulture),
        float number => number.ToString("G9", System.Globalization.CultureInfo.InvariantCulture),
        decimal number => number.ToString(System.Globalization.CultureInfo.InvariantCulture),
        _ => value.ToString() ?? "—"
    };
}
