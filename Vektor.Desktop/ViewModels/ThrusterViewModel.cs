using Vektor.Desktop.Localization;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

/// <summary>One independent actuator, using the current firmware parameter and named-float contract.</summary>
public sealed class ThrusterViewModel : ViewModelBase
{
    private readonly VspLiveParametersViewModel _parameters;
    private readonly Func<bool> _canEdit;
    private readonly string _prefix;
    private readonly string _telemetry;
    private readonly RoutingViewModel? _routing;
    private string _routes = "";
    private readonly Dictionary<string, double?> _readings = new();
    private static readonly string[] StateKeys = ["ThrStateDisabled", "ThrStateNeutral", "ThrStateManual", "ThrStateHeading", "ThrStateInputLost", "ThrStateConfig"];
    public ThrusterViewModel(bool bow, VspLiveParametersViewModel parameters, Func<bool> canEdit, RoutingViewModel? routing = null)
    {
        _parameters = parameters;
        _canEdit = canEdit;
        _routing = routing;
        _prefix = bow ? "THR_BOW_" : "THR_STN_";
        _telemetry = bow ? "THRBOW" : "THRSTN";
        Settings = [
            Setting("ENABLE", "ThrMaster", 0, 1, 1, "F0", "0/1"),
            Setting("MID", "ThrMid", 1000, 2000, 1, "F0", "µs"),
            Setting("DB", "ThrDeadband", 0, 250, 1, "F0", "µs"),
            Setting("MAX", "ThrMaximum", 0, 1, .01m, "F2", ""),
            Setting("SLEW", "ThrSlew", .01m, 100, .01m, "F2", "/s"),
            Setting("DST", bow ? "ThrBowDistance" : "ThrSternDistance", 0, 32767, 1, "F0", "cm"),
            Setting("HDG_EN", "ThrHeadingEnable", 0, 1, 1, "F0", "0/1"),
            Setting("HDG_SIGN", "ThrHeadingSign", -1, 1, 2, "F0", "±1"),
            Setting("HDG_MAX", "ThrHeadingMaximum", 0, 1, .01m, "F2", "")
        ];
        Reasons = Enumerable.Range(0, 11).Select(bit => new ThrusterReasonViewModel(bit)).ToArray();
        _parameters.ValuesChanged += RefreshSettings;
        UiLanguage.Changed += (_, _) => { foreach (var setting in Settings) setting.RefreshLanguage(); Publish(); };
        RefreshSettings();
    }
    private VspNumericSetting Setting(string suffix, string label, decimal min, decimal max, decimal step, string format, string units) =>
        new(_parameters, _prefix + suffix, UiLanguage.ResourceText(label, "en"), min, max, step, format, units, () => _canEdit());
    public IReadOnlyList<VspNumericSetting> Settings { get; }
    public bool HasSettings => Settings.Any(setting => setting.IsAvailable);
    public IReadOnlyList<ThrusterReasonViewModel> Reasons { get; }
    public string Endpoint => _telemetry + ".IN → " + _telemetry + ".OUT → PWM";
    public string Routes => _routes;
    public string FunctionGate => _telemetry == "THRBOW" ? "VFN TYPE=3" : "VFN TYPE=4";
    public string Output => Reading("PWM") is double value ? $"{value:F0} µs" : "—";
    public string State => Reading("ST") is double value ? value <= 5 ? Text(StateKeys[(int)value]) : $"{Text("ThrUnknownState")} {value:F0}" : Text("ThrNoTelemetry");
    public bool IsManual => Reading("ST") == 2;
    public bool IsHeadingAssist => Reading("ST") == 3;
    public bool HasKnownState => Reading("ST") is >= 0 and <= 5;
    public bool IsStateAlert => Reading("ST") is 1 or 4 or 5;
    public string StatusText => Reading("ST") is 2 or 3 ? Text("ThrStatusReady") : State;
    public string Gate => Reading("EN") is double value ? Text(value == 1 ? "ThrGateEnabled" : "ThrGateDisabled") : Text("ThrNoTelemetry");
    public string ReasonMask => Reading("RB") is double value ? $"0x{(int)value:X4}" + (value == 0 ? " · " + Text("ThrNoReasons") : "") + (((int)value & ~2047) != 0 ? " · " + Text("ThrUnknownBits") : "") : Text("ThrNoTelemetry");
    public string ConfigurationWarning => _parameters.TryReadGlobal(_prefix + "MAX", out var max) && _parameters.TryReadGlobal(_prefix + "HDG_MAX", out var headingMax) && headingMax > max ? Text("ThrLimitInvalid") : "";
    private double? Reading(string suffix) => _readings.GetValueOrDefault(suffix);
    public void RefreshSettings()
    {
        foreach (var setting in Settings) { setting.Refresh(); setting.RefreshEditingPermission(); }
        OnPropertyChanged(nameof(HasSettings));
        OnPropertyChanged(nameof(ConfigurationWarning));
    }
    public void RefreshTelemetry(SignalTelemetryRegistry signals, DateTimeOffset now)
    {
        if (_routing is not null)
        {
            _routes = string.Join("\n", _routing.Routes.Where(row => row.Destination == _telemetry + ".IN" || row.Source == _telemetry + ".OUT")
                .Select(row => $"RT{row.Slot}: {row.Source} → {row.Destination}" + (row.Modified ? " · " + Text("ThrRouteDraft") : "")));
            if (_routes.Length == 0) _routes = Text("ThrNoRoutes");
            OnPropertyChanged(nameof(Routes));
        }
        foreach (var suffix in new[] { "PWM", "ST", "EN", "RB" })
        {
            double? next = signals.TryGet(_telemetry + "_" + suffix, out var sample, now: now) ? sample.Value : null;
            _readings[suffix] = next;
        }
        Publish();
    }
    private void Publish()
    {
        foreach (var property in new[] { nameof(Output), nameof(State), nameof(Gate), nameof(ReasonMask), nameof(ConfigurationWarning) }) OnPropertyChanged(property);
        OnPropertyChanged(nameof(IsManual));
        OnPropertyChanged(nameof(IsHeadingAssist));
        OnPropertyChanged(nameof(HasKnownState));
        OnPropertyChanged(nameof(IsStateAlert));
        OnPropertyChanged(nameof(StatusText));
        foreach (var reason in Reasons) reason.Refresh(Reading("RB") is double mask ? (int)mask : null);
    }
    internal static bool IsTelemetryKey(string name) => name is "THRBOW_PWM" or "THRSTN_PWM" or "THRBOW_ST" or "THRSTN_ST" or "THRBOW_EN" or "THRSTN_EN" or "THRBOW_RB" or "THRSTN_RB";
    internal static bool ValidTelemetry(string name, float value) => float.IsFinite(value) && value == MathF.Truncate(value) && value >= 0 &&
        (name.EndsWith("_PWM") ? value is >= 1000 and <= 2000 : name.EndsWith("_EN") ? value <= 1 : name.EndsWith("_RB") ? value <= ushort.MaxValue : value <= byte.MaxValue);
    private static string Text(string key) => UiLanguage.ResourceText(key);
}

public sealed class ThrusterReasonViewModel(int bit) : ViewModelBase
{
    private int? _mask;
    public string Label => $"{bit} · {UiLanguage.ResourceText("ThrReason" + bit)}";
    public string Status => UiLanguage.ResourceText(_mask is null ? "ThrUnknown" : (_mask.Value & (1 << bit)) != 0 ? "ThrSet" : "ThrClear");
    public bool IsActive => _mask is int mask && (mask & (1 << bit)) != 0;
    public bool IsClear => _mask is int mask && (mask & (1 << bit)) == 0;
    public string AccessibleStatus => $"{Label}: {Status}";
    public void Refresh(int? mask)
    {
        _mask = mask;
        OnPropertyChanged(nameof(Label)); OnPropertyChanged(nameof(Status)); OnPropertyChanged(nameof(IsActive));
        OnPropertyChanged(nameof(IsClear)); OnPropertyChanged(nameof(AccessibleStatus));
    }
}
