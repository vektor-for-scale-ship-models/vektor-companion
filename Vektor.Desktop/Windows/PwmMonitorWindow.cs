using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Vektor.Desktop.Localization;
using Vektor.Desktop.ViewModels;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.Windows;

/// <summary>
/// Desktop-only modeless view of the Hardware PWM collection. It deliberately shares
/// the existing PwmOutputViewModel instances and never opens or manages a MAVLink link.
/// </summary>
public sealed class PwmMonitorWindow : Window
{
    public PwmMonitorWindow(HardwareViewModel hardware)
    {
        DataContext = hardware;
        Title = UiLanguage.Text("PWM output monitor");
        Width = 680;
        Height = 720;
        MinWidth = 500;
        MinHeight = 380;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FloatingWindowLayout.Attach(this, "PwmMonitor", new ApplicationSettingsStore());
        if (new ApplicationSettingsStore().LoadThemeMode() == "MFD")
            Classes.Add("mfd");

        var summary = new TextBlock
        {
            FontWeight = Avalonia.Media.FontWeight.SemiBold,
            Margin = new Thickness(0, 0, 0, 8)
        };
        summary.Bind(TextBlock.TextProperty, new Binding(nameof(HardwareViewModel.PwmSummary)));

        var grid = new DataGrid
        {
            AutoGenerateColumns = false,
            IsReadOnly = true,
            CanUserSortColumns = false,
            ItemsSource = hardware.PwmOutputs,
            RowHeight = 30,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };

        grid.Columns.Add(new DataGridTextColumn
        {
            Header = "#",
            Binding = new Binding(nameof(PwmOutputViewModel.Number)),
            Width = new DataGridLength(42)
        });
        grid.Columns.Add(new DataGridTextColumn
        {
            Header = UiLanguage.Text("Output"),
            Binding = new Binding(nameof(PwmOutputViewModel.DisplayLabel)),
            Width = new DataGridLength(1, DataGridLengthUnitType.Star)
        });
        grid.Columns.Add(new DataGridTextColumn
        {
            Header = UiLanguage.Text("Value"),
            Binding = new Binding(nameof(PwmOutputViewModel.Value)),
            Width = new DataGridLength(95)
        });
        grid.Columns.Add(new DataGridTemplateColumn
        {
            Header = UiLanguage.Text("Output within range"),
            Width = new DataGridLength(210),
            CellTemplate = new FuncDataTemplate<PwmOutputViewModel>((_, _) =>
            {
                var bar = new ProgressBar
                {
                    Height = 11,
                    Margin = new Thickness(7, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                bar.Bind(ProgressBar.MinimumProperty, new Binding(nameof(PwmOutputViewModel.PulseBarMinimum)));
                bar.Bind(ProgressBar.MaximumProperty, new Binding(nameof(PwmOutputViewModel.PulseBarMaximum)));
                bar.Bind(ProgressBar.ValueProperty, new Binding(nameof(PwmOutputViewModel.PulseBarValue)));
                return bar;
            })
        });
        grid.Columns.Add(new DataGridTextColumn
        {
            Header = UiLanguage.Text("State"),
            Binding = new Binding(nameof(PwmOutputViewModel.State)),
            Width = new DataGridLength(82)
        });

        var root = new Grid
        {
            Margin = new Thickness(10),
            RowDefinitions = new RowDefinitions("Auto,*")
        };
        Grid.SetRow(summary, 0);
        Grid.SetRow(grid, 1);
        root.Children.Add(summary);
        root.Children.Add(grid);
        Content = root;
    }
}
