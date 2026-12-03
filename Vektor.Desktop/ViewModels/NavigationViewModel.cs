using Vektor.Desktop.Localization;
using Vektor.Desktop.Models;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

public readonly record struct NavigationCoordinate(int LatitudeE7, int LongitudeE7)
{
    public double Latitude => LatitudeE7 / 10_000_000d;
    public double Longitude => LongitudeE7 / 10_000_000d;
}

public readonly record struct NavigationMapReading(
    NavigationCoordinate? Vessel, NavigationCoordinate? Target, double? RadiusMeters,
    double? VesselHeading, double? TargetHeading, NavigationCrossTrack? CrossTrack)
{
    internal double? DistanceMeters { get; init; }
}

internal readonly record struct NavigationTrackSample(NavigationCoordinate Position, DateTimeOffset ReceivedAt);

public readonly record struct NavigationCrossTrack(double Latitude, double Longitude, double Metres)
{
    internal static NavigationCrossTrack? Calculate(NavigationCoordinate vessel, NavigationCoordinate target, double heading)
    {
        const double metresPerDegree = Math.PI * 6_378_137 / 180;
        var longitudeScale = metresPerDegree * Math.Cos((vessel.Latitude + target.Latitude) * Math.PI / 360);
        if (longitudeScale < 1e-6) return null;
        var east = Math.IEEERemainder(vessel.Longitude - target.Longitude, 360) * longitudeScale;
        var north = (vessel.Latitude - target.Latitude) * metresPerDegree;
        var radians = heading * Math.PI / 180;
        var (sin, cos) = Math.SinCos(radians);
        var along = east * sin + north * cos;
        var latitude = target.Latitude + along * cos / metresPerDegree;
        var longitude = Math.IEEERemainder(target.Longitude + along * sin / longitudeScale, 360);
        var distance = Math.Abs(east * cos - north * sin);
        return latitude is >= -90 and <= 90 ? new(latitude, longitude, distance) : null;
    }
}

public sealed partial class NavigationViewModel : ViewModelBase
{
    public const string RateParameter = "DP_TEL_HZ";
    public const string ModeParameter = "VNAV_MODE";
    private const int AbsolutePositionFlag = 1 << 4;
    private const int ConstantPositionFlag = 1 << 7;
    private const int UninitializedEkfFlag = 1 << 10;
    private const int NavigationPositionInvalidFlag = 1 << 2;
    private const int EstimatorResetFlag = 1 << 9;
    private const int KnownReasonMask = ushort.MaxValue;
    private static readonly string[] Modes = ["NavFree", "NavHeading", "NavFullDp"];
    private static readonly string[] States = ["NavFree", "NavHeadingWait", "NavHeadingActive", "NavDpWait", "NavDpActive", "NavFault"];
    private static readonly string[] ReasonKeys =
    [
        "NavDisabled", "NavHeadingInvalid", "NavPositionInvalid", "NavVelocityInvalid", "NavRcInvalid",
        "NavPilotOverride", "NavOutputNotReady", "NavWaitNeutral", "NavTargetInvalid", "NavEstimatorReset",
        "NavConfigInvalid", "NavTimingFault", "NavBowUnavailable", "NavSternUnavailable", "NavHeadingRearm", "NavVspUnavailable"
    ];
    private static readonly TimeSpan StatusLifetime = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan PositionLifetime = TimeSpan.FromSeconds(3);
    private static readonly string[] CapturedDiagnostics =
    [
        "DP_DIST", "DP_BRG", "DP_ERR_N", "DP_ERR_E", "DP_VN", "DP_VE",
        "DP_CMD_X", "DP_CMD_Y", "DP_CMD_N", "DP_CMD_E", "DP_CMD_MAG", "DP_CMD_BRG",
        "HDG_TGT", "HDG_ERR", "HDG_CMD"
    ];

