using System.Collections.ObjectModel;
using System.Globalization;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

public sealed record SerialProtocolChoice(string Label, int? ProtocolValue)
{
    public bool IsAdvanced => ProtocolValue is null;
}

public sealed record SerialBaudChoice(string Label, int? ParameterValue)
{
    public bool IsCustom => ParameterValue is null;
}

/// <summary>
/// One ArduPilot SERIALx slot. Confirmed values always describe the controller;
/// draft values are local UI edits until Apply is explicitly requested.
/// </summary>
public sealed class SerialPortViewModel : ViewModelBase
{
    public const int HottTelemetryProtocol = 27;
    public const int IBusTelemetryProtocol = 49;
    private readonly Action<SerialPortViewModel> _onEdited;
    private bool _suppressEdit;
    private bool _editingEnabled;
    private bool _hasProtocol;
    private bool _hasBaud;
    private int _confirmedProtocol = -1;
    private int _confirmedBaud = 115;
    private int _draftProtocol = -1;
    private int _draftBaud = 115;
    private SerialProtocolChoice? _selectedFunctionChoice;
    private SerialBaudChoice? _selectedBaudChoice;
    private decimal? _advancedProtocol = -1;
    private decimal? _customBaudCode = 115;
    private bool _writing;
    private bool _conflict;
    private bool _needsReboot;
    private string _validationMessage = string.Empty;
    private string _warningMessage = string.Empty;
    private string _writeStatus = string.Empty;
    private string _rcProtocol = string.Empty;
    private bool _rcSignalActive;

    public SerialPortViewModel(int number, Action<SerialPortViewModel> onEdited)
    {
        Number = number;
        _onEdited = onEdited;
        _selectedFunctionChoice = ProtocolChoices[0];
        _selectedBaudChoice = BaudChoices.First(choice => choice.ParameterValue == 115);
    }

    public static IReadOnlyList<SerialProtocolChoice> ProtocolChoices { get; } =
    [
        new("Disabled", -1),
        new("MAVLink 2", 2),
        new("GPS", 5),
        new("RC Input", 23),
        new("Graupner HoTT", HottTelemetryProtocol),
        new("FlySky i-BUS", IBusTelemetryProtocol),
        new("Other / Advanced…", null)
    ];

    public static IReadOnlyList<SerialBaudChoice> BaudChoices { get; } =
    [
        new("9600", 9),
        new("19200", 19),
        new("38400", 38),
        new("57600", 57),
        new("111100", 111),
        new("115200", 115),
        new("230400", 230),
        new("256000", 256),
        new("460800", 460),
        new("500000", 500),
        new("921600", 921),
        new("1.5 Mbit/s", 1500),
        new("2 Mbit/s", 2000),
        new("Custom parameter value…", null)
    ];

    public int Number { get; }
    public string Label => $"SERIAL{Number}";
    public string ProtocolParameter => $"SERIAL{Number}_PROTOCOL";
    public string BaudParameter => $"SERIAL{Number}_BAUD";
    public string ParameterSummary => $"{ProtocolParameter} · {BaudParameter}";
    public IReadOnlyList<SerialProtocolChoice> FunctionChoices => ProtocolChoices;
    public IReadOnlyList<SerialBaudChoice> AvailableBaudChoices => BaudChoices;

