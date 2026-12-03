namespace Vektor.Desktop.Services;

public static class MfdLabels
{
    public static readonly IReadOnlyList<string> Navigation = ["START", "DASH", "RTE", "FNC", "SEQ", "VSP", "THR", "DP", "PAR", "HW", "SET"];

    public static readonly IReadOnlyDictionary<string, string> Instruments = new Dictionary<string, string>
    {
        ["Latitude"] = "LAT", ["Longitude"] = "LON", ["Heading"] = "HDG",
        ["Speed over ground"] = "SOG", ["Course over ground"] = "COG",
        ["Target"] = "TGT", ["Position"] = "POS", ["Position error"] = "ERR",
        ["Radius"] = "RAD", ["Connection"] = "LNK", ["Standby"] = "STBY",
        ["Warning"] = "WARN", ["Alarm"] = "ALRM", ["Status"] = "STAT",
        ["Output"] = "OUT", ["Input"] = "IN", ["Force"] = "FRC",
        ["Voltage"] = "VOLT", ["Current"] = "CURR"
    };
}
