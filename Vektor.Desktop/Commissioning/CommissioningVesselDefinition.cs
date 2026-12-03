using Vektor.Desktop.Models;

namespace Vektor.Desktop.Commissioning;

public sealed class CommissioningVesselDefinition
{
    public int SchemaVersion { get; set; } = 1;
    public string Id { get; set; } = string.Empty;
    public PropulsionFamily PropulsionFamily { get; set; }
    public int Configuration { get; set; }
    public CommissioningVesselStrings Strings { get; set; } = new();
    public List<CommissioningConnectionDefinition> Connections { get; set; } = [];
    public List<CommissioningRouteDefinition> Routes { get; set; } = [];
    public List<CommissioningOptionalSectionDefinition> OptionalSections { get; set; } = [];
}

public sealed class CommissioningVesselStrings
{
    public CommissioningLocalizedText Name { get; set; } = new();
    public CommissioningLocalizedText Description { get; set; } = new();
}

public sealed class CommissioningLocalizedText
{
    public string En { get; set; } = string.Empty;
    public string De { get; set; } = string.Empty;

    public string Resolve(string language) =>
        language == "de" && !string.IsNullOrWhiteSpace(De) ? De : En;
}

public sealed class CommissioningRouteDefinition
{
    public string Source { get; set; } = string.Empty;
    public string Destination { get; set; } = string.Empty;
    public CommissioningLocalizedText Note { get; set; } = new();
}

public sealed class CommissioningConnectionDefinition
{
    public CommissioningLocalizedText Title { get; set; } = new();
    public CommissioningLocalizedText Detail { get; set; } = new();
}

public sealed class CommissioningOptionalSectionDefinition
{
    public string Condition { get; set; } = string.Empty;
    public List<CommissioningConnectionDefinition> Connections { get; set; } = [];
    public List<CommissioningRouteDefinition> Routes { get; set; } = [];
}
