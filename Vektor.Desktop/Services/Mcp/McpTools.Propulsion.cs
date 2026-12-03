#if VEKTOR_DESKTOP_HOST
using System.Globalization;
using System.Text.Json;
using Vektor.Desktop.Localization;
using Vektor.Desktop.ViewModels;

namespace Vektor.Desktop.Services.Mcp;

internal sealed partial class McpTools
{
    private sealed record BitDefinition(string Key, string Kind);
    private static BitDefinition[] NumberedBits(string prefix, string[] kinds) => kinds.Select((kind, bit) => new BitDefinition(prefix + bit, kind)).ToArray();
    private static readonly IReadOnlyDictionary<string, BitDefinition[]> StatusBits = new Dictionary<string, BitDefinition[]>(StringComparer.Ordinal)
    {
        ["thruster_reasons"] = NumberedBits("ThrReason", ["inhibit", "inhibit", "inhibit", "route", "input", "transition", "manual_override", "configuration", "route", "output", "geometry"]),
        ["azipod_reasons"] = NumberedBits("AziReason", ["fault", "fault", "fault", "fault", "fault", "transition", "transition", "transition", "transition", "limitation", "limitation"]),
        ["vsp_governor"] = NumberedBits("VspGovernorBit", ["enabled", "readiness", "request", "readiness", "readiness", "ownership", "information", "limitation", "readiness", "transition", "fault"]),
        ["vsp_allocator"] = NumberedBits("VspAllocatorBit", ["enabled", "readiness", "readiness", "information", "limitation", "limitation", "ownership", "ownership", "rearm", "output", "transition", "manual_override", "readiness", "readiness"]),
        ["vsp_authority"] = new[] { "VspAuthorityManual", "VspAuthorityHeading", "VspAuthorityRoll", "VspAuthorityGuard", "VspAuthorityDp" }
            .Select(key => new BitDefinition(key, key == "VspAuthorityGuard" ? "guard" : "ownership")).ToArray()
    };

    private static object DecodeMask(string kind, int? mask)
    {
        if (!StatusBits.TryGetValue(kind, out var definitions)) throw new ArgumentException("Unknown mask kind.");
        var knownMask = (1 << definitions.Length) - 1;
        return new
        {
            kind, mask, hex = mask is int value ? $"0x{value:X4}" : null,
            knownMask, unknownBits = mask is int raw ? (int?)(raw & ~knownMask) : null,
            bits = definitions.Select((definition, bit) => new
            {
                bit, definition.Key, description = UiLanguage.ResourceText(definition.Key, "en"), definition.Kind,
                active = mask is int known ? (bool?)((known & (1 << bit)) != 0) : null,
                state = mask is null ? "unknown" : (mask.Value & (1 << bit)) != 0 ? "set" : "clear"
            }).ToArray(),
            note = "Bit meanings come from the bundled firmware contract. Clear readiness bits can be blockers; a set bit is not always a fault. Reserved bits retain their numeric value."
        };
    }

    private object DecodeStatusBits(JsonElement args)
    {
        var kind = Text(args, "kind");
        if (!args.TryGetProperty("mask", out _)) throw new ArgumentException("mask is required.");
        var mask = Integer(args, "mask", 0, 0, kind == "vsp_authority" ? byte.MaxValue : ushort.MaxValue);
        return new { provenance = "user_supplied", live = false, decoded = DecodeMask(kind, mask) };
    }

    private static object StateCode(TelemetryReadingSnapshot reading, string[] keys) => new
    {
        reading,
        key = reading.Value is double code && code == Math.Truncate(code) && code >= 0 && code < keys.Length ? keys[(int)code] : null,
        description = reading.Value is double number && number == Math.Truncate(number) && number >= 0 && number < keys.Length
            ? UiLanguage.ResourceText(keys[(int)number], "en") : null,
        unknownCode = reading.Value is double unknown && (unknown < 0 || unknown >= keys.Length) ? (double?)unknown : null
    };

    private static int? MaskValue(TelemetryReadingSnapshot reading) => reading.Value is double number && number >= 0 && number <= ushort.MaxValue && number == Math.Truncate(number) ? (int?)number : null;