    private readonly Dictionary<string, (ReceivedNamedValueFloat Packet, DateTimeOffset ReceivedAt)> _samples = new(StringComparer.Ordinal);
    private readonly float[] _targetParts = new float[4];
    private int _nextTargetPart;
    private uint _targetBurstStart;
    private byte? _targetSequence;
    private uint? _targetBoundary;
    private uint? _lastTargetBootMs;
    private NavigationCoordinate? _target;
    private DateTimeOffset _targetReceivedAt;
    private ReceivedGlobalPosition? _position;
    private DateTimeOffset _positionReceivedAt;
    private bool _absolutePositionValid;
    private DateTimeOffset _estimatorReceivedAt;
    private bool _snapshotReceived;
    private bool _diagnosticKeySeen;
    private int? _mode;
    private DateTimeOffset _modeReceivedAt;
    private int? _publishedMode;
    private int? _rate;
    private double? _radius;
    private decimal? _rateDraft;
    private string _rateWriteStatus = "";
    private DateTimeOffset _lastDiagnostic;
    private DateTimeOffset _now;
    private int? _publishedState;
    private int? _publishedReasons;
    private string? _publishedDiagnosticStatus;
    private NavigationMapReading _map;
    private readonly List<NavigationTrackSample> _recentTrack = [];
    private TimeSpan _trackLifetime = TimeSpan.FromSeconds((double)DpMapOptions.Default.TrackSeconds);
    private TimeSpan _trackSampleInterval = TimeSpan.FromSeconds((double)DpMapOptions.Default.TrackSampleSeconds);
    private DateTimeOffset _lastValidTrackPositionAt;
    private bool _readingsChanged;

    public bool IsSupported => _rate.HasValue || _diagnosticKeySeen;
    public bool HasRateParameter => _rate.HasValue;
    internal bool HasModeParameter => _modeReceivedAt != default;
    public decimal? RateDraft { get => _rateDraft; set => SetField(ref _rateDraft, value); }
    public string RateWriteStatus { get => _rateWriteStatus; internal set => SetField(ref _rateWriteStatus, value); }
    public string RequestedMode => _publishedMode is int mode ? Text(Modes[mode]) :
        HasModeParameter && _mode.HasValue ? Text("NavModeStale") : "—";
    public string ReportedState => _publishedState is int state ? Text(States[state]) : "—";
    public string SupervisorStatus => !IsSupported || _publishedState.HasValue ? "" : Text(_samples.ContainsKey("NAV_STATE") ? "NavStatusStale" : "NavWaitingStatus");
    public string DisplayTitle => Text("NavControlStatus");

    public string DiagnosticStatus
    {
        get
        {
            var status = Text(_publishedDiagnosticStatus ?? "NavWaitingFirmware");
            return _rate is > 0 ? $"{status} · {_rate} Hz" : status;
        }
    }
    public string Reasons
    {
        get
        {
            if (_publishedReasons is not int flags) return "—";
            if (flags == 0) return Text("NavNoReasons");
            var reasons = ReasonKeys.Where((_, index) => (flags & (1 << index)) != 0).Select(Text).ToList();
            var unknown = flags & ~KnownReasonMask;
            if (unknown != 0)
                reasons.Add($"{Text("NavUnknownReasons")} 0x{unknown:X}");
            return string.Join(" · ", reasons);
        }
    }

