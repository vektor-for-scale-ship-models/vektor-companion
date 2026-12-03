using System.Collections.Concurrent;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Vektor.Desktop.Localization;
using Vektor.Desktop.Services;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Windows;

/// <summary>
/// Desktop-only modeless time plot for one numeric field from one MAVLink stream.
/// It observes the existing inspector capture and never owns a transport/parser.
/// </summary>
public sealed class MavlinkFieldPlotWindow : Window
{
    private const int MaxSamples = 100_000;
    private readonly MavlinkInspectorViewModel _inspector;
    private readonly string _streamKey;
    private readonly string _fieldName;
    private readonly string _units;
    private readonly ConcurrentQueue<MavlinkPlotSample> _pending = new();
    private readonly List<MavlinkPlotSample> _samples = [];
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private readonly MavlinkFieldPlotControl _plot = new() { MinHeight = 260 };
    private readonly TextBlock _valueText = new();
    private readonly TextBlock _rangeText = new();
    private readonly TextBlock _statusText = new();
    private readonly Button _pauseButton = new();
    private readonly ComboBox _windowPicker = new();
    private bool _paused;
    private double? _visibleSeconds = 30;

    private sealed record PlotWindowOption(string Label, double? Seconds)
    {
        public override string ToString() => Label;
    }

