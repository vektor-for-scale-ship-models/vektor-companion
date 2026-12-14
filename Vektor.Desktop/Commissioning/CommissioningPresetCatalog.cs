using System.Text.Json;
using Vektor.Desktop.Models;

namespace Vektor.Desktop.Commissioning;

public static class CommissioningPresetCatalog
{
    public const int RouteCapacity = 32;

    private const string ResourcePrefix = "Vektor.Desktop.Commissioning.Vessels.";
    private static readonly HashSet<string> KnownOptionalConditions = new(StringComparer.OrdinalIgnoreCase)
    {
        "aftBowThrusterInstalled"
    };

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static IReadOnlyList<CommissioningVesselDefinition> LoadAll()
    {
        var assembly = typeof(CommissioningPresetCatalog).Assembly;
        var resources = assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(ResourcePrefix, StringComparison.Ordinal)
                           && name.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        if (resources.Length == 0)
            throw new InvalidOperationException("No embedded commissioning vessel definitions were found.");

        var definitions = new List<CommissioningVesselDefinition>(resources.Length);
        foreach (var resource in resources)
        {
            using var stream = assembly.GetManifestResourceStream(resource)
                ?? throw new InvalidOperationException($"Unable to open commissioning resource '{resource}'.");

            CommissioningVesselDefinition? definition;
            try
            {
                definition = JsonSerializer.Deserialize<CommissioningVesselDefinition>(stream, JsonOptions);
            }
            catch (JsonException ex)
            {
                throw new InvalidOperationException($"Invalid commissioning JSON in '{ShortName(resource)}': {ex.Message}", ex);
            }

            if (definition is null)
                throw new InvalidOperationException($"Commissioning definition '{ShortName(resource)}' is empty.");

            ValidateDefinition(definition, ShortName(resource));
            definitions.Add(definition);
        }

        ValidateCatalog(definitions);
        return definitions.OrderBy(definition => definition.PropulsionFamily)
            .ThenBy(definition => definition.Configuration).ToArray();
    }

    private static void ValidateCatalog(IReadOnlyCollection<CommissioningVesselDefinition> definitions)
    {
        var duplicateId = definitions
            .GroupBy(definition => definition.Id, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicateId is not null)
            throw new InvalidOperationException($"Duplicate commissioning vessel id '{duplicateId.Key}'.");

        var duplicateConfiguration = definitions
            .GroupBy(definition => (definition.PropulsionFamily, definition.Configuration))
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicateConfiguration is not null)
            throw new InvalidOperationException($"Duplicate commissioning vessel configuration '{duplicateConfiguration.Key}'.");

        var expectedIds = new[] { "aft", "vwt", "ferry", "azi-aft", "omni-plus" };
        var missing = expectedIds
            .Where(id => definitions.All(definition => !string.Equals(definition.Id, id, StringComparison.OrdinalIgnoreCase)))
            .ToArray();
        if (missing.Length > 0)
            throw new InvalidOperationException($"Missing commissioning vessel definition(s): {string.Join(", ", missing)}.");

