using System.Reflection;

namespace Vektor.DroneCan;

internal static class EmbeddedProtocolModule
{
    public static IReadOnlyDictionary<string, string> ReadAll(string prefix)
    {
        var assembly = typeof(EmbeddedProtocolModule).Assembly;
        var sources = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var resourceName in assembly.GetManifestResourceNames()
                     .Where(x => x.StartsWith(prefix, StringComparison.Ordinal)))
        {
            using var stream = assembly.GetManifestResourceStream(resourceName)
                ?? throw new InvalidDataException($"Embedded protocol resource is missing: {resourceName}");
            using var reader = new StreamReader(stream);
            sources[resourceName[prefix.Length..].Replace('\\', '/')] = reader.ReadToEnd();
        }

        return sources;
    }
}
