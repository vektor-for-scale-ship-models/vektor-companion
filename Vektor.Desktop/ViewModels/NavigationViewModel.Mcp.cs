#if VEKTOR_DESKTOP_HOST
using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

public sealed partial class NavigationViewModel
{
    internal TelemetryReadingSnapshot CaptureMcpAllocator(DateTimeOffset now, bool sessionReady) =>
        TelemetryReadingSnapshot.Create("VSP_AL_ST", "bitmask",
            ReadInteger(_allocatorSample?.Packet.Value, ushort.MaxValue), _allocatorSample?.At, now,
            TimeSpan.FromSeconds(Math.Max(3, 3 / Math.Max(1, _allocatorRate ?? 1))), sessionReady, _allocatorRate != 0);

    internal object CaptureMcpStatus(DateTimeOffset now, bool sessionReady)
    {
        TelemetryReadingSnapshot Sample(string key, string unit, TimeSpan lifetime, bool enabled, bool integer = false, int maximum = ushort.MaxValue)
        {
            var found = _samples.TryGetValue(key, out var sample);
            double? value = found ? sample.Packet.Value : null;
            if (integer) value = ReadInteger(value, maximum);
            // A target reset invalidates an earlier successful calculation immediately.
            if (key is "DP_CALC" or "HDG_CALC" && value == 1 && _targetBoundary is uint boundary &&
                !IsOlder(boundary, sample.Packet.TimeBootMs)) value = null;
            return TelemetryReadingSnapshot.Create(key, unit, value, found ? sample.ReceivedAt : null, now, lifetime, sessionReady, enabled);
        }
        var supervisor = Sample("NAV_STATE", "enum", StatusLifetime, IsSupported, true, States.Length - 1);
        var reasons = Sample("NAV_RBITS", "bitmask", StatusLifetime, IsSupported, true);
        var mode = TelemetryReadingSnapshot.Create(ModeParameter, "enum", _mode,
            _modeReceivedAt == default ? null : _modeReceivedAt, now, PositionLifetime, sessionReady);
        var allocator = CaptureMcpAllocator(now, sessionReady);
        var signals = new (string Key, string Unit)[]
        {
            ("HDG_ACT", "deg"), ("HDG_TGT", "deg"), ("HDG_ERR", "deg"), ("HDG_CMD", "ratio"),
            ("DP_DIST", "m"), ("DP_BRG", "deg"), ("DP_ERR_N", "m"), ("DP_ERR_E", "m"),
            ("DP_VN", "m/s"), ("DP_VE", "m/s"), ("DP_CMD_X", "ratio"), ("DP_CMD_Y", "ratio"),
            ("DP_CMD_N", "ratio"), ("DP_CMD_E", "ratio"), ("DP_CMD_MAG", "ratio"), ("DP_CMD_BRG", "deg")
        };
        var flags = allocator.Value is double mask ? (int?)mask : null;
        var map = sessionReady ? CaptureMap(now, reasons.Value is double bits ? (int?)bits : null) : default;
        return new
        {
            capturedAt = now, sessionReady, IsSupported, HasAllocator,
            simulated = false,
            requestedMode = mode, supervisor, reasons,
            map,
            positionReceivedAt = _positionReceivedAt == default ? (DateTimeOffset?)null : _positionReceivedAt,
            estimatorReceivedAt = _estimatorReceivedAt == default ? (DateTimeOffset?)null : _estimatorReceivedAt,
            targetReceivedAt = _targetReceivedAt == default ? (DateTimeOffset?)null : _targetReceivedAt,
            positionStaleAfterSeconds = PositionLifetime.TotalSeconds,
            targetStaleAfterSeconds = DiagnosticLifetime.TotalSeconds,
            requestedModeKey = mode.Value is double m ? Modes[(int)m] : null,
            supervisorKey = supervisor.Value is double s ? States[(int)s] : null,
            reasonKeys = reasons.Value is double r ? ReasonKeys.Where((_, bit) => ((int)r & (1 << bit)) != 0).ToArray() : null,
            allocator, allocatorFlags = Enumerable.Range(0, 14).Select(bit => new
            {
                bit, key = "VspAllocatorBit" + bit,
                description = Text("VspAllocatorBit" + bit),
                active = flags is int f ? (bool?)((f & (1 << bit)) != 0) : null
            }).ToArray(),
            allocatorUnknownBits = flags is int known ? (int?)(known & 0xC000) : null,
            dpCalculation = Sample("DP_CALC", "boolean", DiagnosticLifetime, IsSupported && _rate != 0, true, 1),
            headingCalculation = Sample("HDG_CALC", "boolean", DiagnosticLifetime, IsSupported && _rate != 0, true, 1),
            diagnostics = signals.Select(signal => Sample(signal.Key, signal.Unit, DiagnosticLifetime, IsSupported && _rate != 0)).ToArray(),
            note = "Ratios use firmware units (1 = 100%). Mode is a recent parameter observation, not an actuation command. Null flags are unknown, not clear."
        };
    }
}
#endif
