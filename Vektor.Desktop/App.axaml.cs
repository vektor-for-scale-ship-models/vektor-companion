using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Vektor.Desktop.Services;
using Vektor.Desktop.ViewModels;
using Vektor.Desktop.Views;

namespace Vektor.Desktop;

public sealed partial class App : Application
{
    public override void Initialize()
    {
        StartupDiagnostics.SetPhase("Loading App.axaml");
        AvaloniaXamlLoader.Load(this);
        Resources["VektorUiFontFamily"] = FontManager.Current.DefaultFontFamily;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        StartupDiagnostics.SetPhase("Loading application settings and language");
        var settings = new ApplicationSettingsStore();
        Localization.UiLanguage.Apply(settings.LoadLanguage());
        StartupDiagnostics.SetPhase("Applying appearance settings");
        RequestedThemeVariant = settings.LoadThemeMode() switch
        {
            "Dark" => ThemeVariant.Dark,
            "MFD" => MfdAppearance.Variant,
            "System" => ThemeVariant.Default,
            _ => ThemeVariant.Light
        };
        StandardAppearance.Apply(false, settings.LoadStandardAccent(false));
        StandardAppearance.Apply(true, settings.LoadStandardAccent(true));
        StandardAppearance.ApplyPitchBlack(settings.LoadPitchBlackDarkMode());
        MfdAppearance.Apply(settings.LoadMfdAccent());
        UiDensityAppearance.Apply(settings.LoadUiDensity());
        UiTextScaleAppearance.Apply(settings.LoadUiTextScalePercent());
        PageHeaderAppearance.Apply(settings.LoadCompactPageHeaders(), settings.LoadShowSpecialistHeaders());
        ParameterHint.SetEnabled(settings.LoadShowParameterHoverHints());
        UiFontFamilyAppearance.Apply(settings.LoadUiFontFamilyMode());

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            StartupDiagnostics.SetPhase("Creating MainWindow and view tree");
            desktop.MainWindow = new MainWindow
            {
                DataContext = new MainWindowViewModel()
            };
#if VEKTOR_DESKTOP_HOST
            var desktopModel = (MainWindowViewModel)desktop.MainWindow.DataContext!;
            if (desktop.Args?.Contains("--enable-mcp") == true)
            {
                desktopModel.Settings.McpEnabled = true;
            }
            desktop.Exit += (_, _) => desktopModel.Settings.McpEnabled = false;
            SingleInstanceCoordinator.Current?.SetActivationHandler(() => Dispatcher.UIThread.Post(() =>
            {
                if (desktop.MainWindow is not { } window) return;
                if (window.WindowState == Avalonia.Controls.WindowState.Minimized) window.WindowState = Avalonia.Controls.WindowState.Normal;
                if (!window.IsVisible) window.Show();
                window.Activate();
            }));
#endif
            desktop.Exit += (_, _) => ApplicationSettingsStore.FlushPendingWrites();
        }
        else if (ApplicationLifetime is ISingleViewApplicationLifetime mobile)
        {
            StartupDiagnostics.SetPhase("Creating mobile view tree");
            mobile.MainView = new MainView
            {
                DataContext = new MainWindowViewModel()
            };
        }

        StartupDiagnostics.SetPhase("Completing Avalonia initialization");
        base.OnFrameworkInitializationCompleted();
        StartupDiagnostics.SetPhase("Running");
    }
}
