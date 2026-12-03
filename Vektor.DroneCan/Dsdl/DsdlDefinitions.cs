using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Vektor.DroneCan;

public enum DsdlCastMode
{
    Saturated,
    Truncated
}

public sealed record DsdlField(
    string Name,
    string TypeName,
    DsdlCastMode CastMode,
    int? FixedArrayLength,
    int? MaximumArrayLength,
    bool IsVoid);

public sealed record DsdlStructure(
    bool IsUnion,
    IReadOnlyList<DsdlField> Fields);

public sealed record DsdlConstant(string Name, string TypeName, object Value);

public sealed class DroneCanDataTypeDefinition
{
    public required string FullName { get; init; }
    public required string Namespace { get; init; }
    public required string ShortName { get; init; }
    public required ushort? DefaultDataTypeId { get; init; }
    public required DsdlStructure RequestOrMessage { get; init; }
    public required DsdlStructure? Response { get; init; }
    public required IReadOnlyDictionary<string, DsdlConstant> Constants { get; init; }
    public required string NormalizedDefinition { get; init; }
    public ulong? OverrideSignature { get; init; }
    public required ulong Signature { get; set; }
    public bool IsService => Response is not null;
}

public sealed class DroneCanDataTypeRegistry
{
    private readonly IReadOnlyDictionary<string, DroneCanDataTypeDefinition> _byName;
    private readonly IReadOnlyDictionary<(bool Service, ushort Id), DroneCanDataTypeDefinition> _byId;

    public DroneCanDataTypeRegistry(IEnumerable<DroneCanDataTypeDefinition> definitions)
    {
        var array = definitions.ToArray();
        _byName = array.ToDictionary(x => x.FullName, StringComparer.Ordinal);
        _byId = array
            .Where(x => x.DefaultDataTypeId.HasValue)
            .ToDictionary(x => (x.IsService, x.DefaultDataTypeId!.Value));
        Definitions = array;
    }

    public IReadOnlyList<DroneCanDataTypeDefinition> Definitions { get; }

    public DroneCanDataTypeDefinition? Find(DroneCanTransferDescriptor descriptor) =>
        _byId.GetValueOrDefault((descriptor.Kind != DroneCanTransferKind.Message, descriptor.DataTypeId));

    public DroneCanDataTypeDefinition? Find(string fullName) => _byName.GetValueOrDefault(fullName);
}

public sealed class DroneCanDsdlDefinitionProvider : IDroneCanDefinitionProvider
{
    public const string OfficialRepositoryUrl = "https://github.com/DroneCAN/DSDL";
    public const string EmbeddedResourcePrefix = "DroneCanModule/";

    public ValueTask<DroneCanDataTypeRegistry> GetDefinitionsAsync(
        bool refresh,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var sources = EmbeddedProtocolModule.ReadAll(EmbeddedResourcePrefix);
        if (sources.Count == 0)
        {
            throw new InvalidDataException(
                "The build does not contain the DroneCAN DSDL submodule resources. " +
                "Run 'git submodule update --init --recursive' and rebuild.");
        }

        return ValueTask.FromResult(DroneCanDsdlCompiler.Compile(sources));
    }
}

public static partial class DroneCanDsdlCompiler
{
    private sealed record ParsedSource(
        string FullName,
        string Namespace,
        string ShortName,
        ushort? DataTypeId,
        ParsedStructure Request,
        ParsedStructure? Response,
        IReadOnlyList<DsdlConstant> Constants,
        ulong? OverrideSignature,
        string Source);

    private sealed record ParsedStructure(bool IsUnion, IReadOnlyList<ParsedField> Fields);

    private sealed record ParsedField(
        string Name,
        string TypeName,
        DsdlCastMode CastMode,
        int? FixedArrayLength,
        int? MaximumArrayLength,
        bool IsVoid);

