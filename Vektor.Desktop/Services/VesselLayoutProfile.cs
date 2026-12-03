using System.Text.Json;

namespace Vektor.Desktop.Services;

/// <summary>Purely visual vessel installation geometry, independent of ArduPilot parameters.</summary>
public sealed class VesselLayoutProfile
{
    public int Version { get; set; } = 1;
    public int Configuration { get; set; } = 2;
    public bool Customized { get; set; }
    // Filename inside the application-managed VesselImages directory, never a caller-supplied path.
    public string? ImageAsset { get; set; }
    public double ImageScale { get; set; } = 1;
    // Independent opacity for the background drawing of this vessel configuration.
    public double ImageOpacity { get; set; } = 1;
    public double ImageOffsetX { get; set; }
    public double ImageOffsetY { get; set; }
    public VesselLayoutComponent Vsp1 { get; set; } = new();
    public VesselLayoutComponent Vsp2 { get; set; } = new();
    public VesselLayoutComponent Bow { get; set; } = new() { Enabled = false };
    public VesselLayoutComponent Stern { get; set; } = new() { Enabled = false };

    public VesselLayoutProfile Clone() => JsonSerializer.Deserialize<VesselLayoutProfile>(JsonSerializer.Serialize(this))!;

    public static VesselLayoutProfile Default(int configuration) => configuration switch
    {
        1 => new VesselLayoutProfile
        {
            Configuration = 1,
            Vsp1 = new() { X = 60.0 / 620, Y = 85.0 / 220, LabelX = 9.0 / 620, LabelY = 9.0 / 220 },
            Vsp2 = new() { X = 60.0 / 620, Y = 140.0 / 220, LabelX = 9.0 / 620, LabelY = 200.0 / 220 },
            Bow = new() { X = 490.0 / 620, Y = 110.0 / 220, LabelX = 420.0 / 620, LabelY = 170.0 / 220, Enabled = false },
            Stern = new() { X = 110.0 / 620, Y = 110.0 / 220, LabelX = 55.0 / 620, LabelY = 170.0 / 220, Enabled = false }
        },
        3 => new VesselLayoutProfile
        {
            Configuration = 3,
            Vsp1 = new() { X = 422.0 / 620, Y = 113.0 / 220, LabelX = 467.0 / 620, LabelY = 104.0 / 220 },
            Vsp2 = new() { X = 124.0 / 620, Y = 113.0 / 220, LabelX = 9.0 / 620, LabelY = 104.0 / 220 },
            Bow = new() { X = 480.0 / 620, Y = 110.0 / 220, LabelX = 405.0 / 620, LabelY = 165.0 / 220, Enabled = false },
            Stern = new() { X = 65.0 / 620, Y = 110.0 / 220, LabelX = 30.0 / 620, LabelY = 165.0 / 220, Enabled = false }
        },
        _ => new VesselLayoutProfile
        {
            Configuration = 2,
            Vsp1 = new() { X = 378.0 / 620, Y = 72.0 / 220, LabelX = 339.0 / 620, LabelY = 9.0 / 220 },
            Vsp2 = new() { X = 378.0 / 620, Y = 148.0 / 220, LabelX = 339.0 / 620, LabelY = 195.0 / 220 },
            Bow = new() { X = 490.0 / 620, Y = 110.0 / 220, LabelX = 420.0 / 620, LabelY = 170.0 / 220, Enabled = false },
            Stern = new() { X = 95.0 / 620, Y = 110.0 / 220, LabelX = 40.0 / 620, LabelY = 170.0 / 220, Enabled = false }
        }
    };

    public static VesselLayoutProfile Sanitize(VesselLayoutProfile? input, int configuration)
    {
        var fallback = Default(configuration);
        if (input is null) return fallback;
        return new VesselLayoutProfile
        {
            Version = 1, Configuration = configuration, Customized = input.Customized,
            ImageAsset = VesselLayoutImageStore.ValidAssetName(input.ImageAsset) ? input.ImageAsset : null,
            ImageScale = Limit(input.ImageScale, .5, 2.5, 1),
            ImageOpacity = Limit(input.ImageOpacity, .1, 1, 1),
            ImageOffsetX = Limit(input.ImageOffsetX, -.5, .5, 0),
            ImageOffsetY = Limit(input.ImageOffsetY, -.5, .5, 0),
            Vsp1 = VesselLayoutComponent.Sanitize(input.Vsp1, fallback.Vsp1),
            Vsp2 = VesselLayoutComponent.Sanitize(input.Vsp2, fallback.Vsp2),
            Bow = VesselLayoutComponent.Sanitize(input.Bow, fallback.Bow),
            Stern = VesselLayoutComponent.Sanitize(input.Stern, fallback.Stern)
        };
    }

    internal static double Limit(double value, double min, double max, double fallback) =>
        double.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;
}

public sealed class VesselLayoutComponent
{
    public double X { get; set; } = .5;
    public double Y { get; set; } = .5;
    public double Scale { get; set; } = 1;
    public double Rotation { get; set; }
    public double Opacity { get; set; } = 1;
    // Independent caption position, normalized to the 620x220 vessel canvas.
    public double LabelX { get; set; } = .5;
    public double LabelY { get; set; } = .5;
    public bool Enabled { get; set; } = true;

    public static VesselLayoutComponent Sanitize(VesselLayoutComponent? value, VesselLayoutComponent fallback) => new()
    {
        X = VesselLayoutProfile.Limit(value?.X ?? fallback.X, 0, 1, fallback.X),
        Y = VesselLayoutProfile.Limit(value?.Y ?? fallback.Y, 0, 1, fallback.Y),
        Scale = VesselLayoutProfile.Limit(value?.Scale ?? fallback.Scale, .4, 2, fallback.Scale),
        Rotation = VesselLayoutProfile.Limit(value?.Rotation ?? fallback.Rotation, -180, 180, fallback.Rotation),
        Opacity = VesselLayoutProfile.Limit(value?.Opacity ?? fallback.Opacity, .1, 1, fallback.Opacity),
        LabelX = VesselLayoutProfile.Limit(value?.LabelX ?? fallback.LabelX, 0, 542.0 / 620, fallback.LabelX),
        LabelY = VesselLayoutProfile.Limit(value?.LabelY ?? fallback.LabelY, 0, 200.0 / 220, fallback.LabelY),
        Enabled = value?.Enabled ?? fallback.Enabled
    };
}
