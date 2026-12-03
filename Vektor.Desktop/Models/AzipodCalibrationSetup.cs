namespace Vektor.Desktop.Models;

internal readonly record struct AzipodPwmMapping(int Minimum, int Maximum, bool Inverted)
{
    public bool IsValid => Minimum >= 500 && Maximum <= 2500 && Maximum > Minimum;

    public int PhysicalPulse(int logical)
    {
        var scaled = ((logical - 1000) * (Maximum - Minimum) + 500) / 1000;
        return Inverted ? Maximum - scaled : Minimum + scaled;
    }
}

internal readonly record struct AzipodCalibrationSetup(
    int MinimumAngle, int MaximumAngle, int Offset, bool Reversible, int Rate, int ReversalDelay,
    AzipodPwmMapping Steering, AzipodPwmMapping Motor)
{
    public bool IsValid => MinimumAngle is >= -360 and <= 360 && MaximumAngle is >= -360 and <= 360 &&
        MaximumAngle - MinimumAngle is > 0 and < 360 && Offset is >= -360 and <= 360 &&
        Rate is >= 1 and <= 720 && ReversalDelay is >= 0 and <= 5000 && Steering.IsValid && Motor.IsValid;

    public double MechanicalAngle(int logical) =>
        MinimumAngle + (MaximumAngle - MinimumAngle) * (logical - 1000) / 1000d;

    public int ServoTravel => (MinimumAngle, MaximumAngle) switch
    {
        (-90, 90) => 180,
        (-135, 135) => 270,
        _ => 0
    };

    public int LogicalSteeringPulse(double angle) => 1000 +
        (int)Math.Round((Math.Clamp(angle, MinimumAngle, MaximumAngle) - MinimumAngle) * 1000 /
            (MaximumAngle - MinimumAngle));

    public static double WrapAngle(double degrees) => (degrees % 360 + 540) % 360 - 180;

    public int LogicalMotorPulse(int percent) => Reversible ? 1500 + 5 * percent : 1000 + 10 * percent;
}

internal readonly record struct AzipodCalibrationInputs(
    int? SteeringChannel, int? MotorChannel, AzipodCalibrationSetup? Setup, AzipodCalibrationSetup? BootSetup,
    string? Issue, string? SecondIssue = null);
