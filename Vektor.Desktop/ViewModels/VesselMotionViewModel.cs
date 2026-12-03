using Vektor.Desktop.Services;
using Vektor.Desktop.Localization;

namespace Vektor.Desktop.ViewModels;

/// <summary>
/// Vessel-body motion presentation shared by the VSP page and dashboard.
/// X is bow/forward, Y is starboard. RAW_IMU acceleration is gravity compensated
/// using ATTITUDE roll/pitch, while fused N/E velocity is rotated into vessel axes
/// using ATTITUDE yaw. Light filtering is applied for a stable instrument.
/// </summary>
public sealed class VesselMotionViewModel : ViewModelBase
{
    public VesselMotionViewModel() => UiLanguage.Changed += (_, _) => OnPropertyChanged(nameof(StatusText));
    private static readonly TimeSpan FreshAfter = TimeSpan.FromSeconds(1.5);
    private const double MilligravityPerG = 1000.0;
    private const double AccelFilterAlpha = 0.18;
    private const double YawFilterAlpha = 0.25;
    private const double VelocityFilterAlpha = 0.22;

    private short _rawX;
    private short _rawY;
    private short _rawZ;
    private bool _haveRaw;
    private DateTimeOffset _rawUpdatedAt;

    private double _rollRadians;
    private double _pitchRadians;
    private double _yawRadians;
    private double _yawRateDegPerSec;
    private bool _haveAttitude;
    private DateTimeOffset _attitudeUpdatedAt;

    private short _velocityNorthCms;
    private short _velocityEastCms;
    private bool _haveVelocity;
    private DateTimeOffset _velocityUpdatedAt;

    private bool _filterInitialized;
    private bool _yawFilterInitialized;
    private bool _velocityFilterInitialized;
    private double _accelerationForwardG;
    private double _accelerationStarboardG;
    private double _accelerationMagnitudeG;
    private double _accelerationAzimuthDegrees;
    private double _filteredYawRateDegPerSec;
    private double _velocityForwardMps;
    private double _velocityStarboardMps;
    private double _velocityMagnitudeMps;
    private double _velocityAzimuthDegrees;
    private bool _isAccelerationFresh;
    private bool _isYawRateFresh;
    private bool _isVelocityFresh;

    public double AccelerationForwardG { get => _accelerationForwardG; private set => SetField(ref _accelerationForwardG, value); }
    public double AccelerationStarboardG { get => _accelerationStarboardG; private set => SetField(ref _accelerationStarboardG, value); }
    public double AccelerationMagnitudeG { get => _accelerationMagnitudeG; private set { if (SetField(ref _accelerationMagnitudeG, value)) OnPropertyChanged(nameof(AccelerationMagnitudeText)); } }
    public double AccelerationAzimuthDegrees { get => _accelerationAzimuthDegrees; private set { if (SetField(ref _accelerationAzimuthDegrees, value)) OnPropertyChanged(nameof(AccelerationAzimuthText)); } }
    public double YawRateDegPerSec { get => _filteredYawRateDegPerSec; private set { if (SetField(ref _filteredYawRateDegPerSec, value)) OnPropertyChanged(nameof(YawRateText)); } }
    public double VelocityForwardMps { get => _velocityForwardMps; private set => SetField(ref _velocityForwardMps, value); }
    public double VelocityStarboardMps { get => _velocityStarboardMps; private set => SetField(ref _velocityStarboardMps, value); }
    public double VelocityMagnitudeMps { get => _velocityMagnitudeMps; private set { if (SetField(ref _velocityMagnitudeMps, value)) OnPropertyChanged(nameof(VelocityMagnitudeText)); } }
    public double VelocityAzimuthDegrees { get => _velocityAzimuthDegrees; private set { if (SetField(ref _velocityAzimuthDegrees, value)) OnPropertyChanged(nameof(VelocityAzimuthText)); } }

    public bool IsAccelerationFresh
    {
        get => _isAccelerationFresh;
        private set
        {
            if (!SetField(ref _isAccelerationFresh, value)) return;
            OnPropertyChanged(nameof(AccelerationMagnitudeText));
            OnPropertyChanged(nameof(AccelerationAzimuthText));
            OnPropertyChanged(nameof(StatusText));
        }
    }

