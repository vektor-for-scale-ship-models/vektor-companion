#if VEKTOR_DESKTOP_HOST
using Vektor.Desktop.Services;

namespace Vektor.Desktop.ViewModels;

public sealed partial class VspGovernorStatusViewModel
{
    internal TelemetryReadingSnapshot CaptureMcp(string source, DateTimeOffset now, bool ready) =>
        TelemetryReadingSnapshot.Create(source, "bitmask", _mask, _receivedAt, now, TimeSpan.FromSeconds(3), ready);
}

public sealed partial class VspUnitPresentationViewModel
{
    internal TelemetryReadingSnapshot[] CaptureMcp(string prefix, DateTimeOffset now, bool ready) =>
    [
        TelemetryReadingSnapshot.Create(prefix + "_AUTH", "bitmask", _authorityMask, _authorityAt, now, OwnershipTelemetryTimeout, ready),
        TelemetryReadingSnapshot.Create(prefix + "_VST", "enum", _vectorState, _vectorStateAt, now, OwnershipTelemetryTimeout, ready),
        TelemetryReadingSnapshot.Create(prefix + "_TDIR", "deg", _mappedThrustDirectionDegrees, _mappedThrustDirectionAt, now, MapperTelemetryTimeout, ready),
        TelemetryReadingSnapshot.Create(prefix + "_TMAG", "ratio", _mappedThrustMagnitude, _mappedThrustMagnitudeAt, now, MapperTelemetryTimeout, ready)
    ];
}
#endif
