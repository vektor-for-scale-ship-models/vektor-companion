using Vektor.Desktop.Localization;

namespace Vektor.Desktop.ViewModels;

/// <summary>Shared target configuration; independent per-shaft governor status.</summary>
public sealed class VspGovernorViewModel : ViewModelBase
{
    internal static readonly string[] ParameterNames =
        ["VRPM_ENABLE", "VRPM_RPM_LOW", "VRPM_RPM_HIGH", "VRPM_DB", "VRPM_SLEW_FAST",
         "VRPM_SLEW_SLOW", "VRPM_NEAR_RPM", "VRPM_START_MAX", "VRPM_TEL_HZ", "VRPM_START_TMO"];
    public IReadOnlyList<VspNumericSetting> Settings { get; }
    public bool IsAvailable => Settings.Any(s => s.IsAvailable);

    public VspGovernorViewModel(VspLiveParametersViewModel parameters, Func<bool> canEdit)
    {
        string[] labels = ["Enable RPM governor (0/1)", "Target at 1500 µs", "Target at 2000 µs", "RPM deadband (±)",
            "Fast throttle slew", "Slow throttle slew", "Slow approach distance", "Startup pulse", "RPM telemetry rate (0 = off)", "Startup timeout"];
        decimal[] minima = [0, 0, 0, 0, 1, 1, 1, 1001, 0, .1m];
        decimal[] maxima = [1, 60000, 60000, 1000, 100, 100, 60000, 1500, 50, 60];
        Settings = ParameterNames.Select((name, i) => new VspNumericSetting(parameters, name, labels[i],
            minima[i], maxima[i], i is >= 1 and <= 6 or 9 ? .1m : 1, i is >= 1 and <= 6 or 9 ? "F1" : "F0",
            i is 1 or 2 or 3 or 6 ? "RPM" : i is 4 or 5 ? "µs/s" : i == 7 ? "µs" : i == 8 ? "Hz" : i == 9 ? "s" : "", canEdit)).ToArray();
        parameters.ValuesChanged += Refresh;
        UiLanguage.Changed += (_, _) => { foreach (var setting in Settings) setting.RefreshLanguage(); };
        Refresh();
    }

    public void Refresh()
    {
        foreach (var setting in Settings) { setting.Refresh(); setting.RefreshEditingPermission(); }
        OnPropertyChanged(nameof(IsAvailable));
    }

    internal static bool ValidValue(string name, double value) => double.IsFinite(value) && value >= 0 && (name switch
    {
        "VRPM_ENABLE" => value is 0 or 1,
        "VRPM_RPM_LOW" or "VRPM_RPM_HIGH" => value <= 60000,
        "VRPM_DB" => value <= 1000,
        "VRPM_SLEW_FAST" or "VRPM_SLEW_SLOW" => value is >= 1 and <= 100,
        "VRPM_NEAR_RPM" => value is >= 1 and <= 60000,
        "VRPM_START_MAX" => value is >= 1001 and <= 1500 && value == Math.Truncate(value),
        "VRPM_TEL_HZ" => value <= 50 && value == Math.Truncate(value),
        "VRPM_START_TMO" => value is >= 0.1 and <= 60,
        _ => false
    });
}

public sealed partial class VspGovernorStatusViewModel : ViewModelBase
{
    private int? _mask;
    private DateTimeOffset? _receivedAt;
    public int? Mask => _mask;
    public IReadOnlyList<VspGovernorBitViewModel> Bits { get; } = Enumerable.Range(0, 11).Select(bit => new VspGovernorBitViewModel(bit)).ToArray();
    public string State => UiLanguage.ResourceText(_mask is not { } mask ? "VspGovernorUnavailable" :
        (mask & 1) == 0 ? "VspGovernorManual" :
        (mask & 256) == 0 ? "VspGovernorInvalidConfiguration" :
        (mask & 1024) != 0 ? "VspGovernorInhibited" :
        (mask & 2) == 0 ? "VspGovernorInputMissing" :
        (mask & 512) != 0 ? "VspGovernorStarting" :
        (mask & 32) != 0 ? "VspGovernorActive" : "VspGovernorStopped");
    public string MaskText => _mask is { } mask ? $"0x{mask:X3}" +
        ((mask & ~2047) != 0 ? $" · {UiLanguage.ResourceText("VspGovernorUnknownBits")} 0x{mask & ~2047:X}" : "") : "—";

    public VspGovernorStatusViewModel() => UiLanguage.Changed += (_, _) => Publish();

    public void Receive(float value, DateTimeOffset receivedAt)
    {
        _receivedAt = receivedAt;
        _mask = float.IsFinite(value) && value is >= 0 and <= ushort.MaxValue && value == MathF.Truncate(value) ? (int)value : null;
        Publish();
    }

    public void RefreshFreshness(DateTimeOffset now)
    {
        if (_receivedAt is { } at && now - at > TimeSpan.FromSeconds(3)) Clear();
    }

    public void Clear() { _receivedAt = null; _mask = null; Publish(); }
    private void Publish()
    {
        OnPropertyChanged(nameof(Mask));
        OnPropertyChanged(nameof(State));
        OnPropertyChanged(nameof(MaskText));
        foreach (var bit in Bits) bit.Refresh(_mask);
    }
}

public sealed class VspGovernorBitViewModel(int bit) : ViewModelBase
{
    private int? _mask;
    public string Label => $"{bit} · {UiLanguage.ResourceText("VspGovernorBit" + bit)}";
    public bool IsActive => _mask is { } mask && (mask & (1 << bit)) != 0;
    public string Status => UiLanguage.ResourceText(_mask is null ? "ThrUnknown" : IsActive ? "ThrSet" : "ThrClear");
    public void Refresh(int? mask)
    {
        _mask = mask;
        OnPropertyChanged(nameof(Label));
        OnPropertyChanged(nameof(IsActive));
        OnPropertyChanged(nameof(Status));
    }
}