    public bool IsYawRateFresh
    {
        get => _isYawRateFresh;
        private set
        {
            if (!SetField(ref _isYawRateFresh, value)) return;
            OnPropertyChanged(nameof(YawRateText));
            OnPropertyChanged(nameof(StatusText));
        }
    }

    public bool IsVelocityFresh
    {
        get => _isVelocityFresh;
        private set
        {
            if (!SetField(ref _isVelocityFresh, value)) return;
            OnPropertyChanged(nameof(VelocityMagnitudeText));
            OnPropertyChanged(nameof(VelocityAzimuthText));
            OnPropertyChanged(nameof(StatusText));
        }
    }

    public string AccelerationMagnitudeText => IsAccelerationFresh ? $"{AccelerationMagnitudeG:F3} g" : "—";
    public string AccelerationAzimuthText => IsAccelerationFresh ? $"{AccelerationAzimuthDegrees:F1}°" : "—";
    public string YawRateText => IsYawRateFresh ? $"{YawRateDegPerSec:+0.0;-0.0;0.0} °/s" : "—";
    public string VelocityMagnitudeText => IsVelocityFresh ? $"{VelocityMagnitudeMps:F2} m/s" : "—";
    public string VelocityAzimuthText => IsVelocityFresh ? $"{VelocityAzimuthDegrees:F1}°" : "—";
    public string StatusText => UiLanguage.ResourceText(IsAccelerationFresh || IsYawRateFresh || IsVelocityFresh ? "VesselMotionLive" : "VesselMotionNoData");

    public void Receive(ReceivedRawImu imu, DateTimeOffset receivedAt)
    {
        _rawX = imu.XAcc;
        _rawY = imu.YAcc;
        _rawZ = imu.ZAcc;
        _rawUpdatedAt = receivedAt;
        _haveRaw = true;
        RecomputeAcceleration();
        RefreshFreshness(receivedAt);
    }

    public void Receive(ReceivedAttitude attitude, DateTimeOffset receivedAt)
    {
        _rollRadians = attitude.Roll;
        _pitchRadians = attitude.Pitch;
        _yawRadians = attitude.Yaw;
        var yawRate = attitude.YawSpeed * 180.0 / Math.PI;
        if (!_yawFilterInitialized)
        {
            _filteredYawRateDegPerSec = yawRate;
            _yawFilterInitialized = true;
        }
        else
        {
            _filteredYawRateDegPerSec += (yawRate - _filteredYawRateDegPerSec) * YawFilterAlpha;
        }
        OnPropertyChanged(nameof(YawRateDegPerSec));
        OnPropertyChanged(nameof(YawRateText));

        _attitudeUpdatedAt = receivedAt;
        _haveAttitude = true;
        RecomputeAcceleration();
        RecomputeVelocity();
        RefreshFreshness(receivedAt);
    }

    public void Receive(ReceivedGlobalPosition position, DateTimeOffset receivedAt)
    {
        _velocityNorthCms = position.VxCms;
        _velocityEastCms = position.VyCms;
        _velocityUpdatedAt = receivedAt;
        _haveVelocity = true;
        RecomputeVelocity();
        RefreshFreshness(receivedAt);
    }

    public void RefreshFreshness(DateTimeOffset now)
    {
        IsYawRateFresh = _haveAttitude && now - _attitudeUpdatedAt <= FreshAfter;
        IsAccelerationFresh = _haveRaw && _haveAttitude &&
                              now - _rawUpdatedAt <= FreshAfter &&
                              now - _attitudeUpdatedAt <= FreshAfter;
        IsVelocityFresh = _haveVelocity && _haveAttitude &&
                          now - _velocityUpdatedAt <= FreshAfter &&
                          now - _attitudeUpdatedAt <= FreshAfter;
    }

