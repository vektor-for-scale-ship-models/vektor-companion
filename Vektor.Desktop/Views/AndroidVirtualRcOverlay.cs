using System.ComponentModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Vektor.Desktop.Localization;
using Vektor.Desktop.Services;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Views;

/// <summary>Android-only in-app bubble. Empty canvas space passes touches to the app.</summary>
public sealed class AndroidVirtualRcOverlay : Canvas
{
    private readonly Border _bubble;
    private readonly TextBlock _bubbleText;
    private readonly Border _panel;
    private readonly StackPanel _panelBody;
    private VirtualRcController? _controller;
    private MainWindowViewModel? _vehicle;
    private IPointer? _dragPointer;
    private Control? _dragTarget;
    private Point _press;
    private Point _origin;
    private bool _moved;
    private bool _expanded;
    private bool _placed;

    private static string L(string key) => UiLanguage.ResourceText(key);

    public AndroidVirtualRcOverlay()
    {
        IsVisible = false;
        ClipToBounds = true;
        _bubbleText = new TextBlock
        {
            Text = "RC", FontSize = 16, FontWeight = FontWeight.Bold,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.White
        };
        _bubble = new Border
        {
            Width = 56, Height = 56, CornerRadius = new CornerRadius(28),
            Background = new SolidColorBrush(Color.Parse("#33485F")),
            BorderBrush = Brushes.Gray, BorderThickness = new Thickness(3), Child = _bubbleText, ZIndex = 1
        };
        AutomationProperties.SetName(_bubble, L("VirtualRcOpen"));
        ToolTip.SetTip(_bubble, L("VirtualRcDrag"));
        AddDragHandlers(_bubble);
        _bubble.KeyDown += (_, e) =>
        {
            if (e.Key is Key.Enter or Key.Space) { TogglePanel(); e.Handled = true; }
        };
        _bubble.Focusable = true;
        Children.Add(_bubble);

        _panelBody = new StackPanel();
        // Keep room in the header for the persistent bubble, which toggles the panel.
        var handle = new Border
        {
            Padding = new Thickness(12, 8, 76, 8), MinHeight = 64,
            Background = Brushes.Transparent,
            Child = new TextBlock
            {
                Text = L("VirtualRcTitle"), FontWeight = FontWeight.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center
            }
        };
        AddDragHandlers(handle);
        _panelBody.Children.Add(handle);
        _panel = new Border
        {
            Child = _panelBody, CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(1), BorderBrush = Brushes.Gray,
            IsVisible = false
        };
        _panel.Bind(BackgroundProperty, this.GetResourceObservable("VektorWindowBrush"));
        Children.Add(_panel);
        _panel.SizeChanged += (_, _) => FitToScreen();
        SizeChanged += (_, _) => FitToScreen();
        AttachedToVisualTree += (_, _) =>
        {
            AndroidRcLifecycle.Paused += Collapse;
            if (_vehicle is not null)
            {
                _vehicle.Settings.PropertyChanged -= SettingsChanged;
                _vehicle.Settings.PropertyChanged += SettingsChanged;
            }
            FitToScreen();
        };
        DetachedFromVisualTree += (_, _) =>
        {
            AndroidRcLifecycle.Paused -= Collapse;
            if (_vehicle is not null) _vehicle.Settings.PropertyChanged -= SettingsChanged;
            Close();
        };
    }

    public void BindVehicle(MainWindowViewModel? vehicle)
    {
        if (ReferenceEquals(vehicle, _vehicle)) return;
        Close();
        if (_vehicle is not null) _vehicle.Settings.PropertyChanged -= SettingsChanged;
        _vehicle = vehicle;
        if (_vehicle is not null) _vehicle.Settings.PropertyChanged += SettingsChanged;
    }

    public bool IsActive { get; private set; }
    public event Action<bool>? ActiveChanged;

    public void Activate()
    {
        if (_vehicle is null || IsActive) return;
        IsActive = true;
        IsVisible = true;
        Collapse();
        ActiveChanged?.Invoke(true);
    }

    public void Close()
    {
        Collapse();
        DisposeController();
        IsVisible = false;
        if (!IsActive) return;
        IsActive = false;
        ActiveChanged?.Invoke(false);
    }

