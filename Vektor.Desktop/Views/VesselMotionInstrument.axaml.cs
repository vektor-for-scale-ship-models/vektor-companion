using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Views;

public sealed partial class VesselMotionInstrument : UserControl
{
    public static readonly StyledProperty<VesselMotionViewModel?> MotionProperty =
        AvaloniaProperty.Register<VesselMotionInstrument, VesselMotionViewModel?>(nameof(Motion));
    public static readonly StyledProperty<int> AccelerationScalePercentProperty =
        AvaloniaProperty.Register<VesselMotionInstrument, int>(nameof(AccelerationScalePercent), 100);
    public static readonly StyledProperty<bool> SuppressLowYawArcProperty =
        AvaloniaProperty.Register<VesselMotionInstrument, bool>(nameof(SuppressLowYawArc), true);

    public VesselMotionInstrument() => AvaloniaXamlLoader.Load(this);

    public VesselMotionViewModel? Motion
    {
        get => GetValue(MotionProperty);
        set => SetValue(MotionProperty, value);
    }

    public int AccelerationScalePercent
    {
        get => GetValue(AccelerationScalePercentProperty);
        set => SetValue(AccelerationScalePercentProperty, value);
    }

    public bool SuppressLowYawArc
    {
        get => GetValue(SuppressLowYawArcProperty);
        set => SetValue(SuppressLowYawArcProperty, value);
    }
}
