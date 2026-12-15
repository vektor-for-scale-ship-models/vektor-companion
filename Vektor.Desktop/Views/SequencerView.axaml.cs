using System.Globalization;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Vektor.Desktop.Localization;
using Vektor.Desktop.Models;
using Vektor.Desktop.ViewModels;
using static Vektor.Desktop.ViewModels.SequencerText;

namespace Vektor.Desktop.Views;

public sealed partial class SequencerView : UserControl
{
    private const int LaneHeaderWidth = 185;
    private const int BlockAreaHeight = 62;
    private const int DisabledRowHeight = 48;
    private const int CurveHeight = 66;
    private const double TimelineInset = 10;
    private const double TimelineEndSpace = 94;
    private sealed record TrackRow(Border Header, Button Select, TextBlock Name, Canvas Track, Border Playhead, TextBlock State,
        SequenceOutputCurve? Curve, Button? Add, bool Collapsed, Button? Play, Button? Stop);

    private readonly Dictionary<int, TrackRow> _rows = [];
    private readonly HashSet<int> _expandedCurves = [];
    private readonly HashSet<int> _liveSlots = [];
    private enum CurveVisibility { Selected, All, Hidden }
    private CurveVisibility _curveVisibility;
    private readonly TranslateTransform _rulerPan = new();
    private readonly Animation _trackSettingsEntrance = new()
    {
        Duration = TimeSpan.FromMilliseconds(150),
        Easing = new CubicEaseOut(),
        Children =
        {
            new KeyFrame
            {
                Cue = new Cue(0),
                Setters =
                {
                    new Setter(OpacityProperty, 0.35),
                    new Setter(TranslateTransform.XProperty, 10d)
                }
            },
            new KeyFrame
            {
                Cue = new Cue(1),
                Setters =
                {
                    new Setter(OpacityProperty, 1d),
                    new Setter(TranslateTransform.XProperty, 0d)
                }
            }
        }
    };
    private Action? _cancelGesture;
    private SequencerViewModel? _model;
    private SequencerDocument? _shownDocument;
    private bool _observing;
    private int _lane = -1;
    private int _block = -1;
    private int _snap = 100;
    private double _scale = 0.12;
    private Button? _startShared;
    private Button? _stopShared;
    private Button? _stopAll;
    private Button? _addTrack;
    private Button? _setupAddTrack, _resizeCapacity;
    private TextBlock? _resizeUnavailable;
    private NumericUpDown? _capacityTracks, _capacitySlots;
    private ComboBox? _profile;
    private CheckBox? _activation, _power;
    private Button? _readDevice, _applyDevice, _requestStatus, _manageTracks;
    private string? _inputLanguage;
    private bool _syncingScrollbar;
    private bool _narrowInspector;
    private bool _detailsOpen = true;
    private GridLength _inspectorWidth = new(340);
    private bool _reflectingControls;
    private bool _savingInline;
    private Button? _sharedTriggerLink;
    private bool _setupFromTrack;

    public SequencerView()
    {
        InitializeComponent();
        TimedActionEditor.FunctionsRequested += () => FunctionRequested?.Invoke(8);
        TimedActionEditor.RouterRequested += () => RouterRequested?.Invoke();
        TimeRuler.RenderTransform = _rulerPan;
        Focusable = true;
        KeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            if (_cancelGesture is not null)
            {
                _cancelGesture.Invoke();
                Refresh();
            }
            else if (SetupOverlay.IsVisible) CloseSetup();
            else if (InspectorPanel.IsVisible) SetDetailsOpen(false);
            else return;
            e.Handled = true;
        };
        ActualThemeVariantChanged += (_, _) => Refresh();
        SizeChanged += (_, e) =>
        {
            var width = e.NewSize.Width < 570 ? 132 : LaneHeaderWidth;
            TimelineGrid.ColumnDefinitions[0].Width = new GridLength(width);
            RulerGrid.ColumnDefinitions[0].Width = new GridLength(width);
            TimeScrollbar.Margin = new Thickness(width, 0, 0, 0);
            Workspace.ColumnDefinitions[2].MaxWidth = Math.Max(240, e.NewSize.Width - 408);
            var narrow = e.NewSize.Width < 920;
            if (_narrowInspector != narrow)
            {
                _narrowInspector = narrow;
                UpdateInspectorLayout();
            }
        };
        TimeScroll.SizeChanged += (_, e) =>
        {
            if (_model is { } model && Math.Abs(e.NewSize.Width - e.PreviousSize.Width) > 1)
            {
                BuildTimeline(model);
                RefreshPlayback();
            }
        };
        TimeScroll.ScrollChanged += (_, _) => UpdateScrollbar();
        TimeScrollbar.ValueChanged += (_, _) =>
        {
            if (!_syncingScrollbar) TimeScroll.Offset = new Vector(TimeScrollbar.Value, 0);
        };
        TimeScroll.AddHandler(PointerWheelChangedEvent, ZoomTimeline, Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }

