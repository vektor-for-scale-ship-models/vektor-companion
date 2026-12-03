#if VEKTOR_BROWSER_HOST
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Vektor.Desktop.Localization;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Views;

/// <summary>
/// The browser cannot create detached native windows. Reuse the live HardwareViewModel
/// channel collections in read-only, dismissible in-page flyouts. No extra telemetry
/// subscription, MAVLink writer or connection is created by these monitors.
/// </summary>
internal static class BrowserTelemetryMonitorFlyout
{
    public static void ShowRc(Button button, HardwareViewModel hardware) => Show(button, hardware, false);
    public static void ShowPwm(Button button, HardwareViewModel hardware) => Show(button, hardware, true);

    private static void Show(Button button, HardwareViewModel hardware, bool pwm)
    {
        var screenWidth = TopLevel.GetTopLevel(button)?.Bounds.Width ?? 900;
        var width = Math.Max(290, Math.Min(pwm ? 660 : 600, screenWidth - 32));
        var monitor = new Grid
        {
            Width = width,
            Height = 430,
            RowDefinitions = new RowDefinitions("Auto,Auto,*"),
            RowSpacing = 8,
            Margin = new Thickness(3),
            DataContext = hardware
        };
        var title = new TextBlock
        {
            Text = UiLanguage.Text(pwm ? "PWM output monitor" : "RC monitor"),
            FontSize = 15,
            FontWeight = FontWeight.SemiBold
        };
        Grid.SetRow(title, 0);
        monitor.Children.Add(title);

        var summary = new TextBlock { TextWrapping = TextWrapping.Wrap };
        summary.Bind(TextBlock.TextProperty, new Binding(pwm ? nameof(HardwareViewModel.PwmSummary) : nameof(HardwareViewModel.RcSummary)));
        Grid.SetRow(summary, 1);
        monitor.Children.Add(summary);

        var table = new DataGrid
        {
            AutoGenerateColumns = false,
            CanUserSortColumns = false,
            IsReadOnly = true,
            SelectionMode = DataGridSelectionMode.Single,
            RowHeight = 30,
            ItemsSource = pwm
                ? (System.Collections.IEnumerable)hardware.PwmOutputs
                : hardware.RcChannels,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };
        table.Columns.Add(new DataGridTextColumn { Header = "#", Binding = new Binding("Number"), Width = new DataGridLength(42) });
        table.Columns.Add(new DataGridTextColumn { Header = UiLanguage.Text(pwm ? "Output" : "Channel"), Binding = new Binding("DisplayLabel"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        table.Columns.Add(new DataGridTextColumn { Header = UiLanguage.Text("Value"), Binding = new Binding("Value"), Width = new DataGridLength(110) });
        if (width >= 470)
        {
            table.Columns.Add(new DataGridTemplateColumn
            {
                Header = pwm ? UiLanguage.Text("Output within range") : "1000–2000 µs",
                Width = new DataGridLength(pwm ? 175 : 155),
                CellTemplate = new FuncDataTemplate<object>((_, _) =>
                {
                    var bar = new ProgressBar { Height = 10, Margin = new Thickness(4, 0), VerticalAlignment = VerticalAlignment.Center };
                    if (pwm)
                    {
                        bar.Bind(ProgressBar.MinimumProperty, new Binding("PulseBarMinimum"));
                        bar.Bind(ProgressBar.MaximumProperty, new Binding("PulseBarMaximum"));
                    }
                    else
                    {
                        bar.Minimum = 1000;
                        bar.Maximum = 2000;
                    }
                    bar.Bind(ProgressBar.ValueProperty, new Binding("PulseBarValue"));
                    return bar;
                })
            });
        }
        if (pwm)
            table.Columns.Add(new DataGridTextColumn { Header = UiLanguage.Text("State"), Binding = new Binding("State"), Width = new DataGridLength(88) });
        Grid.SetRow(table, 2);
        monitor.Children.Add(table);

        // An attached flyout is bounded by the browser's top-level window, unlike
        // a native Window.Show() call. Clicking elsewhere or Escape dismisses it.
        var flyout = new Flyout { Content = monitor, Placement = PlacementMode.Bottom };
        FlyoutBase.SetAttachedFlyout(button, flyout);
        FlyoutBase.ShowAttachedFlyout(button);
    }
}
#endif
