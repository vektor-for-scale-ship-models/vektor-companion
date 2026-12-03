using Avalonia.Media;
using Vektor.Desktop.Localization;
using Vektor.Desktop.Models;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

public sealed class DpMapSettingsViewModel : ViewModelBase
{
    private readonly ApplicationSettingsStore _store;

    internal DpMapSettingsViewModel(ApplicationSettingsStore store)
    {
        _store = store;
        Options = store.LoadDpMapOptions();
        Numbers =
        [
            Number("DpMapTrackSeconds", 5, 300, 5, o => o.TrackSeconds, (o, v) => o with { TrackSeconds = v }),
            Number("DpMapTrackSampleSeconds", 0.1m, 2, 0.1m, o => o.TrackSampleSeconds, (o, v) => o with { TrackSampleSeconds = v }),
            Number("DpMapTrackOpacity", 5, 100, 5, o => o.TrackOpacityPercent, (o, v) => o with { TrackOpacityPercent = v }),
            Number("DpMapVesselHeadingLength", 15, 160, 1, o => o.VesselHeadingLength, (o, v) => o with { VesselHeadingLength = v }),
            Number("DpMapTargetHeadingLength", 15, 160, 1, o => o.TargetHeadingLength, (o, v) => o with { TargetHeadingLength = v }),
            Number("DpMapArrowheadLength", 3, 25, 1, o => o.ArrowheadLength, (o, v) => o with { ArrowheadLength = v }),
            Number("DpMapArrowheadWidth", 4, 40, 2, o => o.ArrowheadHalfWidth * 2, (o, v) => o with { ArrowheadHalfWidth = v / 2 }),
            Number("DpMapLabelSize", 8, 36, 1, o => o.DistanceLabelSize, (o, v) => o with { DistanceLabelSize = v }),
            Number("DpMapLabelOffset", 0, 60, 1, o => o.DistanceLabelOffset, (o, v) => o with { DistanceLabelOffset = v })
        ];
        Lines =
        [
            Line("DpMapVesselHeading", o => o.VesselHeading, (o, v) => o with { VesselHeading = v }),
            Line("DpMapTargetHeading", o => o.TargetHeading, (o, v) => o with { TargetHeading = v }),
            Line("DpMapTargetRadius", o => o.TargetRadius, (o, v) => o with { TargetRadius = v }),
            Line("DpMapDistanceLine", o => o.Distance, (o, v) => o with { Distance = v }),
            Line("DpMapCrossTrack", o => o.CrossTrack, (o, v) => o with { CrossTrack = v }),
            Line("DpMapCrossTrackGuide", o => o.CrossTrackGuide, (o, v) => o with { CrossTrackGuide = v }),
            Line("DpMapRecentTrack", o => o.RecentTrack, (o, v) => o with { RecentTrack = v })
        ];
    }

    internal DpMapOptions Options { get; private set; }
    internal event EventHandler? Changed;
    public IReadOnlyList<NumberSetting> Numbers { get; }
    public IReadOnlyList<LineSetting> Lines { get; }
    public bool IsSupported => !OperatingSystem.IsBrowser();
    public int ZoomLimit => DpMapOptions.MaximumSupportedZoom;
    public int VesselMiniatureSizeLimit => DpMapOptions.MaximumVesselMiniatureSize;
    public int InitialZoom
    {
        get => Options.InitialZoom;
        set => Update(Options with { InitialZoom = value });
    }
    public int MaximumZoom
    {
        get => Options.MaximumZoom;
        set => Update(Options with { MaximumZoom = value });
    }
    public bool ShowVesselMiniature
    {
        get => Options.ShowVesselMiniature;
        set => Update(Options with { ShowVesselMiniature = value });
    }
    public bool ShowLiveVspPropellers
    {
        get => Options.ShowLiveVspPropellers;
        set => Update(Options with { ShowLiveVspPropellers = value });
    }
    public decimal VesselMiniatureSize
    {
        get => Options.VesselMiniatureSize;
        set => Update(Options with { VesselMiniatureSize = value });
    }

