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

    public static Version? ParseVersion(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        s = s.Trim().TrimStart('v', 'V').Split('+', '-', ' ')[0];
        if (!Version.TryParse(s, out var v)) return null;
        return new Version(v.Major, v.Minor, Math.Max(0, v.Build));
    }

    /// <summary>Najnowsze wydanie z github.com/{repo}/releases/latest (przekierowanie na …/tag/vX.Y.Z) – bez API i bez limitów.</summary>
    public static async Task<(Version? version, string? tag)> LatestAsync(string repo, CancellationToken ct = default)
    {
        try
        {
            if (!ReleaseIntegrity.IsRepo(repo)) return (null, null);
            using var req = new HttpRequestMessage(HttpMethod.Head, $"https://github.com/{repo}/releases/latest");
            using var resp = await NoRedirect.SendAsync(req, ct);
            var loc = resp.Headers.Location?.ToString() ?? "";
            var i = loc.LastIndexOf("/tag/", StringComparison.Ordinal);
            if (i < 0) return (null, null);
            var tag = Uri.UnescapeDataString(loc[(i + 5)..]);
            return ReleaseIntegrity.IsTag(tag) ? (ParseVersion(tag), tag) : (null, null);
        }
        catch { return (null, null); }
    }

    /// <summary>Czy plik .apk jest już dołączony do wydania (wydanie bywa widoczne kilka minut przed plikami).
    /// Przy nieznanej nazwie pliku albo błędzie sieci zwraca true – wtedy decyduje dopiero pobieranie.</summary>
    public static async Task<bool> AssetReadyAsync(string repo, string tag, string? asset, CancellationToken ct = default)
    {
        if (!ReleaseIntegrity.IsRepo(repo) || !ReleaseIntegrity.IsTag(tag)) return false;
        if (string.IsNullOrEmpty(asset)) return true;
        if (!ReleaseIntegrity.IsAssetName(asset, ".apk")) return false;
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Head, $"https://github.com/{repo}/releases/download/{Uri.EscapeDataString(tag)}/{Uri.EscapeDataString(asset)}");
            using var resp = await NoRedirect.SendAsync(req, ct);
            return (int)resp.StatusCode is >= 200 and < 400;
        }
        catch { return true; }
    }

    /// <summary>Szuka pliku .apk w najnowszym wydaniu (API GitHuba; wywoływane dopiero przy instalacji).</summary>
    public static async Task<ReleaseIntegrity.Asset?> FindApkAsync(string repo, string? asset, CancellationToken ct = default, string? expectedTag = null)
    {
        if (!ReleaseIntegrity.IsRepo(repo) || (expectedTag != null && !ReleaseIntegrity.IsTag(expectedTag)) || (!string.IsNullOrEmpty(asset) && !ReleaseIntegrity.IsAssetName(asset, ".apk")))
            throw new InvalidDataException("Invalid repository or APK name.");
        var endpoint = expectedTag == null ? "latest" : "tags/" + Uri.EscapeDataString(expectedTag);
        using var req = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{repo}/releases/{endpoint}");
        req.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var resp = await NoRedirect.SendAsync(req, ct);
        if (resp.StatusCode == System.Net.HttpStatusCode.NotFound) return null;
        resp.EnsureSuccessStatusCode();
        return ReleaseIntegrity.ReadAsset(await resp.Content.ReadAsStringAsync(ct), repo, expectedTag,
            string.IsNullOrEmpty(asset) ? null : asset, ".apk");
    }

    public static Task DownloadAsync(ReleaseIntegrity.Asset asset, string path, IProgress<int>? progress, CancellationToken ct) =>
        ReleaseIntegrity.DownloadAsync(NoRedirect, asset, path, new Progress<double>(p => progress?.Report((int)(p * 100))), ct);
}
