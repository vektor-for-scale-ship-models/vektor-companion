using System.ComponentModel;
using Avalonia.Input;
using Vektor.Desktop.Services;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using ShipPath = Avalonia.Controls.Shapes.Path;
using Vektor.Desktop.ViewModels;
using Vektor.Propeller.Avalonia;

namespace Vektor.Desktop.Views;

/// <summary>
/// The single installation-overview renderer used by the VSP page and Dashboard.
/// A horizontal Vessel tile is therefore literally the same depiction as the VSP
/// installation preview. Vertical mode rotates that same diagram as one unit.
/// </summary>
public sealed partial class VesselPreviewControl : UserControl
{
    public static readonly StyledProperty<bool> IsVerticalProperty =
        AvaloniaProperty.Register<VesselPreviewControl, bool>(nameof(IsVertical));
    public static readonly StyledProperty<bool> Rotate180Property =
        AvaloniaProperty.Register<VesselPreviewControl, bool>(nameof(Rotate180));
    public static readonly StyledProperty<bool> IsMapMiniatureProperty =
        AvaloniaProperty.Register<VesselPreviewControl, bool>(nameof(IsMapMiniature));
    public static readonly StyledProperty<VesselPreviewViewModel?> VesselModelProperty =
        AvaloniaProperty.Register<VesselPreviewControl, VesselPreviewViewModel?>(nameof(VesselModel));
    public static readonly StyledProperty<VoithSchneiderPropellerControl?> Vsp1MirrorSourceProperty =
        AvaloniaProperty.Register<VesselPreviewControl, VoithSchneiderPropellerControl?>(nameof(Vsp1MirrorSource));
    public static readonly StyledProperty<VoithSchneiderPropellerControl?> Vsp2MirrorSourceProperty =
        AvaloniaProperty.Register<VesselPreviewControl, VoithSchneiderPropellerControl?>(nameof(Vsp2MirrorSource));

    private readonly Grid _previewRoot;
    private readonly Border _previewFrame;
    private readonly Canvas _orientationCanvas;
    private readonly Canvas _diagramCanvas;
    private readonly VesselHullPreview _vesselHull;
    private readonly Canvas _editorHandles;
    private readonly Border _vsp1EditHandle, _vsp2EditHandle, _bowEditHandle, _sternEditHandle;
    private readonly Border _vsp1LabelEditHandle, _vsp2LabelEditHandle;
    private readonly Border _bowLabelEditHandle, _sternLabelEditHandle;
    private readonly TextBlock _bowMarkerLabel, _sternMarkerLabel;
    private readonly Canvas _sternThrusterOverlay;
    private VesselLayoutProfile _activeLayout = VesselLayoutProfile.Default(2);
    private readonly ApplicationSettingsStore _layoutStore = new();
    public event Action<string>? LayoutSelected;
    public event Action<string>? LayoutEdited;

    public static readonly StyledProperty<bool> IsEditingLayoutProperty =
        AvaloniaProperty.Register<VesselPreviewControl, bool>(nameof(IsEditingLayout));
    public static readonly StyledProperty<string?> SelectedLayoutPartProperty =
        AvaloniaProperty.Register<VesselPreviewControl, string?>(nameof(SelectedLayoutPart));
    public static readonly StyledProperty<VesselLayoutProfile?> EditingLayoutProperty =
        AvaloniaProperty.Register<VesselPreviewControl, VesselLayoutProfile?>(nameof(EditingLayout));

    public bool IsEditingLayout
    {
        get => GetValue(IsEditingLayoutProperty);
        set => SetValue(IsEditingLayoutProperty, value);
    }
    public VesselLayoutProfile? EditingLayout
    {
        get => GetValue(EditingLayoutProperty);
        set => SetValue(EditingLayoutProperty, value);
    }

    public string? SelectedLayoutPart
    {
        get => GetValue(SelectedLayoutPartProperty);
        set => SetValue(SelectedLayoutPartProperty, value);
    }

