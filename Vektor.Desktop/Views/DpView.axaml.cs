using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Mapsui;
using Mapsui.Extensions;
using Mapsui.Layers;
using Mapsui.Limiting;
using Mapsui.Nts;
using Mapsui.Styles;
using NetTopologySuite.Geometries;
using Mapsui.Projections;
using Mapsui.Tiling.Layers;
using Mapsui.UI.Avalonia;
using Vektor.Desktop.Models;
using Vektor.Desktop.Services;
using Vektor.Desktop.ViewModels;
using Pen = Mapsui.Styles.Pen;

using Vektor.Desktop.Localization;
namespace Vektor.Desktop.Views;

public sealed partial class DpView : UserControl
{
    private readonly ApplicationSettingsStore _store = new();
    private Grid _workspace = null!;
    private Border _map = null!;
    private Border _sidebar = null!;
    private SettingsViewModel? _settings;
    private DpMapOptions _mapOptions = DpMapOptions.Default;
    private bool _initialViewportApplied;
    private bool _changingMapViewport;
    private VesselViewportLimiter? _vesselViewportLimiter;
    private double _sidebarRatio;
    private double _mfdLandscapeRatio;
    private double _mfdPortraitRatio;
    private bool _portrait;
    private bool _touch;
    private bool _dragging;
    private double DividerSize => _touch ? 14 : 7;
    private readonly MapTileService _tiles = new();
    private readonly MapControl _mapControl = new();
    private DpNavigationOverlay? _navigationOverlay;
    private readonly MemoryLayer _navigationLayer = new() { Name = "Navigation", Style = null };
    private TileLayer? _baseLayer;
    private NavigationViewModel? _navigation;
    private VesselPreviewViewModel? _vesselPreview;
    private NavigationMapReading _lastNavigation;
    private TileProviderConfiguration _provider = TileProviderConfiguration.OpenStreetMap;
    private readonly SavedMapAreaService _areas;
    private readonly ImportedMapService _imported;
    private GeoBounds? _customBounds;
    private Avalonia.Point? _selectionStart;
    private bool _selecting;
    private IReadOnlyList<ImportedMap> _importedMaps = [];
    private string _activeProviderId = "";
    private bool _activeDarkMap;
    private readonly DispatcherTimer _mapStatusTimer = new() { Interval = TimeSpan.FromSeconds(1) };

    public DpView()
    {
        AvaloniaXamlLoader.Load(this);
        _workspace = this.FindControl<Grid>("Workspace")!;
        _map = this.FindControl<Border>("MapPanel")!;
        _sidebar = this.FindControl<Border>("SidebarPanel")!;
        _sidebarRatio = _store.LoadDpSidebarRatio();
        _mfdLandscapeRatio = _store.LoadMfdDpRatio(false);
        _mfdPortraitRatio = _store.LoadMfdDpRatio(true);
        _areas = new SavedMapAreaService(_tiles, _store.LoadTileDownloadDelayMs);
        _imported = new ImportedMapService(_tiles);
        _importedMaps = _imported.List();
        _tiles.SetLimitMb(_store.LoadMapCacheLimitMb());
        _provider = _store.LoadMapProvider();
        this.FindControl<ContentControl>("MapHost")!.Content = _mapControl;
        _navigationOverlay = this.FindControl<DpNavigationOverlay>("NavigationOverlay")!;
        _navigationOverlay.SetVesselMiniature(this.FindControl<Grid>("VesselMiniature")!);
        InitializeMap();
        ApplyMapOptions(_store.LoadDpMapOptions());
        _mapStatusTimer.Tick += (_, _) =>
        {
            RefreshImportedMap();
            UpdateSelectionPreview();
            UpdateCoverageStatus();
            if (_navigationOverlay.ShowRecentTrack && _navigationOverlay.RecentTrack.Count > 0)
                _navigationOverlay.RefreshViewport();
        };
        _mapStatusTimer.Start();
        ApplyLayout(_store.LoadDpSidebarPosition());
        DataContextChanged += (_, _) => OnDataContextChanged(DataContext);
        var divider = this.FindControl<GridSplitter>("Divider")!;
        divider.AddHandler(PointerPressedEvent, (_, _) => _dragging = true,
            RoutingStrategies.Tunnel | RoutingStrategies.Bubble, true);
        divider.AddHandler(PointerReleasedEvent, Divider_PointerReleased,
            RoutingStrategies.Tunnel | RoutingStrategies.Bubble, true);
        _workspace.SizeChanged += (_, _) =>
        {
            if (!_dragging) ApplyLayout(_settings?.DpSidebarPosition ?? _store.LoadDpSidebarPosition());
        };
    }