    internal void RefreshLanguage()
    {
        foreach (var number in Numbers) number.Refresh();
        foreach (var line in Lines) line.Refresh();
    }

    private void Update(DpMapOptions options)
    {
        var next = options.Normalize();
        if (next == Options) return;
        var previous = Options;
        _store.SaveDpMapOptions(next);
        Options = next;
        if (previous.InitialZoom != next.InitialZoom) OnPropertyChanged(nameof(InitialZoom));
        if (previous.MaximumZoom != next.MaximumZoom) OnPropertyChanged(nameof(MaximumZoom));
        if (previous.ShowVesselMiniature != next.ShowVesselMiniature) OnPropertyChanged(nameof(ShowVesselMiniature));
        if (previous.ShowLiveVspPropellers != next.ShowLiveVspPropellers) OnPropertyChanged(nameof(ShowLiveVspPropellers));
        if (previous.VesselMiniatureSize != next.VesselMiniatureSize) OnPropertyChanged(nameof(VesselMiniatureSize));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private NumberSetting Number(string key, decimal min, decimal max, decimal step, Func<DpMapOptions, decimal> read,
        Func<DpMapOptions, decimal, DpMapOptions> write) =>
        new(key, min, max, step, read(DpMapOptions.Default), () => read(Options), value => Update(write(Options, value)));

    private LineSetting Line(string key, Func<DpMapOptions, DpMapLine> read, Func<DpMapOptions, DpMapLine, DpMapOptions> write) =>
        new(key, read(DpMapOptions.Default), () => read(Options), value => Update(write(Options, value)));

    public sealed class NumberSetting(string key, decimal minimum, decimal maximum, decimal step, decimal defaultValue,
        Func<decimal> read, Action<decimal> write) : ViewModelBase
    {
        public string Label => UiLanguage.ResourceText(key);
        public decimal Minimum => minimum;
        public decimal Maximum => maximum;
        public decimal Step => step;
        public decimal Value { get => read(); set => write(value); }
        internal bool IsChanged => Value != defaultValue;
        internal void Refresh() => OnPropertyChanged(nameof(Label));
    }

    public sealed class LineSetting(string key, DpMapLine defaultValue, Func<DpMapLine> read, Action<DpMapLine> write) : ViewModelBase
    {
        public string Label => UiLanguage.ResourceText(key);
        public decimal Width { get => read().Width; set => write(read() with { Width = value }); }
        internal bool IsChanged => read() != defaultValue;
        private Color CurrentColor => Color.Parse(read().Color);
        public IBrush Swatch => new SolidColorBrush(CurrentColor);
        public string Hex
        {
            get => $"#{CurrentColor.R:X2}{CurrentColor.G:X2}{CurrentColor.B:X2}";
            set
            {
                if (value is not null && Color.TryParse(value.Trim(), out var color)) SetColor(color);
                else OnPropertyChanged(nameof(Hex));
            }
        }
        public double Red { get => CurrentColor.R; set => SetColor(Color.FromRgb((byte)Math.Round(value), CurrentColor.G, CurrentColor.B)); }
        public double Green { get => CurrentColor.G; set => SetColor(Color.FromRgb(CurrentColor.R, (byte)Math.Round(value), CurrentColor.B)); }
        public double Blue { get => CurrentColor.B; set => SetColor(Color.FromRgb(CurrentColor.R, CurrentColor.G, (byte)Math.Round(value))); }

        private void SetColor(Color color)
        {
            write(read() with { Color = Color.FromRgb(color.R, color.G, color.B).ToString() });
            OnPropertyChanged(nameof(Swatch));
            OnPropertyChanged(nameof(Hex));
            OnPropertyChanged(nameof(Red));
            OnPropertyChanged(nameof(Green));
            OnPropertyChanged(nameof(Blue));
        }

        internal void Refresh() => OnPropertyChanged(nameof(Label));
    }
}
