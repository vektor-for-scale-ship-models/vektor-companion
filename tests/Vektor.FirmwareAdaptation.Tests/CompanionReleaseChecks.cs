using System.Net;
using Vektor.Desktop.Services;

internal static class CompanionReleaseChecks
{
    internal static async Task<int> RunAsync()
    {
        var checks = 0;
        void Check(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
            checks++;
        }

        foreach (var (candidate, installed, expected) in new[]
        {
            ("v0.6.2", "0.6.1", true), ("v0.10.0", "0.9.9", true),
            ("v1.0.0", "0.99.99", true), ("v0.6.1", "0.6.1", false),
            ("v0.6.0", "0.6.1", false), ("v0.6.1", "0.6.1+abc123", false),
            ("v0.6.1", "0.6.1-rc.1", true), ("v0.6.2-rc.1", "0.6.1", false),
            ("nightly", "0.6.1", false), ("v0.6.2", "unknown", false),
            ("v00.6.2", "0.6.1", false)
        })
            Check(CompanionReleaseChecker.IsNewerStableVersion(candidate, installed) == expected,
                $"Incorrect release comparison: {candidate} vs {installed}");

        foreach (var (status, json, expected) in new[]
        {
            (HttpStatusCode.OK, "{\"tag_name\":\"v0.6.2\",\"draft\":false,\"prerelease\":false}", true),
            (HttpStatusCode.OK, "{\"tag_name\":\"v0.6.1\",\"draft\":false,\"prerelease\":false}", false),
            (HttpStatusCode.OK, "{\"tag_name\":\"v0.6.2\",\"draft\":true,\"prerelease\":false}", false),
            (HttpStatusCode.OK, "{\"tag_name\":\"v0.6.2\",\"draft\":false,\"prerelease\":true}", false),
            (HttpStatusCode.OK, "{\"tag_name\":42,\"draft\":false,\"prerelease\":false}", false),
            (HttpStatusCode.OK, "{}", false), (HttpStatusCode.OK, "[]", false),
            (HttpStatusCode.OK, "invalid JSON", false),
            (HttpStatusCode.NotFound, "", false), (HttpStatusCode.Forbidden, "", false),
            (HttpStatusCode.TooManyRequests, "", false)
        })
        {
            using var client = new HttpClient(new StubHandler((request, _) =>
            {
                Check(request.RequestUri!.AbsoluteUri.EndsWith("/vektor-companion/releases/latest"), "Wrong release endpoint");
                Check(request.Headers.UserAgent.ToString() == "Vektor-Companion", "Missing GitHub User-Agent");
                return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(json) });
            }));
            var result = await CompanionReleaseChecker.CheckAsync(client, "0.6.1");
            Check((result is not null) == expected, "Incorrect GitHub response handling");
            if (result is not null)
                Check(result.Version == "0.6.2" && result.Url.AbsoluteUri ==
                    "https://github.com/vektor-for-scale-ship-models/vektor-companion/releases/tag/v0.6.2", "Incorrect release destination");
        }

        using var offline = new HttpClient(new StubHandler((_, _) => throw new HttpRequestException("Offline")));
        Check(await CompanionReleaseChecker.CheckAsync(offline, "0.6.1") is null, "Offline check must stay quiet");
        using var timedOut = new HttpClient(new StubHandler((_, _) => throw new TaskCanceledException("Timed out")));
        Check(await CompanionReleaseChecker.CheckAsync(timedOut, "0.6.1") is null, "Timeout must stay quiet");
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        Check(await CompanionReleaseChecker.CheckAsync(offline, "0.6.1", cancelled.Token) is null, "Shutdown must cancel quietly");
        return checks;
    }

    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            send(request, cancellationToken);
    }
}
