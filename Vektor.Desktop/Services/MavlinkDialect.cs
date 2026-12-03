using System.Globalization;
using System.Xml.Linq;
using System.Text;

namespace Vektor.Desktop.Services;

public sealed record MavlinkFieldDefinition(string Name, string Type, int Size, int ArrayLength,
    int Offset, string Units, string Enum, bool Extension);
public sealed record MavlinkMessageDefinition(int Id, string Name, byte CrcExtra,
    int BaseLength, int FullLength, IReadOnlyList<MavlinkFieldDefinition> Fields);

/// <summary>One bundled dialect supplies wire layouts, CRC extras and inspector metadata.</summary>
public static class MavlinkDialect
{
    private sealed record Registry(Dictionary<int, MavlinkMessageDefinition> Messages,
        Dictionary<string, Dictionary<string, string>> Enums, HashSet<string> Bitmasks);
    private static readonly Lazy<Registry> Data = new(Load);
    public static IReadOnlyCollection<MavlinkMessageDefinition> Messages => Data.Value.Messages.Values;
    public static bool TryGet(int id, out MavlinkMessageDefinition definition) => Data.Value.Messages.TryGetValue(id, out definition!);
    public static string EnumValue(string enumName, string value)
    {
        if (!Data.Value.Enums.TryGetValue(enumName, out var entries)) return value;
        if (entries.TryGetValue(value, out var name)) return $"{value} ({name})";
        if (!Data.Value.Bitmasks.Contains(enumName) || !ulong.TryParse(value, out var bits)) return value;
        var flags = entries.Where(entry => ulong.TryParse(entry.Key, out var flag) && flag != 0
                && (flag & (flag - 1)) == 0 && (bits & flag) == flag)
            .Select(entry => entry.Value).ToArray();
        return flags.Length > 0 ? $"{value} ({string.Join(" | ", flags)})" : value;
    }

    private static Registry Load()
    {
        var messages = new Dictionary<int, MavlinkMessageDefinition>();
        var enums = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        var bitmasks = new HashSet<string>(StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        void Read(string file)
        {
            if (!visited.Add(file)) return;
            using var stream = typeof(MavlinkDialect).Assembly.GetManifestResourceStream($"Vektor.MavlinkDefinitions.{file}")
                ?? throw new InvalidOperationException($"Missing embedded MAVLink definition: {file}");
            var root = XDocument.Load(stream).Root!;
            foreach (var include in root.Elements("include")) Read(include.Value.Trim());
            foreach (var element in root.Element("enums")?.Elements("enum") ?? [])
            {
                var name = (string)element.Attribute("name")!;
                if (!enums.TryGetValue(name, out var entries)) enums[name] = entries = new(StringComparer.Ordinal);
                if ((string?)element.Attribute("bitmask") == "true") bitmasks.Add(name);
                foreach (var entry in element.Elements("entry"))
                    entries[(string)entry.Attribute("value")!] = (string)entry.Attribute("name")!;
            }
            foreach (var element in root.Element("messages")?.Elements("message") ?? [])
            {
                var name = (string)element.Attribute("name")!;
                var id = (int)element.Attribute("id")!;
                var fields = new List<MavlinkFieldDefinition>();
                var extension = false;
                foreach (var field in element.Elements())
                {
                    if (field.Name == "extensions") { extension = true; continue; }
                    if (field.Name != "field") continue;
                    var declared = (string)field.Attribute("type")!;
                    var bracket = declared.IndexOf('[');
                    var type = (bracket < 0 ? declared : declared[..bracket]).Replace("uint8_t_mavlink_version", "uint8_t");
                    var array = bracket < 0 ? 0 : int.Parse(declared.AsSpan(bracket + 1, declared.Length - bracket - 2), CultureInfo.InvariantCulture);
                    var size = type switch
                    {
                        "char" or "uint8_t" or "int8_t" => 1,
                        "uint16_t" or "int16_t" => 2,
                        "uint32_t" or "int32_t" or "float" => 4,
                        "uint64_t" or "int64_t" or "double" => 8,
                        _ => throw new InvalidOperationException($"Unsupported MAVLink field type: {declared}")
                    };
                    fields.Add(new((string)field.Attribute("name")!, type, size, array, 0,
                        (string?)field.Attribute("units") ?? "", (string?)field.Attribute("enum") ?? "", extension));
                }
                // Base fields sort stably by scalar size. Extensions retain XML order.
                var ordered = fields.Where(field => !field.Extension).OrderByDescending(field => field.Size)
                    .Concat(fields.Where(field => field.Extension)).ToArray();
                var offset = 0;
                var baseLength = 0;
                for (var index = 0; index < ordered.Length; index++)
                {
                    ordered[index] = ordered[index] with { Offset = offset };
                    offset += ordered[index].Size * Math.Max(1, ordered[index].ArrayLength);
                    if (!ordered[index].Extension) baseLength = offset;
                }
                if (offset > 255) throw new InvalidOperationException($"MAVLink payload too long: {name}");
                messages[id] = new(id, name, CrcExtra(name, ordered), baseLength, offset, ordered);
            }
        }
        Read("ardupilotmega.xml");
        return new(messages, enums, bitmasks);
    }

    private static byte CrcExtra(string messageName, IEnumerable<MavlinkFieldDefinition> fields)
    {
        ushort crc = 0xffff;
        void Add(byte value)
        {
            var tmp = (byte)(value ^ (crc & 0xff)); tmp ^= (byte)(tmp << 4);
            crc = (ushort)((crc >> 8) ^ (tmp << 8) ^ (tmp << 3) ^ (tmp >> 4));
        }
        void Text(string value) { foreach (var b in Encoding.ASCII.GetBytes(value)) Add(b); }
        Text(messageName + " ");
        foreach (var field in fields.Where(field => !field.Extension))
        {
            Text(field.Type + " "); Text(field.Name + " ");
            if (field.ArrayLength > 0) Add((byte)field.ArrayLength);
        }
        return (byte)((crc & 0xff) ^ (crc >> 8));
    }
}