    private double? PropulsionRate(string name) => double.TryParse(model.Parameters.Parameters.FirstOrDefault(parameter => parameter.Name == name)?.ConfirmedValue,
        NumberStyles.Float, CultureInfo.InvariantCulture, out var rate) && double.IsFinite(rate) && rate >= 0 ? rate : null;

    private static string? GovernorStateKey(int? mask) => mask is not int value ? null :
        (value & 1) == 0 ? "VspGovernorManual" : (value & 256) == 0 ? "VspGovernorInvalidConfiguration" :
        (value & 1024) != 0 ? "VspGovernorInhibited" : (value & 2) == 0 ? "VspGovernorInputMissing" :
        (value & 512) != 0 ? "VspGovernorStarting" : (value & 32) != 0 ? "VspGovernorActive" : "VspGovernorStopped";

    private static object[]? AllocatorBlockers(int? mask) => mask is not int value ? null :
        Enumerable.Range(0, 14).Where(bit => (value & 1) != 0 &&
            (bit is 1 or 2 ? (value & (1 << bit)) == 0 : bit >= 8 && (value & (1 << bit)) != 0))
        .Select(bit => (object)new { bit, key = "VspAllocatorBit" + bit,
            description = UiLanguage.ResourceText("VspAllocatorBit" + bit, "en"), reportedCondition = bit is 1 or 2 ? "clear" : "set" }).ToArray();

    private TelemetryReadingSnapshot PropulsionSignal(IReadOnlyDictionary<string, SignalTelemetrySample> signals, string name,
        string unit, DateTimeOffset now, TimeSpan lifetime, bool enabled, Func<float, bool> valid)
    {
        var found = signals.TryGetValue(name, out var sample);
        var value = found && valid((float)sample.Value) ? (double?)sample.Value : null;
        return TelemetryReadingSnapshot.Create(name, unit, value, found ? sample.ReceivedAt : null, now, lifetime, model.IsVehicleReady, enabled);
    }

    private object GetThrusterStatus(JsonElement args)
    {
        var selection = args.TryGetProperty("thruster", out _) ? Text(args, "thruster") : "all";
        if (selection is not ("all" or "bow" or "stern")) throw new ArgumentException("thruster must be all, bow or stern.");
        var now = DateTimeOffset.UtcNow;
        var signals = model.CaptureMcpPropulsionSignals().ToDictionary(sample => sample.Name, StringComparer.OrdinalIgnoreCase);
        var rate = PropulsionRate("THR_TEL_HZ");
        var units = new[] { (Name: "bow", Prefix: "THRBOW", Model: model.BowThruster), (Name: "stern", Prefix: "THRSTN", Model: model.SternThruster) };
        return new
        {
            capturedAt = now, connectionState = model.ConnectionState.ToString(), context = model.CaptureMcpPropulsionContext(),
            telemetryRateHz = rate,
            thrusters = units.Where(unit => selection == "all" || selection == unit.Name).Select(unit =>
            {
                TelemetryReadingSnapshot Read(string suffix, string label) => PropulsionSignal(signals, unit.Prefix + "_" + suffix,
                    label, now, SignalTelemetryRegistry.DefaultFreshness, rate != 0,
                    value => ThrusterViewModel.ValidTelemetry(unit.Prefix + "_" + suffix, value));
                var reasons = Read("RB", "bitmask");
                return new
                {
                    unit.Name, pwm = Read("PWM", "us"), gate = Read("EN", "boolean"),
                    state = StateCode(Read("ST", "enum"), ["ThrStateDisabled", "ThrStateNeutral", "ThrStateManual", "ThrStateHeading", "ThrStateInputLost", "ThrStateConfig"]),
                    reasonReading = reasons, reasons = DecodeMask("thruster_reasons", MaskValue(reasons)),
                    configurationWarning = unit.Model.ConfigurationWarning,
                    routes = model.Routing.CaptureMcpRoutes().Where((_, index) => model.Routing.Routes[index].Source == unit.Prefix + ".OUT" || model.Routing.Routes[index].Destination == unit.Prefix + ".IN").ToArray()
                };
            }).ToArray(),
            note = "Fields expire independently. Routes include UI drafts. Reported state, gate or zero reason bits alone do not establish safe thrust or permission to operate. No writes or control commands are issued."
        };
    }

