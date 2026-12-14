using Avalonia;
using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Vektor.Desktop.ViewModels;
using Vektor.Desktop.Services;
#if VEKTOR_DESKTOP_HOST
using Vektor.Desktop.Windows;
#endif

using Vektor.Desktop.Localization;
namespace Vektor.Desktop.Views;

public sealed partial class HardwareView : UserControl
{
    public static readonly StyledProperty<int> RpmColumnsProperty =
        AvaloniaProperty.Register<HardwareView, int>(nameof(RpmColumns), 2);
    public int RpmColumns { get => GetValue(RpmColumnsProperty); set => SetValue(RpmColumnsProperty, value); }

    public static readonly StyledProperty<int> EnergyColumnsProperty =
        AvaloniaProperty.Register<HardwareView, int>(nameof(EnergyColumns), 4);
    public int EnergyColumns { get => GetValue(EnergyColumnsProperty); set => SetValue(EnergyColumnsProperty, value); }

    private readonly ApplicationSettingsStore _settingsStore = new();
    private HardwareViewModel? _viewModel;
    private bool _mfd;
    private bool _touch;
    private object? _aliasSheetTarget;
    private Border? _aliasHoldBorder;
    private Point _aliasHoldStart;
    private int _aliasHoldGeneration;
#if VEKTOR_DESKTOP_HOST
    private RcMonitorWindow? _rcMonitorWindow;
    private VirtualRcWindow? _virtualRcWindow;
    private PwmMonitorWindow? _pwmMonitorWindow;
#endif

    public HardwareView()
    {
        AvaloniaXamlLoader.Load(this);
        if (!OperatingSystem.IsWindows())
        {
            this.FindControl<TabControl>("HardwareTabs")!.Items.Remove(this.FindControl<TabItem>("FirmwareTab")!);
            this.FindControl<ComboBox>("HardwareMobileCategory")!.Items.Remove(this.FindControl<ComboBoxItem>("FirmwareCategory")!);
        }
#if VEKTOR_DESKTOP_HOST
        if (this.FindControl<Button>("OpenRcMonitorButton") is { } rcMonitorButton) rcMonitorButton.IsVisible = true;
        if (this.FindControl<Button>("OpenVirtualRcButton") is { } virtualRcButton) virtualRcButton.IsVisible = true;
        if (this.FindControl<Button>("OpenPwmMonitorButton") is { } pwmMonitorButton) pwmMonitorButton.IsVisible = true;
#endif
#if VEKTOR_BROWSER_HOST
        // Chrome cannot open native detached windows. Offer the same live, read-only
        // telemetry in an in-page flyout, sharing the current HardwareViewModel.
        if (this.FindControl<Button>("OpenRcMonitorButton") is { } browserRc) browserRc.IsVisible = true;
        if (this.FindControl<Button>("OpenPwmMonitorButton") is { } browserPwm) browserPwm.IsVisible = true;
#endif
        _mfd = _settingsStore.LoadThemeMode() == "MFD";
        RestoreGrid("SensorsGrid", "Hardware.Sensors");
        RestoreGrid("BusDevicesGrid", "Hardware.BusDevices");
        RestoreGrid("ImuAxesGrid", "Hardware.ImuAxes");
        RestoreGrid("EkfFlagsGrid", "Hardware.EkfFlags");
        RestoreGrid("RcGrid", "Hardware.Rc.Alias1");
        RestoreGrid("PwmGrid", "Hardware.Pwm.Layout4");
        RestoreGrid("StatusTextGrid", "Hardware.StatusText");
        RestoreGrid("StorageGrid", "Hardware.Storage.Layout1");
        foreach (var tableName in new[] { "SensorsGrid", "BusDevicesGrid", "ImuAxesGrid",
            "EkfFlagsGrid", "RcGrid", "PwmGrid", "StatusTextGrid", "StorageGrid" })
            TableKeyboardNavigation.Attach(this.FindControl<DataGrid>(tableName)!);

        DataContextChanged += (_, _) => AttachViewModel();
        AttachViewModel();
        SizeChanged += (_, _) => ApplyMfdLayout();
    }

    public void UpdateMfdLayout(bool mfd)
    {
        _mfd = mfd;
        ApplyMfdLayout();
    }

    public void UpdateTouchLayout(bool touch)
    {
        _touch = touch;
        ApplyMfdLayout();
    }

