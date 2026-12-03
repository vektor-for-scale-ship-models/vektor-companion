using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Vektor.Desktop.Localization;
using Vektor.Desktop.Services;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Views;

/// <summary>Rolling RPM or sampled magnet-state trace. No interpolation across invalid data or outages.</summary>
public sealed class RpmTrendControl : Control
{
    public static readonly StyledProperty<RpmTrendHistory?> HistoryProperty =
        AvaloniaProperty.Register<RpmTrendControl, RpmTrendHistory?>(nameof(History));
    public static readonly StyledProperty<bool> IsDigitalProperty =
        AvaloniaProperty.Register<RpmTrendControl, bool>(nameof(IsDigital));
    public RpmTrendHistory? History { get => GetValue(HistoryProperty); set => SetValue(HistoryProperty, value); }
    public bool IsDigital { get => GetValue(IsDigitalProperty); set => SetValue(IsDigitalProperty, value); }
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    static RpmTrendControl() => AffectsRender<RpmTrendControl>(HistoryProperty, IsDigitalProperty);
    public RpmTrendControl() => _timer.Tick += (_, _) => { if (IsEffectivelyVisible) InvalidateVisual(); };
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); _timer.Start(); }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { _timer.Stop(); base.OnDetachedFromVisualTree(e); }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var plot = new Rect(44, 8, Math.Max(0, Bounds.Width - 52), Math.Max(0, Bounds.Height - 30));
        if (plot.Width < 20 || plot.Height < 10) return;
        var now = DateTimeOffset.UtcNow;
        var samples = History?.Samples.Where(s => now - s.ReceivedAt <= TimeSpan.FromSeconds(RpmTrendHistory.WindowSeconds)).ToArray() ?? [];
        IBrush Resource(string key, IBrush fallback) => this.TryFindResource(key, out var value) && value is IBrush brush ? brush : fallback;
        var foreground = Resource("VektorMutedTextBrush", Brushes.Gray);
        var lineBrush = IsDigital ? Brushes.LimeGreen : Resource("VektorGraphAccentBrush", Brushes.DodgerBlue);
        var line = new Pen(lineBrush, 1.8);
        var grid = new Pen(Resource("VektorBorderBrush", Brushes.Gray), 0.6);
        void Text(string value, double x, double y) => context.DrawText(new FormattedText(value,
            CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 10, foreground), new Point(x, y));
        var max = IsDigital ? 1 : Math.Max(100, Math.Ceiling(samples.Max(s => (double?)s.Value) / 100 ?? 1) * 100);
        Text(max.ToString("0"), 0, plot.Top - 4);
        Text("0", 0, plot.Bottom - 10);
        Text("−30 s", plot.Left, plot.Bottom + 5);
        Text("−15 s", plot.Left + plot.Width / 2 - 14, plot.Bottom + 5);
        Text(UiLanguage.ResourceText("RpmGraphNow"), plot.Right - 25, plot.Bottom + 5);
        foreach (var fraction in new[] { 0d, 0.5, 1 })
        {
            var y = plot.Top + fraction * plot.Height;
            context.DrawLine(grid, new Point(plot.Left, y), new Point(plot.Right, y));
            var x = plot.Left + fraction * plot.Width;
            context.DrawLine(grid, new Point(x, plot.Top), new Point(x, plot.Bottom));
        }
        if (!samples.Any(s => s.Value.HasValue))
        {
            Text(UiLanguage.ResourceText("RpmNoSample"), plot.Left + 6, plot.Top + plot.Height / 2 - 6);
            return;
        }
        Point PointFor(RpmTrendSample sample) => new(
            plot.Right - (now - sample.ReceivedAt).TotalSeconds / RpmTrendHistory.WindowSeconds * plot.Width,
            plot.Bottom - sample.Value!.Value / max * plot.Height);
        using (context.PushClip(plot.Inflate(2)))
        {
            RpmTrendSample? previous = null;
            foreach (var sample in samples)
            {
                if (sample.Value is null) { previous = null; continue; }
                var point = PointFor(sample);
                if (previous is { } prior && sample.ReceivedAt - prior.ReceivedAt < RpmViewModel.StaleAfter)
                {
                    var previousPoint = PointFor(prior);
                    if (IsDigital)
                    {
                        var corner = new Point(point.X, previousPoint.Y);
                        context.DrawLine(line, previousPoint, corner);
                        context.DrawLine(line, corner, point);
                        if (prior.Value == 1)
                            using (context.PushOpacity(0.12))
                                context.FillRectangle(lineBrush, new Rect(previousPoint.X, plot.Top, Math.Max(0, point.X - previousPoint.X), plot.Height));
                    }
                    else context.DrawLine(line, previousPoint, point);
                }
                context.DrawEllipse(lineBrush, null, point, 1.5, 1.5);
                previous = sample;
            }
            // Hold the latest digital level only while fresh. Historical samples remain visible.
            if (IsDigital && previous is { } last && now - last.ReceivedAt < RpmViewModel.StaleAfter)
            {
                var point = PointFor(last);
                context.DrawLine(line, point, new Point(plot.Right, point.Y));
            }
        }
    }
}
