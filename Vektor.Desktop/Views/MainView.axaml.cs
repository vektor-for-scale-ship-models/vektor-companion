using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Threading;
using Vektor.Desktop.Services;
using Vektor.Desktop.Localization;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Views;

public sealed partial class MainView : UserControl
{
    private readonly ApplicationSettingsStore _settingsStore = new();
    private readonly TabItem _propulsionTab;
    private readonly TabControl _propulsionSections;
    private readonly TabItem _mainDrivesSection;
    private readonly TabItem _tunnelThrustersSection;
    private Action<DpView>? _pendingDpAction;
    private FunctionsViewModel? _boundFunctions;
    private SettingsViewModel? _boundSettings;
    private AndroidVirtualRcOverlay? _androidRcOverlay;
    private IntroTour? _introTour;
    private readonly CancellationTokenSource _releaseCheckCancellation = new();

    internal async Task ReviewShipPresetAsync(string presetId)
    {
        // This view loads XAML manually, so resolve the child from the namescope
        // rather than using the uninitialized generated ParametersPage field.
        var parametersPage = this.FindControl<ParametersView>("ParametersPage");
        if (parametersPage is null) return;
        if (parametersPage.DataContext is not ParametersViewModel) return;
        var host = this.FindControl<Grid>("ShipPresetOverlayHost")!;
        if (host.IsVisible) return;
        host.IsVisible = true;
        bool applied;
        try { applied = await parametersPage.ReviewShipPresetAsync(presetId, host); }
        finally { host.IsVisible = false; }
        if (applied && DataContext is MainWindowViewModel)
        {
            Tabs.SelectedItem = this.FindControl<TabItem>("StartTab");
            this.FindControl<StartView>("StartPage")!.ContinueCommissioning();
        }
    }

