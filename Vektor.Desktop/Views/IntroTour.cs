using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.VisualTree;
using Vektor.Desktop.Localization;

namespace Vektor.Desktop.Views;

internal sealed class IntroTour : Canvas
{
    private static readonly IBrush Scrim = new SolidColorBrush(Color.FromArgb(120, 0, 0, 0));
    private static readonly IBrush Outline = new SolidColorBrush(Color.Parse("#80D4FF"));
    private const double MarginSize = 12;
    private const double CardWidth = 340;

    private readonly (Control Target, string Key)[] _steps;
    private readonly Border[] _shade = Enumerable.Range(0, 4)
        .Select(_ => new Border { Background = Scrim }).ToArray();
    private readonly Border _outline = new() { BorderBrush = Outline, BorderThickness = new Thickness(2) };
    private readonly Border _card;
    private readonly TextBlock _title = new() { FontSize = 17, FontWeight = FontWeight.SemiBold };
    private readonly TextBlock _description = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Button _next = new() { Classes = { "primary" } };
    private int _index = -1;

    public event Action? Dismissed;

    public IntroTour((Control Target, string Key)[] steps)
    {
        _steps = steps;
        Background = Brushes.Transparent;
        ClipToBounds = true;
        ZIndex = 1000;
        KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.Cycle);

        var skip = new Button { Content = UiLanguage.ResourceText("IntroSkip") };
        skip.Click += (_, _) => Dismissed?.Invoke();
        _next.Click += (_, _) => Advance();
        var actions = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
            Spacing = 8,
            Children = { skip, _next }
        };
        _card = new Border
        {
            Padding = new Thickness(16),
            CornerRadius = new CornerRadius(8),
            BorderBrush = Outline,
            BorderThickness = new Thickness(1),
            Child = new StackPanel { Spacing = 10, Children = { _title, _description, actions } }
        };
        _card[!BackgroundProperty] = new DynamicResourceExtension("VektorWindowBrush");
        Children.AddRange(_shade);
        Children.Add(_outline);
        Children.Add(_card);
        Loaded += (_, _) =>
        {
            Advance();
            _next.Focus();
        };
        LayoutUpdated += (_, _) => PositionCard();
    }

    private void Advance()
    {
        do { _index++; }
        while (_index < _steps.Length && !_steps[_index].Target.IsEffectivelyVisible);

        if (_index == _steps.Length)
        {
            Dismissed?.Invoke();
            return;
        }

        var key = _steps[_index].Key;
        _title.Text = UiLanguage.ResourceText(key + "Title");
        _description.Text = UiLanguage.ResourceText(key + "Description");
        _next.Content = UiLanguage.ResourceText(_steps.Skip(_index + 1).Any(step => step.Target.IsEffectivelyVisible)
            ? "IntroNext" : "IntroDone");
        PositionCard();
    }

    private void PositionCard()
    {
        if (_index < 0 || _index >= _steps.Length || Bounds.Width <= 0 || Bounds.Height <= 0) return;
        var target = _steps[_index].Target;
        var viewport = new Rect(Bounds.Size);
        var spotlight = target.IsEffectivelyVisible && target.TranslatePoint(default, this) is { } origin
            ? new Rect(origin, target.Bounds.Size).Inflate(4).Intersect(viewport)
            : default;
        PositionShade(viewport, spotlight);

        var width = Math.Clamp(Bounds.Width - 2 * MarginSize, 0, CardWidth);
        _card.Width = width;
        _card.Measure(new Size(width, double.PositiveInfinity));
        var height = _card.DesiredSize.Height;
        var maxLeft = Math.Max(MarginSize, Bounds.Width - width - MarginSize);
        var maxTop = Math.Max(MarginSize, Bounds.Height - height - MarginSize);
        var left = spotlight.Width > 0 ? spotlight.X : (Bounds.Width - width) / 2;
        var top = spotlight.Width > 0 ? spotlight.Bottom + MarginSize : (Bounds.Height - height) / 2;
        if (spotlight.Width > 0 && top > maxTop)
            top = spotlight.Top - height - MarginSize;
        SetLeft(_card, Math.Clamp(left, MarginSize, maxLeft));
        SetTop(_card, Math.Clamp(top, MarginSize, maxTop));
    }

    private void PositionShade(Rect viewport, Rect spotlight)
    {
        if (spotlight.Width <= 0 || spotlight.Height <= 0) spotlight = default;
        Place(_shade[0], new Rect(0, 0, viewport.Width, spotlight.Top));
        Place(_shade[1], new Rect(0, spotlight.Bottom, viewport.Width, viewport.Height - spotlight.Bottom));
        Place(_shade[2], new Rect(0, spotlight.Top, spotlight.Left, spotlight.Height));
        Place(_shade[3], new Rect(spotlight.Right, spotlight.Top, viewport.Width - spotlight.Right, spotlight.Height));
        Place(_outline, spotlight);
    }

    private static void Place(Control control, Rect bounds)
    {
        control.Width = bounds.Width;
        control.Height = bounds.Height;
        SetLeft(control, bounds.X);
        SetTop(control, bounds.Y);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key != Key.Escape) return;
        e.Handled = true;
        Dismissed?.Invoke();
    }
}
