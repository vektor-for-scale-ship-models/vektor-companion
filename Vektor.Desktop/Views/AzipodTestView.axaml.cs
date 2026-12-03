using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Vektor.Desktop.Models;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Views;

public sealed partial class AzipodTestView : UserControl
{
    private IPointer? _dialPointer;
    private double _bearing;
    private double _requestedAngle;

    public AzipodTestView()
    {
        InitializeComponent();
        SizeChanged += (_, e) =>
        {
            var wide = e.NewSize.Width >= 760;
            if (wide == (CalibrationWorkspace.ColumnDefinitions.Count == 3)) return;
            CalibrationWorkspace.ColumnDefinitions = new ColumnDefinitions(wide ? "*,*,1.25*" : "*,1.25*");
            CalibrationWorkspace.RowDefinitions = new RowDefinitions(wide ? "Auto" : "Auto,Auto");
            Grid.SetColumn(CalibrationControls, wide ? 2 : 0);
            Grid.SetRow(CalibrationControls, wide ? 0 : 1);
            Grid.SetColumnSpan(CalibrationControls, wide ? 1 : 2);
            ArrangeColumns(AdvancedWorkspace, AdvancedEditors, wide);
            DialScale.Height = wide ? 220 : 160;
        };
    }

    private static void ArrangeColumns(Grid grid, Control second, bool wide)
    {
        grid.ColumnDefinitions = new ColumnDefinitions(wide ? "*,1.25*" : "*");
        grid.RowDefinitions = new RowDefinitions(wide ? "Auto" : "Auto,Auto");
        grid.ColumnSpacing = wide ? 24 : 0;
        Grid.SetColumn(second, wide ? 1 : 0);
        Grid.SetRow(second, wide ? 0 : 1);
    }

    private async void Start_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is AzipodTestViewModel model) await model.StartAsync();
    }

    private async void End_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is AzipodTestViewModel model) await model.CloseAsync();
    }

    private void StepServo_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is AzipodTestViewModel model) model.SteeringAngle += ButtonValue(sender);
    }

    private void CenterServo_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is AzipodTestViewModel model)
            model.SteeringAngle = (model.MinimumSteeringAngle + model.MaximumSteeringAngle) / 2d;
    }

    private void Motor_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is AzipodTestViewModel model) model.Motor = ButtonValue(sender);
    }

    private void Dial_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_dialPointer is not null || DataContext is not AzipodTestViewModel { CanAdjust: true } model ||
            e.Pointer.Type == PointerType.Mouse && !e.GetCurrentPoint(TravelDial).Properties.IsLeftButtonPressed ||
            Bearing(e.GetPosition(TravelDial)) is not double bearing) return;
        _dialPointer = e.Pointer;
        e.PreventGestureRecognition();
        e.Pointer.Capture(TravelDial);
        _bearing = bearing;
        _requestedAngle = model.AngleForBearing(bearing);
        model.SteeringAngle = _requestedAngle;
        e.Handled = true;
    }

    private void Dial_PointerMoved(object? sender, PointerEventArgs e)
    {
        if (e.Pointer != _dialPointer) return;
        if (DataContext is AzipodTestViewModel model && Bearing(e.GetPosition(TravelDial)) is double bearing)
        {
            _requestedAngle += AzipodCalibrationSetup.WrapAngle(bearing - _bearing);
            _bearing = bearing;
            model.SteeringAngle = _requestedAngle;
        }
        e.Handled = true;
    }

    private void Dial_PointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (e.Pointer != _dialPointer) return;
        Dial_PointerMoved(sender, e);
        e.Pointer.Capture(null);
        _dialPointer = null;
    }

    private void Dial_PointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (e.Pointer == _dialPointer) _dialPointer = null;
    }

    private static double? Bearing(Point position)
    {
        var x = position.X - AzipodTestViewModel.DialCenter;
        var y = AzipodTestViewModel.DialCenter - position.Y;
        return x * x + y * y < 16 * 16 ? null : Math.Atan2(x, y) * 180 / Math.PI;
    }

    private static int ButtonValue(object? sender) =>
        int.Parse((string)((Button)sender!).Tag!, CultureInfo.InvariantCulture);
}
