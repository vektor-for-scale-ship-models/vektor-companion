using System.Globalization;
using Avalonia.Media;
using Vektor.Desktop.Localization;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

/// <summary>Two board RPM inputs from Vektor2/RpmInputs.cpp.</summary>
public sealed class RpmViewModel : ViewModelBase
{
    public const int CategoryIndex = 14; // Appended to preserve existing Hardware destinations.
    public static readonly TimeSpan StaleAfter = TimeSpan.FromSeconds(3);
    public IReadOnlyList<RpmSensorViewModel> Sensors { get; } =
        [new(1, "VRPM1_RPM"), new(2, "VRPM2_RPM")];
    private double? _rate;
    public string TelemetryRate => _rate is not { } rate ? UiLanguage.ResourceText("RpmRateUnknown")
        : rate <= 0 ? UiLanguage.ResourceText("RpmRateDisabled")
        : string.Format(CultureInfo.CurrentCulture, UiLanguage.ResourceText("RpmRateEnabled"), Math.Min(rate, 50));

    public static bool IsRpmKey(string name) => name is "VRPM1_RPM" or "VRPM2_RPM" or "VRPM1_IRQ" or "VRPM2_IRQ";
    public void Receive(ReceivedNamedValueFloat reading, DateTimeOffset receivedAt)
    {
        foreach (var sensor in Sensors)
        {
            if (reading.Name == sensor.Key) sensor.Receive(reading.Value, receivedAt);
            else if (reading.Name == sensor.DetectionKey) sensor.ReceiveDetection(reading.Value, receivedAt);
        }
    }
    public void Receive(ReceivedParameter parameter)
    {
        if (parameter.Name != "VRPM_TEL_HZ") return;
        _rate = double.IsFinite(parameter.Value) ? parameter.Value : null;
        OnPropertyChanged(nameof(TelemetryRate));
    }
    public void RefreshFreshness(DateTimeOffset now)
    {
        foreach (var sensor in Sensors) sensor.RefreshFreshness(now);
    }
    public void RefreshLanguage()
    {
        OnPropertyChanged(nameof(TelemetryRate));
        foreach (var sensor in Sensors) sensor.Notify();
    }
    public void Clear()
    {
        _rate = null;
        foreach (var sensor in Sensors) sensor.Clear();
        OnPropertyChanged(nameof(TelemetryRate));
    }
}

