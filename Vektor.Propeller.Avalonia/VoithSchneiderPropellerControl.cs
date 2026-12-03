using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace Vektor.Propeller.Avalonia;

/// <summary>
/// Avalonia rendering of the supplied WinForms FinSimulationControl.
/// </summary>
public sealed class VoithSchneiderPropellerControl : Control
{
    private static readonly Pen WhitePen = new(Brushes.White, 2);
    private static readonly Pen RodPen = new(Brushes.DarkGray, 2);
    private static readonly Pen ForcePen = new(Brushes.Red, 2);
    private static readonly Pen ResultantPen = new(Brushes.Lime, 3);
    private static readonly Pen MappedThrustPen = new(Brushes.Violet, 3);
    private static readonly Pen RollStabilizationPen = new(Brushes.Yellow, 2);
    private static readonly Typeface DebugTypeface = new("Arial");
    private static readonly Cursor RodHoverCursor = new(StandardCursorType.Hand);
    private static readonly Cursor RodDragCursor = new(StandardCursorType.SizeAll);
    private const double LimiterGraphicScale = 1.0 / 3.0;
    private static readonly Lazy<Bitmap> DefaultFin = new(() =>
    {
        using var stream = AssetLoader.Open(new Uri("avares://Vektor.Propeller.Avalonia/Assets/fin.png"));
        return new Bitmap(stream);
    });

    public static readonly StyledProperty<int> RadiusProperty =
        AvaloniaProperty.Register<VoithSchneiderPropellerControl, int>(nameof(Radius), 100);
    public static readonly StyledProperty<int> NumPointsProperty =
        AvaloniaProperty.Register<VoithSchneiderPropellerControl, int>(nameof(NumPoints), 5);
    public static readonly StyledProperty<float> FinScaleFactorProperty =
        AvaloniaProperty.Register<VoithSchneiderPropellerControl, float>(nameof(FinScaleFactor), 0.2f);
    public static readonly StyledProperty<int> AnimSpeedProperty =
        AvaloniaProperty.Register<VoithSchneiderPropellerControl, int>(nameof(AnimSpeed), 2);
    public static readonly StyledProperty<int> ForceLengthProperty =
        AvaloniaProperty.Register<VoithSchneiderPropellerControl, int>(nameof(ForceLength), 50);
    public static readonly StyledProperty<int> ForceScalePercentProperty =
        AvaloniaProperty.Register<VoithSchneiderPropellerControl, int>(nameof(ForceScalePercent), 100);
    public static readonly StyledProperty<bool> DirectionCWProperty =
        AvaloniaProperty.Register<VoithSchneiderPropellerControl, bool>(nameof(DirectionCW), true);
    public static readonly StyledProperty<int> RodXProperty =
        AvaloniaProperty.Register<VoithSchneiderPropellerControl, int>(nameof(RodX), 1500);
    public static readonly StyledProperty<int> RodYProperty =
        AvaloniaProperty.Register<VoithSchneiderPropellerControl, int>(nameof(RodY), 1500);
    public static readonly StyledProperty<int> RodCenterXProperty =
        AvaloniaProperty.Register<VoithSchneiderPropellerControl, int>(nameof(RodCenterX), 1500);
    public static readonly StyledProperty<int> RodCenterYProperty =
        AvaloniaProperty.Register<VoithSchneiderPropellerControl, int>(nameof(RodCenterY), 1500);
    public static readonly StyledProperty<int> LimiterRadiusProperty =
        AvaloniaProperty.Register<VoithSchneiderPropellerControl, int>(nameof(LimiterRadius), 10);
    public static readonly StyledProperty<bool> IsRodInteractiveProperty =
        AvaloniaProperty.Register<VoithSchneiderPropellerControl, bool>(nameof(IsRodInteractive), true);
    public static readonly StyledProperty<bool> ShowDebugProperty =
        AvaloniaProperty.Register<VoithSchneiderPropellerControl, bool>(nameof(ShowDebug), false);
    public static readonly StyledProperty<Bitmap?> FinImageProperty =
        AvaloniaProperty.Register<VoithSchneiderPropellerControl, Bitmap?>(nameof(FinImage));