    public void RefreshEditingLayout() => UpdateVesselLayout();

    private readonly ShipPath _previewDirectionArrow;
    private readonly Canvas _bowThrusterOverlay;
    private readonly ShipPath _bowThrusterVector;
    private readonly Border _vsp1MiniMarker;
    private readonly Border _vsp2MiniMarker;
    private readonly VoithSchneiderPropellerControl _internalVsp1Source;
    private readonly VoithSchneiderPropellerControl _internalVsp2Source;
    private readonly VoithSchneiderPropellerControl _vsp1MiniPropeller;
    private readonly VoithSchneiderPropellerControl _vsp2MiniPropeller;
    private readonly VoithSchneiderPropellerControl _vsp1MiniForceOverlay;
    private readonly VoithSchneiderPropellerControl _vsp2MiniForceOverlay;
    private readonly TextBlock _vsp1MarkerLabel;
    private readonly TextBlock _vsp2MarkerLabel;
    private VesselPreviewViewModel? _model;

    public VesselPreviewControl()
    {
        AvaloniaXamlLoader.Load(this);
        _previewRoot = this.FindControl<Grid>("PreviewRoot")!;
        _previewFrame = this.FindControl<Border>("PreviewFrame")!;
        _orientationCanvas = this.FindControl<Canvas>("OrientationCanvas")!;
        _diagramCanvas = this.FindControl<Canvas>("DiagramCanvas")!;
        _vesselHull = this.FindControl<VesselHullPreview>("VesselHull")!;
        _sternThrusterOverlay = this.FindControl<Canvas>("SternThrusterOverlay")!;
        _editorHandles = this.FindControl<Canvas>("EditorHandles")!;
        _vsp1EditHandle = this.FindControl<Border>("Vsp1EditHandle")!;
        _vsp2EditHandle = this.FindControl<Border>("Vsp2EditHandle")!;
        _bowEditHandle = this.FindControl<Border>("BowEditHandle")!;
        _sternEditHandle = this.FindControl<Border>("SternEditHandle")!;
        _vsp1LabelEditHandle = this.FindControl<Border>("Vsp1LabelEditHandle")!;
        _vsp2LabelEditHandle = this.FindControl<Border>("Vsp2LabelEditHandle")!;
        _bowLabelEditHandle = this.FindControl<Border>("BowLabelEditHandle")!;
        _sternLabelEditHandle = this.FindControl<Border>("SternLabelEditHandle")!;
        _bowMarkerLabel = this.FindControl<TextBlock>("BowMarkerLabel")!;
        _sternMarkerLabel = this.FindControl<TextBlock>("SternMarkerLabel")!;
        AttachDrag(_vsp1EditHandle, "vsp1");
        AttachDrag(_vsp2EditHandle, "vsp2");
        AttachDrag(_bowEditHandle, "bow");
        AttachDrag(_sternEditHandle, "stern");
        AttachDrag(_vsp1LabelEditHandle, "vsp1-label");
        AttachDrag(_vsp2LabelEditHandle, "vsp2-label");
        AttachDrag(_bowLabelEditHandle, "bow-label");
        AttachDrag(_sternLabelEditHandle, "stern-label");
        _previewDirectionArrow = this.FindControl<ShipPath>("PreviewDirectionArrow")!;
        _bowThrusterOverlay = this.FindControl<Canvas>("BowThrusterOverlay")!;
        _bowThrusterVector = this.FindControl<ShipPath>("BowThrusterVector")!;
        _vsp1MiniMarker = this.FindControl<Border>("Vsp1MiniMarker")!;
        _vsp2MiniMarker = this.FindControl<Border>("Vsp2MiniMarker")!;
        _internalVsp1Source = this.FindControl<VoithSchneiderPropellerControl>("InternalVsp1Source")!;
        _internalVsp2Source = this.FindControl<VoithSchneiderPropellerControl>("InternalVsp2Source")!;
        _vsp1MiniPropeller = this.FindControl<VoithSchneiderPropellerControl>("Vsp1MiniPropeller")!;
        _vsp2MiniPropeller = this.FindControl<VoithSchneiderPropellerControl>("Vsp2MiniPropeller")!;
        _vsp1MiniForceOverlay = this.FindControl<VoithSchneiderPropellerControl>("Vsp1MiniForceOverlay")!;
        _vsp2MiniForceOverlay = this.FindControl<VoithSchneiderPropellerControl>("Vsp2MiniForceOverlay")!;
        _vsp1MarkerLabel = this.FindControl<TextBlock>("Vsp1MarkerLabel")!;
        _vsp2MarkerLabel = this.FindControl<TextBlock>("Vsp2MarkerLabel")!;

        PropertyChanged += (_, change) =>
        {
            if (change.Property == IsVerticalProperty || change.Property == Rotate180Property) UpdateOrientation();
            if (change.Property == VesselModelProperty) BindModel();
            if (change.Property == EditingLayoutProperty || change.Property == IsEditingLayoutProperty) UpdateVesselLayout();
            if (change.Property == IsMapMiniatureProperty)
            {
                _previewFrame.Classes.Set("map-miniature", IsMapMiniature);
                UpdateVesselLayout();
            }
            if (change.Property == SelectedLayoutPartProperty) UpdateEditorHandles();
            if (change.Property == Vsp1MirrorSourceProperty || change.Property == Vsp2MirrorSourceProperty)
                UpdateMirrorSources();
        };

        AttachedToVisualTree += (_, _) =>
        {
            ApplicationSettingsStore.VesselLayoutsChanged -= StoredLayoutsChanged;
            ApplicationSettingsStore.VesselLayoutsChanged += StoredLayoutsChanged;
            UpdateVesselLayout();
        };
        DetachedFromVisualTree += (_, _) =>
        {
            ApplicationSettingsStore.VesselLayoutsChanged -= StoredLayoutsChanged;
        };
        BindModel();
        UpdateMirrorSources();
        UpdateOrientation();
    }

