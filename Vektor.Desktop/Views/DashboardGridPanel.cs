using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Views;

/// <summary>
/// Cell-based dashboard grid. Desktop uses four columns and honours persisted
/// positions. Square widgets are 1x1/2x2; Vessel widgets are 2x1/1x2.
/// </summary>
public sealed class DashboardGridPanel : Panel
{
    public static readonly StyledProperty<double> SpacingProperty =
        AvaloniaProperty.Register<DashboardGridPanel, double>(nameof(Spacing), 12d);
    public static readonly StyledProperty<bool> ShowEditorGridProperty =
        AvaloniaProperty.Register<DashboardGridPanel, bool>(nameof(ShowEditorGrid));
    public static readonly StyledProperty<IBrush?> GuideBrushProperty =
        AvaloniaProperty.Register<DashboardGridPanel, IBrush?>(nameof(GuideBrush));
    public static readonly StyledProperty<IBrush?> HighlightBrushProperty =
        AvaloniaProperty.Register<DashboardGridPanel, IBrush?>(nameof(HighlightBrush));
    public static readonly StyledProperty<double> TargetViewportHeightProperty =
        AvaloniaProperty.Register<DashboardGridPanel, double>(nameof(TargetViewportHeight), 0d);

    private readonly Dictionary<Control, Placement> _placements = [];
    private int _columns = 4;
    private int _rows;
    private double _cellSize = 160;
    private double _gridOffsetX;

    public double Spacing { get => GetValue(SpacingProperty); set => SetValue(SpacingProperty, value); }
    public bool ShowEditorGrid { get => GetValue(ShowEditorGridProperty); set => SetValue(ShowEditorGridProperty, value); }
    public IBrush? GuideBrush { get => GetValue(GuideBrushProperty); set => SetValue(GuideBrushProperty, value); }
    public IBrush? HighlightBrush { get => GetValue(HighlightBrushProperty); set => SetValue(HighlightBrushProperty, value); }
    public double TargetViewportHeight { get => GetValue(TargetViewportHeightProperty); set => SetValue(TargetViewportHeightProperty, value); }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsFinite(availableSize.Width) && availableSize.Width > 0 ? availableSize.Width : 960d;
        _columns = ResolveColumns(width);
        var spacing = Math.Max(0, Spacing);
        _rows = BuildPlacements(_columns);
        if (ShowEditorGrid && _columns == 4) _rows = Math.Max(_rows, 3);
        _cellSize = CalculateCellSize(width, availableSize.Height, _columns, _rows, spacing);
        _gridOffsetX = CalculateGridOffset(width, _columns, _cellSize, spacing);

        foreach (var (child, placement) in _placements)
        {
            var childWidth = _cellSize * placement.WidthSpan + spacing * (placement.WidthSpan - 1);
            var childHeight = _cellSize * placement.HeightSpan + spacing * (placement.HeightSpan - 1);
            child.Measure(new Size(childWidth, childHeight));
        }

        var height = _rows == 0 ? 0 : _rows * _cellSize + Math.Max(0, _rows - 1) * spacing;
        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var width = Math.Max(1, finalSize.Width);
        var spacing = Math.Max(0, Spacing);
        _columns = ResolveColumns(width);
        _rows = BuildPlacements(_columns);
        if (ShowEditorGrid && _columns == 4) _rows = Math.Max(_rows, 3);
        _cellSize = CalculateCellSize(width, finalSize.Height, _columns, _rows, spacing);
        _gridOffsetX = CalculateGridOffset(width, _columns, _cellSize, spacing);

