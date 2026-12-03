using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Browser;
using Vektor.Desktop;
using Vektor.Desktop.Services;

[assembly: SupportedOSPlatform("browser")]

namespace Vektor.Browser;

internal static class Program
{
    private static async Task Main(string[] args)
    {
        // Import before the shared App/settings/view model tree is constructed.
        await JSHost.ImportAsync("VektorSerial", "/js/serial.js");
        await JSHost.ImportAsync("VektorFiles", "/js/files.js");
        await JSHost.ImportAsync("VektorMap", "/js/map.js");
        BrowserFileBridge.PickTextAsync = BrowserFilesInterop.PickAsync;
        BrowserFileBridge.SaveTextAsync = BrowserFilesInterop.SaveAsync;
        BrowserMapBridge.ShowOnlineMap = BrowserMapInterop.Show;
        BrowserMapBridge.UpdateNavigation = BrowserMapInterop.UpdateNavigation;
        ApplicationSettingsStore.BrowserSettingsRead = BrowserSerialInterop.LoadSettings;
        ApplicationSettingsStore.BrowserSettingsWrite = BrowserSerialInterop.SaveSettings;
        PlatformSerialPorts.Register(new ChromeWebSerialProvider());

        await AppBuilder.Configure<App>()
            .LogToTrace()
            .StartBrowserAppAsync("out", new BrowserPlatformOptions
            {
                RenderingMode = new[] { BrowserRenderingMode.WebGL2, BrowserRenderingMode.Software2D }
            });
    }
}