    public bool IsAvailable => _hasProtocol;
    public bool HasProtocolParameter => _hasProtocol;
    public bool HasBaudParameter => _hasBaud;
    public int ConfirmedProtocol => _confirmedProtocol;
    public int ConfirmedBaud => _confirmedBaud;
    public int DraftProtocol => _draftProtocol;
    public int DraftBaud => _draftBaud;
    public bool IsWriting => _writing;
    public bool HasConflict => _conflict;
    public bool NeedsReboot => _needsReboot;
    internal int? ProtocolBeforeWrite { get; private set; }
    public bool CanEdit => _editingEnabled && _hasProtocol && !_writing;
    public bool HasChanges => _hasProtocol &&
        (_draftProtocol != _confirmedProtocol || (UsesBaud(_draftProtocol) && _hasBaud && _draftBaud != _confirmedBaud));
    public bool CanApply => CanEdit && HasChanges && !_conflict && string.IsNullOrEmpty(_validationMessage);
    public bool CanRevert => CanEdit && HasChanges;
    public bool IsAdvancedProtocolVisible => _selectedFunctionChoice?.IsAdvanced == true;
    public bool IsBaudEditorVisible => _hasBaud && UsesBaud(_draftProtocol);
    public bool IsCustomBaudVisible => IsBaudEditorVisible && _selectedBaudChoice?.IsCustom == true;
    public bool HasValidationMessage => !string.IsNullOrWhiteSpace(_validationMessage);
    public bool HasWarningMessage => !string.IsNullOrWhiteSpace(_warningMessage);
    public bool HasWriteStatus => !string.IsNullOrWhiteSpace(_writeStatus);

    public SerialProtocolChoice? SelectedFunctionChoice
    {
        get => _selectedFunctionChoice;
        set
        {
            if (value is null || ReferenceEquals(_selectedFunctionChoice, value)) return;
            _selectedFunctionChoice = value;
            OnPropertyChanged(nameof(SelectedFunctionChoice));
            if (value.ProtocolValue is { } protocol)
            {
                _draftProtocol = protocol;
            }
            else
            {
                _advancedProtocol = _draftProtocol;
                OnPropertyChanged(nameof(AdvancedProtocol));
            }
            NotifyDraftChanged();
        }
    }

    public decimal? AdvancedProtocol
    {
        get => _advancedProtocol;
        set
        {
            if (!SetField(ref _advancedProtocol, value)) return;
            if (_selectedFunctionChoice?.IsAdvanced == true && value is { } advanced && decimal.Truncate(advanced) == advanced && advanced is >= -1 and <= 32767)
                _draftProtocol = (int)advanced;
            NotifyDraftChanged();
        }
    }

    public SerialBaudChoice? SelectedBaudChoice
    {
        get => _selectedBaudChoice;
        set
        {
            if (value is null || ReferenceEquals(_selectedBaudChoice, value)) return;
            _selectedBaudChoice = value;
            OnPropertyChanged(nameof(SelectedBaudChoice));
            if (value.ParameterValue is { } baud)
            {
                _draftBaud = baud;
            }
            else
            {
                _customBaudCode = _draftBaud;
                OnPropertyChanged(nameof(CustomBaudCode));
            }
            NotifyDraftChanged();
        }
    }

    public decimal? CustomBaudCode
    {
        get => _customBaudCode;
        set
        {
            if (!SetField(ref _customBaudCode, value)) return;
            if (_selectedBaudChoice?.IsCustom == true && value is { } custom && decimal.Truncate(custom) == custom && custom is >= 1 and <= 100000)
                _draftBaud = (int)custom;
            NotifyDraftChanged();
        }
    }

    public string FunctionDisplay => !_hasProtocol ? "Unavailable" : ProtocolName(_confirmedProtocol);
    public string DraftFunctionDisplay => ProtocolName(_draftProtocol);
    public string BaudDisplay => TelemetryBaud(_confirmedProtocol) ??
        (!_hasBaud ? "—" : _confirmedProtocol == 23 ? "Auto" : BaudName(_confirmedBaud));
    public string DraftBaudHelp => _draftProtocol == 23
        ? "Automatic — AP_RCProtocol scans receiver baud and framing."
        : TelemetryBaud(_draftProtocol) is { } rate ? VektorTelemetryCatalog.Text("VtelSerialFixedBaud", rate)
        : !_hasBaud ? $"{BaudParameter} is not available on this firmware." : $"{BaudParameter} = {_draftBaud} ({BaudName(_draftBaud)})";

