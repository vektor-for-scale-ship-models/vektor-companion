using System.Reflection;
using System.Runtime.InteropServices;
using Avalonia;

namespace Vektor.Desktop.Services;

/// <summary>Runtime/build information shown in the window title and Settings > About.</summary>
public static class AppInfo
{
    private static readonly Assembly ProductAssembly = typeof(AppInfo).Assembly;

    public const string ProductName = "Vektor Companion";
    public static string Version => ReadInformationalVersion(ProductAssembly);
    public static string WindowTitle => $"{ProductName} v{Version}";

    public static string HostPlatform => OperatingSystem.IsBrowser() ? "WebAssembly"
        : OperatingSystem.IsAndroid() ? "Android"
        : OperatingSystem.IsWindows() ? "Windows"
        : OperatingSystem.IsLinux() ? "Linux"
        : OperatingSystem.IsMacOS() ? "macOS"
        : "Desktop";

    public static string OperatingSystemDescription => RuntimeInformation.OSDescription.Trim();
    public static string RuntimeDescription => RuntimeInformation.FrameworkDescription;
    public static string ArchitectureDescription =>
        $"{RuntimeInformation.ProcessArchitecture} · OS {RuntimeInformation.OSArchitecture} · {(Environment.Is64BitProcess ? "64-bit" : "32-bit")}";

    public static string AvaloniaVersion => ReadInformationalVersion(typeof(Application).Assembly);

    // Provenance of the official MAVLink definition snapshot bundled with this build.
    // Keep this revision in sync with Assets/MavlinkDefinitions/README.md when updating MAVLink.
    public const string MavlinkRepository = "mavlink/mavlink";
    public const string MavlinkGitRevision = "c409cf690454db6d3e004bd14173bc6c7ff1e0ff";

    private static string ReadInformationalVersion(Assembly assembly)
    {
        var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(informational))
        {
            var plus = informational.IndexOf('+');
            return plus >= 0 ? informational[..plus] : informational;
        }

        var version = assembly.GetName().Version;
        if (version is null) return "—";
        return version.Build >= 0 ? $"{version.Major}.{version.Minor}.{version.Build}" : $"{version.Major}.{version.Minor}";
    }
}
