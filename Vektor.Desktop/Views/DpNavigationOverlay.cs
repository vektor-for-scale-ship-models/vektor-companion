using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Mapsui;
using Mapsui.Extensions;
using Mapsui.Projections;
using Vektor.Desktop.Models;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Views;

public sealed class DpNavigationOverlay : Control
{
    private static readonly IBrush LabelBackground = Brush.Parse("#E616202B");
    private DpMapOptions _options = DpMapOptions.Default;
    private Pen _vesselPen = MakePen(DpMapOptions.Default.VesselHeading);
    private Pen _targetPen = MakePen(DpMapOptions.Default.TargetHeading);
    private Pen _distancePen = MakePen(DpMapOptions.Default.Distance);
    private Pen[] _trailPens = MakeTrailPens(DpMapOptions.Default);
    private Pen _guidePen = MakePen(DpMapOptions.Default.CrossTrackGuide, DashStyle.Dash);
    private Pen _crossTrackPen = MakePen(DpMapOptions.Default.CrossTrack, DashStyle.Dash);
    private Control? _vesselMiniature;
    private readonly ScaleTransform _miniatureScale = new();
    private readonly RotateTransform _miniatureRotation = new();
    private readonly TranslateTransform _miniaturePosition = new();
    internal NavigationMapReading Reading { get; set; }
    internal bool ShowCrossTrack { get; set; }
    internal bool ShowRecentTrack { get; set; }
    internal bool HasVesselMiniature { get; set; }
    internal IReadOnlyList<NavigationTrackSample> RecentTrack { get; set; } = [];
    internal Navigator? Navigator { get; set; }

    internal void SetVesselMiniature(Control miniature)
    {
        _vesselMiniature = miniature;
        miniature.RenderTransform = new TransformGroup { Children = { _miniatureScale, _miniatureRotation, _miniaturePosition } };
    }

    internal void ApplyOptions(DpMapOptions options)
    {
        _options = options;
        _vesselPen = MakePen(options.VesselHeading);
        _targetPen = MakePen(options.TargetHeading);
        _distancePen = MakePen(options.Distance);
        _trailPens = MakeTrailPens(options);
        _guidePen = MakePen(options.CrossTrackGuide, DashStyle.Dash);
        _crossTrackPen = MakePen(options.CrossTrack, DashStyle.Dash);
        RefreshViewport();
    }

    private static Pen MakePen(DpMapLine style, IDashStyle? dash = null) =>
        new(Brush.Parse(style.Color), (double)style.Width, dash);

    private static Pen[] MakeTrailPens(DpMapOptions options)
    {
        const int fadeSteps = 64;
        var color = Color.Parse(options.RecentTrack.Color);
        return Enumerable.Range(0, fadeSteps + 1).Select(step =>
        {
            var alpha = (byte)Math.Round(color.A * (double)options.TrackOpacityPercent / 100 * step / fadeSteps);
            return new Pen(new SolidColorBrush(Color.FromArgb(alpha, color.R, color.G, color.B)),
                (double)options.RecentTrack.Width);
        }).ToArray();
    }

    internal void RefreshViewport()
    {
        if (Dispatcher.UIThread.CheckAccess()) Refresh();
        else Dispatcher.UIThread.Post(Refresh, DispatcherPriority.Render);

        void Refresh()
        {
            UpdateVesselMiniature();
            InvalidateVisual();
        }
    }