    public string StateBadge
    {
        get
        {
            if (!_hasProtocol) return "UNAVAILABLE";
            if (_writing) return "WRITING";
            if (_conflict || !string.IsNullOrEmpty(_validationMessage)) return "CONFLICT";
            if (HasChanges) return "PENDING";
            if (_needsReboot) return "REBOOT";
            if (_confirmedProtocol == -1) return "DISABLED";
            if (_confirmedProtocol == 23) return RcIsActive ? "ACTIVE" : "WAITING";
            return "CONFIGURED";
        }
    }

    public string StateDetail
    {
        get
        {
            if (!_hasProtocol) return $"{ProtocolParameter} not reported";
            if (_writing) return "Writing and verifying parameter readback…";
            if (_conflict) return "Controller changed while this row had local edits";
            if (!string.IsNullOrEmpty(_validationMessage)) return _validationMessage;
            if (HasChanges) return "Local changes not yet written";
            if (_needsReboot) return "Saved · reboot required to activate";
            if (_confirmedProtocol == 23)
            {
                if (RcIsActive) return string.IsNullOrWhiteSpace(_rcProtocol) || _rcProtocol == "NONE" ? "Receiver data active" : $"{_rcProtocol} · receiving";
                return "Waiting for receiver";
            }
            if (_confirmedProtocol == -1) return "Disabled";
            return _hasBaud ? $"{FunctionDisplay} · {BaudDisplay}" : FunctionDisplay;
        }
    }

    public string ValidationMessage => _validationMessage;
    public string WarningMessage => _warningMessage;
    public string WriteStatus => _writeStatus;
    private bool RcIsActive => _rcSignalActive || (!string.IsNullOrWhiteSpace(_rcProtocol) && _rcProtocol != "NONE");

    internal void SetEditingEnabled(bool enabled)
    {
        _editingEnabled = enabled;
        NotifyState();
    }

    internal void ResetParameters(bool preserveRebootRequirement = false)
    {
        var rebootRequired = preserveRebootRequirement && _needsReboot;
        _suppressEdit = true;
        _hasProtocol = false;
        _hasBaud = false;
        _confirmedProtocol = _draftProtocol = -1;
        _confirmedBaud = _draftBaud = 115;
        _writing = false;
        _conflict = false;
        _needsReboot = rebootRequired;
        if (!rebootRequired) ProtocolBeforeWrite = null;
        _validationMessage = string.Empty;
        _warningMessage = string.Empty;
        _writeStatus = string.Empty;
        SelectDraftControls();
        _suppressEdit = false;
        NotifyState();
    }

    internal bool Receive(ReceivedParameter parameter)
    {
        if (parameter.Name != ProtocolParameter && parameter.Name != BaudParameter) return false;
        if (!double.IsFinite(parameter.Value) || parameter.Value != Math.Round(parameter.Value) ||
            parameter.Value < int.MinValue || parameter.Value > int.MaxValue) return true;

        var incoming = (int)parameter.Value;
        var hadChanges = HasChanges;
        var deviceChanged = false;
        if (parameter.Name == ProtocolParameter)
        {
            deviceChanged = _hasProtocol && incoming != _confirmedProtocol;
            _confirmedProtocol = incoming;
            _hasProtocol = true;
        }
        else
        {
            deviceChanged = _hasBaud && incoming != _confirmedBaud;
            _confirmedBaud = incoming;
            _hasBaud = true;
        }

        if (!hadChanges)
        {
            _suppressEdit = true;
            _draftProtocol = _confirmedProtocol;
            _draftBaud = _confirmedBaud;
            SelectDraftControls();
            _suppressEdit = false;
        }
        else if (!_writing && deviceChanged)
        {
            _conflict = true;
        }

        if (!HasChanges) _conflict = false;
        NotifyState();
        return true;
    }

    internal void SetValidation(string validation, string warning)
    {
        _validationMessage = validation;
        _warningMessage = warning;
        OnPropertyChanged(nameof(ValidationMessage));
        OnPropertyChanged(nameof(WarningMessage));
        OnPropertyChanged(nameof(HasValidationMessage));
        OnPropertyChanged(nameof(HasWarningMessage));
        NotifyState();
    }

