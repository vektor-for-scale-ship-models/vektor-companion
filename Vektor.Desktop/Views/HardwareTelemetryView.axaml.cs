using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;
using Vektor.Desktop.Services;
using Vektor.Desktop.Models;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Views;

public sealed partial class HardwareTelemetryView : UserControl
{
    public static readonly StyledProperty<int> SlotColumnsProperty =
        AvaloniaProperty.Register<HardwareTelemetryView, int>(nameof(SlotColumns), 1);
    public int SlotColumns { get => GetValue(SlotColumnsProperty); private set => SetValue(SlotColumnsProperty, value); }

    private Button? _anchor;
    private HardwareTelemetryViewModel? _pickerModel;
    private VtelSlotViewModel? _pickerRow;
    private bool _previewAtOpen;

    public HardwareTelemetryView()
    {
        InitializeComponent();
        SizeChanged += (_, _) =>
        {
            // Reserve the outer margins and scrollbar when choosing the column count.
            var split = Bounds.Width >= 1000;
            TelemetrySplit.ColumnDefinitions = new ColumnDefinitions(split ? "*,*" : "*");
            Grid.SetColumn(ProtocolConfigurator, split ? 1 : 0);
            Grid.SetRow(ProtocolConfigurator, split ? 0 : 1);
            SlotColumns = Math.Clamp((int)(((split ? Bounds.Width / 2 : Bounds.Width) - 60) / 208), 1, 6);
            ResizePicker();
        };
        DetachedFromVisualTree += (_, _) => ClosePicker(restoreFocus: false);
        DataContextChanged += (_, _) => ClosePicker(restoreFocus: false);
        TelemetrySourcePicker.AddHandler(KeyDownEvent, Picker_KeyDown, RoutingStrategies.Tunnel);
    }

    private HardwareTelemetryViewModel? Model => (DataContext as HardwareViewModel)?.Telemetry;
    private bool UseSheet => Bounds.Width < 720 || UiPlatform.IsTouchFirst;

