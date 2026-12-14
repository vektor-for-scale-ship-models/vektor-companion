using System.ComponentModel;
using System.Globalization;

namespace Vektor.Desktop.ViewModels;

/// <summary>
/// Shared live presentation state for the vessel installation preview. Both the
/// VSP page and Dashboard vessel widgets consume this same object.
/// </summary>
public sealed class VesselPreviewViewModel : ViewModelBase
{
    private static readonly TimeSpan ThrusterTelemetryTimeout = TimeSpan.FromSeconds(2.0);

    private int _vesselConfiguration = 2;
    private bool _isAzipod;
    private bool _isOmni;
    private bool _hasAzipodAftLayout;
    private int _bowThrusterMidpoint = 1500;
    private int _bowThrusterDistanceCm;
    private double? _bowThrusterOutputUs;
    private DateTimeOffset? _bowThrusterTelemetryAt;

    public VesselPreviewViewModel(SettingsViewModel settings,
                                  VspUnitPresentationViewModel vsp1,
                                  VspUnitPresentationViewModel vsp2)
    {
        Settings = settings;
        Vsp1 = vsp1;
        Vsp2 = vsp2;
        Settings.PropertyChanged += SettingsPropertyChanged;
    }

    public SettingsViewModel Settings { get; }
    public VspUnitPresentationViewModel Vsp1 { get; }
    public VspUnitPresentationViewModel Vsp2 { get; }

    /// <summary>1=AFT, 2=VWT, 3=Ferry.</summary>
    public int VesselConfiguration
    {
        get => _vesselConfiguration;
        set
        {
            var normalized = value is >= 1 and <= 3 ? value : 2;
            if (!SetField(ref _vesselConfiguration, normalized)) return;
            OnPropertyChanged(nameof(IsAftLayout));
            OnPropertyChanged(nameof(ShowBowThruster));
        }
    }

    public bool IsAftLayout => VesselConfiguration == 1;
    public bool IsAzipod { get => _isAzipod; internal set { if(SetField(ref _isAzipod,value)) OnPropertyChanged(nameof(IsVsp)); } }
    public bool IsOmni { get => _isOmni; internal set { if(SetField(ref _isOmni,value)) OnPropertyChanged(nameof(IsVsp)); } }
    internal Func<Dictionary<string,double>?>? OmniGeometryProvider {get;set;}
    internal Func<int,double?>? OmniPulseProvider {get;set;}
    internal Func<bool>? OmniOfflineProvider {get;set;}
    private string _omniNavigationSummary="—";
    public string OmniNavigationSummary {get=>_omniNavigationSummary;internal set=>SetField(ref _omniNavigationSummary,value);}
    public bool IsVsp => !IsAzipod && !IsOmni;
    public bool HasAzipodAftLayout { get => _hasAzipodAftLayout; internal set => SetField(ref _hasAzipodAftLayout, value); }

    /// <summary>
    /// The installed-equipment choice is app-side because current Vektor firmware
    /// does not expose an installed/enabled AP_Param for the tunnel thruster.
    /// </summary>
    public bool BowThrusterInstalled
    {
        get => Settings.AftBowThrusterInstalled;
        set
        {
            if (Settings.AftBowThrusterInstalled == value) return;
            Settings.AftBowThrusterInstalled = value;
            // SettingsPropertyChanged raises the public notifications.
        }
    }

    public bool ShowBowThruster => IsAftLayout && BowThrusterInstalled;

    /// <summary>THR_BOW_MID, in microseconds.</summary>
    public int BowThrusterMidpoint
    {
        get => _bowThrusterMidpoint;
        set
        {
            if (!SetField(ref _bowThrusterMidpoint, Math.Clamp(value, 1000, 2000))) return;
            OnPropertyChanged(nameof(BowThrusterVisualAmplitude));
        }
    }

    /// <summary>
    /// THR_BOW_DST in centimetres forward of vessel centre, a positive magnitude.
    /// </summary>
    public int BowThrusterDistanceCm
    {
        get => _bowThrusterDistanceCm;
        set => SetField(ref _bowThrusterDistanceCm, Math.Clamp(value, 0, short.MaxValue));
    }

    /// <summary>
    /// Latest THRBOW_PWM component output in microseconds. The firmware reports the
    /// routed thruster signal directly, so the UI keeps the raw pulse for diagnostics
    /// and derives only the vessel-preview arrow length from it.
    /// </summary>
    public double? BowThrusterOutputUs
    {
        get => _bowThrusterOutputUs;
        private set
        {
            if (!SetField(ref _bowThrusterOutputUs, value)) return;
            OnPropertyChanged(nameof(BowThrusterVisualAmplitude));
            OnPropertyChanged(nameof(BowThrusterOutputText));
            OnPropertyChanged(nameof(HasBowThrusterTelemetry));
        }
    }

    public double BowThrusterVisualAmplitude => BowThrusterOutputUs is { } value
        ? Math.Clamp((value - BowThrusterMidpoint) / 500.0, -1.0, 1.0)
        : 0.0;
    public bool HasBowThrusterTelemetry => BowThrusterOutputUs.HasValue;
    public string BowThrusterOutputText => BowThrusterOutputUs is { } value
        ? $"{value.ToString("F0", CultureInfo.InvariantCulture)} µs"
        : "—";

    public void ReceiveBowThrusterTelemetry(float value)
    {
        if (!float.IsFinite(value)) return;
        _bowThrusterTelemetryAt = DateTimeOffset.UtcNow;
        BowThrusterOutputUs = value;
    }

    public void RefreshTelemetryFreshness(DateTimeOffset now)
    {
        if (_bowThrusterTelemetryAt is not { } at || now - at <= ThrusterTelemetryTimeout) return;
        _bowThrusterTelemetryAt = null;
        BowThrusterOutputUs = null;
    }

    public void ClearThrusterTelemetry()
    {
        _bowThrusterTelemetryAt = null;
        BowThrusterOutputUs = null;
    }

    public void ResetThrusterVehicleParameters()
    {
        BowThrusterMidpoint = 1500;
        BowThrusterDistanceCm = 0;
        ClearThrusterTelemetry();
    }

    /// <summary>Release subscriptions for temporary editor preview instances.</summary>
    public void DetachFromSettings() => Settings.PropertyChanged -= SettingsPropertyChanged;

    private void SettingsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(SettingsViewModel.AftBowThrusterInstalled)) return;
        OnPropertyChanged(nameof(BowThrusterInstalled));
        OnPropertyChanged(nameof(ShowBowThruster));
    }
}