    public NavigationMapReading Map => _map;
    internal IReadOnlyList<NavigationTrackSample> RecentTrack => _recentTrack;
    internal void ConfigureTrack(DpMapOptions options)
    {
        _trackLifetime = TimeSpan.FromSeconds((double)options.TrackSeconds);
        _trackSampleInterval = TimeSpan.FromSeconds((double)options.TrackSampleSeconds);
        ExpireTrack(_now);
    }
    public bool HasVessel => Map.Vessel.HasValue;
    public string CrossTrackDistance => Format(Map.CrossTrack?.Metres, "F2", " m");
    public string VesselPosition => FormatCoordinate(Map.Vessel);
    public string TargetPosition => FormatCoordinate(Map.Target);
    public string Radius => Format(_radius, "F1", " m");
    public string ActualHeading => Format(Diagnostic("HDG_ACT"), "F1", "°");
    public string TargetHeading => Format(Diagnostic("HDG_TGT"), "F1", "°");
    internal double? HeadingErrorDegrees => _samples.ContainsKey("HDG_ERR") ? Diagnostic("HDG_ERR") :
        Diagnostic("HDG_TGT") is double target && Diagnostic("HDG_ACT") is double actual
            ? ((target - actual + 540) % 360) - 180 : null;
    public string HeadingError => Format(HeadingErrorDegrees, "F1", "°");
    public string Distance => Format(Diagnostic("DP_DIST"), "F2", " m");
    public string Bearing => Format(Diagnostic("DP_BRG"), "F1", "°");
    public string NorthError => Format(Diagnostic("DP_ERR_N"), "F2", " m");
    public string EastError => Format(Diagnostic("DP_ERR_E"), "F2", " m");
    public string NorthVelocity => Format(Diagnostic("DP_VN"), "F2", " m/s");
    public string EastVelocity => Format(Diagnostic("DP_VE"), "F2", " m/s");
    public string Surge => Percent("DP_CMD_X");
    public string Sway => Percent("DP_CMD_Y");
    public string NorthDemand => Percent("DP_CMD_N");
    public string EastDemand => Percent("DP_CMD_E");
    public string DpCalculation => Calculation("DP_CALC");
    public string HeadingCalculation => Calculation("HDG_CALC");
    public string Yaw => Percent("HDG_CMD");
    public string DemandMagnitude => Percent("DP_CMD_MAG");
    public string DemandBearing => Format(Diagnostic("DP_CMD_BRG"), "F1", "°");

    internal static bool IsNavigationKey(string name) => name is "VSP_AL_ST" or "NAV_STATE" or "NAV_RBITS" or
        "HDG_ACT" or "HDG_TGT" or "HDG_ERR" or "HDG_CMD" or "HDG_CALC" or "DP_TLAT_I" or "DP_TLAT_F" or "DP_TLON_I" or "DP_TLON_F" or
        "DP_DIST" or "DP_BRG" or "DP_ERR_N" or "DP_ERR_E" or "DP_VN" or "DP_VE" or
        "DP_CMD_X" or "DP_CMD_Y" or "DP_CMD_N" or "DP_CMD_E" or "DP_CMD_MAG" or "DP_CMD_BRG" or "DP_CALC";

    internal void AcceptSnapshot(IEnumerable<ReceivedParameter> parameters)
    {
        var previousRate = _rate;
        _rate = _mode = null;
        _modeReceivedAt = default;
        _radius = null;
        _snapshotReceived = true;
        ResetAllocator();
        foreach (var parameter in parameters) ObserveParameter(parameter);
        if (RateDraft is null || RateDraft == previousRate || _rate is null) RateDraft = _rate;
        _readingsChanged = true;
    }

    internal void ReceiveParameter(ReceivedParameter parameter)
    {
        var previousRate = _rate;
        if (!ObserveParameter(parameter)) return;
        if (RateDraft is null || RateDraft == previousRate) RateDraft = _rate;
        _readingsChanged = true;
    }

    private bool ObserveParameter(ReceivedParameter parameter)
    {
        ObserveAllocatorParameter(parameter);
        switch (parameter.Name)
        {
            case RateParameter when double.IsFinite(parameter.Value):
                _rate = (int)Math.Clamp(parameter.Value, 0, 50);
                if (_rate == 0)
                {
                    ClearTarget();
                    foreach (var key in _samples.Keys.Where(key => key is not ("NAV_STATE" or "NAV_RBITS")).ToArray())
                        _samples.Remove(key);
                    _lastDiagnostic = default;
                }
                return true;
            case ModeParameter:
                _mode = parameter.Value is 0 or 1 or 2 ? (int)parameter.Value : null;
                _modeReceivedAt = DateTimeOffset.UtcNow;
                return true;
            case "VNAV_DP_RADIUS":
                _radius = double.IsFinite(parameter.Value) && parameter.Value >= 0 ? parameter.Value : null;
                return true;
            default:
                return false;
        }
    }

    internal void ReceivePosition(ReceivedGlobalPosition packet, DateTimeOffset receivedAt)
    {
        if (_position is { } previous && IsOlder(packet.TimeBootMs, previous.TimeBootMs)) return;
        _position = packet;
        _positionReceivedAt = receivedAt;
    }

