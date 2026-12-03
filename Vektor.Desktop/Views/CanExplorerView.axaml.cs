using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Vektor.Desktop.Services;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Views;

public sealed partial class CanExplorerView : UserControl
{
    private readonly ApplicationSettingsStore _settings = new();

    public CanExplorerView()
    {
        AvaloniaXamlLoader.Load(this);
        SizeChanged += (_, _) => ApplyDeviceLayout();
        AttachedToVisualTree += (_, _) => ApplyDeviceLayout();
        foreach (var (name, key) in new[]
        {
            ("CanFramesGrid", "Hardware.CanFrames"),
            ("CanNodeLiveGrid", "Hardware.CanNodeLive"),
            ("CanNodeHistoryGrid", "Hardware.CanNodeHistory"),
            ("CanParametersGrid", "Hardware.CanParameters"),
            ("CanDecodedGrid", "Hardware.CanDecoded"),
            ("CanMessageGroupsGrid", "Hardware.CanMessageGroups")
        })
        {
            if (this.FindControl<DataGrid>(name) is not { } grid) continue;
            UiLayoutPersistence.RestoreColumns(grid, key, _settings);
            TableKeyboardNavigation.Attach(grid);
        }
    }

    /// <summary>Use a stacked device picker on narrow/mobile screens.</summary>
    private void ApplyDeviceLayout()
    {
        var layout = this.FindControl<Grid>("CanDeviceLayout");
        var sidebar = this.FindControl<Border>("CanDeviceSidebar");
        var details = this.FindControl<Grid>("CanDeviceDetails");
        if (layout is null || sidebar is null || details is null) return;
        var stacked = Bounds.Width > 0 && Bounds.Width < 760;
        layout.ColumnDefinitions[0].Width = stacked ? new GridLength(1, GridUnitType.Star) : new GridLength(280);
        layout.ColumnDefinitions[1].Width = stacked ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        if (stacked)
        {
            layout.RowDefinitions[0].Height = new GridLength(240);
            layout.RowDefinitions[1].Height = new GridLength(1, GridUnitType.Star);
            Grid.SetColumn(details, 0);
            Grid.SetRow(details, 1);
        }
        else
        {
            Grid.SetColumn(details, 1);
            Grid.SetRow(details, 0);
            layout.RowDefinitions[0].Height = new GridLength(1, GridUnitType.Star);
            if (layout.RowDefinitions.Count > 1)
            {
                layout.RowDefinitions[1].Height = new GridLength(0);
            }
        }
    }

    private CanExplorerViewModel? Model => DataContext as CanExplorerViewModel;

    public void SaveUiLayout()
    {
        foreach (var (name, key) in new[]
        {
            ("CanFramesGrid", "Hardware.CanFrames"),
            ("CanNodeLiveGrid", "Hardware.CanNodeLive"),
            ("CanNodeHistoryGrid", "Hardware.CanNodeHistory"),
            ("CanParametersGrid", "Hardware.CanParameters"),
            ("CanDecodedGrid", "Hardware.CanDecoded"),
            ("CanMessageGroupsGrid", "Hardware.CanMessageGroups")
        })
            if (this.FindControl<DataGrid>(name) is { } grid)
                UiLayoutPersistence.SaveColumns(grid, key, _settings);
    }

    private async void Start_Click(object? sender, RoutedEventArgs e)
    {
        if (Model is { } vm) await vm.StartAsync();
    }
    private async void Stop_Click(object? sender, RoutedEventArgs e)
    {
        if (Model is { } vm) await vm.StopAsync();
    }
    private void Pause_Click(object? sender, RoutedEventArgs e) => Model?.TogglePause();
    private void Clear_Click(object? sender, RoutedEventArgs e) => Model?.Clear();
    private async void Identify_Click(object? sender, RoutedEventArgs e)
    { if (Model is { } vm) await vm.IdentifySelectedNodeAsync(); }
    private async void IdentifyAll_Click(object? sender, RoutedEventArgs e)
    { if (Model is { } vm) await vm.IdentifyAllNodesAsync(); }
    private async void ReadParameters_Click(object? sender, RoutedEventArgs e)
    { if (Model is { } vm) await vm.ReadSelectedNodeParametersAsync(); }
    private void StageWrite_Click(object? sender, RoutedEventArgs e) => Model?.StageParameterWrite();
    private void RevertParameter_Click(object? sender, RoutedEventArgs e) => Model?.RevertSelectedParameter();
    private void InspectNodeTraffic_Click(object? sender, RoutedEventArgs e) => Model?.InspectSelectedNodeTraffic();
    private void OpenSourceNode_Click(object? sender, RoutedEventArgs e) => Model?.OpenDecodedSourceNode();
    private async void ConfirmWrite_Click(object? sender, RoutedEventArgs e)
    { if (Model is { } vm) await vm.ConfirmParameterWriteAsync(); }
    private void CancelWrite_Click(object? sender, RoutedEventArgs e) => Model?.CancelParameterWrite();
    private async void CopyRaw_Click(object? sender, RoutedEventArgs e) => await CopyCsvAsync(false);
    private async void CopyDecoded_Click(object? sender, RoutedEventArgs e) => await CopyCsvAsync(true);
    private async System.Threading.Tasks.Task CopyCsvAsync(bool decoded)
    {
        if (Model is not { } vm) return;
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is null) return;
        await clipboard.SetTextAsync(vm.ExportCsv(decoded));
    }
}
