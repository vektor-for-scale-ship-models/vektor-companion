using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Vektor.Desktop.Views;

public sealed class VesselMotionPlot : Control
{
    public static readonly StyledProperty<double> AccelerationForwardGProperty =
        AvaloniaProperty.Register<VesselMotionPlot, double>(nameof(AccelerationForwardG));
    public static readonly StyledProperty<double> AccelerationStarboardGProperty =
        AvaloniaProperty.Register<VesselMotionPlot, double>(nameof(AccelerationStarboardG));
    public static readonly StyledProperty<double> YawRateDegPerSecProperty =
        AvaloniaProperty.Register<VesselMotionPlot, double>(nameof(YawRateDegPerSec));
    public static readonly StyledProperty<double> VelocityForwardMpsProperty =
        AvaloniaProperty.Register<VesselMotionPlot, double>(nameof(VelocityForwardMps));
    public static readonly StyledProperty<double> VelocityStarboardMpsProperty =
        AvaloniaProperty.Register<VesselMotionPlot, double>(nameof(VelocityStarboardMps));
    public static readonly StyledProperty<int> AccelerationScalePercentProperty =
        AvaloniaProperty.Register<VesselMotionPlot, int>(nameof(AccelerationScalePercent), 100);
    public static readonly StyledProperty<bool> SuppressLowYawArcProperty =
        AvaloniaProperty.Register<VesselMotionPlot, bool>(nameof(SuppressLowYawArc), true);
    public static readonly StyledProperty<bool> IsAccelerationFreshProperty =
        AvaloniaProperty.Register<VesselMotionPlot, bool>(nameof(IsAccelerationFresh));
    public static readonly StyledProperty<bool> IsYawRateFreshProperty =
        AvaloniaProperty.Register<VesselMotionPlot, bool>(nameof(IsYawRateFresh));
    public static readonly StyledProperty<bool> IsVelocityFreshProperty =
        AvaloniaProperty.Register<VesselMotionPlot, bool>(nameof(IsVelocityFresh));

    static VesselMotionPlot() => AffectsRender<VesselMotionPlot>(
        AccelerationForwardGProperty, AccelerationStarboardGProperty, YawRateDegPerSecProperty,
        VelocityForwardMpsProperty, VelocityStarboardMpsProperty,
        AccelerationScalePercentProperty, SuppressLowYawArcProperty,
        IsAccelerationFreshProperty, IsYawRateFreshProperty, IsVelocityFreshProperty);

    public double AccelerationForwardG { get => GetValue(AccelerationForwardGProperty); set => SetValue(AccelerationForwardGProperty, value); }
    public double AccelerationStarboardG { get => GetValue(AccelerationStarboardGProperty); set => SetValue(AccelerationStarboardGProperty, value); }
    public double YawRateDegPerSec { get => GetValue(YawRateDegPerSecProperty); set => SetValue(YawRateDegPerSecProperty, value); }
    public double VelocityForwardMps { get => GetValue(VelocityForwardMpsProperty); set => SetValue(VelocityForwardMpsProperty, value); }
    public double VelocityStarboardMps { get => GetValue(VelocityStarboardMpsProperty); set => SetValue(VelocityStarboardMpsProperty, value); }
    public int AccelerationScalePercent { get => GetValue(AccelerationScalePercentProperty); set => SetValue(AccelerationScalePercentProperty, value); }
    public bool SuppressLowYawArc { get => GetValue(SuppressLowYawArcProperty); set => SetValue(SuppressLowYawArcProperty, value); }
    public bool IsAccelerationFresh { get => GetValue(IsAccelerationFreshProperty); set => SetValue(IsAccelerationFreshProperty, value); }
    public bool IsYawRateFresh { get => GetValue(IsYawRateFreshProperty); set => SetValue(IsYawRateFreshProperty, value); }
    public bool IsVelocityFresh { get => GetValue(IsVelocityFreshProperty); set => SetValue(IsVelocityFreshProperty, value); }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (Bounds.Width < 40 || Bounds.Height < 40) return;

        var accent = ResourceBrush("VektorGraphAccentBrush", Brushes.Goldenrod);
        var text = ResourceBrush("VektorTextBrush", Brushes.White);
        var muted = ResourceBrush("VektorMutedTextBrush", Brushes.Gray);
        var border = ResourceBrush("VektorGraphBorderBrush", Brushes.DimGray);
        var velocityBrush = Brushes.DeepSkyBlue;
        var center = new Point(Bounds.Width / 2, Bounds.Height / 2);
        var radius = Math.Max(12, Math.Min(Bounds.Width, Bounds.Height) * 0.38);

        context.DrawEllipse(null, new Pen(border, 1.5), center, radius, radius);
        context.DrawEllipse(null, new Pen(border, 0.8), center, radius * 0.56, radius * 0.56);
        context.DrawLine(new Pen(border, 0.8), new Point(center.X, center.Y - radius), new Point(center.X, center.Y + radius));
        context.DrawLine(new Pen(border, 0.8), new Point(center.X - radius, center.Y), new Point(center.X + radius, center.Y));

        DrawText(context, "BOW", center.X, center.Y - radius - 18, text, 10, centered: true);
        DrawText(context, "P", center.X - radius - 16, center.Y - 6, muted, 9, centered: true);
        DrawText(context, "S", center.X + radius + 16, center.Y - 6, muted, 9, centered: true);
        DrawText(context, "+X", center.X + 5, center.Y - radius + 5, muted, 9);
        DrawText(context, "+Y", center.X + radius - 22, center.Y + 5, muted, 9);

