using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Vektor.Desktop.Localization;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Views;

public sealed partial class FirmwareView : UserControl
{
    private readonly DispatcherTimer _discovery = new() { Interval = TimeSpan.FromSeconds(1) };
    private bool _pickerOpen;

    public FirmwareView()
    {
        InitializeComponent();
        _discovery.Tick += (_, _) => RefreshDevices();
        DataContextChanged += (_, _) =>
        {
            if (_discovery.IsEnabled) RefreshDevices();
        };
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (!OperatingSystem.IsWindows()) return;
        RefreshDevices();
        _discovery.Start();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _discovery.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    private async void RefreshDevices()
    {
        if (DataContext is FirmwareViewModel model) await model.RefreshDevicesAsync();
    }

    private async void LoadFirmware_Click(object? sender, RoutedEventArgs e)
    {
        if (_pickerOpen || DataContext is not FirmwareViewModel model || !model.CanChoose ||
            TopLevel.GetTopLevel(this) is not { } topLevel) return;
        _pickerOpen = true;
        try
        {
            var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = UiLanguage.ResourceText("FirmwareLoad"),
                FileTypeFilter = [new FilePickerFileType("Intel HEX (*.hex)") { Patterns = ["*.hex"] }]
            });
            if (files.Count == 1) await model.LoadAsync(files[0].Name, files[0].OpenReadAsync);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            model.PickerFailed(error.Message);
        }
        finally { _pickerOpen = false; }
    }

    private async void FlashFirmware_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is FirmwareViewModel model) await model.FlashAsync();
    }
}