    public bool IsVertical
    {
        get => GetValue(IsVerticalProperty);
        set => SetValue(IsVerticalProperty, value);
    }

    public bool Rotate180
    {
        get => GetValue(Rotate180Property);
        set => SetValue(Rotate180Property, value);
    }

    public bool IsMapMiniature
    {
        get => GetValue(IsMapMiniatureProperty);
        set => SetValue(IsMapMiniatureProperty, value);
    }

    public VesselPreviewViewModel? VesselModel
    {
        get => GetValue(VesselModelProperty);
        set => SetValue(VesselModelProperty, value);
    }

    /// <summary>
    /// Optional exact full-size VSP render source. The VSP page supplies its real
    /// propeller control so the installation preview shares blade phase and all
    /// renderer settings. Dashboard tiles fall back to the internal shared-state
    /// source, so they remain live even when the VSP page is not instantiated.
    /// </summary>
    public VoithSchneiderPropellerControl? Vsp1MirrorSource
    {
        get => GetValue(Vsp1MirrorSourceProperty);
        set => SetValue(Vsp1MirrorSourceProperty, value);
    }

    public VoithSchneiderPropellerControl? Vsp2MirrorSource
    {
        get => GetValue(Vsp2MirrorSourceProperty);
        set => SetValue(Vsp2MirrorSourceProperty, value);
    }

    private void BindModel()
    {
        if (_model is not null) _model.PropertyChanged -= ModelPropertyChanged;
        _model = VesselModel;

        // Both internal sources and the visible diagram consume one identical model.
        // Keep the UserControl's inherited DataContext untouched so the VesselModel
        // binding continues to resolve against MainWindowViewModel.
        _previewRoot.DataContext = _model;
        if (_model is not null) _model.PropertyChanged += ModelPropertyChanged;
        UpdateVesselLayout();
    }