    // A miniature reads every frame from its main VSP, including the private rotation
    // phase and live RodX/RodY. It has no independent simulation or interactive rod.
    public static readonly StyledProperty<VoithSchneiderPropellerControl?> MirrorSourceProperty =
        AvaloniaProperty.Register<VoithSchneiderPropellerControl, VoithSchneiderPropellerControl?>(nameof(MirrorSource));
    // These two settings apply ONLY while MirrorSource is set. They must not change the
    // overall disc diameter, spoke widths, fins, or the main VSP force appearance.
    public static readonly StyledProperty<int> PreviewForceVectorLengthPercentProperty =
        AvaloniaProperty.Register<VoithSchneiderPropellerControl, int>(nameof(PreviewForceVectorLengthPercent), 200);
    public static readonly StyledProperty<int> PreviewForceVectorThicknessPercentProperty =
        AvaloniaProperty.Register<VoithSchneiderPropellerControl, int>(nameof(PreviewForceVectorThicknessPercent), 200);
    public static readonly StyledProperty<bool> ShowResultantForceProperty =
        AvaloniaProperty.Register<VoithSchneiderPropellerControl, bool>(nameof(ShowResultantForce), false);
    public static readonly StyledProperty<bool> ShowMappedThrustProperty =
        AvaloniaProperty.Register<VoithSchneiderPropellerControl, bool>(nameof(ShowMappedThrust), true);
    public static readonly StyledProperty<bool> RollStabilizationActiveProperty =
        AvaloniaProperty.Register<VoithSchneiderPropellerControl, bool>(nameof(RollStabilizationActive), false);
    public static readonly StyledProperty<double> RollStabilizationAngleDegreesProperty =
        AvaloniaProperty.Register<VoithSchneiderPropellerControl, double>(nameof(RollStabilizationAngleDegrees), 0.0);
    public static readonly StyledProperty<double> MappedThrustDirectionDegreesProperty =
        AvaloniaProperty.Register<VoithSchneiderPropellerControl, double>(nameof(MappedThrustDirectionDegrees), double.NaN);
    public static readonly StyledProperty<double> MappedThrustMagnitudeProperty =
        AvaloniaProperty.Register<VoithSchneiderPropellerControl, double>(nameof(MappedThrustMagnitude), double.NaN);

    // The circular miniature retains its 52-pixel clipped drawing, but its force
    // vectors are painted a second time onto the FULL installation canvas. This
    // deliberately removes the circle as the vector clipping boundary without
    // resizing the propeller, changing its physics, or altering the main display.
    public static readonly StyledProperty<bool> HideForceVectorsProperty =
        AvaloniaProperty.Register<VoithSchneiderPropellerControl, bool>(nameof(HideForceVectors));
    public static readonly StyledProperty<bool> ForceVectorsOnlyProperty =
        AvaloniaProperty.Register<VoithSchneiderPropellerControl, bool>(nameof(ForceVectorsOnly));
    public static readonly StyledProperty<double> PreviewAnchorXProperty =
        AvaloniaProperty.Register<VoithSchneiderPropellerControl, double>(nameof(PreviewAnchorX));
    public static readonly StyledProperty<double> PreviewAnchorYProperty =
        AvaloniaProperty.Register<VoithSchneiderPropellerControl, double>(nameof(PreviewAnchorY));

    // A single UI-thread clock drives every propeller renderer. The old implementation
    // created one 33 ms DispatcherTimer per control, which becomes noticeably uneven on
    // Android once VSP, vessel preview, force overlays and Dashboard mirrors are all live.
    // One 60 Hz clock avoids timer contention, while elapsed-time integration keeps the
    // apparent rotation speed stable if Android skips an individual frame.
    private static readonly object AnimationGate = new();
    private static readonly HashSet<VoithSchneiderPropellerControl> AnimatedControls = [];
    private static readonly DispatcherTimer AnimationTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private static long _lastAnimationTimestamp;

