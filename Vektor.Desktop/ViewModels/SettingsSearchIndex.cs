using Vektor.Desktop.Localization;

namespace Vektor.Desktop.ViewModels;

public sealed record SettingsSearchItem(string Label, string Category, string TargetName, string CategoryId, bool IsFavorite)
{
    public string FavoriteGlyph => IsFavorite ? "\u2605" : "\u2606";
}

public static class SettingsSearchIndex
{
    private sealed record Entry(string Key, string Target, string[] Terms);
    private static readonly Entry[] Synonyms =
    [
        new("SettingsMapProviderUrl", "SettingsNativeMapProvidersPanel", ["xyz", "map provider", "tile source", "kartenanbieter"]),
        new("LanguageLabel", "SettingsLanguagePanel", ["language", "sprache", "english", "deutsch"]),
        new("SettingsBackup", "SettingsBackupPanel", ["backup", "export", "import", "sicherung"]),
        new("SettingsStartupPage", "SettingsStartupPanel", ["startup", "start page", "launch", "startseite", "startverhalten"]),
        new("SettingsSafety", "SettingsSafetyPanel", ["exit", "close", "warning", "lock", "locked", "beenden", "warnung", "sperre"]),
        new("SettingsAppearance", "SettingsAppearancePanel", ["theme", "appearance", "design", "darstellung", "accent"]),
        new("SettingsPitchBlackDarkMode", "Preference_PitchBlackDarkMode", ["amoled", "oled", "pure black", "pitch black", "tiefschwarz"]),
        new("SettingsUiDensity", "SettingsAppearancePanel", ["density", "dichte", "compact", "kompakt"]),
        new("SettingsCompactPageHeaders", "Preference_CompactPageHeaders", ["title bar", "page header", "minimal", "titelleiste", "seitenkopf"]),
        new("SettingsTextScale", "SettingsAppearancePanel", ["text size", "font scale", "font size", "schriftgröße", "textgröße", "scale"]),
        new("SettingsUiFontFamily", "SettingsAppearancePanel", ["font", "font family", "monospace", "system font", "schriftart", "monospace"]),
        new("SettingsStatusBar", "SettingsStatusBarPanel", ["status bar", "statusleiste", "heartbeat", "packet rate", "protocol", "shortcuts"]),
        new("SettingsFloatingWindows", "SettingsWindowPreferences", ["window", "monitor", "placement", "position", "fenster"]),
        new("SettingsRememberMainWindow", "SettingsWindowPreferences", ["main window", "window size", "window position", "restore window", "hauptfenster", "fenstergröße", "fensterposition"]),
        new("SettingsStartFullscreen", "SettingsWindowPreferences", ["fullscreen", "full screen", "f11", "vollbild"]),
        new("SettingsContextHelp", "SettingsGuidancePanel", ["help", "hints", "hilfe", "hinweise"]),
        new("SettingsDashboard", "SettingsDashboardPanel", ["dashboard", "tiles", "kacheln"]),
        new("DashboardLayoutPicker", "Preference_SelectedDashboardLayout", ["switch layout", "dashboard preset", "overview", "diagnostics", "layout wechseln", "übersicht", "diagnose"]),
        new("SettingsConnection", "SettingsConnectionGeneralPanel", ["connection", "verbindung", "udp", "port", "baud"]),
        new("SettingsRememberLastConnection", "SettingsConnectionGeneralPanel", ["remember connection", "last connection", "port memory", "verbindung merken", "letzte verbindung"]),
        new("SettingsAutoReconnect", "SettingsReconnectPanel", ["reconnect", "auto reconnect", "connection loss", "wiederverbinden", "verbindungsverlust"]),
        new("SettingsTelemetry", "SettingsTelemetryPanel", ["telemetry", "telemetrie", "imu", "routing", "graph"]),
        new("VspShowMappedThrust", "SettingsVspPanel", ["vsp", "mapper", "thrust", "violet", "vector", "schub", "violett", "vektor"]),
        new("VspThrustTextColor", "SettingsVspPanel", ["thr", "azi", "vsp", "thrust", "text", "color", "violet", "accent", "schub", "farbe"]),
        new("SettingsVfnTelemetryHeading", "SettingsVfnTelemetryPanel", ["vfn", "functions telemetry", "function telemetry", "funktions-telemetrie", "telemetry rate"]),
        new("SettingsVfnTelemetryAuto", "SettingsVfnTelemetryPanel", ["automatic vfn", "auto telemetry", "functions enter exit", "automatische telemetrie"]),
        new("SettingsVfnTelemetryDefaultRate", "SettingsVfnTelemetryPanel", ["vfn hz", "vfn rate", "telemetry frequency", "telemetrierate"]),
        new("SettingsSerialDisplayHeading", "SettingsSerialPanel", ["serial", "seriell", "ports"]),
        new("VirtualRcTitle", "SettingsVirtualRcPanel", ["rc", "joystick", "stick", "senderate", "send rate", "slider", "schieber", "regler"]),
        new("VirtualRcRate", "VirtualRcRateEditor", ["frequency", "hz", "senderate", "rate", "send"]),
        new("VirtualRcJoystickSize", "VirtualRcSizeEditor", ["precise", "compact", "joystick size", "joystickgröße"]),
        new("VirtualRcJoystickShape", "VirtualRcShapeEditor", ["square", "circle", "quadrat", "kreis", "surface"]),
        new("VirtualRcSliderDefault", "VirtualRcSliderDefaultEditor", ["default", "1000", "1500", "startwert"]),
        new("VirtualRcRememberSliders", "VirtualRcMemoryEditor", ["remember", "memory", "positionen merken"]),
        new("VirtualRcSelfCenter", "VirtualRcCenterEditor", ["self-centering", "centering", "zentrierend"]),
        new("VirtualRcContinueOnFocusLoss", "VirtualRcFocusEditor", ["background", "focus", "fokusverlust", "weiter senden"]),
        new("SettingsSignalDisplayHeading", "SettingsSignalPanel", ["pwm", "signal", "microseconds", "mikrosekunden"]),
        new("SettingsOptionalFeatures", "SettingsHistoryPreferencesPanel", ["optional", "features", "funktionen"]),
        new("Ui187", "SettingsStatusBarPanel", ["detailed status", "status bar", "statusleiste", "details"]),
        new("TabBarPositionLabel", "SettingsAppearancePanel", ["tab bar position", "tab placement", "registerposition", "registerkarten"]),
        new("SettingsMfdSidebar", "SettingsMfdSidebarPanel", ["mfd", "sidebar", "seitenleiste", "navigation size"]),
        new("SettingsMfdFilledNavigation", "SettingsMfdSidebarPanel", ["mfd", "sidebar", "active button", "fill", "white text", "accent", "seitenleiste"]),
        new("SettingsMfdDividers", "SettingsMfdSidebarPanel", ["mfd", "divider", "separator", "lines", "thick", "white", "accent", "trennlinien", "akzent"]),
        new("SettingsMfdSidebarWidth", "SettingsMfdSidebarPanel", ["mfd width", "sidebar width", "breite"]),
        new("SettingsMfdSidebarFontSize", "SettingsMfdSidebarPanel", ["mfd font", "font size", "schriftgröße"]),
        new("SettingsNavigation", "SettingsNavigationPanel", ["navigation", "menu", "menus", "tabs", "hide page", "show page", "commissioning", "inbetriebnahme", "menü", "seiten ausblenden", "thrusters", "strahlruder", "dp", "parameters", "parameter", "hardware", "functions", "funktionen", "vsp", "dashboard", "start", "routing"]),
        new("SettingsNavigationOrder", "SettingsNavigationPanel", ["navigation order", "tab order", "page order", "reorder pages", "navigationsreihenfolge", "seitenreihenfolge"]),
        new("SettingsStandardSidebarSize", "SettingsNavigationPanel", ["sidebar", "sidebar size", "navigation width", "seitenleiste", "breite", "compact", "wide"]),
        new("SettingsOutline", "SettingsNavigationPanel", ["settings outline", "on this page", "section navigation", "toc", "inhaltsübersicht", "seitennavigation", "gliederung"]),
        new("SettingsShowChangedOnlyFilter", "SettingsNavigationPanel", ["changed only", "changed settings", "modified settings", "nur geändert", "geänderte einstellungen", "filter"]),
        new("ParameterTableSettingsHeading", "SettingsParameterTablePanel", ["parameter columns", "columns", "column order", "table layout", "parameter table", "spalten", "spaltenreihenfolge", "tabellenlayout", "parametertabelle"]),
        new("SettingsNotifications", "SettingsNotificationsPanel", ["toast", "notification", "benachrichtigung", "hinweis", "position", "persistent", "dismiss"]),
        new("SettingsNotificationDuration", "SettingsNotificationsPanel", ["notification duration", "timeout", "auto dismiss", "dauer", "ausblenden"]),
        new("SettingsKeepDisplayAwake", "SettingsWindowPreferences", ["display awake", "screen sleep", "keep awake", "bildschirm", "ruhezustand"]),
        new("SettingsLayout", "SettingsLayoutPanel", ["reset layout", "layout zurücksetzen", "reset panels"]),
        new("SettingsPoorLinkTolerance", "SettingsConnectionGeneralPanel", ["weak connection", "poor link", "packet loss", "paketverlust"]),
        new("SettingsShowLiveSensorTrends", "SettingsImuTrendsToggle", ["sensor trends", "live sensor", "imu", "sensorverlauf", "verlauf"]),
        new("SettingsRouter", "SettingsRouterPanel", ["router", "routing", "routing settings"]),
        new("FunctionsGraphDisplay", "SettingsRouterPanel", ["combined", "separate", "functions in graph", "funktionen graph"]),
        new("SettingsShowAllRouteSlots", "SettingsRouterPanel", ["all routing slots", "route slots", "slots", "steckplätze"]),
        new("SettingsShowGraphLive", "SettingsRouterPanel", ["graph live", "live graph", "livewerte"]),
        new("SettingsMapAppearance", "SettingsMapAppearancePanel", ["dark map", "normal map", "map theme", "dunkle karte", "kartendarstellung"]),
        new("SettingsDpMapBehavior", "SettingsNativeDpOptions", ["map behavior", "map caching", "kartendarstellung", "kartenposition"]),
        new("SettingsShowUnavailableSerialPorts", "SettingsSerialPanel", ["unavailable ports", "serial port list", "serielle anschlüsse"]),
        new("VspPreviewForceHeading", "SettingsVspPanel", ["vsp preview", "force vector", "kraftvektor"]),
        new("SettingsEnableHistory", "SettingsHistoryPreferencesPanel", ["change history", "session history", "änderungsverlauf"]),
        new("SettingsMapCacheLimits", "SettingsAdvancedPanel", ["cache size", "cache limit", "speichergrenze"]),
        new("TileDownloadDelayLabel", "SettingsAdvancedPanel", ["tile delay", "download delay", "downloadverzögerung"]),
        new("SettingsAdvanced", "SettingsAdvancedPanel", ["advanced", "cache", "offline", "layout"]),
        new("SettingsMcp", "SettingsMcpPanel", ["mcp", "ai", "assistant", "setup", "model context protocol", "ki", "assistent"]),
        new("SettingsAbout", "SettingsAboutPanel", ["about", "version", "build", "platform", "runtime", "dotnet", "avalonia", "mavlink", "dialect", "über", "plattform", "laufzeit"]),
    ];

