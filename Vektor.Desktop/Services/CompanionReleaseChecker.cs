using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Vektor.Desktop.Services;

internal sealed record CompanionRelease(string Version, Uri Url);

internal static class CompanionReleaseChecker
{
    private const string Repository = "vektor-for-scale-ship-models/vektor-companion";
    private static readonly Regex VersionPattern = new(
        @"^v?(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)(-[0-9A-Za-z.-]+)?(\+[0-9A-Za-z.-]+)?$",
        RegexOptions.CultureInvariant);

    // One unauthenticated request per launch; failures must not interrupt vessel setup.
    internal static async Task<CompanionRelease?> CheckAsync(HttpClient client, string installedVersion,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            using var request = new HttpRequestMessage(HttpMethod.Get,
                $"https://api.github.com/repos/{Repository}/releases/latest");
            request.Headers.Accept.ParseAdd("application/vnd.github+json");
            if (!OperatingSystem.IsBrowser()) request.Headers.UserAgent.ParseAdd("Vektor-Companion");
            using var response = await client.SendAsync(request, timeout.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return null;
            using var stream = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
            using var json = await JsonDocument.ParseAsync(stream, cancellationToken: timeout.Token).ConfigureAwait(false);
            var release = json.RootElement;
            if (release.ValueKind != JsonValueKind.Object ||
                !release.TryGetProperty("draft", out var draft) || draft.ValueKind != JsonValueKind.False ||
                !release.TryGetProperty("prerelease", out var prerelease) || prerelease.ValueKind != JsonValueKind.False ||
                !release.TryGetProperty("tag_name", out var tag) || tag.ValueKind != JsonValueKind.String)
                return null;

            var tagName = tag.GetString()!;
            if (!IsNewerStableVersion(tagName, installedVersion)) return null;
            // Construct the destination locally so remote JSON cannot redirect the release action.
            return new CompanionRelease(tagName.TrimStart('v'),
                new Uri($"https://github.com/{Repository}/releases/tag/{Uri.EscapeDataString(tagName)}"));
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException or JsonException or IOException)
        {
            return null;
        }
    }

    internal static bool IsNewerStableVersion(string candidate, string installed)
    {
        var next = VersionPattern.Match(candidate);
        var current = VersionPattern.Match(installed);
        if (!next.Success || !current.Success || next.Groups[4].Success) return false;
        for (var index = 1; index <= 3; index++)
        {
            if (!int.TryParse(next.Groups[index].Value, out var nextPart) ||
                !int.TryParse(current.Groups[index].Value, out var currentPart)) return false;
            if (nextPart != currentPart) return nextPart > currentPart;
        }
        return current.Groups[4].Success;
    }
}
