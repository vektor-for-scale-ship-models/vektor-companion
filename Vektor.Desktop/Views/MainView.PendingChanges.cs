using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Vektor.Desktop.Localization;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Views;

public sealed partial class MainView
{
    private sealed record PendingReviewRow(string Key, string Area, string Item, string Previous, string Next, Action Open);
    private DispatcherTimer? _pendingReviewTimer;
    private IReadOnlyList<PendingReviewRow> _pendingReviewRows = [];

    private void OpenPendingChanges()
    {
        if (DataContext is not MainWindowViewModel) return;
        RefreshPendingReview();
        this.FindControl<Border>("PendingChangesOverlay")!.IsVisible = true;
        this.FindControl<Button>("PendingReviewClose")!.Focus();
        if (_pendingReviewTimer is null)
        {
            _pendingReviewTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            _pendingReviewTimer.Tick += (_, _) => RefreshPendingReview();
        }
        _pendingReviewTimer.Start();
    }

    private void RefreshPendingReview()
    {
        if (DataContext is not MainWindowViewModel model) { ClosePendingChanges(); return; }
        var rows = new List<PendingReviewRow>();
        void Add(string key, string area, string item, string previous, string next, Action open) =>
            rows.Add(new(key, UiLanguage.ResourceText(area), item, previous, next, open));
        void Tab(string name) => Tabs.SelectedItem = this.FindControl<TabItem>(name);
        void Hardware(int category) { Tab("HardwareTab"); model.Hardware.SelectedCategoryIndex = category; }
        static string Value(object? value) => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "—";

        foreach (var change in model.Routing.GetModifiedPreviews())
        {
            var route = model.Routing.Routes.First(row => row.Slot == change.Slot);
            // The function synchronization is already represented by its function row.
            if (model.Functions.Slots.Any(slot => slot.RouteSyncInFlight && route.Destination == slot.Endpoint)) continue;
            Add($"route:{change.Slot}", "Ui172", $"RT{change.Slot}", change.Previous, change.Next,
                () => { Tab("RoutingTab"); RoutingPage.OpenPendingRoute(change.Slot); });
        }
        foreach (var slot in model.Functions.Slots.Where(slot => slot.HasPendingWrite))
            Add($"function:{slot.Number}", "FunctionsTitle", slot.GraphLabel, "—", $"{slot.SyncState}: {slot.SyncDetail}",
                () => Tab("FunctionsTab"));
        if (model.Functions.TelemetryFeedbackPending)
            Add("function:telemetry", "FunctionsTitle", UiLanguage.ResourceText("HardwareTelemetry"), "—",
                $"{model.Functions.TelemetryRateHz} Hz · {model.Functions.TelemetrySyncStatus}", () => Tab("FunctionsTab"));
        foreach (var output in model.PwmParameters.Outputs.Where(output => output.HasPendingWrites))
            Add($"pwm:{output.Number}", "PendingReviewPwm", output.DisplayLabel, output.ConfirmedSettings,
                $"MIN {output.Minimum} · MAX {output.Maximum} · INV {(output.Inverted ? 1 : 0)} · {output.Status}", () => Hardware(6));
        foreach (var parameter in model.VspParameters.PendingParameters)
        {
            var azipod = parameter.Name.StartsWith("AZI", StringComparison.OrdinalIgnoreCase) &&
                parameter.Name.Length > 4 && parameter.Name[3] is '1' or '2' && parameter.Name[4] == '_';
            Add($"vsp:{parameter.Name}", azipod ? "AzipodTitle" : "Ui216", parameter.Name,
                Value(parameter.LastConfirmed), Value(parameter.Value),
                () =>
                {
                    OpenPropulsion(parameter.Name.StartsWith("THR_", StringComparison.OrdinalIgnoreCase));
                    if (azipod) this.FindControl<AzipodView>("AzipodPage")?.OpenPod(parameter.Name[3] - '0');
                });
        }
        foreach (var parameter in model.Parameters.Parameters.Where(parameter => parameter.HasPendingChange))
            Add($"parameter:{parameter.Name}", "Ui140", parameter.Name, parameter.ConfirmedValue, parameter.Value,
                () =>
                {
                    Tab("ParametersTab");
                    model.Parameters.FavoritesOnly = false;
                    model.Parameters.SelectedGroup = model.Parameters.Groups.FirstOrDefault();
                    model.Parameters.SearchText = parameter.Name;
                    model.Parameters.SelectedParameter = parameter;
                });
        foreach (var port in model.Hardware.SerialManager.Ports.Where(port => port.HasChanges || port.IsWriting))
            Add($"serial:{port.Number}", "PendingReviewSerial", port.Label,
                $"{port.ConfirmedProtocol} · {port.ConfirmedBaud}", $"{port.DraftProtocol} · {port.DraftBaud}",
                () => { Hardware(SerialPortManagerViewModel.CategoryIndex); model.Hardware.SerialManager.SelectedPort = port; });
        foreach (var mapping in model.Hardware.Telemetry.Rows.Where(row => row.HasChanges))
            Add($"telemetry:{mapping.Parameter}", "HardwareTelemetry", mapping.Parameter,
                Value(mapping.Confirmed), Value(mapping.Draft),
                () =>
                {
                    Hardware(HardwareTelemetryViewModel.CategoryIndex);
                    model.Hardware.Telemetry.Section = model.Hardware.Telemetry.Sections.First(section => section.Protocol == mapping.Slot.Protocol);
                    model.Hardware.Telemetry.SelectedRow = mapping;
                });

        this.FindControl<TextBlock>("PendingReviewTitle")!.Text = rows.Count == 0
            ? UiLanguage.ResourceText("DashboardNoPending")
            : string.Format(UiLanguage.ResourceText("PendingReviewCount"), rows.Count);
        if (_pendingReviewRows.Select(row => (row.Key, row.Area, row.Item, row.Previous, row.Next))
            .SequenceEqual(rows.Select(row => (row.Key, row.Area, row.Item, row.Previous, row.Next)))) return;
        var grid = this.FindControl<DataGrid>("PendingReviewGrid")!;
        var selectedKey = (grid.SelectedItem as PendingReviewRow)?.Key;
        _pendingReviewRows = rows;
        grid.ItemsSource = rows;
        grid.SelectedItem = rows.FirstOrDefault(row => row.Key == selectedKey) ?? rows.FirstOrDefault();
    }