        // Small fixed vessel silhouette: bow is always up so this remains a
        // body-frame instrument beside the VSP controls.
        var vesselPen = new Pen(text, 1.5);
        context.DrawLine(vesselPen, new Point(center.X, center.Y - 18), new Point(center.X, center.Y + 17));
        context.DrawLine(vesselPen, new Point(center.X, center.Y - 18), new Point(center.X - 7, center.Y - 7));
        context.DrawLine(vesselPen, new Point(center.X, center.Y - 18), new Point(center.X + 7, center.Y - 7));
        context.DrawLine(vesselPen, new Point(center.X - 8, center.Y + 17), new Point(center.X + 8, center.Y + 17));

        if (IsAccelerationFresh)
        {
            // 100% display scale means 0.30 g reaches the outer ring. Raising
            // the scale makes the puck more sensitive without altering the
            // numeric acceleration value.
            var scalePercent = Math.Clamp(AccelerationScalePercent, 25, 400);
            var fullScaleG = 0.30 * 100.0 / scalePercent;
            var x = Math.Clamp(AccelerationStarboardG / fullScaleG, -1.0, 1.0) * radius * 0.84;
            var y = -Math.Clamp(AccelerationForwardG / fullScaleG, -1.0, 1.0) * radius * 0.84;
            var bubble = new Point(center.X + x, center.Y + y);
            context.DrawLine(new Pen(accent, 2.2), center, bubble);
            context.DrawEllipse(accent, new Pen(text, 1.0), bubble, 5.5, 5.5);
        }
        else
        {
            DrawText(context, "ACC —", center.X, center.Y + radius * 0.62, muted, 10, centered: true);
        }

        if (IsVelocityFresh)
        {
            // EKF/fused ground velocity, transformed into vessel coordinates.
            // 2.0 m/s reaches the outer ring; the hollow cyan marker keeps the
            // velocity layer visually separate from the filled acceleration puck.
            const double velocityFullScaleMps = 2.0;
            var vx = Math.Clamp(VelocityStarboardMps / velocityFullScaleMps, -1.0, 1.0) * radius * 0.84;
            var vy = -Math.Clamp(VelocityForwardMps / velocityFullScaleMps, -1.0, 1.0) * radius * 0.84;
            var velocityPoint = new Point(center.X + vx, center.Y + vy);
            context.DrawLine(new Pen(velocityBrush, 1.5), center, velocityPoint);
            context.DrawEllipse(null, new Pen(velocityBrush, 2.2), velocityPoint, 7.0, 7.0);
            context.DrawEllipse(null, new Pen(velocityBrush, 1.0), velocityPoint, 3.0, 3.0);
        }

        if (IsYawRateFresh && (!SuppressLowYawArc || Math.Abs(YawRateDegPerSec) >= 1.0))
        {
            const double yawFullScale = 30.0;
            var fraction = Math.Clamp(Math.Abs(YawRateDegPerSec) / yawFullScale, 0.06, 1.0);
            var sweep = 25 + 235 * fraction;
            if (YawRateDegPerSec < 0) sweep = -sweep;
            DrawArc(context, center, radius + 7, -90, sweep, new Pen(accent, 3));
            DrawYawArrowHead(context, center, radius + 7, -90 + sweep, Math.Sign(sweep), accent);
        }
    }

    private IBrush ResourceBrush(string key, IBrush fallback) =>
        this.TryFindResource(key, out var value) && value is IBrush brush ? brush : fallback;

    private static void DrawText(DrawingContext context, string value, double x, double y, IBrush brush, double size, bool centered = false)
    {
        var formatted = new FormattedText(value, System.Globalization.CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight, new Typeface("Segoe UI"), size, brush);
        if (centered) x -= value.Length * size * 0.28;
        context.DrawText(formatted, new Point(x, y));
    }

    private static void DrawArc(DrawingContext context, Point center, double radius, double startDegrees, double sweepDegrees, Pen pen)
    {
        var segments = Math.Max(8, (int)(Math.Abs(sweepDegrees) / 8));
        Point? previous = null;
        for (var index = 0; index <= segments; index++)
        {
            var angle = (startDegrees + sweepDegrees * index / segments) * Math.PI / 180.0;
            var point = new Point(center.X + Math.Cos(angle) * radius, center.Y + Math.Sin(angle) * radius);
            if (previous is { } prior) context.DrawLine(pen, prior, point);
            previous = point;
        }
    }

    private static void DrawYawArrowHead(DrawingContext context, Point center, double radius, double angleDegrees, int direction, IBrush brush)
    {
        var angle = angleDegrees * Math.PI / 180.0;
        var tip = new Point(center.X + Math.Cos(angle) * radius, center.Y + Math.Sin(angle) * radius);
        var tangent = angle + (direction >= 0 ? Math.PI / 2 : -Math.PI / 2);
        var back = new Point(tip.X - Math.Cos(tangent) * 10, tip.Y - Math.Sin(tangent) * 10);
        var normal = tangent + Math.PI / 2;
        var p1 = new Point(back.X + Math.Cos(normal) * 4.5, back.Y + Math.Sin(normal) * 4.5);
        var p2 = new Point(back.X - Math.Cos(normal) * 4.5, back.Y - Math.Sin(normal) * 4.5);
        var pen = new Pen(brush, 2.3);
        context.DrawLine(pen, tip, p1);
        context.DrawLine(pen, tip, p2);
    }
}
