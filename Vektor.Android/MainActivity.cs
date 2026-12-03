using Android.App;
using Android.Content.PM;
using Android.OS;
using Avalonia.Android;
using Vektor.Desktop.Services;

namespace Vektor.Android;

[Activity(Label = AppInfo.ProductName, Theme = "@style/VektorTheme", MainLauncher = true,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode)]
public sealed class MainActivity : AvaloniaMainActivity<Vektor.Desktop.App>
{
    private AndroidUsbCdcSerialProvider? _usbSerialProvider;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        // Register before Avalonia creates MainWindowViewModel so attached USB CDC ports
        // are already visible in the normal connection picker on first render.
        _usbSerialProvider = new AndroidUsbCdcSerialProvider(this);
        PlatformSerialPorts.Register(_usbSerialProvider);
        base.OnCreate(savedInstanceState);
        _usbSerialProvider.StartMonitoring();
    }

    protected override void OnPause()
    {
        AndroidRcLifecycle.NotifyPaused();
        base.OnPause();
    }

    protected override void OnDestroy()
    {
        if (_usbSerialProvider is { } provider)
        {
            PlatformSerialPorts.Unregister(provider);
            provider.Dispose();
            _usbSerialProvider = null;
        }
        base.OnDestroy();
    }
}