    internal void ReceiveEstimator(ushort flags, DateTimeOffset receivedAt)
    {
        if (receivedAt < _estimatorReceivedAt) return;
        _absolutePositionValid = (flags & (AbsolutePositionFlag | ConstantPositionFlag | UninitializedEkfFlag)) == AbsolutePositionFlag;
        _estimatorReceivedAt = receivedAt;
        if (!_absolutePositionValid && _positionReceivedAt <= receivedAt) _position = null;
    }

    internal void Receive(ReceivedNamedValueFloat packet, DateTimeOffset receivedAt)
    {
        if (!IsNavigationKey(packet.Name)) return;
        if (packet.Name == "VSP_AL_ST")
        {
            ReceiveAllocator(packet, receivedAt);
            return;
        }
        if (packet.Name is not ("NAV_STATE" or "NAV_RBITS"))
        {
            if (packet.Name == "HDG_ACT" || packet.Name.StartsWith("DP_", StringComparison.Ordinal)) _diagnosticKeySeen = true;
            if (_rate == 0) return;
            if (receivedAt > _lastDiagnostic) _lastDiagnostic = receivedAt;
        }

        var part = packet.Name switch { "DP_TLAT_I" => 0, "DP_TLAT_F" => 1, "DP_TLON_I" => 2, "DP_TLON_F" => 3, _ => -1 };
        if (_targetBoundary is uint boundary && !IsOlder(boundary, packet.TimeBootMs) &&
            (part >= 0 || CapturedDiagnostics.Contains(packet.Name))) return;
        if (part >= 0)
        {
            ReceiveTargetPart(part, packet, receivedAt);
            return;
        }

        if (_samples.TryGetValue(packet.Name, out var previous) && IsOlder(packet.TimeBootMs, previous.Packet.TimeBootMs)) return;
        _samples[packet.Name] = (packet, receivedAt);
        _readingsChanged = true;
        if ((packet.Name == "NAV_STATE" && packet.Value == 0) ||
            (packet.Name == "NAV_RBITS" && ReadInteger(packet.Value, ushort.MaxValue) is int flags && (flags & EstimatorResetFlag) != 0))
        {
            if (_targetBoundary is null || !IsOlder(packet.TimeBootMs, _targetBoundary.Value))
                _targetBoundary = packet.TimeBootMs;
            if (_lastTargetBootMs is null || !IsOlder(packet.TimeBootMs, _lastTargetBootMs.Value)) ClearTarget();
            foreach (var key in CapturedDiagnostics)
                if (_samples.TryGetValue(key, out var reading) && !IsOlder(packet.TimeBootMs, reading.Packet.TimeBootMs))
                    _samples.Remove(key);
        }
    }

    private void ReceiveTargetPart(int part, ReceivedNamedValueFloat packet, DateTimeOffset receivedAt)
    {
        if (_lastTargetBootMs is uint last && IsOlder(packet.TimeBootMs, last)) return;
        if (!float.IsFinite(packet.Value))
        {
            _lastTargetBootMs = packet.TimeBootMs;
            ClearTarget();
            return;
        }
        if (_lastTargetBootMs == packet.TimeBootMs) return;
        if (part == 0)
        {
            _nextTargetPart = 0;
            _targetBurstStart = packet.TimeBootMs;
        }
        // The four frames are consecutive on a link. Individual MAVLink calls can
        // straddle a millisecond tick, while DP bursts are at least 20 ms apart.
        if (part != _nextTargetPart || unchecked(packet.TimeBootMs - _targetBurstStart) > 10 ||
            (part > 0 && _targetSequence is byte previous && packet.Sequence != unchecked((byte)(previous + 1))))
        {
            _nextTargetPart = 0;
            return;
        }
        _targetParts[part] = packet.Value;
        _targetSequence = packet.Sequence;
        _nextTargetPart++;
        if (part != 3) return;

        _nextTargetPart = 0;
        _lastTargetBootMs = packet.TimeBootMs;
        if (TryE7(_targetParts[0], _targetParts[1], 90, out var lat) &&
            TryE7(_targetParts[2], _targetParts[3], 180, out var lon))
        {
            _target = new(lat, lon);
            _targetReceivedAt = receivedAt;
        }
        else ClearTarget();
    }

