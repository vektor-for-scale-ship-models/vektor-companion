using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Vektor.Desktop.Localization;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Views;

public sealed class RouteApplyReviewWindow : Window
{
    private sealed record ReviewRow(string Route, string Previous, string Next);

    public RouteApplyReviewWindow(IReadOnlyList<RouteChangePreview> changes)
    {
        Title = UiLanguage.ResourceText("RoutingReviewChanges");
        Width = 720;
        Height = Math.Clamp(250 + changes.Count * 34, 360, 680);
        MinWidth = 560;
        MinHeight = 320;
        CanResize = true;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        KeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            Close(false);
            e.Handled = true;
        };

        var heading = new TextBlock
        {
            Text = string.Format(UiLanguage.ResourceText("RoutingReviewCount"), changes.Count),
            FontSize = 18,
            FontWeight = FontWeight.SemiBold
        };
        var help = new TextBlock
        {
            Text = UiLanguage.ResourceText("RoutingReviewHelp"),
            TextWrapping = TextWrapping.Wrap
        };

        var table = new DataGrid
        {
            AutoGenerateColumns = false,
            IsReadOnly = true,
            CanUserResizeColumns = true,
            CanUserReorderColumns = false,
            CanUserSortColumns = false,
            MinHeight = 180,
            ItemsSource = changes.Select(change => new ReviewRow($"RT{change.Slot}", change.Previous, change.Next)).ToArray()
        };
        table.Columns.Add(new DataGridTextColumn { Header = UiLanguage.ResourceText("RoutingRouteColumn"), Binding = new Binding(nameof(ReviewRow.Route)), Width = new DataGridLength(90) });
        table.Columns.Add(new DataGridTextColumn { Header = UiLanguage.ResourceText("RoutingCurrentVehicleColumn"), Binding = new Binding(nameof(ReviewRow.Previous)), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        table.Columns.Add(new DataGridTextColumn { Header = UiLanguage.ResourceText("RoutingPendingColumn"), Binding = new Binding(nameof(ReviewRow.Next)), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });

        var cancel = new Button
        {
            Content = UiLanguage.ResourceText("ExitVektorCancel"),
            MinWidth = 90,
            HorizontalContentAlignment = HorizontalAlignment.Center
        };
        cancel.Click += (_, _) => Close(false);
        var apply = new Button
        {
            Content = UiLanguage.ResourceText("RoutingApplyChanges"),
            MinWidth = 120,
            HorizontalContentAlignment = HorizontalAlignment.Center
        };
        apply.Classes.Add("primary");
        apply.Click += (_, _) => Close(true);

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8,
            Children = { cancel, apply }
        };

        Content = new Border
        {
            Padding = new Thickness(18),
            Child = new Grid
            {
                RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto"),
                RowSpacing = 12,
                Children =
                {
                    heading,
                    Place(help, 1),
                    Place(table, 2),
                    Place(actions, 3)
                }
            }
        };
    }

    private static T Place<T>(T control, int row) where T : Control
    {
        Grid.SetRow(control, row);
        return control;
    }
}