    internal void SetRcState(string protocol, bool signalActive)
    {
        _rcProtocol = protocol.Trim();
        _rcSignalActive = signalActive;
        NotifyState();
    }

    public void Revert()
    {
        if (!_hasProtocol || _writing) return;
        _suppressEdit = true;
        _draftProtocol = _confirmedProtocol;
        _draftBaud = _confirmedBaud;
        _conflict = false;
        _writeStatus = string.Empty;
        SelectDraftControls();
        _suppressEdit = false;
        NotifyDraftChanged();
    }

    internal IReadOnlyList<(string Name, double Value)> GetPendingWrites()
    {
        if (!CanApply) return [];
        var writes = new List<(string Name, double Value)>(2);
        if (_draftProtocol != _confirmedProtocol)
            writes.Add((ProtocolParameter, _draftProtocol));
        if (UsesBaud(_draftProtocol) && _hasBaud && _draftBaud != _confirmedBaud)
            writes.Add((BaudParameter, _draftBaud));
        return writes;
    }

    internal void BeginWrite()
    {
        if (!_needsReboot) ProtocolBeforeWrite = _confirmedProtocol;
        _writing = true;
        _writeStatus = "Writing…";
        NotifyState();
    }

    internal void EndWrite(string? error, bool wroteAny)
    {
        _writing = false;
        if (wroteAny) _needsReboot = true;
        if (error is null)
        {
            _writeStatus = wroteAny ? "Saved and verified. Reboot Vektor to activate the serial configuration." : string.Empty;
            _conflict = false;
        }
        else
        {
            _writeStatus = wroteAny
                ? $"Partially written: {error} A reboot may still be required."
                : $"Write failed: {error}";
        }
        NotifyState();
    }

    internal void ClearRebootRequirement()
    {
        if (!_needsReboot) return;
        _needsReboot = false;
        ProtocolBeforeWrite = null;
        NotifyState();
    }

    private void NotifyDraftChanged()
    {
        if (_suppressEdit) return;
        _conflict = false;
        _writeStatus = string.Empty;
        NotifyState();
        _onEdited(this);
    }

    private void SelectDraftControls()
    {
        var function = ProtocolChoices.FirstOrDefault(choice => choice.ProtocolValue == _draftProtocol);
        if (function is null)
        {
            function = ProtocolChoices[^1];
            _advancedProtocol = _draftProtocol;
        }
        _selectedFunctionChoice = function;

        var baud = BaudChoices.FirstOrDefault(choice => choice.ParameterValue == _draftBaud);
        if (baud is null)
        {
            baud = BaudChoices[^1];
            _customBaudCode = _draftBaud;
        }
        _selectedBaudChoice = baud;

        OnPropertyChanged(nameof(SelectedFunctionChoice));
        OnPropertyChanged(nameof(AdvancedProtocol));
        OnPropertyChanged(nameof(SelectedBaudChoice));
        OnPropertyChanged(nameof(CustomBaudCode));
    }

    private void NotifyState()
    {
        foreach (var property in new[]
                 {
                     nameof(IsAvailable), nameof(CanEdit), nameof(HasChanges), nameof(CanApply), nameof(CanRevert),
                     nameof(IsAdvancedProtocolVisible), nameof(IsBaudEditorVisible), nameof(IsCustomBaudVisible),
                     nameof(FunctionDisplay), nameof(DraftFunctionDisplay), nameof(BaudDisplay), nameof(DraftBaudHelp),
                     nameof(StateBadge), nameof(StateDetail), nameof(NeedsReboot), nameof(IsWriting), nameof(HasConflict),
                     nameof(WriteStatus), nameof(HasWriteStatus)
                 })
            OnPropertyChanged(property);
    }

    private static bool UsesBaud(int protocol) => protocol is not -1 and not 23 && TelemetryBaud(protocol) is null;

