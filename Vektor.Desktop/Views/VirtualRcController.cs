using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Vektor.Desktop.Localization;
using Vektor.Desktop.Services;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Views;

/// <summary>Shared RC controls and transmission session, hosted by desktop and Android.</summary>
public sealed class VirtualRcController : UserControl
{
    private readonly bool _compact;
    private enum TransmitState { Stopped, Starting, Active, Releasing, Disconnected, Failed }

    private sealed class Assignment
    {
        public required string Label { get; init; }
        public required ComboBox ChannelPicker { get; init; }
        public int Channel { get; set; }
        public ushort Pulse { get; set; } = 1500;
    }

    private readonly MainWindowViewModel _vehicle;
    private readonly ApplicationSettingsStore _preferences = new();
    private readonly List<Slider> _sliders = [];
    private readonly List<Button> _stickResetButtons = [];
    private readonly DispatcherTimer _sliderSaveTimer = new() { Interval = TimeSpan.FromMilliseconds(450) };
    private bool _rememberSliders;
    private bool _selfCenterSticks;
    private bool _continueOnFocusLoss;
    private bool _windowHasFocus = true;
    private bool _preciseSticks;
    private bool _squareSticks;
    private int[] _initialSliders = [1500, 1500, 1500, 1500];
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private readonly List<Assignment> _assignments = [];
    private readonly string[] _channelNames = Enumerable.Range(1, 16).Select(n => $"RC{n}").ToArray();
    private readonly bool _isMfd;
    private readonly Button _startButton;
    private readonly Button _stopButton;
    private readonly TextBlock _statusText;
    private readonly TextBlock _statusHeading;
    private readonly Grid _headerGrid;
    private readonly Grid _switchGrid;
    private readonly Grid _extraSwitchGrid;
    private readonly TextBlock _extraSwitchHeader;
    private readonly Avalonia.Controls.Shapes.Ellipse _statusIndicator;
    private readonly IBrush _activeStatusBrush;
    private readonly IBrush _stoppedStatusBrush;
    private readonly IBrush _pendingStatusBrush;
    private readonly VirtualRcStick _leftStick;
    private readonly VirtualRcStick _rightStick;
    private bool _mappingUpdate;
    private bool _sending;
    private bool _writing;
    private bool _closed;
    private bool _releasing;
    private bool _hasSent;
    private int _transmitRateHz = 10;
    private DateTimeOffset _rateSampleStarted = DateTimeOffset.UtcNow;
    private int _sampleSuccesses;
    private int? _measuredSendHz;
    private CancellationTokenSource? _runCancel;
    private TransmitState _statusState = TransmitState.Stopped;
    private int _activeExtraSwitches;
    private Action? _releaseMomentary;

    private static string L(string key) => UiLanguage.ResourceText(key);

    public VirtualRcController(MainWindowViewModel vehicle, bool compact = false)
    {
        _compact = compact;
        _vehicle = vehicle;
        _isMfd = vehicle.Settings.IsMfd;
        _transmitRateHz = vehicle.Settings.VirtualRcRateHz;
        _rememberSliders = vehicle.Settings.VirtualRcRememberSliders;
        _selfCenterSticks = vehicle.Settings.VirtualRcSelfCenterSticks;
        _continueOnFocusLoss = vehicle.Settings.VirtualRcContinueOnFocusLoss;
        _preciseSticks = vehicle.Settings.VirtualRcJoystickSize == "Precise";
        _squareSticks = vehicle.Settings.VirtualRcJoystickShape == "Square";
        _initialSliders = _preferences.LoadVirtualRcSliderValues();
        if (_isMfd) Classes.Add("mfd");

        var body = new StackPanel { Spacing = 9, Margin = new Thickness(10) };
        // No duplicated window title or explanations: keep room for the controls.
        // Green indicates a successful local MAVLink send, not acceptance by the vehicle.
        _activeStatusBrush = new SolidColorBrush(Color.Parse(_isMfd ? "#64B86A" : "#348A3E"));
        _stoppedStatusBrush = new SolidColorBrush(Color.Parse(_isMfd ? "#EA7777" : "#B43A3A"));
        _pendingStatusBrush = new SolidColorBrush(Color.Parse(_isMfd ? "#E0A34A" : "#B06B00"));
        _headerGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 12,
            RowDefinitions = new RowDefinitions("Auto")
        };
        var stateRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        _statusIndicator = new Avalonia.Controls.Shapes.Ellipse { Width = 10, Height = 10, VerticalAlignment = VerticalAlignment.Center };
        stateRow.Children.Add(_statusIndicator);
        var statusCopy = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        _statusHeading = Text("", 13, true);
        // Explanatory text is only shown when a MAVLink send/release error exists.
        _statusText = Text("", 11, false, wrap: true);
        _statusText.Foreground = _stoppedStatusBrush;
        _statusText.IsVisible = false;
        statusCopy.Children.Add(_statusHeading);
        statusCopy.Children.Add(_statusText);
        stateRow.Children.Add(statusCopy);
        ToolTip.SetTip(stateRow, L("VirtualRcStatusHelp"));
        _headerGrid.Children.Add(stateRow);

