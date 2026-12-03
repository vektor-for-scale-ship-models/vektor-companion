using Vektor.Desktop.Localization;

namespace Vektor.Desktop.ViewModels;

public sealed class VspAllocatorSettingsViewModel : ViewModelBase
{
    internal static readonly string[] ParameterNames =
    [
        "VNAV_VSP_EN", "VNAV_VSP1_X", "VNAV_VSP1_Y", "VNAV_VSP1_F",
        "VNAV_VSP2_X", "VNAV_VSP2_Y", "VNAV_VSP2_F", "VNAV_VSP_BOW_F", "VNAV_VSP_RPM",
        "VNAV_AL_MAX_SRG", "VNAV_AL_MAX_SWAY", "VNAV_AL_MAX_YAW"
    ];
    private readonly VspLiveParametersViewModel _parameters;
    public bool IsAvailable => _parameters.HasParameter("VNAV_VSP_EN");
    public IReadOnlyList<VspNumericSetting> Settings { get; }

    public VspAllocatorSettingsViewModel(VspLiveParametersViewModel parameters, Func<bool> canEdit)
    {
        _parameters = parameters;
        string[] labels = ["Enable coordinated VSP navigation (0/1)", "Port VSP forward position", "Port VSP starboard position",
            "Port VSP force capacity", "Starboard VSP forward position", "Starboard VSP starboard position",
            "Starboard VSP force capacity", "AFT bow force capacity", "Minimum measured shaft RPM",
            "Maximum surge force", "Maximum sway force", "Maximum yaw moment"];
        Settings = ParameterNames.Select((name, i) => new VspNumericSetting(parameters, name, labels[i],
            i is 1 or 2 or 4 or 5 ? -1_000_000 : 0, i == 0 ? 1 : 1_000_000,
            i is 0 or 8 ? 1 : .01m, i is 0 or 8 ? "F0" : "F2", i is 1 or 2 or 4 or 5 ? "m" : i == 8 ? "rpm" : "", canEdit)).ToArray();
        parameters.ValuesChanged += Refresh;
        UiLanguage.Changed += (_, _) => { foreach (var setting in Settings) setting.RefreshLanguage(); };
        Refresh();
    }

    public void Refresh()
    {
        foreach (var setting in Settings) { setting.Refresh(); setting.RefreshEditingPermission(); }
        OnPropertyChanged(nameof(IsAvailable));
    }

    internal static bool ValidValue(string name, double value) => double.IsFinite(value) && (name switch
    {
        "VNAV_VSP_EN" => value is 0 or 1,
        "VNAV_VSP1_X" or "VNAV_VSP1_Y" or "VNAV_VSP2_X" or "VNAV_VSP2_Y" => true,
        _ => value >= 0
    });
}