    private static string? TelemetryBaud(int protocol) => protocol switch
    {
        HottTelemetryProtocol => "19200 baud",
        IBusTelemetryProtocol => "115200 baud",
        _ => null
    };

    public static string ProtocolName(int protocol) => protocol switch
    {
        -1 => "Disabled",
        1 => "MAVLink 1",
        2 => "MAVLink 2",
        5 => "GPS",
        23 => "RC Input",
        HottTelemetryProtocol => "Graupner HoTT",
        IBusTelemetryProtocol => "FlySky i-BUS",
        _ => $"Protocol {protocol}"
    };

    public static string BaudName(int code) => code switch
    {
        1 => "1200 baud",
        2 => "2400 baud",
        4 => "4800 baud",
        9 => "9600 baud",
        19 => "19200 baud",
        38 => "38400 baud",
        57 => "57600 baud",
        111 => "111100 baud",
        115 => "115200 baud",
        230 => "230400 baud",
        256 => "256000 baud",
        460 => "460800 baud",
        500 => "500000 baud",
        921 => "921600 baud",
        1500 => "1.5 Mbit/s",
        2000 => "2 Mbit/s",
        _ => $"raw {code}"
    };
}

/// <summary>
/// Vektor-specific serial configuration facade over ArduPilot SERIALx parameters.
/// It deliberately models runtime health separately from persistent configuration.
/// </summary>
public sealed class SerialPortManagerViewModel : ViewModelBase
{
    public const int CategoryIndex = 5;
    private SerialPortViewModel? _selectedPort;
    private bool _editingEnabled;
    private bool _showUnavailablePorts;
    private string _rcProtocol = string.Empty;
    private bool _rcSignalActive;

    public ObservableCollection<SerialPortViewModel> Ports { get; } = new();
    public ObservableCollection<SerialPortViewModel> VisiblePorts { get; } = new();
    public bool HasVisiblePorts => VisiblePorts.Count > 0;
    public bool HasNoVisiblePorts => !HasVisiblePorts;
    public event Action? StateChanged;

    public bool ShowUnavailablePorts
    {
        get => _showUnavailablePorts;
        set
        {
            if (!SetField(ref _showUnavailablePorts, value)) return;
            RefreshVisiblePorts();
        }
    }

    public SerialPortViewModel? SelectedPort
    {
        get => _selectedPort;
        set => SetField(ref _selectedPort, value);
    }

    public bool IsWriting => Ports.Any(port => port.IsWriting);
    public bool HasPendingChanges => Ports.Any(port => port.HasChanges || port.IsWriting);
    public int PendingWriteCount => Ports.Count(port => port.HasChanges || port.IsWriting);
    public bool HasRebootRequired => Ports.Any(port => port.NeedsReboot);
    public int AvailablePortCount => Ports.Count(port => port.IsAvailable);
    public int ConfiguredRcInputCount => Ports.Count(port => port.IsAvailable && port.ConfirmedProtocol == 23);
    public string DetectedRcProtocol => _rcProtocol;
    public bool RcSignalActive => _rcSignalActive;
    public string Summary
    {
        get
        {
            var available = Ports.Count(port => port.IsAvailable);
            var rcPorts = Ports.Count(port => port.IsAvailable && port.ConfirmedProtocol == 23);
            var parts = new List<string> { $"{available} serial port{(available == 1 ? "" : "s")}", $"{rcPorts} RC input{(rcPorts == 1 ? "" : "s")}" };
            if (rcPorts == 1 && !string.IsNullOrWhiteSpace(_rcProtocol) && _rcProtocol != "NONE") parts.Add($"{_rcProtocol} receiving");
            if (PendingWriteCount > 0) parts.Add($"{PendingWriteCount} pending");
            if (HasRebootRequired) parts.Add("reboot required");
            return string.Join(" · ", parts);
        }
    }

    public void SetEditingEnabled(bool enabled)
    {
        _editingEnabled = enabled;
        foreach (var port in Ports) port.SetEditingEnabled(enabled);
        NotifyManagerState();
    }

