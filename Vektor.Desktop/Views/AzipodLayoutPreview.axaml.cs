using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Vektor.Desktop.Views;

public sealed partial class AzipodLayoutPreview : UserControl
{
    public static readonly StyledProperty<bool> IsVerticalProperty =
        AvaloniaProperty.Register<AzipodLayoutPreview, bool>(nameof(IsVertical));
    public static readonly StyledProperty<bool> Rotate180Property =
        AvaloniaProperty.Register<AzipodLayoutPreview, bool>(nameof(Rotate180));

    public AzipodLayoutPreview() => InitializeComponent();

    public bool IsVertical { get => GetValue(IsVerticalProperty); set => SetValue(IsVerticalProperty, value); }
    public bool Rotate180 { get => GetValue(Rotate180Property); set => SetValue(Rotate180Property, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if ((change.Property == IsVerticalProperty || change.Property == Rotate180Property) &&
            PreviewOrientation is { } preview)
            preview.LayoutTransform = new RotateTransform((IsVertical ? -90 : 0) + (Rotate180 ? 180 : 0));
    }
}