    private object GetAzipodStatus(JsonElement args)
    {
        var pod = Integer(args, "pod", 0, 0, 2);
        var now = DateTimeOffset.UtcNow;
        var signals = model.CaptureMcpPropulsionSignals().ToDictionary(sample => sample.Name, StringComparer.OrdinalIgnoreCase);
        var rate = PropulsionRate("AZI_TEL_HZ");
        var lifetime = TimeSpan.FromSeconds(Math.Max(1, 3 / Math.Clamp(rate ?? 5, 1, 10)) + .5);
        return new
        {
            capturedAt = now, connectionState = model.ConnectionState.ToString(), context = model.CaptureMcpPropulsionContext(), telemetryRateHz = rate,
            pods = Enumerable.Range(1, 2).Where(number => pod == 0 || pod == number).Select(number =>
            {
                var prefix = "AZI" + number;
                TelemetryReadingSnapshot Read(string suffix, string unit) => PropulsionSignal(signals, prefix + "_" + suffix, unit, now, lifetime, rate != 0,
                    value => AzipodStatusViewModel.ValidTelemetry(prefix + "_" + suffix, value));
                var reasons = Read("RB", "bitmask");
                return new
                {
                    pod = number, steeringPwm = Read("AZPWM", "us"), motorPwm = Read("MTPWM", "us"),
                    commandedAngle = Read("ACMD", "deg"), targetAngle = Read("ATGT", "deg"), motorDemand = Read("MCMD", "ratio"),
                    state = StateCode(Read("STATE", "enum"), ["AziStateBlocked", "AziStateHoming", "AziStateNeutral", "AziStateReady", "AziStateCalibration"]),
                    reasonReading = reasons, reasons = DecodeMask("azipod_reasons", MaskValue(reasons))
                };
            }).ToArray(),
            note = "Independent accepted telemetry samples, not an atomic actuator snapshot. Compare boot/workspace context before interpreting an inactive pod. Demand is a firmware command ratio, not measured thrust. No calibration or actuation commands are issued."
        };
    }

    private object GetPropulsionStatus()
    {
        var now = DateTimeOffset.UtcNow;
        var ready = model.IsVehicleReady;
        var allocator = model.Navigation.CaptureMcpAllocator(now, ready);
        return new
        {
            capturedAt = now, connectionState = model.ConnectionState.ToString(), context = model.CaptureMcpPropulsionContext(),
            vsp = new[] { (Number: 1, Unit: model.Vsp1, Governor: model.Vsp1Governor), (Number: 2, Unit: model.Vsp2, Governor: model.Vsp2Governor) }.Select(unit =>
            {
                var readings = unit.Unit.CaptureMcp("VSP" + unit.Number, now, ready);
                var governor = unit.Governor.CaptureMcp("VRPM" + unit.Number + "_STAT", now, ready);
                return new
                {
                    unit.Number, readings,
                    authority = DecodeMask("vsp_authority", MaskValue(readings[0])),
                    vectorState = StateCode(readings[1], ["VspStatusLegacy", "VspStatusCenterInputs", "VspStatusReady", "VspStatusInputUnavailable", "VspStatusConfigurationError"]),
                    governorReading = governor, governor = DecodeMask("vsp_governor", MaskValue(governor)),
                    governorStateKey = GovernorStateKey(MaskValue(governor)),
                    rpm = model.Hardware.Rpm.Sensors[unit.Number - 1].CaptureReadings(now, ready).ToArray()
                };
            }).ToArray(),
            allocatorReading = allocator, allocator = DecodeMask("vsp_allocator", MaskValue(allocator)),
            allocatorBlockers = AllocatorBlockers(MaskValue(allocator)),
            note = "Ownership, governor feedback and allocator readiness are distinct masks. Missing readiness bits are not equivalent to clear fault bits. Mapper magnitude is normalized pitch demand, not measured thrust. No blanket safe-to-run verdict is inferred."
        };
    }
}
#endif
