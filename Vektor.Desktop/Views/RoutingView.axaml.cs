using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Vektor.Desktop.Models;
using Vektor.Desktop.Services;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Views;

public sealed partial class RoutingView : UserControl
{
    internal event Action<int>? SequencerLaneRequested;
    private void OpenSequencerLane(object? sender, Avalonia.Input.TappedEventArgs e)
    {
        if (sender is not Control { DataContext: Vektor.Desktop.ViewModels.Graph.RoutingGraphNodeViewModel node }) return;
        var endpoint = node.Outputs.FirstOrDefault()?.Endpoint;
        if (endpoint != null && endpoint.StartsWith("SEQ", StringComparison.Ordinal) &&
            int.TryParse(endpoint.AsSpan(3, endpoint.IndexOf('.') - 3), out var lane))
            SequencerLaneRequested?.Invoke(lane - 1);
    }
    private const string GridLayoutKey = "Routing.Table";
    private const string GraphLayoutKey = "Routing.Graph";
    private const int MovementThresholdUs = 90;
    private const int MovementLeadUs = 25;

    private readonly ApplicationSettingsStore _settingsStore = new();
    private readonly Dictionary<string, ushort> _movementBaseline = new(StringComparer.OrdinalIgnoreCase);
    private bool _graphLayoutRestored;
    private bool _hasSavedGraphLayout;
    private bool _initialAutoArrangeApplied;
    private bool _mfd;
    private bool _touch;
    private bool _restoringRouterTab;
    private string _preferredRouterTab;
    private RoutingViewModel? _routingModel;
    private ComboBox? _movementSourceCombo;
    private RouteRow? _movementSourceRow;

    public RoutingView()
    {
        AvaloniaXamlLoader.Load(this);
        _mfd = _settingsStore.LoadThemeMode() == "MFD";
        _preferredRouterTab = _settingsStore.LoadRouterSubTab();
        var grid = this.FindControl<DataGrid>("RoutingGrid")!;
        UiLayoutPersistence.RestoreColumns(grid, GridLayoutKey, _settingsStore);
        TableKeyboardNavigation.Attach(grid);

        DataContextChanged += (_, _) =>
        {
            RestoreGraphLayout();
            AttachRoutingModel();
        };
        AttachedToVisualTree += (_, _) =>
        {
            RestoreGraphLayout();
            AttachRoutingModel();
        };
        this.FindControl<TabControl>("RoutingTabs")!.SelectionChanged += RoutingTabs_SelectionChanged;
        SizeChanged += (_, _) => ApplyMfdLayout();
    }

    private void AttachRoutingModel()
    {
        if (_routingModel is not null)
        {
            _routingModel.PropertyChanged -= RoutingModelOnPropertyChanged;
            _routingModel.LiveTelemetryUpdated -= RoutingModelOnLiveTelemetryUpdated;
        }

        _routingModel = DataContext as RoutingViewModel;
        if (_routingModel is not null)
        {
            _routingModel.PropertyChanged += RoutingModelOnPropertyChanged;
            _routingModel.LiveTelemetryUpdated += RoutingModelOnLiveTelemetryUpdated;
        }

        ClearMovementTracking();
        UpdateSlotColumnVisibility();
        RestoreRouterTab();
        UpdateRoutingActionToolbar();
        TryApplyInitialAutoArrange();
    }

