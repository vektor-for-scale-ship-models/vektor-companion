using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Threading;

namespace Vektor.Desktop.Services;

public static class UiLayoutPersistence
{
    private sealed class SortTracker
    {
        public string? ColumnKey { get; set; }
        public string? Direction { get; set; }
        public bool Suppress { get; set; }
        public bool RestoreScheduled { get; set; }
        public bool Restored { get; set; }
    }

    private static readonly Dictionary<DataGrid, SortTracker> SortTrackers = new();

    public static void RestoreColumns(DataGrid grid, string key, ApplicationSettingsStore store)
    {
        grid.CanUserResizeColumns = true;
        grid.CanUserReorderColumns = true;

        var layout = store.LoadGridLayout(key);
        foreach (var column in grid.Columns)
        {
            var columnKey = ColumnKey(column);
            if (!layout.Columns.TryGetValue(columnKey, out var saved)) continue;
            if (double.IsFinite(saved.Width) && saved.Width >= 35)
                column.Width = new DataGridLength(saved.Width);
            column.IsVisible = saved.IsVisible;
        }

        // Apply the stored order after widths/visibility. Assigning DisplayIndex causes
        // the grid to shuffle the remaining columns, so restore them in target order.
        foreach (var saved in layout.Columns
                     .Where(pair => pair.Value.DisplayIndex >= 0)
                     .OrderBy(pair => pair.Value.DisplayIndex))
        {
            var column = grid.Columns.FirstOrDefault(item =>
                string.Equals(ColumnKey(item), saved.Key, StringComparison.Ordinal));
            if (column is null) continue;
            var index = Math.Clamp(saved.Value.DisplayIndex, 0, Math.Max(0, grid.Columns.Count - 1));
            if (column.DisplayIndex != index) column.DisplayIndex = index;
        }

        if (!SortTrackers.TryGetValue(grid, out var tracker))
        {
            tracker = new SortTracker();
            SortTrackers[grid] = tracker;
            grid.Sorting += (_, e) => TrackSort(grid, e.Column);
            grid.DataContextChanged += (_, _) => ScheduleSortRestore(grid);
            grid.AttachedToVisualTree += (_, _) => ScheduleSortRestore(grid);
        }

        tracker.ColumnKey = layout.SortColumn;
        tracker.Direction = layout.SortDirection;
        ScheduleSortRestore(grid);
    }

    public static void SaveColumns(DataGrid grid, string key, ApplicationSettingsStore store)
    {
        var layout = new ApplicationSettingsStore.StoredGridLayout();
        foreach (var column in grid.Columns)
        {
            var width = column.ActualWidth;
            if (!double.IsFinite(width) || width < 35)
            {
                // Hidden columns can report no ActualWidth. Keep their last measured/display
                // width so visibility can be persisted without forgetting the user's sizing.
                width = column.Width.DisplayValue;
                if (!double.IsFinite(width) || width < 35)
                    width = column.Width.IsAbsolute ? column.Width.Value : double.NaN;
            }
            if (!double.IsFinite(width) || width < 35) continue;
            layout.Columns[ColumnKey(column)] = new ApplicationSettingsStore.StoredGridColumn
            {
                Width = width,
                DisplayIndex = column.DisplayIndex,
                IsVisible = column.IsVisible
            };
        }

        if (layout.Columns.Count == 0) return; // Grid was never measured/realized this session.

        if (SortTrackers.TryGetValue(grid, out var tracker))
        {
            layout.SortColumn = tracker.ColumnKey;
            layout.SortDirection = tracker.Direction;
        }
        store.SaveGridLayout(key, layout);
    }

    private static void TrackSort(DataGrid grid, DataGridColumn column)
    {
        if (!SortTrackers.TryGetValue(grid, out var tracker) || tracker.Suppress) return;
        var key = ColumnKey(column);
        if (string.Equals(tracker.ColumnKey, key, StringComparison.Ordinal))
            tracker.Direction = tracker.Direction == "Ascending" ? "Descending" : "Ascending";
        else
        {
            tracker.ColumnKey = key;
            tracker.Direction = "Ascending";
        }
    }

    private static void ScheduleSortRestore(DataGrid grid)
    {
        if (!SortTrackers.TryGetValue(grid, out var tracker) || tracker.Restored || tracker.RestoreScheduled ||
            string.IsNullOrWhiteSpace(tracker.ColumnKey) ||
            tracker.Direction is not ("Ascending" or "Descending")) return;

        tracker.RestoreScheduled = true;
        Dispatcher.UIThread.Post(() =>
        {
            tracker.RestoreScheduled = false;
            if (tracker.Restored || grid.ItemsSource is null) return;
            var column = grid.Columns.FirstOrDefault(item =>
                string.Equals(ColumnKey(item), tracker.ColumnKey, StringComparison.Ordinal));
            if (column is null || !column.CanUserSort) return;

            try
            {
                tracker.Suppress = true;
                column.Sort(tracker.Direction == "Descending"
                    ? ListSortDirection.Descending
                    : ListSortDirection.Ascending);
                tracker.Restored = true;
            }
            finally
            {
                tracker.Suppress = false;
            }
        }, DispatcherPriority.Loaded);
    }

    private static string ColumnKey(DataGridColumn column) =>
        column.Tag?.ToString()
        ?? column.Header?.ToString()
        ?? $"Column{column.DisplayIndex}";
}
