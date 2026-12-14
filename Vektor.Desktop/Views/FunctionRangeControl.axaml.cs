using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Vektor.Desktop.Services;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Views;

/// <summary>Two-handle range editor for staged VFN parameters; Apply performs verified writes.</summary>
public sealed partial class FunctionRangeControl : UserControl
{
    private readonly Canvas _canvas;
    private readonly Border _track;
    private readonly Border _fill;
    private readonly Border _free;
    private readonly Border _dp;
    private readonly Border _lowGuard;
    private readonly Border _highGuard;
    private readonly Ellipse _low;
    private readonly Ellipse _high;
    private readonly Border _liveNeedle;
    private readonly Ellipse _liveDot;
    private readonly TextBlock _liveLabel;
    private FunctionSlotViewModel? _slot;
    private bool _dragging;
    private bool _editLow;

    public FunctionRangeControl()
    {
        AvaloniaXamlLoader.Load(this);
        _canvas = this.FindControl<Canvas>("RangeCanvas")!;
        _track = this.FindControl<Border>("RangeTrack")!;
        _fill = this.FindControl<Border>("RangeFill")!;
        _free = this.FindControl<Border>("RangeFree")!;
        _dp = this.FindControl<Border>("RangeDp")!;
        _lowGuard = this.FindControl<Border>("RangeLowGuard")!;
        _highGuard = this.FindControl<Border>("RangeHighGuard")!;
        _low = this.FindControl<Ellipse>("RangeLowHandle")!;
        _high = this.FindControl<Ellipse>("RangeHighHandle")!;
        _liveNeedle = this.FindControl<Border>("LivePulseNeedle")!;
        _liveDot = this.FindControl<Ellipse>("LivePulseDot")!;
        _liveLabel = this.FindControl<TextBlock>("LivePulseLabel")!;
        DataContextChanged += (_, _) => Attach();
        _canvas.SizeChanged += (_, _) => UpdateVisual();
        Attach();
    }
    private void Attach()
    {
        if (_slot is not null) _slot.PropertyChanged -= OnSlotChanged;
        _slot = DataContext as FunctionSlotViewModel;
        if (_slot is not null) _slot.PropertyChanged += OnSlotChanged;
        UpdateVisual();
    }
    private void OnSlotChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(FunctionSlotViewModel.Low) or nameof(FunctionSlotViewModel.High)
            or nameof(FunctionSlotViewModel.PulseText) or nameof(FunctionSlotViewModel.HasPulse) or nameof(FunctionSlotViewModel.IsNavMode))
            UpdateVisual();
    }
    private void UpdateVisual()
    {
        var w = _canvas.Bounds.Width;
        if (w <= 1 || _slot is null) return;
        var usable = Math.Max(1, w - 18);
        double X(decimal pulse) => 9 + (double)(pulse - 800) / 1400d * usable;
        var a = X(_slot.Low);
        var b = X(_slot.High);
        _track.Width = usable;
        Canvas.SetLeft(_track, 9);
        var showGuards = _slot.IsNavMode && VektorFunctionProtocol.ValidNavThresholds((int)_slot.Low, (int)_slot.High);
        var guard = showGuards ? VektorFunctionProtocol.NavGuard / 1400d * usable : 0;
        _free.IsVisible = _dp.IsVisible = showGuards;
        var barHeight = _slot.IsNavMode ? 26 : 9;
        _track.Height = _fill.Height = _free.Height = _dp.Height = _lowGuard.Height = _highGuard.Height = barHeight;
        _free.Width = Math.Max(0, a - X(800));
        Canvas.SetLeft(_free, X(800));
        _dp.Width = Math.Max(0, X(2200) - b);
        Canvas.SetLeft(_dp, b);
        _fill.IsVisible = !_slot.IsNavMode || showGuards;
        _fill.Width = Math.Max(0, b - a);
        Canvas.SetLeft(_fill, a);
        _lowGuard.IsVisible = _highGuard.IsVisible = showGuards;
        _lowGuard.Width = _highGuard.Width = 2 * guard;
        Canvas.SetLeft(_lowGuard, a - guard);
        Canvas.SetLeft(_highGuard, b - guard);
        Canvas.SetLeft(_low, a - 8.5);
        Canvas.SetTop(_low, _slot.IsNavMode ? 57 : 24);
        Canvas.SetLeft(_high, b - 8.5);
        Canvas.SetTop(_high, _slot.IsNavMode ? 57 : 24);
        if (_slot.LivePulse is ushort pulse)
        {
            var liveX = X(Math.Clamp((decimal)pulse, 800, 2200));
            Canvas.SetLeft(_liveNeedle, liveX - 1.5);
            Canvas.SetTop(_liveNeedle, 13);
            Canvas.SetLeft(_liveDot, liveX - 4);
            Canvas.SetTop(_liveDot, _slot.IsNavMode ? 54 : 29);
            Canvas.SetLeft(_liveLabel, Math.Clamp(liveX - 22, 0, Math.Max(0, w - 66)));
            Canvas.SetTop(_liveLabel, 0);
        }
    }
    private void TrackPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_slot is null || !_slot.HasEditableRange || e.GetCurrentPoint(_canvas).Properties.IsRightButtonPressed) return;
        var pulse = ToPulse(e.GetPosition(_canvas).X);
        _editLow = Math.Abs((decimal)pulse - _slot.Low) <= Math.Abs((decimal)pulse - _slot.High);
        _dragging = true;
        e.Pointer.Capture(_canvas);
        SetHandle(pulse);
        e.Handled = true;
    }
    private void TrackMoved(object? sender, PointerEventArgs e)
    {
        if (_dragging) SetHandle(ToPulse(e.GetPosition(_canvas).X));
    }
    private void TrackReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_dragging) return;
        SetHandle(ToPulse(e.GetPosition(_canvas).X));
        _dragging = false;
        e.Pointer.Capture(null);
    }
    private void TrackCaptureLost(object? sender, PointerCaptureLostEventArgs e) => _dragging = false;
    private int ToPulse(double x) => (int)Math.Round(800 + Math.Clamp((x - 9) / Math.Max(1, _canvas.Bounds.Width - 18), 0, 1) * 1400 / 10) * 10;
    private void SetHandle(int pulse)
    {
        if (_slot is null) return;
        if (_editLow) _slot.Low = pulse;
        else _slot.High = pulse;
    }
}
