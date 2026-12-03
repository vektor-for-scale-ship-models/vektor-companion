using Vektor.Desktop.Localization;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

/// <summary>AZ2.4 diagnostic fields are independent samples, never an atomic actuator snapshot.</summary>
public sealed class AzipodStatusViewModel(int pod) : ViewModelBase
{
    private static readonly string[] Suffixes = ["AZPWM", "MTPWM", "ACMD", "ATGT", "MCMD", "STATE", "RB"];
    private static readonly string[] States = ["AziStateBlocked", "AziStateHoming", "AziStateNeutral", "AziStateReady", "AziStateCalibration"];
    private readonly Dictionary<string, double?> _values = new();
    private bool _disabled;
    public string Title => $"AZI{pod}";
    public IReadOnlyList<AzipodReasonViewModel> Reasons { get; } = Enumerable.Range(0, 11).Select(bit => new AzipodReasonViewModel(bit)).ToArray();
    public double? CommandAngle => Reading("ACMD");
    public double? MotorCommand => Reading("MCMD");
    public double? StateValue => Reading("STATE");
    public bool HasKnownState => StateValue.HasValue;
    public bool IsStateAlert => StateValue == 0;
    public string State => StateValue is double state ? Text(States[(int)state]) : Text(_disabled ? "AziTelemetryDisabled" : "AziTelemetryUnavailable");
    public string Mask => Reading("RB") is double mask
        ? $"0x{(int)mask:X4}" + (mask == 0 ? " · " + Text("AziNoReasons") : "") +
          (((int)mask & ~2047) is var unknown && unknown != 0 ? $" · {Text("AziUnknownBits")} 0x{unknown:X4}" : "")
        : Text(_disabled ? "AziTelemetryDisabled" : "AziTelemetryUnavailable");
    public string SteeringPwm => Format("AZPWM", "0", " µs");
    public string MotorPwm => Format("MTPWM", "0", " µs");
    public string CommandedAngle => Format("ACMD", "0.#", "°");
    public string TargetAngle => Format("ATGT", "0.#", "°");
    public string Motor => Reading("MCMD") is double value ? $"{value * 100:+0.#;-0.#;0}%" : "—";
    public bool CanShowCommand => StateValue is > 0 && CommandAngle.HasValue;
    public bool HasThrust => CanShowCommand && MotorCommand is double motor && motor != 0;
    private double? Reading(string suffix) => _values.GetValueOrDefault(suffix);
    private string Format(string suffix, string format, string unit) => Reading(suffix) is double value ? value.ToString(format) + unit : "—";
    private static string Text(string key) => UiLanguage.ResourceText(key);

    public void Refresh(SignalTelemetryRegistry signals, DateTimeOffset now, double? rate, bool available)
    {
        _disabled = rate == 0;
        var age = TimeSpan.FromSeconds(Math.Max(1, 3 / Math.Clamp(rate ?? 5, 1, 10)) + .5);
        foreach (var suffix in Suffixes)
            _values[suffix] = available && !_disabled && signals.TryGet($"AZI{pod}_{suffix}", out var sample, age, now) ? sample.Value : null;
        Publish();
    }

    internal void Publish()
    {
        foreach (var name in new[] { nameof(State), nameof(HasKnownState), nameof(IsStateAlert), nameof(Mask), nameof(SteeringPwm), nameof(MotorPwm), nameof(CommandedAngle), nameof(TargetAngle), nameof(Motor), nameof(CanShowCommand), nameof(HasThrust) })
            OnPropertyChanged(name);
        foreach (var reason in Reasons) reason.Refresh(Reading("RB") is double mask ? (int)mask : null);
    }

    internal static bool IsTelemetryKey(string name) => name.Length >= 7 && (name[..5] is "AZI1_" or "AZI2_") && Suffixes.Contains(name[5..], StringComparer.Ordinal);
    internal static bool ValidTelemetry(string name, float value) => IsTelemetryKey(name) && float.IsFinite(value) && (name[5..] switch
    {
        "STATE" => value == MathF.Truncate(value) && value is >= 0 and <= 4,
        "RB" => value == MathF.Truncate(value) && value is >= 0 and <= ushort.MaxValue,
        "AZPWM" or "MTPWM" => value is >= 1000 and <= 2000,
        "MCMD" => value is >= -1 and <= 1,
        _ => true
    });
}

public sealed class AzipodReasonViewModel(int bit) : ViewModelBase
{
    private int? _mask;
    public string Label => $"{bit} · {UiLanguage.ResourceText("AziReason" + bit)}";
    public bool IsActive => _mask is int mask && (mask & (1 << bit)) != 0;
    public bool IsFault => IsActive && bit <= 4;
    public bool IsTransition => IsActive && bit is >= 5 and <= 8;
    public bool IsLimitation => IsActive && bit >= 9;
    public string Status => UiLanguage.ResourceText(_mask is null ? "ThrUnknown" : IsActive ? "ThrSet" : "ThrClear");
    public string AccessibleStatus => $"{Label}: {Status}";
    public void Refresh(int? mask)
    {
        _mask = mask;
        foreach (var name in new[] { nameof(Label), nameof(IsActive), nameof(IsFault), nameof(IsTransition), nameof(IsLimitation), nameof(Status), nameof(AccessibleStatus) }) OnPropertyChanged(name);
    }
}
