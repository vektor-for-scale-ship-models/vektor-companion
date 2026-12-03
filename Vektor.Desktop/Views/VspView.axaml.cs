using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Markup.Xaml;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Vektor.Propeller.Avalonia;
using Vektor.Desktop.Localization;
using Vektor.Desktop.Services;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Views;

public sealed partial class VspView : UserControl
{
    private readonly ApplicationSettingsStore _settingsStore = new();
    private readonly TabControl _vspTabs;
    private readonly ComboBox _mobileCategory;
    private readonly StackPanel _configurationStack;
    private readonly Border _vesselPreviewCard;
    private readonly Border _vsp1Card;
    private readonly Border _vsp2Card;
    private readonly StackPanel _vsp1SettingsPanel;
    private readonly StackPanel _vsp2SettingsPanel;
    private readonly StackPanel _vsp1GraphicStack;
    private readonly StackPanel _vsp2GraphicStack;
    private readonly Viewbox _vsp1Viewbox;
    private readonly Viewbox _vsp2Viewbox;
    private readonly VesselPreviewControl _sharedVesselPreview;
    private readonly VoithSchneiderPropellerControl _vsp1Propeller;
    private readonly VoithSchneiderPropellerControl _vsp2Propeller;
    private readonly CheckBox _vsp1DirectionCheckbox;
    private readonly CheckBox _vsp2DirectionCheckbox;
    private readonly CheckBox _vsp1SectionDirectionCheckbox;
    private readonly CheckBox _vsp2SectionDirectionCheckbox;
    private readonly CheckBox _rollStabilizationGeneralCheckbox;
    private readonly CheckBox _rollStabilizationEnabledCheckbox;
    private readonly Button _vsp1AdvancedButton;
    private readonly Button _vsp2AdvancedButton;
    private MainWindowViewModel? _vehicleViewModel;
    private bool _applyingVehicleValues;
    private bool _changingSection;
    private bool _touch = UiPlatform.IsTouchFirst;

