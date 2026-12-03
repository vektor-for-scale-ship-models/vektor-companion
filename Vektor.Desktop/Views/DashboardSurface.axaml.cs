using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.VisualTree;
using Avalonia.Threading;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Views;

public sealed partial class DashboardSurface : UserControl
{
    public static readonly StyledProperty<bool> IsPreviewProperty =
        AvaloniaProperty.Register<DashboardSurface, bool>(nameof(IsPreview));

    public static readonly StyledProperty<bool> ShowDeviceBoundariesProperty =
        AvaloniaProperty.Register<DashboardSurface, bool>(nameof(ShowDeviceBoundaries));

    public static readonly StyledProperty<double> TargetViewportHeightProperty =
        AvaloniaProperty.Register<DashboardSurface, double>(nameof(TargetViewportHeight), 0d);

    private DashboardViewModel? _model;
    private SettingsViewModel? _settingsModel;
    private Border? _selectedPreviewBorder;
    private DashboardTileViewModel? _selectedPreviewTile;
    private Border? _dragBorder;
    private Control? _dragCaptureControl;
    private DashboardTileViewModel? _dragTile;
    private Point _dragStart;
    private int _dragOriginPosition = -1;
    private bool _dragging;
    private bool _editorTargetValid;

    private Control? _resizeHandle;
    private DashboardTileViewModel? _resizeTile;
    private int _resizeWidthSpan;
    private int _resizeHeightSpan;

    public DashboardSurface()
    {
        AvaloniaXamlLoader.Load(this);
        DataContextChanged += (_, _) => AttachModel();
        SizeChanged += (_, _) =>
        {
            if (IsPreview) Dispatcher.UIThread.Post(RefreshEditorGridGuides);
        };
        AttachedToVisualTree += (_, _) =>
        {
            AttachModel();
            AttachSettingsModel();
        };
    }

    public bool IsPreview
    {
        get => GetValue(IsPreviewProperty);
        set => SetValue(IsPreviewProperty, value);
    }

    public bool ShowDeviceBoundaries
    {
        get => GetValue(ShowDeviceBoundariesProperty);
        set => SetValue(ShowDeviceBoundariesProperty, value);
    }

    public double TargetViewportHeight
    {
        get => GetValue(TargetViewportHeightProperty);
        set
        {
            if (Math.Abs(GetValue(TargetViewportHeightProperty) - value) < 0.5) return;
            SetValue(TargetViewportHeightProperty, value);
            Dispatcher.UIThread.Post(InvalidateDashboardGrid);
        }
    }

    private void AttachModel()
    {
        if (_model is not null) _model.PropertyChanged -= ModelOnPropertyChanged;
        _model = DataContext as DashboardViewModel;
        if (_model is not null) _model.PropertyChanged += ModelOnPropertyChanged;
        InvalidateDashboardGrid();
        Dispatcher.UIThread.Post(InvalidateDashboardGrid);
    }


    private void AttachSettingsModel()
    {
        if (_settingsModel is not null) _settingsModel.PropertyChanged -= SettingsModelOnPropertyChanged;
        _settingsModel = FindSettingsModel();
        if (_settingsModel is not null) _settingsModel.PropertyChanged += SettingsModelOnPropertyChanged;
    }

