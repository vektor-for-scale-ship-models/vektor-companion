using Vektor.Desktop.Localization;

namespace Vektor.Desktop.ViewModels;

/// <summary>
/// Shared presentation state for one VSP unit. The full VSP page and every
/// dashboard VSP widget bind to the same instance so graphics cannot drift.
/// </summary>
public sealed partial class VspUnitPresentationViewModel : ViewModelBase
{
    private static readonly TimeSpan MapperTelemetryTimeout = TimeSpan.FromSeconds(2.0);
    private static readonly TimeSpan OwnershipTelemetryTimeout = TimeSpan.FromSeconds(3.0);

    private int _rodX = 1500;
    private int _rodY = 1500;
    private int _rodCenterX = 1500;
    private int _rodCenterY = 1500;
    private int _limiterRadius = 10;
    private bool _directionCw = true;
    private bool _rollStabilizationActive;
    private double _rollStabilizationAngleDegrees;
    private double _mappedThrustDirectionDegrees = double.NaN;
    private double _mappedThrustMagnitude = double.NaN;
    private DateTimeOffset? _mappedThrustDirectionAt;
    private DateTimeOffset? _mappedThrustMagnitudeAt;

    private int? _authorityMask;
    private int? _vectorState;
    private DateTimeOffset? _authorityAt;
    private DateTimeOffset? _vectorStateAt;

    public int? AuthorityMask => _authorityMask;
    public int? VectorState => _vectorState;
    // VSP overview: show the actual firmware state as a single readable label,
    // without exposing the telemetry field name or its numeric code.
    public bool HasVectorStatus => _vectorState.HasValue;
    public string VectorStatusText => UiLanguage.ResourceText(_vectorState switch
    {
        0 => "VspStatusLegacy",
        1 => "VspStatusCenterInputs",
        2 => "VspStatusReady",
        3 => "VspStatusInputUnavailable",
        4 => "VspStatusConfigurationError",
        _ => "VspStatusUnavailable"
    });
    // Mapper telemetry is normalized pitch demand, not measured thrust force.
    // Keep these readouts available on the main VSP page independently of the
    // dashboard tile's selected readout and the violet-arrow visibility setting.
    public string MappedMagnitudeText => double.IsFinite(MappedThrustMagnitude)
        ? $"{UiLanguage.ResourceText("DashboardVspMagnitudeShort")} {MappedThrustMagnitude * 100:0}%"
        : $"{UiLanguage.ResourceText("DashboardVspMagnitudeShort")} —";
    public string MappedAzimuthText => double.IsFinite(MappedThrustDirectionDegrees)
        ? $"{UiLanguage.ResourceText("DashboardVspAzimuthShort")} {MappedThrustDirectionDegrees:0}°"
        : $"{UiLanguage.ResourceText("DashboardVspAzimuthShort")} —";
    public bool IsManualAuthorityActive => _authorityMask is { } bits && (bits & 1) != 0;
    public bool IsHeadingAuthorityActive => _authorityMask is { } bits && (bits & 2) != 0;
    public bool IsRollAuthorityActive => _authorityMask is { } bits && (bits & 4) != 0;
    public bool IsGuardAuthorityActive => _authorityMask is { } bits && (bits & 8) != 0;
    public bool IsDpAuthorityActive => _authorityMask is { } bits && (bits & 16) != 0;
    public string AuthorityDisplay => _authorityMask is not { } bits ? "—" :
        (bits & ~31) != 0 ? $"{UiLanguage.Text("Unknown authority bits")}: 0x{bits & ~31:X}" :
        bits == 0 ? UiLanguage.Text("No active owner") : "";
    public string VectorStateDisplay => _vectorState switch
    {
        0 => UiLanguage.Text("Legacy control"),
        1 => UiLanguage.Text("Center both inputs"),
        2 => UiLanguage.Text("Vector ready"),
        3 => UiLanguage.Text("Vector input unavailable"),
        4 => UiLanguage.Text("Vector configuration error"),
        _ => "—"
    };

    public void ReceiveAuthorityTelemetry(string wireName, float value, DateTimeOffset receivedAt)
    {
        int? code = float.IsFinite(value) && value >= 0 && value <= 255 && MathF.Truncate(value) == value
            ? (int)value : null;
        if (wireName.EndsWith("_AUTH", StringComparison.Ordinal))
        {
            _authorityAt = receivedAt;
            if (_authorityMask == code) return;
            _authorityMask = code;
            OnPropertyChanged(nameof(AuthorityMask));
            OnPropertyChanged(nameof(IsManualAuthorityActive));
            OnPropertyChanged(nameof(IsHeadingAuthorityActive));
            OnPropertyChanged(nameof(IsRollAuthorityActive));
            OnPropertyChanged(nameof(IsGuardAuthorityActive));
            OnPropertyChanged(nameof(IsDpAuthorityActive));
            OnPropertyChanged(nameof(AuthorityDisplay));
        }
        else if (wireName.EndsWith("_VST", StringComparison.Ordinal))
        {
            _vectorStateAt = receivedAt;
            int? state = code is >= 0 and <= 4 ? code : null;
            if (_vectorState == state) return;
            _vectorState = state;
            OnPropertyChanged(nameof(VectorState));
            OnPropertyChanged(nameof(VectorStateDisplay));
            OnPropertyChanged(nameof(HasVectorStatus));
            OnPropertyChanged(nameof(VectorStatusText));
        }
    }

