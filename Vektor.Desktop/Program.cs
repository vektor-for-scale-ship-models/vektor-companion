using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Threading;
using Vektor.Desktop.Services;

namespace Vektor.Desktop;

internal static class Program
{
    private const string TouchUiArgument = "--touch-ui";

    [STAThread]
    public static int Main(string[] args)
    {
        // Run before diagnostics, display detection and the single-instance gate.
        // An MCP client launches this process with redirected stdin/stdout.
        if (args.Contains("--mcp-stdio"))
            return Services.Mcp.McpDesktopHost.RunStdioBridgeAsync().GetAwaiter().GetResult();

        StartupDiagnostics.RegisterGlobalHandlers();

        if (args.Any(arg => string.Equals(arg, TouchUiArgument, StringComparison.OrdinalIgnoreCase)))
            Environment.SetEnvironmentVariable(UiPlatform.TouchUiEnvironmentVariable, "1");

        if (IsDisplaylessLinuxSession()) return RunHeadlessStartup();

        using var singleInstance = SingleInstanceCoordinator.Acquire();
        if (!singleInstance.IsPrimary)
        {
            singleInstance.SignalPrimary();
            return 0;
        }

        try
        {
            StartupDiagnostics.SetPhase("Starting desktop lifetime");
            return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
        catch (Exception error)
        {
            StartupDiagnostics.ReportFatal(error, showUserMessage: true);
            return 1;
        }
    }

    private static bool IsDisplaylessLinuxSession() =>
        OperatingSystem.IsLinux() &&
        string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DISPLAY")) &&
        string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY"));

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();

    private static AppBuilder BuildHeadlessAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions
            {
                UseHeadlessDrawing = true
            })
            .LogToTrace();

    private static int RunHeadlessStartup()
    {
        try
        {
            StartupDiagnostics.SetPhase("Starting headless startup");
            IClassicDesktopStyleApplicationLifetime? lifetime = null;
            return BuildHeadlessAvaloniaApp()
                .AfterSetup(_ =>
                {
                    DispatcherTimer.RunOnce(() =>
                    {
                        try
                        {
                            if (lifetime?.MainWindow is null)
                                throw new InvalidOperationException("Application startup completed without creating MainWindow.");
                            StartupDiagnostics.SetPhase("Headless MainWindow loaded successfully");
                            lifetime.TryShutdown(0);
                        }
                        catch (Exception error)
                        {
                            StartupDiagnostics.ReportFatal(error, showUserMessage: false);
                            Console.Error.WriteLine(error);
                            lifetime?.TryShutdown(1);
                        }
                    }, TimeSpan.FromMilliseconds(150));
                })
                .StartWithClassicDesktopLifetime([], configuredLifetime =>
                {
                    lifetime = configuredLifetime;
                    configuredLifetime.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                });
        }
        catch (Exception error)
        {
            StartupDiagnostics.ReportFatal(error, showUserMessage: false);
            Console.Error.WriteLine(error);
            return 1;
        }
    }
}