    private void SettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SettingsViewModel.VirtualRcJoystickSize)) FitToScreen();
    }

    private void DisposeController()
    {
        if (_controller is null) return;
        _controller.StatusChanged -= UpdateBubble;
        _controller.ShutDown();
        _panelBody.Children.Remove(_controller);
        _controller = null;
    }

    public void Expand()
    {
        if (_vehicle is null || !IsActive || _expanded) return;
        if (_controller is null)
        {
            _controller = new VirtualRcController(_vehicle, compact: true);
            _controller.StatusChanged += UpdateBubble;
            _panelBody.Children.Add(_controller);
            UpdateBubble(_controller.StatusLabel, _controller.StatusBrush);
        }
        _expanded = true;
        _bubble.IsVisible = true;
        _panel.IsVisible = true;
        SetLeft(_panel, GetLeft(_bubble));
        SetTop(_panel, GetTop(_bubble));
        FitToScreen();
    }

    private void TogglePanel()
    {
        if (_expanded) Collapse(); else Expand();
    }

    private void Collapse()
    {
        _controller?.SuspendController();
        if (_expanded)
        {
            SetTop(_bubble, GetTop(_panel));
            _expanded = false;
        }
        _panel.IsVisible = false;
        _bubble.IsVisible = true;
        ToolTip.SetTip(_bubble, _controller?.StatusLabel ?? L("VirtualRcCollapsed"));
        FitToScreen();
    }

    private void UpdateBubble(string status, IBrush brush)
    {
        _bubble.BorderBrush = brush;
        AutomationProperties.SetName(_bubble, $"{L("VirtualRcOpen")}: {status}");
        ToolTip.SetTip(_bubble, status);
    }

    private void FitToScreen()
    {
        if (Bounds.Width <= 0 || Bounds.Height <= 0) return;
        var width = Math.Max(0, Math.Min(_vehicle?.Settings.VirtualRcJoystickSize == "Precise" ? 550 : 390, Bounds.Width - 16));
        _panel.Width = width;
        // Scrolling applies to auxiliary controls, while keeping the panel within the viewport.
        if (_controller is not null) _controller.MaxHeight = Math.Max(0, Bounds.Height - 96);
        if (!_placed)
        {
            SetLeft(_bubble, Math.Max(8, Bounds.Width - 64));
            SetTop(_bubble, Math.Max(8, Bounds.Height * 0.55));
            _placed = true;
        }
        if (_expanded)
        {
            SetLeft(_panel, Math.Clamp(GetLeft(_panel), 8, Math.Max(8, Bounds.Width - width - 8)));
            SetTop(_panel, Math.Clamp(GetTop(_panel), 8,
                Math.Max(8, Bounds.Height - Math.Min(_panel.Bounds.Height > 0 ? _panel.Bounds.Height : 480, Bounds.Height - 16) - 8)));
            PositionBubbleOnHeader();
        }
        else
        {
            SetLeft(_bubble, GetLeft(_bubble) + 28 < Bounds.Width / 2 ? 8 : Math.Max(8, Bounds.Width - 64));
            SetTop(_bubble, Math.Clamp(GetTop(_bubble), 8, Math.Max(8, Bounds.Height - 64)));
        }
    }

    private void PositionBubbleOnHeader()
    {
        SetLeft(_bubble, GetLeft(_panel) + _panel.Width - 64);
        SetTop(_bubble, GetTop(_panel) + 4);
    }

    private void AddDragHandlers(Control handle)
    {
        handle.PointerPressed += (_, e) =>
        {
            if (_dragPointer is not null) return;
            e.PreventGestureRecognition();
            _dragPointer = e.Pointer;
            _dragTarget = _expanded ? _panel : _bubble;
            _press = e.GetPosition(this);
            _origin = new Point(GetLeft(_dragTarget), GetTop(_dragTarget));
            _moved = false;
            e.Pointer.Capture(handle);
            e.Handled = true;
        };
        handle.PointerMoved += (_, e) =>
        {
            if (e.Pointer != _dragPointer || _dragTarget is null) return;
            var delta = e.GetPosition(this) - _press;
            _moved |= Math.Abs(delta.X) + Math.Abs(delta.Y) > 8;
            if (_moved)
            {
                SetLeft(_dragTarget, Math.Clamp(_origin.X + delta.X, 8, Math.Max(8, Bounds.Width - _dragTarget.Bounds.Width - 8)));
                SetTop(_dragTarget, Math.Clamp(_origin.Y + delta.Y, 8, Math.Max(8, Bounds.Height - _dragTarget.Bounds.Height - 8)));
                if (_expanded) PositionBubbleOnHeader();
            }
            e.Handled = true;
        };
        handle.PointerReleased += (_, e) =>
        {
            if (e.Pointer != _dragPointer) return;
            var open = !_moved && ReferenceEquals(handle, _bubble);
            _dragPointer = null;
            _dragTarget = null;
            e.Pointer.Capture(null);
            if (open) TogglePanel(); else FitToScreen();
            e.Handled = true;
        };
        handle.PointerCaptureLost += (_, _) => { _dragPointer = null; _dragTarget = null; };
    }
}