        var unsupported = definitions
            .Where(definition => !expectedIds.Contains(definition.Id, StringComparer.OrdinalIgnoreCase))
            .Select(definition => definition.Id)
            .ToArray();
        if (unsupported.Length > 0)
            throw new InvalidOperationException($"Unsupported commissioning vessel definition(s): {string.Join(", ", unsupported)}.");
    }

    private static void ValidateDefinition(CommissioningVesselDefinition definition, string source)
    {
        if (definition.SchemaVersion != 1)
            throw new InvalidOperationException($"Commissioning definition '{source}' uses unsupported schemaVersion {definition.SchemaVersion}.");
        if (string.IsNullOrWhiteSpace(definition.Id))
            throw new InvalidOperationException($"Commissioning definition '{source}' is missing id.");
        var valid = definition.PropulsionFamily switch
        {
            PropulsionFamily.Vsp => definition.Configuration is >= 1 and <= 3,
            PropulsionFamily.Azi or PropulsionFamily.Omni => definition.Configuration == 1,
            _ => false
        };
        if (!valid)
            throw new InvalidOperationException($"Commissioning definition '{source}' has an unsupported propulsion layout.");

        if (definition.Strings is null)
            throw new InvalidOperationException($"Commissioning definition '{source}' is missing strings.");
        if (definition.Connections is null)
            throw new InvalidOperationException($"Commissioning definition '{source}' is missing connections.");
        if (definition.Routes is null)
            throw new InvalidOperationException($"Commissioning definition '{source}' is missing routes.");
        if (definition.OptionalSections is null)
            throw new InvalidOperationException($"Commissioning definition '{source}' is missing optionalSections.");

        ValidateText(definition.Strings.Name, source, "strings.name");
        ValidateText(definition.Strings.Description, source, "strings.description");
        ValidateConnections(definition.Connections, source, "connections");
        ValidateRoutes(definition.Routes, source, "routes");

        var maximumRouteCount = definition.Routes.Count;
        var allDestinations = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        AddDestinations(definition.Routes, allDestinations, source, "routes");

        foreach (var section in definition.OptionalSections)
        {
            if (string.IsNullOrWhiteSpace(section.Condition))
                throw new InvalidOperationException($"Commissioning definition '{source}' has an optional section without a condition.");
            if (!KnownOptionalConditions.Contains(section.Condition))
                throw new InvalidOperationException($"Commissioning definition '{source}' uses unknown optional condition '{section.Condition}'.");

            if (section.Connections is null)
                throw new InvalidOperationException($"Commissioning definition '{source}' is missing connections for optional section '{section.Condition}'.");
            if (section.Routes is null)
                throw new InvalidOperationException($"Commissioning definition '{source}' is missing routes for optional section '{section.Condition}'.");

            ValidateConnections(section.Connections, source, $"optionalSections[{section.Condition}].connections");
            ValidateRoutes(section.Routes, source, $"optionalSections[{section.Condition}].routes");
            AddDestinations(section.Routes, allDestinations, source, $"optionalSections[{section.Condition}].routes");
            maximumRouteCount += section.Routes.Count;
        }

        if (maximumRouteCount > RouteCapacity)
            throw new InvalidOperationException($"Commissioning definition '{source}' can produce {maximumRouteCount} routes, exceeding the {RouteCapacity}-route capacity.");
    }

    private static void AddDestinations(
        IEnumerable<CommissioningRouteDefinition> routes,
        ISet<string> destinations,
        string source,
        string path)
    {
        foreach (var route in routes)
        {
            if (!destinations.Add(route.Destination))
                throw new InvalidOperationException($"Commissioning definition '{source}' routes more than once to destination '{route.Destination}' across active sections ({path}).");
        }
    }

    private static void ValidateConnections(IEnumerable<CommissioningConnectionDefinition> connections, string source, string path)
    {
        var index = 0;
        foreach (var connection in connections)
        {
            ValidateText(connection.Title, source, $"{path}[{index}].title");
            ValidateText(connection.Detail, source, $"{path}[{index}].detail");
            index++;
        }
    }

    private static void ValidateRoutes(IEnumerable<CommissioningRouteDefinition> routes, string source, string path)
    {
        var destinationSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var index = 0;
        foreach (var route in routes)
        {
            if (string.IsNullOrWhiteSpace(route.Source))
                throw new InvalidOperationException($"Commissioning definition '{source}' is missing {path}[{index}].source.");
            if (string.IsNullOrWhiteSpace(route.Destination))
                throw new InvalidOperationException($"Commissioning definition '{source}' is missing {path}[{index}].destination.");
            ValidateText(route.Note, source, $"{path}[{index}].note");

            if (!destinationSet.Add(route.Destination))
                throw new InvalidOperationException($"Commissioning definition '{source}' routes more than once to destination '{route.Destination}' in {path}.");
            index++;
        }
    }

    private static void ValidateText(CommissioningLocalizedText? text, string source, string path)
    {
        if (text is null)
            throw new InvalidOperationException($"Commissioning definition '{source}' is missing {path}.");
        if (string.IsNullOrWhiteSpace(text.En))
            throw new InvalidOperationException($"Commissioning definition '{source}' is missing {path}.en.");
        if (string.IsNullOrWhiteSpace(text.De))
            throw new InvalidOperationException($"Commissioning definition '{source}' is missing {path}.de.");
    }

    private static string ShortName(string resource) => resource[ResourcePrefix.Length..];
}
