using System.Collections;
using System.Globalization;
using System.Text;

namespace Vektor.DroneCan;

public sealed record DsdlUnionValue(int FieldIndex, object? Value);

public static class DroneCanDsdlCodec
{
    public static byte[] Encode(
        DroneCanDataTypeRegistry registry,
        DroneCanDataTypeDefinition definition,
        bool response,
        IReadOnlyDictionary<string, object?> values,
        bool tailArrayOptimization = true)
    {
        var structure = SelectStructure(definition, response);
        var writer = new BitWriter();
        EncodeStructure(registry, structure, values, writer, tailArrayOptimization);
        return writer.ToArray();
    }

    public static IReadOnlyDictionary<string, object?> Decode(
        DroneCanDataTypeRegistry registry,
        DroneCanDataTypeDefinition definition,
        bool response,
        ReadOnlySpan<byte> payload,
        bool tailArrayOptimization = true)
    {
        var structure = SelectStructure(definition, response);
        var reader = new BitReader(payload);
        return DecodeStructure(registry, structure, ref reader, tailArrayOptimization);
    }

    private static DsdlStructure SelectStructure(
        DroneCanDataTypeDefinition definition,
        bool response) =>
        response
            ? definition.Response ?? throw new ArgumentException("The selected DSDL type is not a service.")
            : definition.RequestOrMessage;

    private static void EncodeStructure(
        DroneCanDataTypeRegistry registry,
        DsdlStructure structure,
        IReadOnlyDictionary<string, object?> values,
        BitWriter writer,
        bool tailPosition)
    {
        if (structure.IsUnion)
        {
            var union = ResolveUnionValue(structure, values);
            writer.WriteUnsigned((ulong)union.FieldIndex, UnionTagBits(structure.Fields.Count));
            var field = structure.Fields[union.FieldIndex];
            EncodeField(registry, field, union.Value, writer, tailPosition);
            return;
        }

        for (var index = 0; index < structure.Fields.Count; index++)
        {
            var field = structure.Fields[index];
            values.TryGetValue(field.Name, out var value);
            EncodeField(registry, field, value, writer, tailPosition && index == structure.Fields.Count - 1);
        }
    }

    private static IReadOnlyDictionary<string, object?> DecodeStructure(
        DroneCanDataTypeRegistry registry,
        DsdlStructure structure,
        ref BitReader reader,
        bool tailPosition)
    {
        var result = new Dictionary<string, object?>(StringComparer.Ordinal);
        if (structure.IsUnion)
        {
            var fieldIndex = checked((int)reader.ReadUnsigned(UnionTagBits(structure.Fields.Count)));
            if (fieldIndex >= structure.Fields.Count)
            {
                throw new FormatException($"DSDL union tag {fieldIndex} is out of range.");
            }

            var field = structure.Fields[fieldIndex];
            result[field.Name] = new DsdlUnionValue(
                fieldIndex,
                DecodeField(registry, field, ref reader, tailPosition));
            return result;
        }

        for (var index = 0; index < structure.Fields.Count; index++)
        {
            var field = structure.Fields[index];
            var value = DecodeField(
                registry,
                field,
                ref reader,
                tailPosition && index == structure.Fields.Count - 1);
            if (!field.IsVoid)
            {
                result[field.Name] = value;
            }
        }

        return result;
    }

    private static void EncodeField(
        DroneCanDataTypeRegistry registry,
        DsdlField field,
        object? value,
        BitWriter writer,
        bool tailPosition)
    {
        if (field.IsVoid)
        {
            writer.WriteUnsigned(0, PrimitiveBitLength(field.TypeName));
            return;
        }

        if (field.FixedArrayLength is { } fixedLength)
        {
            var items = MaterializeItems(value, field.TypeName);
            for (var index = 0; index < fixedLength; index++)
            {
                EncodeScalar(registry, field, items.ElementAtOrDefault(index), writer, tailPosition && index == fixedLength - 1);
            }

            return;
        }

        if (field.MaximumArrayLength is { } maximumLength)
        {
            var items = MaterializeItems(value, field.TypeName);
            if (items.Count > maximumLength)
            {
                throw new ArgumentOutOfRangeException(
                    field.Name,
                    $"Array length {items.Count} exceeds DSDL maximum {maximumLength}.");
            }

            var optimized = tailPosition && MinimumScalarBitLength(registry, field.TypeName) >= 8;
            if (!optimized)
            {
                writer.WriteUnsigned((ulong)items.Count, LengthFieldBits(maximumLength));
            }

            for (var index = 0; index < items.Count; index++)
            {
                EncodeScalar(registry, field, items[index], writer, optimized && index == items.Count - 1);
            }

            return;
        }

        EncodeScalar(registry, field, value, writer, tailPosition);
    }