    private void UpdateVesselMiniature()
    {
        if (_vesselMiniature is not { } miniature) return;
        if (!_options.ShowVesselMiniature || !HasVesselMiniature || Reading.Vessel is not { } vessel ||
            Reading.VesselHeading is not double heading ||
            Navigator?.Viewport is not { Resolution: > 0, Width: > 0, Height: > 0 } viewport)
        {
            miniature.IsVisible = false;
            return;
        }

        var anchor = Project(vessel.Latitude, vessel.Longitude);
        var center = Screen(viewport, anchor);
        var direction = HeadingDirection(viewport, anchor, center, heading);
        if (!double.IsFinite(center.X) || !double.IsFinite(center.Y) || !double.IsFinite(direction.Length) || direction.Length <= 0)
        {
            miniature.IsVisible = false;
            return;
        }

        miniature.Width = (double)_options.VesselMiniatureSize;
        miniature.Height = miniature.Width * (168d / 320);
        var referenceResolution = DpMapOptions.ResolutionForZoom(DpMapOptions.VesselMiniatureReferenceZoom);
        // Use a gentler scale than the basemap and keep the silhouette legible at low zoom.
        var scale = 0.35 + 0.65 * Math.Pow(referenceResolution / viewport.Resolution, 0.2);
        _miniatureScale.ScaleX = _miniatureScale.ScaleY = scale;
        _miniaturePosition.X = center.X - miniature.Width / 2;
        _miniaturePosition.Y = center.Y - miniature.Height / 2;
        _miniatureRotation.Angle = Math.Atan2(direction.Y, direction.X) * 180 / Math.PI;
        miniature.IsVisible = true;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (Navigator?.Viewport is not { Resolution: > 0 } viewport || !double.IsFinite(viewport.Resolution) ||
            Bounds.Width <= 0 || Bounds.Height <= 0) return;
        var clip = new Rect(Bounds.Size).Inflate(2);
        MPoint? vessel = Reading.Vessel is { } actual ? Project(actual.Latitude, actual.Longitude) : null;
        MPoint? target = Reading.Target is { } captured ? Project(captured.Latitude, captured.Longitude) : null;
        if (ShowRecentTrack && vessel is not null)
            DrawRecentTrack(vessel);
        var distanceAnchor = vessel is not null && target is not null
            ? DrawTrackLine(vessel, target, _distancePen) : null;
        if (vessel is not null && target is not null && ShowCrossTrack && Reading.CrossTrack is { } track)
        {
            var foot = Project(track.Latitude, track.Longitude);
            DrawTrackLine(target, foot, _guidePen);
            DrawTrackLine(vessel, foot, _crossTrackPen);
        }
        if (target is not null && Reading.TargetHeading is double targetHeading)
            DrawHeading(target, targetHeading, _targetPen, (double)_options.TargetHeadingLength, 11);
        if (_vesselMiniature?.IsVisible != true && vessel is not null && Reading.VesselHeading is double vesselHeading)
            DrawHeading(vessel, vesselHeading, _vesselPen, (double)_options.VesselHeadingLength, 7);
        if (distanceAnchor is { } anchor && Reading.DistanceMeters is double distance)
            DrawDistanceLabel(anchor, distance);

        Point? DrawTrackLine(MPoint from, MPoint to, Pen pen)
        {
            const double worldWidth = 2 * Math.PI * 6_378_137;
            var offset = Math.Round((from.X - to.X) / worldWidth) * worldWidth;
            var midpoint = DrawClipped(pen, Screen(viewport, from), Screen(viewport, new MPoint(to.X + offset, to.Y)));
            if (offset != 0)
            {
                var wrappedMidpoint = DrawClipped(pen, Screen(viewport, new MPoint(from.X - offset, from.Y)), Screen(viewport, to));
                midpoint ??= wrappedMidpoint;
            }
            return midpoint;
        }

        void DrawRecentTrack(MPoint liveVessel)
        {
            var now = DateTimeOffset.UtcNow;
            var duration = (double)_options.TrackSeconds;
            MPoint? previous = null;
            foreach (var sample in RecentTrack)
            {
                var age = (now - sample.ReceivedAt).TotalSeconds / duration;
                if (age >= 1) continue;
                var point = Project(sample.Position.Latitude, sample.Position.Longitude);
                if (previous is not null)
                {
                    var fade = (int)Math.Round((1 - Math.Max(0, age)) * (_trailPens.Length - 1));
                    if (fade > 0) DrawTrackLine(previous, point, _trailPens[fade]);
                }
                previous = point;
            }
            if (previous is not null)
                DrawTrackLine(previous, liveVessel, _trailPens[^1]);
        }

        void DrawDistanceLabel(Point anchor, double metres)
        {
            var text = new FormattedText($"{metres:F2} m", CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight, Typeface.Default, (double)_options.DistanceLabelSize, Brushes.White);
            const double padding = 4;
            var width = text.Width + padding * 2;
            var height = text.Height + padding * 2;
            if (width > Bounds.Width || height > Bounds.Height) return;
            var x = Math.Clamp(anchor.X - width / 2, 0, Bounds.Width - width);
            var offset = (double)_options.DistanceLabelOffset;
            var y = anchor.Y + offset;
            if (y + height > Bounds.Height) y = anchor.Y - height - offset;
            y = Math.Clamp(y, 0, Bounds.Height - height);
            context.DrawRectangle(LabelBackground, null, new Rect(x, y, width, height), 3, 3);
            context.DrawText(text, new Point(x + padding, y + padding));
        }

        void DrawHeading(MPoint anchor, double heading, Pen pen, double length, double markerRadius)
        {
            var start = Screen(viewport, anchor);
            var delta = HeadingDirection(viewport, anchor, start, heading);
            if (!clip.Inflate(length).Contains(start) || delta.Length <= 0 || !double.IsFinite(delta.Length)) return;
            var direction = delta / delta.Length;
            var normal = new Vector(-direction.Y, direction.X);
            var tip = start + direction * length;
            var shoulder = tip - direction * Math.Min((double)_options.ArrowheadLength, length - markerRadius);
            var halfWidth = (double)_options.ArrowheadHalfWidth;
            DrawClipped(pen, start + direction * markerRadius, tip);
            DrawClipped(pen, tip, shoulder + normal * halfWidth);
            DrawClipped(pen, tip, shoulder - normal * halfWidth);
        }

        Point? DrawClipped(Pen pen, Point from, Point to)
        {
            if (!TryClipLine(clip, ref from, ref to)) return null;
            if (from != to) context.DrawLine(pen, from, to);
            return new Point((from.X + to.X) / 2, (from.Y + to.Y) / 2);
        }
    }

