using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Vektor.Desktop.Localization;
using Vektor.Desktop.Services;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Views;

public sealed partial class DpView : UserControl
{
    private NavigationViewModel? _navigation;
    private NavigationMapReading _lastReading;

    public DpView()
    {
        AvaloniaXamlLoader.Load(this);
        DataContextChanged += (_, _) =>
        {
            if (_navigation is not null) _navigation.PropertyChanged -= NavigationChanged;
            _navigation = (DataContext as MainWindowViewModel)?.Navigation;
            if (_navigation is not null) _navigation.PropertyChanged += NavigationChanged;
            SendNavigation();
        };
    }

    public void UpdateTouchLayout(bool touch) { }
    public void SaveUiLayout() { }
    public void OpenCacheArea() => OpenOnlineMap();
    public void OpenManageCache() => OpenOnlineMap();
    private void OpenOnlineMap_Click(object? sender, RoutedEventArgs e) => OpenOnlineMap();

    private void OpenOnlineMap()
    {
        SendNavigation(force: true);
        BrowserMapBridge.ShowOnlineMap?.Invoke(UiLanguage.Current, new ApplicationSettingsStore().LoadDarkMap());
    }

    private void NavigationChanged(object? sender, PropertyChangedEventArgs e) => SendNavigation();

    private void SendNavigation(bool force = false)
    {
        var reading = _navigation?.Map ?? default;
        if (!force && reading == _lastReading) return;
        _lastReading = reading;
        BrowserMapBridge.UpdateNavigation?.Invoke(
            reading.Vessel?.Latitude ?? double.NaN, reading.Vessel?.Longitude ?? double.NaN,
            reading.Target?.Latitude ?? double.NaN, reading.Target?.Longitude ?? double.NaN,
            reading.RadiusMeters ?? double.NaN, reading.VesselHeading ?? double.NaN, reading.TargetHeading ?? double.NaN,
            reading.CrossTrack?.Latitude ?? double.NaN, reading.CrossTrack?.Longitude ?? double.NaN,
            reading.CrossTrack?.Metres ?? double.NaN);
    }
}
