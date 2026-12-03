namespace Vektor.Desktop.ViewModels;

/// <summary>
/// Placement rules for the four-column dashboard. Widgets are either square
/// 1x1/2x2, or the dedicated vessel widget which is 2x1/1x2.
/// Normal editing never displaces neighbours implicitly.
/// </summary>
public static class DashboardLayoutModel
{
    public const int Columns = 4;
    public const int MaxSpan = 2;

    public static int ClampSpan(int span) => Math.Clamp(span, 1, MaxSpan);
    public static int ClampWidth(int width) => Math.Clamp(width, 1, MaxSpan);
    public static int ClampHeight(int height) => Math.Clamp(height, 1, MaxSpan);

    public static int NormalizePosition(int position, int span) => NormalizePosition(position, span, span);

    public static int NormalizePosition(int position, int widthSpan, int heightSpan)
    {
        widthSpan = ClampWidth(widthSpan);
        var safe = Math.Max(0, position);
        var row = safe / Columns;
        var column = Math.Min(safe % Columns, Columns - widthSpan);
        return row * Columns + column;
    }

    public static HashSet<(int Row, int Column)> BuildOccupancy(
        IEnumerable<DashboardTileSettingsViewModel> tiles,
        DashboardTileSettingsViewModel? except = null)
    {
        var occupied = new HashSet<(int Row, int Column)>();
        foreach (var tile in tiles.Where(tile => tile.IsVisible && !ReferenceEquals(tile, except)))
            Mark(occupied, NormalizePosition(tile.Position, tile.GridWidthSpan, tile.GridHeightSpan), tile.GridWidthSpan, tile.GridHeightSpan);
        return occupied;
    }

    public static bool CanPlace(HashSet<(int Row, int Column)> occupied, int position, int span) =>
        CanPlace(occupied, position, span, span);

    public static bool CanPlace(HashSet<(int Row, int Column)> occupied, int position, int widthSpan, int heightSpan)
    {
        widthSpan = ClampWidth(widthSpan);
        heightSpan = ClampHeight(heightSpan);
        position = NormalizePosition(position, widthSpan, heightSpan);
        var row = position / Columns;
        var column = position % Columns;
        for (var r = row; r < row + heightSpan; r++)
        for (var c = column; c < column + widthSpan; c++)
            if (occupied.Contains((r, c))) return false;
        return true;
    }

    public static bool CanPlace(
        IEnumerable<DashboardTileSettingsViewModel> tiles,
        DashboardTileSettingsViewModel tile,
        int position,
        int span) => CanPlace(tiles, tile, position, span, span);

    public static bool CanPlace(
        IEnumerable<DashboardTileSettingsViewModel> tiles,
        DashboardTileSettingsViewModel tile,
        int position,
        int widthSpan,
        int heightSpan) => CanPlace(BuildOccupancy(tiles, tile), position, widthSpan, heightSpan);

    public static int FindFirstFree(int span, HashSet<(int Row, int Column)> occupied, int startPosition = 0) =>
        FindFirstFree(span, span, occupied, startPosition);

    public static int FindFirstFree(int widthSpan, int heightSpan, HashSet<(int Row, int Column)> occupied, int startPosition = 0)
    {
        widthSpan = ClampWidth(widthSpan);
        heightSpan = ClampHeight(heightSpan);
        var firstRow = Math.Max(0, startPosition / Columns);
        for (var row = firstRow; ; row++)
        {
            for (var column = 0; column <= Columns - widthSpan; column++)
            {
                var position = row * Columns + column;
                if (CanPlace(occupied, position, widthSpan, heightSpan)) return position;
            }
        }
    }

    public static void Mark(HashSet<(int Row, int Column)> occupied, int position, int span) => Mark(occupied, position, span, span);

    public static void Mark(HashSet<(int Row, int Column)> occupied, int position, int widthSpan, int heightSpan)
    {
        widthSpan = ClampWidth(widthSpan);
        heightSpan = ClampHeight(heightSpan);
        position = NormalizePosition(position, widthSpan, heightSpan);
        var row = position / Columns;
        var column = position % Columns;
        for (var r = row; r < row + heightSpan; r++)
        for (var c = column; c < column + widthSpan; c++)
            occupied.Add((r, c));
    }

    public static void Repair(IEnumerable<DashboardTileSettingsViewModel> tiles)
    {
        var occupied = new HashSet<(int Row, int Column)>();
        foreach (var tile in tiles.Where(tile => tile.IsVisible).OrderBy(tile => tile.Order))
        {
            var preferred = NormalizePosition(tile.Position, tile.GridWidthSpan, tile.GridHeightSpan);
            if (!CanPlace(occupied, preferred, tile.GridWidthSpan, tile.GridHeightSpan))
                preferred = FindFirstFree(tile.GridWidthSpan, tile.GridHeightSpan, occupied, 0);
            tile.Position = preferred;
            Mark(occupied, preferred, tile.GridWidthSpan, tile.GridHeightSpan);
        }
    }
}
