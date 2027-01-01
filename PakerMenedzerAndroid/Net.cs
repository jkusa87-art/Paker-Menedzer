using System.Net.Http.Headers;
using Paker.Security;

namespace PakerMenedzer.Droid;

/// <summary>Plik .apk z najnowszego wydania.</summary>


public static class Net
{
    public static readonly HttpClient Http = Create(true, TimeSpan.FromMinutes(30));
    private static readonly HttpClient NoRedirect = Create(false, TimeSpan.FromSeconds(20));

    private static HttpClient Create(bool redirects, TimeSpan timeout)
    {
        var c = new HttpClient(new HttpClientHandler { AllowAutoRedirect = redirects }) { Timeout = timeout };
        c.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("PakerMenedzer-Android", Installer.OwnVersionString));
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
    public static Version InstalledAppVersion(string? name, long code) => ReleaseIntegrity.InstalledAppVersion(name, code);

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

    /// <summary>Czy plik .apk jest już dołączony do wydania (wydanie bywa widoczne kilka minut przed plikami).
    /// Przy braku nazwy sprawdza metadane; błąd sieci nie oznacza dostępności.</summary>
    public static async Task<bool> AssetReadyAsync(string repo, string tag, string? asset, CancellationToken ct = default)
    {
        if (!ReleaseIntegrity.IsRepo(repo) || !ReleaseIntegrity.IsTag(tag)) return false;
        if (string.IsNullOrEmpty(asset)) { try { return await FindApkAsync(repo, null, ct, tag) != null; } catch { return false; } }
        if (!ReleaseIntegrity.IsAssetTemplate(asset, ".apk")) return false;
        asset = ReleaseIntegrity.ResolveAsset(asset, tag, ".apk");
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            using var req = new HttpRequestMessage(HttpMethod.Head, $"https://github.com/{repo}/releases/download/{Uri.EscapeDataString(tag)}/{Uri.EscapeDataString(asset)}");
            using var resp = await NoRedirect.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            return ReleaseIntegrity.IsReadyResponse(req.RequestUri!, resp.StatusCode, resp.Headers.Location);
        }
        catch { return false; }
    }

    // Only the explicit beta screen calls this. No latest-tag/index fallback.
    public static async Task<ReleaseIntegrity.Asset> SecurityBetaAsync(CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, SecurityAndroidBeta.MetadataUrl);
        req.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true };
        using var response = await NoRedirect.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
        return SecurityAndroidBeta.ReadAsset(await ReleaseIntegrity.ReadJsonAsync(response, ct));
    }

    private static readonly AndroidReleases Releases = new(NoRedirect);

    // Poza wątkiem okna: zamknięcie niedoczytanego połączenia to dla Androida ruch w sieci,
    // a w wątku okna kończy się to wyjątkiem NetworkOnMainThreadException.
    public static Task<ReleaseIntegrity.Asset?> FindApkAsync(string repo, string? asset, CancellationToken ct = default, string? expectedTag = null) =>
        Task.Run(() => Releases.FindAsync(repo, asset, ct, expectedTag), ct);

    public static Task DownloadAsync(ReleaseIntegrity.Asset asset, string path, IProgress<int>? progress, CancellationToken ct) =>
        Task.Run(() => ReleaseIntegrity.DownloadAsync(NoRedirect, asset, path, new Progress<double>(p => progress?.Report((int)(p * 100))), ct), ct);
}
