using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.Views;

public sealed class ImuTrendControl : Control
{
    public static readonly StyledProperty<ImuTrendHistory?> HistoryProperty = AvaloniaProperty.Register<ImuTrendControl, ImuTrendHistory?>(nameof(History));
    public static readonly StyledProperty<int> SensorKindProperty = AvaloniaProperty.Register<ImuTrendControl, int>(nameof(SensorKind));
    public static readonly StyledProperty<int> WindowSecondsProperty = AvaloniaProperty.Register<ImuTrendControl, int>(nameof(WindowSeconds), 10);
    public ImuTrendHistory? History { get => GetValue(HistoryProperty); set => SetValue(HistoryProperty, value); }
    public int SensorKind { get => GetValue(SensorKindProperty); set => SetValue(SensorKindProperty, value); }
    public int WindowSeconds { get => GetValue(WindowSecondsProperty); set => SetValue(WindowSecondsProperty, value); }
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private static readonly Pen[] AxisPens = [new(Brushes.IndianRed, 1.5), new(Brushes.SeaGreen, 1.5), new(Brushes.DodgerBlue, 1.5)];
    static ImuTrendControl() => AffectsRender<ImuTrendControl>(HistoryProperty, SensorKindProperty, WindowSecondsProperty);
    public ImuTrendControl() { _timer.Tick += (_, _) => { if (IsEffectivelyVisible) InvalidateVisual(); }; }
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); _timer.Start(); }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { _timer.Stop(); base.OnDetachedFromVisualTree(e); }
    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var plot = new Rect(52, 8, Math.Max(0, Bounds.Width - 64), Math.Max(0, Bounds.Height - 30));
        if (plot.Width < 10 || plot.Height < 10 || History is not { } history) return;
        var samples = history.Snapshot(WindowSeconds);
        var foreground = this.TryFindResource("VektorTextBrush", out var brush) && brush is IBrush b ? b : Brushes.Gray;
        void Text(string text, double x, double y) => context.DrawText(new FormattedText(text,
            System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 11, foreground), new Point(x, y));
        var grid = new Pen(Brushes.Gray, 0.5);
        for (var line = 0; line <= 4; line++)
        {
            var y = plot.Top + plot.Height * line / 4;
            context.DrawLine(grid, new Point(plot.Left, y), new Point(plot.Right, y));
        }
        if (samples.Count == 0) { Text("Waiting for IMU samples", plot.Left + 10, plot.Top + 15); return; }
        short[] Values(ImuTrendSample sample) => SensorKind switch { 1 => sample.Gyroscope, 2 => sample.Magnetometer, _ => sample.Acceleration };
        var magnitude = Math.Max(1, samples.Max(sample => Values(sample).Max(value => Math.Abs((double)value))));
        magnitude = Math.Ceiling(magnitude / 10) * 10;
        Text(magnitude.ToString("0"), 2, plot.Top);
        Text("0", 2, plot.Top + plot.Height / 2 - 6);
        Text((-magnitude).ToString("0"), 2, plot.Bottom - 12);
        Text($"−{WindowSeconds} s", plot.Left, plot.Bottom + 3); Text("now", plot.Right - 23, plot.Bottom + 3);
        using (context.PushClip(plot))
        for (var axis = 0; axis < 3; axis++)
        {
            Point? previous = null;
            double previousTime = 0;
            foreach (var sample in samples)
            {
                var x = plot.Right - (history.EndSeconds - sample.Seconds) / WindowSeconds * plot.Width;
                var y = plot.Top + plot.Height / 2 - Values(sample)[axis] / magnitude * plot.Height / 2;
                var point = new Point(x, y);
                // Do not draw across telemetry outages or a pause/resume gap.
                if (previous is { } prior && sample.Seconds - previousTime <= 1) context.DrawLine(AxisPens[axis], prior, point);
                previous = point; previousTime = sample.Seconds;
            }
        }
    }
}