    public void UpdateTouchLayout(bool touch)
    {
        _touch = touch;
        ApplyLayout(_settings?.DpSidebarPosition ?? _store.LoadDpSidebarPosition());
    }

    private void InitializeMap()
    {
        var map = _mapControl.Map ?? new Map();
        _baseLayer = new TileLayer(new CachedTileSource(_tiles, _provider, () => _store.LoadAutomaticMapCaching(), _store.LoadDarkMap()))
        {
            Name = _provider.DisplayName
        };
        map.Layers.Add(_baseLayer);
        map.Layers.Add(_navigationLayer);
        _mapControl.Map = map;
        _vesselViewportLimiter = new VesselViewportLimiter(map.Navigator, () =>
            !_changingMapViewport && !_selecting && _navigation?.Map.Vessel is { } vessel ? Project(vessel) : null);
        map.Navigator.Limiter = _vesselViewportLimiter;
        _navigationOverlay!.Navigator = map.Navigator;
        map.Navigator.ViewportChanged += (_, _) =>
        {
            if (_mapControl.IsLoaded) ApplyInitialViewport();
            _navigationOverlay.RefreshViewport();
        };
        _activeProviderId = _provider.Id;
        _activeDarkMap = _store.LoadDarkMap();
        _mapControl.Loaded += (_, _) => ApplyInitialViewport();
        this.FindControl<TextBlock>("MapAttribution")!.Text = _provider.Attribution;
        _tiles.StateChanged += (_, _) => Dispatcher.UIThread.Post(() =>
            this.FindControl<TextBlock>("MapStatus")!.Text = _tiles.State);

        void ApplyInitialViewport()
        {
            if (_initialViewportApplied || map.Navigator.Viewport is not { Width: > 0, Height: > 0 }) return;
            _initialViewportApplied = true;
            var saved = _store.LoadRememberMapPosition() ? _store.LoadMapPosition() : null;
            var (defaultX, defaultY) = SphericalMercator.FromLonLat(0, 0);
            ChangeMapViewport(() => map.Navigator.CenterOnAndZoomTo(saved is { } position
                    ? new MPoint(position.X, position.Y)
                    : new MPoint(defaultX, defaultY),
                DpMapOptions.ResolutionForZoom(_mapOptions.InitialZoom)));
            _vesselViewportLimiter.RecenterOnVessel();
        }
    }

    private void ZoomIn_Click(object? sender, RoutedEventArgs e) => _mapControl.Map?.Navigator.ZoomIn();
    private void ZoomOut_Click(object? sender, RoutedEventArgs e) => _mapControl.Map?.Navigator.ZoomOut();
    private void CacheArea_Click(object? sender, RoutedEventArgs e)
    {
        ReloadProvider();
        var dialog = new CacheAreaDialog(_areas, _provider, BoundsForChoice, CurrentZoom,
            _customBounds is null ? _store.LoadDefaultCacheArea() : "Custom rectangle",
            _store.LoadDefaultDownloadDetail());
        dialog.Closed += _ =>
        {
            HideOverlay();
            if (dialog.WantsCustomSelection)
            {
                _selecting = true;
                var selection = this.FindControl<Canvas>("SelectionOverlay")!;
                selection.IsVisible = true;
                selection.IsHitTestVisible = true;
                this.FindControl<TextBlock>("MapStatus")!.Text = UiLanguage.ResourceText("DpDrawRectangleStatus");
            }
        };
        ShowOverlay(dialog);
    }

    private void ManageCache_Click(object? sender, RoutedEventArgs e)
    {
        ReloadProvider();
        var dialog = new ManageCacheDialog(_tiles, _areas, _imported, _provider, RefreshImportedMap);
        dialog.Closed += HideOverlay;
        ShowOverlay(dialog);
    }

