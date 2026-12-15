using System.Globalization;

namespace Vektor.Desktop.Services;

/// <summary>Wire contract for Vektor functions and the NavMode selector.</summary>
public static class VektorFunctionProtocol
{
    public const int SlotCount = 10;
    public const int MinimumPulse = 800;
    public const int MaximumPulse = 2200;
    public const int NavMode = 7;
    public const int StartSequence = 8;
    public const int SequenceShared = 9;
    public static bool IsSequenceSwitch(int type) => type is >= 9 and <= 25;
    public static int TrackType(int track) => 9 + track;
    public const int NavGuard = 50;
    public static bool IsNavigationSelector(int type) => type is 5 or 6 or NavMode;
    public static bool IsRcSource(int source) => source is >= 1 and <= 18;

    public static bool ValidNavThresholds(int low, int high) =>
        low > MinimumPulse + NavGuard && high <= MaximumPulse - NavGuard && high > low && high - low > 2 * NavGuard;

    public static string Parameter(int slot, string field)
    {
        if (slot is < 1 or > SlotCount || field is not ("ENABLE" or "TYPE" or "MODE" or "LOW" or "HIGH"))
            throw new ArgumentOutOfRangeException(nameof(slot), "Invalid VFN slot or field");
        return $"VFN{slot}_{field}";
    }

    public static string Endpoint(int slot) => slot is >= 1 and <= SlotCount
        ? $"FUNC{slot}.IN" : throw new ArgumentOutOfRangeException(nameof(slot));

    public static int Destination(int slot) => slot is >= 1 and <= SlotCount
        ? 200 + slot : throw new ArgumentOutOfRangeException(nameof(slot));

    public static bool TrySlot(string endpoint, out int slot)
    {
        slot = 0;
        return endpoint.StartsWith("FUNC", StringComparison.OrdinalIgnoreCase)
            && endpoint.EndsWith(".IN", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(endpoint.AsSpan(4, endpoint.Length - 7), NumberStyles.None,
                CultureInfo.InvariantCulture, out slot) && slot is >= 1 and <= SlotCount;
    }

    public static bool TryTelemetry(string wireName, out int slot, out string field)
    {
        slot = 0;
        field = "";
        if (!wireName.StartsWith("VFN", StringComparison.Ordinal) || wireName.Length < 7) return false;
        var separator = wireName.IndexOf('_', 3);
        if (separator < 4 || !int.TryParse(wireName.AsSpan(3, separator - 3), out slot)
            || slot is < 1 or > SlotCount) return false;
        field = wireName[(separator + 1)..];
        return field is "IN" or "ST" or "ERR";
    }

    public static bool IsIntegral(float value, int maximum) => float.IsFinite(value)
        && value >= 0 && value <= maximum && value == MathF.Truncate(value);
}