    private void ApplyMfdLayout()
    {
        RpmColumns = Bounds.Width < 720 ? 1 : 2;
        EnergyColumns = Bounds.Width switch
        {
            < 520 => 1,
            < 1000 => 2,
            _ => 4
        };
        ArrangeTelemetryPanels(this.FindControl<Grid>("ImuLayout"), Bounds.Width < 820);
        ArrangeTelemetryPanels(this.FindControl<Grid>("EkfLayout"), Bounds.Width < 700);
        // The Overview summary was refactored from the old two-column OverviewGrid
        // into four compact cards. Keep this method resilient because it runs from
        // SizeChanged while the Hardware tab is being shown.
        var narrow = (_mfd || _touch) && Bounds.Width < 700;
        var touchNarrow = _touch && Bounds.Width < 700;
        if (this.FindControl<ComboBox>("HardwareMobileCategory") is { } mobileCategory)
            mobileCategory.IsVisible = touchNarrow;
        if (this.FindControl<TabControl>("HardwareTabs") is { } hardwareTabs)
            hardwareTabs.Classes.Set("touch-mobile-tabs", touchNarrow);

        if (this.FindControl<Grid>("SerialManagerGrid") is { } serialGrid && serialGrid.Children.Count >= 2 && serialGrid.ColumnDefinitions.Count >= 3)
        {
            if (narrow)
            {
                serialGrid.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
                serialGrid.ColumnDefinitions[1].Width = new GridLength(0);
                serialGrid.ColumnDefinitions[2].Width = new GridLength(0);
                Grid.SetRow(serialGrid.Children[0], 0);
                Grid.SetColumn(serialGrid.Children[0], 0);
                Grid.SetColumnSpan(serialGrid.Children[0], 3);
                Grid.SetRow(serialGrid.Children[1], 1);
                Grid.SetColumn(serialGrid.Children[1], 0);
                Grid.SetColumnSpan(serialGrid.Children[1], 3);
                if (serialGrid.Children[1] is Control serialEditor) serialEditor.Margin = new Thickness(0, 10, 0, 0);
            }
            else
            {
                serialGrid.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
                serialGrid.ColumnDefinitions[1].Width = new GridLength(14);
                serialGrid.ColumnDefinitions[2].Width = new GridLength(1.45, GridUnitType.Star);
                Grid.SetRow(serialGrid.Children[0], 0);
                Grid.SetColumn(serialGrid.Children[0], 0);
                Grid.SetColumnSpan(serialGrid.Children[0], 1);
                Grid.SetRow(serialGrid.Children[1], 0);
                Grid.SetColumn(serialGrid.Children[1], 2);
                Grid.SetColumnSpan(serialGrid.Children[1], 1);
                if (serialGrid.Children[1] is Control serialEditor) serialEditor.Margin = new Thickness(0);
            }
        }


        if (this.FindControl<Grid>("SerialEditorFieldsGrid") is { } serialFields && serialFields.Children.Count >= 2 && serialFields.ColumnDefinitions.Count >= 3)
        {
            if (narrow)
            {
                serialFields.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
                serialFields.ColumnDefinitions[1].Width = new GridLength(0);
                serialFields.ColumnDefinitions[2].Width = new GridLength(0);
                Grid.SetRow(serialFields.Children[0], 0);
                Grid.SetColumn(serialFields.Children[0], 0);
                Grid.SetColumnSpan(serialFields.Children[0], 3);
                Grid.SetRow(serialFields.Children[1], 1);
                Grid.SetColumn(serialFields.Children[1], 0);
                Grid.SetColumnSpan(serialFields.Children[1], 3);
                if (serialFields.Children[1] is Control baudEditor) baudEditor.Margin = new Thickness(0, 10, 0, 0);
            }
            else
            {
                serialFields.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
                serialFields.ColumnDefinitions[1].Width = new GridLength(18);
                serialFields.ColumnDefinitions[2].Width = new GridLength(1, GridUnitType.Star);
                Grid.SetRow(serialFields.Children[0], 0);
                Grid.SetColumn(serialFields.Children[0], 0);
                Grid.SetColumnSpan(serialFields.Children[0], 1);
                Grid.SetRow(serialFields.Children[1], 0);
                Grid.SetColumn(serialFields.Children[1], 2);
                Grid.SetColumnSpan(serialFields.Children[1], 1);
                if (serialFields.Children[1] is Control baudEditor) baudEditor.Margin = new Thickness(0);
            }
        }

        this.FindControl<HardwareOverviewSummary>("HardwareOverviewCards")?.UpdateCompact(narrow);
    }