    public VspView()
    {
        AvaloniaXamlLoader.Load(this);
        _vspTabs = this.FindControl<TabControl>("VspTabs")!;
        _mobileCategory = this.FindControl<ComboBox>("VspMobileCategory")!;
        _configurationStack = this.FindControl<StackPanel>("ConfigurationStack")!;
        _vesselPreviewCard = this.FindControl<Border>("VesselPreviewCard")!;
        _vsp1Card = this.FindControl<Border>("Vsp1Card")!;
        _vsp2Card = this.FindControl<Border>("Vsp2Card")!;
        _vsp1SettingsPanel = this.FindControl<StackPanel>("Vsp1SettingsPanel")!;
        _vsp2SettingsPanel = this.FindControl<StackPanel>("Vsp2SettingsPanel")!;
        _vsp1GraphicStack = this.FindControl<StackPanel>("Vsp1GraphicStack")!;
        _vsp2GraphicStack = this.FindControl<StackPanel>("Vsp2GraphicStack")!;
        _vsp1Viewbox = this.FindControl<Viewbox>("Vsp1Viewbox")!;
        _vsp2Viewbox = this.FindControl<Viewbox>("Vsp2Viewbox")!;
        _sharedVesselPreview = this.FindControl<VesselPreviewControl>("SharedVesselPreview")!;
        this.FindControl<Button>("VesselLayoutSettingsShortcut")!.IsVisible = !OperatingSystem.IsBrowser();
        _vsp1Propeller = this.FindControl<VoithSchneiderPropellerControl>("Vsp1Propeller")!;
        _vsp2Propeller = this.FindControl<VoithSchneiderPropellerControl>("Vsp2Propeller")!;
        _sharedVesselPreview.Vsp1MirrorSource = _vsp1Propeller;
        _sharedVesselPreview.Vsp2MirrorSource = _vsp2Propeller;

        _vsp1DirectionCheckbox = this.FindControl<CheckBox>("Vsp1DirectionCheckbox")!;
        _vsp2DirectionCheckbox = this.FindControl<CheckBox>("Vsp2DirectionCheckbox")!;
        _vsp1SectionDirectionCheckbox = this.FindControl<CheckBox>("Vsp1SectionDirectionCheckbox")!;
        _vsp2SectionDirectionCheckbox = this.FindControl<CheckBox>("Vsp2SectionDirectionCheckbox")!;
        _rollStabilizationGeneralCheckbox = this.FindControl<CheckBox>("RollStabilizationGeneralCheckbox")!;
        _rollStabilizationEnabledCheckbox = this.FindControl<CheckBox>("RollStabilizationEnabledCheckbox")!;
        _vsp1AdvancedButton = this.FindControl<Button>("Vsp1AdvancedButton")!;
        _vsp2AdvancedButton = this.FindControl<Button>("Vsp2AdvancedButton")!;

        var section = _settingsStore.LoadVspSectionIndex();
        _vspTabs.SelectedIndex = section;
        _mobileCategory.SelectedIndex = section;
        _vspTabs.SelectionChanged += VspTabsOnSelectionChanged;
        _mobileCategory.SelectionChanged += MobileCategoryOnSelectionChanged;


        _vsp1DirectionCheckbox.Click += (_, _) => SetDirection(_vsp1DirectionCheckbox, _vsp1Propeller);
        _vsp2DirectionCheckbox.Click += (_, _) => SetDirection(_vsp2DirectionCheckbox, _vsp2Propeller);
        _vsp1SectionDirectionCheckbox.Click += (_, _) => SetDirection(_vsp1SectionDirectionCheckbox, _vsp1Propeller);
        _vsp2SectionDirectionCheckbox.Click += (_, _) => SetDirection(_vsp2SectionDirectionCheckbox, _vsp2Propeller);
        _rollStabilizationGeneralCheckbox.Click += (_, _) => WriteRollStabilizationEnabled(_rollStabilizationGeneralCheckbox);
        _rollStabilizationEnabledCheckbox.Click += (_, _) => WriteRollStabilizationEnabled(_rollStabilizationEnabledCheckbox);
        _vsp1AdvancedButton.Click += (_, _) => SelectSection(1);
        _vsp2AdvancedButton.Click += (_, _) => SelectSection(2);

        _vsp1Propeller.PropertyChanged += (_, change) =>
        {
            if (change.Property == VoithSchneiderPropellerControl.DirectionCWProperty)
                SyncDirection(_vsp1Propeller, _vsp1DirectionCheckbox, _vsp1SectionDirectionCheckbox);
            QueueLinkedEdit(1, _vsp1Propeller, change.Property);
        };
        _vsp2Propeller.PropertyChanged += (_, change) =>
        {
            if (change.Property == VoithSchneiderPropellerControl.DirectionCWProperty)
                SyncDirection(_vsp2Propeller, _vsp2DirectionCheckbox, _vsp2SectionDirectionCheckbox);
            QueueLinkedEdit(2, _vsp2Propeller, change.Property);
        };
        SyncDirection(_vsp1Propeller, _vsp1DirectionCheckbox, _vsp1SectionDirectionCheckbox);
        SyncDirection(_vsp2Propeller, _vsp2DirectionCheckbox, _vsp2SectionDirectionCheckbox);

        DataContextChanged += (_, _) => BindVehicleParameters();
        BindVehicleParameters();
        SizeChanged += (_, _) => UpdateResponsiveLayout();
        UiLanguage.Changed += (_, _) =>
        {
            SyncDirection(_vsp1Propeller, _vsp1DirectionCheckbox, _vsp1SectionDirectionCheckbox);
            SyncDirection(_vsp2Propeller, _vsp2DirectionCheckbox, _vsp2SectionDirectionCheckbox);
        };
    }

    private void OpenLayoutSettings_Click(object? sender, RoutedEventArgs e)
    {
        // Open directly with the vessel currently selected on the VSP page.
        this.FindAncestorOfType<MainView>()?.OpenVesselLayoutEditor(_vehicleViewModel?.VesselPreview.VesselConfiguration);
        e.Handled = true;
    }

    public void UpdateTouchLayout(bool touch)
    {
        _touch = touch;
        UpdateResponsiveLayout();
    }

    public void OpenSection(int index) => SelectSection(index);

