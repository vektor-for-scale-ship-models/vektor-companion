namespace Vektor.Desktop.Services;

public enum MavlinkParameterEncoding
{
    CStyleCast,
    ByteWise
}

public static class MavlinkParamType
{
    public const byte UInt8 = 1;
    public const byte Int8 = 2;
    public const byte UInt16 = 3;
    public const byte Int16 = 4;
    public const byte UInt32 = 5;
    public const byte Int32 = 6;
    public const byte UInt64 = 7;
    public const byte Int64 = 8;
    public const byte Real32 = 9;
    public const byte Real64 = 10;
}

public static class MavlinkParameterCodec
{
    public static double Decode(float wireValue, byte type, MavlinkParameterEncoding encoding)
    {
        if (encoding == MavlinkParameterEncoding.CStyleCast)
        {
            return type switch
            {
                MavlinkParamType.UInt8 or MavlinkParamType.Int8 or
                MavlinkParamType.UInt16 or MavlinkParamType.Int16 or
                MavlinkParamType.UInt32 or MavlinkParamType.Int32 or
                MavlinkParamType.UInt64 or MavlinkParamType.Int64 => Math.Round(wireValue),
                _ => wireValue
            };
        }

        var bits = BitConverter.SingleToUInt32Bits(wireValue);
        return type switch
        {
            MavlinkParamType.UInt8 => (byte)bits,
            MavlinkParamType.Int8 => unchecked((sbyte)bits),
            MavlinkParamType.UInt16 => (ushort)bits,
            MavlinkParamType.Int16 => unchecked((short)bits),
            MavlinkParamType.UInt32 => bits,
            MavlinkParamType.Int32 => unchecked((int)bits),
            MavlinkParamType.Real32 => wireValue,
            MavlinkParamType.UInt64 or MavlinkParamType.Int64 or MavlinkParamType.Real64 =>
                throw new NotSupportedException($"Classic PARAM_VALUE cannot byte-wise encode {TypeName(type)} in its 32-bit param_value field."),
            _ => wireValue
        };
    }

    public static float Encode(double value, byte type, MavlinkParameterEncoding encoding)
    {
        Validate(value, type);
        if (encoding == MavlinkParameterEncoding.CStyleCast)
        {
            var wire = (float)value;
            if (IsInteger(type) && Math.Abs((double)wire - value) > 0.0)
            {
                throw new InvalidOperationException(
                    $"{TypeName(type)} value {value:G17} cannot be represented exactly by MAVLink C-cast PARAM_SET. " +
                    "Refusing a potentially lossy write.");
            }
            return wire;
        }

        uint bits = type switch
        {
            MavlinkParamType.UInt8 => (byte)value,
            MavlinkParamType.Int8 => unchecked((byte)(sbyte)value),
            MavlinkParamType.UInt16 => (ushort)value,
            MavlinkParamType.Int16 => unchecked((ushort)(short)value),
            MavlinkParamType.UInt32 => (uint)value,
            MavlinkParamType.Int32 => unchecked((uint)(int)value),
            MavlinkParamType.Real32 => BitConverter.SingleToUInt32Bits((float)value),
            MavlinkParamType.UInt64 or MavlinkParamType.Int64 or MavlinkParamType.Real64 =>
                throw new NotSupportedException($"Classic PARAM_SET cannot byte-wise encode {TypeName(type)} in its 32-bit param_value field."),
            _ => BitConverter.SingleToUInt32Bits((float)value)
        };
        return BitConverter.UInt32BitsToSingle(bits);
    }

    public static bool Equivalent(double actual, double expected, byte type)
    {
        if (IsInteger(type)) return actual == expected;
        var scale = Math.Max(1.0, Math.Max(Math.Abs(actual), Math.Abs(expected)));
        return Math.Abs(actual - expected) <= scale * 1e-6;
    }

    public static bool IsInteger(byte type) => type is >= MavlinkParamType.UInt8 and <= MavlinkParamType.Int64;

    public static string TypeName(byte type) => type switch
    {
        MavlinkParamType.UInt8 => "UINT8",
        MavlinkParamType.Int8 => "INT8",
        MavlinkParamType.UInt16 => "UINT16",
        MavlinkParamType.Int16 => "INT16",
        MavlinkParamType.UInt32 => "UINT32",
        MavlinkParamType.Int32 => "INT32",
        MavlinkParamType.UInt64 => "UINT64",
        MavlinkParamType.Int64 => "INT64",
        MavlinkParamType.Real32 => "REAL32",
        MavlinkParamType.Real64 => "REAL64",
        _ => $"TYPE {type}"
    };

    public static string Format(double value, byte type) => IsInteger(type)
        ? value.ToString("0", System.Globalization.CultureInfo.InvariantCulture)
        : value.ToString("G9", System.Globalization.CultureInfo.InvariantCulture);

    private static void Validate(double value, byte type)
    {
        if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value), "Parameter value must be finite.");
        if (IsInteger(type) && value != Math.Truncate(value))
            throw new ArgumentOutOfRangeException(nameof(value), $"{TypeName(type)} requires a whole-number value.");

        var valid = type switch
        {
            MavlinkParamType.UInt8 => value is >= byte.MinValue and <= byte.MaxValue,
            MavlinkParamType.Int8 => value is >= sbyte.MinValue and <= sbyte.MaxValue,
            MavlinkParamType.UInt16 => value is >= ushort.MinValue and <= ushort.MaxValue,
            MavlinkParamType.Int16 => value is >= short.MinValue and <= short.MaxValue,
            MavlinkParamType.UInt32 => value is >= uint.MinValue and <= uint.MaxValue,
            MavlinkParamType.Int32 => value is >= int.MinValue and <= int.MaxValue,
            MavlinkParamType.UInt64 => value >= 0 && value <= ulong.MaxValue,
            MavlinkParamType.Int64 => value >= long.MinValue && value <= long.MaxValue,
            MavlinkParamType.Real32 => value >= -float.MaxValue && value <= float.MaxValue,
            MavlinkParamType.Real64 => true,
            _ => value >= -float.MaxValue && value <= float.MaxValue
        };
        if (!valid) throw new ArgumentOutOfRangeException(nameof(value), $"{value:G17} is outside the range of {TypeName(type)}.");
    }
}
