using System.Globalization;
using Vektor.Desktop.Localization;
using Vektor.Desktop.Models;

namespace Vektor.Desktop.ViewModels;

public sealed partial class MainWindowViewModel
{
    private const string MainPropulsionParameter = "MAIN_PROP_TYPE";
    private const string OmniLayoutParameter = "OMNI_CONF";
    private const string AziLayoutParameter = "AZI_CONF";
    private const string VspLayoutParameter = "VSP_CONF";

    private (PropulsionFamily Family, int Layout)? _offlineVesselLayout;
    private double? _initialMainPropulsion;
    private double? _initialAziLayout;
    private double? _initialOmniLayout;
    private bool _bootPropulsionReported;
    private PropulsionFamily? _bootPropulsion;
    private int? _bootAziLayout;
    private bool _az2BootReported;
    private readonly Dictionary<string, double> _initialAziCalibration = new();
    private bool _updatingVesselLayout;

    public bool CanSelectAzi => Settings.ShowAziPage && (CanConfigureConnection || SupportsAzi);
    public bool SupportsAzi => VspParameters.HasParameter(MainPropulsionParameter) &&
        VspParameters.HasParameter(AziLayoutParameter);
    public bool SupportsAziCalibration => _az2BootReported ||
        AzipodCalibrationViewModel.ParameterNames.Any(VspParameters.HasParameter);
    public AzipodCalibrationViewModel Azi1Calibration { get; }
    public AzipodCalibrationViewModel Azi2Calibration { get; }
    public string AzipodEditingStatus => CanConfigureConnection && ConfigurationEditingEnabled
        ? UiLanguage.ResourceText("VesselOfflineLayout") : SpecialistEditingStatus;

    private bool CanEditAzipodCalibration() =>
        !AzipodTestBusy && !AzipodDraftSaving &&
        (CanEditVehicleConfiguration || (CanConfigureConnection && ConfigurationEditingEnabled));

    private void RefreshAzipodCalibration()
    {
        Azi1Calibration.Refresh();
        Azi2Calibration.Refresh();
        OnPropertyChanged(nameof(AzipodEditingStatus));
    }

    public string AzipodFirmwareDetail => UiLanguage.ResourceText(SupportsAziCalibration
        ? "AzipodManualStatus" : SupportsAzi ? "AzipodAbstractStatus" : "AzipodOfflineStatus");
    public PropulsionFamily? ConfiguredPropulsion => CanConfigureConnection
        ? _offlineVesselLayout?.Family : ReadFamily(VspParameters.ConfirmedValue(MainPropulsionParameter));
    public PropulsionFamily? PropulsionWorkspaceFamily => CanConfigureConnection
        ? _offlineVesselLayout?.Family ?? (Settings.ShowVspPage ? PropulsionFamily.Vsp : PropulsionFamily.Azi)
        : _bootPropulsionReported ? _bootPropulsion
        : ReadFamily(_initialMainPropulsion ?? VspParameters.ConfirmedValue(MainPropulsionParameter));
    public bool IsOmniWorkspace => PropulsionWorkspaceFamily == PropulsionFamily.Omni;
    public bool SupportsOmni => VspParameters.HasParameter(MainPropulsionParameter) && VspParameters.HasParameter(OmniLayoutParameter);
    public bool CanSelectOmni => CanConfigureConnection || SupportsOmni;
    public bool IsAziWorkspace => PropulsionWorkspaceFamily == PropulsionFamily.Azi;
    public bool IsVspWorkspace => PropulsionWorkspaceFamily == PropulsionFamily.Vsp;
    public string VspLayoutName
    {
        get
        {
            int? layout = CanConfigureConnection
                ? ConfiguredPropulsion == PropulsionFamily.Vsp ? _offlineVesselLayout?.Layout : null
                : VspParameters.TryReadShipConfiguration(out var configured) ? configured : null;
            return Routing.Commissioning.VesselChoices.FirstOrDefault(choice =>
                choice.Family == PropulsionFamily.Vsp && choice.Configuration == layout)?.Name
                ?? UiLanguage.ResourceText("VesselLayoutNone");
        }
    }