    private static void ArrangeTelemetryPanels(Grid? layout, bool stacked)
    {
        if (layout is null) return;

        var primary = layout.Children[0];
        var secondary = layout.Children[1];
        Grid.SetColumnSpan(primary, stacked ? 2 : 1);
        Grid.SetColumn(secondary, stacked ? 0 : 1);
        Grid.SetColumnSpan(secondary, stacked ? 2 : 1);
        Grid.SetRow(secondary, stacked ? 1 : 0);
        layout.RowSpacing = stacked ? 10 : 0;
    }

    public void SaveUiLayout()
    {
        SaveGrid("SensorsGrid", "Hardware.Sensors");
        SaveGrid("BusDevicesGrid", "Hardware.BusDevices");
        SaveGrid("ImuAxesGrid", "Hardware.ImuAxes");
        SaveGrid("EkfFlagsGrid", "Hardware.EkfFlags");
        SaveGrid("RcGrid", "Hardware.Rc.Alias1");
        SaveGrid("PwmGrid", "Hardware.Pwm.Layout4");
        SaveGrid("StatusTextGrid", "Hardware.StatusText");
        SaveGrid("StorageGrid", "Hardware.Storage.Layout1");
        MavlinkInspectorPage?.SaveUiLayout();
        CanExplorerPage?.SaveUiLayout();
    }

    private void RestoreGrid(string controlName, string key)
    {
        if (this.FindControl<DataGrid>(controlName) is { } grid)
            UiLayoutPersistence.RestoreColumns(grid, key, _settingsStore);
    }

    private void SaveGrid(string controlName, string key)
    {
        if (this.FindControl<DataGrid>(controlName) is { } grid)
            UiLayoutPersistence.SaveColumns(grid, key, _settingsStore);
    }

    private void AttachViewModel()
    {
        _viewModel = DataContext as HardwareViewModel;
    }

    private void OpenRcMonitor_Click(object? sender, RoutedEventArgs e)
    {
#if VEKTOR_DESKTOP_HOST
        if (_viewModel is null) return;
        if (_rcMonitorWindow is { } existing)
        {
            existing.Activate();
            return;
        }

        var monitor = new RcMonitorWindow(_viewModel);
        _rcMonitorWindow = monitor;
        monitor.Closed += (_, _) => _rcMonitorWindow = null;
        if (TopLevel.GetTopLevel(this) is Window owner) monitor.Show(owner);
        else monitor.Show();
#elif VEKTOR_BROWSER_HOST
        if (sender is Button trigger && _viewModel is { } hardware)
            BrowserTelemetryMonitorFlyout.ShowRc(trigger, hardware);
#endif
    }

    public event Action? AndroidVirtualRcOpenRequested;
    public event Action? AndroidVirtualRcCloseRequested;

    public void SetAndroidVirtualRcActive(bool active)
    {
        this.FindControl<Button>("OpenVirtualRcButton")!.IsVisible = !active;
        this.FindControl<Button>("CloseVirtualRcButton")!.IsVisible = active;
    }

    private void CloseVirtualRc_Click(object? sender, RoutedEventArgs e) => AndroidVirtualRcCloseRequested?.Invoke();

    private void OpenVirtualRc_Click(object? sender, RoutedEventArgs e)
    {
        if (UiPlatform.IsAndroid)
        {
            AndroidVirtualRcOpenRequested?.Invoke();
            return;
        }
#if VEKTOR_DESKTOP_HOST
        if (_virtualRcWindow is { } existing)
        {
            existing.Activate();
            return;
        }
        if (TopLevel.GetTopLevel(this) is not Window owner ||
            owner.DataContext is not MainWindowViewModel vehicle) return;

        var window = new VirtualRcWindow(vehicle);
        _virtualRcWindow = window;
        window.Closed += (_, _) => _virtualRcWindow = null;
        window.Show(owner);
#endif
    }

