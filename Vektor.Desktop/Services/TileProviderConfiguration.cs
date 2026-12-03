namespace Vektor.Desktop.Services;

public sealed record TileProviderConfiguration(
    string Id,
    string DisplayName,
    string UrlTemplate,
    string Attribution,
    bool AllowsOfflineDownloads,
    int MaxZoom = 19,
    bool IsImported = false)
{
    public static TileProviderConfiguration OpenStreetMap { get; } = new(
        "osm-standard", "OpenStreetMap", "https://tile.openstreetmap.org/{z}/{x}/{y}.png",
        "© OpenStreetMap contributors", false);

    public static TileProviderConfiguration? CreateApproved(string urlTemplate, string attribution)
    {
        if (!Uri.TryCreate(urlTemplate.Replace("{z}", "0").Replace("{x}", "0").Replace("{y}", "0"),
                UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http")) return null;
        if (!urlTemplate.Contains("{z}") || !urlTemplate.Contains("{x}") || !urlTemplate.Contains("{y}")) return null;
        var id = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(urlTemplate + "\n" + attribution.Trim()))).ToLowerInvariant()[..16];
        return new TileProviderConfiguration("approved-" + id, "Configured tile source", urlTemplate,
            attribution.Trim(), true);
    }
}