    private static bool TryE7(float degrees, float fraction, int limit, out int coordinate)
    {
        coordinate = 0;
        if (Math.Abs(degrees) > limit || Math.Abs(fraction) >= 10_000_000 ||
            degrees != MathF.Truncate(degrees) || fraction != MathF.Truncate(fraction) || degrees * fraction < 0) return false;
        var value = (long)degrees * 10_000_000 + (int)fraction;
        if (Math.Abs(value) > limit * 10_000_000L) return false;
        coordinate = (int)value;
        return true;
    }

    private void ClearTarget()
    {
        _target = null;
        _nextTargetPart = 0;
    }

    internal void Publish(DateTimeOffset now)
    {
        PublishAllocator(now);
        var previous = _now;
        _now = now;
        var mode = now - _modeReceivedAt <= PositionLifetime ? _mode : null;
        var state = IsSupported ? ReadInteger(FreshValue("NAV_STATE", StatusLifetime), States.Length - 1) : null;
        var flags = IsSupported ? ReadInteger(FreshValue("NAV_RBITS", StatusLifetime), ushort.MaxValue) : null;
        var diagnosticStatus = !IsSupported ? (_snapshotReceived ? "NavFirmwareRequired" : "NavWaitingFirmware")
            : _rate == 0 ? "NavDiagnosticsOff"
            : _lastDiagnostic == default ? "NavWaitingDiagnostics"
            : now - _lastDiagnostic > DiagnosticLifetime ? "NavDiagnosticsStale" : "NavDiagnosticsLive";

        var map = CaptureMap(now, flags);
        UpdateRecentTrack(map.Vessel, now);

        if (!_readingsChanged && mode == _publishedMode && state == _publishedState && flags == _publishedReasons &&
            diagnosticStatus == _publishedDiagnosticStatus && map == _map &&
            !_samples.Any(s => s.Key is not ("NAV_STATE" or "NAV_RBITS") &&
                previous - s.Value.ReceivedAt <= DiagnosticLifetime && now - s.Value.ReceivedAt > DiagnosticLifetime)) return;

        _publishedMode = mode;
        _publishedState = state;
        _publishedReasons = flags;
        _publishedDiagnosticStatus = diagnosticStatus;
        _map = map;
        _readingsChanged = false;
        RefreshLanguage();
    }

    private NavigationMapReading CaptureMap(DateTimeOffset now, int? flags)
    {
        NavigationCoordinate? vessel = null;
        if (IsSupported && (flags.GetValueOrDefault() & NavigationPositionInvalidFlag) == 0 &&
            _position is { } p && _absolutePositionValid && now - _positionReceivedAt <= PositionLifetime &&
            now - _estimatorReceivedAt <= PositionLifetime && Math.Abs((long)p.Lat) <= 900_000_000 && Math.Abs((long)p.Lon) <= 1_800_000_000)
            vessel = new(p.Lat, p.Lon);
        var target = IsSupported && _rate != 0 && now - _targetReceivedAt <= DiagnosticLifetime ? _target : null;
        var vesselHeading = vessel.HasValue && _rate != 0 ? FreshValueAt("HDG_ACT", DiagnosticLifetime, now) : null;
        var targetHeading = target.HasValue ? FreshValueAt("HDG_TGT", DiagnosticLifetime, now) : null;
        var crossTrack = vessel is { } actual && target is { } captured && targetHeading is double heading
            ? NavigationCrossTrack.Calculate(actual, captured, heading) : null;
        var distance = vessel is { } from && target is { } to
            ? FreshValueAt("DP_DIST", DiagnosticLifetime, now) is >= 0 and var reported ? reported : DistanceBetween(from, to)
            : (double?)null;
        return new NavigationMapReading(vessel, target, target.HasValue ? _radius : null, vesselHeading, targetHeading, crossTrack)
        {
            DistanceMeters = distance
        };
    }