    public MainView()
    {
        InitializeComponent();
        // Hidden TabItem content does not inherit DataContext until realized.
        // Preset review must also work before Parameters has ever been opened.
        this.FindControl<ParametersView>("ParametersPage")!.Bind(DataContextProperty,
            new Binding("DataContext.Parameters") { Source = this });
        _propulsionTab = this.FindControl<TabItem>("PropulsionTab")!;
        _propulsionSections = this.FindControl<TabControl>("PropulsionSections")!;
        _mainDrivesSection = this.FindControl<TabItem>("MainDrivesSection")!;
        _tunnelThrustersSection = this.FindControl<TabItem>("TunnelThrustersSection")!;
        var azipods = this.FindControl<AzipodView>("AzipodPage")!;
        MainWindowViewModel? azipodOwner = null;
        azipods.PodChanged += RefreshAzipodSelection;
        _propulsionSections.SelectionChanged += (_, e) =>
        {
            if (e.Source == _propulsionSections) RefreshAzipodSelection();
        };
        Tabs.SelectionChanged += (_, e) =>
        {
            if (e.Source == Tabs) RefreshAzipodSelection();
        };
        DataContextChanged += (_, _) => RefreshAzipodSelection();
        AttachedToVisualTree += (_, _) => RefreshAzipodSelection();
        DetachedFromVisualTree += (_, _) => azipodOwner?.SelectAzipodTest(0);

        void RefreshAzipodSelection()
        {
            var model = DataContext as MainWindowViewModel;
            if (azipodOwner != model) azipodOwner?.SelectAzipodTest(0);
            azipodOwner = model;
            model?.SelectAzipodTest(Tabs.SelectedItem == _propulsionTab &&
                _propulsionSections.SelectedItem == _mainDrivesSection ? azipods.SelectedPod : 0);
        }

        var sequencerPage = this.FindControl<SequencerView>("SequencerPage")!;
        sequencerPage.RouterRequested += OpenSequencerRouter;
        sequencerPage.FunctionRequested += type =>
        {
            if (DataContext is not MainWindowViewModel model) return;
            var tab = this.FindControl<TabItem>("FunctionsTab")!;
            tab.IsVisible = true;
            Tabs.SelectedItem = tab;
            var slot = model.Functions.Slots.FirstOrDefault(f => f.Configuration.Type == type) ??
                model.Functions.Slots.FirstOrDefault(f => f.Configuration.Type == 0 && !f.Enabled && !f.HasPendingWrite && string.IsNullOrEmpty(f.Source));
            // Select a free slot, but do not write to the vehicle just by navigating.
            if (slot != null) model.Functions.Selected = slot;
            model.Functions.SuggestSequence(type);
        };
        this.FindControl<FunctionsView>("FunctionsPage")!.SequenceRequested += type =>
        {
            var tab = this.FindControl<TabItem>("SequencerTab")!;
            tab.IsVisible = true;
            Tabs.SelectedItem = tab;
            if (type is >= 10 and <= 25) sequencerPage.SelectLane(type - 10);
            else if (type == 8) sequencerPage.OpenTimedAction();
        };
        this.FindControl<RoutingView>("RoutingPage")!.SequencerLaneRequested += lane =>
        {
            Tabs.SelectedItem = this.FindControl<TabItem>("SequencerTab");
            sequencerPage.SelectLane(lane);
        };
        if (UiPlatform.IsAndroid)
        {
            AttachedToVisualTree += (_, _) => AndroidRcLifecycle.Paused += CloseAzipodTestOnPause;
            DetachedFromVisualTree += (_, _) => AndroidRcLifecycle.Paused -= CloseAzipodTestOnPause;
            _androidRcOverlay = new AndroidVirtualRcOverlay { ZIndex = 90 };
            Grid.SetRowSpan(_androidRcOverlay, 4);
            this.FindControl<Grid>("Shell")!.Children.Add(_androidRcOverlay);
            var hardware = this.FindControl<HardwareView>("HardwarePage")!;
            hardware.SetAndroidVirtualRcActive(false);
            hardware.AndroidVirtualRcOpenRequested += _androidRcOverlay.Activate;
            hardware.AndroidVirtualRcCloseRequested += _androidRcOverlay.Close;
            _androidRcOverlay.ActiveChanged += hardware.SetAndroidVirtualRcActive;
        }

        void CloseAzipodTestOnPause()
        {
            if (DataContext is MainWindowViewModel model) _ = model.CloseAzipodTestsAsync();
        }

        Classes.Set("touch-ui", UiPlatform.IsTouchFirst);
        UiLanguage.Changed += OnLanguageChanged;
        ApplyMainNavigationOrder();
        
        var resetPending = _settingsStore.IsLayoutResetPending();
        var startupPage = _settingsStore.LoadStartupPage();
        var savedTab = resetPending ? "StartTab" : startupPage == "LastUsed" ? _settingsStore.LoadMainTabKey() : startupPage;
        if (savedTab is "VspTab" or "ThrustersTab" or "PropulsionTab")
            OpenPropulsion(savedTab == "ThrustersTab" ||
                (savedTab == "PropulsionTab" && _settingsStore.LoadTunnelThrustersSection()));
        else
            Tabs.SelectedItem = this.FindControl<TabItem>(savedTab) ?? this.FindControl<TabItem>("StartTab");
        _propulsionSections.SelectionChanged += (_, e) =>
        {
            if (e.Source != _propulsionSections || _propulsionSections.SelectedItem is not TabItem section) return;
            try { _settingsStore.SaveTunnelThrustersSection(section == _tunnelThrustersSection); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        };
        if (resetPending) _settingsStore.ConsumeLayoutResetPending();
        Tabs.SelectionChanged += (_, e) =>
        {
            if (e.Source != Tabs || DataContext is not MainWindowViewModel model) return;
            if (Tabs.SelectedItem is not TabItem { Name: "SettingsTab" })
                model.Settings.CancelDashboardLayoutEdit();
            model.SetActivePresentationPage((Tabs.SelectedItem as TabItem)?.Name);
            try { if (Tabs.SelectedItem is TabItem { Name: { } key }) _settingsStore.SaveMainTabKey(key); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
            model.SetFunctionsSectionActive(Tabs.SelectedItem is TabItem { Name: "FunctionsTab" });
            model.SetCanExplorerPageActive(Tabs.SelectedItem is TabItem { Name: "HardwareTab" });
            if (Tabs.SelectedItem is TabItem { Name: "ParametersTab" })
            {
                // Settings can change the Parameter grid while this tab is not realized.
                // Re-apply the persisted visibility/order after the tab becomes active so
                // hidden columns cannot reappear during Avalonia's hidden-tab layout pass.
                ParametersPage?.ApplyStoredColumnLayout();
            }
            if (Tabs.SelectedItem is TabItem { Name: "SettingsTab" })
            {
                ParametersPage?.SaveUiLayout();
                model.Settings.ReloadParameterColumnSettings();
            }
        };
        DataContextChanged += (_, _) =>
        {
            var sequencer = (DataContext as MainWindowViewModel)?.Sequencer;
            sequencerPage.BindSession(sequencer);

            _androidRcOverlay?.BindVehicle(DataContext as MainWindowViewModel);
            if (_boundFunctions is not null)
                _boundFunctions.AssignInputRequested -= OpenFunctionInputAssignment;
            if (_boundSettings is not null)
            {
                _boundSettings.ParameterTableLayoutChanged -= SettingsOnParameterTableLayoutChanged;
                _boundSettings.UiLayoutReset -= SettingsOnUiLayoutReset;
                _boundSettings.MainNavigationOrderChanged -= SettingsOnMainNavigationOrderChanged;
            }
            _boundFunctions = null;
            _boundSettings = null;
            if (DataContext is MainWindowViewModel model)
            {
                model.SetActivePresentationPage((Tabs.SelectedItem as TabItem)?.Name);
                _boundFunctions = model.Functions;
                _boundFunctions.AssignInputRequested += OpenFunctionInputAssignment;
                _boundSettings = model.Settings;
                _boundSettings.ParameterTableLayoutChanged += SettingsOnParameterTableLayoutChanged;
                _boundSettings.UiLayoutReset += SettingsOnUiLayoutReset;
                _boundSettings.MainNavigationOrderChanged += SettingsOnMainNavigationOrderChanged;
                model.SetFunctionsSectionActive(Tabs.SelectedItem is TabItem { Name: "FunctionsTab" });
                model.SetCanExplorerPageActive(Tabs.SelectedItem is TabItem { Name: "HardwareTab" });
                model.Settings.PropertyChanged += (_, args) =>
                {
                    if (args.PropertyName is nameof(SettingsViewModel.ThemeMode) or
                        nameof(SettingsViewModel.ShowDpPage) or
                        nameof(SettingsViewModel.ConnectionBarPosition) or
                        nameof(SettingsViewModel.TabBarPosition) or
                        nameof(SettingsViewModel.DetailedStatusBar) or
                        nameof(SettingsViewModel.StatusShowConnection) or
                        nameof(SettingsViewModel.StatusShowPacketRate) or
                        nameof(SettingsViewModel.StatusShowHeartbeat) or
                        nameof(SettingsViewModel.StatusShowProtocol) or
                        nameof(SettingsViewModel.StatusShowSystem) or
                        nameof(SettingsViewModel.StatusShowParameters) or
                        nameof(SettingsViewModel.StatusShowShortcuts) or
                        nameof(SettingsViewModel.ShowConfigurationLock) or
                        nameof(SettingsViewModel.NotificationPosition) or
                        nameof(SettingsViewModel.MfdFilledNavigation) or
                        nameof(SettingsViewModel.ShowMfdDividers) or
                        nameof(SettingsViewModel.MfdDividersThick) or
                        nameof(SettingsViewModel.MfdDividersUseAccent) or
                        nameof(SettingsViewModel.MfdSidebarWidth) or
                        nameof(SettingsViewModel.MfdSidebarItemHeight) or
                        nameof(SettingsViewModel.MfdSidebarFontSize) or
                        nameof(SettingsViewModel.MfdSidebarFontWeight) or
                        nameof(SettingsViewModel.StandardSidebarSize) or
                        nameof(SettingsViewModel.UiTextScalePercent) or
                        nameof(SettingsViewModel.DashboardEnabled) or
                        nameof(SettingsViewModel.ShowCommissioningTool) or
                        nameof(SettingsViewModel.ShowRoutingPage) or
                        nameof(SettingsViewModel.ShowFunctionsPage) or
                        nameof(SettingsViewModel.ShowVspPage) or
                        nameof(SettingsViewModel.ShowAziPage) or
                        nameof(SettingsViewModel.ShowThrustersPage) or
                        nameof(SettingsViewModel.ShowParametersPage) or
                        nameof(SettingsViewModel.ShowHardwarePage)) UpdateMfdShell();
                };
                model.PropertyChanged += (_, args) =>
                {
                    if (args.PropertyName == nameof(MainWindowViewModel.IsSerialConnection)) UpdateMfdShell();
                    if (args.PropertyName == nameof(MainWindowViewModel.PropulsionWorkspaceFamily))
                    {
                        UpdatePropulsionNavigation(model.Settings);
                        EnsureSelectedMainTabVisible();
                    }
                };
                UpdateMfdShell();
            }
        };
        SizeChanged += (_, _) => UpdateMfdShell();
        Tabs.SizeChanged += (_, _) => UpdateNavigationSizing();
        Loaded += ShowFirstRunIntroTour;
        Loaded += CheckCompanionRelease;
    }

    private async void CheckCompanionRelease(object? sender, RoutedEventArgs e)
    {
        Loaded -= CheckCompanionRelease;
        if (Design.IsDesignMode) return;
        using var client = new System.Net.Http.HttpClient();
        var release = await CompanionReleaseChecker.CheckAsync(client, AppInfo.Version, _releaseCheckCancellation.Token);
        if (_releaseCheckCancellation.IsCancellationRequested || release is null || DataContext is not MainWindowViewModel model) return;
        model.Notifications.Publish(string.Format(UiLanguage.ResourceText("CompanionUpdateAvailable"), release.Version),
            persistent: true, important: true, releaseUri: release.Url);
    }

    private async void ViewRelease_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { DataContext: AppNotificationViewModel { ReleaseUri: { } uri } } ||
            TopLevel.GetTopLevel(this) is not { } topLevel) return;
        try
        {
            if (await topLevel.Launcher.LaunchUriAsync(uri)) return;
        }
        catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException) { }
        if (DataContext is MainWindowViewModel model)
            model.Notifications.Publish(string.Format(UiLanguage.ResourceText("CompanionReleaseOpenFailed"), uri));
    }

    private void ShowFirstRunIntroTour(object? sender, RoutedEventArgs e)
    {
        Loaded -= ShowFirstRunIntroTour;
        if (!_settingsStore.LoadIntroTourDismissed()) ShowIntroTour();
    }

    internal void ShowIntroTour()
    {
        if (_introTour is not null) return;

        var shell = this.FindControl<Grid>("Shell")!;
        var tour = _introTour = new IntroTour([
            (this.FindControl<ComboBox>("PortSelector")!, "IntroSource"),
            (this.FindControl<Button>("ConnectionToggle")!, "IntroConnect"),
            (this.FindControl<TabItem>("ParametersTab")!, "IntroParameters"),
            (this.FindControl<TabItem>("SettingsTab")!, "IntroSettings")
        ]);
        var previousFocus = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
        tour.Dismissed += () =>
        {
            shell.Children.Remove(tour);
            _introTour = null;
            previousFocus?.Focus();
            _settingsStore.SaveIntroTourDismissed();
        };
        Grid.SetRowSpan(tour, 4);
        shell.Children.Add(tour);
    }

    private void SettingsOnMainNavigationOrderChanged(object? sender, EventArgs e)
    {
        ApplyMainNavigationOrder();
        UpdateMfdShell();
    }

    private void ApplyMainNavigationOrder()
    {
        var selected = Tabs.SelectedItem;
        var tabsByName = Tabs.Items.OfType<TabItem>()
            .Where(tab => !string.IsNullOrWhiteSpace(tab.Name))
            .ToDictionary(tab => tab.Name!, StringComparer.Ordinal);
        var targetIndex = 0;
        foreach (var key in _settingsStore.LoadMainNavigationOrder())
        {
            if (!tabsByName.TryGetValue(key, out var tab)) continue;
            var current = Tabs.Items.IndexOf(tab);
            if (current < 0) continue;
            if (current != targetIndex)
            {
                Tabs.Items.RemoveAt(current);
                Tabs.Items.Insert(targetIndex, tab);
            }
            targetIndex++;
        }
        if (selected is not null && Tabs.Items.Contains(selected)) Tabs.SelectedItem = selected;
    }

    private void OpenFunctionInputAssignment(int number)
    {
        if (DataContext is not MainWindowViewModel model) return;
        Tabs.SelectedItem = this.FindControl<TabItem>("RoutingTab");
        this.FindControl<RoutingView>("RoutingPage")?.OpenFunctionDraft(number);
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    private TabControl Tabs => this.FindControl<TabControl>("MainTabs")!;

    private void OpenSequencerRouter()
    {
        var tab = this.FindControl<TabItem>("RoutingTab")!;
        tab.IsVisible = true;
        Tabs.SelectedItem = tab;
    }

    private void OnLanguageChanged(object? sender, EventArgs e) => UpdateMfdShell();

    private void UpdateMfdShell()
    {
        var mfd = (DataContext as MainWindowViewModel)?.Settings.IsMfd == true;
        var touch = UiPlatform.IsTouchFirst;
        var touchNarrow = UiPlatform.IsNarrowTouch(Bounds.Width);
        
        
        Classes.Set("mfd", mfd);
        Classes.Set("touch-ui", touch);
        var narrow = (mfd && MfdWorkspaceLayout.Resolve(Bounds.Width, Bounds.Height) == MfdWorkspaceSize.Narrow) || touchNarrow;
        var settings = (DataContext as MainWindowViewModel)?.Settings;
        if (touchNarrow)
        {
            Tabs.TabStripPlacement = Dock.Bottom;
        }
        else
        {
            Tabs.TabStripPlacement = settings?.TabBarPosition switch
            {
                "Left" => Dock.Left,
                "Right" => Dock.Right,
                "Bottom" => Dock.Bottom,
                _ => Dock.Top
            };
        }
        Tabs.Margin = mfd || touchNarrow ? new Avalonia.Thickness(2) : new Avalonia.Thickness(7, 6, 7, 5);
        var toolbar = this.FindControl<Border>("Toolbar")!;
        var connectionBarAtBottom = settings?.IsConnectionBarAtBottom == true;
        toolbar.IsVisible = settings?.IsConnectionBarInSettings != true;
        toolbar.Classes.Set("bottom", connectionBarAtBottom);
        Grid.SetRow(toolbar, connectionBarAtBottom ? 2 : 0);
        this.FindControl<Button>("MfdToggle")!.Content = mfd ? "STD" : "MFD";
        var dashboardTab = this.FindControl<TabItem>("DashboardTab")!;
        var routingTab = this.FindControl<TabItem>("RoutingTab")!;
        var functionsTab = this.FindControl<TabItem>("FunctionsTab")!;
        var dpTab = this.FindControl<TabItem>("DpTab")!;
        var parametersTab = this.FindControl<TabItem>("ParametersTab")!;
        var hardwareTab = this.FindControl<TabItem>("HardwareTab")!;

        dashboardTab.IsVisible = settings?.DashboardEnabled == true;
        routingTab.IsVisible = settings?.ShowRoutingPage != false;
        functionsTab.IsVisible = settings?.ShowFunctionsPage != false;
        UpdatePropulsionNavigation(settings);
        dpTab.IsVisible = settings?.ShowDpPage == true;
        parametersTab.IsVisible = settings?.ShowParametersPage != false;
        hardwareTab.IsVisible = settings?.ShowHardwarePage != false;
        EnsureSelectedMainTabVisible();
        var visibleTabCount = Tabs.Items.OfType<TabItem>().Count(tab => tab.IsVisible);
        var shortcutCount = Math.Min(9, visibleTabCount);
        this.FindControl<TextBlock>("ShortcutHint")!.Text = UiLanguage.Current == "de"
            ? $"Strg+1…{shortcutCount} Registerkarten"
            : $"Ctrl+1…{shortcutCount} tabs";
        ParametersPage?.UpdateMfdLayout(mfd);
        ParametersPage?.UpdateTouchLayout(touch);
        HardwarePage?.UpdateMfdLayout(mfd);
        HardwarePage?.UpdateTouchLayout(touch);
        this.FindControl<VspView>("VspPage")?.UpdateTouchLayout(touch);
        (_tunnelThrustersSection.Content as ThrustersView)?.UpdateTouchLayout(touch);
        RoutingPage?.UpdateMfdLayout(mfd);
        RoutingPage?.UpdateTouchLayout(touch);
        DpPage?.UpdateTouchLayout(touch);
        // Bind labels to stable tab identities, NOT an independent positional list.
        // Tab XAML order changed when Functions was inserted after Routing; the old
        // positional list labeled the Functions tab "VSP" and every following tab
        // with its neighbour's name, even though selection/navigation was correct.
        var navigation = new (string Tab, string Label, string MfdLabel)[]
        {
            ("StartTab", UiLanguage.ResourceText("PageVessel"), "VES"),
            ("DashboardTab", "Dashboard", "DASH"),
            ("RoutingTab", "Routing", "RTE"),
            ("FunctionsTab", UiLanguage.ResourceText("FunctionsTitle"), "FNC"),
            ("SequencerTab", UiLanguage.ResourceText("SeqTitle"), "SEQ"),
            ("PropulsionTab", UiLanguage.ResourceText("PagePropulsion"), "PROP"),
            ("DpTab", "DP", "DP"),
            ("ParametersTab", "Parameters", "PAR"),
            ("HardwareTab", "Hardware", "HW"),
            ("SettingsTab", "Settings", "SET")
        };
        foreach (var (tabName, label, mfdLabel) in navigation)
        {
            var tab = this.FindControl<TabItem>(tabName)!;
            tab.Header = mfd || touchNarrow ? mfdLabel :
                tabName is "StartTab" or "FunctionsTab" or "PropulsionTab" or "SequencerTab" ? label : UiLanguage.Text(label);
            tab.Classes.Set("mfd-nav-item", mfd);
            tab.Classes.Set("mfd-filled-nav", mfd && settings?.MfdFilledNavigation == true);
            tab.Classes.Set("touch-nav-item", touchNarrow);
        }
        ApplyTouchToolbarLayout(touchNarrow);
        ApplyStatusBarLayout(touch, touchNarrow, settings);
        UpdateNotificationLayout(touchNarrow, settings?.NotificationPosition ?? "TopRight");
        UpdateNavigationSizing();
        UpdateMfdDividers(settings);
    }

    private void UpdateMfdDividers(SettingsViewModel? settings)
    {
        var enabled = settings?.IsMfd == true && settings.ShowMfdDividers;
        var thickness = settings?.MfdDividersThick == true ? 3d : 1d;
        Resources["MfdNavigationDividerThickness"] = Tabs.TabStripPlacement switch
        {
            Dock.Left => new Avalonia.Thickness(thickness, 0, 0, 0),
            Dock.Right => new Avalonia.Thickness(0, 0, thickness, 0),
            Dock.Bottom => new Avalonia.Thickness(0, 0, 0, thickness),
            _ => new Avalonia.Thickness(0, thickness, 0, 0)
        };
        Resources["MfdHorizontalDividerThickness"] = new Avalonia.Thickness(0, thickness, 0, 0);
        Resources["MfdToolbarDividerThickness"] = new Avalonia.Thickness(0, 0, 0, thickness);
        Tabs.Classes.Set("mfd-dividers", enabled);
        Tabs.Classes.Set("accent-dividers", settings?.MfdDividersUseAccent == true);
        foreach (var name in new[] { "Toolbar", "StatusBar" })
        {
            var border = this.FindControl<Border>(name)!;
            border.Classes.Set("mfd-divider", enabled);
            border.Classes.Set("accent-dividers", settings?.MfdDividersUseAccent == true);
            border.Classes.Set("top-toolbar", name == "Toolbar" && settings?.IsConnectionBarAtBottom != true);
        }
    }

    private void EnsureSelectedMainTabVisible()
    {
        if (Tabs.SelectedItem is TabItem selected && selected.IsVisible) return;
        var tabs = Tabs.Items.OfType<TabItem>().ToArray();
        var selectedIndex = Tabs.SelectedItem is TabItem current ? Array.IndexOf(tabs, current) : -1;
        if (selectedIndex >= 0)
        {
            for (var distance = 1; distance < tabs.Length; distance++)
            {
                var previous = selectedIndex - distance;
                if (previous >= 0 && tabs[previous].IsVisible) { Tabs.SelectedItem = tabs[previous]; return; }
                var next = selectedIndex + distance;
                if (next < tabs.Length && tabs[next].IsVisible) { Tabs.SelectedItem = tabs[next]; return; }
            }
        }
        Tabs.SelectedItem = tabs.FirstOrDefault(tab => tab.IsVisible);
    }

    private void SettingsOnParameterTableLayoutChanged(object? sender, EventArgs e) =>
        ParametersPage?.ApplyStoredColumnLayout();

    private void SettingsOnUiLayoutReset(object? sender, EventArgs e)
    {
        ParametersPage?.ApplyStoredColumnLayout();
        (sender as SettingsViewModel)?.ReloadParameterColumnSettings();
    }

    /// <summary>
    /// Open the one shared vessel-layout editor over the currently visible page.
    /// Do not navigate through Settings: switching tabs can delay or hide the overlay.
    /// </summary>
    public void OpenVesselLayoutEditor(int? configuration = null)
    {
        if (OperatingSystem.IsBrowser() || DataContext is not MainWindowViewModel model)
            return;

        var editor = this.FindControl<VesselLayoutEditorView>("VesselLayoutOverlay");
        if (editor is null || editor.IsVisible)
            return;

        editor.Begin(model.Settings, model.Vsp1, model.Vsp2,
            configuration ?? model.VesselPreview.VesselConfiguration);
    }

    public void OpenParameterTableSettings()
    {
        if (DataContext is MainWindowViewModel model)
        {
            ParametersPage?.SaveUiLayout();
            model.Settings.ReloadParameterColumnSettings();
        }
        Tabs.SelectedItem = this.FindControl<TabItem>("SettingsTab");
        SettingsPage?.OpenParameterTableSettings();
    }

    public void OpenDashboardLayoutSettings()
    {
        Tabs.SelectedItem = this.FindControl<TabItem>("SettingsTab");
        SettingsPage?.OpenDashboardLayoutSettings();
    }

    private void ApplyTouchToolbarLayout(bool narrowTouch)
    {
        var portLabel = this.FindControl<TextBlock>("PortLabel")!;
        var port = this.FindControl<ComboBox>("PortSelector")!;
        var baudLabel = this.FindControl<TextBlock>("BaudLabel")!;
        var baud = this.FindControl<ComboBox>("BaudSelector")!;
        var actions = this.FindControl<StackPanel>("ConnectionActions")!;
        var status = this.FindControl<StackPanel>("ConnectionStatusPanel")!;
        var serial = (DataContext as MainWindowViewModel)?.IsSerialConnection != false;
        baudLabel.IsVisible = serial;
        baud.IsVisible = serial;
        var toolbarGrid = this.FindControl<Grid>("ToolbarGrid")!;
        toolbarGrid.ColumnDefinitions[3].Width = serial ? new GridLength(90) : new GridLength(0);

        if (narrowTouch)
        {
            Grid.SetRow(portLabel, 0); Grid.SetColumn(portLabel, 0);
            Grid.SetRow(port, 0); Grid.SetColumn(port, 1); Grid.SetColumnSpan(port, 6);
            Grid.SetRow(baudLabel, 1); Grid.SetColumn(baudLabel, 0);
            Grid.SetRow(baud, 1); Grid.SetColumn(baud, 1); Grid.SetColumnSpan(baud, 2);
            Grid.SetRow(actions, 1); Grid.SetColumn(actions, serial ? 3 : 0); Grid.SetColumnSpan(actions, serial ? 4 : 7);
            Grid.SetRow(status, 2); Grid.SetColumn(status, 0); Grid.SetColumnSpan(status, 7);
            actions.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right;
            status.Margin = new Avalonia.Thickness(0, 5, 0, 0);
        }
        else
        {
            Grid.SetRow(portLabel, 0); Grid.SetColumn(portLabel, 0);
            Grid.SetRow(port, 0); Grid.SetColumn(port, 1); Grid.SetColumnSpan(port, 1);
            Grid.SetRow(baudLabel, 0); Grid.SetColumn(baudLabel, 2);
            Grid.SetRow(baud, 0); Grid.SetColumn(baud, 3); Grid.SetColumnSpan(baud, 1);
            Grid.SetRow(actions, 0); Grid.SetColumn(actions, 4); Grid.SetColumnSpan(actions, 1);
            Grid.SetRow(status, 0); Grid.SetColumn(status, 6); Grid.SetColumnSpan(status, 1);
            actions.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
            status.Margin = new Avalonia.Thickness(0);
        }
    }

    private void ApplyStatusBarLayout(bool touch, bool narrowTouch, SettingsViewModel? settings)
    {
        this.FindControl<TextBlock>("ConnectionStatusText")!.IsVisible = !narrowTouch && settings?.StatusShowConnection != false;
        this.FindControl<TextBlock>("PacketRateText")!.IsVisible = !narrowTouch && settings?.StatusShowPacketRate != false;
        this.FindControl<TextBlock>("HeartbeatStatusText")!.IsVisible = !narrowTouch && settings?.StatusShowHeartbeat == true;
        this.FindControl<TextBlock>("ProtocolStatusText")!.IsVisible = !narrowTouch && settings?.StatusShowProtocol == true;
        this.FindControl<TextBlock>("SystemStatusText")!.IsVisible = !narrowTouch && settings?.StatusShowSystem == true;
        this.FindControl<TextBlock>("ParameterStatusText")!.IsVisible = !narrowTouch && settings?.StatusShowParameters == true;
        this.FindControl<TextBlock>("ShortcutHint")!.IsVisible = !touch && !narrowTouch && settings?.StatusShowShortcuts != false;
        this.FindControl<Button>("ConfigurationLockButton")!.IsVisible = settings?.ShowConfigurationLock == true;

        foreach (var name in new[] { "PendingChangesButton", "ConfigurationLockButton", "MfdToggle" })
        {
            var button = this.FindControl<Button>(name)!;
            if (touch)
            {
                button.MinHeight = 38;
                button.Height = 38;
                button.MaxHeight = 38;
                button.Padding = new Avalonia.Thickness(8, 0);
                button.FontSize = 11;
            }
            else
            {
                button.MinHeight = 18;
                button.Height = 18;
                button.MaxHeight = 18;
                button.Padding = new Avalonia.Thickness(6, 0);
                button.FontSize = 10;
            }
        }
    }

    private void UpdateNotificationLayout(bool narrowTouch, string position)
    {
        var notifications = this.FindControl<ItemsControl>("NotificationStack")!;
        if (narrowTouch)
        {
            Grid.SetRowSpan(notifications, 4);
            notifications.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch;
            notifications.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top;
            notifications.Margin = new Avalonia.Thickness(10, 10, 10, 0);
            notifications.MinWidth = 0;
            notifications.MaxWidth = double.PositiveInfinity;
            return;
        }

        var left = position is "TopLeft" or "BottomLeft";
        var bottom = position is "BottomLeft" or "BottomRight";
        Grid.SetRowSpan(notifications, bottom ? 3 : 4);
        notifications.HorizontalAlignment = left ? Avalonia.Layout.HorizontalAlignment.Left : Avalonia.Layout.HorizontalAlignment.Right;
        notifications.VerticalAlignment = bottom ? Avalonia.Layout.VerticalAlignment.Bottom : Avalonia.Layout.VerticalAlignment.Top;
        notifications.Margin = left
            ? bottom ? new Avalonia.Thickness(12, 0, 0, 12) : new Avalonia.Thickness(12, 12, 0, 0)
            : bottom ? new Avalonia.Thickness(0, 0, 12, 12) : new Avalonia.Thickness(0, 12, 12, 0);
        notifications.MinWidth = 280;
        notifications.MaxWidth = 380;
    }

    private void UpdateNavigationSizing()
    {
        var settings = (DataContext as MainWindowViewModel)?.Settings;
        var mfd = settings?.IsMfd == true;
        var touchNarrow = UiPlatform.IsNarrowTouch(Bounds.Width);
        var visibleCount = Tabs.Items.OfType<TabItem>().Count(tab => tab.IsVisible);
        var vertical = Tabs.TabStripPlacement is Dock.Left or Dock.Right;
        var standardSidebarWidth = settings?.StandardSidebarSize switch
        {
            "Compact" => 104d,
            "Wide" => 168d,
            _ => 132d
        };
        var width = vertical
            ? mfd ? settings?.MfdSidebarWidth ?? 64 : standardSidebarWidth
            : (mfd || touchNarrow) && Tabs.Bounds.Width > 0 && visibleCount > 0
                ? Math.Max(48, Math.Floor((Tabs.Bounds.Width - 16) / visibleCount)) : double.NaN;

        var mfdItemHeight = settings?.MfdSidebarItemHeight ?? 44;
        var mfdFontSize = settings?.MfdSidebarFontSize ?? 12;
        var mfdFontWeight = settings?.MfdSidebarFontWeight switch
        {
            "Normal" => FontWeight.Normal,
            "SemiBold" => FontWeight.SemiBold,
            _ => FontWeight.Bold
        };

        foreach (var item in Tabs.Items)
        {
            if (item is not TabItem tab) continue;
            tab.Width = width;
            if (mfd)
            {
                tab.MinHeight = mfdItemHeight;
                tab.Height = mfdItemHeight;
                tab.FontSize = mfdFontSize;
                tab.FontWeight = settings?.MfdFilledNavigation == true ? FontWeight.Bold : mfdFontWeight;
            }
            else
            {
                // Release MFD-local values so the standard theme styles control the tabs again.
                tab.ClearValue(MinHeightProperty);
                tab.ClearValue(HeightProperty);
                tab.ClearValue(FontSizeProperty);
                tab.ClearValue(FontWeightProperty);
            }
        }
    }

    internal void OpenOmniRouter() => Tabs.SelectedItem = this.FindControl<TabItem>("RoutingTab");

    internal void OpenPropulsion(bool tunnelThrusters = false)
    {
        Tabs.SelectedItem = _propulsionTab;
        var requested = tunnelThrusters ? _tunnelThrustersSection : _mainDrivesSection;
        if (requested.IsVisible) _propulsionSections.SelectedItem = requested;
    }

    private void UpdatePropulsionNavigation(SettingsViewModel? settings)
    {
        var model = DataContext as MainWindowViewModel;
        _mainDrivesSection.IsVisible = model switch
        {
            { IsOmniWorkspace: true } => true,
            { IsAziWorkspace: true } => settings?.ShowAziPage != false,
            { IsVspWorkspace: true } => settings?.ShowVspPage != false,
            null => true,
            _ => false
        };
        _tunnelThrustersSection.IsVisible = model?.IsOmniWorkspace != true && settings?.ShowThrustersPage != false;
        _propulsionTab.IsVisible = _mainDrivesSection.IsVisible || _tunnelThrustersSection.IsVisible;
        if (_propulsionSections.SelectedItem is not TabItem { IsVisible: true })
            _propulsionSections.SelectedItem = _mainDrivesSection.IsVisible ? _mainDrivesSection : _tunnelThrustersSection;
    }

    private void OpenPropulsionLayout_Click(object? sender, RoutedEventArgs e)
    {
        Tabs.SelectedItem = this.FindControl<TabItem>("StartTab");
        this.FindControl<StartView>("StartPage")?.OpenLayoutSelection();
    }

    public void OpenDashboardTile(string tileId)
    {
        if (DataContext is not MainWindowViewModel model) return;
        switch (tileId)
        {
            case "RcInput":
                Tabs.SelectedItem = this.FindControl<TabItem>("HardwareTab");
                model.Hardware.SelectedCategoryIndex = 5;
                break;
            case "PwmOutput":
                Tabs.SelectedItem = this.FindControl<TabItem>("HardwareTab");
                model.Hardware.SelectedCategoryIndex = 6;
                break;
            case "Vsp":
            case "Vessel":
                OpenPropulsion();
                break;
            case "Navigation":
                if (model.Settings.IsDpAvailable) Tabs.SelectedItem = this.FindControl<TabItem>("DpTab");
                else
                {
                    Tabs.SelectedItem = this.FindControl<TabItem>("HardwareTab");
                    model.Hardware.SelectedCategoryIndex = 7;
                }
                break;
            case "System":
                Tabs.SelectedItem = this.FindControl<TabItem>("HardwareTab");
                model.Hardware.SelectedCategoryIndex = 0;
                break;
        }
    }

    public void OpenDpCacheAreaFromSettings() => OpenDpAction(view => view.OpenCacheArea());
    public void OpenDpManageCacheFromSettings() => OpenDpAction(view => view.OpenManageCache());

    private void OpenDpAction(Action<DpView> action)
    {
        if (DataContext is MainWindowViewModel { Settings.IsDpAvailable: false }) return;
        _pendingDpAction = action;
        Tabs.LayoutUpdated -= RunPendingDpAction;
        Tabs.LayoutUpdated += RunPendingDpAction;
        Tabs.SelectedItem = this.FindControl<TabItem>("DpTab");
        Dispatcher.UIThread.Post(RunPendingDpAction, DispatcherPriority.Loaded);
    }

    private void RunPendingDpAction(object? sender, EventArgs e) => RunPendingDpAction();

    private void RunPendingDpAction()
    {
        if (_pendingDpAction is not { } action || DpPage is not { } page) return;
        _pendingDpAction = null;
        Tabs.LayoutUpdated -= RunPendingDpAction;
        action(page);
    }
    private void PendingChanges_Click(object? sender, RoutedEventArgs e)
    {
        OpenPendingChanges();
    }

    private void DismissNotification_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: AppNotificationViewModel notification } &&
            DataContext is MainWindowViewModel model)
            model.Notifications.Dismiss(notification);
    }

    private void ConfigurationLock_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel model) model.ToggleConfigurationLock();
    }

    private void MfdToggle_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel model) return;
        model.Settings.ThemeMode = model.Settings.IsMfd ? _settingsStore.LoadLastStandardThemeMode() : "MFD";
    }

    private void Ports_DropDownOpened(object? sender, EventArgs e) =>
        (DataContext as MainWindowViewModel)?.RefreshPorts();

    private async void ConnectionToggle_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel model) await model.ToggleConnectionAsync();
    }

    private async void RefreshParameters_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel model) await model.RefreshParametersAsync();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (this.FindControl<Grid>("OmniOverlayHost") is { IsVisible:true })
        {
            // Do not allow application shortcuts to navigate away from an active draft.
            if((e.KeyModifiers.HasFlag(KeyModifiers.Control) && (int)e.Key >= (int)Key.D1 && (int)e.Key <= (int)Key.D9) || e.Key==Key.F5) e.Handled=true;
            return;
        }
        if (this.FindControl<Border>("PendingChangesOverlay") is { IsVisible: true })
        {
            if (e.Key == Key.Escape)
            {
                ClosePendingChanges();
                e.Handled = true;
            }
            base.OnKeyDown(e);
            return;
        }
        if (_introTour is not null)
        {
            base.OnKeyDown(e);
            return;
        }

        var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);

        var keyValue = (int)e.Key;
        if (ctrl && !shift && keyValue >= (int)Key.D1 && keyValue <= (int)Key.D9)
        {
            var visibleTabs = Tabs.Items.OfType<TabItem>().Where(tab => tab.IsVisible).ToArray();
            var visibleIndex = keyValue - (int)Key.D1;
            if (visibleIndex < visibleTabs.Length) Tabs.SelectedItem = visibleTabs[visibleIndex];
            e.Handled = true;
            return;
        }

        if (e.Key == Key.F5 && DataContext is MainWindowViewModel refreshModel)
        {
            _ = refreshModel.RefreshParametersAsync();
            e.Handled = true;
            return;
        }

        if (ctrl && !shift && e.Key == Key.F)
        {
            Tabs.SelectedItem = this.FindControl<TabItem>("ParametersTab");
            Dispatcher.UIThread.Post(ParametersPage.FocusSearch);
            e.Handled = true;
            return;
        }

        if (ctrl && !shift && e.Key == Key.S && ReferenceEquals(Tabs.SelectedItem, this.FindControl<TabItem>("RoutingTab"))
            && DataContext is MainWindowViewModel saveModel && saveModel.Routing.CanApply)
        {
            _ = saveModel.Routing.ApplyChangesAsync();
            e.Handled = true;
            return;
        }

        if (ctrl && shift && e.Key == Key.C && DataContext is MainWindowViewModel connectModel)
        {
            _ = connectModel.ConnectAsync();
            e.Handled = true;
            return;
        }

        if (ctrl && shift && e.Key == Key.D && DataContext is MainWindowViewModel disconnectModel)
        {
            _ = disconnectModel.DisconnectAsync();
            e.Handled = true;
            return;
        }

        base.OnKeyDown(e);
    }

    protected override async void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        _releaseCheckCancellation.Cancel();
        _pendingReviewTimer?.Stop();
        UiLanguage.Changed -= OnLanguageChanged;
        try
        {
            if (!_settingsStore.IsLayoutResetPending())
            {
                if (Tabs.SelectedItem is TabItem { Name: { } key }) _settingsStore.SaveMainTabKey(key);
                RoutingPage?.SaveUiLayout();
                ParametersPage?.SaveUiLayout();
                HardwarePage?.SaveUiLayout();
                SettingsPage?.SaveUiLayout();
                DpPage?.SaveUiLayout();
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // UI persistence must never block application shutdown.
        }

        if (DataContext is MainWindowViewModel model) await model.DisposeAsync();
        base.OnDetachedFromVisualTree(e);
    }
}