        foreach (var child in Children)
        {
            if (!child.IsVisible || !_placements.TryGetValue(child, out var placement)) continue;
            var childWidth = _cellSize * placement.WidthSpan + spacing * (placement.WidthSpan - 1);
            var childHeight = _cellSize * placement.HeightSpan + spacing * (placement.HeightSpan - 1);
            var x = _gridOffsetX + placement.Column * (_cellSize + spacing);
            var y = placement.Row * (_cellSize + spacing);
            child.Arrange(new Rect(x, y, childWidth, childHeight));
        }
        return finalSize;
    }

    public int EditorRowCount => _rows;
    public int EditorColumnCount => _columns;

    public int PositionAt(Point point)
    {
        var spacing = Math.Max(0, Spacing);
        var step = Math.Max(1, _cellSize + spacing);
        var localX = Math.Max(0, point.X - _gridOffsetX);
        var column = Math.Clamp((int)Math.Floor(localX / step), 0, Math.Max(0, _columns - 1));
        var row = Math.Max(0, (int)Math.Floor(Math.Max(0, point.Y) / step));
        return row * DashboardLayoutModel.Columns + Math.Min(DashboardLayoutModel.Columns - 1, column);
    }

    public int PositionOf(DashboardTileViewModel tile)
    {
        foreach (var (child, placement) in _placements)
            if (child.DataContext is DashboardTileViewModel candidate && candidate.InstanceId == tile.InstanceId)
                return placement.Row * DashboardLayoutModel.Columns + placement.Column;
        return tile.GridPosition;
    }

    public (int WidthSpan, int HeightSpan) SuggestedSize(DashboardTileViewModel tile, Point point)
    {
        foreach (var (child, placement) in _placements)
        {
            if (child.DataContext is not DashboardTileViewModel candidate || candidate.InstanceId != tile.InstanceId) continue;
            var step = Math.Max(1, _cellSize + Math.Max(0, Spacing));
            var originX = _gridOffsetX + placement.Column * step;
            var originY = placement.Row * step;
            var dx = Math.Max(_cellSize, point.X - originX);
            var dy = Math.Max(_cellSize, point.Y - originY);

            if (tile.IsVessel)
                return dx >= dy ? (2, 1) : (1, 2);

            var span = Math.Clamp((int)Math.Ceiling(Math.Max(dx, dy) / step), 1, DashboardLayoutModel.MaxSpan);
            return (span, span);
        }
        return (tile.GridWidthSpan, tile.GridHeightSpan);
    }

    public bool CanPlace(DashboardTileViewModel tile, int position, int widthSpan, int heightSpan)
    {
        widthSpan = Math.Clamp(widthSpan, 1, Math.Min(_columns, DashboardLayoutModel.MaxSpan));
        heightSpan = DashboardLayoutModel.ClampHeight(heightSpan);
        if (_columns == 1) widthSpan = 1;
        position = DashboardLayoutModel.NormalizePosition(position, widthSpan, heightSpan);
        var row = position / DashboardLayoutModel.Columns;
        var column = position % DashboardLayoutModel.Columns;
        var candidate = new Placement(row, column, widthSpan, heightSpan);
        if (candidate.Column + candidate.WidthSpan > _columns) return false;

        foreach (var (child, placement) in _placements)
        {
            if (child.DataContext is DashboardTileViewModel other && other.InstanceId == tile.InstanceId) continue;
            if (!Overlaps(placement, candidate)) continue;
            return false;
        }
        return true;
    }

    public Rect RectAtPosition(int position, int widthSpan, int heightSpan)
    {
        widthSpan = Math.Clamp(widthSpan, 1, Math.Min(_columns, DashboardLayoutModel.MaxSpan));
        heightSpan = DashboardLayoutModel.ClampHeight(heightSpan);
        var row = Math.Max(0, position / DashboardLayoutModel.Columns);
        var column = Math.Clamp(position % DashboardLayoutModel.Columns, 0, Math.Max(0, _columns - widthSpan));
        return CellRect(row, column, widthSpan, heightSpan);
    }

    public Rect RectAtPosition(int position, int span) => RectAtPosition(position, span, span);
    public void SetEditorTarget(int position, int widthSpan, int heightSpan) { }
    public void ClearEditorTarget() { }

    private int BuildPlacements(int columns)
    {
        _placements.Clear();
        var occupied = new HashSet<(int Row, int Column)>();
        var rows = 0;

        foreach (var child in Children)
        {
            if (!child.IsVisible) continue;
            var tile = child.DataContext as DashboardTileViewModel;
            var requestedWidth = tile?.GridWidthSpan ?? 1;
            var requestedHeight = tile?.GridHeightSpan ?? 1;
            var widthSpan = Math.Clamp(requestedWidth, 1, Math.Min(columns, DashboardLayoutModel.MaxSpan));
            var heightSpan = DashboardLayoutModel.ClampHeight(requestedHeight);
            if (columns == 1 && tile?.IsVessel == true && requestedWidth == 2 && requestedHeight == 1)
                heightSpan = 2; // keep the vessel useful on narrow screens

            Placement placement;
            if (columns == DashboardLayoutModel.Columns && tile is not null &&
                TryPreferredPlacement(occupied, tile.GridPosition, widthSpan, heightSpan, out var preferred))
                placement = preferred;
            else
                placement = FindPlacement(occupied, columns, widthSpan, heightSpan);

            _placements[child] = placement;
            MarkOccupied(occupied, placement);
            rows = Math.Max(rows, placement.Row + placement.HeightSpan);
        }
        return rows;
    }

    private Rect CellRect(int row, int column, int widthSpan, int heightSpan)
    {
        var spacing = Math.Max(0, Spacing);
        var width = _cellSize * widthSpan + spacing * (widthSpan - 1);
        var height = _cellSize * heightSpan + spacing * (heightSpan - 1);
        return new Rect(_gridOffsetX + column * (_cellSize + spacing), row * (_cellSize + spacing), width, height);
    }

    private static bool TryPreferredPlacement(HashSet<(int Row, int Column)> occupied, int position,
                                              int widthSpan, int heightSpan, out Placement placement)
    {
        var row = Math.Max(0, position / DashboardLayoutModel.Columns);
        var column = Math.Clamp(position % DashboardLayoutModel.Columns, 0, Math.Max(0, DashboardLayoutModel.Columns - widthSpan));
        placement = new Placement(row, column, widthSpan, heightSpan);
        return IsFree(occupied, placement, DashboardLayoutModel.Columns);
    }

    private static bool IsFree(HashSet<(int Row, int Column)> occupied, Placement placement, int columns)
    {
        if (placement.Column < 0 || placement.Column + placement.WidthSpan > columns) return false;
        for (var r = placement.Row; r < placement.Row + placement.HeightSpan; r++)
        for (var c = placement.Column; c < placement.Column + placement.WidthSpan; c++)
            if (occupied.Contains((r, c))) return false;
        return true;
    }

    private static bool Overlaps(Placement a, Placement b) =>
        a.Row < b.Row + b.HeightSpan && b.Row < a.Row + a.HeightSpan &&
        a.Column < b.Column + b.WidthSpan && b.Column < a.Column + a.WidthSpan;

    private double CalculateCellSize(double width, double availableHeight, int columns, int rows, double spacing)
    {
        var widthCell = Math.Max(44, (width - spacing * (columns - 1)) / Math.Max(1, columns));
        var targetHeight = TargetViewportHeight > 0
            ? TargetViewportHeight
            : double.IsFinite(availableHeight) && availableHeight > 0 ? availableHeight : 0;
        if (targetHeight <= 0 || rows <= 0) return widthCell;
        var heightCell = (targetHeight - spacing * Math.Max(0, rows - 1)) / rows;
        return Math.Max(44, Math.Min(widthCell, heightCell));
    }

    private static double CalculateGridOffset(double width, int columns, double cell, double spacing)
    {
        var used = columns * cell + Math.Max(0, columns - 1) * spacing;
        return Math.Max(0, (width - used) / 2);
    }

    private static int ResolveColumns(double width) => width switch
    {
        >= 760 => 4,
        >= 400 => 2,
        _ => 1
    };

    private static Placement FindPlacement(HashSet<(int Row, int Column)> occupied, int columns, int widthSpan, int heightSpan)
    {
        for (var row = 0; ; row++)
        for (var column = 0; column <= columns - widthSpan; column++)
        {
            var candidate = new Placement(row, column, widthSpan, heightSpan);
            if (IsFree(occupied, candidate, columns)) return candidate;
        }
    }

    private static void MarkOccupied(HashSet<(int Row, int Column)> occupied, Placement placement)
    {
        for (var row = placement.Row; row < placement.Row + placement.HeightSpan; row++)
        for (var column = placement.Column; column < placement.Column + placement.WidthSpan; column++)
            occupied.Add((row, column));
    }

    private readonly record struct Placement(int Row, int Column, int WidthSpan, int HeightSpan);
}