    public void RefreshAuthorityFreshness(DateTimeOffset now)
    {
        if (_authorityAt is { } a && now - a > OwnershipTelemetryTimeout)
        {
            _authorityAt = null;
            ReceiveAuthorityTelemetry("VSP_AUTH", float.NaN, now);
            _authorityAt = null;
        }
        if (_vectorStateAt is { } v && now - v > OwnershipTelemetryTimeout)
        {
            _vectorStateAt = null;
            ReceiveAuthorityTelemetry("VSP_VST", float.NaN, now);
            _vectorStateAt = null;
        }
    }

    public void ClearAuthorityTelemetry()
    {
        ReceiveAuthorityTelemetry("VSP_AUTH", float.NaN, DateTimeOffset.UtcNow);
        ReceiveAuthorityTelemetry("VSP_VST", float.NaN, DateTimeOffset.UtcNow);
        _authorityAt = null;
        _vectorStateAt = null;
    }

    public VspUnitPresentationViewModel(string name)
    {
        Name = name;
        UiLanguage.Changed += (_, _) =>
        {
            OnPropertyChanged(nameof(VectorStateDisplay));
            OnPropertyChanged(nameof(VectorStatusText));
            OnPropertyChanged(nameof(AuthorityDisplay));
            OnPropertyChanged(nameof(MappedMagnitudeText));
            OnPropertyChanged(nameof(MappedAzimuthText));
        };
    }

    public string Name { get; }
    public int RodX { get => _rodX; set => SetField(ref _rodX, value); }
    public int RodY { get => _rodY; set => SetField(ref _rodY, value); }
    public int RodCenterX { get => _rodCenterX; set => SetField(ref _rodCenterX, value); }
    public int RodCenterY { get => _rodCenterY; set => SetField(ref _rodCenterY, value); }
    public int LimiterRadius { get => _limiterRadius; set => SetField(ref _limiterRadius, value); }
    public bool DirectionCw { get => _directionCw; set => SetField(ref _directionCw, value); }
    public bool RollStabilizationActive { get => _rollStabilizationActive; set => SetField(ref _rollStabilizationActive, value); }
    public double RollStabilizationAngleDegrees { get => _rollStabilizationAngleDegrees; set => SetField(ref _rollStabilizationAngleDegrees, ((value % 360) + 360) % 360); }

    /// <summary>
    /// Firmware VSPn_TDIR estimate in vessel coordinates: 0° bow, 90° starboard.
    /// NaN means neutral, invalid mapping, or stale telemetry.
    /// </summary>
    public double MappedThrustDirectionDegrees
    {
        get => _mappedThrustDirectionDegrees;
        private set
        {
            if (SetField(ref _mappedThrustDirectionDegrees, value))
                OnPropertyChanged(nameof(MappedAzimuthText));
        }
    }

    /// <summary>
    /// Firmware VSPn_TMAG normalized mapper estimate in [0,1]. NaN means invalid
    /// mapping or stale telemetry.
    /// </summary>
    public double MappedThrustMagnitude
    {
        get => _mappedThrustMagnitude;
        private set
        {
            if (SetField(ref _mappedThrustMagnitude, value))
                OnPropertyChanged(nameof(MappedMagnitudeText));
        }
    }

    public void ReceiveMappedThrustTelemetry(string wireName, float value, DateTimeOffset receivedAt)
    {
        if (wireName.EndsWith("_TDIR", StringComparison.Ordinal))
        {
            _mappedThrustDirectionAt = receivedAt;
            MappedThrustDirectionDegrees = float.IsFinite(value)
                ? ((value % 360.0f) + 360.0f) % 360.0f
                : double.NaN;
        }
        else if (wireName.EndsWith("_TMAG", StringComparison.Ordinal))
        {
            _mappedThrustMagnitudeAt = receivedAt;
            MappedThrustMagnitude = float.IsFinite(value)
                ? Math.Clamp(value, 0.0f, 1.0f)
                : double.NaN;
        }
    }

    public void RefreshMappedThrustFreshness(DateTimeOffset now)
    {
        if (_mappedThrustDirectionAt is { } directionAt && now - directionAt > MapperTelemetryTimeout)
        {
            _mappedThrustDirectionAt = null;
            MappedThrustDirectionDegrees = double.NaN;
        }

        if (_mappedThrustMagnitudeAt is { } magnitudeAt && now - magnitudeAt > MapperTelemetryTimeout)
        {
            _mappedThrustMagnitudeAt = null;
            MappedThrustMagnitude = double.NaN;
        }
    }

    public void ClearMappedThrustTelemetry()
    {
        _mappedThrustDirectionAt = null;
        _mappedThrustMagnitudeAt = null;
        MappedThrustDirectionDegrees = double.NaN;
        MappedThrustMagnitude = double.NaN;
    }
}
