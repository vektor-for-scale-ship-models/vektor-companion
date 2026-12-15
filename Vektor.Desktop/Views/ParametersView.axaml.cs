using System.Text;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Interactivity;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Vektor.Desktop.Models;
using Vektor.Desktop.Localization;
using Vektor.Desktop.Services;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Views;

public sealed partial class ParametersView : UserControl
{
    private const string GridLayoutKey = "Parameters.Main";

    private void ParametersGrid_PreparingCellForEdit(object? sender, DataGridPreparingCellForEditEventArgs e)
    {
        if (e.Row.DataContext is DeviceParameter parameter && e.EditingElement is Control editor)
            ParameterHint.SetParameter(editor, parameter.Name);
    }
    private readonly ApplicationSettingsStore _settingsStore = new();
    private bool _mfd;
    private bool _touch;
    private bool _applyingStoredColumnLayout;
    private TaskCompletionSource<IReadOnlyList<ParameterImportEntry>?>? _jsonImportCompletion;
    private TaskCompletionSource<bool>? _plainImportCompletion;
    private TaskCompletionSource<bool>? _metadataOverrideCompletion;
    private JsonComparisonRow[] _jsonComparisonRows = [];

    public ParametersView()
    {
        AvaloniaXamlLoader.Load(this);
        this.FindControl<Button>("ExportJsonBrowserButton")!.IsVisible = OperatingSystem.IsBrowser();
        _mfd = _settingsStore.LoadThemeMode() == "MFD";
        var parametersGrid = this.FindControl<DataGrid>("ParametersGrid")!;
        parametersGrid.LoadingRow += (_, eventArgs) =>
        {
            if (eventArgs.Row.DataContext is DeviceParameter parameter)
                ParameterHint.SetParameter(eventArgs.Row, parameter.Name);
        };
        UiLayoutPersistence.RestoreColumns(parametersGrid, GridLayoutKey, _settingsStore);
        parametersGrid.ColumnReordered += (_, _) =>
        {
            if (!_applyingStoredColumnLayout) SaveUiLayout();
        };
        TableKeyboardNavigation.Attach(parametersGrid, this.FindControl<TextBox>("ParameterSearchBox"));
        ApplyLayout();
        SizeChanged += (_, _) => ApplyLayout();
    }

    public void UpdateMfdLayout(bool mfd)
    {
        _mfd = mfd;
        ApplyLayout();
    }

    public void UpdateTouchLayout(bool touch)
    {
        _touch = touch;
        ApplyLayout();
    }