public sealed class RpmSensorViewModel(int channel, string key) : ViewModelBase
{
    private float? _rpm;
    private DateTimeOffset? _receivedAt;
    private bool _stale;
    private bool? _magnetDetected;
    private DateTimeOffset? _detectionAt;
    private bool _detectionStale;
    public RpmTrendHistory SpeedHistory { get; } = new();
    public RpmTrendHistory DetectionHistory { get; } = new();
    public string DetectionKey => $"VRPM{channel}_IRQ";
    public bool? MagnetDetected => !_detectionStale ? _magnetDetected : null;
    public string DetectionValue => MagnetDetected is { } detected ? detected ? "1" : "0" : "—";
    public string DetectionState => UiLanguage.ResourceText(_detectionAt is null ? "RpmDetectionWaiting"
        : _detectionStale ? "RpmDetectionStale" : _magnetDetected is null ? "RpmInvalid"
        : _magnetDetected.Value ? "RpmMagnetDetected" : "RpmMagnetClear");
    public IBrush DetectionBrush => _detectionStale ? Brushes.DarkOrange
        : MagnetDetected == true ? Brushes.LimeGreen : Brushes.Gray;
    public double DetectionGlow => MagnetDetected == true ? 0.18 : 0;
    public string DetectionLastReceived => _detectionAt is { } at
        ? string.Format(CultureInfo.CurrentCulture, UiLanguage.ResourceText("RpmLastReceived"), at.ToLocalTime().ToString("HH:mm:ss"))
        : UiLanguage.ResourceText("RpmNoSample");
    private float? LiveValue => !_stale ? _rpm : null;
    public string Key { get; } = key;
    internal IEnumerable<TelemetryReadingSnapshot> CaptureReadings(DateTimeOffset now, bool sessionReady)
    {
        yield return TelemetryReadingSnapshot.Create(Key, "rpm", _rpm, _receivedAt, now, RpmViewModel.StaleAfter, sessionReady);
        yield return TelemetryReadingSnapshot.Create(DetectionKey, "boolean", _magnetDetected is { } detected ? detected ? 1 : 0 : null,
            _detectionAt, now, RpmViewModel.StaleAfter, sessionReady);
    }
    public string Label => string.Format(CultureInfo.CurrentCulture, UiLanguage.ResourceText("RpmSensor"), channel);
    public string Value => LiveValue is { } rpm ? rpm.ToString("N1") : "—";
    public string RevolutionsPerSecond => LiveValue is { } rpm ? (rpm / 60.0).ToString("N2") : "—";
    public string RevolutionPeriod => LiveValue is > 0 and var rpm ? (60000.0 / rpm).ToString("N1") : "—";
    public string State => UiLanguage.ResourceText(_receivedAt is null ? "RpmWaiting" : _stale ? "RpmStale"
        : _rpm is null ? "RpmInvalid" : _rpm == 0 ? "RpmZero" : "RpmLive");
    public IBrush StateBrush => _stale ? Brushes.DarkOrange : _rpm is null ? Brushes.Gray : Brushes.SeaGreen;
    public string LastReceived => _receivedAt is { } at
        ? string.Format(CultureInfo.CurrentCulture, UiLanguage.ResourceText("RpmLastReceived"), at.ToLocalTime().ToString("HH:mm:ss"))
        : UiLanguage.ResourceText("RpmNoSample");

    public void Receive(float rpm, DateTimeOffset receivedAt)
    {
        // Firmware reports nonnegative RPM; zero means no measured rotation, including no pulses.
        _rpm = float.IsFinite(rpm) && rpm >= 0 ? rpm : null;
        _receivedAt = receivedAt;
        _stale = false;
        SpeedHistory.Add(receivedAt, _rpm);
        Notify();
    }
    public void ReceiveDetection(float value, DateTimeOffset receivedAt)
    {
        // IRQ is a sampled active-low GPIO level, not an interrupt count or sensor health flag.
        _magnetDetected = value == 1 ? true : value == 0 ? false : null;
        _detectionAt = receivedAt;
        _detectionStale = false;
        DetectionHistory.Add(receivedAt, _magnetDetected is { } detected ? detected ? 1 : 0 : null);
        Notify();
    }
    public void RefreshFreshness(DateTimeOffset now)
    {
        SpeedHistory.Trim(now);
        DetectionHistory.Trim(now);
        var stale = _receivedAt is { } at && now - at >= RpmViewModel.StaleAfter;
        var detectionStale = _detectionAt is { } detectionAt && now - detectionAt >= RpmViewModel.StaleAfter;
        if (_stale == stale && _detectionStale == detectionStale) return;
        _stale = stale;
        _detectionStale = detectionStale;
        Notify();
    }
    public void Clear()
    {
        _rpm = null;
        _receivedAt = null;
        _stale = false;
        _magnetDetected = null;
        _detectionAt = null;
        _detectionStale = false;
        SpeedHistory.Clear();
        DetectionHistory.Clear();
        Notify();
    }
    public void Notify()
    {
        foreach (var name in new[] { nameof(Label), nameof(Value), nameof(RevolutionsPerSecond), nameof(RevolutionPeriod),
                     nameof(State), nameof(StateBrush), nameof(LastReceived), nameof(MagnetDetected),
                     nameof(DetectionValue), nameof(DetectionState), nameof(DetectionBrush), nameof(DetectionGlow),
                     nameof(DetectionLastReceived) }) OnPropertyChanged(name);
    }
}