    private void ModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(VesselPreviewViewModel.VesselConfiguration))
            UpdateVesselLayout();
        else if (e.PropertyName is nameof(VesselPreviewViewModel.ShowBowThruster)
                 or nameof(VesselPreviewViewModel.BowThrusterInstalled)
                 or nameof(VesselPreviewViewModel.BowThrusterOutputUs)
                 or nameof(VesselPreviewViewModel.BowThrusterVisualAmplitude))
            UpdateBowThruster();
    }

    private void UpdateMirrorSources()
    {
        var source1 = Vsp1MirrorSource ?? _internalVsp1Source;
        var source2 = Vsp2MirrorSource ?? _internalVsp2Source;
        _vsp1MiniPropeller.MirrorSource = source1;
        _vsp2MiniPropeller.MirrorSource = source2;
        _vsp1MiniForceOverlay.MirrorSource = source1;
        _vsp2MiniForceOverlay.MirrorSource = source2;
    }

    private void UpdateOrientation()
    {
        _orientationCanvas.RenderTransformOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative);
        _orientationCanvas.RenderTransform = Rotate180 ? new RotateTransform { Angle = 180 } : null;
        if (IsVertical)
        {
            _orientationCanvas.Width = 220;
            _orientationCanvas.Height = 620;
            Canvas.SetLeft(_diagramCanvas, 220);
            Canvas.SetTop(_diagramCanvas, 0);
            _diagramCanvas.RenderTransform = new RotateTransform { Angle = 90 };
        }
        else
        {
            _orientationCanvas.Width = 620;
            _orientationCanvas.Height = 220;
            Canvas.SetLeft(_diagramCanvas, 0);
            Canvas.SetTop(_diagramCanvas, 0);
            _diagramCanvas.RenderTransform = null;
        }
    }

    private void StoredLayoutsChanged() => UpdateVesselLayout();

    private void UpdateVesselLayout()
    {
        var configuration = EditingLayout?.Configuration ?? _model?.VesselConfiguration ?? 2;
        _activeLayout = EditingLayout ?? _layoutStore.LoadVesselLayout(configuration);
        _vesselHull.ApplyLayout(_activeLayout);
        var isCustom = _activeLayout.Customized || IsEditingLayout;
        var isVwt = configuration == 2;
        var isFerry = configuration == 3;
        _vsp1MiniMarker.Width = _vsp1MiniMarker.Height = 52;
        _vsp2MiniMarker.Width = _vsp2MiniMarker.Height = 52;
        _vsp1MiniMarker.CornerRadius = _vsp2MiniMarker.CornerRadius = new CornerRadius(26);
        _vsp1MiniMarker.RenderTransform = new RotateTransform(90);
        _vsp2MiniMarker.RenderTransform = new RotateTransform(90);
        _previewDirectionArrow.Data = Geometry.Parse("M 578,110 L 613,110 M 601,99 L 613,110 L 601,121");

        if (isFerry)
        {
            PlaceMarker(_vsp1MiniMarker, _vsp1MiniForceOverlay, _vsp1MarkerLabel, 422, 113, 467, 104, TextAlignment.Left);
            PlaceMarker(_vsp2MiniMarker, _vsp2MiniForceOverlay, _vsp2MarkerLabel, 124, 113, 9, 104, TextAlignment.Right);
        }
        else if (isVwt)
        {
            PlaceMarker(_vsp1MiniMarker, _vsp1MiniForceOverlay, _vsp1MarkerLabel, 378, 72, 339, 9, TextAlignment.Center);
            PlaceMarker(_vsp2MiniMarker, _vsp2MiniForceOverlay, _vsp2MarkerLabel, 378, 148, 339, 195, TextAlignment.Center);
        }
        else
        {
            PlaceMarker(_vsp1MiniMarker, _vsp1MiniForceOverlay, _vsp1MarkerLabel, 60, 85, 9, 9, TextAlignment.Right);
            PlaceMarker(_vsp2MiniMarker, _vsp2MiniForceOverlay, _vsp2MarkerLabel, 60, 140, 9, 200, TextAlignment.Right);
        }

        if (isCustom)
        {
            PlaceConfiguredMarker(_vsp1MiniMarker, _vsp1MiniForceOverlay, _vsp1MarkerLabel,
                _activeLayout.Vsp1, configuration == 1 ? TextAlignment.Right : configuration == 3 ? TextAlignment.Left : TextAlignment.Center);
            PlaceConfiguredMarker(_vsp2MiniMarker, _vsp2MiniForceOverlay, _vsp2MarkerLabel,
                _activeLayout.Vsp2, configuration == 3 || configuration == 1 ? TextAlignment.Right : TextAlignment.Center);
        }
        // Keep captions fully legible even when a propulsion symbol is translucent.
        _vsp1MiniMarker.Opacity = _vsp1MiniForceOverlay.Opacity = _activeLayout.Vsp1.Opacity;
        _vsp2MiniMarker.Opacity = _vsp2MiniForceOverlay.Opacity = _activeLayout.Vsp2.Opacity;
        var showLabels = !IsEditingLayout && !IsMapMiniature;
        _vsp1MarkerLabel.IsVisible = _vsp2MarkerLabel.IsVisible = showLabels;
        _previewDirectionArrow.IsVisible = !IsMapMiniature;
        UpdateBowThruster();
        var stern = _activeLayout.Stern;
        _sternThrusterOverlay.IsVisible = stern.Enabled;
        _sternThrusterOverlay.Opacity = stern.Opacity;
        if (stern.Enabled)
        {
            _sternThrusterOverlay.RenderTransformOrigin = new RelativePoint(.5, .5, RelativeUnit.Relative);
            _sternThrusterOverlay.RenderTransform = new TransformGroup { Children =
            {
                new ScaleTransform(stern.Scale, stern.Scale), new RotateTransform(stern.Rotation)
            }};
            Canvas.SetLeft(_sternThrusterOverlay, stern.X * 620 - 24);
            Canvas.SetTop(_sternThrusterOverlay, stern.Y * 220 - 37);
        }
        // Thruster labels belong to their symbols. Keep the factory drawing unchanged;
        // only user-configured layouts show captions for enabled tunnel thrusters.
        _bowMarkerLabel.IsVisible = showLabels && isCustom && _activeLayout.Bow.Enabled;
        _sternMarkerLabel.IsVisible = showLabels && isCustom && stern.Enabled;
        Canvas.SetLeft(_bowMarkerLabel, Math.Clamp(_activeLayout.Bow.LabelX * 620, 0, 504));
        Canvas.SetTop(_bowMarkerLabel, Math.Clamp(_activeLayout.Bow.LabelY * 220, 0, 198));
        Canvas.SetLeft(_sternMarkerLabel, Math.Clamp(stern.LabelX * 620, 0, 504));
        Canvas.SetTop(_sternMarkerLabel, Math.Clamp(stern.LabelY * 220, 0, 198));
        UpdateEditorHandles();
    }

    private static void PlaceConfiguredMarker(Border mini, VoithSchneiderPropellerControl overlay,
        TextBlock label, VesselLayoutComponent component, TextAlignment alignment)
    {
        var x = component.X * 620;
        var y = component.Y * 220;
        mini.Width = mini.Height = 52 * component.Scale;
        mini.CornerRadius = new CornerRadius(26 * component.Scale);
        mini.RenderTransform = new RotateTransform(90 + component.Rotation);
        PlaceMarker(mini, overlay, label, x, y,
            Math.Clamp(component.LabelX * 620, 0, 542),
            Math.Clamp(component.LabelY * 220, 0, 200), alignment);
    }

    private void UpdateEditorHandles()
    {
        _editorHandles.IsVisible = IsEditingLayout;
        if (!IsEditingLayout) return;
        PositionHandle(_vsp1EditHandle, _activeLayout.Vsp1);
        PositionHandle(_vsp2EditHandle, _activeLayout.Vsp2);
        _bowEditHandle.IsVisible = _activeLayout.Bow.Enabled;
        _sternEditHandle.IsVisible = _activeLayout.Stern.Enabled;
        PositionHandle(_bowEditHandle, _activeLayout.Bow);
        PositionHandle(_sternEditHandle, _activeLayout.Stern);
        PositionLabelHandle(_vsp1LabelEditHandle, _activeLayout.Vsp1);
        PositionLabelHandle(_vsp2LabelEditHandle, _activeLayout.Vsp2);
        _bowLabelEditHandle.IsVisible = _activeLayout.Bow.Enabled;
        _sternLabelEditHandle.IsVisible = _activeLayout.Stern.Enabled;
        PositionLabelHandle(_bowLabelEditHandle, _activeLayout.Bow);
        PositionLabelHandle(_sternLabelEditHandle, _activeLayout.Stern);
        if (_vsp1LabelEditHandle.Child is TextBlock firstCaption)
            firstCaption.TextAlignment = _vsp1MarkerLabel.TextAlignment;
        if (_vsp2LabelEditHandle.Child is TextBlock secondCaption)
            secondCaption.TextAlignment = _vsp2MarkerLabel.TextAlignment;

        // Both ends of a symbol/label pair illuminate on selection. The selected
        // handle gets the strong outline, while its companion gets a softer one.
        // This is visual-only and does not affect the underlying propulsion state.
        foreach (var (part, symbol, label) in new[]
        {
            ("vsp1", _vsp1EditHandle, _vsp1LabelEditHandle),
            ("vsp2", _vsp2EditHandle, _vsp2LabelEditHandle),
            ("bow", _bowEditHandle, _bowLabelEditHandle),
            ("stern", _sternEditHandle, _sternLabelEditHandle)
        })
        {
            var selectedSymbol = SelectedLayoutPart == part;
            var selectedLabel = SelectedLayoutPart == part + "-label";
            HighlightHandle(symbol, selectedSymbol, selectedLabel, isLabel: false);
            HighlightHandle(label, selectedLabel, selectedSymbol, isLabel: true);
        }
    }

    private static void HighlightHandle(Border handle, bool active, bool linked, bool isLabel)
    {
        handle.BorderThickness = new Thickness(active ? 3 : linked ? 2.5 : 1);
        handle.BorderBrush = new SolidColorBrush(Color.Parse(active ? "#FFE5A1" :
            linked ? "#70D9F9" : isLabel ? "#D88C36" : "#65C9F6"));
        handle.Background = new SolidColorBrush(Color.Parse(active ? "#99523713" :
            linked ? "#5550B7CD" : isLabel ? "#771F1F1F" : "#3265C9F6"));
        handle.Opacity = active || linked ? 1 : .72;
    }

    private static void PositionLabelHandle(Border handle, VesselLayoutComponent component)
    {
        Canvas.SetLeft(handle, Math.Clamp(component.LabelX * 620, 0, 620 - handle.Width));
        Canvas.SetTop(handle, Math.Clamp(component.LabelY * 220, 0, 220 - handle.Height));
    }

    private static void PositionHandle(Border handle, VesselLayoutComponent component)
    {
        Canvas.SetLeft(handle, component.X * 620 - handle.Width / 2);
        Canvas.SetTop(handle, component.Y * 220 - handle.Height / 2);
    }

    private void AttachDrag(Border handle, string id)
    {
        handle.PointerPressed += (_, e) =>
        {
            if (!IsEditingLayout || EditingLayout is null) return;
            e.Pointer.Capture(handle);
            LayoutSelected?.Invoke(id);
            e.Handled = true;
        };
        handle.PointerMoved += (_, e) =>
        {
            if (!IsEditingLayout || EditingLayout is null || e.Pointer.Captured != handle) return;
            var component = id switch
            {
                "vsp1" or "vsp1-label" => EditingLayout.Vsp1,
                "vsp2" or "vsp2-label" => EditingLayout.Vsp2,
                "bow" or "bow-label" => EditingLayout.Bow, _ => EditingLayout.Stern
            };
            var point = e.GetPosition(_diagramCanvas);
            if (id.EndsWith("-label", StringComparison.Ordinal))
            {
                // Pointer tracks the label's centre while storing top-left coordinates.
                component.LabelX = Math.Clamp((point.X - handle.Width / 2) / 620, 0, (620 - handle.Width) / 620);
                component.LabelY = Math.Clamp((point.Y - handle.Height / 2) / 220, 0, (220 - handle.Height) / 220);
            }
            else
            {
                component.X = Math.Clamp(point.X / 620, 0, 1);
                component.Y = Math.Clamp(point.Y / 220, 0, 1);
            }
            EditingLayout.Customized = true;
            UpdateVesselLayout();
            LayoutEdited?.Invoke(id);
            e.Handled = true;
        };
        handle.PointerReleased += (_, e) =>
        {
            if (e.Pointer.Captured == handle) e.Pointer.Capture(null);
        };
    }

    private void UpdateBowThruster()
    {
        var model = _model;
        var visible = _activeLayout.Customized || IsEditingLayout
            ? _activeLayout.Bow.Enabled
            : model?.ShowBowThruster == true;
        _bowThrusterOverlay.IsVisible = visible;
        _bowThrusterOverlay.Opacity = _activeLayout.Bow.Opacity;
        if (!visible || model is null)
        {
            _bowThrusterVector.IsVisible = false;
            return;
        }

        // Position is visual only. THR_BOW_DST remains a firmware parameter;
        // THRBOW_PWM drives the internal arrow only for the actual AFT installation.
        var bow = _activeLayout.Bow;
        _bowThrusterOverlay.RenderTransformOrigin = new RelativePoint(.5, .5, RelativeUnit.Relative);
        _bowThrusterOverlay.RenderTransform = new TransformGroup { Children =
        {
            new ScaleTransform(bow.Scale, bow.Scale), new RotateTransform(bow.Rotation)
        }};
        Canvas.SetLeft(_bowThrusterOverlay, bow.X * 620 - 24);
        Canvas.SetTop(_bowThrusterOverlay, bow.Y * 220 - 37);

        var amplitude = model.BowThrusterVisualAmplitude;
        if (!model.ShowBowThruster || !model.HasBowThrusterTelemetry || Math.Abs(amplitude) < 0.015)
        {
            _bowThrusterVector.IsVisible = false;
            return;
        }

        const double x = 24.0;
        const double startY = 37.0;
        var length = 28.0 * Math.Abs(amplitude);
        var endY = startY + (amplitude > 0 ? -length : length);
        var headOffset = amplitude > 0 ? 6.0 : -6.0;
        _bowThrusterVector.Data = Geometry.Parse(FormattableString.Invariant(
            $"M {x:F2},{startY:F2} L {x:F2},{endY:F2} M {x - 6:F2},{endY + headOffset:F2} L {x:F2},{endY:F2} L {x + 6:F2},{endY + headOffset:F2}"));
        _bowThrusterVector.IsVisible = true;
    }

    private static void PlaceMarker(Border mini, VoithSchneiderPropellerControl vectorOverlay,
                                    TextBlock label, double centerX, double centerY,
                                    double labelX, double labelY, TextAlignment textAlignment)
    {
        Canvas.SetLeft(mini, centerX - mini.Width / 2);
        Canvas.SetTop(mini, centerY - mini.Height / 2);
        vectorOverlay.PreviewAnchorX = centerX;
        vectorOverlay.PreviewAnchorY = centerY;
        Canvas.SetLeft(label, labelX);
        Canvas.SetTop(label, labelY);
        label.TextAlignment = textAlignment;
    }
}