    public static DroneCanDataTypeRegistry Compile(IReadOnlyDictionary<string, string> sources)
    {
        var parsed = sources.Select(x => Parse(x.Key, x.Value)).ToArray();
        var knownNames = parsed.ToDictionary(x => x.FullName, StringComparer.Ordinal);
        var definitions = parsed.ToDictionary(
            x => x.FullName,
            x =>
            {
                var request = ResolveStructure(x.Request, x.Namespace, knownNames);
                var response = x.Response is null
                    ? null
                    : ResolveStructure(x.Response, x.Namespace, knownNames);
                var normalized = NormalizeSource(x, knownNames);
                return new DroneCanDataTypeDefinition
                {
                    FullName = x.FullName,
                    Namespace = x.Namespace,
                    ShortName = x.ShortName,
                    DefaultDataTypeId = x.DataTypeId,
                    RequestOrMessage = request,
                    Response = response,
                    Constants = x.Constants.ToDictionary(constant => constant.Name, StringComparer.Ordinal),
                    NormalizedDefinition = normalized,
                    OverrideSignature = x.OverrideSignature,
                    Signature = DroneCanSignature.Compute(Encoding.ASCII.GetBytes(normalized))
                };
            },
            StringComparer.Ordinal);

        var calculating = new HashSet<string>(StringComparer.Ordinal);
        foreach (var definition in definitions.Values)
        {
            definition.Signature = CalculateDataTypeSignature(definition, definitions, calculating);
        }

        return new DroneCanDataTypeRegistry(definitions.Values);
    }

    private static ParsedSource Parse(string relativePath, string source)
    {
        var normalizedPath = relativePath.Replace('\\', '/');
        var directory = Path.GetDirectoryName(normalizedPath)?.Replace('\\', '/') ?? string.Empty;
        var namespaceName = string.Join('.', directory.Split('/', StringSplitOptions.RemoveEmptyEntries));
        var fileName = Path.GetFileNameWithoutExtension(normalizedPath);
        var firstDot = fileName.IndexOf('.');
        ushort? dataTypeId = null;
        var shortName = fileName;
        if (firstDot > 0 && ushort.TryParse(fileName[..firstDot], out var parsedId))
        {
            dataTypeId = parsedId;
            shortName = fileName[(firstDot + 1)..];
        }

        var requestFields = new List<ParsedField>();
        var responseFields = new List<ParsedField>();
        var constants = new List<DsdlConstant>();
        var current = requestFields;
        var requestUnion = false;
        var responseUnion = false;
        var inResponse = false;
        ulong? overrideSignature = null;

        foreach (var rawLine in source.Replace("\r\n", "\n").Split('\n'))
        {
            var comment = rawLine.IndexOf('#');
            var line = (comment < 0 ? rawLine : rawLine[..comment]).Trim();
            if (line.Length == 0)
            {
                continue;
            }

            if (line.StartsWith("OVERRIDE_SIGNATURE ", StringComparison.Ordinal))
            {
                overrideSignature = ParseDsdlUnsignedLong(
                    line["OVERRIDE_SIGNATURE ".Length..].Trim());
                continue;
            }

            if (IsConstantDeclaration(line))
            {
                constants.Add(ParseConstant(line));
                continue;
            }

            if (line == "---")
            {
                inResponse = true;
                current = responseFields;
                continue;
            }

            if (line == "@union")
            {
                if (inResponse)
                {
                    responseUnion = true;
                }
                else
                {
                    requestUnion = true;
                }

                continue;
            }

            if (line.StartsWith('@'))
            {
                continue;
            }

            current.Add(ParseField(line));
        }

        var fullName = string.IsNullOrEmpty(namespaceName)
            ? shortName
            : $"{namespaceName}.{shortName}";
        return new ParsedSource(
            fullName,
            namespaceName,
            shortName,
            dataTypeId,
            new ParsedStructure(requestUnion, requestFields),
            inResponse ? new ParsedStructure(responseUnion, responseFields) : null,
            constants,
            overrideSignature,
            source);
    }