    private void OpenPicker_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: VtelSlotViewModel row } button || Model is not { } model) return;
        ClosePicker(restoreFocus: false);
        model.OpenSourcePicker(row);
        _pickerModel = model;
        _pickerRow = row;
        _previewAtOpen = model.IsPreview;
        model.PropertyChanged += PickerModelChanged;
        _anchor = button;
        TelemetryPage.IsEnabled = false;
        TelemetryPickerOverlay.IsVisible = true;
        ResizePicker();

        Dispatcher.UIThread.Post(() =>
        {
            if (_anchor != button) return;
            if (TelemetrySourceList.ItemCount > 0) TelemetrySourceList.ScrollIntoView(0);
            if (UseSheet) TelemetryPickerClose.Focus();
            else TelemetrySourceSearch.Focus();
        }, DispatcherPriority.Loaded);
    }

    private void ResizePicker()
    {
        if (_anchor is null) return;
        var sheet = UseSheet;
        TelemetrySourcePicker.Classes.Set("vtel-touch-picker", sheet);
        TelemetrySourcePicker.HorizontalAlignment = sheet ? HorizontalAlignment.Stretch : HorizontalAlignment.Center;
        TelemetrySourcePicker.VerticalAlignment = sheet ? VerticalAlignment.Bottom : VerticalAlignment.Center;
        TelemetrySourcePicker.MaxWidth = sheet ? 560 : 620;
        TelemetrySourcePicker.BorderThickness = sheet ? new Thickness(1, 1, 1, 0) : new Thickness(1);
        TelemetrySourcePicker.Width = sheet ? double.NaN : Math.Min(620, Math.Max(0, Bounds.Width - 24));
        TelemetrySourcePicker.Height = Math.Min(535, Math.Max(0, Bounds.Height - (sheet ? 0 : 24)));
    }

    private void PickerModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(HardwareTelemetryViewModel.IsPreview) or
                nameof(HardwareTelemetryViewModel.SelectedRow) or nameof(HardwareTelemetryViewModel.VisibleRows) &&
            _pickerModel is { } model && _pickerRow is { } row &&
            (model.IsPreview != _previewAtOpen || !ReferenceEquals(row, model.SelectedRow) ||
             !model.VisibleRows.Contains(row)))
            ClosePicker(restoreFocus: false);
    }

    private void ClosePicker(bool restoreFocus = true)
    {
        if (_anchor is not { } anchor) return;
        _anchor = null;
        if (_pickerModel is { } model) model.PropertyChanged -= PickerModelChanged;
        _pickerModel = null;
        _pickerRow = null;
        TelemetryPickerOverlay.IsVisible = false;
        TelemetryPage.IsEnabled = true;
        if (restoreFocus && anchor.IsEffectivelyVisible) anchor.Focus();
    }

    private void SourceSearch_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || _pickerModel is not { Choices.Count: 1 } model) return;
        model.SelectedChoice = model.Choices[0];
        if (model.CanAssign) TelemetryAssign.Focus();
        e.Handled = true;
    }

    private void SourceList_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || _pickerModel?.CanAssign != true) return;
        TelemetryAssign.Focus();
        e.Handled = true;
    }

    private void Picker_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || TelemetrySourceCategory.IsDropDownOpen) return;
        ClosePicker();
        e.Handled = true;
    }

    private void PickerBackdrop_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (ReferenceEquals(e.Source, TelemetryPickerOverlay)) ClosePicker();
    }

    private void ClosePicker_Click(object? sender, RoutedEventArgs e) => ClosePicker();

    private async void Apply_Click(object? sender, RoutedEventArgs e)
    {
        if (Model is { } model) await model.ApplyAsync();
    }

    private async void Refresh_Click(object? sender, RoutedEventArgs e)
    {
        if (Model is { } model) await model.RefreshAsync();
    }

    private void Assign_Click(object? sender, RoutedEventArgs e)
    {
        if (_pickerModel is not { CanAssign: true } model) return;
        model.AssignSelection();
        ClosePicker();
    }

    private void RevertSlot_Click(object? sender, RoutedEventArgs e)
    {
        _pickerModel?.RevertSelection();
        ClosePicker();
    }

    private void RevertAll_Click(object? sender, RoutedEventArgs e) => Model?.RevertAll();
    private void LongRange_Click(object? sender, RoutedEventArgs e) => Model?.RateParameters?.PrefillTelemetryRates(false);
    private void FastUpdate_Click(object? sender, RoutedEventArgs e) => Model?.RateParameters?.PrefillTelemetryRates(true);
    private async Task SetRateAsync(DeviceParameter parameter)
    {
        if (Model?.RateParameters is not { CanImport: true } parameters) return;
        if (!double.TryParse(parameter.Value, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var rate) ||
            !double.IsFinite(rate) || rate < 0 || rate != Math.Truncate(rate))
        {
            parameter.MarkFailed("Enter a whole number of Hz, or 0 to stop.");
            return;
        }
        await parameters.CommitInlineEditAsync(parameter);
    }

    private async void Rate_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || sender is not TextBox { DataContext: DeviceParameter parameter }) return;
        e.Handled = true;
        await SetRateAsync(parameter);
    }

    private readonly Dictionary<string, string> _lastRates = new(StringComparer.Ordinal);

    private async void ToggleRate_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: DeviceParameter parameter } ||
            Model?.RateParameters is not { CanImport: true }) return;
        if (parameter.IsTelemetryActive)
        {
            _lastRates[parameter.Name] = parameter.ConfirmedValue;
            parameter.Value = "0";
        }
        else if (double.TryParse(parameter.Value, System.Globalization.NumberStyles.Float,
                     System.Globalization.CultureInfo.InvariantCulture, out var draft) && draft == 0)
            parameter.Value = _lastRates.GetValueOrDefault(parameter.Name, "1");
        await SetRateAsync(parameter);
    }

    private void Defaults_Click(object? sender, RoutedEventArgs e) => Model?.RestoreDefaults();
}
