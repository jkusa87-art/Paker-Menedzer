using System.Net.Http.Headers;
using Paker.Security;

namespace PakerMenedzer.Droid;

/// <summary>Read-only catalogue and release version metadata.</summary>


public static class Net
{
    public static readonly HttpClient Http = Create(false, TimeSpan.FromSeconds(20));
    private static readonly HttpClient NoRedirect = Create(false, TimeSpan.FromSeconds(20));

    private static HttpClient Create(bool redirects, TimeSpan timeout)
    {
        var c = new HttpClient(new HttpClientHandler { AllowAutoRedirect = redirects }) { Timeout = timeout };
        c.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("PakerMenedzer-Android", InstalledApps.OwnVersionString));
        return c;
    }

    public static async Task<string> GetCatalogAsync(string url, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true };
        using var response = await NoRedirect.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        return await ReleaseIntegrity.ReadJsonAsync(response, ct);
    }

    public static Version? ParseVersion(string? s) => ReleaseIntegrity.ParseVersion(s);

    /// <summary>Najnowsze wydanie z github.com/{repo}/releases/latest (przekierowanie na …/tag/vX.Y.Z) – bez API i bez limitów.</summary>
    public static async Task<(Version? version, string? tag)> LatestAsync(string repo, CancellationToken ct = default)
    {
        try
        {
            if (!ReleaseIntegrity.IsRepo(repo)) return (null, null);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            using var req = new HttpRequestMessage(HttpMethod.Head, $"https://github.com/{repo}/releases/latest");
            req.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true };
            using var resp = await NoRedirect.SendAsync(req, timeout.Token);
            var tag = ReleaseIntegrity.LatestTag(repo, resp.StatusCode, resp.Headers.Location);
            return (ParseVersion(tag), tag);
        }
        catch { return (null, null); }
    }

}