    private static readonly Entry[] Entries = SettingsCatalog.Sections.Select(s => new Entry(s.LabelKey, s.Target, []))
        .Concat(SettingsCatalog.Preferences.Select(p => new Entry(p.LabelKey, p.Target, [p.Property])))
        .Concat(Synonyms).GroupBy(e => (e.Key, e.Target))
        .Select(group => new Entry(group.Key.Key, group.Key.Target, group.SelectMany(e => e.Terms).Distinct().ToArray()))
        .ToArray();

    public static bool IsKnownTarget(string target) => SettingsCatalog.TopicForTarget(target) is not null;
    public static string? TargetForProperty(string? property) => SettingsCatalog.Preferences
        .FirstOrDefault(p => p.Property == CanonicalProperty(property))?.Target;

    private static string? CanonicalProperty(string? property) => property switch
    {
        "SelectedThemeModeChoice" => "ThemeMode",
        "SelectedUiDensityChoice" => "UiDensity",
        "SelectedUiTextScaleChoice" => "UiTextScalePercent",
        "SelectedUiFontFamilyChoice" => "UiFontFamilyMode",
        "SelectedKeepDisplayAwakeChoice" => "KeepDisplayAwakeMode",
        "SelectedToastNotificationLevelChoice" => "ToastNotificationLevel",
        "SelectedNotificationPositionChoice" => "NotificationPosition",
        "SelectedNotificationDurationChoice" => "NotificationDurationSeconds",
        "SelectedStandardSidebarSizeChoice" => "StandardSidebarSize",
        "SelectedStartupPageChoice" => "StartupPage",
        "SelectedTabBarPosition" => "TabBarPosition",
        "SelectedConnectionBarPositionChoice" => "ConnectionBarPosition",
        "SelectedMfdSidebarFontWeightChoice" => "MfdSidebarFontWeight",
        "SelectedSettingsOutlineModeChoice" => "SettingsOutlineMode",
        "SelectedDashboardTileSpacingChoice" => "DashboardTileSpacing",
        "SelectedChannelRangeChoice" => "ChannelRange",
        "SelectedValueSourceKindChoice" => "ValueSourceKind",
        "SelectedValueSourceChoice" => "ValueSource",
        "SelectedValueDecimalsChoice" => "ValueDecimals",
        "SelectedRouterExperienceModeChoice" => "RouterExperienceMode",
        "SelectedFunctionGraphModeChoice" => "FunctionGraphMode",
        "SelectedSignalDisplayModeChoice" => "SignalDisplayMode",
        "SelectedVirtualRcJoystickSizeChoice" => "VirtualRcJoystickSize",
        "SelectedVirtualRcJoystickShapeChoice" => "VirtualRcJoystickShape",
        "SelectedVirtualRcSliderDefaultChoice" => "VirtualRcSliderDefaultUs",
        _ => property
    };

