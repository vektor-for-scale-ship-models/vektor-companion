namespace Vektor.Desktop.Models;

public sealed record DpMapLine(string Color, decimal Width)
{
    internal DpMapLine Normalize(DpMapLine fallback) => new(
        Avalonia.Media.Color.TryParse(Color, out var color) ? $"#{color.R:X2}{color.G:X2}{color.B:X2}" : fallback.Color,
        Math.Clamp(Width, 0.5m, 10));
}

public sealed record DpMapOptions
{
    internal static readonly DpMapOptions Default = new();
    internal const int MaximumSupportedZoom = 24;
    internal const int VesselMiniatureReferenceZoom = 18;
    internal const int MaximumVesselMiniatureSize = 400;
    internal const double WorldResolution = 156543.03392804097;

    public int InitialZoom { get; init; } = 11;
    public int MaximumZoom { get; init; } = 19;
    public bool ShowVesselMiniature { get; init; }
    public bool ShowLiveVspPropellers { get; init; }
    public decimal VesselMiniatureSize { get; init; } = 52;
    public decimal TrackSeconds { get; init; } = 60;
    public decimal TrackSampleSeconds { get; init; } = 0.5m;
    public decimal TrackOpacityPercent { get; init; } = 85;
    public decimal VesselHeadingLength { get; init; } = 38;
    public decimal TargetHeadingLength { get; init; } = 50;
    public decimal ArrowheadLength { get; init; } = 9;
    public decimal ArrowheadHalfWidth { get; init; } = 5;
    public decimal DistanceLabelSize { get; init; } = 12;
    public decimal DistanceLabelOffset { get; init; } = 14;

    public DpMapLine VesselHeading { get; init; } = new("#35AEF2", 2.5m);
    public DpMapLine TargetHeading { get; init; } = new("#F5AF35", 2.5m);
    public DpMapLine TargetRadius { get; init; } = new("#F5AF35", 2);
    public DpMapLine Distance { get; init; } = new("#F5AF35", 1.5m);
    public DpMapLine CrossTrack { get; init; } = new("#C487EF", 2.5m);
    public DpMapLine CrossTrackGuide { get; init; } = new("#F5AF35", 1);
    public DpMapLine RecentTrack { get; init; } = new("#35AEF2", 2);

    internal static double ResolutionForZoom(int zoom) => WorldResolution / Math.Pow(2, zoom);

    internal DpMapOptions Normalize()
    {
        var maxZoom = Math.Clamp(MaximumZoom, 0, MaximumSupportedZoom);
        return this with
        {
            MaximumZoom = maxZoom,
            InitialZoom = Math.Clamp(InitialZoom, 0, maxZoom),
            VesselMiniatureSize = Math.Clamp(VesselMiniatureSize, 24, MaximumVesselMiniatureSize),
            TrackSeconds = Math.Clamp(TrackSeconds, 5, 300),
            TrackSampleSeconds = Math.Clamp(TrackSampleSeconds, 0.1m, 2),
            TrackOpacityPercent = Math.Clamp(TrackOpacityPercent, 5, 100),
            VesselHeadingLength = Math.Clamp(VesselHeadingLength, 15, 160),
            TargetHeadingLength = Math.Clamp(TargetHeadingLength, 15, 160),
            ArrowheadLength = Math.Clamp(ArrowheadLength, 3, 25),
            ArrowheadHalfWidth = Math.Clamp(ArrowheadHalfWidth, 2, 20),
            DistanceLabelSize = Math.Clamp(DistanceLabelSize, 8, 36),
            DistanceLabelOffset = Math.Clamp(DistanceLabelOffset, 0, 60),
            VesselHeading = VesselHeading?.Normalize(Default.VesselHeading) ?? Default.VesselHeading,
            TargetHeading = TargetHeading?.Normalize(Default.TargetHeading) ?? Default.TargetHeading,
            TargetRadius = TargetRadius?.Normalize(Default.TargetRadius) ?? Default.TargetRadius,
            Distance = Distance?.Normalize(Default.Distance) ?? Default.Distance,
            CrossTrack = CrossTrack?.Normalize(Default.CrossTrack) ?? Default.CrossTrack,
            CrossTrackGuide = CrossTrackGuide?.Normalize(Default.CrossTrackGuide) ?? Default.CrossTrackGuide,
            RecentTrack = RecentTrack?.Normalize(Default.RecentTrack) ?? Default.RecentTrack
        };
    }
}
