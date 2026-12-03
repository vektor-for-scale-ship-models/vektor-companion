using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace Vektor.Desktop.Views;

public sealed partial class ThrusterDetailsView : UserControl
{
    public static readonly StyledProperty<int> SettingsColumnsProperty =
        AvaloniaProperty.Register<ThrusterDetailsView, int>(nameof(SettingsColumns), 1);
    public int SettingsColumns { get => GetValue(SettingsColumnsProperty); private set => SetValue(SettingsColumnsProperty, value); }

    public ThrusterDetailsView()
    {
        AvaloniaXamlLoader.Load(this);
        SizeChanged += (_, _) =>
        {
            var split = Bounds.Width >= 760;
            var grid = this.FindControl<Grid>("DetailsGrid")!;
            var settings = this.FindControl<Border>("SettingsCard")!;
            grid.ColumnDefinitions = new ColumnDefinitions(split ? "340,*" : "*");
            Grid.SetColumn(settings, split ? 1 : 0);
            Grid.SetRow(settings, split ? 0 : 1);
            SettingsColumns = (split ? Bounds.Width - 352 : Bounds.Width) >= 580 ? 2 : 1;
        };
    }
}
