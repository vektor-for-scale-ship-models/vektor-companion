using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;
using System.Text.Json;
using Vektor.Desktop.ViewModels;
using Vektor.Desktop.Services;

using Vektor.Desktop.Localization;
namespace Vektor.Desktop.Views;

public sealed partial class MavlinkInspectorView : UserControl
{
    private readonly ApplicationSettingsStore _settingsStore = new();

    public MavlinkInspectorView()
    {
        AvaloniaXamlLoader.Load(this);
#if VEKTOR_DESKTOP_HOST
        if (this.FindControl<Button>("PlotFieldButton") is { } plotButton) plotButton.IsVisible = true;
#endif
        UiLayoutPersistence.RestoreColumns(this.FindControl<DataGrid>("MessagesGrid")!, "Hardware.Mavlink.Messages", _settingsStore);
        UiLayoutPersistence.RestoreColumns(this.FindControl<DataGrid>("FieldsGrid")!, "Hardware.Mavlink.Fields", _settingsStore);
        UiLayoutPersistence.RestoreColumns(this.FindControl<DataGrid>("HistoryGrid")!, "Hardware.Mavlink.History", _settingsStore);
    }

    public void SaveUiLayout()
    {
        UiLayoutPersistence.SaveColumns(this.FindControl<DataGrid>("MessagesGrid")!, "Hardware.Mavlink.Messages", _settingsStore);
        UiLayoutPersistence.SaveColumns(this.FindControl<DataGrid>("FieldsGrid")!, "Hardware.Mavlink.Fields", _settingsStore);
        UiLayoutPersistence.SaveColumns(this.FindControl<DataGrid>("HistoryGrid")!, "Hardware.Mavlink.History", _settingsStore);
    }
    private MavlinkInspectorViewModel? Model => DataContext as MavlinkInspectorViewModel;
    private void Pause_Click(object? sender, RoutedEventArgs e) { if (Model is { } model) model.IsPaused = !model.IsPaused; }
    private void Clear_Click(object? sender, RoutedEventArgs e) => Model?.Clear();
    private void IsolateStream_Click(object? sender, RoutedEventArgs e) => Model?.Isolate(false);
    private void IsolateType_Click(object? sender, RoutedEventArgs e) => Model?.Isolate(true);
    private void SameCategory_Click(object? sender, RoutedEventArgs e) => Model?.Similar(false);
    private void SameSource_Click(object? sender, RoutedEventArgs e) => Model?.Similar(true);
    private void SameParameter_Click(object? sender, RoutedEventArgs e)
    {
        if (Model is not { } model) return;
        if (string.IsNullOrEmpty(model.SelectedMessage?.Parameter))
            model.ActionStatus = "Select a PARAM_VALUE stream to find the same parameter across sources.";
        else model.SameParameter();
    }
    private void ResetFilters_Click(object? sender, RoutedEventArgs e) => Model?.ResetFilters();
    private void Latest_Click(object? sender, RoutedEventArgs e) => Model?.ShowLatest();
    private void PlotField_Click(object? sender, RoutedEventArgs e)
    {
#if VEKTOR_DESKTOP_HOST
        if (Model is not { } model || model.SelectedMessage is not { } stream || model.SelectedField is not { IsNumeric: true } field)
        {
            if (Model is { } unavailable) unavailable.ActionStatus = Vektor.Desktop.Localization.UiLanguage.Text("Select a numeric field to plot.");
            return;
        }
        var plot = new Vektor.Desktop.Windows.MavlinkFieldPlotWindow(model, stream, field);
        if (TopLevel.GetTopLevel(this) is Window owner) plot.Show(owner);
        else plot.Show();
#endif
    }
    private async void Copy_Click(object? sender, RoutedEventArgs e)
    {
        if (Model is not { } model || TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard) return;
        try { await clipboard.SetTextAsync(model.CopySelectedJson()); model.ActionStatus = "Selected packet copied as JSON."; }
        catch (Exception error) when (error is IOException or InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            model.ActionStatus = $"Could not copy packet: {error.Message}";
        }
    }
    private async void Export_Click(object? sender, RoutedEventArgs e)
    {
        if (Model is not { } model || TopLevel.GetTopLevel(this) is not { } topLevel) return;
        var snapshot = model.FilteredHistorySnapshot();
        try
        {
            var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = UiLanguage.ResourceText("MavlinkExportHistoryTitle"), SuggestedFileName = $"mavlink-{DateTime.Now:yyyyMMdd-HHmmss}.json",
                DefaultExtension = "json", ShowOverwritePrompt = true,
                FileTypeChoices = [new FilePickerFileType("JSON") { Patterns = ["*.json"] }]
            });
            if (file is null) return;
            using (file)
            {
                await using var stream = await file.OpenWriteAsync();
                if (stream.CanSeek) stream.SetLength(0);
                await JsonSerializer.SerializeAsync(stream, snapshot.Select(MavlinkInspectorViewModel.ExportPacket),
                    new JsonSerializerOptions { WriteIndented = true });
                model.ActionStatus = $"Exported {snapshot.Count:N0} retained packets to {file.Name}.";
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            model.ActionStatus = $"Could not export history: {error.Message}";
        }
    }
}
