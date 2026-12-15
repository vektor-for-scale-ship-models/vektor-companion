using System.Text.Json;
using Vektor.Desktop.Models;

namespace Vektor.Desktop.Services;

public sealed class ApplicationSettingsStore
{
    private static bool UsesMfdAppearanceDefaults => OperatingSystem.IsAndroid() || OperatingSystem.IsBrowser();
    private static string DefaultStandardThemeMode => UsesMfdAppearanceDefaults ? "Light" : "Dark";
    private readonly string _filePath;
    private static readonly object FileGate = new();
    private static readonly TimeSpan SaveDebounce = TimeSpan.FromMilliseconds(300);
    private static Timer? PendingWriteTimer;
    private static string? PendingWriteJson;
    private static string? PendingWritePath;

    // Initialized by the browser host before App.OnFrameworkInitializationCompleted.
    // A browser has no durable local filesystem, so persist app preferences in localStorage.
    public static Func<string?>? BrowserSettingsRead { get; set; }
    public static Action<string>? BrowserSettingsWrite { get; set; }


    public ApplicationSettingsStore()
    {
        var appData = Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData,
            Environment.SpecialFolderOption.Create);
        _filePath = Path.Combine(appData, "Vektor2", "settings.json");
    }

    /// <summary>Broadcast after committed vessel artwork/marker changes so every live preview updates.</summary>
    public static event Action? VesselLayoutsChanged;

    public VesselLayoutProfile LoadVesselLayout(int configuration)
    {
        configuration = configuration is >= 1 and <= 3 ? configuration : 2;
        var saved = Load().VesselLayouts;
        return VesselLayoutProfile.Sanitize(saved is not null && saved.TryGetValue(configuration, out var value) ? value : null, configuration);
    }

    public void SaveVesselLayouts(IReadOnlyDictionary<int, VesselLayoutProfile> layouts)
    {
        if (OperatingSystem.IsBrowser()) return;
        Update(settings =>
        {
            settings.VesselLayouts ??= new();
            foreach (var pair in layouts)
                if (pair.Key is >= 1 and <= 3)
                    settings.VesselLayouts[pair.Key] = VesselLayoutProfile.Sanitize(pair.Value, pair.Key);
        });
        VesselLayoutsChanged?.Invoke();
    }

    public sealed class OmniPresentationSettings
    {
        public int Kind {get;set;}
        public double Length {get;set;}=1.6;
        public double Beam {get;set;}=1;
        public bool Axes {get;set;}=true;
        public bool Arms {get;set;}=true;
        public double PreviewHeight {get;set;}=208;
    }
    public OmniPresentationSettings LoadOmniPresentation()
    {
        var p=Load().OmniPresentation??new();
        p.Kind=p.Kind==1?1:0;
        p.Length=double.IsFinite(p.Length)?Math.Clamp(p.Length,.1,10000):1.6;
        p.Beam=double.IsFinite(p.Beam)?Math.Clamp(p.Beam,.1,10000):1;
        p.PreviewHeight=double.IsFinite(p.PreviewHeight)?Math.Clamp(p.PreviewHeight,208,1000):208;
        return p;
    }
    public static event Action? OmniPresentationChanged;
    public void SaveOmniPresentation(OmniPresentationSettings value)
    { Update(s=>s.OmniPresentation=value);OmniPresentationChanged?.Invoke(); }
    internal Dictionary<string,double> LoadOmniOfflineDraft()
    {
        var saved=Load().OmniOfflineDraft;
        return saved is not null && Vektor.Desktop.ViewModels.OmniGeometry.Valid(saved) ? new(saved) : Vektor.Desktop.ViewModels.OmniGeometry.Barge();
    }
    internal void SaveOmniOfflineDraft(Dictionary<string,double> values)
    { Update(s=>s.OmniOfflineDraft=new(values));OmniPresentationChanged?.Invoke(); }

    // Draft function definitions belong to the desktop until a firmware function engine exists.
    public string LoadFunctionGraphMode() => Load().FunctionGraphMode == "Separate" ? "Separate" : "Combined";
    public void SaveFunctionGraphMode(string mode) => Update(s => s.FunctionGraphMode = mode == "Separate" ? "Separate" : "Combined");

    internal SequencerDocument? LoadSequencerWorkspace()
    {
        var workspace = Load().SequencerWorkspace;
        return workspace?.Lanes?.Count == SequencerCapabilities.Expanded.LaneCount ? workspace : null;
    }

    internal void SaveSequencerWorkspace(SequencerDocument workspace) => Update(s => s.SequencerWorkspace = workspace);

    internal ushort NextSequencerOperationToken()
    {
        ushort next = 1;
        Update(s => { next = (ushort)((s.SequencerOperationToken + 1) & 65535); if (next == 0) next = 1; s.SequencerOperationToken = next; });
        return next;
    }

    public static string NormalizeFunctionProfile(string? name) =>
        name is "Vessel A" or "Vessel B" or "Vessel C" ? name : "Default";
    public string LoadFunctionProfile() => NormalizeFunctionProfile(Load().FunctionProfile);
    public void SaveFunctionProfile(string name) =>
        Update(s => s.FunctionProfile = NormalizeFunctionProfile(name));

    /// <summary>Retire the UI profile picker without discarding the user's active draft.
    /// Other legacy profiles remain in the settings file as a recoverable backup.</summary>
    public void MigrateActiveFunctionProfileToDefault()
    {
        if (LoadFunctionProfile() == "Default") return;
        Update(settings =>
        {
            var oldProfile = NormalizeFunctionProfile(settings.FunctionProfile);
            if (oldProfile == "Default") return;
            if (settings.FunctionDraftProfiles is not null &&
                settings.FunctionDraftProfiles.TryGetValue(oldProfile, out var drafts) && drafts.Count > 0)
                settings.FunctionDrafts = drafts.Select(slot => new StoredFunctionSlot
                {
                    Number = slot.Number, Enabled = slot.Enabled, Action = slot.Action,
                    CustomName = slot.CustomName, Mode = slot.Mode, Low = slot.Low,
                    High = slot.High, Source = slot.Source
                }).ToList();
            settings.FunctionProfile = "Default";
        });
    }

    public IReadOnlyList<StoredFunctionSlot> LoadFunctionDrafts(string? profile = null)
    {
        var settings = Load();
        var name = NormalizeFunctionProfile(profile ?? settings.FunctionProfile);
        var slots = name == "Default" ? settings.FunctionDrafts :
            settings.FunctionDraftProfiles?.GetValueOrDefault(name);
        return (slots ?? []).Where(x => x.Number is >= 1 and <= 10)
            .GroupBy(x => x.Number).Select(g => g.Last()).ToArray();
    }

    public void SaveFunctionDraft(StoredFunctionSlot slot, string? profile = null) => Update(s =>
    {
        var name = NormalizeFunctionProfile(profile ?? s.FunctionProfile);
        s.FunctionDrafts ??= [];
        s.FunctionDraftProfiles ??= new(StringComparer.Ordinal);
        if (name != "Default" && !s.FunctionDraftProfiles.ContainsKey(name)) s.FunctionDraftProfiles[name] = [];
        var target = name == "Default" ? s.FunctionDrafts : s.FunctionDraftProfiles[name];
        target.RemoveAll(old => old.Number == slot.Number);
        target.Add(new StoredFunctionSlot
        {
            Number = slot.Number, Enabled = slot.Enabled, Action = slot.Action,
            CustomName = slot.CustomName, Mode = slot.Mode, Low = slot.Low,
            High = slot.High, Source = slot.Source
        });
    });

    public sealed class StoredFunctionSlot
    {
        public int Number { get; set; }
        public bool Enabled { get; set; }
        public string Action { get; set; } = "None";
        public string CustomName { get; set; } = "";
        public string Mode { get; set; } = "Level";
        public int Low { get; set; } = 1700;
        public int High { get; set; } = 2000;
        public string Source { get; set; } = "";
    }

    // Compact, purely local Settings shortcuts; no vehicle configuration is involved.
    public IReadOnlyList<string> LoadFavoriteSettingTargets() =>
        (Load().FavoriteSettingTargets ?? []).Distinct(StringComparer.Ordinal).Take(24).ToArray();
    public IReadOnlyList<string> LoadRecentSettingTargets() =>
        (Load().RecentSettingTargets ?? []).Distinct(StringComparer.Ordinal).Take(8).ToArray();
    public void SetFavoriteSettingTarget(string target, bool favorite) => Update(s =>
    {
        s.FavoriteSettingTargets ??= [];
        s.FavoriteSettingTargets.RemoveAll(x => x == target);
        if (favorite) s.FavoriteSettingTargets.Insert(0, target);
        if (s.FavoriteSettingTargets.Count > 24) s.FavoriteSettingTargets.RemoveRange(24, s.FavoriteSettingTargets.Count - 24);
    });
    public void RecordRecentlyChangedSetting(string target) => Update(s =>
    {
        s.RecentSettingTargets ??= [];
        s.RecentSettingTargets.RemoveAll(x => x == target);
        s.RecentSettingTargets.Insert(0, target);
        if (s.RecentSettingTargets.Count > 8) s.RecentSettingTargets.RemoveRange(8, s.RecentSettingTargets.Count - 8);
    });

    // Preferences used by all modeless monitor windows.  Coordinates are pixels,
    // and are validated again against the active display before restoring.
    public bool LoadRememberFloatingWindows() => Load().RememberFloatingWindows;
    public void SaveRememberFloatingWindows(bool enabled) => Update(s => s.RememberFloatingWindows = enabled);
    public bool LoadShowSpecialistHeaders() => Load().ShowSpecialistHeaders;
    public void SaveShowSpecialistHeaders(bool enabled) => Update(s => s.ShowSpecialistHeaders = enabled);
    public bool LoadCompactPageHeaders() => Load().CompactPageHeaders;
    public void SaveCompactPageHeaders(bool enabled) => Update(s => s.CompactPageHeaders = enabled);
    public bool LoadShowParameterHoverHints() => Load().ShowParameterHoverHints;
    public void SaveShowParameterHoverHints(bool enabled) => Update(s => s.ShowParameterHoverHints = enabled);
    public bool LoadShowContextHelp() => Load().ShowContextHelp;
    public void SaveShowContextHelp(bool enabled) => Update(s => s.ShowContextHelp = enabled);
    public bool LoadIntroTourDismissed() => Load().IntroTourDismissed;
    public void SaveIntroTourDismissed()
    {
        Update(s => s.IntroTourDismissed = true);
        FlushPendingWrites();
    }

    public StoredWindowPlacement? LoadWindowPlacement(string key)
    {
        var all = Load().WindowPlacements;
        return all is not null && all.TryGetValue(key, out var value) &&
               double.IsFinite(value.Width) && double.IsFinite(value.Height) &&
               value.Width is >= 400 and <= 3840 && value.Height is >= 300 and <= 2160
            ? value : null;
    }
    public void SaveWindowPlacement(string key, StoredWindowPlacement placement) => Update(s =>
    {
        s.WindowPlacements ??= new(StringComparer.Ordinal);
        s.WindowPlacements[key] = placement;
    });

    public sealed class StoredWindowPlacement
    {
        public double Width { get; set; }
        public double Height { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public bool HasPosition { get; set; }
        public bool Maximized { get; set; }
    }

    // Local virtual transmitter preferences. Never implicitly start RC output on restore.
    public int LoadVirtualRcRateHz() => Math.Clamp(Load().VirtualRcRateHz, 2, 100);
    public void SaveVirtualRcRateHz(int hz) => Update(settings => settings.VirtualRcRateHz = Math.Clamp(hz, 2, 100));

    // Default for new analog sliders and their unobtrusive reset buttons.
    // Existing saved slider positions take priority while remembering is enabled.
    public static int NormalizeVirtualRcSliderDefaultUs(int value) => value == 1000 ? 1000 : 1500;
    public int LoadVirtualRcSliderDefaultUs() => NormalizeVirtualRcSliderDefaultUs(Load().VirtualRcSliderDefaultUs);
    public void SaveVirtualRcSliderDefaultUs(int value) =>
        Update(settings => settings.VirtualRcSliderDefaultUs = NormalizeVirtualRcSliderDefaultUs(value));

    public bool LoadVirtualRcRememberSliders() => Load().VirtualRcRememberSliders;
    public void SaveVirtualRcRememberSliders(bool remember) => Update(settings =>
    {
        settings.VirtualRcRememberSliders = remember;
        if (!remember) settings.VirtualRcSliderValues = Enumerable.Repeat(NormalizeVirtualRcSliderDefaultUs(settings.VirtualRcSliderDefaultUs), 4).ToArray();
    });

    // Opt-in background override: focus loss normally stops transmission.
    // Window close, manual Stop, and vehicle disconnect still stop it.
    public bool LoadVirtualRcContinueOnFocusLoss() => Load().VirtualRcContinueOnFocusLoss;
    public void SaveVirtualRcContinueOnFocusLoss(bool continueSending) =>
        Update(settings => settings.VirtualRcContinueOnFocusLoss = continueSending);

    public bool LoadVirtualRcSelfCenterSticks() => Load().VirtualRcSelfCenterSticks;
    public void SaveVirtualRcSelfCenterSticks(bool center) => Update(settings => settings.VirtualRcSelfCenterSticks = center);

    public static string NormalizeVirtualRcJoystickSize(string? size) => size == "Precise" ? "Precise" : "Compact";
    public string LoadVirtualRcJoystickSize() => NormalizeVirtualRcJoystickSize(Load().VirtualRcJoystickSize);
    public void SaveVirtualRcJoystickSize(string size) =>
        Update(settings => settings.VirtualRcJoystickSize = NormalizeVirtualRcJoystickSize(size));

    public static string NormalizeVirtualRcJoystickShape(string? shape) =>
        shape == "Square" ? "Square" : "Circle";
    public string LoadVirtualRcJoystickShape() => NormalizeVirtualRcJoystickShape(Load().VirtualRcJoystickShape);
    public void SaveVirtualRcJoystickShape(string shape) =>
        Update(settings => settings.VirtualRcJoystickShape = NormalizeVirtualRcJoystickShape(shape));

    public int[] LoadVirtualRcSliderValues()
    {
        var settings = Load();
        return settings.VirtualRcRememberSliders ? NormalizeVirtualRcSliderValues(settings.VirtualRcSliderValues)
                                              : Enumerable.Repeat(NormalizeVirtualRcSliderDefaultUs(settings.VirtualRcSliderDefaultUs), 4).ToArray();
    }

    public void SaveVirtualRcSliderValues(IReadOnlyList<int> values) => Update(settings =>
    {
        if (settings.VirtualRcRememberSliders)
            settings.VirtualRcSliderValues = NormalizeVirtualRcSliderValues(values);
    });

    private static int[] NormalizeVirtualRcSliderValues(IReadOnlyList<int>? values) =>
        values is { Count: 4 } ? values.Select(value => Math.Clamp(value, 1000, 2000)).ToArray()
                               : [1500, 1500, 1500, 1500];

    public int LoadForceScalePercent() => Math.Clamp(Load().ForceScalePercent, 0, 300);

    public void SaveForceScalePercent(int percent) => Update(settings =>
        settings.ForceScalePercent = Math.Clamp(percent, 0, 300));

    // Miniature-only force stroke scaling. These do not resize the installation
    // markers or change the large VSP's individual force vectors.
    public int LoadPreviewForceVectorLengthPercent() =>
        Math.Clamp(Load().PreviewForceVectorLengthPercent, 100, 400);

    public void SavePreviewForceVectorLengthPercent(int percent) => Update(settings =>
        settings.PreviewForceVectorLengthPercent = Math.Clamp(percent, 100, 400));

    public int LoadPreviewForceVectorThicknessPercent() =>
        Math.Clamp(Load().PreviewForceVectorThicknessPercent, 100, 400);

    public void SavePreviewForceVectorThicknessPercent(int percent) => Update(settings =>
        settings.PreviewForceVectorThicknessPercent = Math.Clamp(percent, 100, 400));

    public bool LoadShowResultantForce() => Load().ShowResultantForce;

    public void SaveShowResultantForce(bool enabled) =>
        Update(settings => settings.ShowResultantForce = enabled);

    public bool LoadShowMappedThrust() => Load().ShowMappedThrust;

    public void SaveShowMappedThrust(bool enabled) =>
        Update(settings => settings.ShowMappedThrust = enabled);

    public string LoadThrustReadoutColor() => NormalizeThrustReadoutColor(Load().ThrustReadoutColor);

    public void SaveThrustReadoutColor(string color) =>
        Update(settings => settings.ThrustReadoutColor = NormalizeThrustReadoutColor(color));

    private static string NormalizeThrustReadoutColor(string? color) =>
        color == "Accent" ? "Accent" : "Violet";

    public bool LoadAftBowThrusterInstalled() => Load().AftBowThrusterInstalled;

    public void SaveAftBowThrusterInstalled(bool installed) => Update(settings =>
        settings.AftBowThrusterInstalled = installed);

    public string LoadUiDensity() => UiDensityAppearance.Normalize(Load().UiDensity);

    public void SaveUiDensity(string density) => Update(settings =>
        settings.UiDensity = UiDensityAppearance.Normalize(density));

    public bool LoadDetailedStatusBar() => Load().DetailedStatusBar;
    public bool LoadToastNotificationsEnabled() => LoadToastNotificationLevel() != "Off";
    public void SaveToastNotificationsEnabled(bool enabled) => SaveToastNotificationLevel(enabled ? "All" : "Off");

    public string LoadToastNotificationLevel()
    {
        var settings = Load();
        if (settings.ToastNotificationLevel is "Off" or "Important only" or "All")
            return settings.ToastNotificationLevel;
        return settings.ToastNotificationsEnabled ? "All" : "Off";
    }

    public void SaveToastNotificationLevel(string level) => Update(settings =>
    {
        var normalized = level is "Important only" or "All" ? level : "Off";
        settings.ToastNotificationLevel = normalized;
        settings.ToastNotificationsEnabled = normalized != "Off";
    });

    public bool LoadPersistImportantNotifications() => Load().PersistImportantNotifications;
    public void SavePersistImportantNotifications(bool enabled) => Update(settings => settings.PersistImportantNotifications = enabled);

    public int LoadNotificationDurationSeconds() => NormalizeNotificationDurationSeconds(Load().NotificationDurationSeconds);
    public void SaveNotificationDurationSeconds(int seconds) => Update(settings => settings.NotificationDurationSeconds = NormalizeNotificationDurationSeconds(seconds));
    private static int NormalizeNotificationDurationSeconds(int seconds) => seconds is 3 or 5 or 8 or 10 ? seconds : 5;

    public string LoadNotificationPosition() => NormalizeNotificationPosition(Load().NotificationPosition);
    public void SaveNotificationPosition(string position) => Update(settings => settings.NotificationPosition = NormalizeNotificationPosition(position));
    private static string NormalizeNotificationPosition(string? position) => position is "TopLeft" or "BottomLeft" or "BottomRight" ? position : "TopRight";

    public bool LoadRememberLastConnection() => Load().RememberLastConnection;
    public void SaveRememberLastConnection(bool enabled) => Update(settings => settings.RememberLastConnection = enabled);
    public bool LoadAutoReconnect() => Load().AutoReconnect;
    public void SaveAutoReconnect(bool enabled) => Update(settings => settings.AutoReconnect = enabled);
    public string LoadLastConnectionEndpoint() => string.IsNullOrWhiteSpace(Load().LastConnectionEndpoint) ? "udp:14550" : Load().LastConnectionEndpoint.Trim();
    public int LoadLastConnectionBaud() => NormalizeConnectionBaud(Load().LastConnectionBaud);
    public void SaveLastConnection(string endpoint, int baud) => Update(settings =>
    {
        if (!settings.RememberLastConnection) return;
        settings.LastConnectionEndpoint = string.IsNullOrWhiteSpace(endpoint) ? "udp:14550" : endpoint.Trim();
        settings.LastConnectionBaud = NormalizeConnectionBaud(baud);
    });
    private static int NormalizeConnectionBaud(int baud) => baud is 38400 or 57600 or 115200 or 921600 ? baud : 115200;

    public bool LoadWarnBeforeExit() => Load().WarnBeforeExit;
    public void SaveWarnBeforeExit(bool enabled) => Update(settings => settings.WarnBeforeExit = enabled);

    public string LoadUiFontFamilyMode() => NormalizeUiFontFamilyMode(Load().UiFontFamilyMode);
    public void SaveUiFontFamilyMode(string mode) => Update(settings => settings.UiFontFamilyMode = NormalizeUiFontFamilyMode(mode));
    private static string NormalizeUiFontFamilyMode(string? mode) => mode == "Monospace" ? "Monospace" : "System";

    public bool LoadRememberMainWindow() => Load().RememberMainWindow;
    public void SaveRememberMainWindow(bool enabled) => Update(settings => settings.RememberMainWindow = enabled);
    public bool LoadStartFullscreen() => Load().StartFullscreen;
    public void SaveStartFullscreen(bool enabled) => Update(settings => settings.StartFullscreen = enabled);

    private static readonly string[] DefaultMainNavigationOrder =
    [
        "StartTab", "DashboardTab", "RoutingTab", "FunctionsTab", "SequencerTab", "PropulsionTab",
        "DpTab", "ParametersTab", "HardwareTab", "SettingsTab"
    ];

    public IReadOnlyList<string> LoadMainNavigationOrder()
    {
        var stored = Load().MainNavigationOrder ?? [];
        var result = stored.Where(key => DefaultMainNavigationOrder.Contains(key, StringComparer.Ordinal) && key != "SettingsTab")
            .Distinct(StringComparer.Ordinal).ToList();
        foreach (var key in DefaultMainNavigationOrder)
        {
            if (key == "SettingsTab" || result.Contains(key, StringComparer.Ordinal)) continue;
            var functions = result.IndexOf("FunctionsTab");
            if (key == "SequencerTab" && functions >= 0) result.Insert(functions + 1, key);
            else result.Add(key);
        }
        result.Add("SettingsTab");
        return result;
    }

    public void SaveMainNavigationOrder(IEnumerable<string> keys) => Update(settings =>
    {
        var result = keys.Where(key => DefaultMainNavigationOrder.Contains(key, StringComparer.Ordinal) && key != "SettingsTab")
            .Distinct(StringComparer.Ordinal).ToList();
        foreach (var key in DefaultMainNavigationOrder)
            if (key != "SettingsTab" && !result.Contains(key, StringComparer.Ordinal)) result.Add(key);
        result.Add("SettingsTab");
        settings.MainNavigationOrder = result;
    });

    public void RestoreDefaultMainNavigationOrder() => Update(settings => settings.MainNavigationOrder = DefaultMainNavigationOrder.ToList());

    public int LoadUiTextScalePercent() => NormalizeUiTextScalePercent(Load().UiTextScalePercent);
    public void SaveUiTextScalePercent(int percent) => Update(settings => settings.UiTextScalePercent = NormalizeUiTextScalePercent(percent));
    private static int NormalizeUiTextScalePercent(int percent) => percent is 90 or 110 or 125 ? percent : 100;

    public string LoadStandardSidebarSize() => NormalizeStandardSidebarSize(Load().StandardSidebarSize);
    public void SaveStandardSidebarSize(string size) => Update(settings => settings.StandardSidebarSize = NormalizeStandardSidebarSize(size));
    private static string NormalizeStandardSidebarSize(string? size) => size is "Compact" or "Wide" ? size : "Normal";

    public string LoadSettingsOutlineMode() => NormalizeSettingsOutlineMode(Load().SettingsOutlineMode);
    public void SaveSettingsOutlineMode(string mode) => Update(settings => settings.SettingsOutlineMode = NormalizeSettingsOutlineMode(mode));
    private static string NormalizeSettingsOutlineMode(string? mode) => mode is "Show" or "Hide" ? mode : "Auto";

    public bool LoadShowChangedOnlyControl() => Load().ShowChangedOnlyControl;
    public void SaveShowChangedOnlyControl(bool enabled) => Update(settings => settings.ShowChangedOnlyControl = enabled);

    public string LoadKeepDisplayAwakeMode() => NormalizeKeepDisplayAwakeMode(Load().KeepDisplayAwakeMode);
    public void SaveKeepDisplayAwakeMode(string mode) => Update(settings => settings.KeepDisplayAwakeMode = NormalizeKeepDisplayAwakeMode(mode));
    private static string NormalizeKeepDisplayAwakeMode(string? mode) => mode is "Connected" or "Always" ? mode : "Off";

    public bool LoadShowConfigurationLock() => Load().ShowConfigurationLock;
    public void SaveShowConfigurationLock(bool enabled) => Update(settings =>
    {
        settings.ShowConfigurationLock = enabled;
        if (!enabled) settings.StartWithConfigurationLocked = false;
    });

    public bool LoadStartWithConfigurationLocked()
    {
        var settings = Load();
        return settings.ShowConfigurationLock && settings.StartWithConfigurationLocked;
    }
    public void SaveStartWithConfigurationLocked(bool enabled) => Update(settings => settings.StartWithConfigurationLocked = settings.ShowConfigurationLock && enabled);

    public string LoadStartupPage() => NormalizeStartupPage(Load().StartupPage);
    public void SaveStartupPage(string page) => Update(settings => settings.StartupPage = NormalizeStartupPage(page));
    private static string NormalizeStartupPage(string? page) => page is
        "StartTab" or "DashboardTab" or "RoutingTab" or "FunctionsTab" or "SequencerTab" or "VspTab" or "ThrustersTab" or "PropulsionTab" or
        "DpTab" or "ParametersTab" or "HardwareTab" or "SettingsTab" ? page : "LastUsed";

    public bool LoadStatusShowConnection()
    {
        var s = Load();
        return s.StatusShowConnection ?? true;
    }
    public void SaveStatusShowConnection(bool value) => Update(s => s.StatusShowConnection = value);
    public bool LoadStatusShowPacketRate()
    {
        var s = Load();
        return s.StatusShowPacketRate ?? true;
    }
    public void SaveStatusShowPacketRate(bool value) => Update(s => s.StatusShowPacketRate = value);
    public bool LoadStatusShowHeartbeat()
    {
        var s = Load();
        return s.StatusShowHeartbeat ?? s.DetailedStatusBar;
    }
    public void SaveStatusShowHeartbeat(bool value) => Update(s => s.StatusShowHeartbeat = value);
    public bool LoadStatusShowProtocol()
    {
        var s = Load();
        return s.StatusShowProtocol ?? s.DetailedStatusBar;
    }
    public void SaveStatusShowProtocol(bool value) => Update(s => s.StatusShowProtocol = value);
    public bool LoadStatusShowSystem()
    {
        var s = Load();
        return s.StatusShowSystem ?? s.DetailedStatusBar;
    }
    public void SaveStatusShowSystem(bool value) => Update(s => s.StatusShowSystem = value);
    public bool LoadStatusShowParameters()
    {
        var s = Load();
        return s.StatusShowParameters ?? s.DetailedStatusBar;
    }
    public void SaveStatusShowParameters(bool value) => Update(s => s.StatusShowParameters = value);
    public bool LoadStatusShowShortcuts()
    {
        var s = Load();
        return s.StatusShowShortcuts ?? true;
    }
    public void SaveStatusShowShortcuts(bool value) => Update(s => s.StatusShowShortcuts = value);

    public string LoadRouterTelemetryDisplayMode()
    {
        var value = Load().RouterTelemetryDisplayMode;
        return value is "Bar" or "Value" or "Bar + Value" ? value : "Off";
    }

    public void SaveRouterTelemetryDisplayMode(string mode) => Update(settings =>
        settings.RouterTelemetryDisplayMode = mode is "Bar" or "Value" or "Bar + Value" ? mode : "Off");

    public int LoadDefaultVfnTelemetryRateHz() => Math.Clamp(Load().DefaultVfnTelemetryRateHz, 1, 10);
    public void SaveDefaultVfnTelemetryRateHz(int hz) => Update(settings =>
        settings.DefaultVfnTelemetryRateHz = Math.Clamp(hz, 1, 10));

    public bool LoadAutoControlVfnTelemetry() => Load().AutoControlVfnTelemetry;
    public void SaveAutoControlVfnTelemetry(bool enabled) => Update(settings =>
        settings.AutoControlVfnTelemetry = enabled);

    public bool LoadRouterShowAllSlots() => Load().RouterShowAllSlots;
    public void SaveRouterShowAllSlots(bool enabled) => Update(settings => settings.RouterShowAllSlots = enabled);

    public string LoadRouterExperienceMode()
    {
        var value = Load().RouterExperienceMode;
        return value is "Advanced" or "Pro" ? "Advanced" : "Simple";
    }

    public void SaveRouterExperienceMode(string mode) => Update(settings =>
        settings.RouterExperienceMode = mode is "Advanced" or "Pro" ? "Advanced" : "Simple");

    public bool LoadRouterIdentifySourceByMovement() => Load().RouterIdentifySourceByMovement;
    public void SaveRouterIdentifySourceByMovement(bool enabled) => Update(settings => settings.RouterIdentifySourceByMovement = enabled);

    public bool LoadRouterGraphLiveTelemetry() => Load().RouterGraphLiveTelemetry;
    public void SaveRouterGraphLiveTelemetry(bool enabled) => Update(settings => settings.RouterGraphLiveTelemetry = enabled);
    public bool LoadShowCommissioningTool() => Load().ShowCommissioningTool;
    public void SaveShowCommissioningTool(bool enabled) => Update(settings => settings.ShowCommissioningTool = enabled);

    // Main-navigation visibility is a local UI preference only. It never disables
    // the corresponding vehicle feature or changes firmware configuration.
    public bool LoadShowRoutingPage() => Load().ShowRoutingPage;
    public void SaveShowRoutingPage(bool enabled) => Update(settings => settings.ShowRoutingPage = enabled);
    public bool LoadShowFunctionsPage() => Load().ShowFunctionsPage;
    public void SaveShowFunctionsPage(bool enabled) => Update(settings => settings.ShowFunctionsPage = enabled);
    public bool LoadShowVspPage() => Load().ShowVspPage;
    public void SaveShowVspPage(bool enabled) => Update(settings => settings.ShowVspPage = enabled);
    public bool LoadShowAziPage() => Load().ShowAziPage;
    public void SaveShowAziPage(bool enabled) => Update(settings => settings.ShowAziPage = enabled);
    public bool LoadShowThrustersPage() => Load().ShowThrustersPage;
    public void SaveShowThrustersPage(bool enabled) => Update(settings => settings.ShowThrustersPage = enabled);
    public bool LoadTunnelThrustersSection() => Load().TunnelThrustersSection;
    public void SaveTunnelThrustersSection(bool selected) => Update(settings => settings.TunnelThrustersSection = selected);
    public (PropulsionFamily Family, int Layout)? LoadOfflineVesselLayout()
    {
        var settings = Load();
        return (settings.OfflinePropulsionFamily, settings.OfflineVesselConfiguration) switch
        {
            (PropulsionFamily.Vsp, int layout and >= 1 and <= 3) => (PropulsionFamily.Vsp, layout),
            (PropulsionFamily.Azi, 1) => (PropulsionFamily.Azi, 1),
            (PropulsionFamily.Omni, 1) => (PropulsionFamily.Omni, 1),
            _ => null
        };
    }
    public void SaveOfflineVesselLayout(PropulsionFamily family, int layout) => Update(settings =>
    {
        settings.OfflinePropulsionFamily = family;
        settings.OfflineVesselConfiguration = layout;
    });
    public bool LoadShowParametersPage() => Load().ShowParametersPage;
    public void SaveShowParametersPage(bool enabled) => Update(settings => settings.ShowParametersPage = enabled);
    public bool LoadShowHardwarePage() => Load().ShowHardwarePage;
    public void SaveShowHardwarePage(bool enabled) => Update(settings => settings.ShowHardwarePage = enabled);

    public void RestoreDefaultNavigationVisibility() => Update(settings =>
    {
        settings.ShowCommissioningTool = true;
        settings.DashboardEnabled = false;
        settings.ShowRoutingPage = true;
        settings.ShowFunctionsPage = true;
        settings.ShowVspPage = true;
        settings.ShowAziPage = true;
        settings.ShowThrustersPage = true;
        settings.ShowDpPage = false;
        settings.ShowParametersPage = true;
        settings.ShowHardwarePage = true;
    });

    public string LoadRouterSubTab() => NormalizeRouterSubTab(Load().RouterSubTab);
    public void SaveRouterSubTab(string tab) => Update(settings => settings.RouterSubTab = NormalizeRouterSubTab(tab));
    private static string NormalizeRouterSubTab(string? tab) => tab is "Table" or "Graph" ? tab : "Table";
    public bool LoadImuTrendsEnabled() => Load().ImuTrendsEnabled;
    public void SaveImuTrendsEnabled(bool enabled) => Update(settings => settings.ImuTrendsEnabled = enabled);
    public bool LoadChangesHistoryEnabled() => Load().ChangesHistoryEnabled;
    public void SaveChangesHistoryEnabled(bool enabled) => Update(settings => settings.ChangesHistoryEnabled = enabled);
    public bool LoadShowUnavailableSerialPorts() => Load().ShowUnavailableSerialPorts;
    public void SaveShowUnavailableSerialPorts(bool enabled) => Update(settings => settings.ShowUnavailableSerialPorts = enabled);

    public string LoadSignalDisplayMode() => SignalValueFormatter.NormalizeMode(Load().SignalDisplayMode);
    public void SaveSignalDisplayMode(string mode) =>
        Update(settings => settings.SignalDisplayMode = SignalValueFormatter.NormalizeMode(mode));

    public bool LoadPoorLinkToleranceEnabled() => Load().PoorLinkToleranceEnabled;
    public void SavePoorLinkToleranceEnabled(bool enabled) => Update(settings => settings.PoorLinkToleranceEnabled = enabled);

    public bool LoadMfdFilledNavigation() => Load().MfdFilledNavigation;
    public void SaveMfdFilledNavigation(bool value) => Update(settings => settings.MfdFilledNavigation = value);

    public bool LoadShowMfdDividers() => Load().ShowMfdDividers;
    public void SaveShowMfdDividers(bool value) => Update(settings => settings.ShowMfdDividers = value);

    public bool LoadMfdDividersThick() => Load().MfdDividersThick;
    public void SaveMfdDividersThick(bool value) => Update(settings => settings.MfdDividersThick = value);

    public bool LoadMfdDividersUseAccent() => Load().MfdDividersUseAccent;
    public void SaveMfdDividersUseAccent(bool value) => Update(settings => settings.MfdDividersUseAccent = value);

    public int LoadMfdSidebarWidth() => Math.Clamp(Load().MfdSidebarWidth, 48, 160);
    public void SaveMfdSidebarWidth(int width) => Update(settings => settings.MfdSidebarWidth = Math.Clamp(width, 48, 160));

    public int LoadMfdSidebarItemHeight() => Math.Clamp(Load().MfdSidebarItemHeight, 36, 80);
    public void SaveMfdSidebarItemHeight(int height) => Update(settings => settings.MfdSidebarItemHeight = Math.Clamp(height, 36, 80));

    public int LoadMfdSidebarFontSize() => Math.Clamp(Load().MfdSidebarFontSize, 9, 20);
    public void SaveMfdSidebarFontSize(int size) => Update(settings => settings.MfdSidebarFontSize = Math.Clamp(size, 9, 20));

    public string LoadMfdSidebarFontWeight() => NormalizeMfdSidebarFontWeight(Load().MfdSidebarFontWeight);
    public void SaveMfdSidebarFontWeight(string weight) => Update(settings => settings.MfdSidebarFontWeight = NormalizeMfdSidebarFontWeight(weight));

    private static string NormalizeMfdSidebarFontWeight(string? weight) =>
        weight is "Normal" or "SemiBold" or "Bold" ? weight : "Bold";

    public bool LoadDashboardEnabled() => Load().DashboardEnabled;
    public void SaveDashboardEnabled(bool enabled) => Update(settings => settings.DashboardEnabled = enabled);

    public bool LoadDashboardShowDeviceBoundaries() => Load().DashboardShowDeviceBoundaries;
    public void SaveDashboardShowDeviceBoundaries(bool enabled) =>
        Update(settings => settings.DashboardShowDeviceBoundaries = enabled);

    public const string OverviewDashboardLayoutId = "overview";
    public const string DiagnosticsDashboardLayoutId = "diagnostics";

    public (string ActiveId, IReadOnlyList<StoredDashboardLayout> Layouts) LoadDashboardLayouts()
    {
        var settings = Load();
        NormalizeDashboardLayouts(settings);
        return (settings.ActiveDashboardLayoutId, settings.DashboardLayouts!);
    }

    public void SaveDashboardLayouts(string activeId, IEnumerable<StoredDashboardLayout> layouts) => Update(settings =>
    {
        settings.ActiveDashboardLayoutId = activeId;
        settings.DashboardLayouts = layouts.ToList();
        NormalizeDashboardLayouts(settings);
    });

    public static StoredDashboardLayout CreateDashboardStarter(string id) => new()
    {
        Id = id,
        StarterId = id,
        Tiles = id == DiagnosticsDashboardLayoutId ? CreateDiagnosticsDashboardTiles() : CreateDefaultDashboardTiles()
    };

    public static StoredDashboardLayout RestoreDashboardStarter(StoredDashboardLayout layout) =>
        CreateDashboardStarter(layout.StarterId) with { Id = layout.Id, Name = layout.Name };

    private static void NormalizeDashboardLayouts(StoredSettings settings)
    {
        var layouts = new List<StoredDashboardLayout>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var layout in settings.DashboardLayouts ?? [])
        {
            if (layout is null || string.IsNullOrWhiteSpace(layout.Id) || !ids.Add(layout.Id)) continue;
            var starterId = layout.Id == DiagnosticsDashboardLayoutId || layout.StarterId == DiagnosticsDashboardLayoutId
                ? DiagnosticsDashboardLayoutId : OverviewDashboardLayoutId;
            layouts.Add(layout with
            {
                Name = layout.Name?.Trim(),
                StarterId = starterId,
                TileSpacing = NormalizeDashboardTileSpacing(layout.TileSpacing),
                Tiles = NormalizeDashboardTiles(layout.Tiles ?? CreateDashboardStarter(starterId).Tiles).ToList()
            });
        }

        if (!ids.Contains(OverviewDashboardLayoutId))
        {
            layouts.Insert(0, CreateDashboardStarter(OverviewDashboardLayoutId) with
            {
                Tiles = NormalizeDashboardTiles(settings.DashboardTiles).ToList(),
                TileSpacing = NormalizeDashboardTileSpacing(settings.DashboardTileSpacing)
            });
        }
        if (!ids.Contains(DiagnosticsDashboardLayoutId))
            layouts.Insert(1, CreateDashboardStarter(DiagnosticsDashboardLayoutId));

        var active = layouts.Find(layout => layout.Id == settings.ActiveDashboardLayoutId) ?? layouts[0];
        settings.ActiveDashboardLayoutId = active.Id;
        settings.DashboardLayouts = layouts;
        // Older versions and backup readers use the legacy single-layout fields.
        settings.DashboardTiles = active.Tiles;
        settings.DashboardTileSpacing = active.TileSpacing;
    }

    private const int MaxDashboardTiles = 12;
    private static readonly string[] DashboardTileTypes = ["RcInput", "PwmOutput", "Vsp", "Vessel", "Navigation", "System", "Value"];

    private static string NormalizeDashboardTileSpacing(string? spacing) =>
        spacing is "Compact" or "Spacious" ? spacing : "Normal";

    private static string NormalizeDashboardTileSize(string? id, string? size)
    {
        if (id == "Vessel") return size == "1x2" ? "1x2" : "2x1";
        return size is "2x2" or "3x3" or "4x4" or "Large" ? "2x2" : "1x1";
    }

    private static List<StoredDashboardTile> CreateDefaultDashboardTiles() =>
    [
        new() { Id = "RcInput", InstanceId = "RcInput-1", Order = 0, Position = 0, IsVisible = true, Size = "1x1", ShowStatus = true, ShowDetails = true, ShowLiveValues = true },
        new() { Id = "PwmOutput", InstanceId = "PwmOutput-1", Order = 1, Position = 1, IsVisible = true, Size = "1x1", ShowStatus = true, ShowDetails = true, ShowLiveValues = true },
        new() { Id = "Vsp", InstanceId = "Vsp-1", Order = 2, Position = 2, IsVisible = true, Size = "1x1", ShowStatus = true, ShowDetails = true, ShowLiveValues = true, VspUnit = "VSP1" },
        new() { Id = "Vessel", InstanceId = "Vessel-1", Order = 3, Position = 4, IsVisible = true, Size = "2x1", ShowStatus = true, ShowDetails = true, ShowLiveValues = true },
        new() { Id = "Navigation", InstanceId = "Navigation-1", Order = 4, Position = 3, IsVisible = true, Size = "1x1", ShowStatus = true, ShowDetails = true, ShowLiveValues = true },
        new() { Id = "System", InstanceId = "System-1", Order = 5, Position = 6, IsVisible = true, Size = "1x1", ShowStatus = true, ShowDetails = true, ShowLiveValues = true }
    ];

    private static List<StoredDashboardTile> CreateDiagnosticsDashboardTiles() =>
    [
        new() { Id = "RcInput", InstanceId = "RcInput-1", Order = 0, Position = 0, Size = "2x2" },
        new() { Id = "PwmOutput", InstanceId = "PwmOutput-1", Order = 1, Position = 2, Size = "2x2" },
        new() { Id = "System", InstanceId = "System-1", Order = 2, Position = 8 },
        new() { Id = "Navigation", InstanceId = "Navigation-1", Order = 3, Position = 9 }
    ];

    private static IReadOnlyList<StoredDashboardTile> NormalizeDashboardTiles(IEnumerable<StoredDashboardTile>? stored)
    {
        var source = (stored ?? [])
            .Where(tile => tile is not null && tile.IsVisible && DashboardTileTypes.Contains(tile.Id ?? string.Empty, StringComparer.Ordinal))
            .OrderBy(tile => tile.Order)
            .ThenBy(tile => tile.Position)
            .Take(MaxDashboardTiles)
            .ToList();

        if (stored is null) source = CreateDefaultDashboardTiles();

        var usedInstanceIds = new HashSet<string>(StringComparer.Ordinal);
        var perType = new Dictionary<string, int>(StringComparer.Ordinal);
        var result = new List<StoredDashboardTile>(source.Count);

        foreach (var value in source)
        {
            var id = DashboardTileTypes.Contains(value.Id ?? string.Empty, StringComparer.Ordinal)
                ? value.Id!
                : "RcInput";
            perType[id] = perType.GetValueOrDefault(id) + 1;

            var requestedInstance = (value.InstanceId ?? string.Empty).Trim();
            var instanceId = requestedInstance;
            if (instanceId.Length == 0 || !usedInstanceIds.Add(instanceId))
            {
                var suffix = perType[id];
                do instanceId = $"{id}-{suffix++}";
                while (!usedInstanceIds.Add(instanceId));
            }

            result.Add(new StoredDashboardTile
            {
                Id = id,
                InstanceId = instanceId,
                Order = value.Order,
                Position = value.Position >= 0 ? value.Position : value.Order,
                IsVisible = true,
                Size = NormalizeDashboardTileSize(id, value.Size),
                ShowStatus = value.ShowStatus,
                ShowDetails = value.ShowDetails,
                ShowLiveValues = value.ShowLiveValues,
                VspUnit = value.VspUnit == "VSP2" ? "VSP2" : "VSP1",
                VspReadout = NormalizeDashboardVspReadout(value.VspReadout),
                ChannelStart = NormalizeDashboardChannelStart(id, value.ChannelStart),
                ValueSourceId = NormalizeDashboardValueSourceId(value.ValueSourceId),
                ValueSourceKind = NormalizeDashboardValueSourceKind(value.ValueSourceKind, value.ValueSourceId),
                CustomTitle = (value.CustomTitle ?? string.Empty).Trim(),
                ValueUnitOverride = (value.ValueUnitOverride ?? string.Empty).Trim(),
                ValueDecimals = Math.Clamp(value.ValueDecimals, -1, 3),
                VesselRotate180 = value.VesselRotate180
            });
        }

        for (var index = 0; index < result.Count; index++) result[index].Order = index;
        return result;
    }

    private static string NormalizeDashboardVspReadout(string? mode) =>
        mode is "Thrust" or "Authority" or "Vst" or "None" ? mode : "Rods";

    private static string NormalizeDashboardValueSourceId(string? id) =>
        string.IsNullOrWhiteSpace(id) ? "app:heartbeat" : id.Trim();

    private static string NormalizeDashboardValueSourceKind(string? kind, string? sourceId) =>
        kind == "Mavlink" || (sourceId?.StartsWith("mav:", StringComparison.Ordinal) ?? false) ? "Mavlink" : "App";

    private static int NormalizeDashboardChannelStart(string? id, int start)
    {
        var maximum = id == "PwmOutput" ? 32 : id == "RcInput" ? 18 : 1;
        return Math.Clamp(start <= 0 ? 1 : start, 1, maximum);
    }

    public IReadOnlyDictionary<string, string> LoadEndpointAliases() => (Load().EndpointAliases ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase))
        .Where(pair => !string.IsNullOrWhiteSpace(pair.Key) && !string.IsNullOrWhiteSpace(pair.Value))
        .Select(pair => new { Key = pair.Key.Trim().ToUpperInvariant(), Alias = NormalizeEndpointAlias(pair.Value) })
        .Where(pair => !string.IsNullOrWhiteSpace(pair.Alias))
        .GroupBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
        .ToDictionary(group => group.Key, group => group.Last().Alias, StringComparer.OrdinalIgnoreCase);

    public void SaveEndpointAlias(string endpoint, string? alias) => Update(settings =>
    {
        settings.EndpointAliases ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var key = (endpoint ?? string.Empty).Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(key)) return;
        var normalized = NormalizeEndpointAlias(alias);
        if (string.IsNullOrWhiteSpace(normalized)) settings.EndpointAliases.Remove(key);
        else settings.EndpointAliases[key] = normalized;
    });

    public static string NormalizeEndpointAlias(string? alias)
    {
        if (string.IsNullOrWhiteSpace(alias)) return string.Empty;
        var compact = string.Join(' ', alias.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        var filtered = new string(compact.Where(ch => char.IsLetterOrDigit(ch) || ch is ' ' or '_' or '-' or '/' or '.').ToArray());
        return filtered.Length <= 16 ? filtered : filtered[..16];
    }

    public IReadOnlyCollection<string> LoadParameterFavorites() => (Load().ParameterFavorites ?? [])
        .Where(name => !string.IsNullOrWhiteSpace(name))
        .Select(name => name.Trim())
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToArray();

    public void SaveParameterFavorites(IEnumerable<string> names) => Update(settings =>
        settings.ParameterFavorites = names
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToList());

    public string LoadLanguage() => Load().Language == "de" ? "de" : "en";

    public void SaveLanguage(string language) => Update(settings =>
        settings.Language = language == "de" ? "de" : "en");

    public string LoadTabBarPosition() => NormalizeTabBarPosition(Load().TabBarPosition);

    public void SaveTabBarPosition(string position) => Update(settings =>
        settings.TabBarPosition = NormalizeTabBarPosition(position));

    private static string NormalizeTabBarPosition(string? position) =>
        position is "Top" or "Left" or "Right" or "Bottom" ? position : "Top";

    public void SaveDetailedStatusBar(bool enabled) => Update(settings =>
        settings.DetailedStatusBar = enabled);

    public string LoadConnectionBarPosition(bool mfd)
    {
        var settings = Load();
        var position = mfd ? settings.MfdConnectionBarPosition : settings.StandardConnectionBarPosition;
        return NormalizeConnectionBarPosition(position, mfd);
    }

    public void SaveConnectionBarPosition(bool mfd, string position) => Update(settings =>
    {
        var normalized = NormalizeConnectionBarPosition(position, mfd);
        if (mfd) settings.MfdConnectionBarPosition = normalized;
        else settings.StandardConnectionBarPosition = normalized;
    });

    private static string NormalizeConnectionBarPosition(string? position, bool mfd) => position switch
    {
        "Atop" => "Top", // Legacy value from older builds.
        "Top" or "Bottom" or "Settings" => position,
        _ => mfd ? "Settings" : "Top"
    };

    public string LoadThemeMode()
    {
        if (OperatingSystem.IsBrowser() && BrowserSettingsRead is not null)
        {
            // Match the Android/MFD appearance on first launch, but respect a
            // deliberate choice saved by the browser user on subsequent launches.
            try
            {
                var raw = BrowserSettingsRead();
                if (string.IsNullOrWhiteSpace(raw)) return "MFD";
                using var document = JsonDocument.Parse(raw);
                if (!document.RootElement.TryGetProperty(nameof(StoredSettings.ThemeMode), out _)) return "MFD";
            }
            catch (JsonException) { return "MFD"; }
        }
        if (OperatingSystem.IsAndroid())
        {
            try
            {
                if (!File.Exists(_filePath)) return "MFD";
                using var document = JsonDocument.Parse(File.ReadAllText(_filePath));
                if (!document.RootElement.TryGetProperty(nameof(StoredSettings.ThemeMode), out _)) return "MFD";
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
            {
                return "MFD";
            }
        }
        var value = Load().ThemeMode;
        return value is "System" or "Light" or "Dark" or "MFD" ? value : DefaultStandardThemeMode;
    }

    public void SaveThemeMode(string mode) => Update(settings =>
    {
        if (mode == "MFD" && settings.ThemeMode is "System" or "Light" or "Dark")
            settings.LastStandardThemeMode = settings.ThemeMode;
        settings.ThemeMode = mode is "System" or "Light" or "Dark" or "MFD" ? mode : DefaultStandardThemeMode;
        if (settings.ThemeMode != "MFD") settings.LastStandardThemeMode = settings.ThemeMode;
    });

    public bool LoadPitchBlackDarkMode() => Load().PitchBlackDarkMode;
    public void SavePitchBlackDarkMode(bool enabled) => Update(settings => settings.PitchBlackDarkMode = enabled);

    public string LoadLastStandardThemeMode()
    {
        var mode = Load().LastStandardThemeMode;
        return mode is "System" or "Light" or "Dark" ? mode : DefaultStandardThemeMode;
    }
    public string LoadStandardAccent(bool dark)
    {
        var value = dark ? Load().DarkAccent : Load().LightAccent;
        return StandardAppearance.Normalize(value);
    }
    public void SaveStandardAccent(bool dark, string accent) => Update(settings =>
    {
        if (dark) settings.DarkAccent = StandardAppearance.Normalize(accent);
        else settings.LightAccent = StandardAppearance.Normalize(accent);
    });

    public string LoadMfdAccent()
    {
        var accent = Load().MfdAccent;
        return accent is "Lime" or "Amber" or "Violet" or "Cyan" or "Coral" ? accent : "Lime";
    }
    public void SaveMfdAccent(string accent) => Update(s => s.MfdAccent = accent is "Lime" or "Amber" or "Violet" or "Cyan" or "Coral" ? accent : "Lime");
    public double LoadMfdDpRatio(bool portrait)
    {
        var ratio = portrait ? Load().MfdDpPortraitRatio : Load().MfdDpLandscapeRatio;
        return double.IsFinite(ratio) ? Math.Clamp(ratio, 0.15, 0.85) : portrait ? 0.35 : 0.33;
    }
    public void SaveMfdDpRatio(bool portrait, double ratio) => Update(s =>
    {
        var value = double.IsFinite(ratio) ? Math.Clamp(ratio, 0.15, 0.85) : portrait ? 0.35 : 0.33;
        if (portrait) s.MfdDpPortraitRatio = value; else s.MfdDpLandscapeRatio = value;
    });

    private static readonly string[] StableMainTabs =
        ["StartTab", "DashboardTab", "RoutingTab", "FunctionsTab", "VspTab", "ThrustersTab", "DpTab",
         "ParametersTab", "HardwareTab", "SettingsTab"];

    public string LoadMainTabKey()
    {
        var saved = Load().MainTabKey;
        return saved is "SequencerTab" or "PropulsionTab" || StableMainTabs.Contains(saved)
            ? saved : StableMainTabs[LoadMainTabIndex()];
    }

    public void SaveMainTabKey(string key) => Update(settings =>
    {
        var legacyKey = key switch
        {
            "SequencerTab" => "RoutingTab",
            "PropulsionTab" => settings.TunnelThrustersSection ? "ThrustersTab" : "VspTab",
            _ => key
        };
        var index = Array.IndexOf(StableMainTabs, legacyKey);
        if (index < 0) return;
        settings.MainTabKey = key;
        settings.MainTabIndex = index; // Backwards-compatible backup for older clients.
        settings.MainTabOrderVersion = 7;
    });

    public int LoadMainTabIndex()
    {
        var settings = Load();
        var index = settings.MainTabIndex;
        if (settings.MainTabOrderVersion < 2 && index >= 2) index++; // DP was inserted in v2.
        if (settings.MainTabOrderVersion < 3) index++; // DASH was inserted before Routing in v3.
        if (settings.MainTabOrderVersion < 4) index++; // START was inserted before all pages in v4.
        if (settings.MainTabOrderVersion < 5 && index >= 7) index++; // Functions inserted before Settings (v5).
        if (settings.MainTabOrderVersion < 6)
        {
            // FNC moved from after Hardware to immediately after Router in v6.
            if (index == 7) index = 3;
            else if (index is >= 3 and <= 6) index++;
        }
        if (settings.MainTabOrderVersion < 7 && index >= 5) index++; // Thrusters inserted after VSP in v7.
        return Math.Clamp(index, 0, 9);
    }

    public string LoadDpSidebarPosition() => Load().DpSidebarPosition == "Left" ? "Left" : "Right";

    public void SaveDpSidebarPosition(string position) => Update(settings =>
        settings.DpSidebarPosition = position == "Left" ? "Left" : "Right");

    public double LoadDpSidebarRatio()
    {
        var ratio = Load().DpSidebarRatio;
        return double.IsFinite(ratio) ? Math.Clamp(ratio, 0.1, 0.9) : 0.33;
    }

    public void SaveDpSidebarRatio(double ratio) => Update(settings =>
        settings.DpSidebarRatio = double.IsFinite(ratio) ? Math.Clamp(ratio, 0.1, 0.9) : 0.33);

    public double LoadFunctionsListRatio()
    {
        var ratio = Load().FunctionsListRatio;
        return double.IsFinite(ratio) ? Math.Clamp(ratio, 0.18, 0.55) : 0.28;
    }

    public void SaveFunctionsListRatio(double ratio) => Update(settings =>
        settings.FunctionsListRatio = double.IsFinite(ratio) ? Math.Clamp(ratio, 0.18, 0.55) : 0.28);

    // Version 2 inserts Auto Heading before Roll. Preserve the previously selected
    // Roll page (old index 3) when loading settings saved by earlier builds.
    public int LoadVspSectionIndex()
    {
        var settings = Load();
        var index = settings.VspSectionOrderVersion < 2 && settings.VspSectionIndex == 3
            ? 4 : settings.VspSectionIndex;
        return Math.Clamp(index, 0, 4);
    }
    public void SaveVspSectionIndex(int index) => Update(settings =>
    {
        settings.VspSectionIndex = Math.Clamp(index, 0, 4);
        settings.VspSectionOrderVersion = 2;
    });
    public int LoadThrustersSectionIndex() => Math.Clamp(Load().ThrustersSectionIndex, 0, 2);
    public void SaveThrustersSectionIndex(int index) => Update(settings => settings.ThrustersSectionIndex = Math.Clamp(index, 0, 2));

    public bool LoadDarkMap() => Load().DarkMap;
    public void SaveDarkMap(bool value) => Update(s => s.DarkMap = value);

    public bool LoadAutomaticMapCaching() => Load().AutomaticMapCaching;
    public void SaveAutomaticMapCaching(bool value) => Update(s => s.AutomaticMapCaching = value);
    public bool LoadShowCacheControlsOnDpMap() => Load().ShowCacheControlsOnDpMap;
    public void SaveShowCacheControlsOnDpMap(bool value) => Update(s => s.ShowCacheControlsOnDpMap = value);
    public bool LoadShowDpPage()
    {
        var settings = Load();
        return settings.ShowDpPage ?? settings.ShowDpPageInMfd;
    }
    public void SaveShowDpPage(bool value) => Update(s => s.ShowDpPage = value);
    public int LoadMapCacheLimitMb() => Math.Clamp(Load().MapCacheLimitMb, 64, 4096);
    public void SaveMapCacheLimitMb(int value) => Update(s => s.MapCacheLimitMb = Math.Clamp(value, 64, 4096));
    public int LoadTileDownloadDelayMs() => Math.Clamp(Load().TileDownloadDelayMs, 0, 10_000);
    public void SaveTileDownloadDelayMs(int value) => Update(s => s.TileDownloadDelayMs = Math.Clamp(value, 0, 10_000));
    public bool LoadRememberMapPosition() => Load().RememberMapPosition;
    public void SaveRememberMapPosition(bool value) => Update(s => s.RememberMapPosition = value);
    public DpMapOptions LoadDpMapOptions() => (Load().DpMap ?? DpMapOptions.Default).Normalize();
    public void SaveDpMapOptions(DpMapOptions options) => Update(s => s.DpMap = options.Normalize());
    public string LoadDefaultCacheArea() => Load().DefaultCacheArea;
    public void SaveDefaultCacheArea(string value) => Update(s => s.DefaultCacheArea = value);
    public string LoadDefaultDownloadDetail() => Load().DefaultDownloadDetail;
    public void SaveDefaultDownloadDetail(string value) => Update(s => s.DefaultDownloadDetail = value);
    public TileProviderConfiguration LoadMapProvider() =>
        Load().ApprovedProviderUrl is { Length: > 0 } url
            ? TileProviderConfiguration.CreateApproved(url, Load().ApprovedProviderAttribution)
              ?? TileProviderConfiguration.OpenStreetMap
            : TileProviderConfiguration.OpenStreetMap;
    public (string Url, string Attribution) LoadApprovedProvider() =>
        (Load().ApprovedProviderUrl, Load().ApprovedProviderAttribution);
    public void SaveApprovedProvider(string url, string attribution) => Update(s =>
    {
        s.ApprovedProviderUrl = url;
        s.ApprovedProviderAttribution = attribution;
    });
    public (double X, double Y, double Resolution)? LoadMapPosition()
    {
        var s = Load();
        return s.MapResolution > 0 && double.IsFinite(s.MapX) && double.IsFinite(s.MapY)
            ? (s.MapX, s.MapY, s.MapResolution) : null;
    }
    public void SaveMapPosition(double x, double y, double resolution) => Update(s =>
    {
        if (!double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(resolution) || resolution <= 0) return;
        s.MapX = x;
        s.MapY = y;
        s.MapResolution = resolution;
    });

    public void SaveMainTabIndex(int index) => Update(settings =>
    {
        settings.MainTabIndex = Math.Clamp(index, 0, 9);
        settings.MainTabOrderVersion = 7;
    });

    public IReadOnlyDictionary<string, double> LoadGridColumnWidths(string gridKey)
    {
        var settings = Load();
        return settings.GridColumnWidths.TryGetValue(gridKey, out var widths)
            ? new Dictionary<string, double>(widths, StringComparer.Ordinal)
            : new Dictionary<string, double>(StringComparer.Ordinal);
    }

    public void SaveGridColumnWidths(string gridKey, IReadOnlyDictionary<string, double> widths) => Update(settings =>
    {
        settings.GridColumnWidths[gridKey] = widths
            .Where(pair => double.IsFinite(pair.Value) && pair.Value >= 35 && pair.Value <= 2000)
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
    });

    public StoredGridLayout LoadGridLayout(string gridKey)
    {
        var settings = Load();
        if (settings.GridLayouts is not null && settings.GridLayouts.TryGetValue(gridKey, out var layout) && layout is not null)
        {
            var columns = layout.Columns ?? new Dictionary<string, StoredGridColumn>(StringComparer.Ordinal);
            return new StoredGridLayout
            {
                SortColumn = layout.SortColumn,
                SortDirection = layout.SortDirection,
                Columns = columns
                    .Where(pair => pair.Value is not null)
                    .ToDictionary(
                        pair => pair.Key,
                        pair => new StoredGridColumn
                        {
                            Width = pair.Value.Width,
                            DisplayIndex = pair.Value.DisplayIndex,
                            IsVisible = pair.Value.IsVisible
                        },
                        StringComparer.Ordinal)
            };
        }

        // Backwards compatibility with width-only layouts written by older builds.
        var migrated = new StoredGridLayout();
        if (settings.GridColumnWidths is not null && settings.GridColumnWidths.TryGetValue(gridKey, out var widths))
        {
            foreach (var pair in widths)
            {
                migrated.Columns[pair.Key] = new StoredGridColumn
                {
                    Width = pair.Value,
                    DisplayIndex = -1,
                    IsVisible = true
                };
            }
        }
        return migrated;
    }

    public void SaveGridLayout(string gridKey, StoredGridLayout layout) => Update(settings =>
    {
        var clean = new StoredGridLayout
        {
            SortColumn = string.IsNullOrWhiteSpace(layout.SortColumn) ? null : layout.SortColumn,
            SortDirection = layout.SortDirection is "Ascending" or "Descending" ? layout.SortDirection : null
        };

        foreach (var pair in layout.Columns)
        {
            var value = pair.Value;
            if (value is null || !double.IsFinite(value.Width) || value.Width < 35 || value.Width > 2000) continue;
            clean.Columns[pair.Key] = new StoredGridColumn
            {
                Width = value.Width,
                DisplayIndex = value.DisplayIndex,
                IsVisible = value.IsVisible
            };
        }

        settings.GridLayouts ??= new Dictionary<string, StoredGridLayout>(StringComparer.Ordinal);
        settings.GridColumnWidths ??= new Dictionary<string, Dictionary<string, double>>(StringComparer.Ordinal);
        settings.GridLayouts[gridKey] = clean;
        // Continue writing the legacy width dictionary so older builds can still
        // open the same settings file without losing the user's sizing.
        settings.GridColumnWidths[gridKey] = clean.Columns.ToDictionary(
            pair => pair.Key, pair => pair.Value.Width, StringComparer.Ordinal);
    });

    public void ResetGridLayout(string gridKey) => Update(settings =>
    {
        settings.GridLayouts?.Remove(gridKey);
        settings.GridColumnWidths?.Remove(gridKey);
    });

    public IReadOnlyDictionary<string, StoredPoint> LoadGraphLayout(string graphKey)
    {
        var settings = Load();
        return settings.GraphLayouts.TryGetValue(graphKey, out var points)
            ? new Dictionary<string, StoredPoint>(points, StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, StoredPoint>(StringComparer.OrdinalIgnoreCase);
    }

    public void SaveGraphLayout(string graphKey, IReadOnlyDictionary<string, StoredPoint> points) => Update(settings =>
    {
        settings.GraphLayouts[graphKey] = points
            .Where(pair => double.IsFinite(pair.Value.X) && double.IsFinite(pair.Value.Y))
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);
    });


    public string ExportAllSettingsJson()
    {
        lock (FileGate)
        {
            var envelope = new SettingsExportEnvelope
            {
                Format = "Vektor Control settings",
                Version = 1,
                ExportedAt = DateTimeOffset.UtcNow,
                Settings = LoadUnlocked()
            };
            // Make native settings backups portable: include referenced images, not only filenames.
            if (!OperatingSystem.IsBrowser())
                foreach (var profile in (envelope.Settings.VesselLayouts ?? new()).Values)
                    if (profile.ImageAsset is { } name && !envelope.VesselImages.ContainsKey(name) &&
                        VesselLayoutImageStore.ExportBase64(name) is { } encoded)
                        envelope.VesselImages[name] = encoded;
            return JsonSerializer.Serialize(envelope, new JsonSerializerOptions { WriteIndented = true });
        }
    }

    public bool TryImportAllSettingsJson(string json, out string? error)
    {
        error = null;
        try
        {
            using var document = JsonDocument.Parse(json);
            StoredSettings? imported;
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                error = "Settings root must be a JSON object.";
                return false;
            }

            if (document.RootElement.TryGetProperty("Settings", out var settingsElement) || document.RootElement.TryGetProperty("settings", out settingsElement))
            {
                if ((document.RootElement.TryGetProperty("Format", out var formatElement) || document.RootElement.TryGetProperty("format", out formatElement)) &&
                    !string.Equals(formatElement.GetString(), "Vektor Control settings", StringComparison.Ordinal))
                {
                    error = "Unsupported settings export format.";
                    return false;
                }
                imported = settingsElement.Deserialize<StoredSettings>();
            }
            else
            {
                // Accept the raw settings object as a convenience for older/manual backups.
                imported = document.RootElement.Deserialize<StoredSettings>();
            }

            if (imported is null)
            {
                error = "Settings data is empty.";
                return false;
            }

            NormalizeImportedSettings(imported);
            if (!OperatingSystem.IsBrowser())
            {
                Dictionary<string, string>? images = null;
                if (document.RootElement.TryGetProperty("VesselImages", out var imagesElement) &&
                    imagesElement.ValueKind == JsonValueKind.Object)
                    images = imagesElement.Deserialize<Dictionary<string, string>>();
                var copied = new Dictionary<string, string>(StringComparer.Ordinal);
                var created = new List<string>();
                try
                {
                    foreach (var profile in (imported.VesselLayouts ?? new()).Values)
                    {
                        var original = profile.ImageAsset;
                        if (original is null) continue;
                        if (images is null || !images.TryGetValue(original, out var encoded))
                        {
                            profile.ImageAsset = null;
                            continue;
                        }
                        if (!copied.TryGetValue(original, out var renamed))
                        {
                            renamed = VesselLayoutImageStore.RestoreBase64(original, encoded);
                            copied[original] = renamed;
                            created.Add(renamed);
                        }
                        profile.ImageAsset = renamed;
                    }
                }
                catch
                {
                    foreach (var name in created) VesselLayoutImageStore.Delete(name);
                    throw;
                }
            }
            lock (FileGate)
            {
                var serialized = JsonSerializer.Serialize(imported, new JsonSerializerOptions { WriteIndented = true });
                PendingWriteTimer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
                PendingWriteJson = null;
                PendingWritePath = null;
                if (OperatingSystem.IsBrowser() && BrowserSettingsWrite is not null)
                    BrowserSettingsWrite(serialized);
                else
                    WriteAtomic(_filePath, serialized);
            }
            VesselLayoutsChanged?.Invoke();
            return true;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            error = ex.Message;
            return false;
        }
    }

    private static void NormalizeImportedSettings(StoredSettings settings)
    {
        settings.Language = settings.Language == "de" ? "de" : "en";
        settings.TabBarPosition = NormalizeTabBarPosition(settings.TabBarPosition);
        settings.UiDensity = UiDensityAppearance.Normalize(settings.UiDensity);
        settings.ThemeMode = settings.ThemeMode is "System" or "Light" or "Dark" or "MFD" ? settings.ThemeMode : DefaultStandardThemeMode;
        settings.LastStandardThemeMode = settings.LastStandardThemeMode is "System" or "Light" or "Dark" ? settings.LastStandardThemeMode : DefaultStandardThemeMode;
        settings.MfdAccent = settings.MfdAccent is "Lime" or "Amber" or "Violet" or "Cyan" or "Coral" ? settings.MfdAccent : "Lime";
        settings.ThrustReadoutColor = NormalizeThrustReadoutColor(settings.ThrustReadoutColor);
        settings.MfdSidebarWidth = Math.Clamp(settings.MfdSidebarWidth, 48, 160);
        settings.MfdSidebarItemHeight = Math.Clamp(settings.MfdSidebarItemHeight, 36, 80);
        settings.MfdSidebarFontSize = Math.Clamp(settings.MfdSidebarFontSize, 9, 20);
        settings.MfdSidebarFontWeight = NormalizeMfdSidebarFontWeight(settings.MfdSidebarFontWeight);
        NormalizeDashboardLayouts(settings);
        settings.LightAccent = StandardAppearance.Normalize(settings.LightAccent);
        settings.DarkAccent = StandardAppearance.Normalize(settings.DarkAccent);
        settings.ToastNotificationLevel = settings.ToastNotificationLevel is "Important only" or "All" or "Off"
            ? settings.ToastNotificationLevel
            : settings.ToastNotificationsEnabled ? "All" : "Off";
        settings.NotificationPosition = NormalizeNotificationPosition(settings.NotificationPosition);
        settings.NotificationDurationSeconds = NormalizeNotificationDurationSeconds(settings.NotificationDurationSeconds);
        settings.UiTextScalePercent = NormalizeUiTextScalePercent(settings.UiTextScalePercent);
        settings.UiFontFamilyMode = NormalizeUiFontFamilyMode(settings.UiFontFamilyMode);
        settings.MainNavigationOrder = settings.MainNavigationOrder is null
            ? DefaultMainNavigationOrder.ToList()
            : settings.MainNavigationOrder.Select(key => key is "VspTab" or "ThrustersTab" ? "PropulsionTab" : key)
                .Where(key => DefaultMainNavigationOrder.Contains(key, StringComparer.Ordinal)).Distinct(StringComparer.Ordinal).ToList();
        if (!settings.MainNavigationOrder.Contains("SettingsTab", StringComparer.Ordinal)) settings.MainNavigationOrder.Add("SettingsTab");
        settings.StandardSidebarSize = NormalizeStandardSidebarSize(settings.StandardSidebarSize);
        settings.SettingsOutlineMode = NormalizeSettingsOutlineMode(settings.SettingsOutlineMode);
        settings.KeepDisplayAwakeMode = NormalizeKeepDisplayAwakeMode(settings.KeepDisplayAwakeMode);
        settings.LastConnectionBaud = NormalizeConnectionBaud(settings.LastConnectionBaud);
        settings.LastConnectionEndpoint = string.IsNullOrWhiteSpace(settings.LastConnectionEndpoint) ? "udp:14550" : settings.LastConnectionEndpoint.Trim();
        settings.StartupPage = NormalizeStartupPage(settings.StartupPage);
        settings.StandardConnectionBarPosition = NormalizeConnectionBarPosition(settings.StandardConnectionBarPosition, false);
        settings.MfdConnectionBarPosition = NormalizeConnectionBarPosition(settings.MfdConnectionBarPosition, true);
        settings.RouterExperienceMode = settings.RouterExperienceMode is "Advanced" or "Pro" ? "Advanced" : "Simple";
        settings.RouterSubTab = NormalizeRouterSubTab(settings.RouterSubTab);
        settings.FunctionGraphMode = settings.FunctionGraphMode == "Separate" ? "Separate" : "Combined";
        settings.DefaultVfnTelemetryRateHz = Math.Clamp(settings.DefaultVfnTelemetryRateHz, 1, 10);
        settings.FunctionsListRatio = double.IsFinite(settings.FunctionsListRatio)
            ? Math.Clamp(settings.FunctionsListRatio, 0.18, 0.55)
            : 0.28;
        settings.FunctionDrafts ??= [];
        settings.SignalDisplayMode = SignalValueFormatter.NormalizeMode(settings.SignalDisplayMode);
        settings.VirtualRcRateHz = Math.Clamp(settings.VirtualRcRateHz, 2, 100);
        settings.VirtualRcJoystickSize = NormalizeVirtualRcJoystickSize(settings.VirtualRcJoystickSize);
        settings.VirtualRcJoystickShape = NormalizeVirtualRcJoystickShape(settings.VirtualRcJoystickShape);
        settings.VirtualRcSliderDefaultUs = NormalizeVirtualRcSliderDefaultUs(settings.VirtualRcSliderDefaultUs);
        settings.VirtualRcSliderValues = NormalizeVirtualRcSliderValues(settings.VirtualRcSliderValues);
        if (!settings.VirtualRcRememberSliders)
            settings.VirtualRcSliderValues = Enumerable.Repeat(settings.VirtualRcSliderDefaultUs, 4).ToArray();
        settings.MapCacheLimitMb = Math.Clamp(settings.MapCacheLimitMb, 64, 4096);
        settings.TileDownloadDelayMs = Math.Clamp(settings.TileDownloadDelayMs, 0, 10_000);
        settings.ParameterFavorites ??= [];
        settings.EndpointAliases ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        settings.EndpointAliases = settings.EndpointAliases
            .Where(pair => !string.IsNullOrWhiteSpace(pair.Key))
            .Select(pair => new KeyValuePair<string, string>(pair.Key.Trim().ToUpperInvariant(), NormalizeEndpointAlias(pair.Value)))
            .Where(pair => !string.IsNullOrWhiteSpace(pair.Value))
            .GroupBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Last().Value, StringComparer.OrdinalIgnoreCase);
        settings.GridColumnWidths ??= new Dictionary<string, Dictionary<string, double>>(StringComparer.Ordinal);
        settings.VesselLayouts = (settings.VesselLayouts ?? new())
            .Where(pair => pair.Key is >= 1 and <= 3)
            .ToDictionary(pair => pair.Key, pair => VesselLayoutProfile.Sanitize(pair.Value, pair.Key));
        settings.GridLayouts ??= new Dictionary<string, StoredGridLayout>(StringComparer.Ordinal);
        settings.GraphLayouts ??= new Dictionary<string, Dictionary<string, StoredPoint>>(StringComparer.Ordinal);
    }

    public void ResetUiLayout() => Update(settings =>
    {
        settings.MainTabIndex = 0; // Start / commissioning.
        settings.MainTabKey = "StartTab";
        settings.MainTabOrderVersion = 7;
        settings.RouterSubTab = "Table";
        NormalizeDashboardLayouts(settings);
        var layouts = settings.DashboardLayouts!;
        var index = layouts.FindIndex(layout => layout.Id == settings.ActiveDashboardLayoutId);
        layouts[index] = RestoreDashboardStarter(layouts[index]);
        NormalizeDashboardLayouts(settings);
        settings.DpSidebarRatio = 0.33;
        settings.FunctionsListRatio = 0.28;
        settings.VspSectionIndex = 0;
        settings.VspSectionOrderVersion = 2;
        settings.ThrustersSectionIndex = 0;
        settings.GridColumnWidths?.Clear();
        settings.GridLayouts?.Clear();
        settings.GraphLayouts?.Clear();
        settings.LayoutResetPending = true;
    });

    public bool IsLayoutResetPending() => Load().LayoutResetPending;

    public void ConsumeLayoutResetPending() => Update(settings => settings.LayoutResetPending = false);

    private StoredSettings Load()
    {
        lock (FileGate)
        {
            try
            {
                if (!OperatingSystem.IsBrowser() && PendingWriteJson is { } pending &&
                    string.Equals(PendingWritePath, _filePath, StringComparison.Ordinal))
                    return JsonSerializer.Deserialize<StoredSettings>(pending) ?? new StoredSettings();
                if (OperatingSystem.IsBrowser() && BrowserSettingsRead is not null)
                {
                    var json = BrowserSettingsRead();
                    return string.IsNullOrWhiteSpace(json) ? new StoredSettings()
                        : JsonSerializer.Deserialize<StoredSettings>(json) ?? new StoredSettings();
                }
                if (!File.Exists(_filePath))
                {
                    return new StoredSettings();
                }

                return JsonSerializer.Deserialize<StoredSettings>(File.ReadAllText(_filePath))
                       ?? new StoredSettings();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
            {
                return new StoredSettings();
            }
        }
    }

    private void Update(Action<StoredSettings> update)
    {
        lock (FileGate)
        {
            var settings = LoadUnlocked();
            update(settings);
            var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
            if (OperatingSystem.IsBrowser() && BrowserSettingsWrite is not null)
            {
                BrowserSettingsWrite(json);
                return;
            }

            PendingWriteJson = json;
            PendingWritePath = _filePath;
            PendingWriteTimer ??= new Timer(_ => FlushPendingWrites(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            PendingWriteTimer.Change(SaveDebounce, Timeout.InfiniteTimeSpan);
        }
    }

    public static void FlushPendingWrites()
    {
        lock (FileGate) FlushPendingWritesLocked();
    }

    private static void FlushPendingWritesLocked()
    {
        if (string.IsNullOrWhiteSpace(PendingWriteJson) || string.IsNullOrWhiteSpace(PendingWritePath)) return;
        var json = PendingWriteJson;
        var path = PendingWritePath;
        PendingWriteTimer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        try
        {
            WriteAtomic(path, json);
            PendingWriteJson = null;
            PendingWritePath = null;
        }
        catch (IOException)
        {
            // Keep the pending snapshot and retry once the next setting change or clean shutdown flush occurs.
        }
        catch (Exception error) when (error is UnauthorizedAccessException or NotSupportedException)
        {
            PendingWriteJson = null;
            PendingWritePath = null;
        }
    }

    private static void WriteAtomic(string path, string json)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tempPath = path + ".tmp";
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, path, true);
    }

    private StoredSettings LoadUnlocked()
    {
        try
        {
            if (!OperatingSystem.IsBrowser() && PendingWriteJson is { } pending &&
                string.Equals(PendingWritePath, _filePath, StringComparison.Ordinal))
                return JsonSerializer.Deserialize<StoredSettings>(pending) ?? new StoredSettings();
            if (OperatingSystem.IsBrowser() && BrowserSettingsRead is not null)
            {
                var json = BrowserSettingsRead();
                return string.IsNullOrWhiteSpace(json) ? new StoredSettings()
                    : JsonSerializer.Deserialize<StoredSettings>(json) ?? new StoredSettings();
            }
            if (!File.Exists(_filePath))
            {
                return new StoredSettings();
            }

            return JsonSerializer.Deserialize<StoredSettings>(File.ReadAllText(_filePath))
                   ?? new StoredSettings();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return new StoredSettings();
        }
    }

    public sealed class SettingsExportEnvelope
    {
        public string Format { get; set; } = "Vektor Control settings";
        public int Version { get; set; } = 1;
        public DateTimeOffset ExportedAt { get; set; }
        public StoredSettings Settings { get; set; } = new();
        public Dictionary<string, string> VesselImages { get; set; } = new(StringComparer.Ordinal);
    }

    public sealed class StoredSettings
    {
        public bool IntroTourDismissed { get; set; }
        public string Language { get; set; } = "en";
        public string TabBarPosition { get; set; } = "Top";
        public int ForceScalePercent { get; set; } = 100;
        public int PreviewForceVectorLengthPercent { get; set; } = 200;
        public int PreviewForceVectorThicknessPercent { get; set; } = 200;
        public bool ShowResultantForce { get; set; }
        public bool ShowMappedThrust { get; set; } = true;
        public string ThrustReadoutColor { get; set; } = "Violet";
        public OmniPresentationSettings? OmniPresentation {get;set;}
        public Dictionary<string,double>? OmniOfflineDraft {get;set;}
        public Dictionary<int, VesselLayoutProfile> VesselLayouts { get; set; } = new();
        public bool AftBowThrusterInstalled { get; set; }
        public bool DetailedStatusBar { get; set; }
        public bool ToastNotificationsEnabled { get; set; } = true;
        public string? ToastNotificationLevel { get; set; }
        public bool PersistImportantNotifications { get; set; }
        public int NotificationDurationSeconds { get; set; } = 5;
        public string NotificationPosition { get; set; } = "TopRight";
        public bool RememberLastConnection { get; set; } = true;
        public bool AutoReconnect { get; set; }
        public string LastConnectionEndpoint { get; set; } = "udp:14550";
        public int LastConnectionBaud { get; set; } = 115200;
        public bool WarnBeforeExit { get; set; } = true;
        public int UiTextScalePercent { get; set; } = UsesMfdAppearanceDefaults ? 100 : 110;
        public string UiFontFamilyMode { get; set; } = "System";
        public bool RememberMainWindow { get; set; } = true;
        public bool StartFullscreen { get; set; }
        public List<string> MainNavigationOrder { get; set; } =
            [.. DefaultMainNavigationOrder];
        [System.Text.Json.Serialization.JsonInclude]
        internal SequencerDocument? SequencerWorkspace { get; set; }
        public int SequencerOperationToken { get; set; }
        public string StandardSidebarSize { get; set; } = "Normal";
        public string SettingsOutlineMode { get; set; } = "Auto";
        public bool ShowChangedOnlyControl { get; set; }
        public string KeepDisplayAwakeMode { get; set; } = "Off";
        public bool ShowConfigurationLock { get; set; }
        public bool StartWithConfigurationLocked { get; set; }
        public string StartupPage { get; set; } = "LastUsed";
        public bool? StatusShowConnection { get; set; }
        public bool? StatusShowPacketRate { get; set; }
        public bool? StatusShowHeartbeat { get; set; }
        public bool? StatusShowProtocol { get; set; }
        public bool? StatusShowSystem { get; set; }
        public bool? StatusShowParameters { get; set; }
        public bool? StatusShowShortcuts { get; set; }
        public string RouterTelemetryDisplayMode { get; set; } = "Off";
        public int DefaultVfnTelemetryRateHz { get; set; } = 5;
        public bool AutoControlVfnTelemetry { get; set; } = true;
        public bool RouterShowAllSlots { get; set; }
        public string RouterExperienceMode { get; set; } = "Simple";
        public string FunctionGraphMode { get; set; } = "Combined";
        public List<StoredFunctionSlot> FunctionDrafts { get; set; } = [];
        public string FunctionProfile { get; set; } = "Default";
        public List<string> FavoriteSettingTargets { get; set; } = [];
        public List<string> RecentSettingTargets { get; set; } = [];
        public Dictionary<string, List<StoredFunctionSlot>> FunctionDraftProfiles { get; set; } = new(StringComparer.Ordinal);
        public bool RouterIdentifySourceByMovement { get; set; } = true;
        public int VirtualRcRateHz { get; set; } = 10;
        public bool RememberFloatingWindows { get; set; } = true;
        public bool ShowContextHelp { get; set; } = true;
        public bool ShowSpecialistHeaders { get; set; } = true;
        public bool CompactPageHeaders { get; set; } = !UsesMfdAppearanceDefaults;
        public bool ShowParameterHoverHints { get; set; } = true;
        public Dictionary<string, StoredWindowPlacement> WindowPlacements { get; set; } = new(StringComparer.Ordinal);
        public bool VirtualRcRememberSliders { get; set; }
        public bool VirtualRcSelfCenterSticks { get; set; } = true;
        public bool VirtualRcContinueOnFocusLoss { get; set; } // false by default
        public string VirtualRcJoystickSize { get; set; } = "Compact";
        public string VirtualRcJoystickShape { get; set; } = "Circle";
        public int VirtualRcSliderDefaultUs { get; set; } = 1500;
        public int[] VirtualRcSliderValues { get; set; } = [1500, 1500, 1500, 1500];
        public bool RouterGraphLiveTelemetry { get; set; }
        public bool ShowCommissioningTool { get; set; } = true;
        public bool ShowRoutingPage { get; set; } = true;
        public bool ShowFunctionsPage { get; set; } = true;
        public bool ShowVspPage { get; set; } = true;
        public bool ShowAziPage { get; set; } = true;
        public bool ShowThrustersPage { get; set; } = true;
        public bool TunnelThrustersSection { get; set; }
        public int? OfflineVesselConfiguration { get; set; }
        public PropulsionFamily OfflinePropulsionFamily { get; set; }
        public bool ShowParametersPage { get; set; } = true;
        public bool ShowHardwarePage { get; set; } = true;
        public string RouterSubTab { get; set; } = "Table";
        public string UiDensity { get; set; } = "Comfortable";
        public string StandardConnectionBarPosition { get; set; } = "Top";
        public string MfdConnectionBarPosition { get; set; } = "Settings";
        public string ThemeMode { get; set; } = UsesMfdAppearanceDefaults ? "MFD" : DefaultStandardThemeMode;
        public string LastStandardThemeMode { get; set; } = DefaultStandardThemeMode;
        public bool PitchBlackDarkMode { get; set; } = !UsesMfdAppearanceDefaults;
        public string MfdAccent { get; set; } = "Lime";
        public bool MfdFilledNavigation { get; set; }
        public bool ShowMfdDividers { get; set; }
        public bool MfdDividersThick { get; set; }
        public bool MfdDividersUseAccent { get; set; }
        public int MfdSidebarWidth { get; set; } = 64;
        public int MfdSidebarItemHeight { get; set; } = 44;
        public int MfdSidebarFontSize { get; set; } = 12;
        public string MfdSidebarFontWeight { get; set; } = "Bold";
        public bool DashboardEnabled { get; set; }
        public bool DashboardShowDeviceBoundaries { get; set; }
        public string DashboardTileSpacing { get; set; } = "Normal";
        public List<StoredDashboardTile> DashboardTiles { get; set; } = CreateDefaultDashboardTiles();
        public string ActiveDashboardLayoutId { get; set; } = OverviewDashboardLayoutId;
        public List<StoredDashboardLayout>? DashboardLayouts { get; set; }
        public string LightAccent { get; set; } = UsesMfdAppearanceDefaults ? "Blue" : "Orange";
        public string DarkAccent { get; set; } = UsesMfdAppearanceDefaults ? "Blue" : "Orange";
        public double MfdDpLandscapeRatio { get; set; } = 0.33;
        public double MfdDpPortraitRatio { get; set; } = 0.35;
        public bool ImuTrendsEnabled { get; set; }
        public bool ChangesHistoryEnabled { get; set; }
        public bool ShowUnavailableSerialPorts { get; set; }
        public string SignalDisplayMode { get; set; } = SignalValueFormatter.Microseconds;
        public bool PoorLinkToleranceEnabled { get; set; }
        public List<string> ParameterFavorites { get; set; } = [];
        public Dictionary<string, string> EndpointAliases { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public int MainTabIndex { get; set; }
        public string MainTabKey { get; set; } = string.Empty;
        public int MainTabOrderVersion { get; set; } = 7;
        public string DpSidebarPosition { get; set; } = "Right";
        public double DpSidebarRatio { get; set; } = 0.33;
        public double FunctionsListRatio { get; set; } = 0.28;
        public int VspSectionIndex { get; set; }
        public int VspSectionOrderVersion { get; set; } = 1;
        public int ThrustersSectionIndex { get; set; }
        public bool DarkMap { get; set; } = true;
        public bool AutomaticMapCaching { get; set; } = true;
        public bool ShowCacheControlsOnDpMap { get; set; }
        public bool ShowDpPageInMfd { get; set; }
        public bool? ShowDpPage { get; set; }
        public int MapCacheLimitMb { get; set; } = 512;
        public int TileDownloadDelayMs { get; set; } = 250;
        public bool RememberMapPosition { get; set; } = true;
        public DpMapOptions? DpMap { get; set; }
        public string DefaultCacheArea { get; set; } = "Current visible map";
        public string DefaultDownloadDetail { get; set; } = "Standard";
        public string ApprovedProviderUrl { get; set; } = "";
        public string ApprovedProviderAttribution { get; set; } = "";
        public double MapX { get; set; }
        public double MapY { get; set; }
        public double MapResolution { get; set; }
        public bool LayoutResetPending { get; set; }
        public Dictionary<string, Dictionary<string, double>> GridColumnWidths { get; set; } = new(StringComparer.Ordinal);
        public Dictionary<string, StoredGridLayout> GridLayouts { get; set; } = new(StringComparer.Ordinal);
        public Dictionary<string, Dictionary<string, StoredPoint>> GraphLayouts { get; set; } = new(StringComparer.Ordinal);
    }

    public sealed record StoredDashboardLayout
    {
        public string Id { get; init; } = string.Empty;
        public string StarterId { get; init; } = OverviewDashboardLayoutId;
        public string? Name { get; init; }
        public string TileSpacing { get; init; } = "Normal";
        public List<StoredDashboardTile> Tiles { get; init; } = [];
    }

    public sealed class StoredDashboardTile
    {
        public string Id { get; set; } = string.Empty;
        public string InstanceId { get; set; } = string.Empty;
        public int Order { get; set; }
        public int Position { get; set; } = -1;
        public bool IsVisible { get; set; } = true;
        public string Size { get; set; } = "1x1";
        public bool ShowStatus { get; set; } = true;
        public bool ShowDetails { get; set; } = true;
        public bool ShowLiveValues { get; set; } = true;
        public string VspUnit { get; set; } = "VSP1";
        public string VspReadout { get; set; } = "Rods";
        public int ChannelStart { get; set; } = 1;
        public string ValueSourceId { get; set; } = "app:heartbeat";
        public string ValueSourceKind { get; set; } = "App";
        public string CustomTitle { get; set; } = string.Empty;
        public string ValueUnitOverride { get; set; } = string.Empty;
        public int ValueDecimals { get; set; } = -1;
        public bool VesselRotate180 { get; set; }
    }

    public sealed class StoredGridLayout
    {
        public Dictionary<string, StoredGridColumn> Columns { get; set; } = new(StringComparer.Ordinal);
        public string? SortColumn { get; set; }
        public string? SortDirection { get; set; }
    }

    public sealed class StoredGridColumn
    {
        public double Width { get; set; }
        public int DisplayIndex { get; set; } = -1;
        public bool IsVisible { get; set; } = true;
    }

    public sealed class StoredPoint
    {
        public double X { get; set; }
        public double Y { get; set; }
    }
}