    public MavlinkFieldPlotWindow(
        MavlinkInspectorViewModel inspector,
        MavlinkMessageRow stream,
        MavlinkInspectorField field)
    {
        _inspector = inspector;
        _streamKey = stream.Key;
        _fieldName = field.Name;
        _units = field.Units;

        Title = $"{UiLanguage.Text("MAVLink field plot")} · {stream.Name}.{field.Name}";
        Width = 920;
        Height = 560;
        MinWidth = 620;
        MinHeight = 400;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        if (new ApplicationSettingsStore().LoadThemeMode() == "MFD") Classes.Add("mfd");

        foreach (var packet in stream.History)
            TryAppendPacket(packet, _samples);

        var heading = new TextBlock
        {
            Text = $"{stream.Name} ({stream.MessageId}) · {field.Name}" + (string.IsNullOrWhiteSpace(_units) ? "" : $" [{_units}]"),
            FontWeight = FontWeight.SemiBold,
            FontSize = 16,
            VerticalAlignment = VerticalAlignment.Center
        };
        var source = new TextBlock
        {
            Text = stream.Source + (string.IsNullOrWhiteSpace(stream.Parameter) ? "" : $" · {stream.Parameter}"),
            Opacity = 0.72,
            VerticalAlignment = VerticalAlignment.Center
        };

        _pauseButton.Content = UiLanguage.Text("Pause");
        _pauseButton.Click += (_, _) =>
        {
            _paused = !_paused;
            _pauseButton.Content = UiLanguage.Text(_paused ? "Resume" : "Pause");
            RefreshDisplay();
        };

        var clearButton = new Button { Content = UiLanguage.Text("Clear") };
        clearButton.Click += (_, _) =>
        {
            _samples.Clear();
            while (_pending.TryDequeue(out _)) { }
            RefreshDisplay();
        };

        var options = new[]
        {
            new PlotWindowOption("10 s", 10),
            new PlotWindowOption("30 s", 30),
            new PlotWindowOption("1 min", 60),
            new PlotWindowOption("5 min", 300),
            new PlotWindowOption(UiLanguage.Text("All retained"), null)
        };
        _windowPicker.ItemsSource = options;
        _windowPicker.SelectedIndex = 1;
        _windowPicker.MinWidth = 112;
        _windowPicker.SelectionChanged += (_, _) =>
        {
            if (_windowPicker.SelectedItem is PlotWindowOption option)
            {
                _visibleSeconds = option.Seconds;
                RefreshDisplay();
            }
        };

        var controls = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };
        controls.Children.Add(new TextBlock
        {
            Text = UiLanguage.Text("Time window"),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0)
        });
        controls.Children.Add(_windowPicker);
        controls.Children.Add(_pauseButton);
        controls.Children.Add(clearButton);

        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 0, 0, 8) };
        var identity = new StackPanel { Spacing = 2 };
        identity.Children.Add(heading);
        identity.Children.Add(source);
        Grid.SetColumn(identity, 0);
        Grid.SetColumn(controls, 1);
        header.Children.Add(identity);
        header.Children.Add(controls);

        var plotBorder = new Border
        {
            BorderThickness = new Thickness(1),
            BorderBrush = Brushes.Gray,
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(4),
            Child = _plot
        };

        var stats = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 8, 0, 0) };
        var leftStats = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16 };
        leftStats.Children.Add(_valueText);
        leftStats.Children.Add(_rangeText);
        Grid.SetColumn(leftStats, 0);
        Grid.SetColumn(_statusText, 1);
        stats.Children.Add(leftStats);
        stats.Children.Add(_statusText);

        var root = new Grid
        {
            Margin = new Thickness(12),
            RowDefinitions = new RowDefinitions("Auto,*,Auto")
        };
        Grid.SetRow(header, 0);
        Grid.SetRow(plotBorder, 1);
        Grid.SetRow(stats, 2);
        root.Children.Add(header);
        root.Children.Add(plotBorder);
        root.Children.Add(stats);
        Content = root;

        _inspector.PacketCaptured += PacketCaptured;
        _timer.Tick += (_, _) => FlushPending();
        _timer.Start();
        Closed += (_, _) =>
        {
            _timer.Stop();
            _inspector.PacketCaptured -= PacketCaptured;
        };

        RefreshDisplay();
    }

    private void PacketCaptured(IncomingMavlinkPacket packet)
    {
        if (MavlinkInspectorViewModel.StreamKey(packet) != _streamKey) return;
        var field = MavlinkMessageInspector.Decode(packet).FirstOrDefault(candidate => candidate.Name == _fieldName);
        if (field?.NumericValue is { } value && double.IsFinite(value))
            _pending.Enqueue(new MavlinkPlotSample(packet.ReceivedAt, value));
    }

    private void FlushPending()
    {
        while (_pending.TryDequeue(out var sample)) _samples.Add(sample);
        if (_samples.Count > MaxSamples)
            _samples.RemoveRange(0, _samples.Count - MaxSamples);
        // Pause freezes the visual only. Capture remains bounded and catches up on resume.
        if (!_paused) RefreshDisplay();
    }

    private void TryAppendPacket(IncomingMavlinkPacket packet, List<MavlinkPlotSample> target)
    {
        var field = MavlinkMessageInspector.Decode(packet).FirstOrDefault(candidate => candidate.Name == _fieldName);
        if (field?.NumericValue is { } value && double.IsFinite(value))
            target.Add(new MavlinkPlotSample(packet.ReceivedAt, value));
    }

    private void RefreshDisplay()
    {
        IReadOnlyList<MavlinkPlotSample> visible;
        if (_visibleSeconds is { } seconds && _samples.Count > 0)
        {
            var cutoff = _samples[^1].ReceivedAt - TimeSpan.FromSeconds(seconds);
            var start = _samples.FindIndex(sample => sample.ReceivedAt >= cutoff);
            if (start < 0) start = _samples.Count;
            visible = _samples.GetRange(start, _samples.Count - start).ToArray();
        }
        else visible = _samples.ToArray();

        _plot.Samples = visible;
        _plot.InvalidateVisual();

        if (visible.Count == 0)
        {
            _valueText.Text = UiLanguage.Text("Waiting for samples…");
            _rangeText.Text = "";
            _statusText.Text = _paused ? UiLanguage.Text("Paused") : UiLanguage.Text("Live");
            return;
        }

        var current = visible[^1].Value;
        var minimum = visible.Min(sample => sample.Value);
        var maximum = visible.Max(sample => sample.Value);
        var suffix = string.IsNullOrWhiteSpace(_units) ? "" : $" {_units}";
        _valueText.Text = $"{UiLanguage.Text("Current")}: {Format(current)}{suffix}";
        _rangeText.Text = $"{UiLanguage.Text("Min")}: {Format(minimum)}   {UiLanguage.Text("Max")}: {Format(maximum)}{suffix}";
        _statusText.Text = $"{visible.Count:N0} {UiLanguage.Text("samples")} · {(_paused ? UiLanguage.Text("Paused") : UiLanguage.Text("Live"))}";
    }

    private static string Format(double value) => value.ToString("G8", CultureInfo.InvariantCulture);
}

