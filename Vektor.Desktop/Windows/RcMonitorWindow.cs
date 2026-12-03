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
/// Desktop-only modeless view of the Hardware RC collection. This window owns no
/// transport, parser, timer, or MAVLink subscription; it only observes the exact
/// HardwareViewModel instance already owned by MainWindowViewModel.
/// </summary>
public sealed class RcMonitorWindow : Window
{
    public RcMonitorWindow(HardwareViewModel hardware)
    {
        DataContext = hardware;
        Title = UiLanguage.Text("RC monitor");
        Width = 610;
        Height = 650;
        MinWidth = 460;
        MinHeight = 360;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FloatingWindowLayout.Attach(this, "RcMonitor", new ApplicationSettingsStore());
        if (new ApplicationSettingsStore().LoadThemeMode() == "MFD")
            Classes.Add("mfd");

        var summary = new TextBlock
        {
            FontWeight = Avalonia.Media.FontWeight.SemiBold,
            Margin = new Thickness(0, 0, 0, 8)
        };
        summary.Bind(TextBlock.TextProperty, new Binding(nameof(HardwareViewModel.RcSummary)));

        var grid = new DataGrid
        {
            AutoGenerateColumns = false,
            IsReadOnly = true,
            CanUserSortColumns = false,
            ItemsSource = hardware.RcChannels,
            RowHeight = 30,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };

        grid.Columns.Add(new DataGridTextColumn
        {
            Header = "#",
            Binding = new Binding(nameof(HardwareChannelViewModel.Number)),
            Width = new DataGridLength(42)
        });
        grid.Columns.Add(new DataGridTextColumn
        {
            Header = UiLanguage.Text("Channel"),
            Binding = new Binding(nameof(HardwareChannelViewModel.DisplayLabel)),
            Width = new DataGridLength(1, DataGridLengthUnitType.Star)
        });
        grid.Columns.Add(new DataGridTextColumn
        {
            Header = UiLanguage.Text("Value"),
            Binding = new Binding(nameof(HardwareChannelViewModel.Value)),
            Width = new DataGridLength(95)
        });
        grid.Columns.Add(new DataGridTemplateColumn
        {
            Header = "1000–2000 µs",
            Width = new DataGridLength(185),
            CellTemplate = new FuncDataTemplate<HardwareChannelViewModel>((_, _) =>
            {
                var bar = new ProgressBar
                {
                    Minimum = 1000,
                    Maximum = 2000,
                    Height = 11,
                    Margin = new Thickness(7, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                bar.Bind(ProgressBar.ValueProperty, new Binding(nameof(HardwareChannelViewModel.PulseBarValue)));
                return bar;
            })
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