    public bool PropulsionRebootRequired => !CanConfigureConnection &&
        (AzipodCalibrationRebootRequired || PropulsionSelectionRebootRequired);

    private bool PropulsionSelectionRebootRequired
    {
        get
        {
            if (VspParameters.ConfirmedValue(MainPropulsionParameter) is not double savedFamily) return false;
            var familyChanged = _bootPropulsionReported
                ? ReadFamily(savedFamily) != _bootPropulsion
                : _initialMainPropulsion is double initial && initial != savedFamily;
            if (familyChanged) return true;
            if (ReadFamily(savedFamily) == PropulsionFamily.Omni)
                return _initialOmniLayout is double initialOmni && VspParameters.ConfirmedValue(OmniLayoutParameter) is double savedOmni && initialOmni != savedOmni;
            if (ReadFamily(savedFamily) != PropulsionFamily.Azi ||
                VspParameters.ConfirmedValue(AziLayoutParameter) is not double savedLayout) return false;
            return _bootPropulsionReported
                ? (_bootAziLayout == 1) != (savedLayout == 1)
                : _initialAziLayout is double startingLayout && startingLayout != savedLayout;
        }
    }
    internal bool AzipodCalibrationRebootRequired => !CanConfigureConnection &&
        _initialAziCalibration.Any(parameter =>
            VspParameters.ConfirmedValue(parameter.Key) is double saved && saved != parameter.Value);

    public string PropulsionBootStatus
    {
        get
        {
            if (CanConfigureConnection) return UiLanguage.ResourceText("VesselOfflineLayout");
            if (_bootPropulsionReported)
                return _bootPropulsion switch
                {
                    PropulsionFamily.Vsp => UiLanguage.ResourceText("PropulsionRunningVsp"),
                    PropulsionFamily.Omni => UiLanguage.ResourceText("PropulsionRunningOmni"),
                    PropulsionFamily.Azi when _bootAziLayout == 1 => UiLanguage.ResourceText("PropulsionRunningAziAft"),
                    PropulsionFamily.Azi => UiLanguage.ResourceText("PropulsionRunningAziUnspecified"),
                    _ => UiLanguage.ResourceText("PropulsionInhibited")
                };
            if (!SupportsAzi && !SupportsOmni && VspParameters.HasParameter(VspLayoutParameter))
                return UiLanguage.ResourceText("PropulsionLegacyVsp");
            return UiLanguage.ResourceText("PropulsionBootUnconfirmed");
        }
    }

    public bool HasAzi1Enable => !SupportsAziCalibration && VspParameters.HasParameter("AZI1_ENABLE");
    public bool HasAzi2Enable => !SupportsAziCalibration && VspParameters.HasParameter("AZI2_ENABLE");
    public bool Azi1ReservedEnabled
    {
        get => VspParameters.TryReadGlobal("AZI1_ENABLE", out var value) && value == 1;
        set => VspParameters.TryEditGlobal("AZI1_ENABLE", value ? 1 : 0);
    }
    public bool Azi2ReservedEnabled
    {
        get => VspParameters.TryReadGlobal("AZI2_ENABLE", out var value) && value == 1;
        set => VspParameters.TryEditGlobal("AZI2_ENABLE", value ? 1 : 0);
    }
    public string Azi1EnableStatus => AziEnableStatus("AZI1_ENABLE");
    public string Azi2EnableStatus => AziEnableStatus("AZI2_ENABLE");
    private string AziEnableStatus(string name) =>
        VspParameters.TryReadGlobalStatus(name, out var status) ? UiLanguage.Text(status) : string.Empty;

    private static PropulsionFamily? ReadFamily(double? value) => value switch
    {
        null or 0 => PropulsionFamily.Vsp,
        1 => PropulsionFamily.Azi,
        2 => PropulsionFamily.Omni,
        _ => null
    };

