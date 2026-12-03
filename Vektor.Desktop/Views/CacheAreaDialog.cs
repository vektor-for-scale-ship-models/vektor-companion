using Vektor.Desktop.Localization;
using Avalonia.Controls;
using Avalonia.Layout;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.Views;

public sealed class CacheAreaDialog : UserControl
{
    private readonly ComboBox _areaChoice = new();
    private readonly ComboBox _detailChoice = new();
    private readonly TextBlock _estimate = new() { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    private readonly Button _save = new() { Content = UiLanguage.Text("Save area"), IsEnabled = false };
    private readonly Button _cancel = new() { Content = UiLanguage.Text("Cancel") };
    private readonly SavedMapAreaService _areas;
    private readonly TileProviderConfiguration _provider;
    private readonly Func<string, GeoBounds?> _boundsForChoice;
    private readonly Func<int> _currentZoom;
    private AreaEstimate? _currentEstimate;
    private CancellationTokenSource? _download;
    public bool WantsCustomSelection { get; private set; }
    public event Action<bool>? Closed;

    public CacheAreaDialog(SavedMapAreaService areas, TileProviderConfiguration provider,
        Func<string, GeoBounds?> boundsForChoice, Func<int> currentZoom,
        string defaultArea, string defaultDetail)
    {
        _areas = areas;
        _provider = provider;
        _boundsForChoice = boundsForChoice;
        _currentZoom = currentZoom;
        MaxWidth = 390;
        _areaChoice.ItemsSource = new[] { "Current visible map", "2 km radius", "5 km radius",
            "10 km radius", "Custom rectangle" };
        _areaChoice.SelectedItem = defaultArea;
        _detailChoice.ItemsSource = new[] { "Overview", "Standard", "Detailed" };
        _detailChoice.SelectedItem = defaultDetail;
        _areaChoice.SelectionChanged += (_, _) => _ = RefreshEstimateAsync();
        _detailChoice.SelectionChanged += (_, _) => _ = RefreshEstimateAsync();
        _save.Click += Save_Click;
        _cancel.Click += (_, _) =>
        {
            if (_download is not null) _download.Cancel();
            else Closed?.Invoke(false);
        };
        var stack = new StackPanel { Margin = new Avalonia.Thickness(16), Spacing = 9 };
        stack.Children.Add(new TextBlock { Text = UiLanguage.Text("Cache Area"), FontWeight = Avalonia.Media.FontWeight.SemiBold,
            FontSize = 16 });
        stack.Children.Add(new TextBlock { Text = UiLanguage.Text("Geographical area") });
        stack.Children.Add(_areaChoice);
        stack.Children.Add(new TextBlock { Text = UiLanguage.Text("Map detail") });
        stack.Children.Add(_detailChoice);
        stack.Children.Add(_estimate);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right };
        actions.Children.Add(_save);
        actions.Children.Add(_cancel);
        stack.Children.Add(actions);
        Content = stack;
        AttachedToVisualTree += (_, _) => _ = RefreshEstimateAsync();
    }

    private async Task RefreshEstimateAsync()
    {
        _save.IsEnabled = false;
        if (!_provider.AllowsOfflineDownloads)
        {
            _estimate.Text = UiLanguage.Text("Offline downloads are not enabled for this source. Confirm your permission and save the map provider in Settings, or import an MBTiles map in Manage Cache.");
            return;
        }
        var choice = _areaChoice.SelectedItem?.ToString() ?? "Current visible map";
        var bounds = _boundsForChoice(choice);
        if (bounds is null)
        {
            _estimate.Text = UiLanguage.Text("Draw a custom rectangle on the map, then return to this dialog.");
            _save.Content = UiLanguage.Text("Draw rectangle");
            _save.IsEnabled = true;
            return;
        }
        _save.Content = UiLanguage.Text("Save area");
        var current = _currentZoom();
        var detail = _detailChoice.SelectedItem?.ToString() ?? "Standard";
        var minZoom = Math.Max(0, current - (detail == "Overview" ? 3 : detail == "Detailed" ? 1 : 2));
        var maxZoom = Math.Min(_provider.MaxZoom, current + (detail == "Overview" ? 0 : detail == "Detailed" ? 2 : 1));
        _estimate.Text = UiLanguage.Text("Calculating tiles…");
        try
        {
            var estimate = await Task.Run(() => _areas.Estimate(_provider, bounds, minZoom, maxZoom));
            _currentEstimate = estimate;
            _estimate.Text = $"Area: {bounds.ApproximateSquareKm:N1} km²\nZoom: {minZoom}–{maxZoom}\n" +
                $"Tiles: {estimate.Tiles:N0}\nAlready available: {estimate.Reusable:N0}\n" +
                $"To download: {estimate.Remaining:N0}\nEstimated download: {estimate.EstimatedBytes / 1024d / 1024:N1} MB";
            _save.IsEnabled = true;
        }
        catch (Exception error)
        {
            _currentEstimate = null;
            _estimate.Text = error.Message;
        }
    }

    private async void Save_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_areaChoice.SelectedItem?.ToString() == "Custom rectangle" && _currentEstimate is null)
        {
            WantsCustomSelection = true;
            Closed?.Invoke(false);
            return;
        }
        if (_currentEstimate is null) return;
        _download = new CancellationTokenSource();
        _save.IsEnabled = false;
        _areaChoice.IsEnabled = false;
        _detailChoice.IsEnabled = false;
        var progress = new Progress<(long Done, long Total)>(value =>
        {
            var percent = value.Total == 0 ? 100 : value.Done * 100 / value.Total;
            _estimate.Text = $"Saving map area — {percent}%\nDownloaded {value.Done:N0} of {value.Total:N0} tiles";
        });
        try
        {
            await _areas.SaveAsync($"Map area {DateTime.Now:g}", _provider, _currentEstimate,
                progress, _download.Token);
            Closed?.Invoke(true);
        }
        catch (OperationCanceledException)
        {
            _estimate.Text = UiLanguage.Text("Download cancelled. Downloaded tiles remain available; this area is incomplete.");
            _cancel.Content = UiLanguage.Text("Close");
        }
        catch (Exception error)
        {
            _estimate.Text = $"Download paused: {error.Message}. Saved tiles remain available; this area is incomplete.";
            _cancel.Content = UiLanguage.Text("Close");
        }
        finally { _download = null; }
    }
}
