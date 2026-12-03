using Vektor.Desktop.Localization;
using Vektor.Desktop.Models;

namespace Vektor.Desktop.ViewModels;

public sealed class AzipodCalibrationViewModel : ViewModelBase
{
    private static readonly (string Suffix, decimal Default, decimal Min, decimal Max, string Units)[] Fields =
    [
        ("ANG_MIN", -90, -360, 360, "°"),
        ("ANG_MAX", 90, -360, 360, "°"),
        ("OFFSET", 0, -360, 360, "°"),
        ("REV", 0, 0, 1, ""),
        ("REV_OPT", 1, 0, 1, ""),
        ("UNREACH", 0, 0, 1, ""),
        ("DB", 25, 0, 250, "µs"),
        ("RATE", 90, 1, 720, "°/s"),
        ("REV_HYST", 15, 0, 180, "°"),
        ("REV_DLY", 500, 0, 5000, "ms"),
        ("ALIGN", 5, 0, 45, "°"),
        ("SLEW", 1, 0, 100, "/s")
    ];

    internal static IEnumerable<string> ParameterNames { get; } =
        (from pod in new[] { 1, 2 } from field in Fields select $"AZI{pod}_{field.Suffix}").ToArray();

    private readonly Func<bool> _canPreview;
    private readonly string _prefix;
    private readonly Dictionary<string, decimal> _previewValues;
    private readonly IReadOnlyList<VspNumericSetting> _advancedSettings;
    private bool _visualEditorAvailable;
    private AzipodPwmMapping _previewSteering = new(1000, 2000, false);
    private AzipodPwmMapping _previewMotor = new(1000, 2000, false);

    internal AzipodCalibrationViewModel(int pod, VspLiveParametersViewModel parameters, Func<bool> canEdit,
        Func<bool> canPreview)
    {
        _canPreview = canPreview;
        _prefix = $"AZI{pod}_";
        _previewValues = Fields.ToDictionary(field => $"AZI{pod}_{field.Suffix}", field => field.Default);
        _previewValues[_prefix + "OFFSET"] = 180;
        _previewValues[_prefix + "REV"] = 1;
        Settings = Fields.Select(field =>
        {
            var slew = field.Suffix == "SLEW";
            var name = $"AZI{pod}_{field.Suffix}";
            return new VspNumericSetting(parameters, name,
                UiLanguage.ResourceText("AzipodCal_" + field.Suffix, "en"), field.Min, field.Max,
                slew ? .01m : 1m, slew ? "G" : "F0", field.Units, canEdit,
                () => IsOfflinePreview ? _previewValues[name] : null, value => TryEditPreview(name, value));
        }).ToArray();
        _advancedSettings = Settings.Where(setting => setting.Name[5..] is
            "REV_OPT" or "UNREACH" or "DB" or "REV_HYST" or "ALIGN" or "SLEW").ToArray();
        parameters.ValuesChanged += Refresh;
        UiLanguage.Changed += (_, _) =>
        {
            foreach (var setting in Settings) setting.RefreshLanguage();
        };
        Refresh();
    }

    public IReadOnlyList<VspNumericSetting> Settings { get; }
    public IReadOnlyList<VspNumericSetting> DisplayedSettings => _visualEditorAvailable ? _advancedSettings : Settings;
    public bool HasSettings => Settings.Any(setting => setting.IsAvailable);
    public bool IsOfflinePreview => _canPreview();

    internal AzipodCalibrationSetup OfflineSetup => new(
        PreviewValue("ANG_MIN"), PreviewValue("ANG_MAX"), PreviewValue("OFFSET"), PreviewValue("REV") == 1,
        PreviewValue("RATE"), PreviewValue("REV_DLY"), _previewSteering, _previewMotor);

    private int PreviewValue(string suffix) => (int)_previewValues[_prefix + suffix];

    internal void ApplyOfflineSetup(AzipodCalibrationSetup setup)
    {
        _previewValues[_prefix + "ANG_MIN"] = setup.MinimumAngle;
        _previewValues[_prefix + "ANG_MAX"] = setup.MaximumAngle;
        _previewValues[_prefix + "OFFSET"] = setup.Offset;
        _previewValues[_prefix + "REV"] = setup.Reversible ? 1 : 0;
        _previewValues[_prefix + "RATE"] = setup.Rate;
        _previewValues[_prefix + "REV_DLY"] = setup.ReversalDelay;
        _previewSteering = setup.Steering;
        _previewMotor = setup.Motor;
        Refresh();
    }

    internal void SetVisualEditorAvailable(bool available)
    {
        if (SetField(ref _visualEditorAvailable, available, nameof(DisplayedSettings))) Refresh();
    }

    internal void Refresh()
    {
        foreach (var setting in Settings)
        {
            setting.Refresh();
            setting.RefreshEditingPermission();
        }
        OnPropertyChanged(nameof(HasSettings));
        OnPropertyChanged(nameof(IsOfflinePreview));
    }

    private bool TryEditPreview(string name, decimal value)
    {
        var numeric = (double)value;
        if (!ValidValue(name, numeric) || !ValidTravelEdit(name, numeric, other => (double)_previewValues[other]))
            return false;
        _previewValues[name] = value;
        return true;
    }

    internal static bool IsParameter(string name) =>
        ParameterNames.Contains(name, StringComparer.OrdinalIgnoreCase);

    internal static bool ValidValue(string name, double value)
    {
        var suffix = name[5..].ToUpperInvariant();
        var field = Fields.First(field => field.Suffix == suffix);
        return value >= (double)field.Min && value <= (double)field.Max &&
            (suffix == "SLEW" ? (float)value > 0 : value == Math.Truncate(value));
    }

    internal static bool ValidTravelEdit(string name, double value, Func<string, double?> readValue)
    {
        if (name.EndsWith("_ANG_MIN", StringComparison.OrdinalIgnoreCase))
            return readValue(name[..^3] + "MAX") is double maximum && maximum - value is > 0 and < 360;
        if (name.EndsWith("_ANG_MAX", StringComparison.OrdinalIgnoreCase))
            return readValue(name[..^3] + "MIN") is double minimum && value - minimum is > 0 and < 360;
        return true;
    }
}