    public void AcceptSnapshot(IEnumerable<ReceivedParameter> snapshot)
    {
        var parameters = snapshot.Where(parameter => TryGetPortNumber(parameter.Name, out _)).ToArray();
        var numbers = parameters.Select(parameter =>
        {
            TryGetPortNumber(parameter.Name, out var number);
            return number;
        }).ToHashSet();
        // A complete snapshot replaces the previous board's discovered slots.
        for (var index = Ports.Count - 1; index >= 0; index--)
            if (!numbers.Contains(Ports[index].Number)) Ports.RemoveAt(index);
        foreach (var port in Ports) port.ResetParameters(preserveRebootRequirement: true);
        foreach (var parameter in parameters) ReceiveParameter(parameter);
        ApplyRcState();
        RefreshVisiblePorts();
        Revalidate();
    }

    public bool Receive(ReceivedParameter parameter)
    {
        if (!ReceiveParameter(parameter)) return false;
        ApplyRcState();
        RefreshVisiblePorts();
        Revalidate();
        return true;
    }

    private bool ReceiveParameter(ReceivedParameter parameter)
    {
        if (!TryGetPortNumber(parameter.Name, out var number)) return false;
        if (!double.IsFinite(parameter.Value) || parameter.Value != Math.Round(parameter.Value) ||
            parameter.Value < int.MinValue || parameter.Value > int.MaxValue) return true;

        var port = Ports.FirstOrDefault(candidate => candidate.Number == number);
        if (port is null)
        {
            port = new SerialPortViewModel(number, OnRowEdited);
            port.SetEditingEnabled(_editingEnabled);
            port.Receive(parameter);
            var index = 0;
            while (index < Ports.Count && Ports[index].Number < number) index++;
            Ports.Insert(index, port);
        }
        else
        {
            port.Receive(parameter);
        }
        return true;
    }

    private static bool TryGetPortNumber(string name, out int number)
    {
        number = -1;
        if (!name.StartsWith("SERIAL", StringComparison.Ordinal)) return false;
        var underscore = name.IndexOf('_', 6);
        if (underscore < 7 || !int.TryParse(name.AsSpan(6, underscore - 6), NumberStyles.None,
                CultureInfo.InvariantCulture, out number)) return false;
        // Match only parameters this editor supports, including multi-digit slots.
        var prefix = $"SERIAL{number.ToString(CultureInfo.InvariantCulture)}";
        return name == $"{prefix}_PROTOCOL" || name == $"{prefix}_BAUD";
    }

    public void SetRcProtocol(string protocol)
    {
        _rcProtocol = string.IsNullOrWhiteSpace(protocol) ? string.Empty : protocol.Trim();
        ApplyRcState();
        NotifyManagerState();
    }

    public void SetRcSignalActive(bool active)
    {
        _rcSignalActive = active;
        ApplyRcState();
        NotifyManagerState();
    }

    public void Clear()
    {
        _rcProtocol = string.Empty;
        _rcSignalActive = false;
        _editingEnabled = false;
        foreach (var port in Ports)
        {
            port.ResetParameters();
            port.SetEditingEnabled(false);
            port.SetRcState(string.Empty, false);
        }
        Ports.Clear();
        RefreshVisiblePorts();
        Revalidate();
    }

    public void RevertSelected()
    {
        SelectedPort?.Revert();
        Revalidate();
    }

    public void ClearRebootRequirements()
    {
        foreach (var port in Ports) port.ClearRebootRequirement();
        NotifyManagerState();
    }

    internal void BeginWrite(SerialPortViewModel port)
    {
        port.BeginWrite();
        NotifyManagerState();
    }

    internal void EndWrite(SerialPortViewModel port, string? error, bool wroteAny)
    {
        port.EndWrite(error, wroteAny);
        Revalidate();
    }

