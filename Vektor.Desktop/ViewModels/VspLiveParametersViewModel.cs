using Avalonia.Threading;
using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

/// <summary>
/// Existing VSP controls (centre X/Y, limiter, and rotation direction), the
/// existing vessel-layout selection, and a small set of explicitly supported
/// global propulsion controls. This is not a separate editor/table.
/// This internal write state is not a separate editor or table on the VSP screen.
/// </summary>
public sealed class VspLiveParameter : ViewModelBase
{
    private decimal? _value;
    private string _status = "Vehicle value";
    private bool _settingFromVehicle;

    internal VspLiveParameter(ReceivedParameter parameter)
    {
        Name = parameter.Name;
        Type = parameter.Type;
        Encoding = parameter.Encoding;
        LastConfirmed = parameter.Value;
        SetQuietValue(parameter.Value);
    }

    public string Name { get; }
    public byte Type { get; }
    public MavlinkParameterEncoding Encoding { get; }
    public string Status { get => _status; internal set => SetField(ref _status, value); }
    internal decimal? Value
    {
        get => _value;
        set
        {
            if (SetField(ref _value, value) && !_settingFromVehicle)
                Edited?.Invoke(this);
        }
    }

    internal event Action<VspLiveParameter>? Edited;
    internal double LastConfirmed { get; set; }
    internal bool Pending { get; set; }
    internal bool InFlight { get; set; }
    internal int Revision { get; set; }
    internal DateTimeOffset DueAt { get; set; }

    internal void SetQuietValue(double value)
    {
        if (!double.IsFinite(value) || value > (double)decimal.MaxValue || value < (double)decimal.MinValue)
            return;
        _settingFromVehicle = true;
        try { Value = Convert.ToDecimal(value); }
        finally { _settingFromVehicle = false; }
    }
}

