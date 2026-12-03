using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Vektor.Desktop.Views;

public sealed class ArtificialHorizonControl : Control
{
    public static readonly StyledProperty<double> RollProperty = AvaloniaProperty.Register<ArtificialHorizonControl, double>(nameof(Roll));
    public static readonly StyledProperty<double> PitchProperty = AvaloniaProperty.Register<ArtificialHorizonControl, double>(nameof(Pitch));
    public static readonly StyledProperty<double> YawProperty = AvaloniaProperty.Register<ArtificialHorizonControl, double>(nameof(Yaw));
    public double Roll { get => GetValue(RollProperty); set => SetValue(RollProperty, value); }
    public double Pitch { get => GetValue(PitchProperty); set => SetValue(PitchProperty, value); }
    public double Yaw { get => GetValue(YawProperty); set => SetValue(YawProperty, value); }
    static ArtificialHorizonControl() => AffectsRender<ArtificialHorizonControl>(RollProperty, PitchProperty, YawProperty);

    private static LinearGradientBrush Gradient(string top, string bottom) => new()
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        GradientStops = new GradientStops { new(Color.Parse(top), 0), new(Color.Parse(bottom), 1) }
    };
    private static readonly IBrush Sky = Gradient("#10385E", "#8EC7DF");
    private static readonly IBrush Ground = Gradient("#8A7450", "#302B24");
    private static readonly Pen GridPen = new(new SolidColorBrush(Color.Parse("#708DE0CC")), 1);
    private static readonly Pen CompassShadow = new(Brushes.Black, 5);
    private static readonly Pen CompassPen = new(Brushes.White, 2);
    // Upright strokes in each marker's local plane, with Y measured above the ground.
    private static readonly (double East, double North, Point[] Strokes)[] CompassMarkers =
    {
        (0, 40, new[] { new Point(-1, 0), new Point(-1, 3), new Point(1, 0), new Point(1, 3) }), // N
        (40, 0, new[] { new Point(1, 0), new Point(-1, 0), new Point(-1, 3), new Point(1, 3),
            new Point(-1, 3), new Point(-1, 1.5), new Point(0.6, 1.5) }), // E
        (0, -40, new[] { new Point(1, 3), new Point(-1, 3), new Point(-1, 1.5), new Point(1, 1.5),
            new Point(1, 0), new Point(-1, 0) }), // S
        (-40, 0, new[] { new Point(-1.4, 3), new Point(-0.7, 0), new Point(0, 1.5),
            new Point(0.7, 0), new Point(1.4, 3) }) // W
    };

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (Bounds.Width <= 0 || Bounds.Height <= 0) return;
        var rect = new Rect(Bounds.Size);
        using var clip = context.PushClip(rect);
        context.DrawRectangle(Sky, null, rect);
        if (!double.IsFinite(Roll) || !double.IsFinite(Pitch) || !double.IsFinite(Yaw)) return;
        const double radians = Math.PI / 180;
        var (sr, cr) = Math.SinCos(Roll * radians);
        var (sp, cp) = Math.SinCos(Pitch * radians);
        var (sy, cy) = Math.SinCos(Yaw * radians);
        var cx = Bounds.Width / 2;
        var centerY = Bounds.Height / 2;
        var focal = Bounds.Width * 0.8;

        // Intersect the screen with the ground-facing half of the world.
        // This remains well-defined at vertical pitch and when inverted.
        double GroundSide(Point p) => cp * (sr * (p.X - cx) + cr * (p.Y - centerY)) - focal * sp;
        var corners = new[] { new Point(0, 0), new Point(rect.Width, 0), new Point(rect.Width, rect.Height), new Point(0, rect.Height) };
        var polygon = new List<Point>();
        var horizon = new List<Point>();
        for (var i = 0; i < corners.Length; i++)
        {
            var a = corners[i]; var b = corners[(i + 1) % corners.Length];
            var da = GroundSide(a); var db = GroundSide(b);
            if (da >= 0) polygon.Add(a);
            if ((da >= 0) != (db >= 0))
            {
                var intersection = a + (b - a) * (da / (da - db));
                polygon.Add(intersection);
                horizon.Add(intersection);
            }
        }
        if (polygon.Count >= 3)
        {
            var geometry = new StreamGeometry();
            using (var path = geometry.Open())
            {
                path.BeginFigure(polygon[0], true);
                foreach (var p in polygon.Skip(1)) path.LineTo(p);
                path.EndFigure(true);
            }
            context.DrawGeometry(Ground, null, geometry);
        }

        (double X, double Y, double Z) Camera(double east, double north, double up = 0)
        {
            var right = east * cy - north * sy;
            var forward = east * sy + north * cy;
            var vertical = (up - 1.5) * cp - forward * sp;
            return (right * cr - vertical * sr, -right * sr - vertical * cr, forward * cp + (up - 1.5) * sp);
        }
        Point Project((double X, double Y, double Z) p) => new(cx + focal * p.X / p.Z, centerY + focal * p.Y / p.Z);
        void Line(double ax, double ay, double bx, double by, double az = 0, double bz = 0, Pen? pen = null)
        {
            var a = Camera(ax, ay, az); var b = Camera(bx, by, bz);
            const double near = 0.15;
            if (a.Z < near && b.Z < near) return;
            if (a.Z < near)
            {
                var t = (near - a.Z) / (b.Z - a.Z);
                a = (a.X + t * (b.X - a.X), a.Y + t * (b.Y - a.Y), near);
            }
            if (b.Z < near)
            {
                var t = (near - b.Z) / (a.Z - b.Z);
                b = (b.X + t * (a.X - b.X), b.Y + t * (a.Y - b.Y), near);
            }
            context.DrawLine(pen ?? GridPen, Project(a), Project(b));
        }
        for (var n = -60; n <= 60; n += 4)
        {
            Line(n, -60, n, 60);
            Line(-60, n, 60, n);
        }
        if (horizon.Count == 2)
            context.DrawLine(new Pen(Brushes.White, 2), horizon[0], horizon[1]);

        // The letters float above fixed compass positions on the distant ground grid.
        // Their strokes share the grid's camera, perspective, and near-plane clipping.
        foreach (var pen in new[] { CompassShadow, CompassPen })
        foreach (var (east, north, strokes) in CompassMarkers)
        {
            const double compassAltitude = 4;
            var tangentEast = north / 40;
            var tangentNorth = -east / 40;
            for (var i = 1; i < strokes.Length; i++)
            {
                var a = strokes[i - 1];
                var b = strokes[i];
                Line(east + tangentEast * a.X, north + tangentNorth * a.X,
                    east + tangentEast * b.X, north + tangentNorth * b.X,
                    a.Y + compassAltitude, b.Y + compassAltitude, pen);
            }
        }

        // Fixed aircraft reference stays centered while the world moves around it.
        var shadow = new Pen(Brushes.Black, 6);
        var marker = new Pen(Brushes.Gold, 3);
        foreach (var pen in new[] { shadow, marker })
        {
            context.DrawLine(pen, new(cx - 65, centerY), new(cx - 18, centerY));
            context.DrawLine(pen, new(cx - 18, centerY), new(cx, centerY + 9));
            context.DrawLine(pen, new(cx, centerY + 9), new(cx + 18, centerY));
            context.DrawLine(pen, new(cx + 18, centerY), new(cx + 65, centerY));
        }
        context.DrawEllipse(Brushes.White, null, new Point(cx, centerY), 2, 2);
    }
}