    private static object? DecodeField(
        DroneCanDataTypeRegistry registry,
        DsdlField field,
        ref BitReader reader,
        bool tailPosition)
    {
        if (field.IsVoid)
        {
            reader.Skip(PrimitiveBitLength(field.TypeName));
            return null;
        }

        if (field.FixedArrayLength is { } fixedLength)
        {
            return DecodeArray(registry, field, ref reader, fixedLength, tailPosition);
        }

        if (field.MaximumArrayLength is { } maximumLength)
        {
            var optimized = tailPosition && MinimumScalarBitLength(registry, field.TypeName) >= 8;
            var length = optimized
                ? Math.Min(
                    maximumLength,
                    reader.RemainingBits / MinimumScalarBitLength(registry, field.TypeName))
                : checked((int)reader.ReadUnsigned(LengthFieldBits(maximumLength)));
            if (length > maximumLength)
            {
                throw new FormatException($"DSDL array '{field.Name}' exceeds its declared maximum.");
            }

            return DecodeArray(registry, field, ref reader, length, optimized);
        }

        return DecodeScalar(registry, field, ref reader, tailPosition);
    }

    private static object DecodeArray(
        DroneCanDataTypeRegistry registry,
        DsdlField field,
        ref BitReader reader,
        int length,
        bool tailPosition)
    {
        if (field.TypeName == "uint8")
        {
            var bytes = new byte[length];
            for (var index = 0; index < length; index++)
            {
                bytes[index] = Convert.ToByte(DecodeScalar(
                    registry,
                    field,
                    ref reader,
                    tailPosition && index == length - 1));
            }

            return bytes;
        }

        var values = new object?[length];
        for (var index = 0; index < length; index++)
        {
            values[index] = DecodeScalar(
                registry,
                field,
                ref reader,
                tailPosition && index == length - 1);
        }

        return values;
    }

    private static void EncodeScalar(
        DroneCanDataTypeRegistry registry,
        DsdlField field,
        object? value,
        BitWriter writer,
        bool tailPosition)
    {
        if (TryPrimitiveKind(field.TypeName, out var kind, out var bitLength))
        {
            EncodePrimitive(kind, bitLength, value, field.CastMode, writer);
            return;
        }

        var nested = registry.Find(field.TypeName)
            ?? throw new FormatException($"Missing nested DSDL type '{field.TypeName}'.");
        var nestedValues = value as IReadOnlyDictionary<string, object?>
            ?? new Dictionary<string, object?>();
        EncodeStructure(registry, nested.RequestOrMessage, nestedValues, writer, tailPosition);
    }

    private static object? DecodeScalar(
        DroneCanDataTypeRegistry registry,
        DsdlField field,
        ref BitReader reader,
        bool tailPosition)
    {
        if (TryPrimitiveKind(field.TypeName, out var kind, out var bitLength))
        {
            return DecodePrimitive(kind, bitLength, ref reader);
        }

        var nested = registry.Find(field.TypeName)
            ?? throw new FormatException($"Missing nested DSDL type '{field.TypeName}'.");
        return DecodeStructure(registry, nested.RequestOrMessage, ref reader, tailPosition);
    }