    private void ResetPropulsionBootState()
    {
        _initialMainPropulsion = null;
        _initialAziLayout = null;
        _initialOmniLayout = null;
        _bootPropulsionReported = false;
        _bootPropulsion = null;
        _bootAziLayout = null;
        _az2BootReported = false;
        _azipodAftConfirmed = false;
        _initialAziCalibration.Clear();
    }

    internal void ReceivePropulsionBootStatus(string message)
    {
        const string legacyAzi = "Main propulsion: AZI (abstract), layout ";
        const string manualAzi = "Main propulsion: AZI, layout ";
        if (message == "Main propulsion: VSP")
        {
            _bootPropulsion = PropulsionFamily.Vsp;
            _bootAziLayout = null;
        }
        else if (TryReadLayout(message, manualAzi, out var layout) || TryReadLayout(message, legacyAzi, out layout))
        {
            _bootPropulsion = PropulsionFamily.Azi;
            _bootAziLayout = layout;
            _az2BootReported = message.StartsWith(manualAzi, StringComparison.Ordinal);
        }
        else if (message == "Main propulsion: OMNI PLUS")
        {
            _bootPropulsion = PropulsionFamily.Omni;
            _bootAziLayout = null;
        }
        else if (message == "Invalid MAIN_PROP_TYPE; main propulsion inhibited")
        {
            _bootPropulsion = null;
            _bootAziLayout = null;
        }
        else return;

        _bootPropulsionReported = true;
        RefreshVesselSelection();
        ApplyVrsParameterPresentation();
    }

    private static bool TryReadLayout(string message, string prefix, out byte layout)
    {
        layout = 0;
        return message.StartsWith(prefix, StringComparison.Ordinal) &&
            byte.TryParse(message.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out layout);
    }

    private void RefreshVesselSelection()
    {
        var commissioning = Routing.Commissioning;
        if (!CanConfigureConnection)
        {
            _initialMainPropulsion ??= VspParameters.ConfirmedValue(MainPropulsionParameter);
            _initialAziLayout ??= VspParameters.ConfirmedValue(AziLayoutParameter);
            _initialOmniLayout ??= VspParameters.ConfirmedValue(OmniLayoutParameter);
            foreach (var name in AzipodCalibrationViewModel.ParameterNames)
                if (VspParameters.ConfirmedValue(name) is double value)
                    _initialAziCalibration.TryAdd(name, value);
        }
        var family = ConfiguredPropulsion;
        var layout = CanConfigureConnection ? _offlineVesselLayout?.Layout
            : family == PropulsionFamily.Omni ? VspParameters.ConfirmedValue(OmniLayoutParameter)
            : family == PropulsionFamily.Azi ? VspParameters.ConfirmedValue(AziLayoutParameter)
            : VspParameters.ConfirmedValue(VspLayoutParameter);
        commissioning.SelectedVessel = commissioning.VesselChoices.FirstOrDefault(choice =>
            choice.Family == family && choice.Configuration == layout);
        VesselPreview.VesselConfiguration = (CanConfigureConnection && family == PropulsionFamily.Vsp
            ? _offlineVesselLayout?.Layout : VspParameters.TryReadShipConfiguration(out var vspLayout) ? vspLayout : null) ?? 2;
        VesselPreview.IsAzipod = IsAziWorkspace;
        VesselPreview.IsOmni = IsOmniWorkspace;
        VesselPreview.HasAzipodAftLayout = IsAziWorkspace &&
            (CanConfigureConnection ? _offlineVesselLayout?.Layout == 1
                : _bootPropulsionReported ? _bootAziLayout == 1 : _initialAziLayout == 1);
        Routing.SetAzipodRoutingState(SupportsAzi, SupportsAziCalibration, _bootPropulsionReported,
            _bootPropulsion, _bootAziLayout);
        Routing.SetOmniRoutingState(CanSelectOmni, family == PropulsionFamily.Omni, PropulsionWorkspaceFamily);
        RefreshPropulsionPresentation();
        RefreshAzipodTests();
    }

