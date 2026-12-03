namespace Vektor.Desktop.Models;

public static class RouteEndpointRules
{
    public static bool IsSameComponent(string source, string destination)
    {
        // Sequencer trigger feedback is explicitly sampled for the next control cycle.
        if (destination.StartsWith("SEQ", StringComparison.Ordinal) && destination.EndsWith(".TRIGGER", StringComparison.Ordinal)) return false;
        var sourceSeparator = source.IndexOf('.');
        var destinationSeparator = destination.IndexOf('.');

        return sourceSeparator > 0
            && destinationSeparator > 0
            && source.AsSpan(0, sourceSeparator).Equals(
                destination.AsSpan(0, destinationSeparator), StringComparison.OrdinalIgnoreCase);
    }
}