    private void ApplyRcState()
    {
        foreach (var port in Ports)
            port.SetRcState(port.ConfirmedProtocol == 23 ? _rcProtocol : string.Empty,
                port.ConfirmedProtocol == 23 && _rcSignalActive);
    }

    private void RefreshVisiblePorts()
    {
        var visible = Ports.Where(port => _showUnavailablePorts || port.IsAvailable).ToArray();
        var selected = SelectedPort;

        // Keep existing rows and selection stable during parameter readbacks.
        for (var index = VisiblePorts.Count - 1; index >= 0; index--)
            if (!visible.Contains(VisiblePorts[index])) VisiblePorts.RemoveAt(index);
        for (var index = 0; index < visible.Length; index++)
            if (index >= VisiblePorts.Count || VisiblePorts[index] != visible[index])
                VisiblePorts.Insert(index, visible[index]);

        OnPropertyChanged(nameof(HasVisiblePorts));
        OnPropertyChanged(nameof(HasNoVisiblePorts));

        if (selected is not null && visible.Contains(selected))
            return;

        SelectedPort = visible.FirstOrDefault();
    }

    private void OnRowEdited(SerialPortViewModel _)
    {
        Revalidate();
    }

    private void Revalidate()
    {
        var rcDrafts = Ports.Where(port => port.IsAvailable && port.DraftProtocol == 23).ToArray();
        foreach (var port in Ports)
        {
            var validation = string.Empty;
            var warning = string.Empty;

            if (port.IsAvailable && port.SelectedFunctionChoice?.IsAdvanced == true)
            {
                if (port.AdvancedProtocol is not { } protocol || decimal.Truncate(protocol) != protocol || protocol is < -1 or > 32767)
                    validation = "Enter an integer protocol value from -1 to 32767.";
            }

            if (string.IsNullOrEmpty(validation) && port.IsBaudEditorVisible && port.SelectedBaudChoice?.IsCustom == true)
            {
                if (port.CustomBaudCode is not { } baud || decimal.Truncate(baud) != baud || baud is < 1 or > 100000)
                    validation = "Enter a positive integer SERIALx_BAUD parameter value.";
            }

            if (string.IsNullOrEmpty(validation) && port.DraftProtocol == 23 && rcDrafts.Length > 1)
            {
                var other = rcDrafts.First(candidate => candidate != port);
                validation = $"RC Input is also assigned to {other.Label}. Vektor supports one RCIN serial port at a time.";
            }

            if (port.IsAvailable && port.ConfirmedProtocol is 1 or 2 && port.DraftProtocol is not 1 and not 2)
                warning = "Changing a MAVLink port to another function may prevent reconnection through that port after reboot.";

            if (string.IsNullOrEmpty(validation) && port.IsAvailable &&
                port.DraftProtocol is SerialPortViewModel.HottTelemetryProtocol or SerialPortViewModel.IBusTelemetryProtocol &&
                Ports.FirstOrDefault(other => other != port && other.IsAvailable &&
                    (other.DraftProtocol == port.DraftProtocol || other.ConfirmedProtocol == port.DraftProtocol)) is { } duplicate)
            {
                validation = VektorTelemetryCatalog.Text("VtelSerialDuplicate", SerialPortViewModel.ProtocolName(port.DraftProtocol), duplicate.Label);
            }

            port.SetValidation(validation, warning);
        }

        NotifyManagerState();
    }

    private void NotifyManagerState()
    {
        OnPropertyChanged(nameof(IsWriting));
        OnPropertyChanged(nameof(HasPendingChanges));
        OnPropertyChanged(nameof(PendingWriteCount));
        OnPropertyChanged(nameof(HasRebootRequired));
        OnPropertyChanged(nameof(AvailablePortCount));
        OnPropertyChanged(nameof(ConfiguredRcInputCount));
        OnPropertyChanged(nameof(DetectedRcProtocol));
        OnPropertyChanged(nameof(RcSignalActive));
        OnPropertyChanged(nameof(Summary));
        StateChanged?.Invoke();
    }
}