public readonly record struct MavlinkPlotSample(DateTimeOffset ReceivedAt, double Value);

/// <summary>Small dependency-free plot surface used only by the detached desktop window.</summary>
public sealed class MavlinkFieldPlotControl : Control
{
    private static readonly Pen PlotPen = new(Brushes.DodgerBlue, 1.6);
    public IReadOnlyList<MavlinkPlotSample> Samples { get; set; } = [];

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var plot = new Rect(58, 12, Math.Max(0, Bounds.Width - 72), Math.Max(0, Bounds.Height - 40));
        if (plot.Width < 20 || plot.Height < 20) return;

        var foreground = this.TryFindResource("VektorTextBrush", out var brush) && brush is IBrush b ? b : Brushes.Gray;
        void Text(string text, double x, double y) => context.DrawText(new FormattedText(text,
            CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 11, foreground), new Point(x, y));

        var grid = new Pen(Brushes.Gray, 0.5);
        for (var line = 0; line <= 4; line++)
        {
            var y = plot.Top + plot.Height * line / 4;
            context.DrawLine(grid, new Point(plot.Left, y), new Point(plot.Right, y));
        }

        if (Samples.Count == 0)
        {
            Text(UiLanguage.Text("Waiting for samples…"), plot.Left + 10, plot.Top + 12);
            return;
        }

        var min = Samples.Min(sample => sample.Value);
        var max = Samples.Max(sample => sample.Value);
        if (!double.IsFinite(min) || !double.IsFinite(max)) return;
        var span = max - min;
        if (span <= Math.Max(1e-12, Math.Abs(max) * 1e-12))
        {
            var pad = Math.Max(1.0, Math.Abs(max) * 0.05);
            min -= pad;
            max += pad;
            span = max - min;
        }
        else
        {
            var pad = span * 0.05;
            min -= pad;
            max += pad;
            span = max - min;
        }

        Text(FormatAxis(max), 2, plot.Top - 2);
        Text(FormatAxis((min + max) / 2), 2, plot.Top + plot.Height / 2 - 7);
        Text(FormatAxis(min), 2, plot.Bottom - 13);

        var firstTime = Samples[0].ReceivedAt;
        var lastTime = Samples[^1].ReceivedAt;
        var seconds = Math.Max(0.001, (lastTime - firstTime).TotalSeconds);
        Text(firstTime.ToLocalTime().ToString("HH:mm:ss"), plot.Left, plot.Bottom + 5);
        Text(lastTime.ToLocalTime().ToString("HH:mm:ss"), Math.Max(plot.Left, plot.Right - 50), plot.Bottom + 5);

        using (context.PushClip(plot))
        {
            Point? previous = null;
            var stride = Math.Max(1, Samples.Count / Math.Max(1, (int)plot.Width * 2));
            for (var index = 0; index < Samples.Count; index += stride)
            {
                var sample = Samples[index];
                var x = plot.Left + (sample.ReceivedAt - firstTime).TotalSeconds / seconds * plot.Width;
                var y = plot.Bottom - (sample.Value - min) / span * plot.Height;
                var point = new Point(x, y);
                if (previous is { } prior) context.DrawLine(PlotPen, prior, point);
                previous = point;
            }
            if (Samples.Count > 1 && (Samples.Count - 1) % stride != 0 && previous is { } lastPoint)
            {
                var sample = Samples[^1];
                var point = new Point(plot.Right, plot.Bottom - (sample.Value - min) / span * plot.Height);
                context.DrawLine(PlotPen, lastPoint, point);
            }
        }
    }

    private static string FormatAxis(double value) => value.ToString("G5", CultureInfo.InvariantCulture);
}
