using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Styling;
using Avalonia.Media;
using Vektor.Desktop.Services;
using Vektor.Desktop.Localization;
using StoredDashboardLayout = Vektor.Desktop.Services.ApplicationSettingsStore.StoredDashboardLayout;

namespace Vektor.Desktop.ViewModels;

public sealed class SettingsViewModel : ViewModelBase
{
    public DpMapSettingsViewModel DpMap { get; }

    private bool _mcpEnabled;
    public bool IsMcpSupported
    {
        get
        {
#if VEKTOR_DESKTOP_HOST
            return true;
#else
            return false;
#endif
        }
    }

    // Keep MCP opt-in session-only so a settings backup cannot enable it.
    public bool McpEnabled
    {
        get => _mcpEnabled;
        set { if (IsMcpSupported) SetField(ref _mcpEnabled, value); }
    }

    public string McpClientConfiguration => System.Text.Json.JsonSerializer.Serialize(new
    {
        mcpServers = new { vektor = new { command = "dotnet", args = new[] { typeof(App).Assembly.Location, "--mcp-stdio" } } }
    }, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });

    public event EventHandler? MainNavigationOrderChanged;
    private readonly ApplicationSettingsStore _store;
    private int _forceScalePercent;
    private int _previewForceVectorLengthPercent;
    private int _previewForceVectorThicknessPercent;
    private bool _showResultantForce;
    private bool _showMappedThrust;
    private int _thrustReadoutColorIndex;
    private bool _aftBowThrusterInstalled;
    private bool _detailedStatusBar;
    private bool _statusShowConnection;
    private bool _statusShowPacketRate;
    private bool _statusShowHeartbeat;
    private bool _statusShowProtocol;
    private bool _statusShowSystem;
    private bool _statusShowParameters;
    private bool _statusShowShortcuts;
    private string _toastNotificationLevel;
    private bool _persistImportantNotifications;
    private int _notificationDurationSeconds;
    private string _notificationPosition;
    private bool _rememberLastConnection;
    private bool _autoReconnect;
    private bool _warnBeforeExit;
    private bool _showConfigurationLock;
    private bool _startWithConfigurationLocked;
    private string _startupPage;
    private string _routerTelemetryDisplayMode;
    private int _defaultVfnTelemetryRateHz;
    private bool _autoControlVfnTelemetry;
    private bool _routerShowAllSlots;
    private string _routerExperienceMode;
    private bool _routerIdentifySourceByMovement;
    private bool _routerGraphLiveTelemetry;
    private string _functionGraphMode;
    private bool _showCommissioningTool;
    private bool _showRoutingPage;
    private bool _showFunctionsPage;
    private bool _showVspPage;
    private bool _showAziPage;
    private bool _showThrustersPage;
    private bool _showParametersPage;
    private bool _showHardwarePage;
    private bool _suppressParameterColumnSave;
    private ParameterColumnSettingsItem? _selectedParameterColumn;
    private bool _imuTrendsEnabled;
    private bool _changesHistoryEnabled;
    private bool _showUnavailableSerialPorts;
    private int _virtualRcRateHz;
    private bool _virtualRcRememberSliders;
    private bool _virtualRcSelfCenterSticks;
    private bool _virtualRcContinueOnFocusLoss;
    private string _virtualRcJoystickSize;
    private string _virtualRcJoystickShape;
    private int _virtualRcSliderDefaultUs;
    private string _signalDisplayMode;
    private bool _poorLinkToleranceEnabled;
    private bool _dashboardEnabled;
    private bool _dashboardShowDeviceBoundaries;
    private string _dashboardTileSpacing;
    private string _activeDashboardLayoutId;
    private IReadOnlyList<StoredDashboardLayout> _dashboardLayouts;
    private readonly ObservableCollection<SettingChoice> _dashboardLayoutChoices = [];
    private string _dashboardLayoutName = string.Empty;
    private bool _dashboardLayoutNameInvalid;
    private bool _isEditingDashboardLayout;
    private bool _refreshingDashboardLayoutChoices;
    private string _dashboardAddTileType = "RcInput";
    private IReadOnlyList<SettingChoice> _dashboardAddTileChoices = [];
    private IReadOnlyList<DashboardValueSourceChoice> _dashboardValueSourceChoices = [];
    private bool _reflowingDashboard;
    private readonly Dictionary<string, string> _dashboardLastValidSizes = new(StringComparer.Ordinal);
    private DashboardTileSettingsViewModel? _selectedDashboardTile;
    private string _themeMode;
    private bool _pitchBlackDarkMode;
    private string _language;
    private string _tabBarPosition;
    private IReadOnlyList<TabPositionChoice> _tabBarPositions;
    private string _standardConnectionBarPosition;
    private string _mfdConnectionBarPosition;
    private string _mfdAccent;
    private bool _mfdFilledNavigation;
    private bool _showMfdDividers;
    private bool _mfdDividersThick;
    private bool _mfdDividersUseAccent;
    private int _mfdSidebarWidth;
    private int _mfdSidebarItemHeight;
    private int _mfdSidebarFontSize;
    private string _mfdSidebarFontWeight;
    private string _lightAccent;
    private string _darkAccent;
    private string _uiDensity;
    private int _uiTextScalePercent;
    private string _uiFontFamilyMode;
    private bool _rememberMainWindow;
    private bool _startFullscreen;
    private string _standardSidebarSize;
    private string _settingsOutlineMode;
    private bool _showChangedOnlyControl;
    private string _keepDisplayAwakeMode;
    private bool _showChangedOnly;
    private NavigationPageSettingsItem? _selectedNavigationPage;
    private string _settingsSearchText = string.Empty;
    private bool _settingsSearchFocused;
    private readonly HashSet<string> _favoriteSettingTargets = new(StringComparer.Ordinal);
    private readonly List<string> _recentSettingTargets = [];
    private bool _rememberFloatingWindows;
    private bool _showContextHelp;
    private bool _showSpecialistHeaders;
    private bool _compactPageHeaders;
    private bool _showParameterHoverHints;
    private string _dpSidebarPosition;
    private int _mapAppearanceIndex;
    private bool _automaticMapCaching;
    private bool _showCacheControlsOnDpMap;
    private bool _showDpPage;
    private int _mapCacheLimitMb;
    private int _tileDownloadDelayMs;
    private bool _rememberMapPosition;
    private string _defaultCacheArea;
    private string _defaultDownloadDetail;
    private string _approvedProviderUrl;
    private string _approvedProviderAttribution;
    private bool _offlinePermissionConfirmed;
    private string _saveStatus = UiLanguage.Text("Changes save automatically.");

    public SettingsViewModel() : this(new ApplicationSettingsStore())
    {
    }

    public SettingsViewModel(ApplicationSettingsStore store)
    {
        _store = store;
        DpMap = new(store);
        DpMap.Changed += (_, _) => OnPropertyChanged(nameof(DpMap));
        foreach (var target in _store.LoadFavoriteSettingTargets()) _favoriteSettingTargets.Add(target);
        _recentSettingTargets.AddRange(_store.LoadRecentSettingTargets());
        _forceScalePercent = _store.LoadForceScalePercent();
        _previewForceVectorLengthPercent = _store.LoadPreviewForceVectorLengthPercent();
        _previewForceVectorThicknessPercent = _store.LoadPreviewForceVectorThicknessPercent();
        _showResultantForce = _store.LoadShowResultantForce();
        _showMappedThrust = _store.LoadShowMappedThrust();
        _thrustReadoutColorIndex = _store.LoadThrustReadoutColor() == "Accent" ? 1 : 0;
        _aftBowThrusterInstalled = _store.LoadAftBowThrusterInstalled();
        _detailedStatusBar = _store.LoadDetailedStatusBar();
        _statusShowConnection = _store.LoadStatusShowConnection();
        _statusShowPacketRate = _store.LoadStatusShowPacketRate();
        _statusShowHeartbeat = _store.LoadStatusShowHeartbeat();
        _statusShowProtocol = _store.LoadStatusShowProtocol();
        _statusShowSystem = _store.LoadStatusShowSystem();
        _statusShowParameters = _store.LoadStatusShowParameters();
        _statusShowShortcuts = _store.LoadStatusShowShortcuts();
        _toastNotificationLevel = _store.LoadToastNotificationLevel();
        _persistImportantNotifications = _store.LoadPersistImportantNotifications();
        _notificationDurationSeconds = _store.LoadNotificationDurationSeconds();
        _notificationPosition = _store.LoadNotificationPosition();
        _rememberLastConnection = _store.LoadRememberLastConnection();
        _autoReconnect = _store.LoadAutoReconnect();
        _warnBeforeExit = _store.LoadWarnBeforeExit();
        _showConfigurationLock = _store.LoadShowConfigurationLock();
        _startWithConfigurationLocked = _showConfigurationLock && _store.LoadStartWithConfigurationLocked();
        _startupPage = _store.LoadStartupPage();
        _routerTelemetryDisplayMode = _store.LoadRouterTelemetryDisplayMode();
        _defaultVfnTelemetryRateHz = _store.LoadDefaultVfnTelemetryRateHz();
        _autoControlVfnTelemetry = _store.LoadAutoControlVfnTelemetry();
        _routerShowAllSlots = _store.LoadRouterShowAllSlots();
        _routerExperienceMode = _store.LoadRouterExperienceMode();
        _routerIdentifySourceByMovement = _store.LoadRouterIdentifySourceByMovement();
        _routerGraphLiveTelemetry = _store.LoadRouterGraphLiveTelemetry();
        _functionGraphMode = _store.LoadFunctionGraphMode();
        _showCommissioningTool = _store.LoadShowCommissioningTool();
        _showRoutingPage = _store.LoadShowRoutingPage();
        _showFunctionsPage = _store.LoadShowFunctionsPage();
        _showVspPage = _store.LoadShowVspPage();
        _showAziPage = _store.LoadShowAziPage();
        _showThrustersPage = _store.LoadShowThrustersPage();
        _showParametersPage = _store.LoadShowParametersPage();
        _showHardwarePage = _store.LoadShowHardwarePage();
        _imuTrendsEnabled = _store.LoadImuTrendsEnabled();
        _changesHistoryEnabled = _store.LoadChangesHistoryEnabled();
        _showUnavailableSerialPorts = _store.LoadShowUnavailableSerialPorts();
        _rememberFloatingWindows = _store.LoadRememberFloatingWindows();
        _showSpecialistHeaders = _store.LoadShowSpecialistHeaders();
        _compactPageHeaders = _store.LoadCompactPageHeaders();
        _showParameterHoverHints = _store.LoadShowParameterHoverHints();
        PageHeaderAppearance.Apply(_compactPageHeaders, _showSpecialistHeaders);
        ParameterHint.SetEnabled(_showParameterHoverHints);
        _showContextHelp = _store.LoadShowContextHelp();
        if (Avalonia.Application.Current is { } app) app.Resources["VektorShowContextHelp"] = _showContextHelp;
        _virtualRcRateHz = _store.LoadVirtualRcRateHz();
        _virtualRcRememberSliders = _store.LoadVirtualRcRememberSliders();
        _virtualRcSelfCenterSticks = _store.LoadVirtualRcSelfCenterSticks();
        _virtualRcContinueOnFocusLoss = _store.LoadVirtualRcContinueOnFocusLoss();
        _virtualRcJoystickSize = _store.LoadVirtualRcJoystickSize();
        _virtualRcJoystickShape = _store.LoadVirtualRcJoystickShape();
        _virtualRcSliderDefaultUs = _store.LoadVirtualRcSliderDefaultUs();
        _signalDisplayMode = _store.LoadSignalDisplayMode();
        _poorLinkToleranceEnabled = _store.LoadPoorLinkToleranceEnabled();
        _dashboardEnabled = _store.LoadDashboardEnabled();
        _dashboardShowDeviceBoundaries = _store.LoadDashboardShowDeviceBoundaries();
        (_activeDashboardLayoutId, _dashboardLayouts) = _store.LoadDashboardLayouts();
        RefreshDashboardLayoutChoices();
        _dashboardTileSpacing = ActiveDashboardLayout.TileSpacing;
        DashboardTiles = new ObservableCollection<DashboardTileSettingsViewModel>(
            ActiveDashboardLayout.Tiles.Select(tile => new DashboardTileSettingsViewModel(tile)));
        DashboardLayoutModel.Repair(DashboardTiles);
        AttachDashboardTileHandlers();
        foreach (var tile in DashboardTiles) _dashboardLastValidSizes[tile.InstanceId] = tile.Size;
        DashboardTiles.CollectionChanged += DashboardTiles_CollectionChanged;
        _dashboardAddTileChoices = CreateDashboardAddTileChoices();
        _selectedDashboardTile = DashboardTiles.FirstOrDefault();
        _themeMode = _store.LoadThemeMode();
        _pitchBlackDarkMode = _store.LoadPitchBlackDarkMode();
        _language = _store.LoadLanguage() == "de" ? "Deutsch" : "English";
        _tabBarPosition = _store.LoadTabBarPosition();
        _tabBarPositions = CreateTabBarPositions();
        _standardConnectionBarPosition = _store.LoadConnectionBarPosition(false);
        _mfdConnectionBarPosition = _store.LoadConnectionBarPosition(true);
        _mfdAccent = _store.LoadMfdAccent();
        _mfdFilledNavigation = _store.LoadMfdFilledNavigation();
        _showMfdDividers = _store.LoadShowMfdDividers();
        _mfdDividersThick = _store.LoadMfdDividersThick();
        _mfdDividersUseAccent = _store.LoadMfdDividersUseAccent();
        _mfdSidebarWidth = _store.LoadMfdSidebarWidth();
        _mfdSidebarItemHeight = _store.LoadMfdSidebarItemHeight();
        _mfdSidebarFontSize = _store.LoadMfdSidebarFontSize();
        _mfdSidebarFontWeight = _store.LoadMfdSidebarFontWeight();
        _lightAccent = _store.LoadStandardAccent(false);
        _darkAccent = _store.LoadStandardAccent(true);
        _uiDensity = _store.LoadUiDensity();
        _uiTextScalePercent = _store.LoadUiTextScalePercent();
        _uiFontFamilyMode = _store.LoadUiFontFamilyMode();
        _rememberMainWindow = _store.LoadRememberMainWindow();
        _startFullscreen = _store.LoadStartFullscreen();
        _standardSidebarSize = _store.LoadStandardSidebarSize();
        _settingsOutlineMode = _store.LoadSettingsOutlineMode();
        _showChangedOnlyControl = _store.LoadShowChangedOnlyControl();
        _keepDisplayAwakeMode = _store.LoadKeepDisplayAwakeMode();
        ReloadNavigationOrder();
        _dpSidebarPosition = _store.LoadDpSidebarPosition();
        _mapAppearanceIndex = _store.LoadDarkMap() ? 0 : 1;
        _automaticMapCaching = _store.LoadAutomaticMapCaching();
        _showCacheControlsOnDpMap = _store.LoadShowCacheControlsOnDpMap();
        _showDpPage = _store.LoadShowDpPage();
        _mapCacheLimitMb = _store.LoadMapCacheLimitMb();
        _tileDownloadDelayMs = _store.LoadTileDownloadDelayMs();
        _rememberMapPosition = _store.LoadRememberMapPosition();
        _defaultCacheArea = _store.LoadDefaultCacheArea();
        _defaultDownloadDetail = _store.LoadDefaultDownloadDetail();
        (_approvedProviderUrl, _approvedProviderAttribution) = _store.LoadApprovedProvider();
        _offlinePermissionConfirmed = !string.IsNullOrWhiteSpace(_approvedProviderUrl);
        ReloadParameterColumnSettings();
    }

    public event EventHandler? UiLayoutReset;
    public event EventHandler? ParameterTableLayoutChanged;

    public ObservableCollection<ParameterColumnSettingsItem> ParameterColumns { get; } = [];

    public ParameterColumnSettingsItem? SelectedParameterColumn
    {
        get => _selectedParameterColumn;
        set => SetField(ref _selectedParameterColumn, value);
    }

    public sealed record TabPositionChoice(string Id, string Label)
    {
        public override string ToString() => Label;
    }

    public sealed record SettingChoice(string Id, string Label)
    {
        public override string ToString() => Label;
    }

    private static SettingChoice Choice(string id, string label) => new(id, UiLanguage.Text(label));
    private static SettingChoice KeyChoice(string id, string resourceKey) => new(id, UiLanguage.ResourceText(resourceKey));

    private static IReadOnlyList<TabPositionChoice> CreateTabBarPositions() =>
    [
        new("Top", UiLanguage.Text("Top")),
        new("Left", UiLanguage.Text("Left")),
        new("Right", UiLanguage.Text("Right")),
        new("Bottom", UiLanguage.Text("Bottom"))
    ];

    public IReadOnlyList<TabPositionChoice> TabBarPositions => _tabBarPositions;

    public TabPositionChoice SelectedTabBarPosition
    {
        get => TabBarPositions.First(choice => choice.Id == _tabBarPosition);
        set
        {
            if (value is null || value.Id == _tabBarPosition) return;
            _tabBarPosition = value.Id;
            OnPropertyChanged(nameof(SelectedTabBarPosition));
            OnPropertyChanged(nameof(TabBarPosition));
            Save(() => _store.SaveTabBarPosition(value.Id));
        }
    }

    public string TabBarPosition => _tabBarPosition;

    public IReadOnlyList<string> Languages { get; } = ["English", "Deutsch"];
    private bool _languageRefreshQueued;
    public string Language
    {
        get => _language;
        set
        {
            var normalized = value == "Deutsch" ? "Deutsch" : "English";
            if (!SetField(ref _language, normalized)) return;
            // Finish the ComboBox selection event before refreshing its resources
            // and choice lists. Rapid selections collapse to the latest request.
            if (_languageRefreshQueued) return;
            _languageRefreshQueued = true;
            Avalonia.Threading.Dispatcher.UIThread.Post(RefreshLanguage,
                Avalonia.Threading.DispatcherPriority.Background);
        }
    }

    private void RefreshLanguage()
    {
        _languageRefreshQueued = false;
        var normalized = _language;
        var code = normalized == "Deutsch" ? "de" : "en";
        UiLanguage.Apply(code);
        DpMap.RefreshLanguage();
        ReloadParameterColumnSettings();
        _tabBarPositions = CreateTabBarPositions();
        OnPropertyChanged(nameof(TabBarPositions));
        OnPropertyChanged(nameof(SelectedTabBarPosition));
        OnPropertyChanged(nameof(ThemeModeChoices));
        OnPropertyChanged(nameof(SelectedThemeModeChoice));
        OnPropertyChanged(nameof(MfdSidebarFontWeightChoices));
        OnPropertyChanged(nameof(SelectedMfdSidebarFontWeightChoice));
        OnPropertyChanged(nameof(DashboardTileSpacingChoices));
        OnPropertyChanged(nameof(SelectedDashboardTileSpacingChoice));
        _dashboardAddTileChoices = CreateDashboardAddTileChoices();
        OnPropertyChanged(nameof(DashboardAddTileChoices));
        RefreshDashboardLayoutChoices();
        OnPropertyChanged(nameof(SelectedDashboardAddTileChoice));
        foreach (var tile in DashboardTiles) tile.RefreshLanguage();
        OnPropertyChanged(nameof(UiDensityChoices));
        OnPropertyChanged(nameof(SelectedUiDensityChoice));
        OnPropertyChanged(nameof(UiTextScaleChoices));
        OnPropertyChanged(nameof(SelectedUiTextScaleChoice));
        OnPropertyChanged(nameof(UiFontFamilyChoices));
        OnPropertyChanged(nameof(SelectedUiFontFamilyChoice));
        OnPropertyChanged(nameof(StandardSidebarSizeChoices));
        OnPropertyChanged(nameof(SelectedStandardSidebarSizeChoice));
        OnPropertyChanged(nameof(SettingsOutlineModeChoices));
        OnPropertyChanged(nameof(SelectedSettingsOutlineModeChoice));
        OnPropertyChanged(nameof(KeepDisplayAwakeChoices));
        OnPropertyChanged(nameof(SelectedKeepDisplayAwakeChoice));
        OnPropertyChanged(nameof(ConnectionBarPositionChoices));
        OnPropertyChanged(nameof(SelectedConnectionBarPositionChoice));
        OnPropertyChanged(nameof(ToastNotificationLevelChoices));
        OnPropertyChanged(nameof(SelectedToastNotificationLevelChoice));
        OnPropertyChanged(nameof(NotificationPositionChoices));
        OnPropertyChanged(nameof(SelectedNotificationPositionChoice));
        OnPropertyChanged(nameof(NotificationDurationChoices));
        OnPropertyChanged(nameof(SelectedNotificationDurationChoice));
        OnPropertyChanged(nameof(ChangedOnlyLabel));
        OnPropertyChanged(nameof(StartupPageChoices));
        OnPropertyChanged(nameof(SelectedStartupPageChoice));
        OnPropertyChanged(nameof(FunctionGraphModeChoices));
        OnPropertyChanged(nameof(SelectedFunctionGraphModeChoice));
        OnPropertyChanged(nameof(VirtualRcSliderDefaultChoices));
        OnPropertyChanged(nameof(SelectedVirtualRcSliderDefaultChoice));
        OnPropertyChanged(nameof(VirtualRcJoystickSizeChoices));
        OnPropertyChanged(nameof(SelectedVirtualRcJoystickSizeChoice));
        OnPropertyChanged(nameof(SearchResults));
        OnPropertyChanged(nameof(HasSearchSuggestions));
        OnPropertyChanged(nameof(SearchSuggestionsTitle));
        OnPropertyChanged(nameof(VirtualRcJoystickShapeChoices));
        OnPropertyChanged(nameof(SelectedVirtualRcJoystickShapeChoice));
        OnPropertyChanged(nameof(RouterExperienceModeChoices));
        OnPropertyChanged(nameof(SelectedRouterExperienceModeChoice));
        OnPropertyChanged(nameof(SignalDisplayModeChoices));
        OnPropertyChanged(nameof(SelectedSignalDisplayModeChoice));
        ReloadNavigationOrder();
        SaveStatus = UiLanguage.Text("Changes save automatically.");
        Save(() => _store.SaveLanguage(code));
    }

    public IReadOnlyList<string> SidebarPositions { get; } = ["Left", "Right"];
    public IReadOnlyList<string> CacheAreaOptions { get; } =
        ["Current visible map", "2 km radius", "5 km radius", "10 km radius", "Custom rectangle"];
    public IReadOnlyList<string> DownloadDetails { get; } = ["Overview", "Standard", "Detailed"];

    public int MapAppearanceIndex
    {
        get => _mapAppearanceIndex;
        set
        {
            if (value is < 0 or > 1) return;
            if (SetField(ref _mapAppearanceIndex, value)) Save(() => _store.SaveDarkMap(value == 0));
        }
    }

    public bool AutomaticMapCaching
    {
        get => _automaticMapCaching;
        set { if (SetField(ref _automaticMapCaching, value)) Save(() => _store.SaveAutomaticMapCaching(value)); }
    }
    public bool ShowCacheControlsOnDpMap
    {
        get => _showCacheControlsOnDpMap;
        set
        {
            if (SetField(ref _showCacheControlsOnDpMap, value))
                Save(() => _store.SaveShowCacheControlsOnDpMap(value));
        }
    }
    public bool ShowDpPage
    {
        get => _showDpPage;
        set
        {
            if (!SetField(ref _showDpPage, value)) return;
            OnPropertyChanged(nameof(IsDpAvailable));
            Save(() => _store.SaveShowDpPage(value));
        }
    }
    // Visibility is a shell preference; DP functionality remains available to internal navigation/actions.
    public bool IsDpAvailable => true;
    public int MapCacheLimitMb
    {
        get => _mapCacheLimitMb;
        set
        {
            var normalized = Math.Clamp(value, 64, 4096);
            if (SetField(ref _mapCacheLimitMb, normalized)) Save(() => _store.SaveMapCacheLimitMb(normalized));
        }
    }
    public int TileDownloadDelayMs
    {
        get => _tileDownloadDelayMs;
        set
        {
            var normalized = Math.Clamp(value, 0, 10_000);
            if (SetField(ref _tileDownloadDelayMs, normalized))
                Save(() => _store.SaveTileDownloadDelayMs(normalized));
        }
    }
    public bool RememberMapPosition
    {
        get => _rememberMapPosition;
        set { if (SetField(ref _rememberMapPosition, value)) Save(() => _store.SaveRememberMapPosition(value)); }
    }
    public string DefaultCacheArea
    {
        get => _defaultCacheArea;
        set { if (SetField(ref _defaultCacheArea, value)) Save(() => _store.SaveDefaultCacheArea(value)); }
    }
    public string DefaultDownloadDetail
    {
        get => _defaultDownloadDetail;
        set { if (SetField(ref _defaultDownloadDetail, value)) Save(() => _store.SaveDefaultDownloadDetail(value)); }
    }
    public string ApprovedProviderUrl
    {
        get => _approvedProviderUrl;
        set
        {
            if (SetField(ref _approvedProviderUrl, value))
                OfflinePermissionConfirmed = false;
        }
    }
    public string ApprovedProviderAttribution
    {
        get => _approvedProviderAttribution;
        set => SetField(ref _approvedProviderAttribution, value);
    }
    public bool OfflinePermissionConfirmed
    {
        get => _offlinePermissionConfirmed;
        set => SetField(ref _offlinePermissionConfirmed, value);
    }
    public void SaveMapProvider()
    {
        if (string.IsNullOrWhiteSpace(ApprovedProviderUrl))
        {
            if (OfflinePermissionConfirmed)
            {
                var source = TileProviderConfiguration.OpenStreetMap;
                Save(() => _store.SaveApprovedProvider(source.UrlTemplate, source.Attribution),
                    "Built-in map source authorized for offline downloads.");
                ApprovedProviderUrl = source.UrlTemplate;
                ApprovedProviderAttribution = source.Attribution;
                OfflinePermissionConfirmed = true;
            }
            else
            {
                Save(() => _store.SaveApprovedProvider("", ""),
                    "Default map source selected for interactive viewing. Offline downloads are off.");
            }
            OnPropertyChanged(nameof(MapProviderChanged));
            return;
        }
        if (!OfflinePermissionConfirmed || string.IsNullOrWhiteSpace(ApprovedProviderAttribution) ||
            TileProviderConfiguration.CreateApproved(ApprovedProviderUrl, ApprovedProviderAttribution) is null)
        {
            SaveStatus = UiLanguage.Text("Enter a valid XYZ URL and attribution, then confirm offline permission.");
            return;
        }
        Save(() => _store.SaveApprovedProvider(ApprovedProviderUrl, ApprovedProviderAttribution),
            "Configured tile source saved.");
        OnPropertyChanged(nameof(MapProviderChanged));
    }
    public string MapProviderChanged => _store.LoadMapProvider().Id;

    public string DpSidebarPosition
    {
        get => _dpSidebarPosition;
        set
        {
            var position = value == "Left" ? "Left" : "Right";
            if (!SetField(ref _dpSidebarPosition, position)) return;
            Save(() => _store.SaveDpSidebarPosition(position));
        }
    }

    public IReadOnlyList<SettingChoice> UiDensityChoices =>
        [Choice("Compact", "Compact"), Choice("Comfortable", "Comfortable"), Choice("Large", "Large")];
    public SettingChoice SelectedUiDensityChoice
    {
        get => UiDensityChoices.First(choice => choice.Id == _uiDensity);
        set { if (value is not null) UiDensity = value.Id; }
    }

    public IReadOnlyList<string> UiDensities { get; } = UiDensityAppearance.Choices;
    public string UiDensity
    {
        get => _uiDensity;
        set
        {
            var normalized = UiDensityAppearance.Normalize(value);
            if (!SetField(ref _uiDensity, normalized)) return;
            OnPropertyChanged(nameof(SelectedUiDensityChoice));
            UiDensityAppearance.Apply(normalized);
            Save(() => _store.SaveUiDensity(normalized));
        }
    }

    public IReadOnlyList<SettingChoice> UiTextScaleChoices =>
        [Choice("90", "90%"), Choice("100", "100%"), Choice("110", "110%"), Choice("125", "125%")];
    public SettingChoice SelectedUiTextScaleChoice
    {
        get => UiTextScaleChoices.First(choice => choice.Id == _uiTextScalePercent.ToString());
        set { if (value is not null && int.TryParse(value.Id, out var percent)) UiTextScalePercent = percent; }
    }
    public int UiTextScalePercent
    {
        get => _uiTextScalePercent;
        set
        {
            var normalized = UiTextScaleAppearance.Normalize(value);
            if (!SetField(ref _uiTextScalePercent, normalized)) return;
            OnPropertyChanged(nameof(SelectedUiTextScaleChoice));
            UiTextScaleAppearance.Apply(normalized);
            Save(() => _store.SaveUiTextScalePercent(normalized));
        }
    }

    public IReadOnlyList<SettingChoice> UiFontFamilyChoices =>
        [KeyChoice("System", "SettingsFontSystem"), KeyChoice("Monospace", "SettingsFontMonospace")];
    public SettingChoice SelectedUiFontFamilyChoice
    {
        get => UiFontFamilyChoices.First(choice => choice.Id == _uiFontFamilyMode);
        set { if (value is not null) UiFontFamilyMode = value.Id; }
    }
    public string UiFontFamilyMode
    {
        get => _uiFontFamilyMode;
        set
        {
            var normalized = UiFontFamilyAppearance.Normalize(value);
            if (!SetField(ref _uiFontFamilyMode, normalized)) return;
            OnPropertyChanged(nameof(SelectedUiFontFamilyChoice));
            UiFontFamilyAppearance.Apply(normalized);
            Save(() => _store.SaveUiFontFamilyMode(normalized));
            NotifyChangedDefaults();
        }
    }

    public IReadOnlyList<SettingChoice> StandardSidebarSizeChoices =>
        [Choice("Compact", "Compact"), Choice("Normal", "Normal"), Choice("Wide", "Wide")];
    public SettingChoice SelectedStandardSidebarSizeChoice
    {
        get => StandardSidebarSizeChoices.First(choice => choice.Id == _standardSidebarSize);
        set { if (value is not null) StandardSidebarSize = value.Id; }
    }
    public string StandardSidebarSize
    {
        get => _standardSidebarSize;
        set
        {
            var normalized = value is "Compact" or "Wide" ? value : "Normal";
            if (!SetField(ref _standardSidebarSize, normalized)) return;
            OnPropertyChanged(nameof(SelectedStandardSidebarSizeChoice));
            Save(() => _store.SaveStandardSidebarSize(normalized));
        }
    }

    public IReadOnlyList<SettingChoice> SettingsOutlineModeChoices =>
        [KeyChoice("Auto", "SettingsOutlineAuto"), KeyChoice("Show", "SettingsOutlineShow"), KeyChoice("Hide", "SettingsOutlineHide")];
    public SettingChoice SelectedSettingsOutlineModeChoice
    {
        get => SettingsOutlineModeChoices.First(choice => choice.Id == _settingsOutlineMode);
        set { if (value is not null) SettingsOutlineMode = value.Id; }
    }
    public string SettingsOutlineMode
    {
        get => _settingsOutlineMode;
        set
        {
            var normalized = value is "Show" or "Hide" ? value : "Auto";
            if (!SetField(ref _settingsOutlineMode, normalized)) return;
            OnPropertyChanged(nameof(SelectedSettingsOutlineModeChoice));
            Save(() => _store.SaveSettingsOutlineMode(normalized));
        }
    }


    public bool ShowChangedOnlyControl
    {
        get => _showChangedOnlyControl;
        set
        {
            if (!SetField(ref _showChangedOnlyControl, value)) return;
            if (!value && _showChangedOnly) ShowChangedOnly = false;
            Save(() => _store.SaveShowChangedOnlyControl(value));
            NotifyChangedDefaults();
        }
    }

    public IReadOnlyList<SettingChoice> KeepDisplayAwakeChoices =>
        [Choice("Off", "Off"), Choice("Connected", "While connected"), Choice("Always", "While Vektor is running")];
    public SettingChoice SelectedKeepDisplayAwakeChoice
    {
        get => KeepDisplayAwakeChoices.First(choice => choice.Id == _keepDisplayAwakeMode);
        set { if (value is not null) KeepDisplayAwakeMode = value.Id; }
    }
    public string KeepDisplayAwakeMode
    {
        get => _keepDisplayAwakeMode;
        set
        {
            var normalized = value is "Connected" or "Always" ? value : "Off";
            if (!SetField(ref _keepDisplayAwakeMode, normalized)) return;
            OnPropertyChanged(nameof(SelectedKeepDisplayAwakeChoice));
            Save(() => _store.SaveKeepDisplayAwakeMode(normalized));
        }
    }
    public bool IsDisplayAwakeSupported => DisplayAwakeService.IsSupported;

    public bool RememberMainWindow
    {
        get => _rememberMainWindow;
        set
        {
            if (!SetField(ref _rememberMainWindow, value)) return;
            Save(() => _store.SaveRememberMainWindow(value));
            NotifyChangedDefaults();
        }
    }

    public bool StartFullscreen
    {
        get => _startFullscreen;
        set
        {
            if (!SetField(ref _startFullscreen, value)) return;
            Save(() => _store.SaveStartFullscreen(value));
            NotifyChangedDefaults();
        }
    }

    public bool RememberFloatingWindows
    {
        get => _rememberFloatingWindows;
        set { if (SetField(ref _rememberFloatingWindows, value)) Save(() => _store.SaveRememberFloatingWindows(value)); }
    }

    public bool ShowSpecialistHeaders
    {
        get => _showSpecialistHeaders;
        set
        {
            if (!SetField(ref _showSpecialistHeaders, value)) return;
            PageHeaderAppearance.Apply(_compactPageHeaders, value);
            Save(() => _store.SaveShowSpecialistHeaders(value));
        }
    }

    public bool CompactPageHeaders
    {
        get => _compactPageHeaders;
        set
        {
            if (!SetField(ref _compactPageHeaders, value)) return;
            PageHeaderAppearance.Apply(value, _showSpecialistHeaders);
            Save(() => _store.SaveCompactPageHeaders(value));
        }
    }

    public bool ShowParameterHoverHints
    {
        get => _showParameterHoverHints;
        set
        {
            if (!SetField(ref _showParameterHoverHints, value)) return;
            ParameterHint.SetEnabled(value);
            Save(() => _store.SaveShowParameterHoverHints(value));
        }
    }

    public bool ShowContextHelp
    {
        get => _showContextHelp;
        set
        {
            if (!SetField(ref _showContextHelp, value)) return;
            if (Avalonia.Application.Current is { } app)
                app.Resources["VektorShowContextHelp"] = value;
            Save(() => _store.SaveShowContextHelp(value));
        }
    }

    public bool ShowChangedOnly
    {
        get => _showChangedOnly;
        set
        {
            if (!SetField(ref _showChangedOnly, value)) return;
            NotifyChangedDefaults();
        }
    }

    public bool ParameterTableChanged
    {
        get
        {
            if (ParameterColumns.Count == 0) return false;
            var defaults = ParameterTableLayoutDefaults.Columns;
            if (ParameterColumns.Count != defaults.Count) return true;
            for (var i = 0; i < defaults.Count; i++)
                if (ParameterColumns[i].Key != defaults[i].Key || !ParameterColumns[i].IsVisible) return true;
            return false;
        }
    }
    public int ChangedPreferenceCount => SettingsCatalog.Sections.Count(s => SettingsCatalog.IsAvailable(s, IsMfd) && SettingsCatalog.SectionChanged(this, s.Target));
    public string ChangedOnlyLabel => $"{UiLanguage.ResourceText("SettingsChangedOnly")} · {ChangedPreferenceCount}";

    private void NotifyChangedDefaults()
    {
        OnPropertyChanged(nameof(ChangedPreferenceCount));
        OnPropertyChanged(nameof(ChangedOnlyLabel));
        OnPropertyChanged(nameof(DashboardLayoutChanged));
    }

    public IReadOnlyList<SettingsSearchItem> SearchResults =>
        SettingsSearchIndex.Find(SettingsSearchText, _favoriteSettingTargets, _recentSettingTargets, IsMfd);
    public bool HasSearchSuggestions => (SettingsSearchFocused || !string.IsNullOrWhiteSpace(SettingsSearchText)) && SearchResults.Count != 0;
    public string SearchSuggestionsTitle => string.IsNullOrWhiteSpace(SettingsSearchText)
        ? UiLanguage.ResourceText("SettingsRecentFavorites") : UiLanguage.ResourceText("SettingsSearchMatches");
    public bool SettingsSearchFocused
    {
        get => _settingsSearchFocused;
        set
        {
            if (SetField(ref _settingsSearchFocused, value)) OnPropertyChanged(nameof(HasSearchSuggestions));
        }
    }
    public void ToggleSettingsFavorite(string target)
    {
        if (!SettingsSearchIndex.IsKnownTarget(target)) return;
        target = SettingsCatalog.ResolveTarget(target);
        var existing = _favoriteSettingTargets.Where(t => SettingsCatalog.ResolveTarget(t) == target).ToArray();
        var favorite = existing.Length == 0;
        try
        {
            foreach (var oldTarget in existing)
            {
                _store.SetFavoriteSettingTarget(oldTarget, false);
                _favoriteSettingTargets.Remove(oldTarget);
            }
            _store.SetFavoriteSettingTarget(target, favorite);
            if (favorite) _favoriteSettingTargets.Add(target);
            else _favoriteSettingTargets.Remove(target);
            OnPropertyChanged(nameof(SearchResults));
            OnPropertyChanged(nameof(HasSearchSuggestions));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            SaveStatus = UiLanguage.Text("Could not save settings.");
        }
    }

    public string SettingsSearchText
    {
        get => _settingsSearchText;
        set
        {
            if (!SetField(ref _settingsSearchText, value ?? string.Empty)) return;
            foreach (var name in new[]
            {
                nameof(HasSettingsSearchResults), nameof(HasNoSettingsSearchResults),
                nameof(SearchResults), nameof(HasSearchSuggestions), nameof(SearchSuggestionsTitle)
            }) OnPropertyChanged(name);
        }
    }

    public bool HistoryDisabled => !ChangesHistoryEnabled;
    public bool HasSettingsSearchResults => SettingsCatalog.Topics.Any(t => SettingsSearchIndex.MatchesCategory(t.Id, SettingsSearchText));
    public bool HasNoSettingsSearchResults => !HasSettingsSearchResults;
    private static readonly string DefaultOverviewLayout = SerializeDashboardLayout(
        ApplicationSettingsStore.CreateDashboardStarter(ApplicationSettingsStore.OverviewDashboardLayoutId));
    private static readonly string DefaultDiagnosticsLayout = SerializeDashboardLayout(
        ApplicationSettingsStore.CreateDashboardStarter(ApplicationSettingsStore.DiagnosticsDashboardLayoutId));
    private static string SerializeDashboardLayout(StoredDashboardLayout layout) =>
        System.Text.Json.JsonSerializer.Serialize(layout);
    public bool DashboardLayoutChanged => _dashboardLayouts.Count != 2 ||
        _dashboardLayouts.Any(layout => SerializeDashboardLayout(layout) !=
            (layout.Id == ApplicationSettingsStore.OverviewDashboardLayoutId ? DefaultOverviewLayout : DefaultDiagnosticsLayout));

    public string AboutAppVersion => AppInfo.Version;
    public string AboutHostPlatform => AppInfo.HostPlatform;
    public string AboutOperatingSystem => AppInfo.OperatingSystemDescription;
    public string AboutRuntime => AppInfo.RuntimeDescription;
    public string AboutArchitecture => AppInfo.ArchitectureDescription;
    public string AboutAvaloniaVersion => AppInfo.AvaloniaVersion;
    public string AboutMavlinkRepository => AppInfo.MavlinkRepository;
    public string AboutMavlinkGitRevision => AppInfo.MavlinkGitRevision;

    public IReadOnlyList<SettingChoice> ThemeModeChoices =>
        [Choice("System", "System"), Choice("Light", "Light"), Choice("Dark", "Dark"), Choice("MFD", "MFD")];
    public SettingChoice SelectedThemeModeChoice
    {
        get => ThemeModeChoices.First(choice => choice.Id == _themeMode);
        set { if (value is not null) ThemeMode = value.Id; }
    }
    public IReadOnlyList<SettingChoice> ConnectionBarPositionChoices =>
        [Choice("Top", "Top"), Choice("Bottom", "Bottom"), Choice("Settings", "Settings")];
    public SettingChoice SelectedConnectionBarPositionChoice
    {
        get => ConnectionBarPositionChoices.First(choice => choice.Id == ConnectionBarPosition);
        set { if (value is not null) ConnectionBarPosition = value.Id; }
    }

    public IReadOnlyList<string> ThemeModes { get; } = ["System", "Light", "Dark", "MFD"];
    public IReadOnlyList<string> ConnectionBarPositions { get; } = ["Top", "Bottom", "Settings"];
    public string ConnectionBarPosition
    {
        get => IsMfd ? _mfdConnectionBarPosition : _standardConnectionBarPosition;
        set
        {
            var position = value is "Top" or "Bottom" or "Settings" ? value : IsMfd ? "Settings" : "Top";
            if (IsMfd)
            {
                if (_mfdConnectionBarPosition == position) return;
                _mfdConnectionBarPosition = position;
            }
            else
            {
                if (_standardConnectionBarPosition == position) return;
                _standardConnectionBarPosition = position;
            }
            OnPropertyChanged(nameof(ConnectionBarPosition));
            OnPropertyChanged(nameof(SelectedConnectionBarPositionChoice));
            OnPropertyChanged(nameof(IsConnectionBarAtop));
            OnPropertyChanged(nameof(IsConnectionBarAtBottom));
            OnPropertyChanged(nameof(IsConnectionBarInSettings));
            Save(() => _store.SaveConnectionBarPosition(IsMfd, position));
        }
    }
    public bool IsConnectionBarAtop => ConnectionBarPosition == "Top";
    public bool IsConnectionBarAtBottom => ConnectionBarPosition == "Bottom";
    public bool IsConnectionBarInSettings => ConnectionBarPosition == "Settings";
    public IReadOnlyList<string> StandardAccents { get; } = StandardAppearance.Choices;
    public IBrush LightAccentPreview => new SolidColorBrush(StandardAppearance.ColorFor(false, _lightAccent));
    public IBrush DarkAccentPreview => new SolidColorBrush(StandardAppearance.ColorFor(true, _darkAccent));
    public string LightAccent
    {
        get => _lightAccent;
        set
        {
            var normalized = StandardAppearance.Normalize(value);
            if (!SetField(ref _lightAccent, normalized)) return;
            StandardAppearance.Apply(false, normalized);
            OnPropertyChanged(nameof(LightAccentPreview));
            Save(() => _store.SaveStandardAccent(false, normalized));
        }
    }
    public string DarkAccent
    {
        get => _darkAccent;
        set
        {
            var normalized = StandardAppearance.Normalize(value);
            if (!SetField(ref _darkAccent, normalized)) return;
            StandardAppearance.Apply(true, normalized);
            OnPropertyChanged(nameof(DarkAccentPreview));
            Save(() => _store.SaveStandardAccent(true, normalized));
        }
    }
    public bool PitchBlackDarkMode
    {
        get => _pitchBlackDarkMode;
        set
        {
            if (!SetField(ref _pitchBlackDarkMode, value)) return;
            StandardAppearance.ApplyPitchBlack(value);
            Save(() => _store.SavePitchBlackDarkMode(value));
        }
    }

    public bool IsStandardTheme => !IsMfd;
    public IReadOnlyList<string> MfdAccents { get; } = ["Lime", "Amber", "Violet", "Cyan", "Coral"];
    public bool IsMfd => ThemeMode == "MFD";
    public string MfdAccent
    {
        get => _mfdAccent;
        set
        {
            var accent = value is "Lime" or "Amber" or "Violet" or "Cyan" or "Coral" ? value : "Lime";
            if (!SetField(ref _mfdAccent, accent)) return;
            MfdAppearance.Apply(accent);
            Save(() => _store.SaveMfdAccent(accent));
        }
    }

    public bool MfdFilledNavigation
    {
        get => _mfdFilledNavigation;
        set
        {
            if (!SetField(ref _mfdFilledNavigation, value)) return;
            Save(() => _store.SaveMfdFilledNavigation(value));
        }
    }

    public bool ShowMfdDividers
    {
        get => _showMfdDividers;
        set
        {
            if (!SetField(ref _showMfdDividers, value)) return;
            Save(() => _store.SaveShowMfdDividers(value));
        }
    }

    public bool MfdDividersThick
    {
        get => _mfdDividersThick;
        set
        {
            if (!SetField(ref _mfdDividersThick, value)) return;
            Save(() => _store.SaveMfdDividersThick(value));
        }
    }

    public bool MfdDividersUseAccent
    {
        get => _mfdDividersUseAccent;
        set
        {
            if (!SetField(ref _mfdDividersUseAccent, value)) return;
            Save(() => _store.SaveMfdDividersUseAccent(value));
        }
    }

    public int MfdSidebarWidth
    {
        get => _mfdSidebarWidth;
        set
        {
            var normalized = Math.Clamp(value, 48, 160);
            if (!SetField(ref _mfdSidebarWidth, normalized)) return;
            Save(() => _store.SaveMfdSidebarWidth(normalized));
        }
    }

    public int MfdSidebarItemHeight
    {
        get => _mfdSidebarItemHeight;
        set
        {
            var normalized = Math.Clamp(value, 36, 80);
            if (!SetField(ref _mfdSidebarItemHeight, normalized)) return;
            Save(() => _store.SaveMfdSidebarItemHeight(normalized));
        }
    }

    public int MfdSidebarFontSize
    {
        get => _mfdSidebarFontSize;
        set
        {
            var normalized = Math.Clamp(value, 9, 20);
            if (!SetField(ref _mfdSidebarFontSize, normalized)) return;
            Save(() => _store.SaveMfdSidebarFontSize(normalized));
        }
    }

    public IReadOnlyList<SettingChoice> MfdSidebarFontWeightChoices =>
        [KeyChoice("Normal", "MfdSidebarWeightNormal"), KeyChoice("SemiBold", "MfdSidebarWeightSemiBold"), KeyChoice("Bold", "MfdSidebarWeightBold")];

    public SettingChoice SelectedMfdSidebarFontWeightChoice
    {
        get => MfdSidebarFontWeightChoices.First(choice => choice.Id == _mfdSidebarFontWeight);
        set { if (value is not null) MfdSidebarFontWeight = value.Id; }
    }

    public string MfdSidebarFontWeight
    {
        get => _mfdSidebarFontWeight;
        set
        {
            var normalized = value is "Normal" or "SemiBold" or "Bold" ? value : "Bold";
            if (!SetField(ref _mfdSidebarFontWeight, normalized)) return;
            OnPropertyChanged(nameof(SelectedMfdSidebarFontWeightChoice));
            Save(() => _store.SaveMfdSidebarFontWeight(normalized));
        }
    }

    public int ForceScalePercent
    {
        get => _forceScalePercent;
        set
        {
            if (!SetField(ref _forceScalePercent, Math.Clamp(value, 0, 300))) return;
            Save(() => _store.SaveForceScalePercent(_forceScalePercent));
        }
    }

    // Changes notify the VSP tab immediately and persist for future launches.
    public int PreviewForceVectorLengthPercent
    {
        get => _previewForceVectorLengthPercent;
        set
        {
            if (!SetField(ref _previewForceVectorLengthPercent, Math.Clamp(value, 100, 400))) return;
            Save(() => _store.SavePreviewForceVectorLengthPercent(_previewForceVectorLengthPercent));
        }
    }

    public int PreviewForceVectorThicknessPercent
    {
        get => _previewForceVectorThicknessPercent;
        set
        {
            if (!SetField(ref _previewForceVectorThicknessPercent, Math.Clamp(value, 100, 400))) return;
            Save(() => _store.SavePreviewForceVectorThicknessPercent(_previewForceVectorThicknessPercent));
        }
    }

    public bool ShowResultantForce
    {
        get => _showResultantForce;
        set
        {
            if (!SetField(ref _showResultantForce, value)) return;
            Save(() => _store.SaveShowResultantForce(value));
        }
    }

    public bool ShowMappedThrust
    {
        get => _showMappedThrust;
        set
        {
            if (!SetField(ref _showMappedThrust, value)) return;
            Save(() => _store.SaveShowMappedThrust(value));
        }
    }

    // 0: violet (matching the mapper arrow), 1: current theme accent.
    // Changing this updates both large VSP cards and dashboard readouts live.
    public int ThrustReadoutColorIndex
    {
        get => _thrustReadoutColorIndex;
        set
        {
            var index = value == 1 ? 1 : 0;
            if (!SetField(ref _thrustReadoutColorIndex, index)) return;
            OnPropertyChanged(nameof(UseAccentThrustReadouts));
            Save(() => _store.SaveThrustReadoutColor(index == 1 ? "Accent" : "Violet"));
        }
    }

    public bool UseAccentThrustReadouts => _thrustReadoutColorIndex == 1;

    /// <summary>
    /// Vessel-installation choice for the AFT layout. This is deliberately an
    /// application/vessel-presentation setting: the current Vektor firmware has
    /// THR_BOW_MID/DST parameters, but no dedicated "installed" parameter.
    /// </summary>
    public bool AftBowThrusterInstalled
    {
        get => _aftBowThrusterInstalled;
        set
        {
            if (!SetField(ref _aftBowThrusterInstalled, value)) return;
            Save(() => _store.SaveAftBowThrusterInstalled(value));
        }
    }

    public bool DetailedStatusBar
    {
        get => _detailedStatusBar;
        set
        {
            if (!SetField(ref _detailedStatusBar, value)) return;
            Save(() => _store.SaveDetailedStatusBar(value));
        }
    }

    public bool StatusShowConnection { get => _statusShowConnection; set { if (SetField(ref _statusShowConnection, value)) Save(() => _store.SaveStatusShowConnection(value)); } }
    public bool StatusShowPacketRate { get => _statusShowPacketRate; set { if (SetField(ref _statusShowPacketRate, value)) Save(() => _store.SaveStatusShowPacketRate(value)); } }
    public bool StatusShowHeartbeat { get => _statusShowHeartbeat; set { if (SetField(ref _statusShowHeartbeat, value)) Save(() => _store.SaveStatusShowHeartbeat(value)); } }
    public bool StatusShowProtocol { get => _statusShowProtocol; set { if (SetField(ref _statusShowProtocol, value)) Save(() => _store.SaveStatusShowProtocol(value)); } }
    public bool StatusShowSystem { get => _statusShowSystem; set { if (SetField(ref _statusShowSystem, value)) Save(() => _store.SaveStatusShowSystem(value)); } }
    public bool StatusShowParameters { get => _statusShowParameters; set { if (SetField(ref _statusShowParameters, value)) Save(() => _store.SaveStatusShowParameters(value)); } }
    public bool StatusShowShortcuts { get => _statusShowShortcuts; set { if (SetField(ref _statusShowShortcuts, value)) Save(() => _store.SaveStatusShowShortcuts(value)); } }

    public IReadOnlyList<SettingChoice> ToastNotificationLevelChoices =>
        [Choice("Off", "Off"), Choice("Important only", "Important only"), Choice("All", "All")];
    public SettingChoice SelectedToastNotificationLevelChoice
    {
        get => ToastNotificationLevelChoices.First(choice => choice.Id == _toastNotificationLevel);
        set { if (value is not null) ToastNotificationLevel = value.Id; }
    }

    public IReadOnlyList<string> ToastNotificationLevels { get; } = ["Off", "Important only", "All"];
    public string ToastNotificationLevel
    {
        get => _toastNotificationLevel;
        set
        {
            var normalized = value is "Important only" or "All" ? value : "Off";
            if (!SetField(ref _toastNotificationLevel, normalized)) return;
            OnPropertyChanged(nameof(SelectedToastNotificationLevelChoice));
            OnPropertyChanged(nameof(ToastNotificationsEnabled));
            Save(() => _store.SaveToastNotificationLevel(normalized));
        }
    }
    public bool ToastNotificationsEnabled => ToastNotificationLevel != "Off";

    public bool PersistImportantNotifications
    {
        get => _persistImportantNotifications;
        set { if (SetField(ref _persistImportantNotifications, value)) Save(() => _store.SavePersistImportantNotifications(value)); }
    }

    public IReadOnlyList<SettingChoice> NotificationDurationChoices =>
        [Choice("3", "3 seconds"), Choice("5", "5 seconds"), Choice("8", "8 seconds"), Choice("10", "10 seconds")];
    public SettingChoice SelectedNotificationDurationChoice
    {
        get => NotificationDurationChoices.First(choice => choice.Id == _notificationDurationSeconds.ToString());
        set { if (value is not null && int.TryParse(value.Id, out var seconds)) NotificationDurationSeconds = seconds; }
    }
    public int NotificationDurationSeconds
    {
        get => _notificationDurationSeconds;
        set
        {
            var normalized = value is 3 or 8 or 10 ? value : 5;
            if (!SetField(ref _notificationDurationSeconds, normalized)) return;
            OnPropertyChanged(nameof(SelectedNotificationDurationChoice));
            Save(() => _store.SaveNotificationDurationSeconds(normalized));
        }
    }

    public IReadOnlyList<SettingChoice> NotificationPositionChoices =>
        [Choice("TopRight", "Top right"), Choice("TopLeft", "Top left"), Choice("BottomRight", "Bottom right"), Choice("BottomLeft", "Bottom left")];
    public SettingChoice SelectedNotificationPositionChoice
    {
        get => NotificationPositionChoices.First(choice => choice.Id == _notificationPosition);
        set { if (value is not null) NotificationPosition = value.Id; }
    }
    public string NotificationPosition
    {
        get => _notificationPosition;
        set
        {
            var normalized = value is "TopLeft" or "BottomLeft" or "BottomRight" ? value : "TopRight";
            if (!SetField(ref _notificationPosition, normalized)) return;
            OnPropertyChanged(nameof(SelectedNotificationPositionChoice));
            Save(() => _store.SaveNotificationPosition(normalized));
        }
    }

    public bool RememberLastConnection
    {
        get => _rememberLastConnection;
        set { if (SetField(ref _rememberLastConnection, value)) Save(() => _store.SaveRememberLastConnection(value)); }
    }

    public bool AutoReconnect
    {
        get => _autoReconnect;
        set { if (SetField(ref _autoReconnect, value)) Save(() => _store.SaveAutoReconnect(value)); }
    }

    public bool WarnBeforeExit
    {
        get => _warnBeforeExit;
        set { if (SetField(ref _warnBeforeExit, value)) Save(() => _store.SaveWarnBeforeExit(value)); }
    }

    public bool ShowConfigurationLock
    {
        get => _showConfigurationLock;
        set
        {
            if (!SetField(ref _showConfigurationLock, value)) return;
            Save(() => _store.SaveShowConfigurationLock(value));
            if (!value && _startWithConfigurationLocked)
            {
                _startWithConfigurationLocked = false;
                OnPropertyChanged(nameof(StartWithConfigurationLocked));
                Save(() => _store.SaveStartWithConfigurationLocked(false));
            }
        }
    }

    public bool StartWithConfigurationLocked
    {
        get => _startWithConfigurationLocked;
        set
        {
            var effective = _showConfigurationLock && value;
            if (SetField(ref _startWithConfigurationLocked, effective))
                Save(() => _store.SaveStartWithConfigurationLocked(effective));
        }
    }

    public IReadOnlyList<SettingChoice> StartupPageChoices =>
    [
        Choice("LastUsed", "Last used page"),
        new SettingChoice("StartTab", UiLanguage.ResourceText("PageVessel")), Choice("DashboardTab", "Dashboard"), Choice("RoutingTab", "Routing"),
        new SettingChoice("FunctionsTab", UiLanguage.ResourceText("FunctionsTitle")),
        new SettingChoice("SequencerTab", UiLanguage.ResourceText("SeqTitle")),
        new SettingChoice("PropulsionTab", UiLanguage.ResourceText("PagePropulsion")),
        new SettingChoice("VspTab", UiLanguage.ResourceText("PropulsionMainDrives")),
        new SettingChoice("ThrustersTab", UiLanguage.ResourceText("ThrustersTitle")), new SettingChoice("DpTab", "DP"),
        Choice("ParametersTab", "Parameters"), Choice("HardwareTab", "Hardware"), Choice("SettingsTab", "Settings")
    ];
    public SettingChoice SelectedStartupPageChoice
    {
        get => StartupPageChoices.First(choice => choice.Id == _startupPage);
        set { if (value is not null) StartupPage = value.Id; }
    }
    public string StartupPage
    {
        get => _startupPage;
        set
        {
            var normalized = StartupPageChoices.Any(choice => choice.Id == value) ? value : "LastUsed";
            if (!SetField(ref _startupPage, normalized)) return;
            OnPropertyChanged(nameof(SelectedStartupPageChoice));
            Save(() => _store.SaveStartupPage(normalized));
        }
    }

    public IReadOnlyList<string> RouterTelemetryDisplayModes { get; } = ["Off", "Bar", "Value", "Bar + Value"];
    public string RouterTelemetryDisplayMode
    {
        get => _routerTelemetryDisplayMode;
        set
        {
            var normalized = value is "Bar" or "Value" or "Bar + Value" ? value : "Off";
            if (!SetField(ref _routerTelemetryDisplayMode, normalized)) return;
            Save(() => _store.SaveRouterTelemetryDisplayMode(normalized));
        }
    }

    public int DefaultVfnTelemetryRateHz
    {
        get => _defaultVfnTelemetryRateHz;
        set
        {
            var normalized = Math.Clamp(value, 1, 10);
            if (!SetField(ref _defaultVfnTelemetryRateHz, normalized)) return;
            Save(() => _store.SaveDefaultVfnTelemetryRateHz(normalized));
        }
    }

    public bool AutoControlVfnTelemetry
    {
        get => _autoControlVfnTelemetry;
        set
        {
            if (!SetField(ref _autoControlVfnTelemetry, value)) return;
            Save(() => _store.SaveAutoControlVfnTelemetry(value));
        }
    }

    public IReadOnlyList<SettingChoice> FunctionGraphModeChoices =>
        [new SettingChoice("Combined", UiLanguage.ResourceText("FunctionsCombined")),
         new SettingChoice("Separate", UiLanguage.ResourceText("FunctionsSeparate"))];
    public SettingChoice SelectedFunctionGraphModeChoice
    {
        get => FunctionGraphModeChoices.First(c => c.Id == _functionGraphMode);
        set { if (value is not null) FunctionGraphMode = value.Id; }
    }
    public string FunctionGraphMode
    {
        get => _functionGraphMode;
        set
        {
            var normalized = value == "Separate" ? "Separate" : "Combined";
            if (!SetField(ref _functionGraphMode, normalized)) return;
            OnPropertyChanged(nameof(SelectedFunctionGraphModeChoice));
            Save(() => _store.SaveFunctionGraphMode(normalized));
        }
    }

    public bool RouterShowAllSlots
    {
        get => _routerShowAllSlots;
        set
        {
            if (!SetField(ref _routerShowAllSlots, value)) return;
            Save(() => _store.SaveRouterShowAllSlots(value));
        }
    }

    public IReadOnlyList<SettingChoice> RouterExperienceModeChoices =>
        [Choice("Simple", "Simple"), Choice("Advanced", "Advanced")];
    public SettingChoice SelectedRouterExperienceModeChoice
    {
        get => RouterExperienceModeChoices.First(choice => choice.Id == _routerExperienceMode);
        set { if (value is not null) RouterExperienceMode = value.Id; }
    }

    public IReadOnlyList<string> RouterExperienceModes { get; } = ["Simple", "Advanced"];
    public string RouterExperienceMode
    {
        get => _routerExperienceMode;
        set
        {
            var normalized = value is "Advanced" or "Pro" ? "Advanced" : "Simple";
            if (!SetField(ref _routerExperienceMode, normalized)) return;
            OnPropertyChanged(nameof(SelectedRouterExperienceModeChoice));
            OnPropertyChanged(nameof(IsRouterAdvancedMode));
            Save(() => _store.SaveRouterExperienceMode(normalized));
        }
    }

    public bool IsRouterAdvancedMode => RouterExperienceMode == "Advanced";

    public bool RouterIdentifySourceByMovement
    {
        get => _routerIdentifySourceByMovement;
        set
        {
            if (!SetField(ref _routerIdentifySourceByMovement, value)) return;
            Save(() => _store.SaveRouterIdentifySourceByMovement(value));
        }
    }

    public bool RouterGraphLiveTelemetry
    {
        get => _routerGraphLiveTelemetry;
        set
        {
            if (!SetField(ref _routerGraphLiveTelemetry, value)) return;
            Save(() => _store.SaveRouterGraphLiveTelemetry(value));
        }
    }

    public bool DashboardEnabled
    {
        get => _dashboardEnabled;
        set
        {
            if (!SetField(ref _dashboardEnabled, value)) return;
            Save(() => _store.SaveDashboardEnabled(value));
        }
    }

    public bool DashboardShowDeviceBoundaries
    {
        get => _dashboardShowDeviceBoundaries;
        set
        {
            if (!SetField(ref _dashboardShowDeviceBoundaries, value)) return;
            Save(() => _store.SaveDashboardShowDeviceBoundaries(value));
        }
    }

    public IReadOnlyList<SettingChoice> DashboardTileSpacingChoices =>
        [Choice("Compact", "Compact"), Choice("Normal", "Normal"), Choice("Spacious", "Spacious")];

    public SettingChoice SelectedDashboardTileSpacingChoice
    {
        get => DashboardTileSpacingChoices.First(choice => choice.Id == _dashboardTileSpacing);
        set { if (value is not null) DashboardTileSpacing = value.Id; }
    }

    public string DashboardTileSpacing
    {
        get => _dashboardTileSpacing;
        set
        {
            var normalized = value is "Compact" or "Spacious" ? value : "Normal";
            if (!SetField(ref _dashboardTileSpacing, normalized)) return;
            OnPropertyChanged(nameof(SelectedDashboardTileSpacingChoice));
            SaveDashboardTiles();
        }
    }

    private StoredDashboardLayout ActiveDashboardLayout => _dashboardLayouts.First(layout => layout.Id == _activeDashboardLayoutId);
    public IReadOnlyList<SettingChoice> DashboardLayoutChoices => _dashboardLayoutChoices;

    public SettingChoice SelectedDashboardLayout
    {
        get => DashboardLayoutChoices.First(choice => choice.Id == _activeDashboardLayoutId);
        set
        {
            if (value is null || value.Id == _activeDashboardLayoutId || IsEditingDashboardLayout || _refreshingDashboardLayoutChoices ||
                !_dashboardLayouts.Any(layout => layout.Id == value.Id)) return;
            SaveDashboardConfiguration(value.Id, _dashboardLayouts, () =>
            {
                DashboardLayoutName = string.Empty;
                DashboardLayoutNameInvalid = false;
                ApplyDashboardLayout(ActiveDashboardLayout);
                OnPropertyChanged(nameof(SelectedDashboardLayout));
            });
        }
    }

    public string DashboardLayoutName
    {
        get => _dashboardLayoutName;
        set
        {
            if (SetField(ref _dashboardLayoutName, value ?? string.Empty))
                DashboardLayoutNameInvalid = false;
        }
    }

    public bool DashboardLayoutNameInvalid
    {
        get => _dashboardLayoutNameInvalid;
        private set => SetField(ref _dashboardLayoutNameInvalid, value);
    }

    public bool IsEditingDashboardLayout
    {
        get => _isEditingDashboardLayout;
        private set => SetField(ref _isEditingDashboardLayout, value);
    }

    private static string DashboardLayoutLabel(StoredDashboardLayout layout) =>
        !string.IsNullOrWhiteSpace(layout.Name) ? layout.Name :
        layout.Id switch
        {
            ApplicationSettingsStore.OverviewDashboardLayoutId => UiLanguage.ResourceText("DashboardLayoutOverview"),
            ApplicationSettingsStore.DiagnosticsDashboardLayoutId => UiLanguage.ResourceText("DashboardLayoutDiagnostics"),
            _ => layout.Id
        };

    private void RefreshDashboardLayoutChoices()
    {
        // Replacing the items can make a bound picker report its previous selection.
        _refreshingDashboardLayoutChoices = true;
        try
        {
            for (var index = 0; index < _dashboardLayouts.Count; index++)
            {
                var layout = _dashboardLayouts[index];
                var choice = new SettingChoice(layout.Id, DashboardLayoutLabel(layout));
                if (index == _dashboardLayoutChoices.Count)
                    _dashboardLayoutChoices.Add(choice);
                else if (_dashboardLayoutChoices[index] != choice)
                    _dashboardLayoutChoices[index] = choice;
            }
            while (_dashboardLayoutChoices.Count > _dashboardLayouts.Count)
                _dashboardLayoutChoices.RemoveAt(_dashboardLayoutChoices.Count - 1);

            OnPropertyChanged(nameof(SelectedDashboardLayout));
        }
        finally { _refreshingDashboardLayoutChoices = false; }
    }

    public void SaveDashboardLayoutName(bool duplicate)
    {
        if (IsEditingDashboardLayout) return;
        var name = DashboardLayoutName.Trim();
        if (name.Length is 0 or > 48 || _dashboardLayouts.Any(layout =>
            (duplicate || layout.Id != _activeDashboardLayoutId) &&
            string.Equals(DashboardLayoutLabel(layout), name, StringComparison.CurrentCultureIgnoreCase)))
        {
            DashboardLayoutNameInvalid = true;
            return;
        }

        var renamed = ActiveDashboardLayout with { Id = duplicate ? Guid.NewGuid().ToString("N") : _activeDashboardLayoutId, Name = name };
        var layouts = duplicate ? _dashboardLayouts.Append(renamed).ToArray() : ReplaceActiveDashboardLayout(renamed);
        SaveDashboardConfiguration(renamed.Id, layouts, () =>
        {
            DashboardLayoutName = string.Empty;
            RefreshDashboardLayoutChoices();
        });
    }

    public void BeginDashboardLayoutEdit()
    {
        DashboardLayoutNameInvalid = false;
        IsEditingDashboardLayout = true;
    }

    public void CompleteDashboardLayoutEdit()
    {
        if (IsEditingDashboardLayout)
            SaveDashboardConfiguration(_activeDashboardLayoutId, ReplaceActiveDashboardLayout(CaptureDashboardLayout()),
                () => IsEditingDashboardLayout = false);
    }

    public void CancelDashboardLayoutEdit()
    {
        if (!IsEditingDashboardLayout) return;
        ApplyDashboardLayout(ActiveDashboardLayout);
        IsEditingDashboardLayout = false;
        SaveStatus = string.Empty;
    }

    private StoredDashboardLayout CaptureDashboardLayout() => ActiveDashboardLayout with
    {
        TileSpacing = DashboardTileSpacing,
        Tiles = DashboardTiles.Select(tile => tile.ToStored()).ToList()
    };

    private StoredDashboardLayout[] ReplaceActiveDashboardLayout(StoredDashboardLayout replacement) =>
        _dashboardLayouts.Select(layout => layout.Id == _activeDashboardLayoutId ? replacement : layout).ToArray();

    private void SaveDashboardConfiguration(string activeId, IReadOnlyList<StoredDashboardLayout> layouts,
        Action? onSaved = null, string? propertyName = null) =>
        Save(() =>
        {
            _store.SaveDashboardLayouts(activeId, layouts);
            _activeDashboardLayoutId = activeId;
            _dashboardLayouts = layouts;
            onSaved?.Invoke();
        }, propertyName: propertyName);

    public const int MaximumDashboardTiles = 12;
    public ObservableCollection<DashboardTileSettingsViewModel> DashboardTiles { get; }

    private static IReadOnlyList<SettingChoice> CreateDashboardAddTileChoices() =>
    [
        Choice("RcInput", "RC Input"),
        Choice("PwmOutput", "PWM Output"),
        Choice("Vsp", "VSP"),
        KeyChoice("Vessel", "DashboardVessel"),
        Choice("Navigation", "Navigation"),
        Choice("System", "System"),
        Choice("Value", "Value")
    ];

    public IReadOnlyList<SettingChoice> DashboardAddTileChoices => _dashboardAddTileChoices;

    public SettingChoice SelectedDashboardAddTileChoice
    {
        get => DashboardAddTileChoices.First(choice => choice.Id == _dashboardAddTileType);
        set
        {
            if (value is null || value.Id == _dashboardAddTileType) return;
            _dashboardAddTileType = value.Id;
            OnPropertyChanged(nameof(SelectedDashboardAddTileChoice));
        }
    }

    public int DashboardTileCount => DashboardTiles.Count;
    public string DashboardTileCountText => $"{DashboardTileCount} / {MaximumDashboardTiles}";
    public bool CanAddDashboardTile => DashboardTiles.Count < MaximumDashboardTiles;
    public bool CanRemoveDashboardTile => SelectedDashboardTile is not null;

    public DashboardTileSettingsViewModel? SelectedDashboardTile
    {
        get => _selectedDashboardTile;
        set
        {
            if (!SetField(ref _selectedDashboardTile, value)) return;
            OnPropertyChanged(nameof(CanRemoveDashboardTile));
        }
    }

    public void AddDashboardTile() => AddDashboardTile(_dashboardAddTileType);

    public void AddDashboardTile(string requestedId)
    {
        if (!CanAddDashboardTile) return;
        var id = DashboardAddTileChoices.Any(choice => choice.Id == requestedId)
            ? requestedId
            : "RcInput";
        var initialSize = id == "Vessel" ? "2x1" : "1x1";
        var initialWidth = id == "Vessel" ? 2 : 1;
        var initialHeight = 1;
        var tile = new DashboardTileSettingsViewModel(new ApplicationSettingsStore.StoredDashboardTile
        {
            Id = id,
            InstanceId = $"{id}-{Guid.NewGuid():N}",
            Order = DashboardTiles.Count,
            Position = DashboardLayoutModel.FindFirstFree(initialWidth, initialHeight, DashboardLayoutModel.BuildOccupancy(DashboardTiles), 0),
            IsVisible = true,
            Size = initialSize,
            ShowStatus = true,
            ShowDetails = true,
            ShowLiveValues = true,
            VspUnit = "VSP1",
            ChannelStart = 1,
            ValueSourceId = "app:heartbeat",
            ValueSourceKind = "App",
            CustomTitle = string.Empty
        });
        tile.SetValueSourceChoices(_dashboardValueSourceChoices);

        tile.PropertyChanged += DashboardTileChanged;
        DashboardTiles.Add(tile);
        _dashboardLastValidSizes[tile.InstanceId] = tile.Size;
        SelectedDashboardTile = tile;
        SaveDashboardTiles();
    }

    public void RemoveDashboardTile(DashboardTileSettingsViewModel? tile)
    {
        if (tile is null) return;
        var index = DashboardTiles.IndexOf(tile);
        if (index < 0) return;
        tile.PropertyChanged -= DashboardTileChanged;
        DashboardTiles.RemoveAt(index);
        _dashboardLastValidSizes.Remove(tile.InstanceId);
        ReindexDashboardTiles();
        SelectedDashboardTile = DashboardTiles.Count == 0
            ? null
            : DashboardTiles[Math.Min(index, DashboardTiles.Count - 1)];
        SaveDashboardTiles();
    }

    public void MoveDashboardTile(DashboardTileSettingsViewModel tile, int direction)
    {
        var current = DashboardTiles.IndexOf(tile);
        if (current < 0) return;
        var target = Math.Clamp(current + Math.Sign(direction), 0, DashboardTiles.Count - 1);
        if (current == target) return;
        DashboardTiles.Move(current, target);
        ReindexDashboardTiles();
        SaveDashboardTiles();
    }

    public bool PlaceDashboardTileAt(DashboardTileSettingsViewModel tile, int position, DashboardTileSettingsViewModel? target = null)
    {
        if (!DashboardTiles.Contains(tile)) return false;
        var normalized = DashboardLayoutModel.NormalizePosition(position, tile.GridWidthSpan, tile.GridHeightSpan);
        if (!DashboardLayoutModel.CanPlace(DashboardTiles, tile, normalized, tile.GridWidthSpan, tile.GridHeightSpan))
        {
            SaveStatus = UiLanguage.Text("That space is occupied.");
            return false;
        }

        _reflowingDashboard = true;
        try { tile.Position = normalized; }
        finally { _reflowingDashboard = false; }
        ReindexDashboardTilesByPosition();
        SaveDashboardTiles();
        return true;
    }

    public bool ResizeDashboardTile(DashboardTileSettingsViewModel tile, int widthSpan, int heightSpan)
    {
        if (!DashboardTiles.Contains(tile)) return false;
        widthSpan = DashboardLayoutModel.ClampWidth(widthSpan);
        heightSpan = DashboardLayoutModel.ClampHeight(heightSpan);
        var requestedSize = tile.IsVessel
            ? (widthSpan >= heightSpan ? "2x1" : "1x2")
            : (Math.Max(widthSpan, heightSpan) >= 2 ? "2x2" : "1x1");
        var requestedWidth = requestedSize is "2x2" or "2x1" ? 2 : 1;
        var requestedHeight = requestedSize is "2x2" or "1x2" ? 2 : 1;
        var position = DashboardLayoutModel.NormalizePosition(tile.Position, requestedWidth, requestedHeight);
        if (!DashboardLayoutModel.CanPlace(DashboardTiles, tile, position, requestedWidth, requestedHeight))
        {
            SaveStatus = UiLanguage.Text("That space is occupied.");
            return false;
        }

        _reflowingDashboard = true;
        try
        {
            tile.Position = position;
            tile.Size = requestedSize;
            _dashboardLastValidSizes[tile.InstanceId] = tile.Size;
        }
        finally { _reflowingDashboard = false; }
        SaveDashboardTiles();
        return true;
    }

    private void ReindexDashboardTilesByPosition()
    {
        var spatial = DashboardTiles.OrderBy(item => item.Position).ThenBy(item => item.Order).ToArray();
        for (var desired = 0; desired < spatial.Length; desired++)
        {
            var current = DashboardTiles.IndexOf(spatial[desired]);
            if (current != desired) DashboardTiles.Move(current, desired);
        }
        ReindexDashboardTiles();
    }

    public void ResetDashboardLayout()
    {
        var starter = ApplicationSettingsStore.RestoreDashboardStarter(ActiveDashboardLayout);
        if (IsEditingDashboardLayout)
            ApplyDashboardLayout(starter);
        else
            SaveDashboardConfiguration(_activeDashboardLayoutId, ReplaceActiveDashboardLayout(starter), () => ApplyDashboardLayout(starter));
    }

    private void ApplyDashboardLayout(StoredDashboardLayout layout)
    {
        foreach (var tile in DashboardTiles) tile.PropertyChanged -= DashboardTileChanged;
        DashboardTiles.Clear();
        foreach (var stored in layout.Tiles) DashboardTiles.Add(new DashboardTileSettingsViewModel(stored));
        DashboardLayoutModel.Repair(DashboardTiles);
        AttachDashboardTileHandlers();
        _dashboardLastValidSizes.Clear();
        foreach (var tile in DashboardTiles) _dashboardLastValidSizes[tile.InstanceId] = tile.Size;
        SelectedDashboardTile = DashboardTiles.FirstOrDefault();
        _dashboardTileSpacing = layout.TileSpacing;
        OnPropertyChanged(nameof(DashboardTileSpacing));
        OnPropertyChanged(nameof(SelectedDashboardTileSpacingChoice));
        NotifyDashboardTileCollectionState();
    }

    public void ReloadDashboardLayouts()
    {
        (_activeDashboardLayoutId, _dashboardLayouts) = _store.LoadDashboardLayouts();
        ApplyDashboardLayout(ActiveDashboardLayout);
        IsEditingDashboardLayout = false;
        RefreshDashboardLayoutChoices();
        NotifyChangedDefaults();
    }

    public void SetDashboardValueSourceChoices(IReadOnlyList<DashboardValueSourceChoice> choices)
    {
        _dashboardValueSourceChoices = choices ?? [];
        foreach (var tile in DashboardTiles) tile.SetValueSourceChoices(_dashboardValueSourceChoices);
    }

    private void AttachDashboardTileHandlers()
    {
        foreach (var tile in DashboardTiles)
        {
            tile.SetValueSourceChoices(_dashboardValueSourceChoices);
            tile.PropertyChanged -= DashboardTileChanged;
            tile.PropertyChanged += DashboardTileChanged;
        }
    }

    private void DashboardTiles_CollectionChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e) =>
        NotifyDashboardTileCollectionState();

    private void NotifyDashboardTileCollectionState()
    {
        OnPropertyChanged(nameof(DashboardTileCount));
        OnPropertyChanged(nameof(DashboardTileCountText));
        OnPropertyChanged(nameof(CanAddDashboardTile));
        OnPropertyChanged(nameof(CanRemoveDashboardTile));
    }

    private void DashboardTileChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (_reflowingDashboard) return;
        if (sender is DashboardTileSettingsViewModel tile && e.PropertyName == nameof(DashboardTileSettingsViewModel.Size))
        {
            var widthSpan = tile.GridWidthSpan;
            var heightSpan = tile.GridHeightSpan;
            var position = DashboardLayoutModel.NormalizePosition(tile.Position, widthSpan, heightSpan);
            if (!DashboardLayoutModel.CanPlace(DashboardTiles, tile, position, widthSpan, heightSpan))
            {
                var previous = _dashboardLastValidSizes.GetValueOrDefault(tile.InstanceId, "1x1");
                _reflowingDashboard = true;
                try { tile.Size = previous; }
                finally { _reflowingDashboard = false; }
                SaveStatus = UiLanguage.Text("That space is occupied.");
                return;
            }
            _dashboardLastValidSizes[tile.InstanceId] = tile.Size;
            if (tile.Position != position)
            {
                _reflowingDashboard = true;
                try { tile.Position = position; }
                finally { _reflowingDashboard = false; }
            }
            SaveDashboardTiles();
            return;
        }

        if (e.PropertyName is nameof(DashboardTileSettingsViewModel.IsVisible))
        {
            SaveDashboardTiles();
            return;
        }

        if (e.PropertyName is nameof(DashboardTileSettingsViewModel.ShowStatus)
            or nameof(DashboardTileSettingsViewModel.ShowDetails)
            or nameof(DashboardTileSettingsViewModel.ShowLiveValues)
            or nameof(DashboardTileSettingsViewModel.VspUnit)
            or nameof(DashboardTileSettingsViewModel.VspReadout)
            or nameof(DashboardTileSettingsViewModel.ChannelStart)
            or nameof(DashboardTileSettingsViewModel.ValueSourceId)
            or nameof(DashboardTileSettingsViewModel.ValueSourceKind)
            or nameof(DashboardTileSettingsViewModel.CustomTitle)
            or nameof(DashboardTileSettingsViewModel.ValueUnitOverride)
            or nameof(DashboardTileSettingsViewModel.ValueDecimals)
            or nameof(DashboardTileSettingsViewModel.VesselRotate180)
            or nameof(DashboardTileSettingsViewModel.Position))
            SaveDashboardTiles();
    }

    private void ReindexDashboardTiles()
    {
        for (var index = 0; index < DashboardTiles.Count; index++) DashboardTiles[index].Order = index;
    }

    private void SaveDashboardTiles([CallerMemberName] string? propertyName = null)
    {
        if (!IsEditingDashboardLayout)
            SaveDashboardConfiguration(_activeDashboardLayoutId, ReplaceActiveDashboardLayout(CaptureDashboardLayout()), propertyName: propertyName);
    }

    public ObservableCollection<NavigationPageSettingsItem> NavigationPages { get; } = new();
    public NavigationPageSettingsItem? SelectedNavigationPage
    {
        get => _selectedNavigationPage;
        set => SetField(ref _selectedNavigationPage, value);
    }

    private static string NavigationLabelKey(string key) => key switch
    {
        "StartTab" => "PageVessel",
        "DashboardTab" => "PageDashboard",
        "RoutingTab" => "PageRouting",
        "SequencerTab" => "SeqTitle",
        "FunctionsTab" => "FunctionsTitle",
        "PropulsionTab" => "PagePropulsion",
        "DpTab" => "Ui037",
        "ParametersTab" => "Ui140",
        "HardwareTab" => "Ui079",
        _ => "Ui183"
    };

    private void ReloadNavigationOrder()
    {
        var selectedKey = SelectedNavigationPage?.Key;
        NavigationPages.Clear();
        foreach (var key in _store.LoadMainNavigationOrder().Where(key => key != "SettingsTab"))
            NavigationPages.Add(new NavigationPageSettingsItem(key, NavigationLabelKey(key)));
        SelectedNavigationPage = NavigationPages.FirstOrDefault(item => item.Key == selectedKey) ?? NavigationPages.FirstOrDefault();
        OnPropertyChanged(nameof(IsDefaultNavigationOrder));
    }

    public bool IsDefaultNavigationOrder => NavigationPages.Select(item => item.Key).SequenceEqual(new[]
    {
        "StartTab", "DashboardTab", "RoutingTab", "FunctionsTab", "SequencerTab", "PropulsionTab", "DpTab", "ParametersTab", "HardwareTab"
    }, StringComparer.Ordinal);

    public void MoveSelectedNavigationPage(int delta)
    {
        if (SelectedNavigationPage is not { } selected || delta == 0) return;
        var index = NavigationPages.IndexOf(selected);
        var target = Math.Clamp(index + Math.Sign(delta), 0, NavigationPages.Count - 1);
        if (target == index) return;
        NavigationPages.Move(index, target);
        _store.SaveMainNavigationOrder(NavigationPages.Select(item => item.Key).Append("SettingsTab"));
        OnPropertyChanged(nameof(IsDefaultNavigationOrder));
        MainNavigationOrderChanged?.Invoke(this, EventArgs.Empty);
        NotifyChangedDefaults();
    }

    public bool ShowCommissioningTool
    {
        get => _showCommissioningTool;
        set
        {
            if (!SetField(ref _showCommissioningTool, value)) return;
            Save(() => _store.SaveShowCommissioningTool(value));
        }
    }

    public bool ShowRoutingPage
    {
        get => _showRoutingPage;
        set { if (SetField(ref _showRoutingPage, value)) Save(() => _store.SaveShowRoutingPage(value)); }
    }

    public bool ShowFunctionsPage
    {
        get => _showFunctionsPage;
        set { if (SetField(ref _showFunctionsPage, value)) Save(() => _store.SaveShowFunctionsPage(value)); }
    }

    public bool ShowVspPage
    {
        get => _showVspPage;
        set { if (SetField(ref _showVspPage, value)) Save(() => _store.SaveShowVspPage(value)); }
    }

    public bool ShowAziPage
    {
        get => _showAziPage;
        set { if (SetField(ref _showAziPage, value)) Save(() => _store.SaveShowAziPage(value)); }
    }

    public bool ShowThrustersPage
    {
        get => _showThrustersPage;
        set { if (SetField(ref _showThrustersPage, value)) Save(() => _store.SaveShowThrustersPage(value)); }
    }

    public bool ShowParametersPage
    {
        get => _showParametersPage;
        set { if (SetField(ref _showParametersPage, value)) Save(() => _store.SaveShowParametersPage(value)); }
    }

    public bool ShowHardwarePage
    {
        get => _showHardwarePage;
        set { if (SetField(ref _showHardwarePage, value)) Save(() => _store.SaveShowHardwarePage(value)); }
    }

    public void RestoreDefaultNavigation()
    {
        try
        {
            _store.RestoreDefaultNavigationVisibility();
            _store.RestoreDefaultMainNavigationOrder();
            ReloadNavigationOrder();
            MainNavigationOrderChanged?.Invoke(this, EventArgs.Empty);
            _showCommissioningTool = _store.LoadShowCommissioningTool();
            _dashboardEnabled = _store.LoadDashboardEnabled();
            _showRoutingPage = _store.LoadShowRoutingPage();
            _showFunctionsPage = _store.LoadShowFunctionsPage();
            _showVspPage = _store.LoadShowVspPage();
            _showAziPage = _store.LoadShowAziPage();
            _showThrustersPage = _store.LoadShowThrustersPage();
            _showDpPage = _store.LoadShowDpPage();
            _showParametersPage = _store.LoadShowParametersPage();
            _showHardwarePage = _store.LoadShowHardwarePage();
            foreach (var property in new[]
            {
                nameof(ShowCommissioningTool), nameof(DashboardEnabled), nameof(ShowRoutingPage),
                nameof(ShowFunctionsPage), nameof(ShowVspPage), nameof(ShowAziPage), nameof(ShowThrustersPage),
                nameof(ShowDpPage), nameof(ShowParametersPage), nameof(ShowHardwarePage)
            }) OnPropertyChanged(property);
            SaveStatus = UiLanguage.ResourceText("SettingsNavigationDefaultsRestored");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            SaveStatus = UiLanguage.Text("Could not save settings.");
        }
    }

    public bool ImuTrendsEnabled
    {
        get => _imuTrendsEnabled;
        set { if (SetField(ref _imuTrendsEnabled, value)) Save(() => _store.SaveImuTrendsEnabled(value)); }
    }

    public bool ShowUnavailableSerialPorts
    {
        get => _showUnavailableSerialPorts;
        set
        {
            if (!SetField(ref _showUnavailableSerialPorts, value)) return;
            Save(() => _store.SaveShowUnavailableSerialPorts(value));
        }
    }

    // Shared application preferences for Hardware -> RC Inputs -> Virtual RC.
    // Changing these in Settings also updates an already-open transmitter window.
    public int VirtualRcRateHz
    {
        get => _virtualRcRateHz;
        set
        {
            var rate = Math.Clamp(value, 2, 100);
            if (SetField(ref _virtualRcRateHz, rate)) Save(() => _store.SaveVirtualRcRateHz(rate));
        }
    }

    public IReadOnlyList<SettingChoice> VirtualRcSliderDefaultChoices =>
        [KeyChoice("1500", "VirtualRcSliderDefaultMiddle"), KeyChoice("1000", "VirtualRcSliderDefaultLow")];

    public SettingChoice SelectedVirtualRcSliderDefaultChoice
    {
        get => VirtualRcSliderDefaultChoices.First(choice => choice.Id == _virtualRcSliderDefaultUs.ToString());
        set
        {
            if (value is not null && int.TryParse(value.Id, out var pulse)) VirtualRcSliderDefaultUs = pulse;
        }
    }

    public int VirtualRcSliderDefaultUs
    {
        get => _virtualRcSliderDefaultUs;
        set
        {
            var pulse = ApplicationSettingsStore.NormalizeVirtualRcSliderDefaultUs(value);
            if (!SetField(ref _virtualRcSliderDefaultUs, pulse)) return;
            OnPropertyChanged(nameof(SelectedVirtualRcSliderDefaultChoice));
            Save(() => _store.SaveVirtualRcSliderDefaultUs(pulse));
        }
    }

    public bool VirtualRcRememberSliders
    {
        get => _virtualRcRememberSliders;
        set
        {
            if (_virtualRcRememberSliders == value) return;
            // Persist first: an open controller may save its current sliders when
            // the PropertyChanged event announces that remembering was enabled.
            Save(() => _store.SaveVirtualRcRememberSliders(value));
            SetField(ref _virtualRcRememberSliders, value);
        }
    }

    public bool VirtualRcSelfCenterSticks
    {
        get => _virtualRcSelfCenterSticks;
        set
        {
            if (SetField(ref _virtualRcSelfCenterSticks, value))
                Save(() => _store.SaveVirtualRcSelfCenterSticks(value));
        }
    }

    /// <summary>Allow an explicitly started RC override stream to continue while
    /// the Virtual RC window is behind another application or page.</summary>
    public bool VirtualRcContinueOnFocusLoss
    {
        get => _virtualRcContinueOnFocusLoss;
        set
        {
            if (SetField(ref _virtualRcContinueOnFocusLoss, value))
                Save(() => _store.SaveVirtualRcContinueOnFocusLoss(value));
        }
    }

    public IReadOnlyList<SettingChoice> VirtualRcJoystickSizeChoices =>
        [KeyChoice("Compact", "VirtualRcJoystickCompact"), KeyChoice("Precise", "VirtualRcJoystickPrecise")];

    public SettingChoice SelectedVirtualRcJoystickSizeChoice
    {
        get => VirtualRcJoystickSizeChoices.First(choice => choice.Id == _virtualRcJoystickSize);
        set { if (value is not null) VirtualRcJoystickSize = value.Id; }
    }

    public string VirtualRcJoystickSize
    {
        get => _virtualRcJoystickSize;
        set
        {
            var size = ApplicationSettingsStore.NormalizeVirtualRcJoystickSize(value);
            if (!SetField(ref _virtualRcJoystickSize, size)) return;
            OnPropertyChanged(nameof(SelectedVirtualRcJoystickSizeChoice));
            Save(() => _store.SaveVirtualRcJoystickSize(size));
        }
    }

    public IReadOnlyList<SettingChoice> VirtualRcJoystickShapeChoices =>
        [KeyChoice("Circle", "VirtualRcJoystickCircle"), KeyChoice("Square", "VirtualRcJoystickSquare")];

    public SettingChoice SelectedVirtualRcJoystickShapeChoice
    {
        get => VirtualRcJoystickShapeChoices.First(choice => choice.Id == _virtualRcJoystickShape);
        set { if (value is not null) VirtualRcJoystickShape = value.Id; }
    }

    public string VirtualRcJoystickShape
    {
        get => _virtualRcJoystickShape;
        set
        {
            var shape = ApplicationSettingsStore.NormalizeVirtualRcJoystickShape(value);
            if (!SetField(ref _virtualRcJoystickShape, shape)) return;
            OnPropertyChanged(nameof(SelectedVirtualRcJoystickShapeChoice));
            Save(() => _store.SaveVirtualRcJoystickShape(shape));
        }
    }

    public IReadOnlyList<SettingChoice> SignalDisplayModeChoices =>
        [Choice(SignalValueFormatter.Microseconds, "Microseconds"),
         Choice(SignalValueFormatter.Normalized, "Normalized (1500 = 0)")];

    public SettingChoice SelectedSignalDisplayModeChoice
    {
        get => SignalDisplayModeChoices.First(choice => choice.Id == _signalDisplayMode);
        set { if (value is not null) SignalDisplayMode = value.Id; }
    }

    public string SignalDisplayMode
    {
        get => _signalDisplayMode;
        set
        {
            var normalized = SignalValueFormatter.NormalizeMode(value);
            if (!SetField(ref _signalDisplayMode, normalized)) return;
            OnPropertyChanged(nameof(SelectedSignalDisplayModeChoice));
            Save(() => _store.SaveSignalDisplayMode(normalized));
        }
    }

    public bool PoorLinkToleranceEnabled
    {
        get => _poorLinkToleranceEnabled;
        set
        {
            if (!SetField(ref _poorLinkToleranceEnabled, value)) return;
            Save(() => _store.SavePoorLinkToleranceEnabled(value));
        }
    }

    public bool ChangesHistoryEnabled
    {
        get => _changesHistoryEnabled;
        set
        {
            if (!SetField(ref _changesHistoryEnabled, value)) return;
            OnPropertyChanged(nameof(HistoryDisabled));
            OnPropertyChanged(nameof(HasSettingsSearchResults));
            OnPropertyChanged(nameof(HasNoSettingsSearchResults));
            Save(() => _store.SaveChangesHistoryEnabled(value));
        }
    }

    public string ThemeMode
    {
        get => _themeMode;
        set
        {
            var normalized = value is "System" or "Light" or "Dark" or "MFD" ? value : "Light";
            if (!SetField(ref _themeMode, normalized)) return;
            OnPropertyChanged(nameof(SelectedThemeModeChoice));
            OnPropertyChanged(nameof(SelectedConnectionBarPositionChoice));
            ApplyTheme(normalized);
            OnPropertyChanged(nameof(IsMfd));
            OnPropertyChanged(nameof(IsStandardTheme));
            OnPropertyChanged(nameof(ConnectionBarPosition));
            OnPropertyChanged(nameof(SelectedConnectionBarPositionChoice));
            OnPropertyChanged(nameof(IsConnectionBarAtop));
            OnPropertyChanged(nameof(IsConnectionBarAtBottom));
            OnPropertyChanged(nameof(IsConnectionBarInSettings));
            OnPropertyChanged(nameof(IsDpAvailable));
            Save(() => _store.SaveThemeMode(normalized));
        }
    }

    public string SaveStatus
    {
        get => _saveStatus;
        private set => SetField(ref _saveStatus, value);
    }

    public void ReportSettingsStatus(string message)
    {
        SaveStatus = UiLanguage.Text(message);
    }

    public void ReloadParameterColumnSettings()
    {
        var selectedKey = SelectedParameterColumn?.Key;
        var layout = _store.LoadGridLayout(ParameterTableLayoutDefaults.GridKey);
        var orderedDefinitions = ParameterTableLayoutDefaults.Columns
            .Select((definition, defaultIndex) => new { definition, defaultIndex })
            .OrderBy(entry => layout.Columns.TryGetValue(entry.definition.Key, out var saved) && saved.DisplayIndex >= 0
                ? saved.DisplayIndex
                : entry.defaultIndex)
            .Select(entry => entry.definition)
            .ToArray();

        _suppressParameterColumnSave = true;
        try
        {
            foreach (var item in ParameterColumns) item.PropertyChanged -= ParameterColumnOnPropertyChanged;
            ParameterColumns.Clear();
            foreach (var definition in orderedDefinitions)
            {
                var visible = !layout.Columns.TryGetValue(definition.Key, out var saved) || saved.IsVisible;
                var item = new ParameterColumnSettingsItem(definition, visible);
                item.PropertyChanged += ParameterColumnOnPropertyChanged;
                ParameterColumns.Add(item);
            }
        }
        finally
        {
            _suppressParameterColumnSave = false;
        }
        SelectedParameterColumn = ParameterColumns.FirstOrDefault(item => string.Equals(item.Key, selectedKey, StringComparison.Ordinal))
                                  ?? ParameterColumns.FirstOrDefault();
        OnPropertyChanged(nameof(ParameterColumns));
        NotifyChangedDefaults();
    }

    private void ParameterColumnOnPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (_suppressParameterColumnSave || e.PropertyName != nameof(ParameterColumnSettingsItem.IsVisible)) return;
        SaveParameterTableLayout();
    }

    public void MoveSelectedParameterColumn(int direction)
    {
        if (SelectedParameterColumn is { } item) MoveParameterColumn(item, direction);
    }

    public void MoveParameterColumn(ParameterColumnSettingsItem item, int direction)
    {
        var oldIndex = ParameterColumns.IndexOf(item);
        if (oldIndex < 0) return;
        var newIndex = Math.Clamp(oldIndex + Math.Sign(direction), 0, ParameterColumns.Count - 1);
        if (oldIndex == newIndex) return;
        ParameterColumns.Move(oldIndex, newIndex);
        SaveParameterTableLayout();
    }

    public void ShowAllParameterColumns()
    {
        _suppressParameterColumnSave = true;
        try
        {
            foreach (var item in ParameterColumns) item.IsVisible = true;
        }
        finally { _suppressParameterColumnSave = false; }
        SaveParameterTableLayout();
    }

    public void ResetParameterColumnOrder()
    {
        var selectedKey = SelectedParameterColumn?.Key;
        var visibility = ParameterColumns.ToDictionary(item => item.Key, item => item.IsVisible, StringComparer.Ordinal);
        _suppressParameterColumnSave = true;
        try
        {
            foreach (var item in ParameterColumns) item.PropertyChanged -= ParameterColumnOnPropertyChanged;
            ParameterColumns.Clear();
            foreach (var definition in ParameterTableLayoutDefaults.Columns)
            {
                var item = new ParameterColumnSettingsItem(definition, !visibility.TryGetValue(definition.Key, out var shown) || shown);
                item.PropertyChanged += ParameterColumnOnPropertyChanged;
                ParameterColumns.Add(item);
            }
        }
        finally { _suppressParameterColumnSave = false; }
        SelectedParameterColumn = ParameterColumns.FirstOrDefault(item => string.Equals(item.Key, selectedKey, StringComparison.Ordinal))
                                  ?? ParameterColumns.FirstOrDefault();
        SaveParameterTableLayout();
    }

    public void ResetParameterColumnWidths()
    {
        SaveParameterTableLayout(resetWidths: true);
    }

    public void ResetParameterTableLayout()
    {
        try
        {
            _store.ResetGridLayout(ParameterTableLayoutDefaults.GridKey);
            ReloadParameterColumnSettings();
            SaveStatus = UiLanguage.ResourceText("ParameterLayoutResetDone");
            ParameterTableLayoutChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            SaveStatus = UiLanguage.Text("Could not save settings.");
        }
    }

    private void SaveParameterTableLayout(bool resetWidths = false)
    {
        try
        {
            var existing = _store.LoadGridLayout(ParameterTableLayoutDefaults.GridKey);
            var layout = new ApplicationSettingsStore.StoredGridLayout
            {
                SortColumn = existing.SortColumn,
                SortDirection = existing.SortDirection
            };
            for (var index = 0; index < ParameterColumns.Count; index++)
            {
                var item = ParameterColumns[index];
                var definition = item.Definition;
                var width = !resetWidths && existing.Columns.TryGetValue(item.Key, out var saved) &&
                            double.IsFinite(saved.Width) && saved.Width >= 35
                    ? saved.Width
                    : definition.DefaultWidth;
                layout.Columns[item.Key] = new ApplicationSettingsStore.StoredGridColumn
                {
                    Width = width,
                    DisplayIndex = index,
                    IsVisible = item.IsVisible
                };
            }
            _store.SaveGridLayout(ParameterTableLayoutDefaults.GridKey, layout);
            SaveStatus = UiLanguage.Text("Saved.");
            ParameterTableLayoutChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            SaveStatus = UiLanguage.Text("Could not save settings.");
        }
    }

    public void ResetUiLayout()
    {
        Save(() =>
        {
            _store.ResetUiLayout();
            ReloadDashboardLayouts();
            UiLayoutReset?.Invoke(this, EventArgs.Empty);
        }, "Layout reset. Restart or reopen views to restore defaults.");
    }

    public static void ApplyTheme(string mode)
    {
        if (Application.Current is not { } app) return;
        app.RequestedThemeVariant = mode switch
        {
            "Dark" => ThemeVariant.Dark,
            "MFD" => MfdAppearance.Variant,
            "System" => ThemeVariant.Default,
            _ => ThemeVariant.Light
        };
    }

    private void Save(Action action, string success = "Saved.", [CallerMemberName] string? propertyName = null)
    {
        try
        {
            action();
            SaveStatus = UiLanguage.Text(success);
            if (SettingsSearchIndex.TargetForProperty(propertyName) is { } target)
            {
                // The preference write succeeded. History is a convenience only:
                // its own storage failure must not turn a successful edit into an error.
                _recentSettingTargets.Remove(target);
                _recentSettingTargets.Insert(0, target);
                if (_recentSettingTargets.Count > 8) _recentSettingTargets.RemoveAt(8);
                try { _store.RecordRecentlyChangedSetting(target); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
                OnPropertyChanged(nameof(SearchResults));
                OnPropertyChanged(nameof(HasSearchSuggestions));
            }
            NotifyChangedDefaults();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            SaveStatus = UiLanguage.Text("Could not save settings.");
        }
    }
}