    private void RefreshPropulsionPresentation()
    {
        OnPropertyChanged(nameof(CanSelectAzi));
        OnPropertyChanged(nameof(CanSelectOmni));
        OnPropertyChanged(nameof(SupportsOmni));
        OnPropertyChanged(nameof(IsOmniWorkspace));
        OnPropertyChanged(nameof(SupportsAzi));
        OnPropertyChanged(nameof(SupportsAziCalibration));
        OnPropertyChanged(nameof(AzipodFirmwareDetail));
        OnPropertyChanged(nameof(ConfiguredPropulsion));
        OnPropertyChanged(nameof(PropulsionWorkspaceFamily));
        OnPropertyChanged(nameof(IsAziWorkspace));
        OnPropertyChanged(nameof(IsVspWorkspace));
        OnPropertyChanged(nameof(VspLayoutName));
        OnPropertyChanged(nameof(PropulsionRebootRequired));
        OnPropertyChanged(nameof(PropulsionBootStatus));
        OnPropertyChanged(nameof(HasAzi1Enable));
        OnPropertyChanged(nameof(HasAzi2Enable));
        OnPropertyChanged(nameof(Azi1ReservedEnabled));
        OnPropertyChanged(nameof(Azi2ReservedEnabled));
        OnPropertyChanged(nameof(Azi1EnableStatus));
        OnPropertyChanged(nameof(Azi2EnableStatus));
    }

    internal (int Generation, bool Offline) VesselLayoutSession =>
        (Volatile.Read(ref _vehicleSessionGeneration), CanConfigureConnection);

    internal async Task ApplyVesselSelectionAsync(CommissioningVesselChoice choice, (int Generation, bool Offline) session)
    {
        if (!Routing.Commissioning.VesselChoices.Any(item => item.Id == choice.Id && item.Family == choice.Family &&
            item.Configuration == choice.Configuration))
            throw new ArgumentException(nameof(choice));
        if (session != VesselLayoutSession)
            throw new InvalidOperationException(UiLanguage.ResourceText("VesselLayoutSessionChanged"));
        if (session.Offline)
        {
            _appSettings.SaveOfflineVesselLayout(choice.Family, choice.Configuration);
            _offlineVesselLayout = (choice.Family, choice.Configuration);
            RefreshVesselSelection();
            return;
        }

        var layoutParameter = choice.Family == PropulsionFamily.Omni ? OmniLayoutParameter : choice.Family == PropulsionFamily.Azi ? AziLayoutParameter : VspLayoutParameter;
        if (AzipodTestBusy || AzipodDraftSaving || _updatingVesselLayout || !VspParameters.HasParameter(layoutParameter) ||
            (choice.Family == PropulsionFamily.Azi && !SupportsAzi) ||
            (choice.Family == PropulsionFamily.Omni && !SupportsOmni) ||
            !CanWriteVspParameter() || VspParameters.HasPendingWrites)
            throw new InvalidOperationException(UiLanguage.ResourceText("VesselLayoutVehicleUnavailable"));

        _updatingVesselLayout = true;
        try
        {
            await ApplyPropulsionParameterAsync(layoutParameter, choice.Configuration);
            if (session != VesselLayoutSession)
                throw new InvalidOperationException(UiLanguage.ResourceText("VesselLayoutSessionChanged"));
            if (VspParameters.HasParameter(MainPropulsionParameter))
                await ApplyPropulsionParameterAsync(MainPropulsionParameter, (int)choice.Family);
        }
        finally { _updatingVesselLayout = false; }
    }

    private async Task ApplyPropulsionParameterAsync(string name, int value)
    {
        if (VspParameters.ConfirmedValue(name) == value) return;
        ValidateRawOmniWrite(name,value);
        VspParameters.Receive(await WritePropulsionParameterAsync(name, value));
    }
}
