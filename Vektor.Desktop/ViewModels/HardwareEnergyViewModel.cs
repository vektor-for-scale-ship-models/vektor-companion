using System.Globalization;
using Avalonia.Media;
using Vektor.Desktop.Localization;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

/// <summary>Board measurement points from the Vektor MeasurePoints firmware module.</summary>
public sealed class HardwareEnergyViewModel : ViewModelBase
{
    public const int CategoryIndex = 13; // Appended to preserve existing Hardware destinations.
    public static readonly TimeSpan StaleAfter = TimeSpan.FromSeconds(3);

    public IReadOnlyList<EnergyVoltageViewModel> Voltages { get; } =
    [
        new("MP_V_VCC", "EnergyServoVcc"),
        new("MP_V_V5", "EnergyFiveVolt"),
        new("MP_V_VCAN", "EnergyCanPower"),
        new("MP_V_BAT", "EnergyBattery")
    ];

    private double? _telemetryRate;
    public string TelemetryRate => _telemetryRate is not { } rate
        ? UiLanguage.ResourceText("EnergyRateUnknown")
        : rate <= 0 ? UiLanguage.ResourceText("EnergyRateDisabled")
        : string.Format(CultureInfo.CurrentCulture, UiLanguage.ResourceText("EnergyRateEnabled"), Math.Min(rate, 50));

    public static bool IsVoltageKey(string name) => name is "MP_V_VCC" or "MP_V_V5" or "MP_V_VCAN" or "MP_V_BAT";

    public void Receive(ReceivedNamedValueFloat reading, DateTimeOffset receivedAt)
    {
        var voltage = Voltages.FirstOrDefault(item => item.Key == reading.Name);
        voltage?.Receive(reading.Value, receivedAt);
    }

    public void Receive(ReceivedParameter parameter)
    {
        if (parameter.Name != "MP_TEL_HZ") return;
        _telemetryRate = double.IsFinite(parameter.Value) ? parameter.Value : null;
        OnPropertyChanged(nameof(TelemetryRate));
    }

    public void RefreshFreshness(DateTimeOffset now)
    {
        foreach (var voltage in Voltages) voltage.RefreshFreshness(now);
    }

    public void RefreshLanguage()
    {
        OnPropertyChanged(nameof(TelemetryRate));
        foreach (var voltage in Voltages) voltage.RefreshLanguage();
    }

    public void Clear()
    {
        _telemetryRate = null;
        OnPropertyChanged(nameof(TelemetryRate));
        foreach (var voltage in Voltages) voltage.Clear();
    }
}

public sealed class EnergyVoltageViewModel(string key, string labelKey) : ViewModelBase
{
    private float? _voltage;
    private DateTimeOffset? _receivedAt;
    private bool _stale;

    public string Key { get; } = key;
    internal TelemetryReadingSnapshot CaptureReading(DateTimeOffset now, bool sessionReady) =>
        TelemetryReadingSnapshot.Create(Key, "V", _voltage, _receivedAt, now, HardwareEnergyViewModel.StaleAfter, sessionReady);
    public string Label => UiLanguage.ResourceText(labelKey);
    public string Value => !_stale && _voltage is { } volts ? $"{volts:F2} V" : "—";
    public string State => UiLanguage.ResourceText(_receivedAt is null ? "EnergyWaiting"
        : _stale ? "EnergyStale" : _voltage is null ? "EnergyUnavailable" : "EnergyLive");
    public IBrush StateBrush => _stale ? Brushes.DarkOrange : _voltage is null ? Brushes.Gray : Brushes.SeaGreen;
    public string LastReceived => _receivedAt is { } at
        ? string.Format(CultureInfo.CurrentCulture, UiLanguage.ResourceText("EnergyLastReceived"), at.ToLocalTime().ToString("HH:mm:ss"))
        : UiLanguage.ResourceText("EnergyNoSample");

    public void Receive(float voltage, DateTimeOffset receivedAt)
    {
        // Firmware sends NaN when the ADC source could not be allocated. Zero volts is valid.
        _voltage = float.IsFinite(voltage) ? voltage : null;
        _receivedAt = receivedAt;
        _stale = false;
        Notify();
    }

    public void RefreshFreshness(DateTimeOffset now)
    {
        var stale = _receivedAt is { } at && now - at >= HardwareEnergyViewModel.StaleAfter;
        if (_stale == stale) return;
        _stale = stale;
        Notify();
    }

    public void Clear()
    {
        _voltage = null;
        _receivedAt = null;
        _stale = false;
        Notify();
    }

    public void RefreshLanguage() => Notify();

    private void Notify()
    {
        OnPropertyChanged(nameof(Label));
        OnPropertyChanged(nameof(Value));
        OnPropertyChanged(nameof(State));
        OnPropertyChanged(nameof(StateBrush));
        OnPropertyChanged(nameof(LastReceived));
    }
}