    private static DsdlConstant ParseConstant(string line)
    {
        var assignment = FindAssignmentIndex(line);
        var declaration = line[..assignment].Trim();
        var expression = line[(assignment + 1)..].Trim();
        var tokens = WhitespaceRegex().Split(declaration);
        var index = tokens[0] is "saturated" or "truncated" ? 1 : 0;
        var typeName = tokens[index];
        var name = tokens.ElementAtOrDefault(index + 1)
            ?? throw new FormatException($"DSDL constant '{line}' is missing a name.");
        object value = typeName switch
        {
            "bool" => expression.Equals("true", StringComparison.OrdinalIgnoreCase) ||
                      expression == "1",
            _ when typeName.StartsWith("float", StringComparison.Ordinal) =>
                double.Parse(expression, NumberStyles.Float, CultureInfo.InvariantCulture),
            _ => ParseDsdlLong(expression)
        };
        return new DsdlConstant(name, typeName, value);
    }

    private static ParsedField ParseField(string line)
    {
        var tokens = WhitespaceRegex().Split(line);
        var index = 0;
        var castMode = DsdlCastMode.Saturated;
        if (tokens[index] is "saturated" or "truncated")
        {
            castMode = tokens[index++] == "truncated"
                ? DsdlCastMode.Truncated
                : DsdlCastMode.Saturated;
        }

        var typeToken = tokens[index++];
        var isVoid = typeToken.StartsWith("void", StringComparison.Ordinal);
        var name = isVoid ? string.Empty : tokens.ElementAtOrDefault(index)
            ?? throw new FormatException($"DSDL field '{line}' is missing a name.");
        int? fixedLength = null;
        int? maximumLength = null;
        var bracket = typeToken.IndexOf('[');
        if (bracket >= 0)
        {
            var array = typeToken[(bracket + 1)..typeToken.IndexOf(']', bracket)];
            typeToken = typeToken[..bracket];
            if (array.StartsWith("<=", StringComparison.Ordinal))
            {
                maximumLength = ParseDsdlInteger(array[2..]);
            }
            else if (array.StartsWith('<'))
            {
                maximumLength = ParseDsdlInteger(array[1..]) - 1;
            }
            else
            {
                fixedLength = ParseDsdlInteger(array);
            }
        }

        return new ParsedField(name, typeToken, castMode, fixedLength, maximumLength, isVoid);
    }

    private static DsdlStructure ResolveStructure(
        ParsedStructure structure,
        string namespaceName,
        IReadOnlyDictionary<string, ParsedSource> knownNames) =>
        new(
            structure.IsUnion,
            structure.Fields.Select(field =>
            {
                var typeName = field.TypeName;
                if (!IsPrimitive(typeName) && !typeName.Contains('.'))
                {
                    var candidate = string.IsNullOrEmpty(namespaceName)
                        ? typeName
                        : $"{namespaceName}.{typeName}";
                    if (knownNames.ContainsKey(candidate))
                    {
                        typeName = candidate;
                    }
                }

                return new DsdlField(
                    field.Name,
                    typeName,
                    field.CastMode,
                    field.FixedArrayLength,
                    field.MaximumArrayLength,
                    field.IsVoid);
            }).ToArray());

    private static string NormalizeSource(
        ParsedSource parsed,
        IReadOnlyDictionary<string, ParsedSource> knownNames)
    {
        var lines = new List<string> { parsed.FullName };
        foreach (var rawLine in parsed.Source.Replace("\r\n", "\n").Split('\n'))
        {
            var comment = rawLine.IndexOf('#');
            var line = (comment < 0 ? rawLine : rawLine[..comment]).Trim();
            if (line.Length == 0)
            {
                continue;
            }

            if (IsConstantDeclaration(line))
            {
                continue;
            }

            if (line is "---" or "@union")
            {
                lines.Add(line);
                continue;
            }

            if (line.StartsWith('@'))
            {
                continue;
            }

            lines.Add(NormalizeDeclaration(line, parsed.Namespace, knownNames));
        }

        return string.Join('\n', lines);
    }