        var commandRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 7,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };

        _startButton = new Button { Content = L("VirtualRcStart"), MinWidth = 105, MinHeight = _compact ? 44 : 32 };
        _startButton.Classes.Add("primary");
        _startButton.Click += (_, _) => Start();
        commandRow.Children.Add(_startButton);
        _stopButton = new Button { Content = L("VirtualRcStop"), MinWidth = 112, MinHeight = _compact ? 44 : 32, IsEnabled = false };
        _stopButton.Click += (_, _) => Stop(L("VirtualRcStopped"));
        commandRow.Children.Add(_stopButton);
        Grid.SetColumn(commandRow, 1);
        _headerGrid.Children.Add(commandRow);
        SetStatus(TransmitState.Stopped);
        body.Children.Add(Panel(_headerGrid, 9));

        // Preferences are edited in the main application's Settings -> Hardware.
        ApplyTransmitRate();

        var stickGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 9 };
        var (leftStick, leftPanel) = BuildStick(L("VirtualRcLeft"), 1, 2);
        var (rightStick, rightPanel) = BuildStick(L("VirtualRcRight"), 3, 4);
        _leftStick = leftStick;
        _rightStick = rightStick;
        ApplyStickSize();
        ApplyStickShape();
        ApplyStickCentering();
        Grid.SetColumn(leftPanel, 0);
        Grid.SetColumn(rightPanel, 1);
        stickGrid.Children.Add(leftPanel);
        stickGrid.Children.Add(rightPanel);
        body.Children.Add(stickGrid);

        var extras = new StackPanel { Spacing = 9 };
        var sliders = new StackPanel { Spacing = 5 };
        sliders.Children.Add(Text(L("VirtualRcAnalog"), 14, true));
        var sliderGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), RowDefinitions = new RowDefinitions("Auto,Auto"), ColumnSpacing = 9, RowSpacing = 6 };
        for (var i = 0; i < 4; i++)
        {
            var widget = BuildAnalog(i + 1, i + 5);
            Grid.SetRow(widget, i / 2);
            Grid.SetColumn(widget, i % 2);
            sliderGrid.Children.Add(widget);
        }
        sliders.Children.Add(sliderGrid);
        extras.Children.Add(sliders);

        var switches = new StackPanel { Spacing = 5 };
        switches.Children.Add(Text(L("VirtualRcSwitches"), 14, true));
        // Four routine switches are immediately reachable. The remaining four
        // retain their channel assignments and output values while collapsed.
        _switchGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), ColumnSpacing = 7, RowSpacing = 6 };
        _extraSwitchGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), ColumnSpacing = 7, RowSpacing = 6 };
        for (var i = 0; i < 8; i++)
        {
            var widget = BuildSwitch(i + 1, i + 9);
            var target = i < 4 ? _switchGrid : _extraSwitchGrid;
            Grid.SetColumn(widget, i % 4);
            target.Children.Add(widget);
        }
        switches.Children.Add(_switchGrid);
        _extraSwitchHeader = Text(L("VirtualRcMoreSwitches"), 12, true);
        switches.Children.Add(ReleaseOnCollapse(new Expander
        {
            Header = _extraSwitchHeader,
            IsExpanded = false,
            Content = _extraSwitchGrid,
            HorizontalAlignment = HorizontalAlignment.Stretch
        }));
        extras.Children.Add(switches);
        if (_compact)
            body.Children.Add(ReleaseOnCollapse(new Expander
            {
                Header = L("VirtualRcExtraControls"), Content = extras,
                HorizontalAlignment = HorizontalAlignment.Stretch
            }));
        else
        {
            extras.Children.Remove(sliders);
            body.Children.Add(sliders);
            extras.Children.Remove(switches);
            body.Children.Add(switches);
        }

        Content = new ScrollViewer
        {
            Content = body
        };

        _sliderSaveTimer.Tick += (_, _) =>
        {
            _sliderSaveTimer.Stop();
            if (_rememberSliders) SaveSliderPositions();
        };
        _timer.Tick += OnSendTick;
        _vehicle.PropertyChanged += VehiclePropertyChanged;
        _vehicle.Settings.PropertyChanged += ApplicationSettingsChanged;
        SizeChanged += (_, _) =>
        {
            RefreshResponsiveLayout();
            if (_compact) ApplyStickSize();
        };
        RefreshLinkStatus();
    }

    public event Action<string, IBrush>? StatusChanged;
    public string StatusLabel => _statusHeading.Text ?? string.Empty;
    public IBrush StatusBrush => _statusHeading.Foreground ?? Brushes.Gray;

    public void ActivateController()
    {
        _windowHasFocus = true;
        if (_sending && _hasSent) SetStatus(TransmitState.Active);
    }

    public void DeactivateController()
    {
        _windowHasFocus = false;
        if (_selfCenterSticks || !_continueOnFocusLoss) CenterSticks();
        if (!_continueOnFocusLoss && _sending) Stop(L("VirtualRcInactive"));
        else
        {
            _releaseMomentary?.Invoke();
            if (_sending && _hasSent) SetStatus(TransmitState.Active);
        }
    }

    // Mobile collapse/background always releases, regardless of desktop preferences.
    public void SuspendController()
    {
        Stop(L("VirtualRcStopped"));
        CenterSticks();
    }


    private static TextBlock Text(string value, double fontSize = 12, bool bold = false, bool muted = false, bool wrap = false)
    {
        var t = new TextBlock
        {
            Text = value,
            FontSize = fontSize,
            FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal,
            TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
            VerticalAlignment = VerticalAlignment.Center
        };
        if (muted) t.Classes.Add("muted");
        return t;
    }

    private static Border Panel(Control child, double padding = 12)
    {
        var border = new Border { Child = child, Padding = new Thickness(padding), CornerRadius = new CornerRadius(5) };
        border.Classes.Add("panel");
        border.Classes.Add("subtle");
        return border;
    }

    private ComboBox Picker(string name, int initialChannel, out Assignment assignment)
    {
        var box = new ComboBox
        {
            ItemsSource = _channelNames,
            SelectedIndex = initialChannel - 1,
            Width = 80,
            MinHeight = 28,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        ToolTip.SetTip(box, L("VirtualRcChannelHelp"));
        assignment = new Assignment { Label = name, Channel = initialChannel, ChannelPicker = box };
        var captured = assignment;
        _assignments.Add(captured);
        box.SelectionChanged += (_, _) => ChangeChannel(captured);
        return box;
    }

    private void ChangeChannel(Assignment edited)
    {
        if (_mappingUpdate || edited.ChannelPicker.SelectedIndex < 0) return;
        var channel = edited.ChannelPicker.SelectedIndex + 1;
        if (channel == edited.Channel) return;
        var occupant = _assignments.FirstOrDefault(a => !ReferenceEquals(a, edited) && a.Channel == channel);
        _mappingUpdate = true;
        try
        {
            var previous = edited.Channel;
            edited.Channel = channel;
            if (occupant is not null)
            {
                occupant.Channel = previous;
                occupant.ChannelPicker.SelectedIndex = previous - 1;
            }
        }
        finally { _mappingUpdate = false; }
    }

    private static Button ResetButton(string tooltip)
    {
        var button = new Button
        {
            Content = "↺", Width = 24, Height = 24, MinWidth = 24, MinHeight = 24,
            Padding = new Thickness(0), BorderThickness = new Thickness(0),
            Background = Brushes.Transparent, Opacity = 0.75,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            FontSize = 18
        };
        button.Classes.Add("compact");
        ToolTip.SetTip(button, tooltip);
        return button;
    }

    private (VirtualRcStick, Border) BuildStick(string title, int xChannel, int yChannel)
    {
        var host = new StackPanel { Spacing = 6 };
        var heading = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 5 };
        heading.Children.Add(Text(title, 14, true));
        var reset = ResetButton(L("VirtualRcResetStick"));
        reset.IsVisible = !_selfCenterSticks;
        _stickResetButtons.Add(reset);
        Grid.SetColumn(reset, 1);
        heading.Children.Add(reset);
        host.Children.Add(heading);
        var pad = new VirtualRcStick(_isMfd)
        {
            Height = 142, Width = 142,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        ToolTip.SetTip(pad, L("VirtualRcStickHelp"));
        reset.Click += (_, _) => pad.Center();
        host.Children.Add(pad);
        var xRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), ColumnSpacing = 8 };
        var yRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), ColumnSpacing = 8 };
        xRow.Children.Add(Text("X", 12, true));
        yRow.Children.Add(Text("Y", 12, true));
        var xValue = Text("1500 µs", 12);
        var yValue = Text("1500 µs", 12);
        Grid.SetColumn(xValue, 1); Grid.SetColumn(yValue, 1);
        xRow.Children.Add(xValue); yRow.Children.Add(yValue);
        var xPicker = Picker(title + " X", xChannel, out var x);
        var yPicker = Picker(title + " Y", yChannel, out var y);
        Grid.SetColumn(xPicker, 2); Grid.SetColumn(yPicker, 2);
        xRow.Children.Add(xPicker); yRow.Children.Add(yPicker);
        if (_compact)
        {
            xPicker.Width = yPicker.Width = 64;
            xRow.ColumnSpacing = yRow.ColumnSpacing = 4;
            xValue.IsVisible = yValue.IsVisible = false;
            var mapping = new StackPanel { Spacing = 3 };
            mapping.Children.Add(xRow); mapping.Children.Add(yRow);
            host.Children.Add(new Expander
            {
                Header = L("VirtualRcChannels"), Content = mapping,
                HorizontalAlignment = HorizontalAlignment.Stretch
            });
        }
        else { host.Children.Add(xRow); host.Children.Add(yRow); }
        pad.Changed += (px, py) =>
        {
            x.Pulse = ToPulse(px);
            y.Pulse = ToPulse(py);
            xValue.Text = $"{x.Pulse} µs";
            yValue.Text = $"{y.Pulse} µs";
        };
        return (pad, Panel(host, 9));
    }

    private Border BuildAnalog(int number, int channel)
    {
        var host = new StackPanel { Spacing = 3 };
        var heading = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto,Auto"), ColumnSpacing = 5 };
        heading.Children.Add(Text($"{L("VirtualRcSlider")} {number}", 12, true));
        var pulse = Text("1500 µs", 12);
        Grid.SetColumn(pulse, 1); heading.Children.Add(pulse);
        var reset = ResetButton(L("VirtualRcResetSlider"));
        Grid.SetColumn(reset, 2); heading.Children.Add(reset);
        var picker = Picker($"Analog {number}", channel, out var output);
        Grid.SetColumn(picker, 3); heading.Children.Add(picker);
        host.Children.Add(heading);
        var initial = _initialSliders[number - 1];
        output.Pulse = (ushort)initial;
        pulse.Text = $"{initial} µs";
        var slider = new Slider { Minimum = 1000, Maximum = 2000, Value = initial, TickFrequency = 50, IsSnapToTickEnabled = false };
        _sliders.Add(slider);
        reset.Click += (_, _) =>
        {
            // Reset to the currently configured default, not a hardcoded 1500 µs.
            // This changes only local values; MAVLink remains opt-in via Start.
            slider.Value = _vehicle.Settings.VirtualRcSliderDefaultUs;
            if (_rememberSliders)
            {
                _sliderSaveTimer.Stop();
                SaveSliderPositions();
            }
        };
        var bar = new ProgressBar { Minimum = 1000, Maximum = 2000, Value = initial, Height = 4 };
        slider.PropertyChanged += (_, e) =>
        {
            if (e.Property != RangeBase.ValueProperty) return;
            output.Pulse = (ushort)Math.Clamp((int)Math.Round(slider.Value), 1000, 2000);
            pulse.Text = $"{output.Pulse} µs";
            bar.Value = output.Pulse;
            if (_rememberSliders)
            {
                _sliderSaveTimer.Stop();
                _sliderSaveTimer.Start();
            }
        };
        host.Children.Add(slider); host.Children.Add(bar);
        return Panel(host, 8);
    }

    private Border BuildSwitch(int number, int channel)
    {
        var host = new StackPanel { Spacing = 4 };
        var title = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 4 };
        var label = number switch
        {
            7 => L("VirtualRcThreePosition"),
            8 => L("VirtualRcMomentary"),
            _ => $"{L("VirtualRcSwitch")} {number}"
        };
        title.Children.Add(Text(label, 12, true, wrap: true));
        var picker = Picker($"Switch {number}", channel, out var output);
        output.Pulse = 1000;
        Grid.SetColumn(picker, 1); title.Children.Add(picker);
        host.Children.Add(title);
        if (number == 7)
        {
            host.Children.Add(BuildThreePositionSwitch(output));
            return Panel(host, 7);
        }
        if (number == 8)
        {
            host.Children.Add(BuildMomentarySwitch(output));
            return Panel(host, 7);
        }
        var toggle = new ToggleButton
        {
            Content = L("VirtualRcOff"),
            MinHeight = 30,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            IsChecked = false
        };
        ToolTip.SetTip(toggle, L("VirtualRcSwitchHelp"));
        toggle.Click += (_, _) =>
        {
            var on = toggle.IsChecked == true;
            SetSwitchPulse(output, (ushort)(on ? 2000 : 1000), number > 4);
            toggle.Content = on ? L("VirtualRcOn") : L("VirtualRcOff");
            toggle.Classes.Set("primary", on);
        };
        host.Children.Add(toggle);
        return Panel(host, 7);
    }

    private Control BuildThreePositionSwitch(Assignment output)
    {
        var positions = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 2 };
        for (var position = 0; position < 3; position++)
        {
            var pulse = (ushort)(1000 + 500 * position);
            var button = new Button
            {
                Content = (position + 1).ToString(), MinHeight = 30, MinWidth = 0, Padding = new Thickness(2),
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center
            };
            var description = $"{L("VirtualRcThreePosition")} {position + 1} · {pulse} µs";
            Avalonia.Automation.AutomationProperties.SetName(button, description);
            ToolTip.SetTip(button, description);
            button.Classes.Set("primary", position == 0);
            button.Click += (_, _) =>
            {
                if (SetSwitchPulse(output, pulse, extra: true)) _ = SendFrameAsync();
                foreach (var sibling in positions.Children) sibling.Classes.Set("primary", sibling == button);
            };
            Grid.SetColumn(button, position);
            positions.Children.Add(button);
        }
        return positions;
    }

    private Button BuildMomentarySwitch(Assignment output)
    {
        var button = new Button
        {
            Content = L("VirtualRcHold"), MinHeight = 30, HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center
        };
        ToolTip.SetTip(button, L("VirtualRcHoldHelp"));
        void SetPressed(bool pressed)
        {
            var changed = SetSwitchPulse(output, (ushort)(pressed ? 2000 : 1000), extra: true);
            button.Content = L(pressed ? "VirtualRcOn" : "VirtualRcHold");
            button.Classes.Set("primary", pressed);
            if (changed) _ = SendFrameAsync();
        }
        _releaseMomentary = () => SetPressed(false);
        button.PropertyChanged += (_, e) =>
        {
            if (e.Property == Button.IsPressedProperty)
                SetPressed(button.IsPressed && button.IsEffectivelyVisible && _windowHasFocus);
        };
        button.PointerCaptureLost += (_, _) => SetPressed(false);
        button.LostFocus += (_, _) => SetPressed(false);
        button.DetachedFromVisualTree += (_, _) => SetPressed(false);
        return button;
    }

    private Expander ReleaseOnCollapse(Expander expander)
    {
        expander.PropertyChanged += (_, e) =>
        {
            if (e.Property == Expander.IsExpandedProperty && !expander.IsExpanded) _releaseMomentary?.Invoke();
        };
        return expander;
    }

    private bool SetSwitchPulse(Assignment output, ushort pulse, bool extra)
    {
        var before = output.Pulse;
        if (before == pulse) return false;
        output.Pulse = pulse;
        if (extra && (before == 1000 || pulse == 1000))
        {
            _activeExtraSwitches += pulse == 1000 ? -1 : 1;
            _extraSwitchHeader.Text = L("VirtualRcMoreSwitches") + (_activeExtraSwitches > 0
                ? $" · {_activeExtraSwitches} {L("VirtualRcOnShort")}" : string.Empty);
        }
        return true;
    }

    private static ushort ToPulse(double normalized) =>
        (ushort)Math.Clamp((int)Math.Round(1500 + 500 * Math.Clamp(normalized, -1d, 1d)), 1000, 2000);

    private ushort[] Frame()
    {
        var channels = Enumerable.Repeat(ushort.MaxValue, 18).ToArray();
        foreach (var item in _assignments) channels[item.Channel - 1] = item.Pulse;
        return channels;
    }

    private static ushort[] ReleaseFrame()
    {
        var release = new ushort[18]; // Channels 1-8: zero releases.
        for (var i = 8; i < release.Length; i++) release[i] = ushort.MaxValue - 1; // 9-18: 65534 releases.
        return release;
    }

    private void ApplyTransmitRate()
    {
        _transmitRateHz = Math.Clamp(_vehicle.Settings.VirtualRcRateHz, 2, 100);
        _timer.Interval = TimeSpan.FromMilliseconds(1000.0 / _transmitRateHz);
        if (_sending && _hasSent) SetStatus(TransmitState.Active);
    }

    private void ApplicationSettingsChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (_closed) return;
        switch (e.PropertyName)
        {
            case nameof(SettingsViewModel.VirtualRcRateHz):
                ApplyTransmitRate();
                break;
            case nameof(SettingsViewModel.VirtualRcRememberSliders):
                _rememberSliders = _vehicle.Settings.VirtualRcRememberSliders;
                _sliderSaveTimer.Stop();
                if (_rememberSliders) SaveSliderPositions();
                break;
            case nameof(SettingsViewModel.VirtualRcSelfCenterSticks):
                _selfCenterSticks = _vehicle.Settings.VirtualRcSelfCenterSticks;
                ApplyStickCentering();
                break;
            case nameof(SettingsViewModel.VirtualRcContinueOnFocusLoss):
                _continueOnFocusLoss = _vehicle.Settings.VirtualRcContinueOnFocusLoss;
                // If background transmission is disabled while already unfocused,
                // immediately revert to the normal stop-and-release behavior.
                if (!_continueOnFocusLoss && !_windowHasFocus)
                {
                    CenterSticks();
                    if (_sending) Stop(L("VirtualRcInactive"));
                }
                else if (_sending && _hasSent) SetStatus(TransmitState.Active);
                break;
            case nameof(SettingsViewModel.VirtualRcJoystickSize):
                _preciseSticks = _vehicle.Settings.VirtualRcJoystickSize == "Precise";
                ApplyStickSize();
                break;
            case nameof(SettingsViewModel.VirtualRcJoystickShape):
                _squareSticks = _vehicle.Settings.VirtualRcJoystickShape == "Square";
                ApplyStickShape();
                break;
        }
    }

    private void ApplyStickSize()
    {
        // Enlarge the actual interactive area, not just its illustration.
        // The normalized output mapping remains exactly -1..+1 (1000..2000 µs).
        var diameter = _preciseSticks ? 220d : 142d;
        if (_compact && Bounds.Width > 0)
            diameter = Math.Min(diameter, Math.Max(96, (Bounds.Width - 65) / 2));
        _leftStick.Width = _leftStick.Height = diameter;
        _rightStick.Width = _rightStick.Height = diameter;
    }

    private void ApplyStickShape()
    {
        // Both pads use the same selectable geometry. In square mode X and Y
        // can independently reach full scale at the corners. Circle mode
        // constrains the vector to the unit disc, including after a live change.
        _leftStick.SquareSurface = _squareSticks;
        _rightStick.SquareSurface = _squareSticks;
    }

    private void SaveSliderPositions()
    {
        if (!_rememberSliders || _sliders.Count != 4) return;
        _preferences.SaveVirtualRcSliderValues(_sliders.Select(slider => (int)Math.Round(slider.Value)).ToArray());
    }

    private void ApplyStickCentering()
    {
        _leftStick.SelfCentering = _selfCenterSticks;
        _rightStick.SelfCentering = _selfCenterSticks;
        foreach (var button in _stickResetButtons) button.IsVisible = !_selfCenterSticks;
        var hint = L(_selfCenterSticks ? "VirtualRcStickHelp" : "VirtualRcStickyStickHelp");
        ToolTip.SetTip(_leftStick, hint);
        ToolTip.SetTip(_rightStick, hint);
        if (_selfCenterSticks) CenterSticks();
    }

    private void SetStatus(TransmitState state, string? detail = null)
    {
        _statusState = state;
        var color = state switch
        {
            TransmitState.Active => _activeStatusBrush,
            TransmitState.Starting or TransmitState.Releasing => _pendingStatusBrush,
            _ => _stoppedStatusBrush
        };
        _statusIndicator.Fill = color;
        _statusHeading.Foreground = color;
        _statusHeading.Text = L(state switch
        {
            TransmitState.Active => "VirtualRcStateSending",
            TransmitState.Starting => "VirtualRcStateStarting",
            TransmitState.Releasing => "VirtualRcStateReleasing",
            TransmitState.Disconnected => _vehicle.IsConnected && _vehicle.HasHeartbeat
                ? "VirtualRcStateUnavailable" : "VirtualRcStateDisconnected",
            TransmitState.Failed => "VirtualRcStateFailed",
            _ => "VirtualRcStateStopped"
        }) + (state == TransmitState.Active ? $" · {_transmitRateHz} Hz" +
            (_measuredSendHz is int measured ? $" · {L("VirtualRcActualTxShort")} {measured} Hz" : string.Empty) +
            (!_windowHasFocus && _continueOnFocusLoss ? $" · {L("VirtualRcBackgroundShort")}" : string.Empty)
            : string.Empty);
        // A routine Stop, Start, or disconnected status needs no explanatory paragraph.
        _statusText.Text = state == TransmitState.Failed ? detail ?? string.Empty : string.Empty;
        _statusText.IsVisible = !string.IsNullOrWhiteSpace(_statusText.Text);
        StatusChanged?.Invoke(StatusLabel, StatusBrush);
    }

    private void VehiclePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainWindowViewModel.IsConnected) or nameof(MainWindowViewModel.HasHeartbeat))
            RefreshLinkStatus();
    }

    private void RefreshLinkStatus()
    {
        if (_closed) return;
        var connected = _vehicle.CanSendVirtualRc;
        if (!connected && _sending) Stop(L("VirtualRcLostLink"), TransmitState.Disconnected);
        if (!_sending && !_releasing)
        {
            // Keep an actual send failure visible until the next Start or vehicle change.
            if (!connected && _statusState != TransmitState.Failed) SetStatus(TransmitState.Disconnected);
            else if (_statusState == TransmitState.Disconnected) SetStatus(TransmitState.Stopped);
        }
        _startButton.IsEnabled = connected && !_sending && !_releasing;
    }

    private void RefreshResponsiveLayout()
    {
        // At the smallest allowed width the actions receive a second row, while
        // switches reflow into two columns. Both joysticks stay side-by-side.
        var narrow = Bounds.Width > 0 && Bounds.Width < 715;
        _headerGrid.ColumnDefinitions = new ColumnDefinitions(narrow ? "*" : "*,Auto");
        _headerGrid.RowDefinitions = new RowDefinitions(narrow ? "Auto,Auto" : "Auto");
        var actions = _headerGrid.Children[1];
        Grid.SetColumn(actions, narrow ? 0 : 1);
        Grid.SetRow(actions, narrow ? 1 : 0);
        if (actions is StackPanel row)
        {
            row.HorizontalAlignment = narrow ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            row.Margin = narrow ? new Thickness(0, 6, 0, 0) : new Thickness(0);
        }
        foreach (var grid in new[] { _switchGrid, _extraSwitchGrid })
        {
            grid.ColumnDefinitions = new ColumnDefinitions(narrow ? "*,*" : "*,*,*,*");
            grid.RowDefinitions = new RowDefinitions(narrow ? "Auto,Auto" : "Auto");
            for (var i = 0; i < grid.Children.Count; i++)
            {
                Grid.SetColumn(grid.Children[i], narrow ? i % 2 : i);
                Grid.SetRow(grid.Children[i], narrow ? i / 2 : 0);
            }
        }
    }

    private void Start()
    {
        if (_closed || _sending || _releasing) return;
        if (!_vehicle.CanSendVirtualRc)
        {
            SetStatus(TransmitState.Disconnected);
            return;
        }
        _runCancel?.Dispose();
        _runCancel = new CancellationTokenSource();
        _sending = true;
        _hasSent = false;
        _rateSampleStarted = DateTimeOffset.UtcNow;
        _sampleSuccesses = 0;
        _measuredSendHz = null;
        _startButton.IsEnabled = false;
        _stopButton.IsEnabled = true;
        SetStatus(TransmitState.Starting);
        _timer.Start();
        _ = SendFrameAsync();
    }

    private async void OnSendTick(object? sender, EventArgs e) => await SendFrameAsync();

    private async Task SendFrameAsync()
    {
        if (_closed || !_sending || _writing) return;
        if (!_vehicle.CanSendVirtualRc)
        {
            Stop(L("VirtualRcLostLink"), TransmitState.Disconnected);
            return;
        }
        var token = _runCancel?.Token ?? new CancellationToken(true);
        _writing = true;
        try
        {
            await _vehicle.SendVirtualRcAsync(Frame(), token);
            if (!_closed && _sending && !token.IsCancellationRequested)
            {
                _sampleSuccesses++;
                var now = DateTimeOffset.UtcNow;
                var seconds = (now - _rateSampleStarted).TotalSeconds;
                if (seconds >= 1.0)
                {
                    _measuredSendHz = (int)Math.Round(_sampleSuccesses / seconds);
                    _sampleSuccesses = 0;
                    _rateSampleStarted = now;
                    SetStatus(TransmitState.Active);
                }
            }
            if (!_closed && _sending && !token.IsCancellationRequested && !_hasSent)
            {
                _hasSent = true;
                SetStatus(TransmitState.Active);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (!_closed && _sending) Stop($"{L("VirtualRcSendError")}: {ex.Message}", TransmitState.Failed);
        }
        finally { _writing = false; }
    }

    private void Stop(string reason, TransmitState finishedState = TransmitState.Stopped)
    {
        var wasSending = _sending;
        _sending = false;
        _releaseMomentary?.Invoke();
        if (!wasSending) return;
        _hasSent = false;
        _measuredSendHz = null;
        _timer.Stop();
        _runCancel?.Cancel();
        _startButton.IsEnabled = false;
        _stopButton.IsEnabled = false;
        // Exactly one final release, and then no more periodic RC override packets.
        if (_vehicle.CanSendVirtualRc)
        {
            SetStatus(TransmitState.Releasing);
            _releasing = true;
            _ = ReleaseAsync(finishedState, reason);
        }
        else
        {
            SetStatus(finishedState, reason);
            if (!_closed) _startButton.IsEnabled = _vehicle.CanSendVirtualRc;
        }
    }

    private async Task ReleaseAsync(TransmitState finishedState, string reason)
    {
        try { await _vehicle.SendVirtualRcAsync(ReleaseFrame(), CancellationToken.None); }
        catch (Exception ex)
        {
            // Still stop the timer. Surface an actual release failure, but never
            // display routine state explanations in the compact status strip.
            finishedState = TransmitState.Failed;
            reason = $"{L("VirtualRcSendError")}: {ex.Message}";
        }
        finally
        {
            _releasing = false;
            if (!_closed && !_sending)
            {
                SetStatus(finishedState, reason);
                _startButton.IsEnabled = _vehicle.CanSendVirtualRc;
            }
        }
    }

    private void CenterSticks()
    {
        _leftStick.Center();
        _rightStick.Center();
    }

    public void ShutDown()
    {
        if (_closed) return;
        // Stop MAVLink first. Even if writing settings fails, the periodic RC
        // transmitter must already be stopped and its release queued.
        Stop(L("VirtualRcStopped"));
        _closed = true;
        _vehicle.PropertyChanged -= VehiclePropertyChanged;
        _vehicle.Settings.PropertyChanged -= ApplicationSettingsChanged;
        _timer.Stop();
        _sliderSaveTimer.Stop();
        if (_rememberSliders) SaveSliderPositions();
    }
}

