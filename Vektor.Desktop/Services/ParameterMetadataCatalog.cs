using System.Globalization;
using System.Reflection;
using System.Text.Json;
using Vektor.Desktop.Localization;

namespace Vektor.Desktop.Services;

public sealed record VektorParameterMetadata(
    string Name,
    string DisplayName,
    string Description,
    string Default,
    string Units,
    string Range,
    string Values,
    string User,
    string Status,
    string SourceFile)
{
    public bool IsReserved => string.Equals(Status, "reserved", StringComparison.OrdinalIgnoreCase);
    public bool IsAdvanced => string.Equals(User, "Advanced", StringComparison.OrdinalIgnoreCase);
    public string LimitSummary => !string.IsNullOrWhiteSpace(Values) ? Values : Range;

    public bool TryGetRange(out double minimum, out double maximum)
    {
        minimum = maximum = 0;
        if (string.IsNullOrWhiteSpace(Range)) return false;
        var parts = Range.Split(new[] { ' ', ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length >= 2
               && double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out minimum)
               && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out maximum)
               && double.IsFinite(minimum) && double.IsFinite(maximum) && maximum >= minimum;
    }

    public IReadOnlyDictionary<double, string> ParseValues()
    {
        var result = new Dictionary<double, string>();
        if (string.IsNullOrWhiteSpace(Values)) return result;
        foreach (var item in Values.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var separator = item.IndexOf(':');
            if (separator <= 0) continue;
            if (!double.TryParse(item[..separator], NumberStyles.Float, CultureInfo.InvariantCulture, out var value)) continue;
            result[value] = item[(separator + 1)..].Trim();
        }
        return result;
    }

    public bool TryGetAdvisoryViolation(string text, out string warning)
    {
        warning = string.Empty;
        if (!double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) || !double.IsFinite(value))
            return false;

        if (TryGetRange(out var minimum, out var maximum) && (value < minimum || value > maximum))
        {
            warning = $"{Name}: {value.ToString(CultureInfo.InvariantCulture)} is outside the documented firmware range {minimum.ToString(CultureInfo.InvariantCulture)}..{maximum.ToString(CultureInfo.InvariantCulture)}{(string.IsNullOrWhiteSpace(Units) ? string.Empty : $" {Units}")}.";
            return true;
        }

        var values = ParseValues();
        if (values.Count > 0 && !values.Keys.Any(candidate => Math.Abs(candidate - value) < 1e-9))
        {
            warning = $"{Name}: {value.ToString(CultureInfo.InvariantCulture)} is not one of the documented values: {Values}.";
            return true;
        }

        return false;
    }

    public string DescriptionForUi
    {
        get
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(DisplayName)) parts.Add(DisplayName.Trim() + ".");
            if (!string.IsNullOrWhiteSpace(Description)) parts.Add(Description.Trim());
            if (IsReserved) parts.Add("Reserved by the current Vektor firmware; stored as configuration but not yet used by an active controller path.");
            if (!string.IsNullOrWhiteSpace(Range)) parts.Add($"Documented range: {Range}.");
            if (!string.IsNullOrWhiteSpace(Values)) parts.Add($"Documented values: {Values}.");
            return string.Join(" ", parts);
        }
    }
}

/// <summary>
/// Firmware-specific metadata kept separately from the UI and transport code.
/// The live MAVLink snapshot remains authoritative for whether a parameter exists;
/// this catalog only enriches parameters that the connected firmware actually advertises.
/// </summary>
public static class ParameterMetadataCatalog
{
    private const string ResourceName = "Vektor.Desktop.Metadata.VektorParameterMetadata.json";
    private static readonly Lazy<IReadOnlyDictionary<string, VektorParameterMetadata>> Metadata = new(Load);

    public static bool TryGet(string name, out VektorParameterMetadata metadata)
    {
        if (VektorTelemetryCatalog.TrySlot(name, out var slot))
        {
            metadata = new(name, slot.Label, UiLanguage.ResourceText("VtelParameterDescription"),
                slot.DefaultSourceId.ToString(CultureInfo.InvariantCulture), "", "0 32767", "",
                "Standard", "active", "VTelemetryParameters.cpp");
            return true;
        }
        return Metadata.Value.TryGetValue(name, out metadata!);
    }

    public static bool TryGetAdvisoryViolation(string name, string value, out string warning)
    {
        if (!TryGet(name, out var metadata))
        {
            warning = string.Empty;
            return false;
        }
        return metadata.TryGetAdvisoryViolation(value, out warning);
    }

    private static IReadOnlyDictionary<string, VektorParameterMetadata> Load()
    {
        try
        {
            var result = new Dictionary<string, VektorParameterMetadata>(StringComparer.OrdinalIgnoreCase);
            // Application metadata takes precedence over inherited library text.
            foreach (var resource in new[] { "Vektor.Desktop.Metadata.ArduPilotLibraryParameterMetadata.json", ResourceName })
            {
                using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource);
                if (stream is null) continue;
                var document = JsonSerializer.Deserialize<MetadataDocument>(stream, JsonOptions);
                foreach (var item in document?.Parameters ?? [])
                    if (!string.IsNullOrWhiteSpace(item.Name)) result[item.Name] = item;
            }
            return result;
        }
        catch (Exception error) when (error is JsonException or IOException or NotSupportedException)
        {
            // Metadata must never prevent a vehicle connection or parameter download.
            return new Dictionary<string, VektorParameterMetadata>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private sealed class MetadataDocument
    {
        public int SchemaVersion { get; set; }
        public List<VektorParameterMetadata>? Parameters { get; set; }
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };
}