    private static string NormalizeDeclaration(
        string line,
        string namespaceName,
        IReadOnlyDictionary<string, ParsedSource> knownNames)
    {
        var assignment = FindAssignmentIndex(line);
        var declaration = assignment < 0 ? line : line[..assignment].Trim();
        var expression = assignment < 0 ? null : line[(assignment + 1)..].Trim();
        var tokens = WhitespaceRegex().Split(declaration);
        var index = 0;
        var explicitCast = tokens[index] is "saturated" or "truncated";
        var cast = explicitCast ? tokens[index++] : "saturated";
        var rawType = tokens[index++];
        var name = tokens.ElementAtOrDefault(index);
        var normalizedType = NormalizeType(rawType, namespaceName, knownNames, out var primitive);
        var prefix = primitive && !normalizedType.StartsWith("void", StringComparison.Ordinal)
            ? $"{cast} "
            : string.Empty;
        var result = name is null
            ? $"{prefix}{normalizedType}"
            : $"{prefix}{normalizedType} {name}";
        if (expression is not null)
        {
            result += $" = {NormalizeConstant(expression, normalizedType)}";
        }

        return result;
    }

    private static string NormalizeType(
        string rawType,
        string namespaceName,
        IReadOnlyDictionary<string, ParsedSource> knownNames,
        out bool primitive)
    {
        var bracket = rawType.IndexOf('[');
        var scalar = bracket < 0 ? rawType : rawType[..bracket];
        var array = bracket < 0 ? string.Empty : rawType[bracket..];
        primitive = IsPrimitive(scalar);
        if (!primitive && !scalar.Contains('.'))
        {
            var candidate = string.IsNullOrEmpty(namespaceName)
                ? scalar
                : $"{namespaceName}.{scalar}";
            if (knownNames.ContainsKey(candidate))
            {
                scalar = candidate;
            }
        }

        if (array.StartsWith("[<", StringComparison.Ordinal) &&
            !array.StartsWith("[<=", StringComparison.Ordinal))
        {
            var exclusiveMaximum = ParseDsdlInteger(array[2..^1]);
            array = $"[<={exclusiveMaximum - 1}]";
        }

        return scalar + array;
    }

    private static string NormalizeConstant(string expression, string normalizedType)
    {
        expression = expression.Trim();
        if (expression.Equals("true", StringComparison.OrdinalIgnoreCase))
        {
            return "1";
        }

        if (expression.Equals("false", StringComparison.OrdinalIgnoreCase))
        {
            return "0";
        }

        if (expression.Length >= 3 && expression[0] == '\'' && expression[^1] == '\'')
        {
            var unescaped = Regex.Unescape(expression[1..^1]);
            return ((int)unescaped[0]).ToString(CultureInfo.InvariantCulture);
        }

        var unsignedExpression = expression.TrimStart('+', '-');
        var sign = expression.StartsWith('-') ? -1L : 1L;
        if (unsignedExpression.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            return (sign * Convert.ToInt64(unsignedExpression[2..], 16))
                .ToString(CultureInfo.InvariantCulture);
        }

        if (unsignedExpression.StartsWith("0b", StringComparison.OrdinalIgnoreCase))
        {
            return (sign * Convert.ToInt64(unsignedExpression[2..], 2))
                .ToString(CultureInfo.InvariantCulture);
        }

        if (normalizedType.StartsWith("float", StringComparison.Ordinal) &&
            double.TryParse(expression, NumberStyles.Float, CultureInfo.InvariantCulture, out var floating))
        {
            return floating.ToString("R", CultureInfo.InvariantCulture);
        }

        return expression.Replace("_", string.Empty, StringComparison.Ordinal);
    }

    private static ulong CalculateDataTypeSignature(
        DroneCanDataTypeDefinition definition,
        IReadOnlyDictionary<string, DroneCanDataTypeDefinition> definitions,
        ISet<string> calculating)
    {
        if (definition.OverrideSignature is { } overrideSignature)
        {
            return overrideSignature;
        }

        if (!calculating.Add(definition.FullName))
        {
            throw new FormatException($"Recursive DSDL dependency detected at '{definition.FullName}'.");
        }

        var signature = DroneCanSignature.Compute(Encoding.ASCII.GetBytes(definition.NormalizedDefinition));
        foreach (var field in EnumerateFields(definition).Where(x => !IsPrimitive(x.TypeName)))
        {
            if (!definitions.TryGetValue(field.TypeName, out var nested))
            {
                throw new FormatException(
                    $"DSDL type '{definition.FullName}' references missing type '{field.TypeName}'.");
            }

            var nestedSignature = CalculateDataTypeSignature(nested, definitions, calculating);
            signature = DroneCanSignature.Extend(signature, nestedSignature);
        }

        calculating.Remove(definition.FullName);
        return signature;
    }