/// <summary>Pointer/touch RC pad. Normally returns to neutral; optional latched mode holds on release.
/// Window focus loss follows the user's saved background transmission preference.</summary>
internal sealed class VirtualRcStick : Control
{
    private readonly IBrush _accent;
    private readonly IBrush _ring;
    private readonly IBrush _surface;
    private IPointer? _capturedPointer;
    private bool _selfCentering = true;
    private bool _squareSurface;
    public bool SquareSurface
    {
        get => _squareSurface;
        set
        {
            if (_squareSurface == value) return;
            _squareSurface = value;
            // Square -> circle also confines an already latched diagonal stick.
            SetPosition(_x, _y);
            InvalidateVisual();
        }
    }
    public bool SelfCentering
    {
        get => _selfCentering;
        set
        {
            _selfCentering = value;
            if (value) Center();
        }
    }
    private double _x;
    private double _y;

    public event Action<double, double>? Changed;

    public VirtualRcStick(bool isMfd)
    {
        _accent = new SolidColorBrush(Color.Parse(isMfd ? "#E2A43E" : "#69A4DD"));
        _ring = new SolidColorBrush(Color.Parse(isMfd ? "#66625A" : "#77828C"));
        _surface = new SolidColorBrush(Color.Parse(isMfd ? "#171717" : "#252C34"));
        PointerCaptureLost += (_, _) =>
        {
            _capturedPointer = null;
            if (SelfCentering) Center();
        };
    }