    public void OpenCacheArea() => CacheArea_Click(null, new RoutedEventArgs());
    public void OpenManageCache() => ManageCache_Click(null, new RoutedEventArgs());

    private void ShowOverlay(Control content)
    {
        this.FindControl<ContentControl>("OverlayHost")!.Content = content;
        var overlay = this.FindControl<Border>("OverlayPanel")!;
        overlay.IsVisible = true;
        overlay.Focus();
    }

    private void HideOverlay()
    {
        this.FindControl<Border>("OverlayPanel")!.IsVisible = false;
        this.FindControl<ContentControl>("OverlayHost")!.Content = null;
    }

    private void RefreshImportedMap()
    {
        if (_mapControl.Map is not { } map) return;
        _importedMaps = _imported.List();
        var viewport = map.Navigator.Viewport;
        var (lon, lat) = SphericalMercator.ToLonLat(viewport.CenterX, viewport.CenterY);
        var zoom = CurrentZoom();
        var imported = _importedMaps.FirstOrDefault(item =>
            lat >= item.Bounds.MinLat && lat <= item.Bounds.MaxLat &&
            lon >= item.Bounds.MinLon && lon <= item.Bounds.MaxLon &&
            zoom >= item.MinZoom && zoom <= item.MaxZoom);
        var active = imported is null ? _provider : new TileProviderConfiguration(imported.Id, imported.Name,
            "", imported.Attribution, false, imported.MaxZoom, true);
        var darkMap = _settings is { } settings
            ? settings.MapAppearanceIndex == 0 : _store.LoadDarkMap();
        if (_activeProviderId == active.Id && _activeDarkMap == darkMap) return;
        if (_baseLayer is not null) map.Layers.Remove(_baseLayer);
        _baseLayer = new TileLayer(new CachedTileSource(_tiles, active,
            () => _store.LoadAutomaticMapCaching(), darkMap)) { Name = active.DisplayName };
        map.Layers.AddOnBottom(_baseLayer);
        _activeProviderId = active.Id;
        _activeDarkMap = darkMap;
        this.FindControl<TextBlock>("MapAttribution")!.Text = active.Attribution;
        _mapControl.RefreshData();
        map.RefreshGraphics();
    }

    private void UpdateCoverageStatus()
    {
        if (_activeProviderId == _provider.Id && _tiles.State is "Online" or "Loading tiles") return;
        var bounds = BoundsForChoice("Current visible map");
        if (bounds is null) return;
        var complete = true;
        var count = 0;
        foreach (var (z, x, y) in SavedMapAreaService.Enumerate(bounds, CurrentZoom(), CurrentZoom()))
        {
            if (++count > 200) { complete = false; break; }
            if (!_tiles.HasTile(_activeProviderId, z, x, y)) { complete = false; break; }
        }
        this.FindControl<TextBlock>("MapStatus")!.Text = complete && count > 0
            ? "Offline ready" : _activeProviderId != _provider.Id ? "Partially cached" : _tiles.State;
    }

    private void UpdateSelectionPreview()
    {
        if (_customBounds is not { } bounds || _selecting || _mapControl.Map is not { } map) return;
        var overlay = this.FindControl<Canvas>("SelectionOverlay")!;
        if (!overlay.IsVisible) return;
        var preview = this.FindControl<Border>("SelectionPreview")!;
        var (left, bottom) = SphericalMercator.FromLonLat(bounds.MinLon, bounds.MinLat);
        var (right, top) = SphericalMercator.FromLonLat(bounds.MaxLon, bounds.MaxLat);
        var a = map.Navigator.Viewport.WorldToScreen(new MPoint(left, top));
        var b = map.Navigator.Viewport.WorldToScreen(new MPoint(right, bottom));
        Canvas.SetLeft(preview, Math.Min(a.X, b.X));
        Canvas.SetTop(preview, Math.Min(a.Y, b.Y));
        preview.Width = Math.Abs(b.X - a.X);
        preview.Height = Math.Abs(b.Y - a.Y);
        preview.IsVisible = true;
    }

