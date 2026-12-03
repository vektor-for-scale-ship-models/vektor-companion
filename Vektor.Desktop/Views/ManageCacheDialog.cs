using Vektor.Desktop.Localization;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using Microsoft.Data.Sqlite;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.Views;

public sealed class ManageCacheDialog : UserControl
{
    private readonly MapTileService _tiles;
    private readonly SavedMapAreaService _areas;
    private readonly ImportedMapService _imported;
    private readonly Action _onChanged;
    private readonly TileProviderConfiguration _provider;
    private readonly TextBlock _usage = new();
    private readonly ListBox _list = new() { Height = 230 };
    private readonly TextBox _name = new() { Watermark = UiLanguage.Text("Selected area name") };
    private readonly ListBox _importList = new() { Height = 100 };
    private readonly TextBlock _message = new() { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    private CancellationTokenSource? _resumeCancellation;
    private IReadOnlyList<SavedMapArea> _items = [];
    private IReadOnlyList<ImportedMap> _importItems = [];
    private readonly StackPanel _confirmation = new() { IsVisible = false, Spacing = 8 };
    public event Action? Closed;

    public ManageCacheDialog(MapTileService tiles, SavedMapAreaService areas,
        ImportedMapService imported, TileProviderConfiguration provider, Action onChanged)
    {
        _tiles = tiles;
        _areas = areas;
        _imported = imported;
        _onChanged = onChanged;
        _provider = provider;
        MaxWidth = 520;
        var stack = new StackPanel { Margin = new Avalonia.Thickness(16), Spacing = 9 };
        var header = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        header.Children.Add(new TextBlock { Text = UiLanguage.Text("Manage Map Cache"), FontWeight = Avalonia.Media.FontWeight.SemiBold,
            FontSize = 16, VerticalAlignment = VerticalAlignment.Center });
        var close = new Button { Content = UiLanguage.Text("Close") };
        close.Click += (_, _) => Closed?.Invoke();
        header.Children.Add(close);
        stack.Children.Add(header);
        stack.Children.Add(new TextBlock { Text = UiLanguage.Text("Automatic Cache"), FontWeight = Avalonia.Media.FontWeight.SemiBold });
        stack.Children.Add(_usage);
        var clear = new Button { Content = UiLanguage.Text("Clear Automatic Cache"), HorizontalAlignment = HorizontalAlignment.Left };
        clear.Click += async (_, _) =>
        {
            if (await ConfirmAsync("Clear automatic map cache? Saved offline areas will remain."))
            {
                _tiles.ClearAutomaticCache();
                Refresh();
            }
        };
        stack.Children.Add(clear);
        stack.Children.Add(new TextBlock { Text = UiLanguage.Text("Saved Offline Areas"), FontWeight = Avalonia.Media.FontWeight.SemiBold });
        stack.Children.Add(_list);
        _list.SelectionChanged += (_, _) => _name.Text = SelectedArea?.Name ?? "";
        stack.Children.Add(_name);
        var actions = new WrapPanel { Orientation = Orientation.Horizontal };
        var rename = new Button { Content = UiLanguage.Text("Rename") };
        rename.Click += (_, _) =>
        {
            if (SelectedArea is { } area && !string.IsNullOrWhiteSpace(_name.Text))
            {
                _areas.Rename(area.Id, _name.Text);
                Refresh();
            }
        };
        var delete = new Button { Content = UiLanguage.Text("Delete") };
        delete.Click += async (_, _) =>
        {
            if (SelectedArea is { } area && await ConfirmAsync($"Delete saved area '{area.Name}'?"))
            {
                _areas.Delete(area.Id);
                Refresh();
            }
        };
        actions.Children.Add(rename);
        actions.Children.Add(delete);
        var resume = new Button { Content = UiLanguage.Text("Resume incomplete") };
        resume.Click += async (_, _) =>
        {
            if (SelectedArea is not { } area || area.Complete || area.Provider != _provider.Id)
            {
                _message.Text = UiLanguage.Text("Select an incomplete area from the current approved provider.");
                return;
            }
            _resumeCancellation = new CancellationTokenSource();
            var progress = new Progress<(long Done, long Total)>(value =>
                _message.Text = $"Saving map area — {value.Done * 100 / Math.Max(1, value.Total)}% " +
                    $"({value.Done:N0}/{value.Total:N0} tiles)");
            try
            {
                await _areas.ResumeAsync(area, _provider, progress, _resumeCancellation.Token);
                _message.Text = UiLanguage.Text("Area complete.");
                Refresh();
            }
            catch (OperationCanceledException) { _message.Text = UiLanguage.Text("Download cancelled; area remains incomplete."); }
            catch (Exception error) { _message.Text = $"Resume failed: {error.Message}"; }
            finally { _resumeCancellation = null; }
        };
        var cancelResume = new Button { Content = UiLanguage.Text("Cancel download") };
        cancelResume.Click += (_, _) => _resumeCancellation?.Cancel();
        actions.Children.Add(resume);
        actions.Children.Add(cancelResume);
        stack.Children.Add(actions);
        stack.Children.Add(new TextBlock { Text = UiLanguage.Text("Imported MBTiles"), FontWeight = Avalonia.Media.FontWeight.SemiBold });
        stack.Children.Add(_importList);
        var importActions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var import = new Button { Content = UiLanguage.Text("Import Map") };
        import.Click += async (_, _) =>
        {
            var provider = TopLevel.GetTopLevel(this)?.StorageProvider;
            if (provider is null) return;
            var files = await provider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = UiLanguage.Text("Import raster MBTiles"),
                AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("MBTiles") { Patterns = ["*.mbtiles"] }]
            });
            if (files.Count == 0) return;
            try
            {
                _message.Text = UiLanguage.Text("Importing map…");
                var temporaryFile = Path.Combine(Path.GetTempPath(),
                    "vektor-import-" + Guid.NewGuid().ToString("N") + ".mbtiles");
                try
                {
                    await using (var source = await files[0].OpenReadAsync())
                    await using (var target = File.Create(temporaryFile))
                        await source.CopyToAsync(target);
                    await Task.Run(() => _imported.Import(temporaryFile));
                }
                finally { if (File.Exists(temporaryFile)) File.Delete(temporaryFile); }
                _message.Text = UiLanguage.Text("Map imported.");
                Refresh();
                _onChanged();
            }
            catch (Exception error) when (error is SqliteException or IOException or InvalidDataException)
            {
                _message.Text = $"Import failed: {error.Message}";
            }
        };
        var deleteImport = new Button { Content = UiLanguage.Text("Delete imported map") };
        deleteImport.Click += async (_, _) =>
        {
            if (_importList.SelectedIndex < 0 || _importList.SelectedIndex >= _importItems.Count) return;
            var item = _importItems[_importList.SelectedIndex];
            if (!await ConfirmAsync($"Delete imported map '{item.Name}'?")) return;
            _imported.Delete(item.Id);
            Refresh();
            _onChanged();
        };
        importActions.Children.Add(import);
        importActions.Children.Add(deleteImport);
        stack.Children.Add(importActions);
        stack.Children.Add(_message);
        stack.Children.Add(_confirmation);
        Content = new ScrollViewer { Content = stack };
        Refresh();
    }

    private SavedMapArea? SelectedArea => _list.SelectedIndex >= 0 && _list.SelectedIndex < _items.Count
        ? _items[_list.SelectedIndex] : null;

    private void Refresh()
    {
        var (bytes, limit) = _tiles.CacheUsage();
        _usage.Text = $"{bytes / 1024d / 1024:N1} MB used of {limit / 1024d / 1024:N0} MB limit";
        _items = _areas.List();
        _list.ItemsSource = _items.Select(area =>
            $"{area.Name} · {(area.Complete ? "Complete" : "Incomplete")} · " +
            $"{_areas.SizeBytes(area.Id) / 1024d / 1024:N1} MB · " +
            $"{area.Bounds.MinLat:F2},{area.Bounds.MinLon:F2} to " +
            $"{area.Bounds.MaxLat:F2},{area.Bounds.MaxLon:F2} · zoom {area.MinZoom}–{area.MaxZoom}")
            .ToArray();
        _importItems = _imported.List();
        _importList.ItemsSource = _importItems.Select(item =>
            $"{item.Name} · zoom {item.MinZoom}–{item.MaxZoom} · {item.TileCount:N0} tiles · {item.Attribution}")
            .ToArray();
    }

    private async Task<bool> ConfirmAsync(string message)
    {
        var completion = new TaskCompletionSource<bool>();
        _confirmation.Children.Clear();
        _confirmation.IsVisible = true;
        _confirmation.Children.Add(new TextBlock { Text = message, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right };
        var yes = new Button { Content = UiLanguage.Text("Confirm") };
        var no = new Button { Content = UiLanguage.Text("Cancel") };
        yes.Click += (_, _) => completion.TrySetResult(true);
        no.Click += (_, _) => completion.TrySetResult(false);
        row.Children.Add(yes);
        row.Children.Add(no);
        _confirmation.Children.Add(row);
        var result = await completion.Task;
        _confirmation.IsVisible = false;
        return result;
    }
}