    private void VspTabsOnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (e.Source != _vspTabs || _changingSection) return;
        var index = Math.Clamp(_vspTabs.SelectedIndex, 0, 4);
        _changingSection = true;
        try
        {
            if (_mobileCategory.SelectedIndex != index) _mobileCategory.SelectedIndex = index;
            _settingsStore.SaveVspSectionIndex(index);
        }
        finally { _changingSection = false; }
    }

    private void MobileCategoryOnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_changingSection || _mobileCategory.SelectedIndex < 0) return;
        SelectSection(_mobileCategory.SelectedIndex);
    }

    private void SelectSection(int index)
    {
        index = Math.Clamp(index, 0, 4);
        _changingSection = true;
        try
        {
            _vspTabs.SelectedIndex = index;
            _mobileCategory.SelectedIndex = index;
            _settingsStore.SaveVspSectionIndex(index);
        }
        finally { _changingSection = false; }
    }

    private void BindVehicleParameters()
    {
        if (_vehicleViewModel is not null)
        {
            _vehicleViewModel.VspParameters.ValuesChanged -= ApplyKnownVehicleValues;
            _vehicleViewModel.PropertyChanged -= VehicleViewModelPropertyChanged;
        }

        _vehicleViewModel = DataContext as MainWindowViewModel;
        if (_vehicleViewModel is null)
        {
            SetRodInteraction(true);
            return;
        }

        _vehicleViewModel.VspParameters.ValuesChanged += ApplyKnownVehicleValues;
        _vehicleViewModel.PropertyChanged += VehicleViewModelPropertyChanged;
        ApplyKnownVehicleValues();
        SetRodInteraction(!_vehicleViewModel.HasHeartbeat);
        ApplyVspRodTelemetry();
    }

    private void VehicleViewModelPropertyChanged(object? sender, PropertyChangedEventArgs change)
    {
        if (_vehicleViewModel is null) return;
        if (change.PropertyName == nameof(MainWindowViewModel.CanEditVehicleConfiguration))
        {
            UpdateRollEditingAvailability();
            return;
        }
        if (change.PropertyName == nameof(MainWindowViewModel.HasHeartbeat))
        {
            SetRodInteraction(!_vehicleViewModel.HasHeartbeat);
            if (!_vehicleViewModel.HasHeartbeat) ResetRodPreviewToCenter();
            else ApplyVspRodTelemetry();
            return;
        }

        if (change.PropertyName is nameof(MainWindowViewModel.Vsp1RodXTelemetry)
            or nameof(MainWindowViewModel.Vsp1RodYTelemetry)
            or nameof(MainWindowViewModel.Vsp2RodXTelemetry)
            or nameof(MainWindowViewModel.Vsp2RodYTelemetry))
            ApplyVspRodTelemetry();
    }

    private void SetRodInteraction(bool enabled)
    {
        _vsp1Propeller.IsRodInteractive = enabled;
        _vsp2Propeller.IsRodInteractive = enabled;
    }

    private void ResetRodPreviewToCenter()
    {
        _vsp1Propeller.RodX = _vsp1Propeller.RodCenterX;
        _vsp1Propeller.RodY = _vsp1Propeller.RodCenterY;
        _vsp2Propeller.RodX = _vsp2Propeller.RodCenterX;
        _vsp2Propeller.RodY = _vsp2Propeller.RodCenterY;
    }

    private void ApplyVspRodTelemetry()
    {
        if (_vehicleViewModel is null || !_vehicleViewModel.HasHeartbeat) return;
        _vsp1Propeller.RodX = _vehicleViewModel.Vsp1RodXTelemetry ?? _vsp1Propeller.RodCenterX;
        _vsp1Propeller.RodY = _vehicleViewModel.Vsp1RodYTelemetry ?? _vsp1Propeller.RodCenterY;
        _vsp2Propeller.RodX = _vehicleViewModel.Vsp2RodXTelemetry ?? _vsp2Propeller.RodCenterX;
        _vsp2Propeller.RodY = _vehicleViewModel.Vsp2RodYTelemetry ?? _vsp2Propeller.RodCenterY;
    }

    private void QueueLinkedEdit(int vsp, VoithSchneiderPropellerControl propeller, AvaloniaProperty property)
    {
        if (_applyingVehicleValues || _vehicleViewModel is null) return;
        var parameters = _vehicleViewModel.VspParameters;
        if (property == VoithSchneiderPropellerControl.RodCenterXProperty)
            parameters.TryEditKnown(vsp, "RodCenterX", propeller.RodCenterX);
        else if (property == VoithSchneiderPropellerControl.RodCenterYProperty)
            parameters.TryEditKnown(vsp, "RodCenterY", propeller.RodCenterY);
        else if (property == VoithSchneiderPropellerControl.LimiterRadiusProperty)
            parameters.TryEditKnown(vsp, "LimiterRadius", propeller.LimiterRadius);
        else if (property == VoithSchneiderPropellerControl.DirectionCWProperty)
            parameters.TryEditKnown(vsp, "Direction", propeller.DirectionCW ? 0 : 1);
    }

    private void ApplyKnownVehicleValues()
    {
        if (_vehicleViewModel is null || _applyingVehicleValues) return;
        _applyingVehicleValues = true;
        try
        {
            ApplyKnownVehicleValues(1, _vsp1Propeller);
            ApplyKnownVehicleValues(2, _vsp2Propeller);

            var hasVrsEnable = _vehicleViewModel.VspParameters.HasParameter("VRS_ENABLE");
            var vrsEnabled = hasVrsEnable &&
                _vehicleViewModel.VspParameters.TryReadGlobal("VRS_ENABLE", out var confirmedVrsEnabled) && confirmedVrsEnabled != 0;
            UpdateRollEditingAvailability();
            _rollStabilizationGeneralCheckbox.IsChecked = vrsEnabled;
            _rollStabilizationEnabledCheckbox.IsChecked = vrsEnabled;
            ApplyVspRodTelemetry();
            UpdateCalibrationParameterHints();
        }
        finally { _applyingVehicleValues = false; }
    }

    private void UpdateCalibrationParameterHints()
    {
        if (_vehicleViewModel is null) return;
        foreach (var unit in new[] { 1, 2 })
        {
            foreach (var setting in new[] { "RodCenterX", "RodCenterY", "LimiterRadius" })
            {
                // Display the actual advertised alias; fallback is only a conventional
                // label for offline previews, never a basis for parameter writes.
                var identifier = _vehicleViewModel.VspParameters.ResolvedKnownParameterName(unit, setting)
                    ?? $"VSP{unit}_{(setting == "RodCenterX" ? "X_C" : setting == "RodCenterY" ? "Y_C" : "LIM")}";
                ParameterHint.SetParameter(this.FindControl<NumericUpDown>($"Vsp{unit}Overview{setting}")!, identifier);
                ParameterHint.SetParameter(this.FindControl<NumericUpDown>($"Vsp{unit}Section{setting}")!, identifier);
            }
        }
    }

    private void UpdateRollEditingAvailability()
    {
        var editable = _vehicleViewModel?.CanEditVehicleConfiguration == true &&
                       _vehicleViewModel.VspParameters.HasParameter("VRS_ENABLE");
        _rollStabilizationGeneralCheckbox.IsEnabled = editable;
        _rollStabilizationEnabledCheckbox.IsEnabled = editable;
    }

    private void ApplyKnownVehicleValues(int vsp, VoithSchneiderPropellerControl propeller)
    {
        var parameters = _vehicleViewModel!.VspParameters;
        if (parameters.TryReadKnown(vsp, "RodCenterX", out var x) && x >= 1000 && x <= 2000)
        {
            var value = (int)Math.Round(x);
            if (propeller.RodCenterX != value) propeller.RodCenterX = value;
        }
        if (parameters.TryReadKnown(vsp, "RodCenterY", out var y) && y >= 1000 && y <= 2000)
        {
            var value = (int)Math.Round(y);
            if (propeller.RodCenterY != value) propeller.RodCenterY = value;
        }
        if (parameters.TryReadKnown(vsp, "LimiterRadius", out var lim) && lim >= 10 && lim <= 250)
        {
            var value = (int)Math.Round(lim);
            if (propeller.LimiterRadius != value) propeller.LimiterRadius = value;
        }
        if (parameters.TryReadKnown(vsp, "Direction", out var direction) && (direction == 0 || direction == 1))
        {
            var clockwise = direction == 0;
            if (propeller.DirectionCW != clockwise) propeller.DirectionCW = clockwise;
            if (vsp == 1) SyncDirection(propeller, _vsp1DirectionCheckbox, _vsp1SectionDirectionCheckbox);
            else SyncDirection(propeller, _vsp2DirectionCheckbox, _vsp2SectionDirectionCheckbox);
        }
    }

    private static void SetDirection(CheckBox checkbox, VoithSchneiderPropellerControl propeller)
    {
        propeller.DirectionCW = checkbox.IsChecked != true;
    }

    private void WriteRollStabilizationEnabled(CheckBox source)
    {
        if (_applyingVehicleValues || _vehicleViewModel?.CanEditVehicleConfiguration != true ||
            !_vehicleViewModel.VspParameters.HasParameter("VRS_ENABLE")) return;
        var enabled = source.IsChecked == true;
        _rollStabilizationGeneralCheckbox.IsChecked = enabled;
        _rollStabilizationEnabledCheckbox.IsChecked = enabled;
        _vehicleViewModel.VspParameters.TryEditGlobal("VRS_ENABLE", enabled ? 1 : 0);
    }

    private void UpdateResponsiveLayout()
    {
        if (Bounds.Width <= 0) return;
        var width = Bounds.Width;
        var touchNarrow = _touch && width < 700;
        _mobileCategory.IsVisible = touchNarrow;
        _vspTabs.Classes.Set("touch-mobile-tabs", touchNarrow);

        var stackedSections = width < 700;
        PositionSectionPair(this.FindControl<Grid>("Vsp1SectionGrid")!, this.FindControl<Border>("Vsp1CalibrationCard")!, this.FindControl<Border>("Vsp1RotationCard")!, stackedSections);
        PositionSectionPair(this.FindControl<Grid>("Vsp2SectionGrid")!, this.FindControl<Border>("Vsp2CalibrationCard")!, this.FindControl<Border>("Vsp2RotationCard")!, stackedSections);
        PositionSectionPair(this.FindControl<Grid>("RollAnglesGrid")!, this.FindControl<Border>("RollVsp1Card")!, this.FindControl<Border>("RollVsp2Card")!, stackedSections);

        var stackedOverview = width < 720;
        Grid.SetColumn(_configurationStack, 0);
        Grid.SetRow(_configurationStack, 0);
        Grid.SetColumnSpan(_configurationStack, stackedOverview ? 2 : 1);
        Grid.SetColumn(_vesselPreviewCard, stackedOverview ? 0 : 1);
        Grid.SetRow(_vesselPreviewCard, stackedOverview ? 1 : 0);
        Grid.SetColumnSpan(_vesselPreviewCard, stackedOverview ? 2 : 1);
        _vesselPreviewCard.Margin = stackedOverview ? new Thickness(0, 12, 0, 0) : new Thickness(12, 0, 0, 0);

        var stackedCards = width < 920;
        Grid.SetColumn(_vsp1Card, 0);
        Grid.SetRow(_vsp1Card, 0);
        Grid.SetColumnSpan(_vsp1Card, stackedCards ? 2 : 1);
        _vsp1Card.Margin = stackedCards ? new Thickness(0) : new Thickness(0, 0, 6, 0);
        Grid.SetColumn(_vsp2Card, stackedCards ? 0 : 1);
        Grid.SetRow(_vsp2Card, stackedCards ? 1 : 0);
        Grid.SetColumnSpan(_vsp2Card, stackedCards ? 2 : 1);
        _vsp2Card.Margin = stackedCards ? new Thickness(0, 12, 0, 0) : new Thickness(6, 0, 0, 0);

        var stackedSettings = width < 550;
        PositionCardContent(_vsp1GraphicStack, _vsp1SettingsPanel, stackedSettings);
        PositionCardContent(_vsp2GraphicStack, _vsp2SettingsPanel, stackedSettings);

        var pageWidth = width - 24;
        var cardWidth = stackedCards ? pageWidth : (pageWidth - 12) / 2;
        var cardInnerWidth = cardWidth - 30;
        var availableForGraphic = stackedSettings ? cardInnerWidth : cardInnerWidth - 168;
        var size = Math.Max(155, Math.Min(320, availableForGraphic));
        SetPropellerSize(_vsp1Viewbox, size);
        SetPropellerSize(_vsp2Viewbox, size);
    }


    private static void PositionSectionPair(Grid grid, Border first, Border second, bool stacked)
    {
        if (grid.ColumnDefinitions.Count >= 3)
            grid.ColumnDefinitions[1].Width = new GridLength(stacked ? 0 : 14);
        Grid.SetColumn(first, 0);
        Grid.SetRow(first, 0);
        Grid.SetColumnSpan(first, stacked ? 3 : 1);
        Grid.SetColumn(second, stacked ? 0 : 2);
        Grid.SetRow(second, stacked ? 1 : 0);
        Grid.SetColumnSpan(second, stacked ? 3 : 1);
        second.Margin = stacked ? new Thickness(0, 12, 0, 0) : new Thickness(0);
    }

    private static void PositionCardContent(Control graphic, StackPanel settings, bool stacked)
    {
        Grid.SetColumn(graphic, 0);
        Grid.SetRow(graphic, 0);
        Grid.SetColumnSpan(graphic, stacked ? 2 : 1);
        Grid.SetColumn(settings, stacked ? 0 : 1);
        Grid.SetRow(settings, stacked ? 1 : 0);
        Grid.SetColumnSpan(settings, stacked ? 2 : 1);
        settings.Margin = stacked ? new Thickness(0, 12, 0, 0) : new Thickness(12, 0, 0, 0);
    }

    private static void SetPropellerSize(Viewbox viewbox, double size)
    {
        viewbox.Width = size;
        viewbox.Height = size;
    }

    private static void SyncDirection(VoithSchneiderPropellerControl propeller, params CheckBox[] checkboxes)
    {
        var isCcw = !propeller.DirectionCW;
        var text = UiLanguage.ResourceText(isCcw ? "VspDirectionCcw" : "VspDirectionCw");
        foreach (var checkbox in checkboxes)
        {
            checkbox.IsChecked = isCcw;
            checkbox.Content = text;
        }
    }
}