    private static Point Screen(Viewport viewport, MPoint point)
    {
        var screen = viewport.WorldToScreen(point);
        return new Point(screen.X, screen.Y);
    }

    private static Vector HeadingDirection(Viewport viewport, MPoint anchor, Point start, double heading)
    {
        var (east, north) = Math.SinCos(heading * Math.PI / 180);
        var forward = Screen(viewport, new MPoint(anchor.X + east * viewport.Resolution, anchor.Y + north * viewport.Resolution));
        return forward - start;
    }

    internal static bool TryClipLine(Rect bounds, ref Point from, ref Point to)
    {
        var dx = to.X - from.X;
        var dy = to.Y - from.Y;
        var start = 0d;
        var end = 1d;
        if (!double.IsFinite(from.X) || !double.IsFinite(from.Y) || !double.IsFinite(dx) || !double.IsFinite(dy) ||
            !ClipAxis(from.X, dx, bounds.Left, bounds.Right, ref start, ref end) ||
            !ClipAxis(from.Y, dy, bounds.Top, bounds.Bottom, ref start, ref end)) return false;

        to = new Point(Math.Clamp(from.X + dx * end, bounds.Left, bounds.Right),
            Math.Clamp(from.Y + dy * end, bounds.Top, bounds.Bottom));
        from = new Point(Math.Clamp(from.X + dx * start, bounds.Left, bounds.Right),
            Math.Clamp(from.Y + dy * start, bounds.Top, bounds.Bottom));
        return true;
    }

    private static bool ClipAxis(double origin, double delta, double min, double max, ref double start, ref double end)
    {
        if (delta == 0) return origin >= min && origin <= max;
        var a = (min - origin) / delta;
        var b = (max - origin) / delta;
        start = Math.Max(start, Math.Min(a, b));
        end = Math.Min(end, Math.Max(a, b));
        return start <= end;
    }

    private static MPoint Project(double latitude, double longitude)
    {
        var (x, y) = SphericalMercator.FromLonLat(longitude, Math.Clamp(latitude, -85.05112878, 85.05112878));
        return new MPoint(x, y);
    }
}