    private float _angle = -(float)(Math.PI / 2);
    private bool _draggingRod;
    private Vector _dragOffset;

    static VoithSchneiderPropellerControl()
    {
        AffectsRender<VoithSchneiderPropellerControl>(
            RadiusProperty, NumPointsProperty, FinScaleFactorProperty, ForceLengthProperty,
            ForceScalePercentProperty,
            DirectionCWProperty, RodXProperty, RodYProperty, RodCenterXProperty,
            RodCenterYProperty, LimiterRadiusProperty,
            ShowDebugProperty, FinImageProperty, MirrorSourceProperty,
            PreviewForceVectorLengthPercentProperty, PreviewForceVectorThicknessPercentProperty,
            ShowResultantForceProperty, ShowMappedThrustProperty, RollStabilizationActiveProperty, RollStabilizationAngleDegreesProperty,
            MappedThrustDirectionDegreesProperty, MappedThrustMagnitudeProperty,
            HideForceVectorsProperty, ForceVectorsOnlyProperty,
            PreviewAnchorXProperty, PreviewAnchorYProperty);

        AnimationTimer.Tick += (_, _) => AdvanceAnimationFrame();
    }

    public VoithSchneiderPropellerControl()
    {
        FinImage = DefaultFin.Value;
    }

    public int Radius { get => GetValue(RadiusProperty); set => SetValue(RadiusProperty, value); }
    public int NumPoints { get => GetValue(NumPointsProperty); set => SetValue(NumPointsProperty, value); }
    public float FinScaleFactor { get => GetValue(FinScaleFactorProperty); set => SetValue(FinScaleFactorProperty, value); }
    public int AnimSpeed { get => GetValue(AnimSpeedProperty); set => SetValue(AnimSpeedProperty, value); }
    public int ForceLength { get => GetValue(ForceLengthProperty); set => SetValue(ForceLengthProperty, value); }
    public int ForceScalePercent { get => GetValue(ForceScalePercentProperty); set => SetValue(ForceScalePercentProperty, value); }
    public bool DirectionCW { get => GetValue(DirectionCWProperty); set => SetValue(DirectionCWProperty, value); }
    public int RodX { get => GetValue(RodXProperty); set => SetValue(RodXProperty, value); }
    public int RodY { get => GetValue(RodYProperty); set => SetValue(RodYProperty, value); }
    public int RodCenterX { get => GetValue(RodCenterXProperty); set => SetValue(RodCenterXProperty, value); }
    public int RodCenterY { get => GetValue(RodCenterYProperty); set => SetValue(RodCenterYProperty, value); }
    public int LimiterRadius { get => GetValue(LimiterRadiusProperty); set => SetValue(LimiterRadiusProperty, value); }
    public bool IsRodInteractive { get => GetValue(IsRodInteractiveProperty); set => SetValue(IsRodInteractiveProperty, value); }
    public bool ShowDebug { get => GetValue(ShowDebugProperty); set => SetValue(ShowDebugProperty, value); }
    public Bitmap? FinImage { get => GetValue(FinImageProperty); set => SetValue(FinImageProperty, value); }
    public VoithSchneiderPropellerControl? MirrorSource { get => GetValue(MirrorSourceProperty); set => SetValue(MirrorSourceProperty, value); }
    public int PreviewForceVectorLengthPercent { get => GetValue(PreviewForceVectorLengthPercentProperty); set => SetValue(PreviewForceVectorLengthPercentProperty, value); }
    public int PreviewForceVectorThicknessPercent { get => GetValue(PreviewForceVectorThicknessPercentProperty); set => SetValue(PreviewForceVectorThicknessPercentProperty, value); }
    public bool ShowResultantForce { get => GetValue(ShowResultantForceProperty); set => SetValue(ShowResultantForceProperty, value); }
    public bool ShowMappedThrust { get => GetValue(ShowMappedThrustProperty); set => SetValue(ShowMappedThrustProperty, value); }
    public bool RollStabilizationActive { get => GetValue(RollStabilizationActiveProperty); set => SetValue(RollStabilizationActiveProperty, value); }
    public double RollStabilizationAngleDegrees { get => GetValue(RollStabilizationAngleDegreesProperty); set => SetValue(RollStabilizationAngleDegreesProperty, value); }
    public double MappedThrustDirectionDegrees { get => GetValue(MappedThrustDirectionDegreesProperty); set => SetValue(MappedThrustDirectionDegreesProperty, value); }
    public double MappedThrustMagnitude { get => GetValue(MappedThrustMagnitudeProperty); set => SetValue(MappedThrustMagnitudeProperty, value); }
    public bool HideForceVectors { get => GetValue(HideForceVectorsProperty); set => SetValue(HideForceVectorsProperty, value); }
    public bool ForceVectorsOnly { get => GetValue(ForceVectorsOnlyProperty); set => SetValue(ForceVectorsOnlyProperty, value); }
    public double PreviewAnchorX { get => GetValue(PreviewAnchorXProperty); set => SetValue(PreviewAnchorXProperty, value); }
    public double PreviewAnchorY { get => GetValue(PreviewAnchorYProperty); set => SetValue(PreviewAnchorYProperty, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsRodInteractiveProperty && !IsRodInteractive)
        {
            EndRodDrag();
            Cursor = null;
        }
        if (_draggingRod)
        {
            return;
        }

        if (change.Property == RodCenterXProperty && IsRodInteractive)
        {
            RodX = RodCenterX;
        }
        else if (change.Property == RodCenterYProperty && IsRodInteractive)
        {
            RodY = RodCenterY;
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        RegisterForAnimation(this);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        UnregisterFromAnimation(this);
        EndRodDrag();
        base.OnDetachedFromVisualTree(e);
    }

    private static void RegisterForAnimation(VoithSchneiderPropellerControl control)
    {
        lock (AnimationGate)
        {
            AnimatedControls.Add(control);
            if (AnimationTimer.IsEnabled) return;
            _lastAnimationTimestamp = Stopwatch.GetTimestamp();
            AnimationTimer.Start();
        }
    }

    private static void UnregisterFromAnimation(VoithSchneiderPropellerControl control)
    {
        lock (AnimationGate)
        {
            AnimatedControls.Remove(control);
            if (AnimatedControls.Count != 0) return;
            AnimationTimer.Stop();
            _lastAnimationTimestamp = 0;
        }
    }

    private static void AdvanceAnimationFrame()
    {
        var now = Stopwatch.GetTimestamp();
        if (_lastAnimationTimestamp == 0)
        {
            _lastAnimationTimestamp = now;
            return;
        }

        // A long UI stall should not make the blades jump a quarter turn when the app
        // resumes. Cap the integration step, but otherwise use real elapsed time rather
        // than assuming every DispatcherTimer tick arrived exactly on schedule.
        var elapsedSeconds = Math.Clamp((now - _lastAnimationTimestamp) / (double)Stopwatch.Frequency, 0.0, 0.05);
        _lastAnimationTimestamp = now;

        VoithSchneiderPropellerControl[] controls;
        lock (AnimationGate) controls = AnimatedControls.ToArray();
        foreach (var control in controls)
        {
            if (control.MirrorSource is null)
            {
                // Preserve the previous visual speed: AnimSpeed/100 rad every 33 ms.
                var direction = control.DirectionCW ? 1.0 : -1.0;
                control._angle += (float)(direction * control.AnimSpeed * (1.0 / 3.3) * elapsedSeconds);
            }
            control.InvalidateVisual();
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var point = e.GetCurrentPoint(this);
        var primaryPress = point.Properties.IsLeftButtonPressed ||
                           e.Pointer.Type is PointerType.Touch or PointerType.Pen;
        if (!IsRodInteractive || LimiterRadius <= 0 || !primaryPress)
        {
            return;
        }

        var position = e.GetPosition(this);
        if (!IsOverRod(position))
        {
            return;
        }

        _dragOffset = ToScreen(GetRodCenter()) - position;
        _draggingRod = true;
        e.Pointer.Capture(this);
        Cursor = RodDragCursor;
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var position = e.GetPosition(this);
        if (_draggingRod)
        {
            MoveRod(position + _dragOffset);
            e.Handled = true;
        }
        else
        {
            Cursor = IsRodInteractive && IsOverRod(position) ? RodHoverCursor : null;
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (!_draggingRod)
        {
            return;
        }

        EndRodDrag();
        e.Pointer.Capture(null);
        Cursor = IsOverRod(e.GetPosition(this)) ? RodHoverCursor : null;
        e.Handled = true;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        EndRodDrag();
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (!_draggingRod)
        {
            Cursor = null;
        }
    }

    private Point GetRodCenter(VoithSchneiderPropellerControl? renderer = null, Point? previewCenter = null)
    {
        renderer ??= this;
        var centerX = (int)(previewCenter?.X ?? Bounds.Width / 2);
        var centerY = (int)(previewCenter?.Y ?? Bounds.Height / 2);
        var radius = Math.Max(0, renderer.LimiterRadius);
        // Vektor's limiter radius and XA/YA coordinates use the same microsecond
        // units. A rod value one limiter-radius away from the configured center
        // therefore belongs exactly on the limiter ring; no 1000..2000 rescale.
        var dx = (double)(renderer.RodX - renderer.RodCenterX);
        var dy = (double)(renderer.RodY - renderer.RodCenterY);
        var distance = Math.Sqrt(dx * dx + dy * dy);
        if (distance > radius)
        {
            var clampScale = radius / distance;
            dx *= clampScale;
            dy *= clampScale;
        }

        // The limiter/rod coordinate values stay in their native Vektor units,
        // but the VSP animation uses one third of that distance visually.
        // Example: LIM=50 draws a 16.67 px limiter radius.
        return new Point(centerX + dx * LimiterGraphicScale, centerY + dy * LimiterGraphicScale);
    }

    private double GetRenderScale(VoithSchneiderPropellerControl? renderer = null)
    {
        renderer ??= this;
        // The miniature has only a 52 px disc. Reserve 2 px rather than the
        // desktop control's 12 px, to keep its ring clearly visible.
        var padding = MirrorSource is null ? 12 : 2;
        // A force-only layer covers the ship diagram rather than a 52px host.
        // Its scale must nevertheless match the actual 52px miniature exactly.
        var diameter = MirrorSource is not null && ForceVectorsOnly
            ? 52.0
            : Math.Min(Bounds.Width, Bounds.Height);
        var availableRadius = Math.Max(0, diameter / 2 - padding);
        var visualLimiterRadius = Math.Max(0, renderer.LimiterRadius) * LimiterGraphicScale;
        var drawnRadius = Math.Max(renderer.Radius + 10, visualLimiterRadius);
        return drawnRadius > availableRadius && drawnRadius > 0
            ? availableRadius / drawnRadius
            : 1;
    }

    private Point ToScreen(Point logicalPoint)
    {
        var center = new Point((int)(Bounds.Width / 2), (int)(Bounds.Height / 2));
        return center + (logicalPoint - center) * GetRenderScale();
    }

    private bool IsOverRod(Point position)
    {
        if (LimiterRadius <= 0)
        {
            return false;
        }

        var distance = position - ToScreen(GetRodCenter());
        var hitRadius = Math.Clamp(LimiterRadius, 12, 20);
        return distance.X * distance.X + distance.Y * distance.Y <= hitRadius * hitRadius;
    }

    private void MoveRod(Point target)
    {
        var radius = LimiterRadius;
        if (radius <= 0)
        {
            return;
        }

        var scale = GetRenderScale();
        if (scale <= 0)
        {
            return;
        }

        // Convert the one-third-size graphic displacement back to native limiter
        // units so interaction/parameter values keep their existing semantics.
        var dx = (target.X - (int)(Bounds.Width / 2)) / scale / LimiterGraphicScale;
        var dy = (target.Y - (int)(Bounds.Height / 2)) / scale / LimiterGraphicScale;
        var distance = Math.Sqrt(dx * dx + dy * dy);
        if (distance > radius)
        {
            var clampScale = radius / distance;
            dx *= clampScale;
            dy *= clampScale;
        }

        // Match the firmware library: the limiter radius is already expressed in
        // coordinate microseconds, so dragging to the ring means center +/- radius.
        RodX = Math.Clamp(RodCenterX + (int)Math.Round(dx), 0, ushort.MaxValue);
        RodY = Math.Clamp(RodCenterY + (int)Math.Round(dy), 0, ushort.MaxValue);
    }

    private void EndRodDrag()
    {
        if (!_draggingRod)
        {
            return;
        }

        _draggingRod = false;
        RodX = RodCenterX;
        RodY = RodCenterY;
        Cursor = null;
    }

    public override void Render(DrawingContext context)
    {
        // A preview uses the EXACT main VSP's live state (not RodCenterX/Y alone).
        // Using its private phase prevents drifting blades between both displays.
        var source = MirrorSource ?? this;
        var miniature = MirrorSource is not null;
        var vectorsOnly = miniature && ForceVectorsOnly;
        if (!vectorsOnly)
            context.FillRectangle(Brushes.Black, new Rect(Bounds.Size));

        // Force-only overlays span the whole ship preview. Their centres track
        // PlaceMarker() and their 90-degree orientation matches the mini discs.
        var centerX = vectorsOnly ? (int)Math.Round(PreviewAnchorX) : (int)(Bounds.Width / 2);
        var centerY = vectorsOnly ? (int)Math.Round(PreviewAnchorY) : (int)(Bounds.Height / 2);
        var center = new Point(centerX, centerY);
        var scale = GetRenderScale(source);
        if (scale <= 0) return;
        using var rotation = context.PushTransform(Matrix.CreateRotation(vectorsOnly ? Math.PI / 2 : 0, center));
        using var transform = context.PushTransform(new Matrix(
            scale, 0, 0, scale, centerX * (1 - scale), centerY * (1 - scale)));

        if (source.NumPoints <= 0)
        {
            if (!vectorsOnly) DrawPoint(context, centerX, centerY);
            return;
        }

        var virtualCenter = GetRodCenter(source, center);
        var virtualX = virtualCenter.X;
        var virtualY = virtualCenter.Y;
        var phase = source._angle;

        // Force styling is separate from propeller geometry. At 100%, the preview
        // line is at least 1.2 physical pixels, not an unreadably scaled 0.4 px.
        // The setting changes *only* the red strokes and (naturally) their sum.
        var miniLength = miniature ? Math.Clamp(PreviewForceVectorLengthPercent, 100, 400) / 100.0 : 1.0;
        var miniStrokePixels = 1.2 * Math.Clamp(PreviewForceVectorThicknessPercent, 100, 400) / 100.0;
        var forcePen = miniature ? new Pen(Brushes.Red, miniStrokePixels / scale) : ForcePen;

        if (!vectorsOnly)
        {
            for (var i = 0; i < source.NumPoints; i++)
            {
                var pointAngle = phase + (float)(2 * Math.PI / source.NumPoints * i);
                var x = (int)(centerX + source.Radius * Math.Cos(pointAngle));
                var y = (int)(centerY + source.Radius * Math.Sin(pointAngle));
                context.DrawLine(RodPen, virtualCenter, new Point(x, y));
            }

            var visualLimiterRadius = Math.Max(0, source.LimiterRadius) * LimiterGraphicScale;
            context.DrawEllipse(null, WhitePen, center, visualLimiterRadius, visualLimiterRadius);
            context.DrawEllipse(null, WhitePen, center, source.Radius + 10, source.Radius + 10);
            if (source.RollStabilizationActive)
            {
                // VSPn_RS_ANG is the post-limiter control-rod displacement vector.
                // The physical thrust produced by a Voith-Schneider propeller is
                // phase-shifted by 90 degrees and the sign of that shift depends
                // on rotor direction. Draw the commissioning ray as physical
                // thrust direction so the preview matches the installation:
                // CW  => RS_ANG + 90 deg, CCW => RS_ANG - 90 deg.
                var thrustAngleDegrees = source.RollStabilizationAngleDegrees +
                                         (source.DirectionCW ? 90.0 : -90.0);
                var rsRadians = thrustAngleDegrees * Math.PI / 180.0;
                var rsRadius = source.Radius + 10.0;
                var rsEnd = new Point(centerX + rsRadius * Math.Cos(rsRadians),
                                      centerY + rsRadius * Math.Sin(rsRadians));
                var rsPen = miniature ? new Pen(Brushes.Yellow, 1.5 / scale) : RollStabilizationPen;
                context.DrawLine(rsPen, center, rsEnd);
            }
            DrawPoint(context, centerX, centerY);
            DrawPoint(context, (int)Math.Round(virtualX), (int)Math.Round(virtualY));
        }

        double resultantX = 0;
        double resultantY = 0;
        for (var i = 0; i < source.NumPoints; i++)
        {
            var pointAngle = phase + (float)(2 * Math.PI / source.NumPoints * i);
            var x = (int)(centerX + source.Radius * Math.Cos(pointAngle));
            var y = (int)(centerY + source.Radius * Math.Sin(pointAngle));

            var lineAngle = (float)Math.Atan2(y - virtualY, x - virtualX);
            var standardAngle = (float)Math.Atan2(y - centerY, x - centerX);
            var deviationAngle = standardAngle - lineAngle;
            if (deviationAngle > Math.PI) deviationAngle -= 2 * (float)Math.PI;
            else if (deviationAngle < -Math.PI) deviationAngle += 2 * (float)Math.PI;

            var finPosition = new Point(x, y);
            if (!vectorsOnly)
                DrawFin(context, finPosition, lineAngle, source);

            if (!vectorsOnly && source.ShowDebug)
            {
                var angleText = $"ANG={lineAngle * 180 / Math.PI:F2} THR={deviationAngle * 180 / Math.PI:F2}";
                var text = new FormattedText(
                    angleText, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    DebugTypeface, 10, Brushes.White);
                context.DrawText(text, new Point(x + 10, y));
            }

            // The clipped miniature draws geometry, not its own red vectors. The
            // unclipped overlay draws the very same vectors, above both discs.
            if (HideForceVectors)
                continue;

            // Retain the original fin-force formula and limiting semantics. Length
            // multiplication only happens after computing the original vector.
            var deviationLineLength = deviationAngle * source.ForceLength;
            if (deviationLineLength > 100 + source.ForceLength)
                deviationLineLength = 100 + source.ForceLength;

            if (deviationLineLength < 100 + source.ForceLength && source.ForceScalePercent > 0)
            {
                var deviationLineAngle = source.DirectionCW ? lineAngle - (float)Math.PI : lineAngle;
                var scaledLength = deviationLineLength * Math.Clamp(source.ForceScalePercent, 0, 300)
                    / 100.0 * miniLength;
                var dx = scaledLength * Math.Cos(deviationLineAngle);
                var dy = scaledLength * Math.Sin(deviationLineAngle);
                var deviationEnd = new Point(x + dx, y + dy);
                context.DrawLine(forcePen, finPosition, deviationEnd);
                // Vector addition, never endpoint averaging or fin-position addition.
                // These are EXACTLY the displacement vectors drawn in red above.
                resultantX += dx;
                resultantY += dy;
            }
        }

        if (!HideForceVectors)
        {
            if (ShowResultantForce)
                DrawResultant(context, center, resultantX, resultantY, miniature, scale);
            if (ShowMappedThrust)
                DrawMappedThrust(context, center, source.MappedThrustDirectionDegrees,
                    source.MappedThrustMagnitude, source.Radius, miniature, scale, miniLength);
        }
    }

    private static void DrawResultant(DrawingContext context, Point center,
                                      double vectorX, double vectorY, bool miniature, double scale)
    {
        var magnitude = Math.Sqrt(vectorX * vectorX + vectorY * vectorY);
        // Do not draw a spurious arrow if all red vectors cancel or are disabled.
        if (magnitude < 0.001) return;

        var pen = miniature ? new Pen(Brushes.Lime, 1.8 / scale) : ResultantPen;
        var tip = new Point(center.X + vectorX, center.Y + vectorY);
        context.DrawLine(pen, center, tip);
        var forwardX = vectorX / magnitude;
        var forwardY = vectorY / magnitude;
        // Keep the arrowhead legible at the 52-px miniature size.
        var headLength = miniature ? 4.5 / scale : 9.0;
        var headHalfWidth = miniature ? 2.5 / scale : 5.0;
        var footX = tip.X - forwardX * headLength;
        var footY = tip.Y - forwardY * headLength;
        context.DrawLine(pen, tip,
            new Point(footX - forwardY * headHalfWidth, footY + forwardX * headHalfWidth));
        context.DrawLine(pen, tip,
            new Point(footX + forwardY * headHalfWidth, footY - forwardX * headHalfWidth));
    }

    private static void DrawMappedThrust(DrawingContext context, Point center,
                                         double directionDegrees, double magnitude,
                                         double radius, bool miniature, double scale,
                                         double miniatureLengthScale)
    {
        if (!double.IsFinite(directionDegrees) || !double.IsFinite(magnitude) || magnitude <= 0.001)
            return;

        // Firmware coordinates are vessel-body coordinates: 0° points to the bow
        // and 90° to starboard. The full VSP graphic marks bow at screen-up, so
        // convert that clockwise bearing to the normal screen X/Y axes. The vessel
        // preview's existing 90° transform then rotates this into its horizontal hull.
        var bearingRadians = (directionDegrees - 90.0) * Math.PI / 180.0;
        var length = (radius + 10.0) * Math.Clamp(magnitude, 0.0, 1.0) * miniatureLengthScale;
        var vectorX = Math.Cos(bearingRadians) * length;
        var vectorY = Math.Sin(bearingRadians) * length;
        var vectorMagnitude = Math.Sqrt(vectorX * vectorX + vectorY * vectorY);
        if (vectorMagnitude < 0.001) return;

        var pen = miniature ? new Pen(Brushes.Violet, 1.8 / scale) : MappedThrustPen;
        var tip = new Point(center.X + vectorX, center.Y + vectorY);
        context.DrawLine(pen, center, tip);

        var forwardX = vectorX / vectorMagnitude;
        var forwardY = vectorY / vectorMagnitude;
        var headLength = miniature ? 4.5 / scale : 9.0;
        var headHalfWidth = miniature ? 2.5 / scale : 5.0;
        var footX = tip.X - forwardX * headLength;
        var footY = tip.Y - forwardY * headLength;
        context.DrawLine(pen, tip,
            new Point(footX - forwardY * headHalfWidth, footY + forwardX * headHalfWidth));
        context.DrawLine(pen, tip,
            new Point(footX + forwardY * headHalfWidth, footY - forwardX * headHalfWidth));
    }

    private static void DrawPoint(DrawingContext context, int x, int y) =>
        context.DrawEllipse(Brushes.White, null, new Point(x + 0.5, y + 0.5), 2.5, 2.5);

    private static void DrawFin(DrawingContext context, Point position, float lineAngle,
                                VoithSchneiderPropellerControl renderer)
    {
        var image = renderer.FinImage;
        if (image is null || renderer.FinScaleFactor <= 0)
        {
            return;
        }

        var width = image.PixelSize.Width * renderer.FinScaleFactor;
        var height = image.PixelSize.Height * renderer.FinScaleFactor;
        var rotation = lineAngle - Math.PI / 2;
        using (context.PushTransform(Matrix.CreateRotation(rotation, position)))
        {
            context.DrawImage(image,
                new Rect(0, 0, image.PixelSize.Width, image.PixelSize.Height),
                new Rect(position.X - width / 2, position.Y - height / 2, width, height));
        }
    }
}