    public void Center()
    {
        var pointer = _capturedPointer;
        _capturedPointer = null;
        pointer?.Capture(null);
        SetPosition(0, 0);
    }

    private void SetPosition(double x, double y)
    {
        x = Math.Clamp(x, -1, 1);
        y = Math.Clamp(y, -1, 1);
        var length = Math.Sqrt(x * x + y * y);
        if (!_squareSurface && length > 1) { x /= length; y /= length; }
        if (_x == x && _y == y) return;
        _x = x;
        _y = y;
        InvalidateVisual();
        Changed?.Invoke(_x, _y);
    }

    private void UpdateFromPointer(PointerEventArgs e)
    {
        var point = e.GetPosition(this);
        var radius = Math.Max(1, Math.Min(Bounds.Width, Bounds.Height) * 0.5 - 22);
        SetPosition((point.X - Bounds.Width / 2) / radius, (Bounds.Height / 2 - point.Y) / radius);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        // Pointer capture alone does not stop an ancestor ScrollViewer's touch
        // recognizer. Prevent it from stealing the finger and centering the stick.
        e.PreventGestureRecognition();
        if (_capturedPointer is not null) { e.Handled = true; return; }
        _capturedPointer = e.Pointer;
        e.Pointer.Capture(this);
        UpdateFromPointer(e);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_capturedPointer == e.Pointer) { UpdateFromPointer(e); e.Handled = true; }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_capturedPointer != e.Pointer) return;
        _capturedPointer = null;
        e.Pointer.Capture(null);
        if (SelfCentering) Center();
        e.Handled = true;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var c = new Point(Bounds.Width / 2, Bounds.Height / 2);
        var r = Math.Max(5, Math.Min(Bounds.Width, Bounds.Height) / 2 - 15);
        if (_squareSurface)
        {
            context.DrawRectangle(_surface, new Pen(_ring, 1.4), new Rect(c.X - r, c.Y - r, r * 2, r * 2));
            var inner = r * 0.54;
            context.DrawRectangle(null, new Pen(_ring, 1), new Rect(c.X - inner, c.Y - inner, inner * 2, inner * 2));
        }
        else
        {
            context.DrawEllipse(_surface, new Pen(_ring, 1.4), c, r, r);
            context.DrawEllipse(null, new Pen(_ring, 1), c, r * 0.54, r * 0.54);
        }
        context.DrawLine(new Pen(_ring, 1), new Point(c.X - r, c.Y), new Point(c.X + r, c.Y));
        context.DrawLine(new Pen(_ring, 1), new Point(c.X, c.Y - r), new Point(c.X, c.Y + r));
        var knob = new Point(c.X + _x * (r - 8), c.Y - _y * (r - 8));
        context.DrawLine(new Pen(_accent, 2), c, knob);
        context.DrawEllipse(_accent, new Pen(_surface, 3), knob, 13, 13);
        context.DrawEllipse(null, new Pen(_accent, 1), c, 3, 3);
    }
}