    private void RoutingModelOnPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(RoutingViewModel.ShowAllSlots))
            UpdateSlotColumnVisibility();
        else if (e.PropertyName == nameof(RoutingViewModel.ExperienceMode) && _routingModel?.IsAdvancedMode != true)
            ClearMovementTracking();
        else if (e.PropertyName == nameof(RoutingViewModel.HasVehicleSnapshot))
        {
            RestoreRouterTab();
            UpdateRoutingActionToolbar();
            TryApplyInitialAutoArrange();
        }
    }

    private void RoutingModelOnLiveTelemetryUpdated(object? sender, EventArgs e)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(EvaluateMovementSelection);
            return;
        }

        EvaluateMovementSelection();
    }

    private void UpdateSlotColumnVisibility()
    {
        var grid = this.FindControl<DataGrid>("RoutingGrid");
        if (grid is null) return;
        var slot = grid.Columns.FirstOrDefault(column => string.Equals(column.Tag?.ToString(), "Slot", StringComparison.Ordinal));
        if (slot is not null) slot.IsVisible = _routingModel?.ShowAllSlots == true;
    }

    public void UpdateMfdLayout(bool mfd)
    {
        _mfd = mfd;
        ApplyMfdLayout();
    }

    public void UpdateTouchLayout(bool touch)
    {
        _touch = touch;
        ApplyMfdLayout();
    }

    private void ApplyMfdLayout()
    {
        var mobile = (_mfd || _touch) && Bounds.Width < 700;
        var graphTab = this.FindControl<TabItem>("GraphTab")!;
        graphTab.IsVisible = !mobile;
        if (mobile && graphTab.IsSelected)
            SelectFallbackRouterTab();
        else
            RestoreRouterTab();
        UpdateRoutingActionToolbar();
    }

    private void RoutingTabs_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        UpdateRoutingActionToolbar();
        if (_restoringRouterTab) return;
        var key = CurrentRouterTabKey();
        if (key is null) return;
        _preferredRouterTab = key;
        _settingsStore.SaveRouterSubTab(key);
    }

    private string? CurrentRouterTabKey()
    {
        if (this.FindControl<TabItem>("RoutingTableTab")?.IsSelected == true) return "Table";
        if (this.FindControl<TabItem>("GraphTab")?.IsSelected == true) return "Graph";
        return null;
    }

    private void RestoreRouterTab()
    {
        var tabs = this.FindControl<TabControl>("RoutingTabs");
        var table = this.FindControl<TabItem>("RoutingTableTab");
        var graph = this.FindControl<TabItem>("GraphTab");
        if (tabs is null || table is null || graph is null || _routingModel is null) return;

        var target = _preferredRouterTab == "Graph" && graph.IsVisible ? graph : table;
        if (ReferenceEquals(tabs.SelectedItem, target)) return;

        _restoringRouterTab = true;
        try { tabs.SelectedItem = target; }
        finally { _restoringRouterTab = false; }
    }

    private void SelectFallbackRouterTab()
    {
        var tabs = this.FindControl<TabControl>("RoutingTabs");
        var table = this.FindControl<TabItem>("RoutingTableTab");
        if (tabs is null || table is null || _routingModel?.HasVehicleSnapshot != true) return;
        _restoringRouterTab = true;
        try { tabs.SelectedItem = table; }
        finally { _restoringRouterTab = false; }
    }

    private void UpdateRoutingActionToolbar()
    {
        var toolbar = this.FindControl<Border>("RoutingActionToolbar");
        var headerSummary = this.FindControl<TextBlock>("RoutingHeaderSummary");
        if (toolbar is not null) toolbar.IsVisible = _routingModel?.HasVehicleSnapshot == true;
        if (headerSummary is not null) headerSummary.IsVisible = _routingModel?.HasVehicleSnapshot == true;
    }

    public void SaveUiLayout()
    {
        UiLayoutPersistence.SaveColumns(this.FindControl<DataGrid>("RoutingGrid")!, GridLayoutKey, _settingsStore);
        if (DataContext is not RoutingViewModel model) return;

        _settingsStore.SaveGraphLayout(
            GraphLayoutKey,
            model.Graph.Nodes.ToDictionary(
                node => node.Title,
                node => new ApplicationSettingsStore.StoredPoint { X = node.Location.X, Y = node.Location.Y },
                StringComparer.OrdinalIgnoreCase));
    }

    private void RestoreGraphLayout()
    {
        if (_graphLayoutRestored || DataContext is not RoutingViewModel model) return;
        var saved = _settingsStore.LoadGraphLayout(GraphLayoutKey);
        _hasSavedGraphLayout = saved.Count > 0;
        foreach (var node in model.Graph.Nodes)
        {
            if (saved.TryGetValue(node.Title, out var point))
                node.Location = new Point(point.X, point.Y);
        }
        _graphLayoutRestored = true;
        TryApplyInitialAutoArrange();
    }

    private void TryApplyInitialAutoArrange()
    {
        if (_initialAutoArrangeApplied || _hasSavedGraphLayout || _routingModel?.HasVehicleSnapshot != true) return;
        _initialAutoArrangeApplied = true;
        Dispatcher.UIThread.Post(() => _routingModel?.Graph.AutoArrange());
    }

    private void AddRoute_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not RoutingViewModel viewModel) return;
        var row = viewModel.AddRoute();
        if (row is null) return;
        SelectRoute(row);
    }

    private void SourceComboBox_DropDownOpened(object? sender, EventArgs e)
    {
        ClearMovementTracking();
        if (_routingModel?.IsAdvancedMode != true || sender is not ComboBox { DataContext: RouteRow row } combo)
            return;

        _movementSourceCombo = combo;
        _movementSourceRow = row;

        foreach (var option in row.SourceOptions)
        {
            if (!option.IsAvailable || !option.Name.StartsWith("RC", StringComparison.OrdinalIgnoreCase))
                continue;
            if (_routingModel.TryGetEndpointLiveTelemetry(option.Name, out var value, out _, out _))
                _movementBaseline[option.Name] = value;
        }
    }

    private void SourceComboBox_DropDownClosed(object? sender, EventArgs e)
    {
        if (ReferenceEquals(sender, _movementSourceCombo))
            ClearMovementTracking();
    }

    private void EvaluateMovementSelection()
    {
        if (_routingModel?.IsAdvancedMode != true
            || _movementSourceCombo is null
            || _movementSourceRow is null
            || !_movementSourceCombo.IsDropDownOpen
            || _movementBaseline.Count == 0)
            return;

        RouteEndpointOption? best = null;
        var bestDelta = 0;
        var secondDelta = 0;

        foreach (var option in _movementSourceRow.SourceOptions)
        {
            if (!option.IsAvailable
                || !_movementBaseline.TryGetValue(option.Name, out var baseline)
                || !_routingModel.TryGetEndpointLiveTelemetry(option.Name, out var current, out _, out _))
                continue;

            var delta = Math.Abs((int)current - baseline);
            if (delta > bestDelta)
            {
                secondDelta = bestDelta;
                bestDelta = delta;
                best = option;
            }
            else if (delta > secondDelta)
            {
                secondDelta = delta;
            }
        }

        if (best is null || bestDelta < MovementThresholdUs || bestDelta - secondDelta < MovementLeadUs)
            return;

        var combo = _movementSourceCombo;
        var row = _movementSourceRow;
        ClearMovementTracking();
        row.SelectedSource = best;
        combo.SelectedItem = best;
        combo.IsDropDownOpen = false;
    }

    private void ClearMovementTracking()
    {
        _movementSourceCombo = null;
        _movementSourceRow = null;
        _movementBaseline.Clear();
    }

    public void OpenFunctionDraft(int number)
    {
        var row = _routingModel?.PrepareFunctionInputRow(number);
        var tabs = this.FindControl<TabControl>("RoutingTabs");
        var table = this.FindControl<TabItem>("RoutingTableTab");
        if (tabs is not null && table is not null) tabs.SelectedItem = table;
        if (row is not null && _routingModel?.HasVehicleSnapshot == true)
            Avalonia.Threading.Dispatcher.UIThread.Post(() => SelectRoute(row),
                Avalonia.Threading.DispatcherPriority.Loaded);
    }

    public void OpenPendingRoute(int slot)
    {
        if (DataContext is not RoutingViewModel model) return;
        var row = model.Routes.FirstOrDefault(row => row.Slot == slot);
        if (row is null) return;
        this.FindControl<TabControl>("RoutingTabs")!.SelectedItem = this.FindControl<TabItem>("RoutingTableTab");
        SelectRoute(row);
    }

    private void SelectRoute(RouteRow row)
    {
        var grid = this.FindControl<DataGrid>("RoutingGrid")!;
        grid.SelectedItem = row;
        grid.ScrollIntoView(row, null);
    }

    private void ResetLayout_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is RoutingViewModel viewModel) viewModel.ResetGraphLayout();
    }

    private async void Reload_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is RoutingViewModel viewModel) await viewModel.ReloadFromVehicleAsync();
    }

    private void Revert_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is RoutingViewModel viewModel) viewModel.Revert();
    }

    private void Apply_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not RoutingViewModel viewModel) return;
        var changes = viewModel.GetModifiedPreviews();
        if (changes.Count == 0) return;

        var overlay = this.FindControl<Border>("RouteApplyOverlay");
        var grid = this.FindControl<DataGrid>("RouteApplyReviewGrid");
        var title = this.FindControl<TextBlock>("RouteApplyReviewTitle");
        if (overlay is null || grid is null || title is null) return;

        title.Text = $"Review {changes.Count} pending route change{(changes.Count == 1 ? string.Empty : "s")}";
        grid.ItemsSource = changes;
        overlay.IsVisible = true;
    }

    private void CancelRouteApply_Click(object? sender, RoutedEventArgs e) => CloseRouteApplyOverlay();

    private async void ConfirmRouteApply_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not RoutingViewModel viewModel)
        {
            CloseRouteApplyOverlay();
            return;
        }
        CloseRouteApplyOverlay();
        await viewModel.ApplyChangesAsync();
    }

    private void CloseRouteApplyOverlay()
    {
        var overlay = this.FindControl<Border>("RouteApplyOverlay");
        var grid = this.FindControl<DataGrid>("RouteApplyReviewGrid");
        if (grid is not null) grid.ItemsSource = null;
        if (overlay is not null) overlay.IsVisible = false;
    }
}