    private static void EncodePrimitive(
        string kind,
        int bitLength,
        object? value,
        DsdlCastMode castMode,
        BitWriter writer)
    {
        value ??= 0;
        switch (kind)
        {
            case "bool":
                writer.WriteUnsigned(Convert.ToBoolean(value) ? 1UL : 0UL, 1);
                return;
            case "uint":
            {
                var numeric = Convert.ToUInt64(value, CultureInfo.InvariantCulture);
                var maximum = bitLength == 64 ? ulong.MaxValue : (1UL << bitLength) - 1;
                numeric = castMode == DsdlCastMode.Saturated ? Math.Min(numeric, maximum) : numeric & maximum;
                writer.WriteUnsigned(numeric, bitLength);
                return;
            }
            case "int":
            {
                var numeric = Convert.ToInt64(value, CultureInfo.InvariantCulture);
                var minimum = bitLength == 64 ? long.MinValue : -(1L << (bitLength - 1));
                var maximum = bitLength == 64 ? long.MaxValue : (1L << (bitLength - 1)) - 1;
                if (castMode == DsdlCastMode.Saturated)
                {
                    numeric = Math.Clamp(numeric, minimum, maximum);
                }

                var mask = bitLength == 64 ? ulong.MaxValue : (1UL << bitLength) - 1;
                writer.WriteUnsigned(unchecked((ulong)numeric) & mask, bitLength);
                return;
            }
            case "float":
                if (bitLength == 16)
                {
                    writer.WriteUnsigned(BitConverter.HalfToUInt16Bits((Half)Convert.ToSingle(value)), 16);
                }
                else if (bitLength == 32)
                {
                    writer.WriteUnsigned(
                        unchecked((uint)BitConverter.SingleToInt32Bits(Convert.ToSingle(value))),
                        32);
                }
                else
                {
                    writer.WriteUnsigned(
                        unchecked((ulong)BitConverter.DoubleToInt64Bits(Convert.ToDouble(value))),
                        64);
                }

                return;
            case "void":
                writer.WriteUnsigned(0, bitLength);
                return;
            default:
                throw new ArgumentOutOfRangeException(nameof(kind));
        }
    }

    private static object DecodePrimitive(string kind, int bitLength, ref BitReader reader)
    {
        var raw = reader.ReadUnsigned(bitLength);
        return kind switch
        {
            "bool" => (object)(raw != 0),
            "uint" when bitLength <= 8 => (byte)raw,
            "uint" when bitLength <= 16 => (ushort)raw,
            "uint" when bitLength <= 32 => (uint)raw,
            "uint" => raw,
            "int" => DecodeSigned(raw, bitLength),
            "float" when bitLength == 16 => (float)BitConverter.UInt16BitsToHalf((ushort)raw),
            "float" when bitLength == 32 => BitConverter.Int32BitsToSingle(unchecked((int)raw)),
            "float" => BitConverter.Int64BitsToDouble(unchecked((long)raw)),
            "void" => 0,
            _ => throw new FormatException($"Unsupported DSDL primitive '{kind}{bitLength}'.")
        };
    }

    private static object DecodeSigned(ulong raw, int bitLength)
    {
        long value;
        if (bitLength == 64)
        {
            value = unchecked((long)raw);
        }
        else
        {
            var signBit = 1UL << (bitLength - 1);
            value = (raw & signBit) == 0
                ? (long)raw
                : unchecked((long)(raw | (ulong.MaxValue << bitLength)));
        }

        return bitLength switch
        {
            <= 8 => (sbyte)value,
            <= 16 => (short)value,
            <= 32 => (int)value,
            _ => value
        };
    }

    private static DsdlUnionValue ResolveUnionValue(
        DsdlStructure structure,
        IReadOnlyDictionary<string, object?> values)
    {
        foreach (var (name, value) in values)
        {
            var index = structure.Fields
                .Select((field, fieldIndex) => (field, fieldIndex))
                .FirstOrDefault(x => x.field.Name == name)
                .fieldIndex;
            if (index >= 0 && index < structure.Fields.Count && structure.Fields[index].Name == name)
            {
                return value is DsdlUnionValue union
                    ? union
                    : new DsdlUnionValue(index, value);
            }
        }

        return new DsdlUnionValue(0, null);
    }

    private static List<object?> MaterializeItems(object? value, string typeName)
    {
        if (value is null)
        {
            return [];
        }

        if (value is string text && typeName == "uint8")
        {
            return Encoding.UTF8.GetBytes(text).Cast<object?>().ToList();
        }

        if (value is byte[] bytes)
        {
            return bytes.Cast<object?>().ToList();
        }

        if (value is IEnumerable enumerable)
        {
            return enumerable.Cast<object?>().ToList();
        }

        throw new ArgumentException("A DSDL array value must be enumerable.");
    }

    private static int MinimumScalarBitLength(DroneCanDataTypeRegistry registry, string typeName)
    {
        if (TryPrimitiveKind(typeName, out _, out var bitLength))
        {
            return bitLength;
        }

        var nested = registry.Find(typeName)
            ?? throw new FormatException($"Missing nested DSDL type '{typeName}'.");
        return MinimumStructureBitLength(registry, nested.RequestOrMessage);
    }

