using Vektor.Desktop.Localization;

namespace Vektor.Desktop.ViewModels;

/// <summary>Firmware-backed vector controls for one VSP settings tab.</summary>
public sealed class VspVectorSettingsViewModel : ViewModelBase
{
    private readonly VspLiveParametersViewModel _parameters;
    private readonly string _modeName;
    private bool _reading;
    private bool _editingAllowed;
    private bool _vectorEnabled;

    public VspVectorSettingsViewModel(int unit, VspLiveParametersViewModel parameters)
    {
        _parameters = parameters;
        _modeName = $"VSP{unit}_VMODE";
        Deadband = new VspNumericSetting(parameters, $"VSP{unit}_VDB", "Vector neutral deadband", 0, 250, 1, "F0", "µs", () => _editingAllowed);
        Slew = new VspNumericSetting(parameters, $"VSP{unit}_VSLEW", "Vector slew rate", 0.01m, 100, 0.01m, "F2", "/s", () => _editingAllowed);
        MapAngle = new VspNumericSetting(parameters, $"VSP{unit}_MAP_ANG", "Installation angle", 0, 359.99m, 0.1m, "F2", "°", () => _editingAllowed);
        _parameters.ValuesChanged += Refresh;
        UiLanguage.Changed += (_, _) => { Deadband.RefreshLanguage(); Slew.RefreshLanguage(); MapAngle.RefreshLanguage(); OnPropertyChanged(nameof(ModeDescription)); };
        Refresh();
    }

    public VspNumericSetting MapAngle { get; }
    public VspNumericSetting Deadband { get; }
    public VspNumericSetting Slew { get; }
    public bool HasMode => _parameters.HasParameter(_modeName);
    public bool CanEditMode => HasMode && _editingAllowed;
    public string ModeStatus => _parameters.TryReadGlobalStatus(_modeName, out var status) &&
        status is not ("Vehicle value" or "Matches vehicle" or "Not reported by firmware") ? status : "";
    public string ModeDescription => !_parameters.TryReadGlobal(_modeName, out var mode) ? "—" :
        mode == 0 ? UiLanguage.Text("Legacy rod mode") :
        mode == 1 ? UiLanguage.Text("Vector thrust mode") : $"{UiLanguage.Text("Invalid mode")}: {mode}";
    public bool VectorEnabled
    {
        get => _vectorEnabled;
        set
        {
            if (!SetField(ref _vectorEnabled, value) || _reading) return;
            if (!CanEditMode || !_parameters.TryEditGlobal(_modeName, value ? 1 : 0)) Refresh();
        }
    }
    public void SetEditingAllowed(bool allowed)
    {
        _editingAllowed = allowed;
        OnPropertyChanged(nameof(CanEditMode));
        MapAngle.RefreshEditingPermission();
        Deadband.RefreshEditingPermission();
        Slew.RefreshEditingPermission();
    }
    public void Refresh()
    {
        _reading = true;
        try
        {
            VectorEnabled = _parameters.TryReadGlobal(_modeName, out var mode) && mode == 1;
            MapAngle.Refresh();
            Deadband.Refresh();
            Slew.Refresh();
        }
        finally { _reading = false; }
        OnPropertyChanged(nameof(HasMode));
        OnPropertyChanged(nameof(CanEditMode));
        OnPropertyChanged(nameof(ModeStatus));
        OnPropertyChanged(nameof(ModeDescription));
    }
}
