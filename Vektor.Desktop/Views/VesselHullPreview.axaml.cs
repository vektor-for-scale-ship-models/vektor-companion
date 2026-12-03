using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.Views;

public sealed partial class VesselHullPreview : UserControl
{
    public static readonly StyledProperty<int> ConfigurationProperty =
        AvaloniaProperty.Register<VesselHullPreview, int>(nameof(Configuration), 2);

    private readonly ApplicationSettingsStore _store = new();
    private VesselLayoutProfile? _providedLayout;
    private Bitmap? _customBitmap;
    private string? _loadedImageAsset;

    public VesselHullPreview()
    {
        InitializeComponent();
        PropertyChanged += (_, e) =>
        {
            if (e.Property == ConfigurationProperty && _providedLayout is null) RefreshLayout();
        };
        AttachedToVisualTree += (_, _) =>
        {
            if (_providedLayout is null) ApplicationSettingsStore.VesselLayoutsChanged += RefreshLayout;
            RefreshLayout();
        };
        DetachedFromVisualTree += (_, _) =>
        {
            ApplicationSettingsStore.VesselLayoutsChanged -= RefreshLayout;
            ClearCustomImage();
        };
    }

    public int Configuration
    {
        get => GetValue(ConfigurationProperty);
        set => SetValue(ConfigurationProperty, value);
    }

    internal void ApplyLayout(VesselLayoutProfile layout)
    {
        if (_providedLayout is null) ApplicationSettingsStore.VesselLayoutsChanged -= RefreshLayout;
        _providedLayout = layout;
        RefreshLayout();
    }

    private void RefreshLayout()
    {
        var layout = _providedLayout ?? _store.LoadVesselLayout(Configuration);
        if (_loadedImageAsset != layout.ImageAsset || (_customBitmap is null && layout.ImageAsset is not null))
        {
            ClearCustomImage();
            _loadedImageAsset = layout.ImageAsset;
            _customBitmap = VesselLayoutImageStore.Load(_loadedImageAsset);
            CustomShipImage.Source = _customBitmap;
        }

        var hasCustomImage = _customBitmap is not null;
        CustomShipImage.IsVisible = hasCustomImage;
        AftShipImage.IsVisible = layout.Configuration == 1 && !hasCustomImage;
        VwtShipImage.IsVisible = layout.Configuration == 2 && !hasCustomImage;
        FerryArtwork.IsVisible = layout.Configuration == 3 && !hasCustomImage;
        VesselBackground.Opacity = layout.ImageOpacity;
        VesselBackground.RenderTransform = new TransformGroup
        {
            Children =
            {
                new ScaleTransform(layout.ImageScale, layout.ImageScale),
                new TranslateTransform(layout.ImageOffsetX * Width, layout.ImageOffsetY * Height)
            }
        };
    }

    private void ClearCustomImage()
    {
        CustomShipImage.Source = null;
        _customBitmap?.Dispose();
        _customBitmap = null;
        _loadedImageAsset = null;
    }
}