    public void Clear()
    {
        _haveRaw = false;
        _haveAttitude = false;
        _haveVelocity = false;
        _filterInitialized = false;
        _yawFilterInitialized = false;
        _velocityFilterInitialized = false;
        AccelerationForwardG = 0;
        AccelerationStarboardG = 0;
        AccelerationMagnitudeG = 0;
        AccelerationAzimuthDegrees = 0;
        YawRateDegPerSec = 0;
        VelocityForwardMps = 0;
        VelocityStarboardMps = 0;
        VelocityMagnitudeMps = 0;
        VelocityAzimuthDegrees = 0;
        IsAccelerationFresh = false;
        IsYawRateFresh = false;
        IsVelocityFresh = false;
    }

    private void RecomputeAcceleration()
    {
        if (!_haveRaw || !_haveAttitude) return;

        // Earth gravity resolved into MAVLink/ArduPilot body axes (X forward,
        // Y starboard, Z down). RAW_IMU implementations can expose either sign
        // convention for the stationary gravity vector, so infer that sign from
        // the sample's projection onto the expected gravity direction.
        var sinRoll = Math.Sin(_rollRadians);
        var cosRoll = Math.Cos(_rollRadians);
        var sinPitch = Math.Sin(_pitchRadians);
        var cosPitch = Math.Cos(_pitchRadians);
        var gravityX = -sinPitch;
        var gravityY = sinRoll * cosPitch;
        var gravityZ = cosRoll * cosPitch;
        var dot = _rawX * gravityX + _rawY * gravityY + _rawZ * gravityZ;
        var gravitySign = dot >= 0 ? 1.0 : -1.0;

        var linearXMg = _rawX - gravitySign * MilligravityPerG * gravityX;
        var linearYMg = _rawY - gravitySign * MilligravityPerG * gravityY;
        var forward = linearXMg / MilligravityPerG;
        var starboard = linearYMg / MilligravityPerG;

        if (!_filterInitialized)
        {
            _accelerationForwardG = forward;
            _accelerationStarboardG = starboard;
            _filterInitialized = true;
        }
        else
        {
            _accelerationForwardG += (forward - _accelerationForwardG) * AccelFilterAlpha;
            _accelerationStarboardG += (starboard - _accelerationStarboardG) * AccelFilterAlpha;
        }

        OnPropertyChanged(nameof(AccelerationForwardG));
        OnPropertyChanged(nameof(AccelerationStarboardG));

        AccelerationMagnitudeG = Math.Sqrt(_accelerationForwardG * _accelerationForwardG +
                                           _accelerationStarboardG * _accelerationStarboardG);
        var azimuth = Math.Atan2(_accelerationStarboardG, _accelerationForwardG) * 180.0 / Math.PI;
        if (azimuth < 0) azimuth += 360.0;
        AccelerationAzimuthDegrees = azimuth;
    }

    private void RecomputeVelocity()
    {
        if (!_haveVelocity || !_haveAttitude) return;

        // GLOBAL_POSITION_INT velocity is NED/world-frame. Rotate N/E into
        // the vessel/body frame using ATTITUDE yaw so bow remains +X and
        // starboard remains +Y on the motion instrument.
        var north = _velocityNorthCms / 100.0;
        var east = _velocityEastCms / 100.0;
        var cosYaw = Math.Cos(_yawRadians);
        var sinYaw = Math.Sin(_yawRadians);
        var forward = north * cosYaw + east * sinYaw;
        var starboard = -north * sinYaw + east * cosYaw;

        if (!_velocityFilterInitialized)
        {
            _velocityForwardMps = forward;
            _velocityStarboardMps = starboard;
            _velocityFilterInitialized = true;
        }
        else
        {
            _velocityForwardMps += (forward - _velocityForwardMps) * VelocityFilterAlpha;
            _velocityStarboardMps += (starboard - _velocityStarboardMps) * VelocityFilterAlpha;
        }

        OnPropertyChanged(nameof(VelocityForwardMps));
        OnPropertyChanged(nameof(VelocityStarboardMps));

        VelocityMagnitudeMps = Math.Sqrt(_velocityForwardMps * _velocityForwardMps +
                                         _velocityStarboardMps * _velocityStarboardMps);
        var azimuth = Math.Atan2(_velocityStarboardMps, _velocityForwardMps) * 180.0 / Math.PI;
        if (azimuth < 0) azimuth += 360.0;
        VelocityAzimuthDegrees = azimuth;
    }
}