    public static bool MatchesCategory(string id, string? query)
    {
        var q = query?.Trim() ?? "";
        var topic = SettingsCatalog.Topics.First(t => t.Id == id);
        return q.Length == 0 || topic.Terms.Contains(q, StringComparison.OrdinalIgnoreCase)
            || CaptionMatches(topic.LabelKey, q)
            || Entries.Any(e => SettingsCatalog.TopicForTarget(e.Target)?.Id == id && Matches(e, q));
    }

    private static bool Matches(Entry entry, string query) =>
        entry.Terms.Any(t => t.Contains(query, StringComparison.OrdinalIgnoreCase))
        || CaptionMatches(entry.Key, query)
        || entry.Key.Contains(query, StringComparison.OrdinalIgnoreCase);

    private static bool CaptionMatches(string key, string query) =>
        UiLanguage.ResourceText(key, "en").Contains(query, StringComparison.OrdinalIgnoreCase)
        || UiLanguage.ResourceText(key, "de").Contains(query, StringComparison.OrdinalIgnoreCase);

    public static IReadOnlyList<SettingsSearchItem> Find(string? search,
        IReadOnlyCollection<string>? favorites = null, IReadOnlyList<string>? recent = null, bool mfd = true)
    {
        var q = search?.Trim() ?? "";
        var favoriteSet = new HashSet<string>((favorites ?? []).Select(SettingsCatalog.ResolveTarget), StringComparer.Ordinal);
        var available = Entries.Where(e => SettingsCatalog.SectionForTarget(e.Target) is { } section
            && SettingsCatalog.IsAvailable(SettingsCatalog.Sections.First(s => s.Target == section), mfd)
            && (SettingsCatalog.Preferences.FirstOrDefault(p => p.Target == e.Target) is not { } preference
                || SettingsCatalog.IsAvailable(preference, mfd)));
        IEnumerable<Entry> matches;
        if (q.Length == 0)
            matches = (favorites ?? []).Concat(recent ?? []).Select(SettingsCatalog.ResolveTarget).Distinct(StringComparer.Ordinal)
                .Select(t => available.FirstOrDefault(e => e.Target == t)).OfType<Entry>();
        else
            matches = available.Where(e => Matches(e, q)).OrderByDescending(e => favoriteSet.Contains(e.Target));
        return matches.DistinctBy(e => e.Target).Take(8).Select(e =>
        {
            var topic = SettingsCatalog.TopicForTarget(e.Target)!;
            return new SettingsSearchItem(UiLanguage.ResourceText(e.Key), UiLanguage.ResourceText(topic.LabelKey),
                e.Target, topic.Id, favoriteSet.Contains(e.Target));
        }).ToArray();
    }
}
