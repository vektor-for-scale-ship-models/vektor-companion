using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Text.Json.Serialization;

namespace Vektor.Desktop.Services;

public sealed record IncomingMavlinkPacket(
    DateTimeOffset ReceivedAt, int MessageId, byte SystemId, byte ComponentId,
    byte Sequence, int Version, bool CrcVerified, string Peer,
    byte[] Payload, byte[] RawPacket, MavlinkParameterEncoding? ParameterEncoding);

public sealed record MavlinkInspectorField(
    string Name, string Value, string Units, string Change = "",
    [property: JsonIgnore] double? NumericValue = null)
{
    [JsonIgnore]
    public bool IsNumeric => NumericValue is { } value && double.IsFinite(value);
}

/// <summary>Generic decoding from the same bundled dialect used for CRC verification.</summary>
public static class MavlinkMessageInspector
{
    public static string Name(int id) => MavlinkDialect.TryGet(id, out var definition) ? definition.Name : $"UNKNOWN_{id}";
    public static string Category(int id)
    {
        if (!MavlinkDialect.TryGet(id, out var definition)) return "Unknown";
        var name = definition.Name;
        if (name.StartsWith("PARAM", StringComparison.Ordinal) || name.StartsWith("NAMED_VALUE", StringComparison.Ordinal)
            || name is "DEBUG_VECT" or "DEBUG_FLOAT_ARRAY") return "Parameters / key-value";
        if (name.StartsWith("COMMAND", StringComparison.Ordinal)) return "Commands / ACKs";
        if (name == "STATUSTEXT") return "Status text";
        return name == "HEARTBEAT" ? "Heartbeat" : "Telemetry";
    }
    public static string ParameterName(IncomingMavlinkPacket packet)
    {
        if (Category(packet.MessageId) != "Parameters / key-value" || !MavlinkDialect.TryGet(packet.MessageId, out var definition)) return "";
        var key = definition.Fields.FirstOrDefault(field => field.Type == "char" && field.Name is "param_id" or "name");
        return key is not null && packet.Payload.Length >= key.Offset + key.ArrayLength
            ? Text(packet.Payload.AsSpan(key.Offset, key.ArrayLength)) : "";
    }
    public static string Source(IncomingMavlinkPacket packet) => $"{packet.SystemId}/{packet.ComponentId} · {packet.Peer}";

    public static IReadOnlyList<MavlinkInspectorField> Decode(IncomingMavlinkPacket packet)
    {
        var result = new List<MavlinkInspectorField>();
        if (!MavlinkDialect.TryGet(packet.MessageId, out var definition)) return result;
        foreach (var field in definition.Fields)
        {
            // Character arrays represent strings; all numeric arrays retain their indices.
            var count = field.Type == "char" ? 1 : Math.Max(1, field.ArrayLength);
            var size = field.Type == "char" ? Math.Max(1, field.ArrayLength) : field.Size;
            for (var index = 0; index < count; index++)
            {
                var offset = field.Offset + index * size;
                if (packet.Payload.Length < offset + size) continue;
                var bytes = packet.Payload.AsSpan(offset, size);
                string value;
                double? numericValue;
                switch (field.Type)
                {
                    case "uint8_t":
                        numericValue = bytes[0];
                        value = bytes[0].ToString(CultureInfo.InvariantCulture);
                        break;
                    case "int8_t":
                        numericValue = unchecked((sbyte)bytes[0]);
                        value = unchecked((sbyte)bytes[0]).ToString(CultureInfo.InvariantCulture);
                        break;
                    case "uint16_t":
                        var u16 = BinaryPrimitives.ReadUInt16LittleEndian(bytes);
                        numericValue = u16; value = u16.ToString(CultureInfo.InvariantCulture);
                        break;
                    case "int16_t":
                        var i16 = BinaryPrimitives.ReadInt16LittleEndian(bytes);
                        numericValue = i16; value = i16.ToString(CultureInfo.InvariantCulture);
                        break;
                    case "uint32_t":
                        var u32 = BinaryPrimitives.ReadUInt32LittleEndian(bytes);
                        numericValue = u32; value = u32.ToString(CultureInfo.InvariantCulture);
                        break;
                    case "int32_t":
                        var i32 = BinaryPrimitives.ReadInt32LittleEndian(bytes);
                        numericValue = i32; value = i32.ToString(CultureInfo.InvariantCulture);
                        break;
                    case "uint64_t":
                        var u64 = BinaryPrimitives.ReadUInt64LittleEndian(bytes);
                        numericValue = u64; value = u64.ToString(CultureInfo.InvariantCulture);
                        break;
                    case "int64_t":
                        var i64 = BinaryPrimitives.ReadInt64LittleEndian(bytes);
                        numericValue = i64; value = i64.ToString(CultureInfo.InvariantCulture);
                        break;
                    case "float":
                        var f32 = BinaryPrimitives.ReadSingleLittleEndian(bytes);
                        numericValue = f32; value = f32.ToString("G9", CultureInfo.InvariantCulture);
                        break;
                    case "double":
                        var f64 = BinaryPrimitives.ReadDoubleLittleEndian(bytes);
                        numericValue = f64; value = f64.ToString("G17", CultureInfo.InvariantCulture);
                        break;
                    case "char":
                        numericValue = null; value = Text(bytes);
                        break;
                    default:
                        numericValue = null; value = Convert.ToHexString(bytes);
                        break;
                }
                if (!string.IsNullOrEmpty(field.Enum)) value = MavlinkDialect.EnumValue(field.Enum, value);
                var name = field.ArrayLength > 0 && field.Type != "char" ? $"{field.Name}[{index}]" : field.Name;
                if (packet.MessageId == 22 && name == "param_value") name = "param_value_wire";
                result.Add(new(name, value, field.Units, NumericValue: numericValue));
            }
        }
        if (packet.MessageId == 22 && packet.Payload.Length >= 25)
        {
            var type = packet.Payload[24];
            result.Add(new("parameter_type", MavlinkParameterCodec.TypeName(type), ""));
            result.Add(new("parameter_encoding", packet.ParameterEncoding?.ToString() ?? "Unknown (wire value only)", ""));
            if (packet.ParameterEncoding is { } encoding)
            {
                try
                {
                    var value = MavlinkParameterCodec.Decode(BinaryPrimitives.ReadSingleLittleEndian(packet.Payload), type, encoding);
                    result.Insert(0, new("param_value", MavlinkParameterCodec.Format(value, type), "", NumericValue: value));
                }
                catch (NotSupportedException) { result.Add(new("param_value", "Unsupported classic parameter encoding", "")); }
            }
        }
        return result;
    }

    private static string Text(ReadOnlySpan<byte> bytes)
    {
        var end = bytes.IndexOf((byte)0);
        return Encoding.ASCII.GetString(end >= 0 ? bytes[..end] : bytes);
    }
}
