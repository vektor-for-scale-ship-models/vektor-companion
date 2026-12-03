using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Vektor.Desktop.Localization;

namespace Vektor.Desktop.Services;

public enum VtelProtocol { IBus, HottEAM, HottGPS, HottVario }
public enum VtelShape { Number, CoordinateE7 }

public sealed record VtelSource(short Id, string Name, VtelShape Shape, string Unit, byte SensorType,
    byte Width, double Scale, double Bias)
{
    internal string GroupKey => Id switch
    {
        < 20 or 140 or 141 or >= 240 and <= 261 => "VtelSourcesNavigation",
        < 40 => "VtelSourcesRc",
        < 70 or 262 or >= 270 and <= 296 => "VtelSourcesPropulsion",
        < 90 => "VtelSourcesControl",
        < 110 => "VtelSourcesMeasurements",
        < 150 => "VtelSourcesFunctions",
        < 200 => "VtelSourcesSequencer",
        _ => "VtelSourcesPwm"
    };

    internal string Label => Id switch
    {
        >= 20 and <= 37 => VektorTelemetryCatalog.Text("VtelSourceRcChannel", Id - 19),
        >= 90 and <= 91 => VektorTelemetryCatalog.Text("VtelSourceShaftRpm", Id - 89),
        >= 100 and <= 103 => VektorTelemetryCatalog.Text("VtelSourceVoltage", Id - 99),
        >= 110 and <= 139 => VektorTelemetryCatalog.Text(
            Id < 120 ? "VtelSourceFunctionFlags" : Id < 130 ? "VtelSourceFunctionErrors" : "VtelSourceFunctionPulse",
            (Id - 110) % 10 + 1),
        >= 150 and <= 165 => VektorTelemetryCatalog.Text("VtelSourceSequencerState", Id - 149),
        >= 170 and <= 185 => VektorTelemetryCatalog.Text("VtelSourceSequencerPulse", Id - 169),
        >= 200 and <= 231 => VektorTelemetryCatalog.Text("VtelSourcePwm", Id - 199),
        _ => VektorTelemetryCatalog.LocalizeName(Name)
    };
}

public sealed record VtelSlot(int Number, VtelProtocol Protocol, string Name, VtelShape Shape, byte Offset,
    byte Width, double Scale, double Bias, bool Signed, short DefaultSourceId)
{
    public string Parameter => FormattableString.Invariant($"VTEL_SLT{Number}");
    public bool Allows(VtelSource source) => Protocol == VtelProtocol.IBus || Shape == source.Shape;
    internal bool IsCell => Number is >= 16 and <= 29;
    internal string Label => Protocol == VtelProtocol.IBus ? VektorTelemetryCatalog.Text("VtelAddress", Number)
        : IsCell ? VektorTelemetryCatalog.Text(Number <= 22 ? "VtelCellLow" : "VtelCellHigh", (Number - 16) % 7 + 1)
        : VektorTelemetryCatalog.LocalizeName(Name);

    internal string Unit => Number switch
    {
        >= 16 and <= 31 or 36 => "V",
        32 or 33 => "°C",
        34 or 48 or 49 or 58 or 59 or 60 or 61 => "m",
        35 => "A",
        37 => "mAh",
        38 or 39 or 50 or 51 or 55 or 56 or 57 or 62 or 63 or 64 => "m/s",
        40 => "rpm",
        41 => "min",
        42 => "s",
        43 or 45 => "km/h",
        44 or 54 or 65 => "deg",
        46 or 47 => "degE7",
        52 => "count",
        53 => "enum",
        _ => ""
    };
}

public static class VektorTelemetryCatalog
{
    private sealed record Catalog(string Firmware, VtelSource[] Sources, VtelSlot[] Slots);
    private static readonly Catalog Data = Load();
    private static readonly IReadOnlyDictionary<string, VtelSlot> ByParameter =
        Data.Slots.ToDictionary(slot => slot.Parameter, StringComparer.Ordinal);
    private static readonly IReadOnlyDictionary<short, VtelSource> ById = Data.Sources.ToDictionary(source => source.Id);

    public static string Firmware => Data.Firmware;
    public static IReadOnlyList<VtelSlot> Slots => Data.Slots;
    public static IReadOnlyList<VtelSource> Sources => Data.Sources;
    public static VtelSource? Source(short id) => ById.GetValueOrDefault(id);
    public static bool TrySlot(string name, out VtelSlot slot) => ByParameter.TryGetValue(name, out slot!);

    internal static string Text(string key, params object[] args) =>
        string.Format(CultureInfo.CurrentCulture, UiLanguage.ResourceText(key), args);

    internal static string LocalizeName(string name)
    {
        var key = $"VtelName_{name}";
        var text = UiLanguage.ResourceText(key);
        return text == key ? name.Replace('_', ' ') : text;
    }

    internal static string DisplayUnit(string unit) => unit switch
    {
        "us" => "µs",
        "deg" => "°",
        "degE7" => "° × 10⁷",
        "rpm" => UiLanguage.ResourceText("VtelUnitRpm"),
        "enum" => UiLanguage.ResourceText("VtelUnitEnum"),
        "count" => UiLanguage.ResourceText("VtelUnitCount"),
        "norm" => UiLanguage.ResourceText("VtelUnitNorm"),
        "mask" => UiLanguage.ResourceText("VtelUnitMask"),
        "packed" => UiLanguage.ResourceText("VtelUnitPacked"),
        _ => unit
    };

    private static Catalog Load()
    {
        using var stream = typeof(VektorTelemetryCatalog).Assembly
            .GetManifestResourceStream("Vektor.Desktop.Metadata.VektorTelemetryCatalog.json")
            ?? throw new InvalidOperationException("Missing embedded VTEL catalog.");
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        options.Converters.Add(new JsonStringEnumConverter<VtelProtocol>());
        options.Converters.Add(new JsonStringEnumConverter<VtelShape>());
        return JsonSerializer.Deserialize<Catalog>(stream, options)
            ?? throw new InvalidOperationException("Invalid VTEL catalog.");
    }
}