    private static IEnumerable<DsdlField> EnumerateFields(DroneCanDataTypeDefinition definition) =>
        definition.RequestOrMessage.Fields.Concat(definition.Response?.Fields ?? []);

    private static bool IsPrimitive(string typeName) =>
        typeName == "bool" ||
        PrimitiveRegex().IsMatch(typeName);

    private static bool IsConstantDeclaration(string line)
        => FindAssignmentIndex(line) >= 0;

    private static int FindAssignmentIndex(string line)
    {
        for (var index = 0; index < line.Length; index++)
        {
            if (line[index] == '=' && (index == 0 || line[index - 1] != '<'))
            {
                return index;
            }
        }

        return -1;
    }

    private static int ParseDsdlInteger(string value) =>
        value.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? Convert.ToInt32(value[2..], 16)
            : int.Parse(value, NumberStyles.Integer, CultureInfo.InvariantCulture);

    private static long ParseDsdlLong(string value)
    {
        value = value.Replace("_", string.Empty, StringComparison.Ordinal).Trim();
        if (value.Length >= 3 && value[0] == '\'' && value[^1] == '\'')
        {
            return ParseCharacterLiteral(value[1..^1]);
        }

        var sign = value.StartsWith('-') ? -1L : 1L;
        var unsigned = value.TrimStart('+', '-');
        if (unsigned.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            return sign * Convert.ToInt64(unsigned[2..], 16);
        }

        if (unsigned.StartsWith("0b", StringComparison.OrdinalIgnoreCase))
        {
            return sign * Convert.ToInt64(unsigned[2..], 2);
        }

        return long.Parse(value, NumberStyles.Integer, CultureInfo.InvariantCulture);
    }

    private static ulong ParseDsdlUnsignedLong(string value)
    {
        value = value.Replace("_", string.Empty, StringComparison.Ordinal).Trim();
        return value.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? Convert.ToUInt64(value[2..], 16)
            : ulong.Parse(value, NumberStyles.Integer, CultureInfo.InvariantCulture);
    }

    private static long ParseCharacterLiteral(string value) =>
        value switch
        {
            "\\0" => '\0',
            "\\a" => '\a',
            "\\b" => '\b',
            "\\t" => '\t',
            "\\n" => '\n',
            "\\v" => '\v',
            "\\f" => '\f',
            "\\r" => '\r',
            "\\'" => '\'',
            "\\\"" => '"',
            "\\\\" => '\\',
            _ when value.Length == 1 => value[0],
            _ => throw new FormatException($"Unsupported DSDL character literal ''{value}''.")
        };

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    [GeneratedRegex(@"^(u?int|float|void)\d+$")]
    private static partial Regex PrimitiveRegex();
}

public static class DroneCanSignature
{
    private const ulong Mask = ulong.MaxValue;
    private const ulong Polynomial = 0x42F0E1EBA9EA3693;

    public static ulong Compute(ReadOnlySpan<byte> bytes) => ComputeInternal(Mask, bytes);

    public static ulong Extend(ulong current, ulong nested)
    {
        Span<byte> bytes = stackalloc byte[16];
        WriteLittleEndian(bytes[..8], nested);
        WriteLittleEndian(bytes[8..], current);
        return ComputeInternal(current ^ Mask, bytes);
    }

    private static ulong ComputeInternal(ulong initial, ReadOnlySpan<byte> bytes)
    {
        var crc = initial;
        foreach (var value in bytes)
        {
            crc ^= (ulong)value << 56;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & (1UL << 63)) != 0
                    ? (crc << 1) ^ Polynomial
                    : crc << 1;
            }
        }

        return crc ^ Mask;
    }

    private static void WriteLittleEndian(Span<byte> destination, ulong value)
    {
        for (var index = 0; index < 8; index++)
        {
            destination[index] = (byte)(value >> (index * 8));
        }
    }
}