    private int CurrentZoom()
    {
        var resolution = _mapControl.Map?.Navigator.Viewport.Resolution ?? DpMapOptions.ResolutionForZoom(_mapOptions.InitialZoom);
        return Math.Clamp((int)Math.Round(Math.Log2(DpMapOptions.WorldResolution / resolution)), 0, _provider.MaxZoom);
    }

    private GeoBounds? BoundsForChoice(string choice)
    {
        if (choice == "Custom rectangle") return _customBounds;
        var viewport = _mapControl.Map?.Navigator.Viewport;
        if (viewport is null) return null;
        var v = viewport.Value;
        var (lon, lat) = SphericalMercator.ToLonLat(v.CenterX, v.CenterY);
        if (choice == "Current visible map")
        {
            var halfWidth = v.Width * v.Resolution / 2;
            var halfHeight = v.Height * v.Resolution / 2;
            var (minLon, minLat) = SphericalMercator.ToLonLat(v.CenterX - halfWidth,
                v.CenterY - halfHeight);
            var (maxLon, maxLat) = SphericalMercator.ToLonLat(v.CenterX + halfWidth,
                v.CenterY + halfHeight);
            return new GeoBounds(Math.Clamp(minLat, -85, 85), Math.Clamp(minLon, -180, 180),
                Math.Clamp(maxLat, -85, 85), Math.Clamp(maxLon, -180, 180));
        }
        var radiusKm = choice.StartsWith("2 ") ? 2 : choice.StartsWith("5 ") ? 5 : 10;
        var latDelta = radiusKm / 111.32;
        var lonDelta = radiusKm / (111.32 * Math.Max(0.01, Math.Cos(lat * Math.PI / 180)));
        return new GeoBounds(Math.Max(-85, lat - latDelta), Math.Max(-180, lon - lonDelta),
            Math.Min(85, lat + latDelta), Math.Min(180, lon + lonDelta));
    }

