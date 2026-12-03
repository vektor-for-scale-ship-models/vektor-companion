using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Vektor.Desktop.Localization;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.Views;

public sealed partial class MainWindow : Window
{
    private const string PlacementKey = "MainWindow";
    private readonly ApplicationSettingsStore _settingsStore = new();
    private bool _allowClose;
    private bool _closePromptOpen;
    private bool _closingAzipodTest;
    private ApplicationSettingsStore.StoredWindowPlacement? _savedPlacement;
    private PixelPoint _lastNormalPosition;
    private Size _lastNormalSize = new(1180, 760);
    private WindowState _stateBeforeFullscreen = WindowState.Normal;

    public MainWindow()
    {
        AvaloniaXamlLoader.Load(this);
        RestoreMainWindowSize();
        Opened += MainWindow_Opened;
        PositionChanged += (_, _) => CaptureNormalPlacement();
        SizeChanged += (_, _) => CaptureNormalPlacement();
        KeyDown += MainWindow_KeyDown;
        Closing += MainWindow_Closing;
    }

    private void RestoreMainWindowSize()
    {
        if (!_settingsStore.LoadRememberMainWindow()) return;
        _savedPlacement = _settingsStore.LoadWindowPlacement(PlacementKey);
        if (_savedPlacement is not { } saved) return;
        Width = Math.Max(MinWidth, saved.Width);
        Height = Math.Max(MinHeight, saved.Height);
        _lastNormalSize = new Size(Width, Height);
        if (saved.HasPosition) _lastNormalPosition = new PixelPoint(saved.X, saved.Y);
        _stateBeforeFullscreen = saved.Maximized ? WindowState.Maximized : WindowState.Normal;
    }

    private void MainWindow_Opened(object? sender, EventArgs e)
    {
        if (_savedPlacement is { HasPosition: true } saved)
        {
            try
            {
                if (Screens.All.Any(screen =>
                    saved.X < screen.WorkingArea.Right - 80 && saved.Y < screen.WorkingArea.Bottom - 60 &&
                    saved.X + Width > screen.WorkingArea.X + 80 && saved.Y + Height > screen.WorkingArea.Y + 60))
                {
                    Position = new PixelPoint(saved.X, saved.Y);
                    WindowStartupLocation = WindowStartupLocation.Manual;
                }
            }
            catch (InvalidOperationException) { }
        }

        CaptureNormalPlacement();
        if (_settingsStore.LoadStartFullscreen())
        {
            _stateBeforeFullscreen = _savedPlacement?.Maximized == true ? WindowState.Maximized : WindowState.Normal;
            Dispatcher.UIThread.Post(() => WindowState = WindowState.FullScreen, DispatcherPriority.Loaded);
        }
        else if (_savedPlacement?.Maximized == true)
        {
            Dispatcher.UIThread.Post(() => WindowState = WindowState.Maximized, DispatcherPriority.Loaded);
        }
    }

    private void CaptureNormalPlacement()
    {
        if (WindowState != WindowState.Normal) return;
        if (Bounds.Width >= MinWidth && Bounds.Height >= MinHeight)
            _lastNormalSize = Bounds.Size;
        _lastNormalPosition = Position;
        _stateBeforeFullscreen = WindowState.Normal;
    }

    private void MainWindow_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.F11) return;
        ToggleFullscreen();
        e.Handled = true;
    }

    private void ToggleFullscreen()
    {
        if (WindowState == WindowState.FullScreen)
        {
            WindowState = _stateBeforeFullscreen == WindowState.Maximized ? WindowState.Maximized : WindowState.Normal;
            return;
        }
        _stateBeforeFullscreen = WindowState == WindowState.Maximized ? WindowState.Maximized : WindowState.Normal;
        WindowState = WindowState.FullScreen;
    }

    private void SaveMainWindowPlacement()
    {
        if (!_settingsStore.LoadRememberMainWindow()) return;
        if (WindowState == WindowState.Normal) CaptureNormalPlacement();
        var maximized = WindowState == WindowState.Maximized ||
                        (WindowState == WindowState.FullScreen && _stateBeforeFullscreen == WindowState.Maximized);
        _settingsStore.SaveWindowPlacement(PlacementKey, new ApplicationSettingsStore.StoredWindowPlacement
        {
            Width = Math.Clamp(_lastNormalSize.Width, MinWidth, 3840),
            Height = Math.Clamp(_lastNormalSize.Height, MinHeight, 2160),
            X = _lastNormalPosition.X,
            Y = _lastNormalPosition.Y,
            HasPosition = true,
            Maximized = maximized
        });
    }

    private async void MainWindow_Closing(object? sender, WindowClosingEventArgs e)
    {
        if (DataContext is ViewModels.MainWindowViewModel firmwareModel && firmwareModel.Hardware.FirmwareUpdater.IsFlashing)
        {
            e.Cancel = true;
            firmwareModel.ReportStatus(UiLanguage.ResourceText("FirmwareWaitBeforeClosing"));
            return;
        }

        if (DataContext is ViewModels.MainWindowViewModel { AzipodTestBusy: true } activeModel)
        {
            e.Cancel = true;
            if (_closingAzipodTest) return;
            _closingAzipodTest = true;
            try { await activeModel.CloseAzipodTestsAsync(); }
            finally { _closingAzipodTest = false; }
            if (IsVisible) Close();
            return;
        }

        if (!_allowClose && DataContext is ViewModels.MainWindowViewModel model && model.ShouldWarnBeforeExit)
        {
            e.Cancel = true;
            if (_closePromptOpen) return;
            _closePromptOpen = true;
            try
            {
                var confirmed = await new ExitConfirmationDialog(model.ExitWarningText).ShowDialog<bool>(this);
                if (!confirmed) return;
                _allowClose = true;
                Close();
            }
            finally
            {
                _closePromptOpen = false;
            }
            return;
        }

        SaveMainWindowPlacement();
        ApplicationSettingsStore.FlushPendingWrites();
    }

    public void OpenDpCacheAreaFromSettings() =>
        this.FindControl<MainView>("ShellView")?.OpenDpCacheAreaFromSettings();

    public void OpenDpManageCacheFromSettings() =>
        this.FindControl<MainView>("ShellView")?.OpenDpManageCacheFromSettings();
}