    private void SettingsModelOnPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SettingsViewModel.SelectedDashboardTile))
            Dispatcher.UIThread.Post(RefreshResizeHandle);
    }

    private void ModelOnPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(DashboardViewModel.LayoutVersion) or nameof(DashboardViewModel.TileSpacing))
        {
            InvalidateDashboardGrid();
            if (IsPreview) Dispatcher.UIThread.Post(RefreshResizeHandle);
        }
    }

    private void InvalidateDashboardGrid()
    {
        foreach (var panel in this.GetVisualDescendants().OfType<DashboardGridPanel>())
        {
            panel.ShowEditorGrid = IsPreview;
            panel.TargetViewportHeight = IsPreview ? 0 : TargetViewportHeight;
            panel.InvalidateMeasure();
            panel.InvalidateArrange();
            panel.InvalidateVisual();
        }
        if (IsPreview)
        {
            Dispatcher.UIThread.Post(RefreshEditorGridGuides);
            Dispatcher.UIThread.Post(RefreshResizeHandle);
        }
    }

    private void RefreshEditorGridGuides()
    {
        var guides = this.FindControl<Canvas>("DashboardEditorGridGuides");
        if (guides is null) return;
        guides.Children.Clear();
        if (!IsPreview) return;

        var panel = FindGridPanel();
        if (panel is null || panel.EditorColumnCount != 4) return;
        var rows = Math.Max(3, panel.EditorRowCount);
        for (var row = 0; row < rows; row++)
        for (var column = 0; column < 4; column++)
        {
            var rect = panel.RectAtPosition(row * 4 + column, 1);
            var origin = panel.TranslatePoint(new Point(rect.X, rect.Y), this);
            if (origin is null) continue;
            var guide = new Border
            {
                Width = Math.Max(0, rect.Width),
                Height = Math.Max(0, rect.Height),
                BorderBrush = panel.GuideBrush,
                BorderThickness = new Thickness(1),
                Opacity = 0.55,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(guide, origin.Value.X);
            Canvas.SetTop(guide, origin.Value.Y);
            guides.Children.Add(guide);
        }
    }

    private void DashboardTile_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var point = e.GetCurrentPoint(this);
        var primary = point.Properties.IsLeftButtonPressed || e.Pointer.Type is PointerType.Touch or PointerType.Pen;
        if (!primary || sender is not Border { DataContext: DashboardTileViewModel tile } border) return;

        if (IsPreview)
        {
            SelectPreviewTile(tile, border);
            var panel = FindGridPanel();
            if (panel is not null)
                BeginPreviewDrag(tile, border, border, e.GetPosition(panel), panel, startImmediately: false, e.Pointer);
        }
        else
        {
            this.GetVisualAncestors().OfType<MainView>().FirstOrDefault()?.OpenDashboardTile(tile.Id);
        }

        e.Handled = true;
    }

    private void DashboardTile_PointerMoved(object? sender, PointerEventArgs e)
    {
        if (!IsPreview || _resizeTile is not null) return;
        UpdatePreviewDrag(e, e.Pointer.Type is PointerType.Touch or PointerType.Pen ? 36d : 144d);
    }

    private void DashboardTile_PointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!IsPreview || _dragTile is null || _resizeTile is not null) return;
        CompletePreviewDrag(e, commit: true);
    }

    private void DashboardTile_PointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (!IsPreview || _dragTile is null || _resizeTile is not null) return;
        CancelPreviewDrag();
    }

    private void DashboardDragHandle_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!IsPreview || _selectedPreviewTile is null || sender is not Control handle) return;
        var point = e.GetCurrentPoint(this);
        var primary = point.Properties.IsLeftButtonPressed || e.Pointer.Type is PointerType.Touch or PointerType.Pen;
        if (!primary) return;
        var panel = FindGridPanel();
        if (panel is null) return;

        var border = FindTileBorder(_selectedPreviewTile);
        if (border is null) return;
        BeginPreviewDrag(_selectedPreviewTile, border, handle, e.GetPosition(panel), panel, startImmediately: true, e.Pointer);
        e.Handled = true;
    }

    private void DashboardDragHandle_PointerMoved(object? sender, PointerEventArgs e)
    {
        if (!IsPreview || _resizeTile is not null) return;
        UpdatePreviewDrag(e, 0d);
    }

    private void DashboardDragHandle_PointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!IsPreview || _dragTile is null || _resizeTile is not null) return;
        CompletePreviewDrag(e, commit: true);
    }

    private void DashboardDragHandle_PointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (!IsPreview || _dragTile is null || _resizeTile is not null) return;
        CancelPreviewDrag();
    }

    private void BeginPreviewDrag(DashboardTileViewModel tile, Border border, Control captureControl, Point start,
                                  DashboardGridPanel panel, bool startImmediately, IPointer pointer)
    {
        _dragTile = tile;
        _dragBorder = border;
        _dragCaptureControl = captureControl;
        _dragStart = start;
        _dragOriginPosition = panel.PositionOf(tile);
        _dragging = startImmediately;
        pointer.Capture(captureControl);
        if (!startImmediately) return;

        border.Classes.Add("preview-dragging");
        ShowEditorTarget(panel, _dragOriginPosition, tile.GridWidthSpan, tile.GridHeightSpan, true);
    }

    private void UpdatePreviewDrag(PointerEventArgs e, double thresholdSquared)
    {
        if (_dragTile is null || _dragBorder is null) return;
        var panel = FindGridPanel();
        if (panel is null) return;
        var position = e.GetPosition(panel);
        var dx = position.X - _dragStart.X;
        var dy = position.Y - _dragStart.Y;
        if (!_dragging && (dx * dx) + (dy * dy) < thresholdSquared) return;
        if (!_dragging)
        {
            _dragging = true;
            _dragBorder.Classes.Add("preview-dragging");
        }

        var targetPosition = panel.PositionAt(position);
        var valid = panel.CanPlace(_dragTile, targetPosition, _dragTile.GridWidthSpan, _dragTile.GridHeightSpan);
        ShowEditorTarget(panel, targetPosition, _dragTile.GridWidthSpan, _dragTile.GridHeightSpan, valid);
        e.Handled = true;
    }

    private void CompletePreviewDrag(PointerEventArgs e, bool commit)
    {
        if (_dragTile is null) return;
        var dragged = _dragTile;
        var wasDragging = _dragging;
        var panel = FindGridPanel();
        var position = -1;
        if (commit && wasDragging && panel is not null && _editorTargetValid)
            position = panel.PositionAt(e.GetPosition(panel));

        var originPosition = _dragOriginPosition;
        _dragBorder?.Classes.Remove("preview-dragging");
        HideEditorTarget(panel);
        e.Pointer.Capture(null);
        ResetPreviewDragState();

        if (commit && wasDragging && position >= 0 && position != originPosition &&
            FindSettingsModel() is { IsEditingDashboardLayout: true } settings)
        {
            var sourceSetting = settings.DashboardTiles.FirstOrDefault(item => item.InstanceId == dragged.InstanceId);
            if (sourceSetting is not null) settings.PlaceDashboardTileAt(sourceSetting, position);
        }
        e.Handled = true;
    }

    private void CancelPreviewDrag()
    {
        _dragBorder?.Classes.Remove("preview-dragging");
        HideEditorTarget(FindGridPanel());
        ResetPreviewDragState();
    }

    private void ResetPreviewDragState()
    {
        _dragTile = null;
        _dragBorder = null;
        _dragCaptureControl = null;
        _dragOriginPosition = -1;
        _dragging = false;
    }

    private void DashboardResize_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!IsPreview || _selectedPreviewTile is null || sender is not Control handle) return;
        var point = e.GetCurrentPoint(this);
        var primary = point.Properties.IsLeftButtonPressed || e.Pointer.Type is PointerType.Touch or PointerType.Pen;
        if (!primary) return;

        _resizeTile = _selectedPreviewTile;
        _resizeHandle = handle;
        _resizeWidthSpan = _resizeTile.GridWidthSpan;
        _resizeHeightSpan = _resizeTile.GridHeightSpan;
        _dragTile = null;
        _dragBorder = null;
        _dragCaptureControl = null;
        _dragging = false;
        e.Pointer.Capture(handle);

        var panel = FindGridPanel();
        if (panel is not null) ShowEditorTarget(panel, panel.PositionOf(_resizeTile), _resizeWidthSpan, _resizeHeightSpan, true);
        e.Handled = true;
    }

    private void DashboardResize_PointerMoved(object? sender, PointerEventArgs e)
    {
        if (!IsPreview || _resizeTile is null || _resizeHandle is null) return;
        var panel = FindGridPanel();
        if (panel is null) return;
        var suggested = panel.SuggestedSize(_resizeTile, e.GetPosition(panel));
        _resizeWidthSpan = suggested.WidthSpan;
        _resizeHeightSpan = suggested.HeightSpan;
        var position = panel.PositionOf(_resizeTile);
        var valid = panel.CanPlace(_resizeTile, position, _resizeWidthSpan, _resizeHeightSpan);
        ShowEditorTarget(panel, position, _resizeWidthSpan, _resizeHeightSpan, valid);
        e.Handled = true;
    }

    private void DashboardResize_PointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!IsPreview || _resizeTile is null) return;
        var tile = _resizeTile;
        var widthSpan = _resizeWidthSpan;
        var heightSpan = _resizeHeightSpan;
        var panel = FindGridPanel();
        var targetValid = _editorTargetValid;
        HideEditorTarget(panel);
        e.Pointer.Capture(null);
        _resizeTile = null;
        _resizeHandle = null;

        if (targetValid && FindSettingsModel() is { IsEditingDashboardLayout: true } settings)
        {
            var sourceSetting = settings.DashboardTiles.FirstOrDefault(item => item.InstanceId == tile.InstanceId);
            if (sourceSetting is not null) settings.ResizeDashboardTile(sourceSetting, widthSpan, heightSpan);
        }
        e.Handled = true;
    }

    private void ShowEditorTarget(DashboardGridPanel panel, int position, int widthSpan, int heightSpan, bool valid)
    {
        _editorTargetValid = valid;
        panel.SetEditorTarget(position, widthSpan, heightSpan);
        var overlay = this.FindControl<Border>("DashboardEditorTarget");
        if (overlay is null) return;
        var rect = panel.RectAtPosition(position, widthSpan, heightSpan);
        var origin = panel.TranslatePoint(new Point(rect.X, rect.Y), this);
        if (origin is null) return;
        Canvas.SetLeft(overlay, origin.Value.X);
        Canvas.SetTop(overlay, origin.Value.Y);
        overlay.Width = rect.Width;
        overlay.Height = rect.Height;
        overlay.BorderBrush = valid ? panel.HighlightBrush : Brushes.OrangeRed;
        overlay.Background = valid ? new SolidColorBrush(Color.FromArgb(28, 0, 255, 180)) : new SolidColorBrush(Color.FromArgb(34, 255, 69, 0));
        overlay.IsVisible = true;
    }

    private void HideEditorTarget(DashboardGridPanel? panel)
    {
        _editorTargetValid = false;
        panel?.ClearEditorTarget();
        var overlay = this.FindControl<Border>("DashboardEditorTarget");
        if (overlay is not null) overlay.IsVisible = false;
    }

    private void SelectPreviewTile(DashboardTileViewModel tile, Border border)
    {
        if (_selectedPreviewBorder is not null) _selectedPreviewBorder.Classes.Remove("preview-selected");
        border.Classes.Add("preview-selected");
        _selectedPreviewBorder = border;
        _selectedPreviewTile = tile;
        if (FindSettingsModel() is { } settings)
            settings.SelectedDashboardTile = settings.DashboardTiles.FirstOrDefault(item => item.InstanceId == tile.InstanceId);
        RefreshResizeHandle();
    }

    private void RefreshResizeHandle()
    {
        var handle = this.FindControl<Border>("DashboardEditorResizeHandle");
        var dragHandle = this.FindControl<Border>("DashboardEditorDragHandle");
        if (handle is null) return;
        if (dragHandle is not null) dragHandle.IsVisible = false;
        if (!IsPreview || _model is null)
        {
            handle.IsVisible = false;
            return;
        }

        var selectedInstance = FindSettingsModel()?.SelectedDashboardTile?.InstanceId
                               ?? _selectedPreviewTile?.InstanceId;
        if (string.IsNullOrWhiteSpace(selectedInstance))
        {
            handle.IsVisible = false;
            return;
        }

        var liveTile = _model.Tiles.FirstOrDefault(tile => tile.InstanceId == selectedInstance);
        var panel = FindGridPanel();
        if (liveTile is null || panel is null)
        {
            _selectedPreviewTile = null;
            handle.IsVisible = false;
            return;
        }

        _selectedPreviewTile = liveTile;
        var liveBorder = FindTileBorder(liveTile);
        if (liveBorder is not null && !ReferenceEquals(liveBorder, _selectedPreviewBorder))
        {
            _selectedPreviewBorder?.Classes.Remove("preview-selected");
            liveBorder.Classes.Add("preview-selected");
            _selectedPreviewBorder = liveBorder;
        }

        var position = panel.PositionOf(liveTile);
        var rect = panel.RectAtPosition(position, liveTile.GridWidthSpan, liveTile.GridHeightSpan);
        var origin = panel.TranslatePoint(new Point(rect.X, rect.Y), this);
        if (origin is null)
        {
            handle.IsVisible = false;
            return;
        }

        Canvas.SetLeft(handle, origin.Value.X + Math.Max(0, rect.Width - handle.Width));
        Canvas.SetTop(handle, origin.Value.Y + Math.Max(0, rect.Height - handle.Height));
        handle.IsVisible = true;

        if (dragHandle is not null)
        {
            Canvas.SetLeft(dragHandle, origin.Value.X);
            Canvas.SetTop(dragHandle, origin.Value.Y);
            dragHandle.IsVisible = true;
        }
    }

    private Border? FindTileBorder(DashboardTileViewModel tile) =>
        this.GetVisualDescendants().OfType<Border>().FirstOrDefault(border =>
            border.Classes.Contains("dashboard-tile") &&
            border.DataContext is DashboardTileViewModel candidate &&
            candidate.InstanceId == tile.InstanceId);

    private DashboardGridPanel? FindGridPanel() =>
        this.GetVisualDescendants().OfType<DashboardGridPanel>().FirstOrDefault();

    private SettingsViewModel? FindSettingsModel() =>
        this.GetVisualAncestors().OfType<SettingsView>().FirstOrDefault()?.DataContext as SettingsViewModel;
}