    private void Selection_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!_selecting || sender is not Canvas canvas) return;
        _selectionStart = e.GetPosition(canvas);
        this.FindControl<Border>("SelectionPreview")!.IsVisible = true;
        e.Pointer.Capture(canvas);
    }

    private void Selection_PointerMoved(object? sender, PointerEventArgs e)
    {
        if (_selectionStart is not { } start || sender is not Canvas canvas) return;
        var end = e.GetPosition(canvas);
        var preview = this.FindControl<Border>("SelectionPreview")!;
        Canvas.SetLeft(preview, Math.Min(start.X, end.X));
        Canvas.SetTop(preview, Math.Min(start.Y, end.Y));
        preview.Width = Math.Abs(end.X - start.X);
        preview.Height = Math.Abs(end.Y - start.Y);
    }

    private void Selection_PointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_selectionStart is not { } start || sender is not Canvas canvas || _mapControl.Map is not { } map)
            return;
        var end = e.GetPosition(canvas);
        _selectionStart = null;
        e.Pointer.Capture(null);
        if (Math.Abs(end.X - start.X) < 12 || Math.Abs(end.Y - start.Y) < 12) return;
        var a = map.Navigator.Viewport.ScreenToWorld(Math.Min(start.X, end.X), Math.Max(start.Y, end.Y));
        var b = map.Navigator.Viewport.ScreenToWorld(Math.Max(start.X, end.X), Math.Min(start.Y, end.Y));
        var (minLon, minLat) = SphericalMercator.ToLonLat(a.X, a.Y);
        var (maxLon, maxLat) = SphericalMercator.ToLonLat(b.X, b.Y);
        _customBounds = new GeoBounds(minLat, minLon, maxLat, maxLon);
        _selecting = false;
        _vesselViewportLimiter?.RecenterOnVessel();
        canvas.IsHitTestVisible = false;
        _ = Dispatcher.UIThread.InvokeAsync(() => CacheArea_Click(null, new RoutedEventArgs()));
    }

    private void OnDataContextChanged(object? context)
    {
        if (_navigation is not null) _navigation.PropertyChanged -= Navigation_PropertyChanged;
        if (_vesselPreview is not null) _vesselPreview.PropertyChanged -= VesselPreview_PropertyChanged;
        var main = context as MainWindowViewModel;
        _navigation = main?.Navigation;
        _vesselPreview = main?.VesselPreview;
        if (_navigation is not null) _navigation.PropertyChanged += Navigation_PropertyChanged;
        if (_vesselPreview is not null) _vesselPreview.PropertyChanged += VesselPreview_PropertyChanged;
        _navigationOverlay!.RecentTrack = _navigation?.RecentTrack ?? [];
        UpdateVesselMiniaturePresentation();
        UpdateNavigationLayer();
        if (_settings is not null)
        {
            _settings.PropertyChanged -= Settings_PropertyChanged;
            _settings.UiLayoutReset -= Settings_UiLayoutReset;
            _settings.DpMap.Changed -= DpMapSettings_Changed;
        }
        _settings = main?.Settings ?? context as SettingsViewModel;
        if (_settings is not null)
        {
            _settings.PropertyChanged += Settings_PropertyChanged;
            _settings.UiLayoutReset += Settings_UiLayoutReset;
            _settings.DpMap.Changed += DpMapSettings_Changed;
            ApplyMapOptions(_settings.DpMap.Options);
            ApplyLayout(_settings.DpSidebarPosition);
            RefreshImportedMap();
        }
    }

    private void Navigation_PropertyChanged(object? sender, PropertyChangedEventArgs e) => UpdateNavigationLayer();

    private void VesselPreview_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(VesselPreviewViewModel.IsAzipod) or nameof(VesselPreviewViewModel.IsOmni) or nameof(VesselPreviewViewModel.HasAzipodAftLayout))
            UpdateVesselMiniaturePresentation();
    }

    private void UpdateVesselMiniaturePresentation()
    {
        var hasVspLayout = _vesselPreview is { IsVsp: true };
        var showLiveVsp = hasVspLayout && _mapOptions.ShowVesselMiniature && _mapOptions.ShowLiveVspPropellers;
        this.FindControl<Viewbox>("VesselHullMiniature")!.IsVisible = hasVspLayout && !showLiveVsp;
        var host = this.FindControl<ContentControl>("LiveVspMiniature")!;
        var preview = host.Content as VesselPreviewControl;
        if (showLiveVsp)
        {
            preview ??= new VesselPreviewControl { IsMapMiniature = true };
            preview.VesselModel = _vesselPreview;
            host.Content = preview;
        }
        else if (preview is not null)
        {
            preview.VesselModel = null;
            host.Content = null;
        }

        _navigationOverlay!.HasVesselMiniature = hasVspLayout || _vesselPreview?.HasAzipodAftLayout == true || _vesselPreview?.IsOmni == true;
        _navigationOverlay.RefreshViewport();
    }

    private void ShowCrossTrack_Changed(object? sender, RoutedEventArgs e)
    {
        if (_navigationOverlay is null || sender is not CheckBox checkbox) return;
        _navigationOverlay.ShowCrossTrack = checkbox.IsChecked == true;
        _navigationOverlay.RefreshViewport();
    }

    private void ShowRecentTrack_Changed(object? sender, RoutedEventArgs e)
    {
        if (_navigationOverlay is null || sender is not CheckBox checkbox) return;
        _navigationOverlay.ShowRecentTrack = checkbox.IsChecked == true;
        _navigationOverlay.RefreshViewport();
    }

    private void CenterVessel_Click(object? sender, RoutedEventArgs e)
    {
        if (_navigation?.Map.Vessel is { } vessel)
            _mapControl.Map?.Navigator.CenterOn(Project(vessel));
    }

    private void FollowVessel_Changed(object? sender, RoutedEventArgs e)
    {
        if (_vesselViewportLimiter is not { } limiter || sender is not CheckBox checkbox) return;
        limiter.FollowVessel = checkbox.IsChecked == true;
        limiter.RecenterOnVessel();
    }

    private void UpdateNavigationLayer(bool force = false)
    {
        var navigation = _navigation?.Map ?? default;
        if (!force && navigation == _lastNavigation) return;
        var previousReading = _lastNavigation;
        _lastNavigation = navigation;
        _navigationOverlay!.Reading = navigation;
        _navigationOverlay.RefreshViewport();
        if (!force && navigation.Vessel == previousReading.Vessel && navigation.Target == previousReading.Target &&
            navigation.RadiusMeters == previousReading.RadiusMeters) return;
        var features = new List<IFeature>();
        var vesselColor = MapColor(_mapOptions.VesselHeading);
        var targetColor = MapColor(_mapOptions.TargetRadius);
        var vessel = navigation.Vessel is { } actual ? Project(actual) : null;
        var target = navigation.Target is { } captured ? Project(captured) : null;
        if (target is not null)
        {
            if (navigation.RadiusMeters is > 0 and var radius && navigation.Target is { } center)
            {
                // Web Mercator scales metres by sec(latitude).
                var projected = radius / Math.Cos(Math.Clamp(center.Latitude, -85.05112878, 85.05112878) * Math.PI / 180);
                var circle = Enumerable.Range(0, 49).Select(index =>
                {
                    var angle = Math.Tau * index / 48;
                    return new Coordinate(target.X + projected * Math.Cos(angle), target.Y + projected * Math.Sin(angle));
                }).ToArray();
                AddRadius(features, circle, targetColor, (double)_mapOptions.TargetRadius.Width);
            }
            features.Add(Marker(target, targetColor, isTarget: true));
        }
        if (vessel is not null) features.Add(Marker(vessel, vesselColor));
        _navigationLayer.Features = features;
        _navigationLayer.DataHasChanged();
        if (navigation.Vessel != previousReading.Vessel) _vesselViewportLimiter?.RecenterOnVessel();
        _mapControl.Map?.RefreshGraphics();
    }

    private static MPoint Project(NavigationCoordinate coordinate)
    {
        var (x, y) = SphericalMercator.FromLonLat(coordinate.Longitude, Math.Clamp(coordinate.Latitude, -85.05112878, 85.05112878));
        return new MPoint(x, y);
    }

    private static PointFeature Marker(MPoint location, Mapsui.Styles.Color color, bool isTarget = false)
    {
        var feature = new PointFeature(location);
        feature.Styles.Add(new SymbolStyle
        {
            SymbolScale = isTarget ? 0.8 : 0.5,
            Fill = new Mapsui.Styles.Brush(isTarget ? Mapsui.Styles.Color.Transparent : color),
            Outline = new Pen(isTarget ? color : Mapsui.Styles.Color.FromString("#16202B"), 2)
        });
        return feature;
    }

    private static Mapsui.Styles.Color MapColor(DpMapLine style)
    {
        var color = Avalonia.Media.Color.Parse(style.Color);
        return new Mapsui.Styles.Color(color.R, color.G, color.B, color.A);
    }

    private static void AddRadius(List<IFeature> features, Coordinate[] coordinates, Mapsui.Styles.Color color, double width)
    {
        const double halfWorld = 20037508.342789244;
        const double world = halfWorld * 2;
        // Draw both sides when the radius crosses the edge of the basemap.
        AddLine(coordinates);
        if (coordinates.Any(point => point.X > halfWorld))
            AddLine(coordinates.Select(point => new Coordinate(point.X - world, point.Y)).ToArray());
        if (coordinates.Any(point => point.X < -halfWorld))
            AddLine(coordinates.Select(point => new Coordinate(point.X + world, point.Y)).ToArray());

        void AddLine(Coordinate[] points)
        {
            var feature = new GeometryFeature { Geometry = new LineString(points) };
            feature.Styles.Add(new VectorStyle { Line = new Pen(color, width) });
            features.Add(feature);
        }
    }

    private void DpMapSettings_Changed(object? sender, EventArgs e)
    {
        if (sender is DpMapSettingsViewModel settings) ApplyMapOptions(settings.Options);
    }

    private void ApplyMapOptions(DpMapOptions options)
    {
        var previous = _mapOptions;
        _mapOptions = options;
        var navigator = _mapControl.Map!.Navigator;
        if (navigator.OverrideResolutions is null || options.MaximumZoom != previous.MaximumZoom)
            ChangeMapViewport(() => ApplyZoomLimit(navigator, options.MaximumZoom));

        _navigationOverlay!.ApplyOptions(options);
        UpdateVesselMiniaturePresentation();
        this.FindControl<Border>("VesselLegendSwatch")!.Background = Avalonia.Media.Brush.Parse(options.VesselHeading.Color);
        this.FindControl<Border>("TargetLegendSwatch")!.Background = Avalonia.Media.Brush.Parse(options.TargetRadius.Color);
        if (previous.VesselHeading.Color != options.VesselHeading.Color || previous.TargetRadius != options.TargetRadius)
            UpdateNavigationLayer(force: true);
    }

    internal static void ApplyZoomLimit(Navigator navigator, int maximumZoom)
    {
        navigator.OverrideResolutions = Enumerable.Range(0, maximumZoom + 1)
            .Select(DpMapOptions.ResolutionForZoom).ToArray();
        var minimumResolution = DpMapOptions.ResolutionForZoom(maximumZoom);
        navigator.OverrideZoomBounds = new MMinMax(minimumResolution, DpMapOptions.WorldResolution);
        if (navigator.Viewport.Resolution < minimumResolution) navigator.ZoomTo(minimumResolution);
    }

    private void ChangeMapViewport(Action change)
    {
        var wasChanging = _changingMapViewport;
        _changingMapViewport = true;
        try { change(); }
        finally { _changingMapViewport = wasChanging; }
    }

    internal sealed class VesselViewportLimiter(Navigator navigator, Func<MPoint?> getVessel) : IViewportLimiter
    {
        private readonly IViewportLimiter _mapLimiter = navigator.Limiter;
        internal bool FollowVessel { get; set; }

        internal void RecenterOnVessel()
        {
            var viewport = navigator.Viewport;
            if (FollowVessel && viewport is { Width: > 0, Height: > 0 } && getVessel() is { } vessel &&
                (viewport.CenterX != vessel.X || viewport.CenterY != vessel.Y))
                navigator.CenterOn(vessel);
        }

        public Viewport Limit(Viewport viewport, MRect? panBounds, MMinMax? zoomBounds)
        {
            var limited = _mapLimiter.Limit(viewport, panBounds, zoomBounds);
            var current = navigator.Viewport;
            var isZooming = current.Resolution > 0 && limited.Width == current.Width && limited.Height == current.Height &&
                Math.Abs(limited.Resolution - current.Resolution) > current.Resolution * 1e-9;
            if ((!FollowVessel && !isZooming) || getVessel() is not { } vessel)
                return limited;

            return _mapLimiter.Limit(limited with { CenterX = vessel.X, CenterY = vessel.Y }, panBounds, zoomBounds);
        }
    }

    private void Settings_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_settings is null) return;
        if (e.PropertyName == nameof(SettingsViewModel.DpSidebarPosition) ||
            e.PropertyName == nameof(SettingsViewModel.ThemeMode) ||
            e.PropertyName == nameof(SettingsViewModel.ShowCacheControlsOnDpMap))
        {
            ApplyLayout(_settings.DpSidebarPosition);
        }
        else if (e.PropertyName == nameof(SettingsViewModel.MapAppearanceIndex))
        {
            RefreshImportedMap();
        }
        else if (e.PropertyName == nameof(SettingsViewModel.MapProviderChanged))
        {
            ReloadProvider();
        }
        else if (e.PropertyName == nameof(SettingsViewModel.MapCacheLimitMb))
            _tiles.SetLimitMb(_settings.MapCacheLimitMb);
    }

    private void ReloadProvider()
    {
        var provider = _store.LoadMapProvider();
        if (_provider == provider) return;
        _provider = provider;
        _activeProviderId = "";
        RefreshImportedMap();
    }

    private void Settings_UiLayoutReset(object? sender, EventArgs e)
    {
        _sidebarRatio = 0.33;
        ApplyLayout(_settings?.DpSidebarPosition ?? _store.LoadDpSidebarPosition());
    }

    private void ApplyLayout(string position)
    {
        var mfd = _settings?.IsMfd == true;
        var showCacheButtons = !mfd || _settings?.ShowCacheControlsOnDpMap == true;
        this.FindControl<Button>("CacheAreaButton")!.IsVisible = showCacheButtons;
        this.FindControl<Button>("ManageCacheButton")!.IsVisible = showCacheButtons;
        // A tablet can keep a useful map and instrument sidebar even in portrait.
        _portrait = (mfd || _touch) && _workspace.Bounds.Width < 560;
        var divider = this.FindControl<GridSplitter>("Divider")!;
        if (_portrait)
        {
            _workspace.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
            _workspace.ColumnDefinitions[1].Width = new GridLength(0);
            _workspace.ColumnDefinitions[2].Width = new GridLength(0);
            _workspace.ColumnDefinitions[0].MinWidth = 0;
            _workspace.ColumnDefinitions[2].MinWidth = 0;
            _workspace.RowDefinitions[0].Height = new GridLength(1 - _mfdPortraitRatio, GridUnitType.Star);
            _workspace.RowDefinitions[1].Height = new GridLength(DividerSize);
            _workspace.RowDefinitions[2].Height = new GridLength(_mfdPortraitRatio, GridUnitType.Star);
            Grid.SetColumn(_map, 0); Grid.SetRow(_map, 0);
            Grid.SetColumn(_sidebar, 0); Grid.SetRow(_sidebar, 2);
            Grid.SetColumn(divider, 0); Grid.SetRow(divider, 1);
            divider.Width = double.NaN; divider.Height = DividerSize;
            divider.ResizeDirection = GridResizeDirection.Rows;
            return;
        }
        _workspace.RowDefinitions[0].Height = new GridLength(1, GridUnitType.Star);
        _workspace.RowDefinitions[1].Height = new GridLength(0);
        _workspace.RowDefinitions[2].Height = new GridLength(0);
        Grid.SetRow(_map, 0); Grid.SetRow(_sidebar, 0); Grid.SetRow(divider, 0);
        Grid.SetColumn(divider, 1);
        divider.Width = DividerSize; divider.Height = double.NaN;
        divider.ResizeDirection = GridResizeDirection.Columns;
        var left = position == "Left";
        Grid.SetColumn(_sidebar, left ? 0 : 2);
        Grid.SetColumn(_map, left ? 2 : 0);
        var ratio = mfd ? _mfdLandscapeRatio : _sidebarRatio;
        var firstRatio = left ? ratio : 1 - ratio;
        var secondRatio = left ? 1 - ratio : ratio;
        _workspace.ColumnDefinitions[0].MinWidth = mfd ? 0 : left ? 240 : 420;
        _workspace.ColumnDefinitions[2].MinWidth = mfd ? 0 : left ? 420 : 240;
        _workspace.ColumnDefinitions[0].Width = new GridLength(firstRatio, GridUnitType.Star);
        _workspace.ColumnDefinitions[2].Width = new GridLength(secondRatio, GridUnitType.Star);
    }

    private void CaptureRatio()
    {
        if (_portrait)
        {
            var availableHeight = _workspace.Bounds.Height - DividerSize;
            if (availableHeight > 0) _mfdPortraitRatio = Math.Clamp(_workspace.RowDefinitions[2].ActualHeight / availableHeight, 0.15, 0.85);
            return;
        }
        var available = _workspace.Bounds.Width - DividerSize;
        if (available < 100) return;
        var sidebarWidth = _workspace.ColumnDefinitions[Grid.GetColumn(_sidebar)].ActualWidth;
        if (sidebarWidth > 0)
        {
            if (_settings?.IsMfd == true) _mfdLandscapeRatio = Math.Clamp(sidebarWidth / available, 0.15, 0.85);
            else _sidebarRatio = Math.Clamp(sidebarWidth / available, 0.1, 0.9);
        }
    }

    private void Divider_PointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_dragging) return;
        _dragging = false;
        CaptureRatio();
        SaveUiLayout();
    }

    public void SaveUiLayout()
    {
        if (_store.IsLayoutResetPending()) return;
        try
        {
            _store.SaveDpSidebarRatio(_sidebarRatio);
            _store.SaveMfdDpRatio(false, _mfdLandscapeRatio);
            _store.SaveMfdDpRatio(true, _mfdPortraitRatio);
            if (_initialViewportApplied && _store.LoadRememberMapPosition() && _mapControl.Map is { } map)
            {
                var viewport = map.Navigator.Viewport;
                _store.SaveMapPosition(viewport.CenterX, viewport.CenterY, viewport.Resolution);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
    }
}