    private void OpenPwmMonitor_Click(object? sender, RoutedEventArgs e)
    {
#if VEKTOR_DESKTOP_HOST
        if (_viewModel is null) return;
        if (_pwmMonitorWindow is { } existing)
        {
            existing.Activate();
            return;
        }

        var monitor = new PwmMonitorWindow(_viewModel);
        _pwmMonitorWindow = monitor;
        monitor.Closed += (_, _) => _pwmMonitorWindow = null;
        if (TopLevel.GetTopLevel(this) is Window owner) monitor.Show(owner);
        else monitor.Show();
#elif VEKTOR_BROWSER_HOST
        if (sender is Button trigger && _viewModel is { } hardware)
            BrowserTelemetryMonitorFlyout.ShowPwm(trigger, hardware);
#endif
    }

    private async void ApplySerialPort_Click(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is null) return;
        try { await _viewModel.ApplySelectedSerialPortAsync(); }
        catch (OperationCanceledException) { }
        catch { /* The row and main status surface the verified write failure. */ }
    }

    private void RevertSerialPort_Click(object? sender, RoutedEventArgs e)
    {
        _viewModel?.RevertSelectedSerialPort();
    }

    private async void RebootVehicle_Click(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is not null) await _viewModel.RequestRebootAsync();
    }

    private void AliasCell_DoubleTapped(object? sender, TappedEventArgs e)
    {
        if (UiPlatform.IsTouchFirst || sender is not Border border) return;
        if (!BeginInlineAliasEdit(border)) return;
        e.Handled = true;
    }

    private void AliasCell_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not Border border || !IsAliasTarget(border.DataContext)) return;

        if (!UiPlatform.IsTouchFirst)
        {
            var updateKind = e.GetCurrentPoint(border).Properties.PointerUpdateKind;
            if (updateKind != PointerUpdateKind.RightButtonPressed) return;
            if (BeginInlineAliasEdit(border)) e.Handled = true;
            return;
        }

        _aliasHoldBorder = border;
        _aliasHoldStart = e.GetPosition(border);
        var generation = ++_aliasHoldGeneration;

        // Avalonia 11.3.11 does not expose IsHoldingEnabled to the XAML compiler
        // used by this project. Implement the Android long-press locally instead
        // of depending on that attached property. Do not capture the pointer so
        // normal DataGrid scrolling remains natural on touch devices.
        DispatcherTimer.RunOnce(() =>
        {
            if (generation != _aliasHoldGeneration
                || !ReferenceEquals(_aliasHoldBorder, border)
                || !IsAliasTarget(border.DataContext))
                return;

            ++_aliasHoldGeneration;
            _aliasHoldBorder = null;
            OpenAliasSheet(border.DataContext!);
        }, TimeSpan.FromMilliseconds(650));
    }

    private void AliasCell_PointerMoved(object? sender, PointerEventArgs e)
    {
        if (!UiPlatform.IsTouchFirst
            || sender is not Border border
            || !ReferenceEquals(_aliasHoldBorder, border))
            return;

        var current = e.GetPosition(border);
        var dx = current.X - _aliasHoldStart.X;
        var dy = current.Y - _aliasHoldStart.Y;
        if ((dx * dx) + (dy * dy) <= 144) return; // 12 px movement tolerance.

        ++_aliasHoldGeneration;
        _aliasHoldBorder = null;
    }

    private void AliasCell_PointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!UiPlatform.IsTouchFirst
            || sender is not Border border
            || !ReferenceEquals(_aliasHoldBorder, border))
            return;

        ++_aliasHoldGeneration;
        _aliasHoldBorder = null;
    }


    private bool BeginInlineAliasEdit(Border border)
    {
        if (!TryBeginInlineAliasEdit(border.DataContext)) return false;
        Dispatcher.UIThread.Post(() =>
        {
            var editor = border.GetVisualDescendants().OfType<TextBox>().FirstOrDefault();
            if (editor is null || !editor.IsVisible) return;
            editor.Focus();
            editor.SelectAll();
        });
        return true;
    }

    private bool TryBeginInlineAliasEdit(object? target)
    {
        switch (target)
        {
            case HardwareChannelViewModel channel:
                channel.BeginAliasEdit();
                return true;
            case PwmOutputViewModel output:
                output.BeginAliasEdit();
                return true;
            default:
                return false;
        }
    }

    private static bool IsAliasTarget(object? target) => target is HardwareChannelViewModel or PwmOutputViewModel;

    private void AliasEditor_KeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is not TextBox editor) return;
        if (e.Key == Key.Enter)
        {
            CommitInlineAlias(editor.DataContext);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            CancelInlineAlias(editor.DataContext);
            e.Handled = true;
        }
    }

    private void AliasEditor_LostFocus(object? sender, RoutedEventArgs e)
    {
        if (UiPlatform.IsTouchFirst || sender is not TextBox editor) return;
        if (IsAliasEditing(editor.DataContext)) CommitInlineAlias(editor.DataContext);
    }

    private static bool IsAliasEditing(object? target) => target switch
    {
        HardwareChannelViewModel channel => channel.IsAliasEditing,
        PwmOutputViewModel output => output.IsAliasEditing,
        _ => false
    };

    private void CommitInlineAlias(object? target)
    {
        if (_viewModel is null) return;
        switch (target)
        {
            case HardwareChannelViewModel channel:
                _viewModel.SetEndpointAlias(channel.EndpointKey, channel.AliasDraft);
                break;
            case PwmOutputViewModel output:
                _viewModel.SetEndpointAlias(output.EndpointKey, output.AliasDraft);
                break;
        }
    }

    private static void CancelInlineAlias(object? target)
    {
        switch (target)
        {
            case HardwareChannelViewModel channel: channel.CancelAliasEdit(); break;
            case PwmOutputViewModel output: output.CancelAliasEdit(); break;
        }
    }

    private void OpenAliasSheet(object target)
    {
        if (!IsAliasTarget(target)) return;
        _aliasSheetTarget = target;

        var overlay = this.FindControl<Grid>("AliasRenameOverlay");
        var title = this.FindControl<TextBlock>("AliasSheetTitle");
        var canonical = this.FindControl<TextBlock>("AliasSheetCanonical");
        var editor = this.FindControl<TextBox>("AliasSheetEditor");
        if (overlay is null || title is null || canonical is null || editor is null) return;

        switch (target)
        {
            case HardwareChannelViewModel channel:
                title.Text = UiLanguage.ResourceText("RenameRcInputTitle");
                canonical.Text = channel.Label;
                editor.Text = channel.Alias;
                break;
            case PwmOutputViewModel output:
                title.Text = UiLanguage.ResourceText("RenamePwmOutputTitle");
                canonical.Text = output.Label;
                editor.Text = output.Alias;
                break;
        }

        UpdateAliasSheetCount();
        overlay.IsVisible = true;
        Dispatcher.UIThread.Post(() =>
        {
            editor.Focus();
            editor.SelectAll();
        });
    }

    private void SaveAliasSheet_Click(object? sender, RoutedEventArgs e)
    {
        if (_aliasSheetTarget is null || _viewModel is null) { CloseAliasSheet(); return; }
        var editor = this.FindControl<TextBox>("AliasSheetEditor");
        var value = editor?.Text ?? string.Empty;
        switch (_aliasSheetTarget)
        {
            case HardwareChannelViewModel channel:
                _viewModel.SetEndpointAlias(channel.EndpointKey, value);
                break;
            case PwmOutputViewModel output:
                _viewModel.SetEndpointAlias(output.EndpointKey, value);
                break;
        }
        CloseAliasSheet();
    }

    private void ClearAliasSheet_Click(object? sender, RoutedEventArgs e)
    {
        if (_aliasSheetTarget is null || _viewModel is null) { CloseAliasSheet(); return; }
        switch (_aliasSheetTarget)
        {
            case HardwareChannelViewModel channel:
                _viewModel.SetEndpointAlias(channel.EndpointKey, string.Empty);
                break;
            case PwmOutputViewModel output:
                _viewModel.SetEndpointAlias(output.EndpointKey, string.Empty);
                break;
        }
        CloseAliasSheet();
    }

    private void CancelAliasSheet_Click(object? sender, RoutedEventArgs e) => CloseAliasSheet();

    private void AliasSheetEditor_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            SaveAliasSheet_Click(sender, e);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            CloseAliasSheet();
            e.Handled = true;
        }
    }

    private void AliasSheetEditor_TextChanged(object? sender, TextChangedEventArgs e) => UpdateAliasSheetCount();

    private void UpdateAliasSheetCount()
    {
        var editor = this.FindControl<TextBox>("AliasSheetEditor");
        var count = this.FindControl<TextBlock>("AliasSheetCount");
        if (count is not null) count.Text = $"{Math.Min(editor?.Text?.Length ?? 0, 16)}/16";
    }

    private void AliasOverlayBackdrop_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (ReferenceEquals(e.Source, sender)) CloseAliasSheet();
    }

    private void CloseAliasSheet()
    {
        _aliasSheetTarget = null;
        var overlay = this.FindControl<Grid>("AliasRenameOverlay");
        if (overlay is not null) overlay.IsVisible = false;
    }


    private async void Storage_Loaded(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is { } model) await model.Storage.ActivateAsync();
    }

    private void Storage_Unloaded(object? sender, RoutedEventArgs e) => _viewModel?.Storage.Deactivate();

    private async void StorageRefresh_Click(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is { } model) await model.Storage.RefreshAsync();
    }

    private async void StorageGo_Click(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is { } model) await model.Storage.GoToDraftPathAsync();
    }

    private async void StorageRoot_Click(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is { } model) await model.Storage.GoRootAsync();
    }

    private async void StorageLogs_Click(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is { } model) await model.Storage.GoLogsAsync();
    }

    private async void StorageParameters_Click(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is { } model) await model.Storage.GoParametersAsync();
    }

    private async void StorageUp_Click(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is { } model) await model.Storage.GoUpAsync();
    }

    private async void StorageOpen_Click(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is { } model) await model.Storage.OpenSelectedAsync();
    }

    private async void StorageGrid_DoubleTapped(object? sender, TappedEventArgs e)
    {
        if (_viewModel?.Storage.SelectedEntry is { IsDirectory: true })
            await _viewModel.Storage.OpenSelectedAsync();
    }

    private async void StorageCreateDirectory_Click(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is { } model) await model.Storage.CreateDirectoryAsync();
    }

    private async void StorageDelete_Click(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is { } model) await model.Storage.RequestDeleteSelectedAsync();
    }

    private async void StorageResetSessions_Click(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is { } model) await model.Storage.ResetSessionsAsync();
    }

    private void StorageCancel_Click(object? sender, RoutedEventArgs e) => _viewModel?.Storage.CancelOperation();

    private async void StoragePath_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || _viewModel is null) return;
        e.Handled = true;
        await _viewModel.Storage.GoToDraftPathAsync();
    }

    private async void StorageUpload_Click(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is null || TopLevel.GetTopLevel(this) is not { } topLevel) return;
        try
        {
            var files = await topLevel.StorageProvider.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
            {
                Title = UiLanguage.ResourceText("StorageUploadTitle"),
                AllowMultiple = false
            });
            var file = files.FirstOrDefault();
            if (file is null) return;
            await using var stream = await file.OpenReadAsync();
            await _viewModel.Storage.UploadAsync(stream, file.Name);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
        {
            _viewModel.Storage.ReportClientError($"Could not upload file: {error.Message}");
        }
    }

    private async void StorageDownload_Click(object? sender, RoutedEventArgs e)
    {
        if (_viewModel?.Storage.SelectedEntry is not { IsDirectory: false } selected ||
            TopLevel.GetTopLevel(this) is not { } topLevel) return;
        try
        {
            var file = await topLevel.StorageProvider.SaveFilePickerAsync(new Avalonia.Platform.Storage.FilePickerSaveOptions
            {
                Title = UiLanguage.ResourceText("StorageDownloadTitle"),
                SuggestedFileName = selected.Name,
                ShowOverwritePrompt = true
            });
            if (file is null) return;
            await using var stream = await file.OpenWriteAsync();
            if (stream.CanSeek) stream.SetLength(0);
            await _viewModel.Storage.DownloadSelectedAsync(stream);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
        {
            _viewModel.Storage.ReportClientError($"Could not download file: {error.Message}");
        }
    }

    private async void StartCompassCalibration_Click(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is { } model) await model.Calibration.StartCompassAsync();
    }

    private async void AcceptCompassCalibration_Click(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is { } model) await model.Calibration.AcceptCompassAsync();
    }

    private async void CancelCompassCalibration_Click(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is { } model) await model.Calibration.CancelCompassAsync();
    }

    private async void StartAccelerometerCalibration_Click(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is { } model) await model.Calibration.StartAccelerometerAsync();
    }

    private async void CaptureAccelerometerPosition_Click(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is { } model) await model.Calibration.CaptureAccelerometerAsync();
    }

    private void PauseImuTrends_Click(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is { } model) model.ImuTrendsPaused = !model.ImuTrendsPaused;
    }
}