    private void UpdateRecentTrack(NavigationCoordinate? vessel, DateTimeOffset now)
    {
        if (vessel is not { } position)
        {
            _recentTrack.Clear();
            _lastValidTrackPositionAt = default;
            return;
        }

        if (_positionReceivedAt - _lastValidTrackPositionAt > PositionLifetime || _positionReceivedAt < _lastValidTrackPositionAt)
            _recentTrack.Clear();
        _lastValidTrackPositionAt = _positionReceivedAt;
        ExpireTrack(now);
        if (_recentTrack.Count == 0 || _positionReceivedAt - _recentTrack[^1].ReceivedAt >= _trackSampleInterval)
            _recentTrack.Add(new(position, _positionReceivedAt));
    }

    private void ExpireTrack(DateTimeOffset now)
    {
        var index = 0;
        while (index < _recentTrack.Count && now - _recentTrack[index].ReceivedAt >= _trackLifetime) index++;
        if (index > 0) _recentTrack.RemoveRange(0, index);
    }

    private static double DistanceBetween(NavigationCoordinate from, NavigationCoordinate to)
    {
        const double radians = Math.PI / 180;
        var latitude = Math.Sin((to.Latitude - from.Latitude) * radians / 2);
        var longitude = Math.Sin(Math.IEEERemainder(to.Longitude - from.Longitude, 360) * radians / 2);
        var haversine = latitude * latitude + Math.Cos(from.Latitude * radians) *
            Math.Cos(to.Latitude * radians) * longitude * longitude;
        return 2 * 6_378_137 * Math.Asin(Math.Sqrt(Math.Clamp(haversine, 0, 1)));
    }

    internal void Reset()
    {
        _samples.Clear();
        ResetAllocator();
        ClearTarget();
        _lastTargetBootMs = _targetBoundary = null;
        _position = null;
        _estimatorReceivedAt = _positionReceivedAt = default;
        _absolutePositionValid = _snapshotReceived = _diagnosticKeySeen = false;
        _rate = _mode = null;
        _modeReceivedAt = default;
        _radius = null;
        _lastDiagnostic = default;
        RateDraft = null;
        RateWriteStatus = "";
        _readingsChanged = true;
        Publish(DateTimeOffset.UtcNow);
    }

    internal void RefreshLanguage()
    {
        OnPropertyChanged(string.Empty);
        foreach (var flag in AllocatorFlags) flag.Refresh(_allocatorMask);
    }

    private TimeSpan DiagnosticLifetime => TimeSpan.FromSeconds(Math.Max(2, 3d / Math.Max(1, _rate ?? 1)));
    private double? Diagnostic(string name) => IsSupported && _rate != 0 ? FreshValue(name, DiagnosticLifetime) : null;
    private double? FreshValue(string name, TimeSpan lifetime) => FreshValueAt(name, lifetime, _now);
    private double? FreshValueAt(string name, TimeSpan lifetime, DateTimeOffset now) => _samples.TryGetValue(name, out var sample) &&
        now - sample.ReceivedAt <= lifetime && float.IsFinite(sample.Packet.Value) ? sample.Packet.Value : null;
    private static bool IsOlder(uint time, uint previous) => unchecked((int)(time - previous)) < 0;
    private static int? ReadInteger(double? number, int max) => number is double value && value >= 0 && value <= max &&
        value == Math.Truncate(value) ? (int)value : null;
    private static string Text(string key) => UiLanguage.ResourceText(key);
    private static string FormatCoordinate(NavigationCoordinate? value) => value is { } point ? $"{point.Latitude:F7}° / {point.Longitude:F7}°" : "—";
    private static string Format(double? value, string format, string unit) => value is double number ? number.ToString(format) + unit : "—";
    private string Percent(string name) => Format(Diagnostic(name) * 100, "F1", "%");
    private string Calculation(string name)
    {
        if (_rate == 0) return Text("NavDiagnosticsOff");
        if (!_samples.ContainsKey(name)) return Text("NavCalculationUnavailable");
        var value = Diagnostic(name);
        if (value == 1 && _targetBoundary is uint boundary && !IsOlder(boundary, _samples[name].Packet.TimeBootMs))
            value = null;
        return value switch
        {
            0 => Text("NavCalculationInvalid"),
            1 => Text("NavCalculationValid"),
            _ => Text("NavCalculationStale")
        };
    }
}
