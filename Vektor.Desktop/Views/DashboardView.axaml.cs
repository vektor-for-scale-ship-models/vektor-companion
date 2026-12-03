using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.VisualTree;

namespace Vektor.Desktop.Views;

public sealed partial class DashboardView : UserControl
{
    public DashboardView()
    {
        InitializeComponent();
        this.FindControl<ScrollViewer>("DashboardScroll")!.SizeChanged += (_, _) => UpdateDashboardViewport();
        AttachedToVisualTree += (_, _) => UpdateDashboardViewport();
    }

    private void UpdateDashboardViewport()
    {
        var surface = this.FindControl<DashboardSurface>("DashboardSurface");
        var scroll = this.FindControl<ScrollViewer>("DashboardScroll");
        if (surface is not null && scroll is not null)
            surface.TargetViewportHeight = Math.Max(0, scroll.Bounds.Height - 24);
    }

    private void CustomizeDashboard_Click(object? sender, RoutedEventArgs e) =>
        this.FindAncestorOfType<MainView>()?.OpenDashboardLayoutSettings();

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);
}
