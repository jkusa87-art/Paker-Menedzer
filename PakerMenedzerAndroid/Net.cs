using System.Net.Http.Headers;
using System.Text.Json.Nodes;

namespace PakerMenedzer.Droid;

/// <summary>Plik .apk z najnowszego wydania.</summary>
public sealed record ApkInfo(string Url, long Size, string? Sha256, string Tag);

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
            using var req = new HttpRequestMessage(HttpMethod.Head, $"https://github.com/{repo}/releases/latest");
            using var resp = await NoRedirect.SendAsync(req, ct);
            var loc = resp.Headers.Location?.ToString() ?? "";
            var i = loc.LastIndexOf("/tag/", StringComparison.Ordinal);
            if (i < 0) return (null, null);
            var tag = Uri.UnescapeDataString(loc[(i + 5)..]);
            return (ParseVersion(tag), tag);
        }
        catch { return (null, null); }
    }

    /// <summary>Czy plik .apk jest już dołączony do wydania (wydanie bywa widoczne kilka minut przed plikami).
    /// Przy nieznanej nazwie pliku albo błędzie sieci zwraca true – wtedy decyduje dopiero pobieranie.</summary>
    public static async Task<bool> AssetReadyAsync(string repo, string tag, string? asset, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(asset)) return true;
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Head, $"https://github.com/{repo}/releases/download/{Uri.EscapeDataString(tag)}/{Uri.EscapeDataString(asset)}");
            using var resp = await NoRedirect.SendAsync(req, ct);
            return (int)resp.StatusCode is >= 200 and < 400;
        }
        catch { return true; }
    }

    /// <summary>Szuka pliku .apk w najnowszym wydaniu (API GitHuba; wywoływane dopiero przy instalacji).</summary>
    public static async Task<ApkInfo?> FindApkAsync(string repo, string? asset, CancellationToken ct = default)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{repo}/releases/latest");
        req.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var resp = await Http.SendAsync(req, ct);
        if (!resp.IsSuccessStatusCode) return null;
        var root = JsonNode.Parse(await resp.Content.ReadAsStringAsync(ct))!;
        var assets = root["assets"]?.AsArray() ?? new JsonArray();
        JsonNode? apk = null;
        if (!string.IsNullOrEmpty(asset)) apk = assets.FirstOrDefault(a => (string?)a?["name"] == asset);
        apk ??= assets.FirstOrDefault(a => ((string?)a?["name"] ?? "").EndsWith(".apk", StringComparison.OrdinalIgnoreCase));
        if (apk == null) return null;
        string? sha = null, d = (string?)apk["digest"];
        if (d != null && d.StartsWith("sha256:")) sha = d[7..];
        return new ApkInfo((string)apk["browser_download_url"]!, (long?)apk["size"] ?? 0, sha, (string?)root["tag_name"] ?? "");
    }

    public static async Task DownloadAsync(string url, string path, long sizeHint, IProgress<int>? progress, CancellationToken ct)
    {
        using var resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        resp.EnsureSuccessStatusCode();
        var total = resp.Content.Headers.ContentLength ?? sizeHint;
        await using var src = await resp.Content.ReadAsStreamAsync(ct);
        await using var dst = File.Create(path);
        var buf = new byte[1 << 16];
        long done = 0; int n, last = -1;
        while ((n = await src.ReadAsync(buf, ct)) > 0)
        {
            await dst.WriteAsync(buf.AsMemory(0, n), ct);
            done += n;
            if (total > 0)
            {
                var pct = (int)(done * 100 / total);
                if (pct != last) { last = pct; progress?.Report(pct); }
            }
        }
    }
}
