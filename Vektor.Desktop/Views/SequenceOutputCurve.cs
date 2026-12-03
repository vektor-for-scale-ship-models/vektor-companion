using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Vektor.Desktop.Models;

namespace Vektor.Desktop.Views;

// The preview uses exact segment endpoints, including instantaneous Set/From jumps.
// It remains useful while stopped and never samples or changes simulated playback.
internal sealed class SequenceOutputCurve : Control
{
    public required SequenceLane Lane { get; init; }
    public IReadOnlyList<SequenceBlock>? Preview { get; set; }
    public double Scale { get; init; }
    public double Inset { get; init; }
    public double GridSpacing { get; init; }
    public IBrush Stroke { get; init; } = Brushes.DeepSkyBlue;
    public IBrush GridBrush { get; init; } = Brushes.Gray;
    public IBrush MarkerOutline { get; init; } = Brushes.Transparent;
    public IBrush MarkerBrush { get; init; } = Brushes.Orange;
    public int SelectedBlock { get; set; } = -1;
    public double? Elapsed { get; set; }
    public int Output { get; set; }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var top = 12d;
        var bottom = Math.Max(top + 1, Bounds.Height - 13);
        var minimum = Lane.Output == SequenceOutputKind.Servo ? 1000 : 0;
        var range = Lane.Output == SequenceOutputKind.Servo ? 1000d : 1;
        double Y(int value) => bottom - Math.Clamp((value - minimum) / range, 0, 1) * (bottom - top);
        using (context.PushOpacity(0.25))
        {
            foreach (var y in new[] { top, (top + bottom) / 2, bottom })
                context.DrawLine(new Pen(GridBrush), new Point(Inset, y), new Point(Bounds.Width, y));
            if (GridSpacing > 0)
                for (var x = Inset; x < Bounds.Width; x += GridSpacing)
                    context.DrawLine(new Pen(GridBrush), new Point(x, 0), new Point(x, Bounds.Height));
        }

        var blocks = Preview ?? Lane.Blocks;
        var points = new List<Point> { new(Inset, Y(Lane.IdleValue)) };
        var time = 0;
        var value = Lane.IdleValue;
        for (var index = 0; index < blocks.Count; index++)
        {
            var block = blocks[index];
            var start = Inset + time * Scale;
            if (index == SelectedBlock)
            {
                using (context.PushOpacity(0.10))
                    context.FillRectangle(Stroke, new Rect(start, 0, block.DurationMs * Scale, Bounds.Height));
            }
            if (block.Kind != SequenceBlockKind.Wait)
            {
                value = block.Kind == SequenceBlockKind.Ramp ? block.From : block.To;
                points.Add(new Point(start, Y(value)));
            }
            time += block.DurationMs;
            if (block.Kind == SequenceBlockKind.Ramp) value = block.To;
            points.Add(new Point(Inset + time * Scale, Y(value)));
        }
        if (blocks.Count > 0)
        {
            var line = new StreamGeometry();
            using (var geometry = line.Open())
            {
                geometry.BeginFigure(points[0], false);
                foreach (var point in points.Skip(1)) geometry.LineTo(point);
                geometry.EndFigure(false);
            }
            var fill = new StreamGeometry();
            using (var geometry = fill.Open())
            {
                geometry.BeginFigure(new Point(Inset, bottom), true);
                foreach (var point in points) geometry.LineTo(point);
                geometry.LineTo(new Point(points[^1].X, bottom));
                geometry.EndFigure(true);
            }
            using (context.PushOpacity(0.17)) context.DrawGeometry(Stroke, null, fill);
            using (context.PushOpacity(0.12)) context.DrawGeometry(null, new Pen(Stroke, 5), line);
            context.DrawGeometry(null, new Pen(Stroke, 1.8), line);
        }
        if (Elapsed is { } elapsed)
            context.DrawEllipse(MarkerBrush, new Pen(MarkerOutline, 1.5),
                new Point(Inset + elapsed * Scale, Y(Output)), 4, 4);
    }

    public static string RangeLabel(SequenceOutputKind kind) => kind == SequenceOutputKind.Servo
        ? "1000–2000 µs"
        : $"{ViewModels.SequencerText.Get("Off")} / {ViewModels.SequencerText.Get("On")}";
}
