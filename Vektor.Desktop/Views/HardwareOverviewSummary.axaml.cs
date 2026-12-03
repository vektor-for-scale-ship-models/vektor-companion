using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace Vektor.Desktop.Views;

public sealed partial class HardwareOverviewSummary : UserControl
{
    public HardwareOverviewSummary() => AvaloniaXamlLoader.Load(this);

    public void UpdateCompact(bool narrow)
    {
        var grid = this.FindControl<Grid>("OverviewSummaryGrid");
        if (grid is null || grid.Children.Count < 4 || grid.ColumnDefinitions.Count < 4) return;
        if (narrow)
        {
            grid.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
            grid.ColumnDefinitions[1].Width = new GridLength(1, GridUnitType.Star);
            grid.ColumnDefinitions[2].Width = new GridLength(0);
            grid.ColumnDefinitions[3].Width = new GridLength(0);
        }
        else
        {
            grid.ColumnDefinitions[0].Width = new GridLength(2, GridUnitType.Star);
            grid.ColumnDefinitions[1].Width = new GridLength(1.15, GridUnitType.Star);
            grid.ColumnDefinitions[2].Width = new GridLength(1.2, GridUnitType.Star);
            grid.ColumnDefinitions[3].Width = new GridLength(2, GridUnitType.Star);
        }
        for (var i = 0; i < 4; i++)
        {
            Grid.SetColumn(grid.Children[i], narrow ? i % 2 : i);
            Grid.SetRow(grid.Children[i], narrow ? i / 2 : 0);
        }
    }
}