/// <summary>
/// Latest-value-only 200 ms write-behind for the propulsion controls that are
/// backed by real vehicle parameters: VSP centre X/Y, limiter and direction, the
/// vessel-layout selection, bow/stern thruster MID/DST parameters, and selected global propulsion controls. No
/// arbitrary renderer-only values can enqueue writes. Only parameters actually
/// advertised by the vehicle are used, with typed writes serialized and verified
/// by readback.
/// </summary>
public sealed class VspLiveParametersViewModel : ViewModelBase
{
    private static readonly TimeSpan QuietPeriod = TimeSpan.FromMilliseconds(200);
    private readonly Dictionary<string, VspLiveParameter> _byName = new(StringComparer.OrdinalIgnoreCase);
    private readonly Func<bool> _canWrite;
    private readonly Func<string, double, Task<ReceivedParameter>> _write;
    private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromMilliseconds(25) };
    private bool _sending;
    private int _epoch;

    public VspLiveParametersViewModel(Func<bool> canWrite,
                                     Func<string, double, Task<ReceivedParameter>> write)
    {
        _canWrite = canWrite;
        _write = write;
        _tick.Tick += OnTick;
    }

    public bool IsWriting => _sending;
    public bool HasPendingWrites => _byName.Values.Any(p => p.Pending || p.InFlight);
    public int PendingWriteCount => _byName.Values.Count(p => p.Pending || p.InFlight);
    internal IEnumerable<VspLiveParameter> PendingParameters => _byName.Values.Where(p => p.Pending || p.InFlight);
    public bool HasPendingThrusterWrites => _byName.Values.Any(p => (p.Pending || p.InFlight) && p.Name.StartsWith("THR_", StringComparison.OrdinalIgnoreCase));
    public event Action? ValuesChanged;
    public event Action<string>? WriteFailed;

    public void Clear()
    {
        ++_epoch;
        _tick.Stop();
        _sending = false;
        foreach (var p in _byName.Values) p.Edited -= OnEdited;
        _byName.Clear();
        ValuesChanged?.Invoke();
    }

    public void AcceptSnapshot(IEnumerable<ReceivedParameter> parameters)
    {
        Clear();
        var advertised = new Dictionary<string, ReceivedParameter>(StringComparer.OrdinalIgnoreCase);
        foreach (var parameter in parameters) advertised[parameter.Name] = parameter;

        // Discover the exact firmware IDs used by the existing centre, limiter
        // and direction controls. Live rod X/Y remain display/drag input ONLY.
        foreach (var vsp in new[] { 1, 2 })
        {
            foreach (var setting in new[] { "RodCenterX", "RodCenterY", "LimiterRadius", "Direction" })
            {
                foreach (var name in KnownNames(vsp, setting))
                {
                    // Discover a real, typed parameter even if its stored value is
                    // outside the UI's editable range (e.g. an uncalibrated 0).
                    // Validate the *new edit* in TryEditKnown instead. Otherwise
                    // the user could never correct an out-of-range calibration.
                    if (!advertised.TryGetValue(name, out var parameter) ||
                        !SupportedNumericType(parameter.Type) ||
                        !double.IsFinite(parameter.Value)) continue;

                    var entry = new VspLiveParameter(parameter);
                    entry.Edited += OnEdited;
                    _byName[entry.Name] = entry;
                    break;
                }
            }
        }
        // The ship-layout selection is a single unprefixed AP_Param in Vektor.
        // Reject unknown/unsupported names rather than emitting assumed PARAM_SETs.
        if (advertised.TryGetValue("VSP_CONF", out var configuration) &&
            SupportedNumericType(configuration.Type) && double.IsFinite(configuration.Value))
        {
            var entry = new VspLiveParameter(configuration);
            entry.Edited += OnEdited;
            _byName[entry.Name] = entry;
        }

        // Thruster parameters are exact firmware IDs, not guessed aliases. Keep
        // both bow and stern in the shared propulsion parameter state so future
        // vessel layouts can expose the stern controls without another transport path.
        foreach (var name in new[] { "MAIN_PROP_TYPE", "AZI_CONF", "AZI1_ENABLE", "AZI2_ENABLE",
                                  "THR_BOW_MID", "THR_BOW_DST", "THR_STN_MID", "THR_STN_DST",
                                  "THR_BOW_ENABLE", "THR_BOW_DB", "THR_BOW_MAX", "THR_BOW_SLEW", "THR_BOW_HDG_EN", "THR_BOW_HDG_SIGN", "THR_BOW_HDG_MAX",
                                  "THR_STN_ENABLE", "THR_STN_DB", "THR_STN_MAX", "THR_STN_SLEW", "THR_STN_HDG_EN", "THR_STN_HDG_SIGN", "THR_STN_HDG_MAX",
                                  "THR_TEL_HZ", "VRS_ENABLE", "VSP1_RS_ANG", "VSP2_RS_ANG",
                                  "VSP1_VMODE", "VSP1_VDB", "VSP1_VSLEW", "VSP1_MAP_ANG",
                                  "VSP2_VMODE", "VSP2_VDB", "VSP2_VSLEW", "VSP2_MAP_ANG" }
                     .Concat(AzipodCalibrationViewModel.ParameterNames)
                     .Concat(OmniGeometry.ParameterNames)
                     .Concat(VspAllocatorSettingsViewModel.ParameterNames)
                     .Concat(VspGovernorViewModel.ParameterNames).Distinct(StringComparer.Ordinal))
        {
            if (!advertised.TryGetValue(name, out var parameter) ||
                !SupportedNumericType(parameter.Type) || !double.IsFinite(parameter.Value)) continue;
            var entry = new VspLiveParameter(parameter);
            entry.Edited += OnEdited;
            _byName[entry.Name] = entry;
        }
        ValuesChanged?.Invoke();
    }

    // Live PARAM_VALUE messages may arrive between explicit writes. Never overwrite
    // an in-progress user edit with an older readback or unsolicited transmission.
    public void Receive(ReceivedParameter parameter)
    {
        if (!_byName.TryGetValue(parameter.Name, out var entry) || entry.Type != parameter.Type) return;
        if (entry.Pending || entry.InFlight) return;
        entry.LastConfirmed = parameter.Value;
        entry.SetQuietValue(parameter.Value);
        entry.Status = "Vehicle value";
        ValuesChanged?.Invoke();
    }

    // Full names are checked against the vehicle snapshot before either reading or
    // writing. This is a list of accepted spellings, NOT a set of assumed firmware IDs.
    private static IEnumerable<string> KnownNames(int vsp, string setting)
    {
        var prefix = $"VSP{vsp}_";
        var suffixes = setting switch
        {
            // Exact firmware calibration IDs take priority. The aliases below are
            // kept only for vehicle versions that actually advertise those names.
            "RodCenterX" => new[] { "X_C", "RODCX", "ROD_CX", "RODCTR_X", "CENTER_X", "CENTRE_X", "CAL_CX" },
            "RodCenterY" => new[] { "Y_C", "RODCY", "ROD_CY", "RODCTR_Y", "CENTER_Y", "CENTRE_Y", "CAL_CY" },
            "LimiterRadius" => new[] { "LIM", "LIMITER", "LIM_SIZE", "LIM_RADIUS" },
            "Direction" => new[] { "DIR" }, // VSPn_DIR: 0 = CW, 1 = CCW.
            _ => Array.Empty<string>()
        };
        return suffixes.Select(suffix => prefix + suffix);
    }

    private static bool ValidSetting(string setting, double value) =>
        double.IsFinite(value) && value == Math.Truncate(value) &&
        (setting switch
        {
            "RodCenterX" or "RodCenterY" => value >= 1000 && value <= 2000,
            "LimiterRadius" => value >= 10 && value <= 250,
            "Direction" => value == 0 || value == 1,
            "ShipConfiguration" => value >= 1 && value <= 3,
            _ => false
        });

    private static string ThrusterParameterName(bool bow, string setting) =>
        $"{(bow ? "THR_BOW" : "THR_STN")}_{(setting == "Midpoint" ? "MID" : setting == "Distance" ? "DST" : string.Empty)}";

    private static bool ValidThrusterSetting(string setting, double value) =>
        double.IsFinite(value) && value == Math.Truncate(value) &&
        (setting switch
        {
            "Midpoint" => value >= 1000 && value <= 2000,
            // Both distances are positive magnitudes, forward for bow and aft for stern.
            "Distance" => value >= 0 && value <= short.MaxValue,
            _ => false
        });

    public string? ResolvedKnownParameterName(int vsp, string setting) =>
        KnownNames(vsp, setting).FirstOrDefault(name => _byName.ContainsKey(name));

    public bool TryReadKnown(int vsp, string setting, out double value)
    {
        foreach (var name in KnownNames(vsp, setting))
        {
            if (_byName.TryGetValue(name, out var entry) && entry.Value is { } current)
            {
                value = (double)current;
                return true;
            }
        }
        value = 0;
        return false;
    }

    public bool TryEditKnown(int vsp, string setting, double value)
    {
        foreach (var name in KnownNames(vsp, setting))
        {
            if (_byName.TryGetValue(name, out var entry))
            {
                if (!ValidSetting(setting, value))
                    return false;
                entry.Value = Convert.ToDecimal(value);
                return true;
            }
        }
        return false;
    }


    public bool HasParameter(string name) => _byName.ContainsKey(name);

    internal double? ConfirmedValue(string name) => _byName.TryGetValue(name, out var entry)
        ? entry.LastConfirmed : null;

    public bool TryReadGlobal(string name, out double value)
    {
        if (_byName.TryGetValue(name, out var entry) && entry.Value is { } current)
        {
            value = (double)current;
            return true;
        }
        value = 0;
        return false;
    }

    public bool TryEditGlobal(string name, double value)
    {
        if (!_byName.TryGetValue(name, out var entry) || !ValidGlobalSetting(name, value)) return false;
        // Zero is the firmware's unconfigured default; allow commissioning from
        // that state, but never invert two configured target endpoints.
        if (name == "VRPM_RPM_LOW" && value > 0 &&
            TryReadGlobal("VRPM_RPM_HIGH", out var high) && high > 0 && value > high) return false;
        if (name == "VRPM_RPM_HIGH" && value > 0 &&
            TryReadGlobal("VRPM_RPM_LOW", out var low) && value < low) return false;
        if (name == "VRPM_SLEW_FAST" && TryReadGlobal("VRPM_SLEW_SLOW", out var slow) && value < slow) return false;
        if (name == "VRPM_SLEW_SLOW" && TryReadGlobal("VRPM_SLEW_FAST", out var fast) && value > fast) return false;
        if (name == "VRPM_NEAR_RPM" && TryReadGlobal("VRPM_DB", out var deadband) && value <= deadband) return false;
        if (name == "VRPM_DB" && TryReadGlobal("VRPM_NEAR_RPM", out var near) && value >= near) return false;
        if (AzipodCalibrationViewModel.IsParameter(name) &&
            !AzipodCalibrationViewModel.ValidTravelEdit(name, value,
                other => TryReadGlobal(other, out var draft) ? draft : null)) return false;
        if (name.StartsWith("THR_", StringComparison.OrdinalIgnoreCase))
        {
            if (name.EndsWith("_HDG_MAX", StringComparison.OrdinalIgnoreCase) &&
                TryReadGlobal(name[..^7] + "MAX", out var manualMax) && value > manualMax) return false;
            if (name.EndsWith("_MAX", StringComparison.OrdinalIgnoreCase) && !name.EndsWith("_HDG_MAX", StringComparison.OrdinalIgnoreCase) &&
                TryReadGlobal(name[..^3] + "HDG_MAX", out var headingMax) && value < headingMax) return false;
        }
        entry.Value = Convert.ToDecimal(value);
        return true;
    }

    public bool TryReadGlobalStatus(string name, out string status)
    {
        if (_byName.TryGetValue(name, out var entry))
        {
            status = entry.Status;
            return true;
        }
        status = "Not reported by firmware";
        return false;
    }

    internal static bool ValidGlobalSetting(string name, double value)
    {
        if (!double.IsFinite(value)) return false;
        if (name.StartsWith("OMNI", StringComparison.Ordinal)) return OmniGeometry.ValidParameter(name,value);
        if (VspGovernorViewModel.ParameterNames.Contains(name, StringComparer.Ordinal))
            return VspGovernorViewModel.ValidValue(name, value);
        if (VspAllocatorSettingsViewModel.ParameterNames.Contains(name, StringComparer.Ordinal))
            return VspAllocatorSettingsViewModel.ValidValue(name, value);
        if (AzipodCalibrationViewModel.IsParameter(name)) return AzipodCalibrationViewModel.ValidValue(name, value);
        var integer = value == Math.Truncate(value);
        if (name.StartsWith("THR_BOW_", StringComparison.OrdinalIgnoreCase) || name.StartsWith("THR_STN_", StringComparison.OrdinalIgnoreCase))
            return name[8..].ToUpperInvariant() switch
            {
                "ENABLE" or "HDG_EN" => integer && (value == 0 || value == 1),
                "MID" => integer && value >= 1000 && value <= 2000,
                "DST" => integer && value >= 0 && value <= 32767,
                "DB" => integer && value >= 0 && value <= 250,
                "MAX" or "HDG_MAX" => value >= 0 && value <= 1,
                "SLEW" => value > 0 && value <= 100,
                "HDG_SIGN" => value == -1 || value == 1,
                _ => false
            };
        return name.ToUpperInvariant() switch
        {
            "VRS_ENABLE" or "VSP1_VMODE" or "VSP2_VMODE" or "AZI1_ENABLE" or "AZI2_ENABLE" => integer && (value == 0 || value == 1),
            "VSP1_MAP_ANG" or "VSP2_MAP_ANG" => value >= 0 && value <= 359.99,
            "VSP1_VDB" or "VSP2_VDB" => integer && value >= 0 && value <= 250,
            "VSP1_VSLEW" or "VSP2_VSLEW" => value > 0 && value <= 100,
            "THR_TEL_HZ" => integer && value >= 0 && value <= 50,
            _ => false
        };
    }

    public bool TryReadThruster(bool bow, string setting, out double value)
    {
        var name = ThrusterParameterName(bow, setting);
        if (name.EndsWith("_", StringComparison.Ordinal) || !_byName.TryGetValue(name, out var entry) || entry.Value is not { } current)
        {
            value = 0;
            return false;
        }
        value = (double)current;
        return true;
    }

    public bool TryEditThruster(bool bow, string setting, double value)
    {
        if (!ValidThrusterSetting(setting, value)) return false;
        var name = ThrusterParameterName(bow, setting);
        if (name.EndsWith("_", StringComparison.Ordinal) || !_byName.TryGetValue(name, out var entry)) return false;
        entry.Value = Convert.ToDecimal(value);
        return true;
    }

    /// <summary>
    /// VSP_CONF is the firmware's ship-layout parameter: 1=AFT, 2=VWT, 3=Ferry.
    /// A legacy/uninitialised 0 is not displayed as a fourth choice; the view
    /// starts on VWT (2). Reading a parameter never causes a write.
    /// </summary>
    public bool TryReadShipConfiguration(out int configuration)
    {
        if (_byName.TryGetValue("VSP_CONF", out var entry) &&
            entry.LastConfirmed is 1 or 2 or 3)
        {
            configuration = (int)entry.LastConfirmed;
            return true;
        }
        configuration = 2;
        return false;
    }

    public bool TryEditShipConfiguration(int configuration)
    {
        if (!_byName.TryGetValue("VSP_CONF", out var entry) ||
            !ValidSetting("ShipConfiguration", configuration)) return false;
        entry.Value = configuration;
        return true;
    }

    private void OnEdited(VspLiveParameter entry)
    {
        entry.Revision++;
        entry.Pending = false;
        if (entry.Value is not { } draft)
        {
            entry.Status = "Incomplete value — not sent";
            ValuesChanged?.Invoke();
            return;
        }

        var value = (double)draft;
        try
        {
            // Exact type, representation and integer validation BEFORE starting debounce.
            MavlinkParameterCodec.Encode(value, entry.Type, entry.Encoding);
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or NotSupportedException)
        {
            entry.Status = $"Invalid value — {error.Message}";
            ValuesChanged?.Invoke();
            return;
        }
        if (!_canWrite())
        {
            entry.Status = "Not sent — vehicle not ready or another operation is active";
            ValuesChanged?.Invoke();
            return;
        }
        if (!entry.InFlight && MavlinkParameterCodec.Equivalent(entry.LastConfirmed, value, entry.Type))
        {
            entry.Status = "Matches vehicle";
            ValuesChanged?.Invoke();
            return;
        }
        entry.Pending = true;
        entry.DueAt = DateTimeOffset.UtcNow + QuietPeriod;
        entry.Status = "Pending (200 ms)";
        _tick.Start();
        ValuesChanged?.Invoke();
    }

    private async void OnTick(object? sender, EventArgs e)
    {
        if (_sending) return;
        if (!HasPendingWrites) { _tick.Stop(); return; }
        if (!_canWrite())
        {
            foreach (var p in _byName.Values.Where(p => p.Pending))
            {
                p.Pending = false;
                p.Status = "Not sent — vehicle unavailable; edit again to retry";
            }
            _tick.Stop();
            ValuesChanged?.Invoke();
            return;
        }

        var now = DateTimeOffset.UtcNow;
        var next = _byName.Values.Where(p => p.Pending && !p.InFlight && p.DueAt <= now)
            .OrderBy(p => p.DueAt).FirstOrDefault();
        if (next is null) return;

        var epoch = _epoch;
        var revision = next.Revision;
        var requested = (double)next.Value!.Value;
        next.Pending = false;
        if (AzipodCalibrationViewModel.IsParameter(next.Name) &&
            !AzipodCalibrationViewModel.ValidTravelEdit(next.Name, requested, ConfirmedValue))
        {
            next.SetQuietValue(next.LastConfirmed);
            next.Status = "Invalid setting — not sent";
            ValuesChanged?.Invoke();
            return;
        }
        next.InFlight = true;
        next.Status = "Writing / verifying…";
        _sending = true;
        ValuesChanged?.Invoke();
        try
        {
            var confirmed = await _write(next.Name, requested);
            if (epoch != _epoch) return;
            if (confirmed.Type != next.Type ||
                !MavlinkParameterCodec.Equivalent(confirmed.Value, requested, next.Type))
                throw new IOException($"{next.Name} read back {confirmed.Value:G9}, expected {requested:G9}.");

            next.LastConfirmed = confirmed.Value;
            if (next.Revision == revision)
            {
                next.SetQuietValue(confirmed.Value);
                next.Status = "Applied and verified";
            }
            else if (next.Value is { } newer &&
                     MavlinkParameterCodec.Equivalent((double)newer, confirmed.Value, next.Type))
            {
                // If the latest edit equals the just-confirmed value, don't re-send it.
                next.Pending = false;
                next.Status = "Applied and verified";
            }
            else next.Status = "Pending newer value (200 ms)";
            ValuesChanged?.Invoke();
        }
        catch (OperationCanceledException) when (epoch != _epoch) { }
        catch (Exception error)
        {
            if (epoch != _epoch) return;
            // Keep the newest user draft, but never silently retry a failed stale write.
            if (next.Revision == revision)
            {
                next.Pending = false;
                next.Status = $"Write failed — {error.Message}";
                WriteFailed?.Invoke($"Propulsion {next.Name}: {error.Message}");
            }
            else next.Status = "Pending newer value (200 ms)";
            ValuesChanged?.Invoke();
        }
        finally
        {
            if (epoch == _epoch)
            {
                next.InFlight = false;
                _sending = false;
                if (!_byName.Values.Any(p => p.Pending)) _tick.Stop();
            }
        }
    }

    private static bool SupportedNumericType(byte type) => type is
        MavlinkParamType.UInt8 or MavlinkParamType.Int8 or
        MavlinkParamType.UInt16 or MavlinkParamType.Int16 or
        MavlinkParamType.UInt32 or MavlinkParamType.Int32 or MavlinkParamType.Real32;
}