    private void PendingReview_SelectionChanged(object? sender, SelectionChangedEventArgs e) =>
        this.FindControl<Button>("PendingReviewOpen")!.IsEnabled = this.FindControl<DataGrid>("PendingReviewGrid")?.SelectedItem is PendingReviewRow;

    private void OpenPendingEditor_Click(object? sender, RoutedEventArgs e) => OpenSelectedPendingEditor();
    private void PendingReview_DoubleTapped(object? sender, TappedEventArgs e) => OpenSelectedPendingEditor();
    private void OpenSelectedPendingEditor()
    {
        // A queued write may have completed since the last timer tick.
        var key = (this.FindControl<DataGrid>("PendingReviewGrid")!.SelectedItem as PendingReviewRow)?.Key;
        RefreshPendingReview();
        if (_pendingReviewRows.FirstOrDefault(row => row.Key == key) is not { } selected) return;
        ClosePendingChanges();
        selected.Open();
    }

    private void ClosePendingChanges_Click(object? sender, RoutedEventArgs e) => ClosePendingChanges();
    private void ClosePendingChanges()
    {
        _pendingReviewTimer?.Stop();
        this.FindControl<Border>("PendingChangesOverlay")!.IsVisible = false;
        this.FindControl<Button>("PendingChangesButton")!.Focus();
    }
}