    private void ApplyLayout()
    {
        var narrow = (_mfd || _touch) && Bounds.Width < 700;
        var touchNarrow = _touch && Bounds.Width < 700;
        var body = this.FindControl<Grid>("BodyGrid")!;
        var groups = this.FindControl<Border>("GroupPanel")!;
        var table = this.FindControl<DataGrid>("ParametersGrid")!;
        body.ColumnDefinitions[0].Width = narrow ? new GridLength(1, GridUnitType.Star) : new GridLength(205);
        body.ColumnDefinitions[1].Width = narrow ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        body.RowDefinitions[0].Height = narrow ? new GridLength(touchNarrow ? 118 : 150) : new GridLength(1, GridUnitType.Star);
        body.RowDefinitions[1].Height = narrow ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        Grid.SetRow(groups, 0); Grid.SetColumn(groups, 0);
        Grid.SetRow(table, narrow ? 1 : 0); Grid.SetColumn(table, narrow ? 0 : 1);
        var storedLayout = _settingsStore.LoadGridLayout(GridLayoutKey);
        var userVisibleColumns = table.Columns
            .Select((column, declarationIndex) => new
            {
                Column = column,
                Key = column.Tag?.ToString() ?? column.Header?.ToString() ?? $"Column{declarationIndex}",
                DeclarationIndex = declarationIndex
            })
            .Where(entry => entry.Key is "Name" or "Value" ||
                            !storedLayout.Columns.TryGetValue(entry.Key, out var saved) || saved.IsVisible)
            .OrderBy(entry => entry.Column.DisplayIndex >= 0 ? entry.Column.DisplayIndex : entry.DeclarationIndex)
            .ToArray();
        var compactKeys = userVisibleColumns.Take(3).Select(entry => entry.Key).ToHashSet(StringComparer.Ordinal);
        foreach (var entry in userVisibleColumns)
            entry.Column.IsVisible = !narrow || compactKeys.Contains(entry.Key);
        foreach (var column in table.Columns.Except(userVisibleColumns.Select(entry => entry.Column)))
            column.IsVisible = false;

        var search = this.FindControl<Grid>("SearchGrid")!;
        var searchLabel = this.FindControl<TextBlock>("SearchLabel")!;
        var searchBox = this.FindControl<TextBox>("ParameterSearchBox")!;
        var favorites = this.FindControl<ToggleButton>("FavoritesOnlyButton")!;
        var refresh = this.FindControl<Button>("RefreshButton")!;
        var load = this.FindControl<Button>("LoadFileButton")!;
        var save = this.FindControl<Button>("SaveFileButton")!;
        var exportJson = this.FindControl<Button>("ExportJsonBrowserButton")!;
        var columns = this.FindControl<Button>("ColumnsButton")!;

        var compactToolbar = Bounds.Width < 900;
        var veryNarrowToolbar = Bounds.Width < 560;
        search.RowDefinitions.Clear();
        if (compactToolbar)
        {
            // Keep the browser-only row defined even on desktop so controls never target
            // a row outside the Grid's definition while they are hidden.
            var rowCount = veryNarrowToolbar ? 4 : 3;
            for (var row = 0; row < rowCount; row++)
                search.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            for (var i = 0; i < search.ColumnDefinitions.Count; i++)
                search.ColumnDefinitions[i].Width = new GridLength(1, GridUnitType.Star);

            searchLabel.IsVisible = false;
            favorites.IsVisible = load.IsVisible = save.IsVisible = refresh.IsVisible = true;

            Grid.SetRow(searchBox, 0); Grid.SetColumn(searchBox, 0); Grid.SetColumnSpan(searchBox, 6);
            searchBox.Margin = new Thickness(0, 0, 4, 5);
            Grid.SetRow(columns, 0); Grid.SetColumn(columns, 6); Grid.SetColumnSpan(columns, 3);
            columns.Margin = new Thickness(4, 0, 0, 5);

            if (veryNarrowToolbar)
            {
                Grid.SetRow(favorites, 1); Grid.SetColumn(favorites, 0); Grid.SetColumnSpan(favorites, 4); favorites.Margin = new Thickness(0, 0, 4, 4);
                Grid.SetRow(refresh, 1); Grid.SetColumn(refresh, 4); Grid.SetColumnSpan(refresh, 5); refresh.Margin = new Thickness(4, 0, 0, 4);
                Grid.SetRow(load, 2); Grid.SetColumn(load, 0); Grid.SetColumnSpan(load, 4); load.Margin = new Thickness(0, 0, 4, 0);
                Grid.SetRow(save, 2); Grid.SetColumn(save, 4); Grid.SetColumnSpan(save, 5); save.Margin = new Thickness(4, 0, 0, 0);
                Grid.SetRow(exportJson, 3); Grid.SetColumn(exportJson, 0); Grid.SetColumnSpan(exportJson, 9);
                exportJson.Margin = new Thickness(0, 4, 0, 0);
            }
            else
            {
                Grid.SetRow(favorites, 1); Grid.SetColumn(favorites, 0); Grid.SetColumnSpan(favorites, 2); favorites.Margin = new Thickness(0, 0, 4, 0);
                Grid.SetRow(refresh, 1); Grid.SetColumn(refresh, 2); Grid.SetColumnSpan(refresh, 2); refresh.Margin = new Thickness(4, 0);
                Grid.SetRow(load, 1); Grid.SetColumn(load, 4); Grid.SetColumnSpan(load, 2); load.Margin = new Thickness(4, 0);
                Grid.SetRow(save, 1); Grid.SetColumn(save, 6); Grid.SetColumnSpan(save, 3); save.Margin = new Thickness(4, 0, 0, 0);
                Grid.SetRow(exportJson, 2); Grid.SetColumn(exportJson, 0); Grid.SetColumnSpan(exportJson, 9);
                exportJson.Margin = new Thickness(0, 4, 0, 0);
            }
        }
        else
        {
            search.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var widths = new[]
            {
                GridLength.Auto, new GridLength(260), GridLength.Auto, GridLength.Auto,
                GridLength.Auto, GridLength.Auto, GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star)
            };
            for (var i = 0; i < search.ColumnDefinitions.Count && i < widths.Length; i++)
                search.ColumnDefinitions[i].Width = widths[i];

            searchLabel.IsVisible = !narrow;
            favorites.IsVisible = !narrow;
            load.IsVisible = !narrow;
            save.IsVisible = !narrow;
            refresh.IsVisible = true;

            Grid.SetRow(searchBox, 0); Grid.SetColumn(searchBox, 1); Grid.SetColumnSpan(searchBox, 1); searchBox.Margin = new Thickness(0);
            Grid.SetRow(favorites, 0); Grid.SetColumn(favorites, 2); Grid.SetColumnSpan(favorites, 1); favorites.Margin = new Thickness(7, 0, 0, 0);
            Grid.SetRow(refresh, 0); Grid.SetColumn(refresh, 3); Grid.SetColumnSpan(refresh, 1); refresh.Margin = new Thickness(5, 0, 0, 0);
            Grid.SetRow(load, 0); Grid.SetColumn(load, 4); Grid.SetColumnSpan(load, 1); load.Margin = new Thickness(5, 0, 0, 0);
            Grid.SetRow(save, 0); Grid.SetColumn(save, 5); Grid.SetColumnSpan(save, 1); save.Margin = new Thickness(5, 0, 0, 0);
            Grid.SetRow(exportJson, 0); Grid.SetColumn(exportJson, 6); Grid.SetColumnSpan(exportJson, 1);
            exportJson.Margin = new Thickness(5, 0, 0, 0);
            Grid.SetRow(columns, 0); Grid.SetColumn(columns, 7); Grid.SetColumnSpan(columns, 1);
            columns.Margin = new Thickness(5, 0, 0, 0);
        }
    }

    public void FocusSearch()
    {
        var search = this.FindControl<TextBox>("ParameterSearchBox");
        search?.Focus();
        search?.SelectAll();
    }

    public void SaveUiLayout()
    {
        if (!_mfd && !_touch) UiLayoutPersistence.SaveColumns(this.FindControl<DataGrid>("ParametersGrid")!, GridLayoutKey, _settingsStore);
    }

    public void ApplyStoredColumnLayout()
    {
        var grid = this.FindControl<DataGrid>("ParametersGrid")!;
        var layout = _settingsStore.LoadGridLayout(GridLayoutKey);
        _applyingStoredColumnLayout = true;
        try
        {
            if (layout.Columns.Count == 0)
            {
                for (var index = 0; index < ParameterTableLayoutDefaults.Columns.Count; index++)
                {
                    var definition = ParameterTableLayoutDefaults.Columns[index];
                    var column = grid.Columns.FirstOrDefault(item => string.Equals(item.Tag?.ToString(), definition.Key, StringComparison.Ordinal));
                    if (column is null) continue;
                    column.DisplayIndex = index;
                    column.IsVisible = true;
                    column.Width = definition.Key == "Description"
                        ? new DataGridLength(1, DataGridLengthUnitType.Star)
                        : new DataGridLength(definition.DefaultWidth);
                }
            }
            else
            {
                UiLayoutPersistence.RestoreColumns(grid, GridLayoutKey, _settingsStore);
                ApplyStoredColumnOrder(grid, layout);
            }
            ApplyLayout();
        }
        finally
        {
            _applyingStoredColumnLayout = false;
        }

        // DataGrid can normalize DisplayIndex values while a hidden tab is being laid out.
        // Re-assert the persisted permutation on the UI queue so Settings changes are visible
        // immediately when the Parameters tab is shown.
        Dispatcher.UIThread.Post(() =>
        {
            _applyingStoredColumnLayout = true;
            try
            {
                var current = _settingsStore.LoadGridLayout(GridLayoutKey);
                if (current.Columns.Count > 0)
                {
                    // Hidden tabs can be normalized by the DataGrid when they become visible.
                    // Restore the complete persisted state again, not only DisplayIndex.
                    UiLayoutPersistence.RestoreColumns(grid, GridLayoutKey, _settingsStore);
                    ApplyStoredColumnOrder(grid, current);
                }
                ApplyLayout();
                grid.InvalidateMeasure();
            }
            finally
            {
                _applyingStoredColumnLayout = false;
            }
        }, DispatcherPriority.Loaded);
    }

    private static void ApplyStoredColumnOrder(DataGrid grid, ApplicationSettingsStore.StoredGridLayout layout)
    {
        var desired = ParameterTableLayoutDefaults.Columns
            .Select((definition, defaultIndex) => new
            {
                definition.Key,
                DefaultIndex = defaultIndex,
                SavedIndex = layout.Columns.TryGetValue(definition.Key, out var saved) && saved.DisplayIndex >= 0
                    ? saved.DisplayIndex
                    : defaultIndex
            })
            .OrderBy(entry => entry.SavedIndex)
            .ThenBy(entry => entry.DefaultIndex)
            .ToArray();

        // Move the column wanted at each display slot into that slot. Setting DisplayIndex
        // reindexes the remaining columns, so walking left-to-right yields the exact permutation.
        for (var targetIndex = 0; targetIndex < desired.Length; targetIndex++)
        {
            var key = desired[targetIndex].Key;
            var column = grid.Columns.FirstOrDefault(item =>
                string.Equals(item.Tag?.ToString(), key, StringComparison.Ordinal));
            if (column is not null && column.DisplayIndex != targetIndex)
                column.DisplayIndex = targetIndex;
        }
    }

    private void Columns_Click(object? sender, RoutedEventArgs e) => OpenParameterColumnsOverlay();

    private SettingsViewModel? ShellSettings =>
        (this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.DataContext as MainWindowViewModel)?.Settings;

    private void OpenParameterColumnsOverlay()
    {
        SaveUiLayout();
        if (ShellSettings is not { } settings) return;
        settings.ReloadParameterColumnSettings();
        RebuildParameterColumnsQuickList(settings);
        this.FindControl<Grid>("ParameterColumnsOverlay")!.IsVisible = true;
    }

    private void RebuildParameterColumnsQuickList(SettingsViewModel settings)
    {
        var list = this.FindControl<ListBox>("ParameterColumnsQuickList")!;
        list.ItemsSource = null;
        list.ItemsSource = settings.ParameterColumns;
        list.SelectedItem = settings.SelectedParameterColumn ?? settings.ParameterColumns.FirstOrDefault();
    }

    private void ParameterQuickColumnVisibility_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is not CheckBox { DataContext: ParameterColumnSettingsItem item } check || !item.CanHide) return;

        // Do not rely on a hidden-tab/persisted-layout round trip for the popup that is
        // already sitting on top of the live grid. Apply the user's requested state to
        // the concrete DataGrid column immediately, while the Settings VM persists the
        // same value through the TwoWay binding.
        item.IsVisible = check.IsChecked == true;
        SetLiveColumnVisibility(item.Key, item.IsVisible);

        // Reconcile with the persisted layout after binding/property notifications have
        // completed. This also reapplies compact-mode visibility rules if necessary.
        Dispatcher.UIThread.Post(ApplyStoredColumnLayout, DispatcherPriority.Loaded);
    }

    private void SetLiveColumnVisibility(string key, bool visible)
    {
        if (key is "Name" or "Value") visible = true;
        var grid = this.FindControl<DataGrid>("ParametersGrid")!;
        var column = grid.Columns.FirstOrDefault(item =>
            string.Equals(item.Tag?.ToString(), key, StringComparison.Ordinal));
        if (column is null) return;

        _applyingStoredColumnLayout = true;
        try
        {
            column.IsVisible = visible;
            grid.InvalidateMeasure();
        }
        finally
        {
            _applyingStoredColumnLayout = false;
        }
    }

    private void ParameterQuickColumnUp_Click(object? sender, RoutedEventArgs e)
    {
        if (ShellSettings is not { } settings) return;
        var list = this.FindControl<ListBox>("ParameterColumnsQuickList")!;
        if (list.SelectedItem is not ParameterColumnSettingsItem item) return;
        settings.SelectedParameterColumn = item;
        settings.MoveParameterColumn(item, -1);
        ApplyStoredColumnLayout();
        list.SelectedItem = item;
    }

    private void ParameterQuickColumnDown_Click(object? sender, RoutedEventArgs e)
    {
        if (ShellSettings is not { } settings) return;
        var list = this.FindControl<ListBox>("ParameterColumnsQuickList")!;
        if (list.SelectedItem is not ParameterColumnSettingsItem item) return;
        settings.SelectedParameterColumn = item;
        settings.MoveParameterColumn(item, 1);
        ApplyStoredColumnLayout();
        list.SelectedItem = item;
    }

    private void ParameterColumnsOverlay_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        this.FindControl<Grid>("ParameterColumnsOverlay")!.IsVisible = false;
    }

    private void ParameterColumnsPanel_PointerPressed(object? sender, PointerPressedEventArgs e) => e.Handled = true;

    private void ParameterColumnsClose_Click(object? sender, RoutedEventArgs e)
    {
        this.FindControl<Grid>("ParameterColumnsOverlay")!.IsVisible = false;
    }

    private void ParameterColumnsManageSettings_Click(object? sender, RoutedEventArgs e)
    {
        this.FindControl<Grid>("ParameterColumnsOverlay")!.IsVisible = false;
        this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.OpenParameterTableSettings();
    }

    private async void Refresh_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is ParametersViewModel model) await model.RefreshAsync();
    }

    private void Favorite_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: DeviceParameter parameter } && DataContext is ParametersViewModel model)
            model.ToggleFavorite(parameter);
    }

    private async void LoadFile_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not ParametersViewModel model || !model.CanImport || TopLevel.GetTopLevel(this) is not { } topLevel) return;

        try
        {
            string fileName;
            string text;
#if VEKTOR_BROWSER_HOST
            if (BrowserFileBridge.PickTextAsync is not null)
            {
                var picked = await BrowserFileBridge.PickTextAsync(".param,.txt,.json,text/plain,application/json");
                if (picked is null) return;
                fileName = picked.Name;
                text = picked.Text;
            }
            else
#endif
            {
            var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = UiLanguage.Text("Import parameter values"),
                AllowMultiple = false,
                FileTypeFilter =
                [
                    new FilePickerFileType("Parameter files") { Patterns = ["*.param", "*.txt", "*.json"] },
                    new FilePickerFileType("Vektor JSON") { Patterns = ["*.json"] },
                    new FilePickerFileType("Parameter text") { Patterns = ["*.param", "*.txt"] }
                ]
            });
            var file = files.FirstOrDefault();
            if (file is null) return;
            fileName = file.Name;

            using (file)
            {
                await using var stream = await file.OpenReadAsync();
                using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
                text = await reader.ReadToEndAsync();
            }
            }

            var trimmed = text.TrimStart();
            var isJson = Path.GetExtension(fileName).Equals(".json", StringComparison.OrdinalIgnoreCase) ||
                         trimmed.StartsWith('{') || trimmed.StartsWith('[');
            var entries = ParseParameterFile(text, fileName);
            if (entries.Count == 0)
            {
                PublishStatus($"{fileName}: no parameter values were found.");
                return;
            }

            var preview = model.PrepareImport(entries);
            if (preview.ChangeCount == 0)
            {
                PublishStatus($"{fileName}: nothing to apply · {preview.UnchangedCount} already match · {preview.SkippedCount} skipped.");
                return;
            }

            IReadOnlyList<ParameterImportEntry> changesToApply;
            if (isJson)
            {
                var selected = await ConfirmJsonImportAsync(fileName, preview, model);
                if (selected is null || selected.Count == 0) return;
                changesToApply = selected;
            }
            else
            {
                if (!await ConfirmImportAsync(fileName, preview)) return;
                changesToApply = preview.Changes;
            }

            var selectedHasMetadataOverride = changesToApply.Any(change =>
                preview.MetadataWarnings.Any(warning => string.Equals(warning.Name, change.Name, StringComparison.OrdinalIgnoreCase)));
            var result = await model.ApplyImportAsync(changesToApply, allowMetadataOverride: selectedHasMetadataOverride);
            var summary = $"Parameter import · {result.AppliedCount} applied · {preview.UnchangedCount} unchanged · {preview.SkippedCount} skipped";
            if (result.FailedCount > 0) summary += $" · {result.FailedCount} failed";
            PublishStatus(summary);
        }
        catch (JsonException error)
        {
            PublishStatus($"Parameter import failed: invalid JSON · {error.Message}");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or FormatException || OperatingSystem.IsBrowser())
        {
            PublishStatus($"Parameter import failed: {error.Message}");
        }
    }

    internal async Task<bool> ReviewShipPresetAsync(string presetId, Panel? overlayHost = null)
    {
        if (DataContext is not ParametersViewModel model) return false;
        // Host the existing comparison popup over the commissioning page without
        // activating Parameters. Its controls retain their original namescope
        // and handlers; restore the popup afterward for ordinary file imports.
        var overlay = this.FindControl<Grid>("ParameterImportOverlay")!;
        var originalParent = overlay.Parent as Panel;
        if (overlayHost is not null && originalParent is not null)
        {
            originalParent.Children.Remove(overlay);
            overlayHost.Children.Add(overlay);
        }
        try
        {
            using var stream = typeof(ParametersView).Assembly.GetManifestResourceStream(
                $"Vektor.Desktop.Commissioning.Ships.{presetId}.param")
                ?? throw new InvalidOperationException($"Missing ship preset: {presetId}");
            using var reader = new StreamReader(stream, Encoding.UTF8);
            var entries = ParseTextParameters(await reader.ReadToEndAsync());
            var preview = model.PrepareImport(entries);
            var shipName = presetId switch { "velox-apex" => "VELOX / APEX", "edda-flora" => "Edda Flora", "smart-dp-barge" => "OMNI+ · Smart DP Barge", _ => presetId };
            var selected = await ConfirmJsonImportAsync($"{presetId}.param", preview, model, shipName, entries);
            if (selected is null || selected.Count == 0) return false;
            // Only validated changes are writable, even if an unavailable or
            // already-matching preview row was manually checked.
            var writable = preview.Changes.Select(entry => entry.Name).ToHashSet(StringComparer.Ordinal);
            selected = selected.Where(entry => writable.Contains(entry.Name)).ToArray();
            if (selected.Count == 0) return false;
            var allowOverride = preview.MetadataWarnings.Any(warning => selected.Any(
                entry => string.Equals(entry.Name, warning.Name, StringComparison.OrdinalIgnoreCase)));
            var result = await model.ApplyImportAsync(selected, allowMetadataOverride: allowOverride);
            PublishStatus($"{presetId} · {result.AppliedCount} applied · {preview.UnchangedCount} unchanged · {preview.SkippedCount} skipped · {result.FailedCount} failed"
                + (result.FailedCount > 0 ? $" · {string.Join("; ", result.Failures)}" : string.Empty));
            return result.FailedCount == 0 && (presetId != "smart-dp-barge" || preview.SkippedCount == 0 && selected.Count == preview.ChangeCount);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or FormatException)
        {
            PublishStatus($"Ship preset failed: {error.Message}");
            return false;
        }
        finally
        {
            if (overlayHost is not null && originalParent is not null)
            {
                overlay.IsVisible = false;
                overlayHost.Children.Remove(overlay);
                originalParent.Children.Add(overlay);
            }
        }
    }

    private async void SaveFile_Click(object? sender, RoutedEventArgs e) => await ExportParameterFileAsync(asJson: false);

    private async void ExportJsonFile_Click(object? sender, RoutedEventArgs e) => await ExportParameterFileAsync(asJson: true);

    private async Task ExportParameterFileAsync(bool asJson)
    {
        if (DataContext is not ParametersViewModel model || !model.CanExport || TopLevel.GetTopLevel(this) is not { } topLevel) return;
        var snapshot = model.Snapshot;
        if (snapshot.Count == 0) return;

        try
        {
#if VEKTOR_BROWSER_HOST
            if (BrowserFileBridge.SaveTextAsync is not null)
            {
                var name = $"vektor-parameters-{DateTime.Now:yyyyMMdd-HHmmss}" + (asJson ? ".json" : ".param");
                string output;
                if (asJson)
                {
                    output = JsonSerializer.Serialize(new ParameterExportFile
                    {
                        ExportedAt = DateTimeOffset.UtcNow,
                        Parameters = snapshot.Select(parameter => new ParameterExportValue
                        {
                            Name = parameter.Name,
                            Value = MavlinkParameterCodec.Format(parameter.Value, parameter.Type),
                            Type = MavlinkParameterCodec.TypeName(parameter.Type)
                        }).ToList()
                    }, new JsonSerializerOptions { WriteIndented = true });
                }
                else
                {
                    var lines = new List<string> { "# Vektor Companion parameter export",
                        $"# Exported {DateTimeOffset.Now:O}", "# NAME,VALUE" };
                    lines.AddRange(snapshot.OrderBy(parameter => parameter.Name, StringComparer.OrdinalIgnoreCase)
                        .Select(parameter => $"{parameter.Name},{MavlinkParameterCodec.Format(parameter.Value, parameter.Type)}"));
                    output = string.Join("\n", lines) + "\n";
                }
                await BrowserFileBridge.SaveTextAsync(name, output, asJson ? "application/json;charset=utf-8" : "text/plain;charset=utf-8");
                PublishStatus($"Exported {snapshot.Count} parameter values to {name}.");
                return;
            }
#endif
            var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = UiLanguage.ResourceText("ParameterExportTitle"),
                SuggestedFileName = $"vektor-parameters-{DateTime.Now:yyyyMMdd-HHmmss}.param",
                DefaultExtension = "param",
                ShowOverwritePrompt = true,
                FileTypeChoices =
                [
                    new FilePickerFileType("Parameter text") { Patterns = ["*.param", "*.txt"] },
                    new FilePickerFileType("Vektor JSON") { Patterns = ["*.json"] }
                ]
            });
            if (file is null) return;
            var fileName = file.Name;

            using (file)
            {
                await using var stream = await file.OpenWriteAsync();
                if (stream.CanSeek) stream.SetLength(0);
                if (Path.GetExtension(fileName).Equals(".json", StringComparison.OrdinalIgnoreCase))
                {
                    var payload = new ParameterExportFile
                    {
                        ExportedAt = DateTimeOffset.UtcNow,
                        Parameters = snapshot.Select(parameter => new ParameterExportValue
                        {
                            Name = parameter.Name,
                            Value = MavlinkParameterCodec.Format(parameter.Value, parameter.Type),
                            Type = MavlinkParameterCodec.TypeName(parameter.Type)
                        }).ToList()
                    };
                    await JsonSerializer.SerializeAsync(stream, payload, new JsonSerializerOptions { WriteIndented = true });
                }
                else
                {
                    await using var writer = new StreamWriter(stream, new UTF8Encoding(false), 1024, leaveOpen: true);
                    await writer.WriteLineAsync("# Vektor Companion parameter export");
                    await writer.WriteLineAsync($"# Exported {DateTimeOffset.Now:O}");
                    await writer.WriteLineAsync("# NAME,VALUE");
                    foreach (var parameter in snapshot.OrderBy(parameter => parameter.Name, StringComparer.OrdinalIgnoreCase))
                        await writer.WriteLineAsync($"{parameter.Name},{MavlinkParameterCodec.Format(parameter.Value, parameter.Type)}");
                    await writer.FlushAsync();
                }
            }

            PublishStatus($"Exported {snapshot.Count} parameter values to {fileName}.");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException || OperatingSystem.IsBrowser())
        {
            PublishStatus($"Parameter export failed: {error.Message}");
        }
    }

    private void ParametersGrid_BeginningEdit(object? sender, DataGridBeginningEditEventArgs e)
    {
        if (!string.Equals(e.Column.Tag?.ToString(), "Value", StringComparison.Ordinal) ||
            e.Row.DataContext is not DeviceParameter parameter ||
            DataContext is not ParametersViewModel model ||
            !model.CanEdit || model.IsWriting || model.IsBulkImporting || !parameter.IsEditable)
        {
            e.Cancel = true;
        }
    }

    private async void ParametersGrid_CellEditEnded(object? sender, DataGridCellEditEndedEventArgs e)
    {
        if (e.EditAction != DataGridEditAction.Commit ||
            !string.Equals(e.Column.Tag?.ToString(), "Value", StringComparison.Ordinal) ||
            e.Row.DataContext is not DeviceParameter parameter ||
            DataContext is not ParametersViewModel model) return;

        await CommitReviewedParameterAsync(model, parameter);
    }

    private async void ParameterDraftWrite_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is ParametersViewModel { SelectedParameter: { Modified: true } parameter } model && model.CanWrite)
            await CommitReviewedParameterAsync(model, parameter);
    }

    private void ParameterDraftRevert_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is ParametersViewModel { SelectedParameter: { } parameter } model && model.CanWrite)
            model.RevertInlineEdit(parameter);
    }

    private async Task CommitReviewedParameterAsync(ParametersViewModel model, DeviceParameter parameter)
    {
        if (model.TryGetMetadataAdvisory(parameter.Name, parameter.Value, out var metadataWarning))
        {
            if (!await ConfirmMetadataOverrideAsync(parameter, metadataWarning))
            {
                model.RevertInlineEdit(parameter);
                return;
            }
            await model.CommitInlineEditAsync(parameter, allowMetadataOverride: true);
            return;
        }

        await model.CommitInlineEditAsync(parameter);
    }

    private async Task<bool> ConfirmMetadataOverrideAsync(DeviceParameter parameter, string warning)
    {
        if (_metadataOverrideCompletion is not null) return false;

        _metadataOverrideCompletion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        this.FindControl<TextBlock>("ParameterOverrideTitle")!.Text = UiLanguage.Text("Override metadata range?");
        this.FindControl<TextBlock>("ParameterOverrideParameter")!.Text = $"{parameter.Name} = {parameter.Value}";
        this.FindControl<TextBlock>("ParameterOverrideWarning")!.Text = warning;
        this.FindControl<TextBlock>("ParameterOverrideHelp")!.Text = UiLanguage.Text(
            "This limit comes from the embedded firmware metadata. It is advisory here. The value will still be checked against the actual MAVLink parameter wire type before it is sent, and the controller readback will be verified.");
        this.FindControl<Grid>("ParameterOverrideOverlay")!.IsVisible = true;

        return await _metadataOverrideCompletion.Task;
    }

    private void ParameterOverrideCancel_Click(object? sender, RoutedEventArgs e) => CompleteMetadataOverride(false);
    private void ParameterOverrideWrite_Click(object? sender, RoutedEventArgs e) => CompleteMetadataOverride(true);

    private void ParameterOverrideOverlay_PointerPressed(object? sender, Avalonia.Input.PointerPressedEventArgs e)
    {
        if (!ReferenceEquals(sender, e.Source)) return;
        CompleteMetadataOverride(false);
        e.Handled = true;
    }

    private void CompleteMetadataOverride(bool confirmed)
    {
        var completion = _metadataOverrideCompletion;
        _metadataOverrideCompletion = null;
        this.FindControl<Grid>("ParameterOverrideOverlay")!.IsVisible = false;
        completion?.TrySetResult(confirmed);
    }

    private void PublishStatus(string message)
    {
        if (this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.DataContext is MainWindowViewModel main) main.ReportStatus(message);
        else if (DataContext is ParametersViewModel model) model.EditStatus = message;
    }

    private sealed class JsonComparisonRow
    {
        public bool Apply { get; set; } = true;
        public required string Name { get; init; }
        public required string CurrentValue { get; init; }
        public required string FileValue { get; init; }
        public required string Difference { get; init; }
        public string MetadataWarning { get; init; } = string.Empty;
    }

    private async Task<IReadOnlyList<ParameterImportEntry>?> ConfirmJsonImportAsync(
        string fileName, ParameterImportPreview preview, ParametersViewModel model,
        string? shipName = null, IReadOnlyList<ParameterImportEntry>? presetEntries = null)
    {
        var warningsByName = preview.MetadataWarnings
            .GroupBy(warning => warning.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Last().Message, StringComparer.OrdinalIgnoreCase);
        var changedNames = preview.Changes.Select(entry => entry.Name).ToHashSet(StringComparer.Ordinal);
        var rows = (presetEntries ?? preview.Changes).Select(change =>
        {
            model.TryGetConfirmedValue(change.Name, out var current);
            warningsByName.TryGetValue(change.Name, out var metadataWarning);
            return new JsonComparisonRow
            {
                Apply = changedNames.Contains(change.Name) && string.IsNullOrEmpty(metadataWarning),
                Name = change.Name,
                CurrentValue = string.IsNullOrEmpty(current) ? "—" : current,
                FileValue = change.Value,
                Difference = DifferenceText(current, change.Value),
                MetadataWarning = metadataWarning ?? (shipName is null ? string.Empty :
                    preview.Skipped.FirstOrDefault(reason => reason.StartsWith(change.Name + ":", StringComparison.Ordinal))
                    ?? (changedNames.Contains(change.Name) ? string.Empty : UiLanguage.ResourceText("ShipPresetAlreadyMatches")))
            };
        }).ToArray();

        _jsonComparisonRows = rows;
        _jsonImportCompletion = new TaskCompletionSource<IReadOnlyList<ParameterImportEntry>?>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        _plainImportCompletion = null;

        this.FindControl<TextBlock>("ParameterImportOverlayTitle")!.Text = UiLanguage.Text("Review parameter import");
        this.FindControl<TextBlock>("ParameterImportOverlaySummary")!.Text =
            $"{fileName} · {preview.ChangeCount} changed · {preview.UnchangedCount} already matching · {preview.SkippedCount} skipped" +
            (preview.MetadataWarningCount > 0 ? $" · {preview.MetadataWarningCount} metadata override warning(s)" : string.Empty);
        this.FindControl<TextBlock>("ParameterImportOverlayHelp")!.Text = UiLanguage.Text(
            "Review the current controller values and deselect anything you do not want to write.");
        this.FindControl<DataGrid>("ParameterImportCompareGrid")!.ItemsSource = rows;
        this.FindControl<DataGrid>("ParameterImportCompareGrid")!.IsVisible = true;
        this.FindControl<ScrollViewer>("ParameterImportDetailsScroller")!.IsVisible = false;
        this.FindControl<Button>("ParameterImportApplyButton")!.Content = UiLanguage.Text("Apply selected");
        this.FindControl<Button>("ParameterImportApplyButton")!.IsEnabled = true;
        if (shipName is not null)
        {
            this.FindControl<TextBlock>("ParameterImportOverlayTitle")!.Text = string.Format(
                UiLanguage.ResourceText("ShipPresetReviewTitle"), shipName);
            this.FindControl<TextBlock>("ParameterImportOverlaySummary")!.Text = string.Format(
                UiLanguage.ResourceText("ShipPresetReviewSummary"), preview.FileEntryCount, preview.ChangeCount,
                preview.UnchangedCount, preview.SkippedCount);
            this.FindControl<TextBlock>("ParameterImportOverlayHelp")!.Text = !model.CanImport
                ? UiLanguage.ResourceText("ShipPresetConnectToApply")
                : preview.ChangeCount == 0
                    ? UiLanguage.ResourceText(preview.SkippedCount == 0 ? "ShipPresetAllMatch" : "ShipPresetNoChanges")
                    : UiLanguage.ResourceText("ShipPresetApplyHelp");
            if (fileName=="smart-dp-barge.param")
                this.FindControl<TextBlock>("ParameterImportOverlayHelp")!.Text += "\n"+UiLanguage.ResourceText("OmniPresetReplaceWarning");
            var applyButton = this.FindControl<Button>("ParameterImportApplyButton")!;
            applyButton.Content = UiLanguage.ResourceText("ShipPresetApply");
            if (preview.ChangeCount > 0)
                applyButton.Bind(IsEnabledProperty, new Binding(nameof(ParametersViewModel.CanImport)) { Source = model });
            else applyButton.IsEnabled = false;
        }
        this.FindControl<Grid>("ParameterImportOverlay")!.IsVisible = true;

        return await _jsonImportCompletion.Task;
    }

    private static string DifferenceText(string current, string fileValue)
    {
        if (double.TryParse(current, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var currentNumber) &&
            double.TryParse(fileValue, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var fileNumber) &&
            double.IsFinite(currentNumber) && double.IsFinite(fileNumber))
        {
            var difference = fileNumber - currentNumber;
            if (Math.Abs(difference) < 1e-12) return "0";
            return difference.ToString("+0.#########;-0.#########", System.Globalization.CultureInfo.InvariantCulture);
        }

        return string.Equals(current, fileValue, StringComparison.Ordinal) ? "Same" : "Changed";
    }

    private async Task<bool> ConfirmImportAsync(string fileName, ParameterImportPreview preview)
    {
        var details = new StringBuilder();
        details.AppendLine($"{fileName} contains {preview.FileEntryCount} entries.");
        details.AppendLine();
        details.AppendLine($"Changes to write and verify: {preview.ChangeCount}");
        details.AppendLine($"Already matching: {preview.UnchangedCount}");
        details.AppendLine($"Skipped: {preview.SkippedCount}");
        details.AppendLine($"Metadata override warnings: {preview.MetadataWarningCount}");
        if (preview.MetadataWarningCount > 0)
        {
            details.AppendLine();
            details.AppendLine("Values outside documented metadata guidance (explicit confirmation will override):");
            foreach (var warning in preview.MetadataWarnings.Take(6)) details.AppendLine($"• {warning.Message}");
            if (preview.MetadataWarningCount > 6) details.AppendLine($"• …and {preview.MetadataWarningCount - 6} more");
        }
        if (preview.SkippedCount > 0)
        {
            details.AppendLine();
            details.AppendLine("First skipped entries:");
            foreach (var item in preview.Skipped.Take(4)) details.AppendLine($"• {item}");
            if (preview.SkippedCount > 4) details.AppendLine($"• …and {preview.SkippedCount - 4} more");
        }

        _plainImportCompletion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _jsonImportCompletion = null;
        _jsonComparisonRows = [];

        this.FindControl<TextBlock>("ParameterImportOverlayTitle")!.Text = UiLanguage.Text("Import parameter values");
        this.FindControl<TextBlock>("ParameterImportOverlaySummary")!.Text = fileName;
        this.FindControl<TextBlock>("ParameterImportOverlayHelp")!.Text = UiLanguage.Text(
            "The selected parameter values will be written to the connected controller and verified after writing.");
        this.FindControl<TextBlock>("ParameterImportDetailsText")!.Text = details.ToString();
        this.FindControl<DataGrid>("ParameterImportCompareGrid")!.IsVisible = false;
        this.FindControl<ScrollViewer>("ParameterImportDetailsScroller")!.IsVisible = true;
        this.FindControl<Button>("ParameterImportApplyButton")!.Content = preview.MetadataWarningCount > 0
            ? $"{UiLanguage.Text("Apply incl. overrides")} ({preview.ChangeCount})"
            : $"{UiLanguage.Text("Apply selected")} ({preview.ChangeCount})";
        this.FindControl<Button>("ParameterImportApplyButton")!.IsEnabled = true;
        this.FindControl<Grid>("ParameterImportOverlay")!.IsVisible = true;

        return await _plainImportCompletion.Task;
    }

    private void ParameterImportCancel_Click(object? sender, RoutedEventArgs e) => CancelParameterImportOverlay();

    private void ParameterImportApply_Click(object? sender, RoutedEventArgs e)
    {
        if (_jsonImportCompletion is { } jsonCompletion)
        {
            var selected = _jsonComparisonRows
                .Where(row => row.Apply)
                .Select(row => new ParameterImportEntry(row.Name, row.FileValue))
                .ToArray();
            _jsonImportCompletion = null;
            jsonCompletion.TrySetResult(selected);
            CloseParameterImportOverlay();
            return;
        }

        if (_plainImportCompletion is { } plainCompletion)
        {
            _plainImportCompletion = null;
            plainCompletion.TrySetResult(true);
            CloseParameterImportOverlay();
        }
    }

    private void ParameterImportOverlay_PointerPressed(object? sender, Avalonia.Input.PointerPressedEventArgs e)
    {
        if (!ReferenceEquals(sender, e.Source)) return;
        CancelParameterImportOverlay();
        e.Handled = true;
    }

    private void CancelParameterImportOverlay()
    {
        var jsonCompletion = _jsonImportCompletion;
        var plainCompletion = _plainImportCompletion;
        _jsonImportCompletion = null;
        _plainImportCompletion = null;
        jsonCompletion?.TrySetResult(null);
        plainCompletion?.TrySetResult(false);
        CloseParameterImportOverlay();
    }

    private void CloseParameterImportOverlay()
    {
        _jsonComparisonRows = [];
        this.FindControl<DataGrid>("ParameterImportCompareGrid")!.ItemsSource = null;
        this.FindControl<Grid>("ParameterImportOverlay")!.IsVisible = false;
    }

    private static IReadOnlyList<ParameterImportEntry> ParseParameterFile(string text, string fileName)
    {
        var trimmed = text.TrimStart();
        if (Path.GetExtension(fileName).Equals(".json", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith('{') || trimmed.StartsWith('['))
            return ParseJsonParameters(text);
        return ParseTextParameters(text);
    }

    private static IReadOnlyList<ParameterImportEntry> ParseJsonParameters(string text)
    {
        using var document = JsonDocument.Parse(text);
        var result = new List<ParameterImportEntry>();
        var root = document.RootElement;

        if (root.ValueKind == JsonValueKind.Array)
        {
            ReadJsonArray(root, result);
            return result;
        }

        if (root.ValueKind != JsonValueKind.Object)
            throw new FormatException("JSON root must be an object or array.");

        if (TryGetProperty(root, "parameters", out var parameters) && parameters.ValueKind == JsonValueKind.Array)
        {
            ReadJsonArray(parameters, result);
            return result;
        }

        foreach (var property in root.EnumerateObject())
        {
            if (property.Name is "format" or "version" or "exportedAt" or "parameterCount") continue;
            var value = JsonValueToText(property.Value);
            if (value is not null) result.Add(new ParameterImportEntry(property.Name, value));
        }
        return result;
    }

    private static void ReadJsonArray(JsonElement array, ICollection<ParameterImportEntry> result)
    {
        foreach (var item in array.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object ||
                !TryGetProperty(item, "name", out var nameElement) ||
                !TryGetProperty(item, "value", out var valueElement)) continue;
            var name = nameElement.ValueKind == JsonValueKind.String ? nameElement.GetString() : null;
            var value = JsonValueToText(valueElement);
            if (!string.IsNullOrWhiteSpace(name) && value is not null)
                result.Add(new ParameterImportEntry(name, value));
        }
    }

    private static bool TryGetProperty(JsonElement element, string name, out JsonElement value)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (!property.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) continue;
            value = property.Value;
            return true;
        }
        value = default;
        return false;
    }

    private static string? JsonValueToText(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString(),
        JsonValueKind.Number => value.GetRawText(),
        JsonValueKind.True => "1",
        JsonValueKind.False => "0",
        _ => null
    };

    private static IReadOnlyList<ParameterImportEntry> ParseTextParameters(string text)
    {
        var result = new List<ParameterImportEntry>();
        foreach (var rawLine in text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#') || line.StartsWith("//", StringComparison.Ordinal)) continue;
            var comment = line.IndexOf('#');
            if (comment >= 0) line = line[..comment].Trim();
            if (line.Length == 0) continue;

            var separator = line.IndexOf(',');
            if (separator < 0) separator = line.IndexOf('=');
            if (separator < 0)
            {
                for (var i = 0; i < line.Length; i++)
                {
                    if (!char.IsWhiteSpace(line[i])) continue;
                    separator = i;
                    break;
                }
            }
            if (separator <= 0 || separator >= line.Length - 1) continue;

            var name = line[..separator].Trim();
            var value = line[(separator + 1)..].Trim();
            if (name.Length > 0 && value.Length > 0) result.Add(new ParameterImportEntry(name, value));
        }
        return result;
    }

    private sealed class ParameterExportFile
    {
        public string Format { get; init; } = "Vektor.ParameterSet";
        public int Version { get; init; } = 1;
        public DateTimeOffset ExportedAt { get; init; }
        public List<ParameterExportValue> Parameters { get; init; } = [];
    }

    private sealed class ParameterExportValue
    {
        public string Name { get; init; } = string.Empty;
        public string Value { get; init; } = string.Empty;
        public string Type { get; init; } = string.Empty;
    }
}