    internal event Action? RouterRequested;
    internal event Action<int>? FunctionRequested;
    internal void OpenTimedAction() => TimedActionEditor.Open();
    private void OpenRouterClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (SetupOverlay.IsVisible) CloseSetup();
        RouterRequested?.Invoke();
    }

    private void SetupClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (SetupOverlay.IsVisible) CloseSetup();
        else OpenSetup();
    }

    private void CloseSetupClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => CloseSetup();

    private void OpenSetup(bool sharedTrigger = false)
    {
        _setupFromTrack = sharedTrigger;
        SetupOverlay.IsVisible = true;
        Workspace.IsEnabled = false;
        LaneTools.IsEnabled = TimelineTools.IsEnabled = DetailsButton.IsEnabled = false;
        InputPanel.IsEnabled = false;
        SetupScroll.Offset = default;
        CloseSetupButton.Focus();
        if (sharedTrigger)
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                if (!SetupOverlay.IsVisible) return;
                SharedTriggerTools.BringIntoView();
                SharedTriggerTools.GetVisualDescendants().OfType<ComboBox>().FirstOrDefault()?.Focus();
            }, Avalonia.Threading.DispatcherPriority.Loaded);
    }

    private void CloseSetup()
    {
        SetupOverlay.IsVisible = false;
        Workspace.IsEnabled = true;
        LaneTools.IsEnabled = TimelineTools.IsEnabled = DetailsButton.IsEnabled = true;
        InputPanel.IsEnabled = true;
        if (!_setupFromTrack || _sharedTriggerLink?.Focus() != true) SetupButton.Focus();
    }

    private void DetailsClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => SetDetailsOpen(!_detailsOpen);

    private void ReopenDetailsFromTimeline(object? sender, PointerPressedEventArgs e)
    {
        if (!_detailsOpen && _lane >= 0 && e.GetCurrentPoint(Workspace).Properties.IsLeftButtonPressed)
            SetDetailsOpen(true);
    }

    private void SetDetailsOpen(bool open)
    {
        _detailsOpen = open;
        UpdateInspectorLayout();
        if (open) InspectorTitle.Focus();
        else DetailsButton.Focus();
    }

    private void UpdateInspectorLayout()
    {
        var visible = _lane >= 0 && _detailsOpen;
        var besideTimeline = visible && !_narrowInspector;
        var inspectorColumn = Workspace.ColumnDefinitions[2];
        if (InspectorSplitter.IsVisible && !besideTimeline)
            _inspectorWidth = inspectorColumn.Width;
        if (InspectorSplitter.IsVisible != besideTimeline)
        {
            Workspace.ColumnDefinitions[0].MinWidth = besideTimeline ? 400 : 0;
            Workspace.ColumnDefinitions[1].Width = new GridLength(besideTimeline ? 8 : 0);
            inspectorColumn.MinWidth = besideTimeline ? 240 : 0;
            inspectorColumn.Width = besideTimeline ? _inspectorWidth : new GridLength(0);
            InspectorSplitter.IsVisible = besideTimeline;
        }
        InspectorPanel.IsVisible = visible;
        DetailsButton.IsVisible = _lane >= 0 && !visible;
        Workspace.RowSpacing = _narrowInspector && visible ? 6 : 0;
        Workspace.RowDefinitions[0].Height = new GridLength(_narrowInspector && visible ? 3 : 1, GridUnitType.Star);
        Workspace.RowDefinitions[1].Height = new GridLength(_narrowInspector && visible ? 2 : 0, GridUnitType.Star);
        Grid.SetColumn(InspectorPanel, besideTimeline ? 2 : 0);
        Grid.SetRow(InspectorPanel, _narrowInspector && visible ? 1 : 0);
    }

    private void BackToTrackClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        SelectLane(_lane);
        InspectorTitle.Focus();
    }

    internal void BindSession(SequencerViewModel? model)
    {
        Observe(false);
        if (_model != model)
        {
            _lane = -1;
            _block = -1;
        }
        _model = model;
        _liveSlots.Clear();
        _shownDocument = null;
        _inputLanguage = null;
        Observe(this.IsAttachedToVisualTree());
        if (_observing) Refresh();
    }

    internal void SelectLane(int slot)
    {
        if (_model is not { } model || slot < 0 || slot >= model.Capabilities.LaneCount) return;
        var switchedLane = slot != _lane && InspectorPanel.IsEffectivelyVisible;
        _lane = slot;
        _block = -1;
        _detailsOpen = true;
        Refresh();
        if (switchedLane) _ = _trackSettingsEntrance.RunAsync(InspectorContent);
        if (_rows.TryGetValue(slot, out var row))
            row.Header.BringIntoView();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Observe(true);
        Refresh();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _cancelGesture?.Invoke();
        if (SetupOverlay.IsVisible) CloseSetup();
        Observe(false);
        base.OnDetachedFromVisualTree(e);
    }

    private void Observe(bool enabled)
    {
        if (_model is null || _observing == enabled) return;
        _observing = enabled;
        if (enabled)
        {
            _model.DocumentChanged += OnDocumentChanged;
            _model.PlaybackChanged += RefreshPlayback;
            _model.FrameChanged += RefreshPlayback;
            _model.InputChanged += ReflectInput;
            UiLanguage.Changed += OnLanguageChanged;
        }
        else
        {
            _model.DocumentChanged -= OnDocumentChanged;
            _model.PlaybackChanged -= RefreshPlayback;
            _model.FrameChanged -= RefreshPlayback;
            _model.InputChanged -= ReflectInput;
            UiLanguage.Changed -= OnLanguageChanged;
        }
    }

    private void OnLanguageChanged(object? sender, EventArgs e) => Refresh();

    private void OnDocumentChanged()
    {
        if (!_savingInline)
        {
            Refresh();
            return;
        }
        if (_model is not { } model) return;
        UpdateInspectorHeading(model);
        foreach (var (slot, row) in _rows)
        {
            row.Name.Text = TrackName(model, slot);
            Avalonia.Automation.AutomationProperties.SetName(row.Select, row.Name.Text);
        }
        if (_manageTracks?.ContextMenu is { } menu)
            for (var slot = 0; slot < menu.Items.Count; slot++)
                if (menu.Items[slot] is MenuItem item) item.Header = ManageTrackLabel(model, slot);
        RefreshPlayback();
    }

    private void SaveInline(SequencerViewModel model)
    {
        _savingInline = true;
        try { model.SaveEdit(); }
        finally { _savingInline = false; }
    }

    private void Refresh()
    {
        if (_model is not { } model) return;
        if (_lane >= model.Capabilities.LaneCount ||
            (_shownDocument is not null && _shownDocument != model.Document &&
                _lane >= 0 && !IsConfigured(model.Document.Lanes[_lane])))
        {
            _lane = -1;
            _block = -1;
        }
        if (_lane < 0)
            _lane = TrackSlots(model).FirstOrDefault(slot => model.Document.Lanes[slot].Enabled, -1);
        _shownDocument = model.Document;
        if (_lane < 0 || _block >= model.Document.Lanes[_lane].Blocks.Count) _block = -1;
        var offset = TimeScroll.Offset;
        BuildTransport(model);
        BuildSetup(model);
        BuildTimeline(model);
        BuildInspectors(model);
        UpdateInspectorLayout();
        InputPanel.IsVisible = false;
        TimedActionEditor.DataContext = model.TimedAction;
        TimedActionEditor.IsVisible = model.IsConnected;
        if (!model.IsConnected && (Inputs.Children.Count != model.Capabilities.InputCount || _inputLanguage != UiLanguage.Current))
        {
            Inputs.Children.Clear();
            BuildInputs(model);
            _inputLanguage = UiLanguage.Current;
        }
        if (!model.IsConnected)
            for (var input = 1; input <= model.Capabilities.InputCount; input++) ReflectInput(input, model.Inputs[input - 1]);
        TimeScroll.Offset = offset;
        RefreshPlayback();
    }

    private void BuildTransport(SequencerViewModel model)
    {
        Transport.Children.Clear();
        DeviceTools.Children.Clear();
        Transport.IsVisible = !model.IsConnected;
        DeviceTools.IsVisible = model.IsConnected;
        _power = null;
        _readDevice = _applyDevice = _requestStatus = null;
        if (model.IsConnected)
        {
            _applyDevice = ToolbarButton(DeviceTools, "save", Get("ApplyDevice"), model.ApplyDevice, showLabel: true);
            _applyDevice.Classes.Add("primary");
            ToolTip.SetTip(_applyDevice, Get("SaveSafety"));
            _readDevice = ToolbarButton(DeviceTools, "refresh", Get("ReadSafety"), model.ReadDevice);
            _startShared = _stopShared = _stopAll = null;
        }
        else
        {
            _startShared = ToolbarButton(Transport, "play", Get("PreviewAll"), () => { model.SetPower(true); model.StartShared();
                for (var n = 0; n < model.Capabilities.LaneCount; n++) if (model.Document.Lanes[n].Independent) model.StartLane(n); });
            _stopShared = null;
            _stopAll = ToolbarButton(Transport, "stop", Get("StopPreview"), () => { model.StopAll(); model.SetPower(false); });
        }
        LaneTools.Children.Clear();
        _addTrack = ToolbarButton(LaneTools, "plus", Get("AddTrack"), () => AddTrack(model), showLabel: true);
        _manageTracks = MenuButton(Get("ManageTracks"), Enumerable.Range(0, model.Capabilities.LaneCount)
            .Select(slot => (ManageTrackLabel(model, slot), (Action)(() => SelectLane(slot)))));
        StyleToolbarButton(_manageTracks, "tracks", Get("ManageTracks"), showLabel: true);
        LaneTools.Children.Add(_manageTracks);

        TimelineTools.Children.Clear();
        int[] grids = [100, 250, 500, 1000];
        var snap = Picker(TimelineTools, Get("Snap"), grids.Select(ms => $"{ms} ms").ToArray(), Array.IndexOf(grids, _snap),
            index => _snap = grids[index], inline: true);
        snap.MinHeight = 32;
        snap.Margin = new Thickness(0);
        var zoom = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        TimelineTools.Children.Add(zoom);
        ToolbarButton(zoom, "minus", Get("ZoomOut"), () => SetScale(_scale / 1.35));
        ToolbarButton(zoom, "plus", Get("ZoomIn"), () => SetScale(_scale * 1.35));
        ToolbarButton(zoom, "fit", Get("Fit"), () =>
            SetScale(Math.Max(1, TimeScroll.Viewport.Width - TimelineEndSpace - 1) /
                Math.Max(1000, Longest(model, _rows.Keys.Where(slot => !IsCollapsed(model, slot)))),
                0, resetOffset: true));
    }

    private void BuildSetup(SequencerViewModel model)
    {
        ActivationTools.Children.Clear();
        SetupTools.Children.Clear();
        SharedTriggerTools.Children.Clear();
        _setupAddTrack = _resizeCapacity = null;
        _resizeUnavailable = null;
        _capacityTracks = _capacitySlots = null;
        ActivationTools.Children.Add(SectionTitle(Get("Module")));
        _activation = Check(Get("Activate"), model.Activated, enabled =>
        {
            if (!_reflectingControls) model.SetActivated(enabled);
        });
        ActivationTools.Children.Add(_activation);

        SharedTriggerTools.Children.Add(HelperText(Get("SharedStartHelp")));
        if (model.IsConnected) ActionButton(SharedTriggerTools, "↗ " + Get("SharedStartFunction"), () => { CloseSetup(); FunctionRequested?.Invoke(9); });
        RoutingHelp.IsVisible = SetupRouterButton.IsVisible = false;
        if (model.IsConnected)
        {
            var tracks = _capacityTracks = Number(SetupTools, Get("ExposedTracks"), model.Capabilities.LaneCount, 0, model.BoardCapacity.LaneCount, 1);
            var slots = _capacitySlots = Number(SetupTools, Get("ExposedSlots"), model.Capabilities.TotalBlocks, 0, model.BoardCapacity.TotalBlocks, 1);
            _resizeCapacity = ActionButton(SetupTools, Get("UpdateCapacity"), () => model.ResizeCapacity(ReadEnteredNumber(tracks, model.Capabilities.LaneCount), ReadEnteredNumber(slots, model.Capabilities.TotalBlocks)));
            _resizeUnavailable = HelperText("");
            SetupTools.Children.Add(_resizeUnavailable);
            SetupTools.Children.Add(HelperText(Get("CapacityHelp")));
            tracks.ValueChanged += (_, _) => RefreshCapacityControls(model);
            slots.ValueChanged += (_, _) => RefreshCapacityControls(model);
            tracks.PropertyChanged += (_, change) =>
            {
                if (change.Property == NumericUpDown.TextProperty) RefreshCapacityControls(model);
            };
            slots.PropertyChanged += (_, change) =>
            {
                if (change.Property == NumericUpDown.TextProperty) RefreshCapacityControls(model);
            };
        }
        _setupAddTrack = ActionButton(SetupTools, Get("AddTrack"), () => { CloseSetup(); AddTrack(model); });

        SetupTools.Children.Add(SectionTitle(Get("WorkspaceSettings")));
        Picker(SetupTools, Get("Curves"), [Get("SelectedCurve"), Get("AllCurves"), Get("HideCurves")],
            (int)_curveVisibility, index =>
        {
            _curveVisibility = (CurveVisibility)index;
            BuildTimeline(model);
            RefreshPlayback();
        });
        _profile = model.IsConnected ? null : Picker(SetupTools, Get("Profile"),
            [Get("Light"), Get("Expanded")], model.Document.Expanded ? 1 : 0, index => model.SetExpanded(index == 1));
        var usage = string.Format(Get("Usage"), model.BlockCount, model.Capabilities.TotalBlocks, model.Capabilities.BlocksPerLane);
        var count = HelperText(usage);
        count.Classes.Set("warning", !model.Fits);
        SetupTools.Children.Add(count);
        var rateTools = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        SetupTools.Children.Add(rateTools);
        var rate = Number(rateTools, Get("TelemetryRate"), model.Document.TelemetryHz, 0, 10, 1);
        ToolTip.SetTip(rate, "SEQ_HZ_TEL");
        var setRate = ActionButton(rateTools, Get("SetRate"), () =>
        {
            model.Document.TelemetryHz = ReadNumber(rate, 5);
            model.SaveEdit();
        });
        setRate.VerticalAlignment = VerticalAlignment.Bottom;
        setRate.Margin = new Thickness(0, 0, 0, 7);
    }

    private void SetScale(double scale)
        => SetScale(scale, 0);

    private void SetScale(double scale, double anchor, bool resetOffset = false)
    {
        if (_model is not { } model || _cancelGesture is not null) return;
        var timeAtAnchor = (TimeScroll.Offset.X + anchor - TimelineInset) / _scale;
        _scale = Math.Clamp(scale, 0.0005, 0.48);
        BuildTimeline(model);
        var target = resetOffset ? 0 : Math.Max(0, TimelineInset + timeAtAnchor * _scale - anchor);
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            TimeScroll.Offset = new Vector(target, 0);
            UpdateScrollbar();
        }, Avalonia.Threading.DispatcherPriority.Loaded);
        RefreshPlayback();
    }

    private void ZoomTimeline(object? sender, PointerWheelEventArgs e)
    {
        if (e.Delta.Y == 0) return;
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            SetScale(e.Delta.Y > 0 ? _scale * 1.35 : _scale / 1.35, e.GetPosition(TimeScroll).X);
            e.Handled = true;
        }
        else if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            TimeScroll.Offset = new Vector(TimeScroll.Offset.X - e.Delta.Y * 72, 0);
            e.Handled = true;
        }
    }

    private void UpdateScrollbar()
    {
        _syncingScrollbar = true;
        try
        {
            var viewport = TimeScroll.Viewport.Width;
            var maximum = Math.Max(0, TimeScroll.Extent.Width - viewport);
            TimeScrollbar.IsVisible = maximum > 1;
            TimeScrollbar.Maximum = maximum;
            TimeScrollbar.ViewportSize = viewport;
            TimeScrollbar.SmallChange = 40;
            TimeScrollbar.LargeChange = Math.Max(40, viewport * 0.8);
            TimeScrollbar.Value = TimeScroll.Offset.X;
            _rulerPan.X = -TimeScroll.Offset.X;
        }
        finally
        {
            _syncingScrollbar = false;
        }
    }

    private static int Longest(SequencerViewModel model, IEnumerable<int> slots) =>
        slots.Select(model.Duration).DefaultIfEmpty().Max();

    private static bool IsConfigured(SequenceLane lane) =>
        lane.Enabled || lane.Blocks.Count != 0 || !string.IsNullOrWhiteSpace(lane.Name) ||
        lane.Independent || lane.Autostart || lane.Repeat || lane.Trigger is not null ||
        lane.Output != SequenceOutputKind.Servo || lane.IdleValue != 1500;

    private static string TrackName(SequencerViewModel model, int slot) =>
        string.IsNullOrWhiteSpace(model.Document.Lanes[slot].Name)
            ? model.LaneName(slot)
            : $"{slot + 1}  {model.LaneName(slot)}";

    private static string ManageTrackLabel(SequencerViewModel model, int slot)
    {
        var lane = model.Document.Lanes[slot];
        var state = Get(lane.Enabled ? "Enabled" : IsConfigured(lane) ? "Disabled" : "UnusedTrack");
        return $"{TrackName(model, slot)} · {state}";
    }

    private int UnusedSlot(SequencerViewModel model) =>
        Enumerable.Range(0, model.Capabilities.LaneCount)
            .FirstOrDefault(slot => !IsConfigured(model.Document.Lanes[slot]) && !_liveSlots.Contains(slot), -1);

    private async void AddTrack(SequencerViewModel model)
    {
        if (!model.CanEdit) return;
        var slot = UnusedSlot(model);
        if (slot < 0 && model.CanExposeTrack)
        {
            var exposed = await model.ExposeNextTrackAsync();
            if (exposed is null) return;
            slot = exposed.Value;
        }
        if (slot < 0) return;
        var lane = model.Document.Lanes[slot];
        lane.Enabled = true;
        if (model.Document.Lanes.Take(model.Capabilities.LaneCount).FirstOrDefault(l => l != lane && l.Enabled && !l.Independent) is { } shared)
            lane.Autostart = shared.Autostart;
        _lane = slot;
        _block = -1;
        _detailsOpen = true;
        model.SaveEdit();
        if (_rows.TryGetValue(slot, out var row)) row.Header.BringIntoView();
    }

    private void UpdateLiveSlots(SequencerViewModel model)
    {
        var active = model.IsConnected
            ? Enumerable.Range(0, model.Capabilities.LaneCount)
                .Where(slot => model.Status(slot) is SequenceLaneStatus.Armed or SequenceLaneStatus.Running).ToArray()
            : [];
        if (active.Length == 0) _liveSlots.Clear();
        else _liveSlots.UnionWith(active);
    }

    private int[] TrackSlots(SequencerViewModel model) =>
        Enumerable.Range(0, model.Capabilities.LaneCount)
            .Where(slot => slot == _lane || _liveSlots.Contains(slot) || IsConfigured(model.Document.Lanes[slot])).ToArray();

    private bool IsCollapsed(SequencerViewModel model, int slot) =>
        slot != _lane && !model.Document.Lanes[slot].Enabled && !_liveSlots.Contains(slot);

    private void BuildTimeline(SequencerViewModel model)
    {
        _cancelGesture?.Invoke();
        UpdateLiveSlots(model);
        var slots = TrackSlots(model);
        if (_liveSlots.Count != 0)
            slots = _rows.Keys.Where(slot => slots.Contains(slot)).Concat(slots).Distinct().ToArray();
        LaneHeaders.Children.Clear();
        Timeline.Children.Clear();
        _rows.Clear();
        TimeRuler.Children.Clear();
        EmptyTimeline.IsVisible = slots.Length == 0;
        var borderBrush = Brush("VektorBorderBrush", Brushes.Gray);
        var accent = Brush("VektorGraphAccentBrush", Brushes.SteelBlue);
        var selectionBorder = Brush("VektorSelectionBorderBrush", Brushes.SteelBlue);
        var selectionSurface = Brush("VektorSelectionBrush", Brushes.Transparent);
        var viewportWidth = TimeScroll.Viewport.Width > 0 ? TimeScroll.Viewport.Width : TimeScroll.Bounds.Width;
        var width = Math.Max(Math.Max(1, viewportWidth),
            Longest(model, slots.Where(slot => !IsCollapsed(model, slot))) * _scale + TimelineEndSpace);
        long gridStep = 100;
        while (gridStep * _scale < Math.Max(12, width / 1200)) gridStep *= 2;
        var majorStep = gridStep;
        while (majorStep * _scale < 66) majorStep *= 2;

        TimeRuler.Width = width;
        for (long time = 0; time * _scale < width - 40; time += majorStep)
        {
            var label = Label($"{(time / 1000d).ToString("0.###", CultureInfo.CurrentCulture)} s");
            label.Classes.Add("muted");
            Place(TimeRuler, label, TimelineInset + time * _scale, 6);
        }

        foreach (var slot in slots)
        {
            var lane = model.Document.Lanes[slot];
            var selected = slot == _lane;
            var collapsed = IsCollapsed(model, slot);
            var showCurve = !collapsed && lane.Blocks.Count != 0 &&
                (_curveVisibility == CurveVisibility.All || _curveVisibility == CurveVisibility.Selected && selected);
            var rowHeight = collapsed ? DisabledRowHeight :
                BlockAreaHeight + (showCurve ? _expandedCurves.Contains(slot) ? 140 : CurveHeight : 0);
            var header = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                RowDefinitions = new RowDefinitions("Auto,Auto,*"),
                Margin = new Thickness(selected ? 5 : 7, 4, 7, 4), RowSpacing = 2
            };
            var trackName = new TextBlock { Text = TrackName(model, slot), TextTrimming = TextTrimming.CharacterEllipsis };
            var select = new Button
            {
                Content = trackName,
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left
            };
            select.Classes.Add("compact");
            select.Classes.Add("seq-track-label");
            select.Classes.Set("seq-current-track", selected);
            Avalonia.Automation.AutomationProperties.SetName(select, TrackName(model, slot));
            ToolTip.SetTip(select, TrackName(model, slot));
            select.Click += (_, _) =>
            {
                SelectLane(slot);
                InspectorTitle.Focus();
            };
            header.Children.Add(select);
            Button? play = null, stop = null;
            if (!model.IsConnected && lane.Independent && lane.Enabled)
            {
                var controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3 };
                Grid.SetColumn(controls, 1);
                play = LaneCommand(controls, "play", Get("PreviewTrack"), () => { model.SetPower(true); model.StartLane(slot); });
                stop = LaneCommand(controls, "stop", Get("StopPreview"), () => model.StopLane(slot));
                header.Children.Add(controls);
            }
            var status = Label("");
            status.Classes.Add("muted");
            Grid.SetRow(status, 1);
            Grid.SetColumnSpan(status, 2);
            header.Children.Add(status);
            if (showCurve && selected)
            {
                var expanded = _expandedCurves.Contains(slot);
                var action = Get(expanded ? "CollapseCurve" : "ExpandCurve");
                var caption = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5 };
                caption.Children.Add(new PathIcon
                {
                    Width = 8, Height = 8, VerticalAlignment = VerticalAlignment.Center,
                    Data = StreamGeometry.Parse(expanded ? "M0,5 L4,1 L8,5 L7,6 L4,3 L1,6 Z" :
                        "M0,1 L1,0 L4,3 L7,0 L8,1 L4,5 Z")
                });
                caption.Children.Add(new TextBlock { Text = SequenceOutputCurve.RangeLabel(lane.Output) });
                var toggle = new Button
                {
                    Content = caption, Margin = new Thickness(0, 14, 0, 0),
                    HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top
                };
                toggle.Classes.Add("compact");
                toggle.Classes.Add("seq-curve-toggle");
                Avalonia.Automation.AutomationProperties.SetName(toggle, action);
                ToolTip.SetTip(toggle, action);
                toggle.Click += (_, _) =>
                {
                    var restoreFocus = toggle.IsFocused;
                    if (!_expandedCurves.Remove(slot)) _expandedCurves.Add(slot);
                    BuildTimeline(model);
                    RefreshPlayback();
                    if (restoreFocus && _rows.TryGetValue(slot, out var updated))
                        updated.Header.GetVisualDescendants().OfType<Button>()
                            .FirstOrDefault(button => button.Classes.Contains("seq-curve-toggle"))?.Focus();
                };
                Grid.SetRow(toggle, 2);
                Grid.SetColumnSpan(toggle, 2);
                header.Children.Add(toggle);
            }
            var laneHeader = new Border
            {
                Height = rowHeight, BorderBrush = borderBrush, BorderThickness = new Thickness(0, 0, 1, 1),
                Background = selected ? selectionSurface : Brushes.Transparent,
                Child = selected
                    ? new Border { BorderBrush = selectionBorder, BorderThickness = new Thickness(2, 0, 0, 0), Child = header }
                    : header
            };
            laneHeader.Cursor = new Cursor(StandardCursorType.Hand);
            laneHeader.PointerPressed += (_, e) =>
            {
                // Buttons keep their own click actions (preview, stop, expand, name).
                if (e.Source is Visual source && (source is Button || source.GetVisualAncestors().OfType<Button>().Any())) return;
                SelectTrackSurface(laneHeader, slot, e);
            };
            LaneHeaders.Children.Add(laneHeader);

            var track = new Canvas { Width = width, Height = rowHeight, ClipToBounds = true,
                Background = selected ? selectionSurface : Brushes.Transparent };
            track.Cursor = new Cursor(StandardCursorType.Hand);
            track.PointerPressed += (_, e) =>
            {
                // Grid, curve and playhead are deliberately not hit-testable.
                // A background click selects the track, not a block; tile gestures own their events.
                if (e.Source == track) SelectTrackSurface(track, slot, e);
            };
            track.Children.Add(new TrackGrid
            {
                Width = width, Height = rowHeight, GridSpacing = gridStep * _scale,
                MajorGridInterval = (int)(majorStep / gridStep), LineBrush = borderBrush,
                GridLineHeight = showCurve ? BlockAreaHeight : rowHeight, IsHitTestVisible = false
            });
            Timeline.Children.Add(track);
            SequenceOutputCurve? curve = null;
            if (showCurve)
            {
                curve = new SequenceOutputCurve
                {
                    Lane = lane, Width = width, Height = rowHeight - BlockAreaHeight,
                    Scale = _scale, Inset = TimelineInset, GridSpacing = gridStep * _scale, Stroke = accent, GridBrush = borderBrush,
                    MarkerOutline = Brush("VektorPanelBrush", Brushes.Transparent),
                    MarkerBrush = Brush("VektorWarningBrush", Brushes.Orange),
                    SelectedBlock = selected ? _block : -1, IsHitTestVisible = false,
                    Opacity = lane.Enabled ? 1 : 0.45
                };
                Place(track, curve, 0, BlockAreaHeight);
            }
            var start = 0;
            for (var block = 0; !collapsed && block < lane.Blocks.Count; block++)
            {
                AddBlock(track, slot, block, start, lane.Blocks[block], accent, lane.Enabled);
                start += lane.Blocks[block].DurationMs;
            }
            Button? add = null;
            if (!collapsed && (slot == _lane || lane.Enabled && lane.Blocks.Count == 0))
            {
                add = CreateAddBlockButton(model, slot, append: true);
                add.Width = 74;
                Canvas.SetLeft(add, TimelineInset + start * _scale + 5);
                Canvas.SetTop(add, 15);
                track.Children.Add(add);
            }
            var playhead = new Border
            {
                Width = 2, Height = rowHeight, Background = Brush("VektorWarningBrush", Brushes.Orange),
                IsHitTestVisible = false, IsVisible = false
            };
            Place(track, playhead, TimelineInset, 0);
            _rows.Add(slot, new TrackRow(laneHeader, select, trackName, track, playhead, status, curve, add, collapsed, play, stop));
        }
    }

    private void SelectTrackSurface(Control surface, int slot, PointerPressedEventArgs e)
    {
        if (_cancelGesture is not null || !e.GetCurrentPoint(surface).Properties.IsLeftButtonPressed) return;
        e.Handled = true;
        if (_lane == slot && _block < 0 && _detailsOpen) return;
        SelectLane(slot);
    }

    private void AddBlock(Canvas track, int slot, int index, int start, SequenceBlock block, IBrush accent, bool enabled)
    {
        var width = Math.Max(1, block.DurationMs * _scale - 1);
        var brush = block.Kind switch
        {
            SequenceBlockKind.Set => Brush("VektorConnectedBrush", Brushes.SeaGreen),
            SequenceBlockKind.Ramp => accent,
            _ => Brush("VektorMutedTextBrush", Brushes.Gray)
        };
        var label = Get(block.Kind.ToString());
        var selected = slot == _lane && index == _block;
        var content = new Grid { ColumnDefinitions = new ColumnDefinitions("4,*,14"), ClipToBounds = true };
        var tint = new Border { Background = brush, Opacity = selected ? 0.22 : 0.10 };
        Grid.SetColumnSpan(tint, 3);
        content.Children.Add(tint);
        content.Children.Add(new Border { Background = brush });
        var text = new StackPanel { Margin = new Thickness(5, 3), Spacing = 2, IsHitTestVisible = false };
        text.Children.Add(new TextBlock { Text = label, FontWeight = FontWeight.SemiBold, FontSize = 11,
            TextTrimming = TextTrimming.CharacterEllipsis });
        var duration = new TextBlock { Text = $"{block.DurationMs} ms", FontSize = 10, Classes = { "muted" },
            TextTrimming = TextTrimming.CharacterEllipsis };
        text.Children.Add(duration);
        Grid.SetColumn(text, 1);
        content.Children.Add(text);
        var handle = new Border
        {
            Background = Brush("VektorInputBrush", Brushes.Transparent), Cursor = new Cursor(StandardCursorType.SizeWestEast),
            Child = new TextBlock { Text = "‖", FontSize = 13, Classes = { "muted" }, HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center }, IsVisible = width >= 28
        };
        Grid.SetColumn(handle, 2);
        ToolTip.SetTip(handle, Get("ResizeHelp"));
        content.Children.Add(handle);
        var tile = new Border
        {
            Width = width, Height = 44, Tag = index, Classes = { "seq-block" },
            Opacity = enabled ? 1 : 0.53, Child = content, ClipToBounds = true,
            Cursor = new Cursor(StandardCursorType.SizeAll), Focusable = true
        };
        tile.Classes.Set("seq-selected", selected);
        Avalonia.Automation.AutomationProperties.SetName(tile, $"{Get("Block")} {index + 1} · {label}");
        tile.KeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Enter or Key.Space)) return;
            _lane = slot;
            _block = index;
            _detailsOpen = true;
            Refresh();
            InspectorTitle.Focus();
            e.Handled = true;
        };
        ToolTip.SetTip(tile, $"{label} · {start} ms → {start + block.DurationMs} ms\n{Get("DragHelp")}");
        Place(track, tile, TimelineInset + start * _scale, 8);
        WireBlockPointer(track, tile, slot, index, block, duration);
    }

    private void WireBlockPointer(Canvas track, Border tile, int slot, int index, SequenceBlock block, TextBlock duration)
    {
        IPointer? pointer = null;
        var origin = 0d;
        var resizing = false;
        var dragging = false;
        var editable = false;
        var previewDuration = block.DurationMs;
        var destination = index;
        var originalWidth = track.Width;
        var originalLeft = Canvas.GetLeft(tile);
        var tiles = new List<Border>();
        var geometry = new List<(Border Tile, double Left, double Width)>();
        SequenceOutputCurve? curve = null;
        Button? add = null;
        var originalAddLeft = 0d;
        void Reset()
        {
            var captured = pointer;
            pointer = null;
            _cancelGesture = null;
            captured?.Capture(null);
            tile.RenderTransform = null;
            tile.ZIndex = 0;
            tile.Classes.Remove("seq-editing");
            duration.Text = $"{block.DurationMs} ms";
            track.Width = originalWidth;
            if (add is not null) Canvas.SetLeft(add, originalAddLeft);
            if (curve is not null)
            {
                curve.Preview = null;
                curve.Width = originalWidth;
                curve.SelectedBlock = slot == _lane ? _block : -1;
                curve.InvalidateVisual();
            }
            foreach (var item in geometry)
            {
                Canvas.SetLeft(item.Tile, item.Left);
                item.Tile.Width = item.Width;
            }
            GestureReadout.IsVisible = false;
        }
        tile.PointerPressed += (_, args) =>
        {
            if (pointer is not null || !args.GetCurrentPoint(tile).Properties.IsLeftButtonPressed) return;
            _cancelGesture?.Invoke();
            Focus();
            pointer = args.Pointer;
            origin = args.GetPosition(track).X;
            resizing = tile.Width >= 28 && args.GetPosition(tile).X >= tile.Width -
                (args.Pointer.Type == PointerType.Touch ? 26 : 16);
            dragging = false;
            editable = true;
            tiles = track.Children.OfType<Border>().Where(item => item.Tag is int).OrderBy(item => (int)item.Tag!).ToList();
            geometry = tiles.Select(item => (item, Canvas.GetLeft(item), item.Width)).ToList();
            curve = track.Children.OfType<SequenceOutputCurve>().FirstOrDefault();
            add = track.Children.OfType<Button>().FirstOrDefault();
            if (add is not null) originalAddLeft = Canvas.GetLeft(add);
            _cancelGesture = Reset;
            tile.ZIndex = 10;
            tile.Classes.Add("seq-editing");
            pointer.Capture(tile);
            args.Handled = true;
        };
        tile.PointerMoved += (_, args) =>
        {
            if (!ReferenceEquals(args.Pointer, pointer) || !editable) return;
            if (_model is not { } model) { Reset(); return; }
            var dx = args.GetPosition(track).X - origin;
            dragging |= Math.Abs(dx) >= 5;
            if (!dragging) return;
            var blocks = model.Document.Lanes[slot].Blocks;
            var order = Enumerable.Range(0, blocks.Count).ToList();
            if (resizing)
            {
                previewDuration = SnapDuration(block.DurationMs + dx / _scale);
                duration.Text = $"{previewDuration} ms";
                GestureText.Text = $"{Get("Duration")}  {previewDuration}";
            }
            else
            {
                var centerTime = (originalLeft - TimelineInset + dx) / _scale + block.DurationMs / 2d;
                var elapsed = 0;
                var insertion = 0;
                foreach (var item in blocks)
                {
                    if (centerTime < elapsed + item.DurationMs / 2d) break;
                    elapsed += item.DurationMs;
                    insertion++;
                }
                destination = Math.Clamp(insertion > index ? insertion - 1 : insertion, 0, blocks.Count - 1);
                order.Remove(index);
                order.Insert(destination, index);
                tile.RenderTransform = new TranslateTransform(Math.Max(-originalLeft + TimelineInset, dx), 0);
                GestureText.Text = $"{Get("Block")} {index + 1} → {destination + 1}";
            }
            var time = 0;
            var preview = new List<SequenceBlock>();
            foreach (var itemIndex in order)
            {
                var item = blocks[itemIndex];
                if (resizing && itemIndex == index) item = item with { DurationMs = previewDuration };
                if (resizing || itemIndex != index) Canvas.SetLeft(tiles[itemIndex], TimelineInset + time * _scale);
                tiles[itemIndex].Width = Math.Max(1, item.DurationMs * _scale - 1);
                preview.Add(item);
                time += item.DurationMs;
            }
            track.Width = Math.Max(originalWidth, time * _scale + TimelineEndSpace);
            if (add is not null) Canvas.SetLeft(add, TimelineInset + time * _scale + 5);
            if (curve is not null)
            {
                curve.Preview = preview;
                curve.SelectedBlock = resizing ? index : destination;
                curve.Width = track.Width;
                curve.InvalidateVisual();
            }
            GestureReadout.IsVisible = true;
            args.Handled = true;
        };
        tile.PointerReleased += (_, args) =>
        {
            if (!ReferenceEquals(args.Pointer, pointer) || _model is not { } model) return;
            Reset();
            args.Handled = true;
            _lane = slot;
            _block = index;
            _detailsOpen = true;
            if (!dragging || !editable)
            {
                Refresh();
                return;
            }
            var blocks = model.Document.Lanes[slot].Blocks;
            if (resizing)
                blocks[index] = block with { DurationMs = previewDuration };
            else
            {
                blocks.RemoveAt(index);
                _block = destination;
                blocks.Insert(_block, block);
            }
            model.SaveEdit();
        };
        tile.PointerCaptureLost += (_, _) =>
        {
            if (pointer is not null) { Reset(); Refresh(); }
        };
    }

    private int SnapDuration(double duration) => (int)Math.Clamp(Math.Round(duration / _snap) * _snap,
        SequencerViewModel.MinDuration, SequencerViewModel.MaxDuration);

    private void BuildInspectors(SequencerViewModel model)
    {
        LaneEditor.Children.Clear();
        BlockEditor.Children.Clear();
        _sharedTriggerLink = null;
        InspectorScroll.Offset = default;
        UpdateInspectorHeading(model);
        LaneEditor.IsVisible = _lane >= 0 && _block < 0;
        BlockEditor.IsVisible = _block >= 0;
        if (_lane < 0) return;
        if (_block < 0) BuildLaneEditor(model, _lane);
        else BuildBlockEditor(model, _lane);
    }

    private void UpdateInspectorHeading(SequencerViewModel model)
    {
        if (_lane < 0) return;
        var lane = model.Document.Lanes[_lane];
        BackToTrack.IsVisible = _block >= 0;
        BackToTrack.Content = $"‹ {model.LaneName(_lane)}";
        Avalonia.Automation.AutomationProperties.SetName(BackToTrack, Get("BackToTrack"));
        InspectorHeading.BorderThickness = new Thickness(_block < 0 ? 2 : 0, 0, 0, 0);
        InspectorHeading.Padding = new Thickness(_block < 0 ? 7 : 0, 0, 0, 0);
        InspectorTitle.Text = _block < 0
            ? string.Format(Get("TrackSettings"), model.LaneName(_lane))
            : $"{Get("Block")} {_block + 1} · {Get(lane.Blocks[_block].Kind.ToString())}";
        InspectorSubtitle.IsVisible = _block < 0 && !string.IsNullOrWhiteSpace(lane.Name);
        InspectorSubtitle.Text = string.Format(Get("HardwareSlot"), _lane + 1);
    }

    private void BuildLaneEditor(SequencerViewModel model, int slot)
    {
        var lane = model.Document.Lanes[slot];
        bool CanCommit() => model.CanEdit && slot < model.Capabilities.LaneCount &&
            ReferenceEquals(model.Document.Lanes[slot], lane);
        var track = new StackPanel { Spacing = 4 };
        LaneEditor.Children.Add(track);
        InlineTextField(track, Get("Name"), () => lane.Name,
            value => value.Length <= 12 && value.All(c => c is >= ' ' and <= '~'),
            Get("NameError"), CanCommit, value =>
            {
                lane.Name = value;
                SaveInline(model);
            });
        track.Children.Add(Check(Get("LaneEnabled"), lane.Enabled, enabled =>
        {
            lane.Enabled = enabled;
            if (enabled && !lane.Independent && model.Document.Lanes.Take(model.Capabilities.LaneCount).FirstOrDefault(l => l != lane && l.Enabled && !l.Independent) is { } shared)
                lane.Autostart = shared.Autostart;
            model.SaveEdit();
        }));

        var output = AddSection(LaneEditor, Get("Output"));
        BuildLaneOutput(model, lane, output, CanCommit);

        var playback = AddSection(LaneEditor, Get("Playback"));
        if (model.IsConnected) playback.Children.Add(HelperText(Get("DevicePlaybackHelp")));
        var repeat = Check(Get("Repeat"), lane.Repeat, enabled => { lane.Repeat = enabled; model.SaveEdit(); });
        ToolTip.SetTip(repeat, $"SEQ{slot + 1}_REPEAT");
        playback.Children.Add(repeat);
        Picker(playback, Get("Clock"), [Get("Shared"), Get("Independent")], lane.Independent ? 1 : 0,
            index =>
            {
                lane.Independent = index == 1;
                if (!lane.Independent && model.Document.Lanes.Take(model.Capabilities.LaneCount).FirstOrDefault(l => l != lane && l.Enabled && !l.Independent) is { } shared)
                    lane.Autostart = shared.Autostart;
                model.SaveEdit();
            });
        Picker(playback, Get("StartMode"), [Get("RcSwitch"), Get("AtBoot")], lane.Autostart ? 1 : 0, index =>
        {
            lane.Autostart = index == 1;
            if (!lane.Independent)
                foreach (var other in model.Document.Lanes.Take(model.Capabilities.LaneCount).Where(l => !l.Independent && l.Enabled)) other.Autostart = lane.Autostart;
            model.SaveEdit();
        });
        if (!lane.Autostart)
        {
            var type = lane.Independent ? slot + 10 : 9;
            var assigned = model.Functions?.Slots.Where(f => f.Configuration.Type == type).ToArray() ?? [];
            var label = assigned.Length == 0 ? Get("AssignRcFunction") : string.Join(", ", assigned.Select(f => $"F{f.Number} · {f.SourceDisplay}{(f.Enabled ? "" : " (" + Get("Disabled") + ")")}"));
            if (model.IsConnected)
                ActionButton(playback, $"↗ {label}", () => FunctionRequested?.Invoke(type));
            playback.Children.Add(HelperText(lane.Independent ? Get("SwitchHelp") : Get("SharedSwitchHelp")));
        }
        else playback.Children.Add(HelperText(Get("BootHelp")));
        if (model.IsConnected && model.Router is { } router)
        {
            var endpoint = $"SEQ{slot + 1}.OUT";
            var destinations = router.Routes.Where(r => r.Source == endpoint && r.Destination != "--").Select(r => r.Destination).ToArray();
            ActionButton(output, "↗ " + (destinations.Length == 0 ? Get("AssignPwm") : string.Join(", ", destinations)), () => RouterRequested?.Invoke());
        }
    }

    private void BuildLaneOutput(SequencerViewModel model, SequenceLane lane, Panel output, Func<bool> canCommit)
    {
        var picker = Picker(output, Get("OutputType"), [Get("Servo"), Get("Binary")], (int)lane.Output, null);
        var review = new StackPanel { Spacing = 5, IsVisible = false };
        output.Children.Add(review);
        var explanation = HelperText("");
        review.Children.Add(explanation);
        var actions = new WrapPanel();
        review.Children.Add(actions);
        var target = lane.Output;
        ActionButton(actions, Get("ConvertOutput"), () =>
        {
            if (canCommit() && target != lane.Output) ConvertOutput(target);
        }).Classes.Add("primary");
        ActionButton(actions, Get("Cancel"), () => picker.SelectedIndex = (int)lane.Output);

        var idle = new StackPanel();
        output.Children.Add(idle);
        if (lane.Output == SequenceOutputKind.Binary)
        {
            Picker(idle, Get("IdleOutput"), [Get("Off"), Get("On")], lane.IdleValue, index =>
            {
                if (!canCommit() || index == lane.IdleValue) return;
                lane.IdleValue = index;
                SaveInline(model);
            });
        }
        else
        {
            InlineTextField(idle, $"{Get("IdleOutput")} (µs)", () => lane.IdleValue.ToString(CultureInfo.CurrentCulture),
                value => int.TryParse(value, NumberStyles.Integer, CultureInfo.CurrentCulture, out var amount) && amount is >= 1000 and <= 2000,
                Get("IdleError"), canCommit, value =>
                {
                    var amount = int.Parse(value, CultureInfo.CurrentCulture);
                    if (amount == lane.IdleValue) return;
                    lane.IdleValue = amount;
                    SaveInline(model);
                });
        }
        picker.SelectionChanged += (_, _) =>
        {
            if (!canCommit() || picker.SelectedIndex < 0) return;
            target = (SequenceOutputKind)picker.SelectedIndex;
            if (target == lane.Output)
            {
                review.IsVisible = false;
                idle.IsEnabled = true;
                return;
            }
            if (lane.Blocks.All(block => block.Kind == SequenceBlockKind.Wait))
            {
                ConvertOutput(target);
                return;
            }
            explanation.Text = Get(target == SequenceOutputKind.Binary ? "ConvertToBinaryHint" : "ConvertToServoHint");
            review.IsVisible = true;
            idle.IsEnabled = false;
        };

        void ConvertOutput(SequenceOutputKind kind)
        {
            lane.Output = kind;
            lane.IdleValue = kind == SequenceOutputKind.Servo ? 1500 : 0;
            for (var i = 0; i < lane.Blocks.Count; i++)
            {
                var old = lane.Blocks[i];
                if (old.Kind == SequenceBlockKind.Wait) continue;
                lane.Blocks[i] = old with
                {
                    Kind = kind == SequenceOutputKind.Binary ? SequenceBlockKind.Set : old.Kind,
                    From = lane.IdleValue,
                    To = kind == SequenceOutputKind.Servo ? (old.To == 0 ? 1000 : 2000) : (old.To > 1500 ? 1 : 0)
                };
            }
            model.SaveEdit();
        }
    }

    private void BuildBlockEditor(SequencerViewModel model, int slot)
    {
        var lane = model.Document.Lanes[slot];
        if (lane.Blocks.Count > model.Capabilities.BlocksPerLane)
        {
            var limit = HelperText(Get("LaneLimit"));
            limit.Classes.Add("warning");
            BlockEditor.Children.Add(limit);
        }
        var block = lane.Blocks[_block];
        var duration = Number(BlockEditor, Get("Duration"), block.DurationMs,
            SequencerViewModel.MinDuration, SequencerViewModel.MaxDuration, SequencerViewModel.MinDuration);
        Func<int> from = block.Kind == SequenceBlockKind.Ramp
            ? OutputEditor(BlockEditor, Get("From"), lane.Output, block.From) : () => block.From;
        Func<int> to = block.Kind != SequenceBlockKind.Wait
            ? OutputEditor(BlockEditor, Get("To"), lane.Output, block.To) : () => block.To;
        var position = _block;
        void CommitBlock()
        {
            if (_lane != slot || _block != position || !ReferenceEquals(model.Document.Lanes[slot], lane)) return;
            var updated = block with { DurationMs = ReadNumber(duration, block.DurationMs), From = from(), To = to() };
            if (lane.Blocks[position] == updated) return;
            lane.Blocks[position] = updated;
            SaveInline(model); BuildTimeline(model); RefreshPlayback();
        }
        foreach (var editor in BlockEditor.Children.OfType<Panel>().SelectMany(p => p.Children).ToArray())
        {
            if (editor is NumericUpDown number) number.ValueChanged += (_, _) => CommitBlock();
            if (editor is ComboBox picker) picker.SelectionChanged += (_, _) => CommitBlock();
        }
        ActionButton(BlockEditor, Get("ApplyBlock"), CommitBlock).HorizontalAlignment = HorizontalAlignment.Left;
        var actions = new WrapPanel();
        BlockEditor.Children.Add(actions);
        var earlier = ActionButton(actions, "←", () => MoveBlock(-1));
        earlier.IsEnabled = _block > 0;
        ToolTip.SetTip(earlier, Get("Earlier"));
        Avalonia.Automation.AutomationProperties.SetName(earlier, Get("Earlier"));
        var later = ActionButton(actions, "→", () => MoveBlock(1));
        later.IsEnabled = _block + 1 < lane.Blocks.Count;
        ToolTip.SetTip(later, Get("Later"));
        Avalonia.Automation.AutomationProperties.SetName(later, Get("Later"));
        ActionButton(actions, Get("Duplicate"), () =>
        {
            if (!model.CanAdd(slot)) return;
            lane.Blocks.Insert(++_block, block);
            model.SaveEdit();
        }).IsEnabled = model.CanAdd(slot);
        ActionButton(actions, Get("Delete"), () =>
        {
            lane.Blocks.RemoveAt(_block);
            _block = Math.Min(_block, lane.Blocks.Count - 1);
            model.SaveEdit();
        });
        BlockEditor.Children.Add(CreateAddBlockButton(model, slot, append: false));
        void MoveBlock(int delta)
        {
            var next = _block + delta;
            if (next < 0 || next >= lane.Blocks.Count) return;
            (lane.Blocks[_block], lane.Blocks[next]) = (lane.Blocks[next], lane.Blocks[_block]);
            _block = next;
            model.SaveEdit();
        }
    }

    private Button CreateAddBlockButton(SequencerViewModel model, int slot, bool append)
    {
        var lane = model.Document.Lanes[slot];
        var button = MenuButton(Get(append ? "AddBlock" : "InsertBlockAfter"), Enum.GetValues<SequenceBlockKind>()
            .Where(kind => kind != SequenceBlockKind.Ramp || lane.Output != SequenceOutputKind.Binary)
            .Select(kind => (Get(kind.ToString()), (Action)(() =>
            {
                if (!model.CanAdd(slot)) return;
                _block = append || _lane != slot || _block < 0 ? lane.Blocks.Count : _block + 1;
                _lane = slot;
                var to = lane.Output == SequenceOutputKind.Binary ? 1 : 1600;
                lane.Blocks.Insert(_block, new SequenceBlock(kind, 1000, lane.IdleValue, to));
                _detailsOpen = true;
                model.SaveEdit();
                if (append && _rows.TryGetValue(slot, out var updated))
                    updated.Track.Children.OfType<Border>().FirstOrDefault(tile => Equals(tile.Tag, _block))?.BringIntoView();
            }))));
        button.IsEnabled = model.CanAdd(slot);
        button.HorizontalAlignment = HorizontalAlignment.Left;
        return button;
    }

    private static Button MenuButton(string label, IEnumerable<(string Label, Action Invoke)> choices)
    {
        var button = new Button { Content = label, Margin = new Thickness(0, 2, 6, 2) };
        button.Classes.Add("compact");
        var menu = new ContextMenu();
        foreach (var (text, invoke) in choices)
        {
            var item = new MenuItem { Header = text };
            item.Click += (_, _) => invoke();
            menu.Items.Add(item);
        }
        button.ContextMenu = menu;
        button.Click += (_, _) => menu.Open(button);
        return button;
    }

    private void BuildInputs(SequencerViewModel model)
    {
        for (var i = 1; i <= model.Capabilities.InputCount; i++)
        {
            var input = i;
            Inputs.Children.Add(Check($"{Get("Input")} {i}", model.Inputs[i - 1], state => model.SetInput(input, state)));
        }
    }

    private void ReflectInput(int input, bool state)
    {
        if (input <= Inputs.Children.Count && Inputs.Children[input - 1] is CheckBox check) check.IsChecked = state;
    }

    private void RefreshPlayback()
    {
        if (_model is not { } model || _addTrack is null) return;
        UpdateLiveSlots(model);
        var slots = TrackSlots(model);
        if (slots.Length != _rows.Count || slots.Any(slot => !_rows.ContainsKey(slot)) ||
            (_liveSlots.Count == 0 && !slots.SequenceEqual(_rows.Keys)) ||
            _rows.Any(pair => pair.Value.Collapsed != IsCollapsed(model, pair.Key)))
            BuildTimeline(model);
        SessionStatus.Text = model.ConnectionStatus;
        ModuleStatus.IsVisible = !model.Activated && (!model.IsConnected || model.IsSupported);
        DraftStatus.IsVisible = model.IsDirty;
        DraftStatus.Text = model.IsConnected && model.IsDirty && model.HasRcStartTracks ? Get("DraftSafety") : Get("Draft");
        SaveUnavailable.Text = model.ApplyBlockedReason;
        SaveUnavailable.IsVisible = model.IsConnected && model.IsDirty && !model.CanApply;
        PlaybackReadout.Text = _lane < 0 ? "" : model.PlaybackReadout(_lane);
        PlaybackReadout.IsVisible = !string.IsNullOrWhiteSpace(PlaybackReadout.Text);
        SessionMessage.Text = model.Message;
        SessionMessage.IsVisible = !string.IsNullOrWhiteSpace(model.Message);
        FirmwareDiagnostic.Text = model.FirmwareDiagnostic;
        FirmwareDiagnostic.IsVisible = !string.IsNullOrWhiteSpace(model.FirmwareDiagnostic);
        _reflectingControls = true;
        try
        {
            if (_activation != null) _activation.IsChecked = model.Activated;
            if (_power != null) _power.IsChecked = model.Powered;
        }
        finally { _reflectingControls = false; }
        if (_activation != null) _activation.IsEnabled = !model.IsConnected || model.IsSupported && !model.IsBusy && model.MayWrite?.Invoke() == true;
        if (_power != null) _power.IsEnabled = model.CanControl;
        if (_readDevice != null) _readDevice.IsEnabled = model.IsSupported && !model.IsBusy;
        if (_applyDevice != null)
        {
            _applyDevice.IsEnabled = model.CanApply;
            ToolTip.SetTip(_applyDevice, model.CanApply ? Get(model.HasRcStartTracks ? "SaveSafety" : "SaveBootSafety") : model.ApplyBlockedReason);
        }
        if (_requestStatus != null) _requestStatus.IsEnabled = model.IsSupported;
        if (_startShared != null) _startShared.IsEnabled = !model.IsConnected && !model.AnyRunning && Enumerable.Range(0, model.Capabilities.LaneCount).Any(model.CanRun);
        if (_stopAll != null) _stopAll.IsEnabled = !model.IsConnected && model.AnyRunning;
        var freeTrack = UnusedSlot(model) >= 0;
        _addTrack.IsEnabled = !model.IsBusy && (freeTrack || model.CanExposeTrack);
        ToolTip.SetTip(_addTrack, freeTrack ? Get("AddTrack") : model.CanExposeTrack ? Get("ExpandTrackDraft") : Get("CapacityFull"));
        EmptyTimelineHelp.Text = freeTrack ? Get("NoTracksHelp") : Get("CapacityFull");
        if (_setupAddTrack != null)
        {
            _setupAddTrack.IsEnabled = _addTrack.IsEnabled;
            ToolTip.SetTip(_setupAddTrack, freeTrack ? Get("AddTrack") : model.CanExposeTrack ? Get("ExpandTrackDraft") : Get("CapacityFull"));
        }
        RefreshCapacityControls(model);
        EmptyTimelineHelp.IsVisible = true;
        if (_profile != null) _profile.IsEnabled = true;
        SharedTriggerTools.IsEnabled = SetupTools.IsEnabled = LaneEditor.IsEnabled = BlockEditor.IsEnabled = true;
        foreach (var (slot, row) in _rows)
        {
            var (header, _, _, track, playhead, label, curve, add, collapsed, play, stop) = row;
            var running = model.IsRunning(slot);
            if (play is not null)
                play.IsEnabled = model.CanControl && model.CanRun(slot) && !running;
            if (stop is not null)
                stop.IsEnabled = model.CanControl && running;
            if (add is not null) add.IsEnabled = model.CanAdd(slot);
            var time = model.Elapsed(slot);
            playhead.IsVisible = time.HasValue;
            if (time is { } elapsed) Canvas.SetLeft(playhead, TimelineInset + elapsed * _scale);
            if (curve is not null)
            {
                curve.Elapsed = time;
                curve.Output = model.Output(slot);
                curve.InvalidateVisual();
            }
            var lane = model.Document.Lanes[slot];
            var clock = Get(lane.Independent ? "IndependentShort" : "SharedShort");
            var output = !model.HasOutput(slot) ? "—" : lane.Output == SequenceOutputKind.Servo ? $"{model.Output(slot)} µs" : Get(model.Output(slot) == 0 ? "Off" : "On");
            var state = model.IsConnected && model.TelemetryStale && _liveSlots.Contains(slot) ? Get("Stale") :
                !lane.Enabled && !_liveSlots.Contains(slot) ? Get("Disabled") : Get(model.Status(slot).ToString());
            label.Text = collapsed ? state : $"{clock} · {state} · {output}";
            ToolTip.SetTip(header, $"{TrackName(model, slot)}\n{label.Text}{model.DeviceDetails(slot)}");
            var actualBlock = model.ActualBlock(slot);
            foreach (var tile in track.Children.OfType<Border>().Where(b => b.Tag is int))
                tile.Classes.Set("seq-playing", (int)tile.Tag! + 1 == actualBlock);
        }
    }


    private void RefreshCapacityControls(SequencerViewModel model)
    {
        if (_resizeCapacity == null || _capacityTracks == null || _capacitySlots == null || _resizeUnavailable == null) return;
        var tracks = ReadEnteredNumber(_capacityTracks, model.Capabilities.LaneCount);
        var slots = ReadEnteredNumber(_capacitySlots, model.Capabilities.TotalBlocks);
        var valid = ValidNumberText(_capacityTracks) && ValidNumberText(_capacitySlots);
        var reason = valid ? model.CapacityChangeBlockedReason(tracks, slots) : Get("CapacityInputError");
        _resizeCapacity.IsEnabled = reason.Length == 0 && (tracks != model.Capabilities.LaneCount || slots != model.Capabilities.TotalBlocks);
        _resizeUnavailable.Text = reason;
        _resizeUnavailable.IsVisible = reason.Length != 0;
    }

    private static Func<int> OutputEditor(Panel panel, string label, SequenceOutputKind kind, int value)
    {
        if (kind == SequenceOutputKind.Binary)
        {
            var picker = Picker(panel, label, [Get("Off"), Get("On")], value, null);
            return () => Math.Max(0, picker.SelectedIndex);
        }
        var field = Number(panel, $"{label} (µs)", value, 1000, 2000, 10);
        return () => ReadNumber(field, value);
    }

    private static NumericUpDown Number(Panel panel, string label, int value, int min, int max, int step)
    {
        var number = new NumericUpDown
        {
            Minimum = min, Maximum = max, Increment = step, Value = value,
            FormatString = "0", Width = 108, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 6, 2)
        };
        Field(panel, label, number);
        return number;
    }

    private static void InlineTextField(Panel panel, string label, Func<string> current, Func<string, bool> valid,
        string message, Func<bool> canCommit, Action<string> save)
    {
        var field = new TextBox { Text = current() };
        var group = Field(panel, label, field);
        var error = HelperText(message);
        error.Classes.Add("warning");
        error.IsVisible = false;
        group.Children.Add(error);
        field.TextChanged += (_, _) =>
        {
            if (error.IsVisible && valid(field.Text?.Trim() ?? "")) error.IsVisible = false;
        };
        field.LostFocus += (_, _) => Commit();
        field.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                Commit();
            }
            else if (e.Key == Key.Escape && field.Text != current())
            {
                e.Handled = true;
                field.Text = current();
                error.IsVisible = false;
            }
        };

        void Commit()
        {
            if (!canCommit()) return;
            var value = field.Text?.Trim() ?? "";
            error.IsVisible = !valid(value);
            if (error.IsVisible) return;
            if (value != current()) save(value);
            field.Text = current();
        }
    }

    private static StackPanel AddSection(Panel host, string title)
    {
        var section = new StackPanel { Spacing = 4 };
        section.Children.Add(SectionTitle(title));
        host.Children.Add(section);
        return section;
    }

    private static TextBlock SectionTitle(string title) => new() { Text = title, Classes = { "section-title" } };

    private static TextBlock HelperText(string text) => new()
    {
        Text = text, FontSize = 11, TextWrapping = TextWrapping.Wrap, Classes = { "muted" }
    };

    private static StackPanel Field(Panel panel, string label, Control editor, bool inline = false)
    {
        var group = new StackPanel
        {
            Orientation = inline ? Orientation.Horizontal : Orientation.Vertical,
            Spacing = 3,
            Margin = inline ? new Thickness(0, 0, 6, 0) : new Thickness(0, 3, 6, 5),
            VerticalAlignment = VerticalAlignment.Center
        };
        var caption = Label(label); caption.Classes.Add("muted"); caption.FontSize = 11;
        group.Children.Add(caption);
        group.Children.Add(editor);
        panel.Children.Add(group);
        Avalonia.Automation.AutomationProperties.SetName(editor, label);
        return group;
    }

    private static bool ValidNumberText(NumericUpDown number)
    {
        // Text is null until the template initializes the editor. Empty or
        // malformed user input must still prevent applying a capacity change.
        var value = number.Text is null ? number.Value :
            decimal.TryParse(number.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out var typed) ? typed : (decimal?)null;
        return value is { } entered && entered >= number.Minimum && entered <= number.Maximum;
    }

    private static int ReadEnteredNumber(NumericUpDown number, int fallback)
    {
        // NumericUpDown commits Text to Value on focus/Enter. A button can still
        // be disabled while the user is typing, so read valid text directly.
        var value = decimal.TryParse(number.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out var typed)
            ? typed : number.Value ?? fallback;
        return (int)Math.Clamp(value, number.Minimum, number.Maximum);
    }

    private static int ReadNumber(NumericUpDown number, int fallback) =>
        (int)Math.Clamp(number.Value ?? fallback, number.Minimum, number.Maximum);

    private static TextBlock Label(string text) => new()
    {
        Text = text, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0),
        TextTrimming = TextTrimming.CharacterEllipsis
    };

    private static Button ActionButton(Panel panel, string label, Action action)
    {
        var button = new Button { Content = label, Margin = new Thickness(0, 2, 6, 2), VerticalAlignment = VerticalAlignment.Center };
        button.Classes.Add("compact");
        button.Click += (_, _) => action();
        panel.Children.Add(button);
        return button;
    }

    private static PathIcon ToolbarIcon(string icon, double size = 15) => new()
    {
        Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center,
        Data = StreamGeometry.Parse(icon switch
        {
            "play" => "M3,1 L14,8 L3,15 Z",
            "stop" => "M2,2 H14 V14 H2 Z",
            "plus" => "M7,1 H9 V7 H15 V9 H9 V15 H7 V9 H1 V7 H7 Z",
            "minus" => "M1,7 H15 V9 H1 Z",
            "tracks" => "M1,2 H15 V4 H1 Z M1,7 H11 V9 H1 Z M1,12 H15 V14 H1 Z",
            "fit" => "M1,1 H6 V3 H3 V6 H1 Z M10,1 H15 V6 H13 V3 H10 Z M1,10 H3 V13 H6 V15 H1 Z M13,10 H15 V15 H10 V13 H13 Z",
            "save" => "M1,1 H12 L15,4 V15 H1 Z M4,3 V7 H11 V3 Z M4,10 V13 H12 V10 Z",
            "refresh" => "M13,3 V0 L16,5 L11,8 V5 A5,5 0 1 0 13,11 L15,12 A7,7 0 1 1 13,3 Z",
            _ => throw new ArgumentOutOfRangeException(nameof(icon))
        })
    };

    private static void StyleToolbarButton(Button button, string icon, string label, bool showLabel = false)
    {
        button.Classes.Remove("compact");
        button.Classes.Add("seq-toolbar");
        button.Classes.Set("seq-icon", !showLabel);
        button.Margin = new Thickness(0);
        button.VerticalAlignment = VerticalAlignment.Center;
        if (showLabel)
        {
            var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
            content.Children.Add(ToolbarIcon(icon));
            content.Children.Add(new TextBlock { Text = label.TrimStart('+', ' '), VerticalAlignment = VerticalAlignment.Center });
            button.Content = content;
        }
        else button.Content = ToolbarIcon(icon);
        ToolTip.SetTip(button, label);
        Avalonia.Automation.AutomationProperties.SetName(button, label);
    }

    private static Button ToolbarButton(Panel panel, string icon, string label, Action action, bool showLabel = false)
    {
        var button = ActionButton(panel, label, action);
        StyleToolbarButton(button, icon, label, showLabel);
        return button;
    }

    private static Button LaneCommand(Panel panel, string icon, string label, Action action)
    {
        var button = ActionButton(panel, label, action);
        button.Classes.Remove("compact");
        button.Classes.Add("seq-mini");
        button.Content = ToolbarIcon(icon, 11);
        button.Margin = new Thickness(0);
        ToolTip.SetTip(button, label);
        Avalonia.Automation.AutomationProperties.SetName(button, label);
        return button;
    }

    private static CheckBox Check(string label, bool value, Action<bool> changed)
    {
        var check = new CheckBox
        {
            Content = label, IsChecked = value, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0)
        };
        check.IsCheckedChanged += (_, _) => changed(check.IsChecked == true);
        return check;
    }

    private static ComboBox Picker(Panel panel, string label, string[] options, int index, Action<int>? changed, bool inline = false)
    {
        var box = new ComboBox { ItemsSource = options, SelectedIndex = index, Margin = new Thickness(0, 2, 8, 2) };
        if (changed is not null) box.SelectionChanged += (_, _) =>
        {
            if (box.SelectedIndex >= 0) changed(box.SelectedIndex);
        };
        Field(panel, label, box, inline);
        return box;
    }

    private IBrush Brush(string name, IBrush fallback) =>
        this.TryFindResource(name, ActualThemeVariant, out var value) && value is IBrush brush ? brush : fallback;

    private static void Place(Canvas canvas, Control control, double left, double top)
    {
        Canvas.SetLeft(control, left);
        Canvas.SetTop(control, top);
        canvas.Children.Add(control);
    }

    private sealed class TrackGrid : Control
    {
        public double GridSpacing { get; init; }
        public int MajorGridInterval { get; init; }
        public double GridLineHeight { get; init; }
        public IBrush LineBrush { get; init; } = Brushes.Gray;

        public override void Render(DrawingContext context)
        {
            base.Render(context);
            var pen = new Pen(LineBrush);
            context.DrawLine(pen, new Point(0, Bounds.Height - 0.5), new Point(Bounds.Width, Bounds.Height - 0.5));
            for (var line = 0; TimelineInset + line * GridSpacing < Bounds.Width; line++)
            {
                var x = TimelineInset + line * GridSpacing;
                using (context.PushOpacity(line % MajorGridInterval == 0 ? 0.55 : 0.19))
                    context.DrawLine(pen, new Point(x, 0), new Point(x, GridLineHeight));
            }
        }
    }
}