    private static int MinimumStructureBitLength(
        DroneCanDataTypeRegistry registry,
        DsdlStructure structure)
    {
        if (structure.IsUnion)
        {
            return UnionTagBits(structure.Fields.Count) +
                   structure.Fields.Min(field => MinimumFieldBitLength(registry, field));
        }

        return structure.Fields.Sum(field => MinimumFieldBitLength(registry, field));
    }

    private static int MinimumFieldBitLength(DroneCanDataTypeRegistry registry, DsdlField field)
    {
        var scalar = MinimumScalarBitLength(registry, field.TypeName);
        if (field.FixedArrayLength is { } fixedLength)
        {
            return scalar * fixedLength;
        }

        return field.MaximumArrayLength is { } maximumLength
            ? LengthFieldBits(maximumLength)
            : scalar;
    }

    private static int PrimitiveBitLength(string typeName)
    {
        if (!TryPrimitiveKind(typeName, out _, out var bitLength))
        {
            throw new FormatException($"'{typeName}' is not a primitive DSDL type.");
        }

        return bitLength;
    }

    private static bool TryPrimitiveKind(
        string typeName,
        out string kind,
        out int bitLength)
    {
        if (typeName == "bool")
        {
            kind = "bool";
            bitLength = 1;
            return true;
        }

        foreach (var prefix in new[] { "uint", "int", "float", "void" })
        {
            if (typeName.StartsWith(prefix, StringComparison.Ordinal) &&
                int.TryParse(typeName[prefix.Length..], out bitLength))
            {
                kind = prefix;
                return true;
            }
        }

        kind = string.Empty;
        bitLength = 0;
        return false;
    }

    private static int LengthFieldBits(int maximumLength) =>
        Math.Max(1, (int)Math.Ceiling(Math.Log2(maximumLength + 1)));

    private static int UnionTagBits(int fieldCount) =>
        Math.Max(1, (int)Math.Ceiling(Math.Log2(fieldCount)));

    private sealed class BitWriter
    {
        private readonly List<byte> _bytes = [];
        private int _bitOffset;

        public void WriteUnsigned(ulong value, int bitLength)
        {
            var remaining = bitLength;
            while (remaining > 0)
            {
                var chunkBits = Math.Min(8, remaining);
                var mask = chunkBits == 8 ? 0xFFUL : (1UL << chunkBits) - 1;
                var chunk = value & mask;
                for (var bit = chunkBits - 1; bit >= 0; bit--)
                {
                    WriteBit(((chunk >> bit) & 1) != 0);
                }

                value >>= chunkBits;
                remaining -= chunkBits;
            }
        }

        public byte[] ToArray() => [.. _bytes];

        private void WriteBit(bool value)
        {
            if (_bitOffset % 8 == 0)
            {
                _bytes.Add(0);
            }

            if (value)
            {
                _bytes[^1] |= (byte)(1 << (7 - (_bitOffset % 8)));
            }

            _bitOffset++;
        }
    }

    private ref struct BitReader
    {
        private readonly ReadOnlySpan<byte> _bytes;
        private int _bitOffset;

        public BitReader(ReadOnlySpan<byte> bytes)
        {
            _bytes = bytes;
            _bitOffset = 0;
        }

        public int RemainingBits => _bytes.Length * 8 - _bitOffset;

        public ulong ReadUnsigned(int bitLength)
        {
            if (bitLength > 64 || RemainingBits < bitLength)
            {
                throw new FormatException("The DroneCAN payload ended before the DSDL value was complete.");
            }

            ulong result = 0;
            var shift = 0;
            var remaining = bitLength;
            while (remaining > 0)
            {
                var chunkBits = Math.Min(8, remaining);
                ulong chunk = 0;
                for (var bit = 0; bit < chunkBits; bit++)
                {
                    chunk = (chunk << 1) | (ReadBit() ? 1UL : 0UL);
                }

                result |= chunk << shift;
                shift += chunkBits;
                remaining -= chunkBits;
            }

            return result;
        }

        public void Skip(int bitLength) => _ = ReadUnsigned(bitLength);

        private bool ReadBit()
        {
            var value = (_bytes[_bitOffset / 8] & (1 << (7 - (_bitOffset % 8)))) != 0;
            _bitOffset++;
            return value;
        }
    }
}
