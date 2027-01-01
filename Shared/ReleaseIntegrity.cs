using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Paker.Security;

/// <summary>Fixed, trusted catalogue endpoints in priority order, without redirects.</summary>
public static class DistributionEndpoints
{
    public const string Catalog = "https://pakersoft.com/apps.json";
    public const string CatalogMirror = "https://raw.githubusercontent.com/jkusa87-art/jkusa87-art.github.io/main/apps.json";
    public const string LegacyCatalog = "https://jkusa87-art.github.io/apps.json";

    public static IReadOnlyList<string> CatalogSources { get; } =
        Array.AsReadOnly(new[] { Catalog, CatalogMirror, LegacyCatalog });
}

/// <summary>Validation and download of exact GitHub release assets. No dependency on UI/OS.</summary>
public static class ReleaseIntegrity
{
    private const long MaxAssetSize = 4L * 1024 * 1024 * 1024;
    private static readonly Regex RepoName = new(@"^jkusa87-art/[a-zA-Z0-9][a-zA-Z0-9_.-]{0,99}$", RegexOptions.CultureInvariant);
    private static readonly Regex TagName = new(@"^[vV]?[0-9]+\.[0-9]+(?:\.[0-9]+){0,2}$", RegexOptions.CultureInvariant);
    private static readonly Regex FileName = new(@"^[a-zA-Z0-9][a-zA-Z0-9_.-]{0,199}$", RegexOptions.CultureInvariant);
    private static readonly Regex Hash = new(@"^sha256:[0-9a-fA-F]{64}$", RegexOptions.CultureInvariant);
    private static readonly Regex Identifier = new(@"^[a-zA-Z0-9][a-zA-Z0-9_-]{0,99}$", RegexOptions.CultureInvariant);
    private static readonly Regex ExeName = new(@"^[\p{L}\p{N}][\p{L}\p{N} ._-]{0,199}\.exe$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    public sealed record Asset(Uri Url, string Name, long Size, string Sha256, string Tag);

    private static bool Whole(Regex regex, string? value) =>
        value is not null && regex.Match(value) is { Success: true } m && m.Length == value.Length;

    public static bool IsRepo(string? repo) => Whole(RepoName, repo);
    public static bool IsTag(string? tag) => Whole(TagName, tag);
    public static bool IsId(string? id) => Whole(Identifier, id);
    private static bool IsReservedName(string name)
    {
        var stem = name.Split('.')[0].TrimEnd(' ').ToUpperInvariant();
        return stem is "CON" or "PRN" or "AUX" or "NUL" ||
            (stem.Length == 4 && (stem.StartsWith("COM", StringComparison.Ordinal) || stem.StartsWith("LPT", StringComparison.Ordinal))
            && stem[3] is >= '1' and <= '9');
    }
    public static bool IsExeName(string? name) => Whole(ExeName, name) && !IsReservedName(name!);
    public static bool IsAssetName(string? name, string extension) =>
        Whole(FileName, name) && name!.EndsWith(extension, StringComparison.OrdinalIgnoreCase) && !IsReservedName(name);
    // Versioned asset templates are resolved only against a validated stable tag.
    public static bool IsAssetTemplate(string? name, string extension) =>
        name != null && IsAssetName(name.Replace("{version}", "1.0.0"), extension);
    public static string ResolveAsset(string name, string tag, string extension)
    {
        if (!IsTag(tag) || !IsAssetTemplate(name, extension))
            throw new InvalidDataException("Invalid asset template or tag.");
        var resolved = name.Replace("{version}", tag.TrimStart('v', 'V'));
        if (!IsAssetName(resolved, extension)) throw new InvalidDataException("Invalid resolved asset name.");
        return resolved;
    }
    public static bool IsAndroidPackage(string? repo, string? package) =>
        IsRepo(repo) && package != null &&
        (package.StartsWith("io.github.jkusa87art.", StringComparison.Ordinal)
         || package.StartsWith("pl.paker.", StringComparison.Ordinal)
         || (string.Equals(repo, "jkusa87-art/termo-s0-40", StringComparison.OrdinalIgnoreCase)
             && package == "pl.termo.s040"));

    public static bool IsHttps(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var u) &&
        u.Scheme == Uri.UriSchemeHttps && u.UserInfo.Length == 0 && u.IsDefaultPort;

    public static Version? ParseVersion(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var clean = value.Trim().TrimStart('v', 'V').Split('+', '-', ' ')[0];
        if (!Version.TryParse(clean, out var v)) return null;
        return v.Revision > 0 ? new Version(v.Major, v.Minor, Math.Max(0, v.Build), v.Revision) : new Version(v.Major, v.Minor, Math.Max(0, v.Build));
    }

    /// <summary>Wersja programu zainstalowanego na Androidzie. Pierwsze wydania (np. Office do 0.65) miały domyślny numer „1.0” z kodem 1,
    /// większy niż prawdziwy numer nowszych wydań. Taki numer znaczy „nieznana, stara wersja” (0.0.0), żeby pojawiła się aktualizacja.</summary>
    public static Version InstalledAppVersion(string? name, long code) =>
        code <= 1 && name?.Trim() == "1.0" ? new Version(0, 0, 0) : ParseVersion(name) ?? new Version(0, 0, 0);

    private static bool IsRedirect(HttpStatusCode code) => (int)code is 301 or 302 or 303 or 307 or 308;
    private static bool IsDownloadHost(Uri url) => IsHttps(url.AbsoluteUri) &&
        url.Host is ("github.com" or "release-assets.githubusercontent.com" or "objects.githubusercontent.com");

    public static string? LatestTag(string repo, HttpStatusCode status, Uri? location)
    {
        if (!IsRepo(repo) || !IsRedirect(status) || location == null) return null;
        var url = location.IsAbsoluteUri ? location : new Uri(new Uri("https://github.com/" + repo + "/releases/latest"), location);
        var prefix = "/" + repo + "/releases/tag/";
        if (!IsHttps(url.AbsoluteUri) || url.Host != "github.com" ||
            !url.AbsolutePath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || url.Query.Length != 0 || url.Fragment.Length != 0) return null;
        var tag = Uri.UnescapeDataString(url.AbsolutePath[prefix.Length..]);
        return IsTag(tag) ? tag : null;
    }

    public static bool IsReadyResponse(Uri request, HttpStatusCode status, Uri? location)
    {
        if ((int)status is >= 200 and < 300) return true;
        if (!IsRedirect(status) || location == null) return false;
        var url = location.IsAbsoluteUri ? location : new Uri(request, location);
        return IsDownloadHost(url) && url.Host != "github.com";
    }

    // Metadata and icons must not allocate arbitrarily large responses.
    public static async Task<byte[]> ReadBoundedAsync(HttpContent content, int maximumBytes, CancellationToken ct)
    {
        if (content.Headers.ContentLength > maximumBytes) throw new InvalidDataException("Response too large.");
        await using var input = await content.ReadAsStreamAsync(ct);
        using var output = new MemoryStream();
        var buffer = new byte[16384];
        int n;
        while ((n = await input.ReadAsync(buffer.AsMemory(), ct)) != 0)
        {
            if (output.Length + n > maximumBytes) throw new InvalidDataException("Response too large.");
            await output.WriteAsync(buffer.AsMemory(0, n), ct);
        }
        return output.ToArray();
    }

    public static async Task<string> ReadJsonAsync(HttpResponseMessage response, CancellationToken ct)
    {
        response.EnsureSuccessStatusCode();
        return System.Text.Encoding.UTF8.GetString(await ReadBoundedAsync(response.Content, 4 * 1024 * 1024, ct)).TrimStart('\uFEFF');
    }

    public static bool ValidCatalog(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.GetProperty("format").GetInt32() != 1) return false;
            var categories = root.GetProperty("categories").EnumerateArray().ToArray();
            var apps = root.GetProperty("apps").EnumerateArray().ToArray();
            if (categories.Length is < 1 or > 100 || apps.Length is < 1 or > 2000) return false;
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var category in categories)
                if (category.GetProperty("id").GetString() is not string id || !IsId(id) || !ids.Add(id)) return false;
            var appIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var app in apps)
                if (app.GetProperty("id").GetString() is not string id || !IsId(id) || !appIds.Add(id) ||
                    app.GetProperty("category").GetString() is not string category || !ids.Contains(category)) return false;
            return true;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException or FormatException) { return false; }
    }

    public static void WriteCache(string path, string json)
    {
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { File.WriteAllText(temp, json); File.Move(temp, path, overwrite: true); }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    public static Uri AssetUri(string repo, string tag, string name, string extension)
    {
        if (!IsRepo(repo) || !IsTag(tag) || !IsAssetName(name, extension))
            throw new InvalidDataException("Invalid repository, release tag or installer name.");
        return new Uri($"https://github.com/{repo}/releases/download/{Uri.EscapeDataString(tag)}/{Uri.EscapeDataString(name)}");
    }

    /// <summary>Only a stable release and an exact asset (or a single unambiguous APK).</summary>
    public static Asset? ReadAsset(string json, string repo, string? expectedTag, string? name, string extension)
    {
        if (!IsRepo(repo) || (expectedTag != null && !IsTag(expectedTag)) ||
            (name != null && !IsAssetName(name, extension)))
            throw new InvalidDataException("Invalid release request.");
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var tag = root.GetProperty("tag_name").GetString();
        if (!IsTag(tag) || (expectedTag != null && tag != expectedTag) ||
            root.GetProperty("draft").GetBoolean() || root.GetProperty("prerelease").GetBoolean())
            throw new InvalidDataException("Unexpected release or non-stable version.");

        var candidates = root.GetProperty("assets").EnumerateArray().Where(a =>
        {
            var n = a.GetProperty("name").GetString();
            return IsAssetName(n, extension) && (name == null || n == name);
        }).ToArray();
        if (candidates.Length == 0) return null;
        if (candidates.Length != 1) throw new InvalidDataException("Ambiguous installer in release.");
        var asset = candidates[0];
        var filename = asset.GetProperty("name").GetString()!;
        var url = AssetUri(repo, tag!, filename, extension);
        var digest = asset.TryGetProperty("digest", out var d) && d.ValueKind == JsonValueKind.String ? d.GetString() : null;
        var size = asset.GetProperty("size").GetInt64();
        if (asset.GetProperty("state").GetString() != "uploaded" ||
            asset.GetProperty("browser_download_url").GetString() != url.AbsoluteUri ||
            size <= 0 || size > MaxAssetSize || !Whole(Hash, digest))
            throw new InvalidDataException("Installer metadata is missing or invalid (URL, size, SHA-256).");
        return new Asset(url, filename, size, digest![7..], tag!);
    }

    public const string SumsName = "SHA256SUMS.txt";

    /// <summary>SHA-256 of one exact file from a release checksum list; null when it is missing, malformed or ambiguous.</summary>
    public static string? ReadSum(string text, string name)
    {
        string? found = null;
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim().TrimStart('\uFEFF');
            if (line.Length < 67 || line[64] != ' ' || line[65..].TrimStart(' ', '*') != name) continue;
            var hash = line[..64];
            if (!Whole(Hash, "sha256:" + hash) || (found != null && !found.Equals(hash, StringComparison.OrdinalIgnoreCase))) return null;
            found = hash;
        }
        return found;
    }

    /// <summary>
    /// Size and SHA-256 of an exact asset from the checksum list attached to the same release.
    /// These are ordinary downloads, so they do not use the GitHub API (60 requests per hour for one address).
    /// Null when the release has no usable list; the caller then asks the API.
    /// </summary>
    public static async Task<Asset?> FindBySumsAsync(HttpClient client, string repo, string tag, string name, string extension, CancellationToken ct)
    {
        var url = AssetUri(repo, tag, name, extension);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        try
        {
            string? hash;
            using (var list = await OpenDownloadAsync(client, AssetUri(repo, tag, SumsName, ".txt"), timeout.Token))
                hash = ReadSum(System.Text.Encoding.UTF8.GetString(await ReadBoundedAsync(list.Content, 256 * 1024, timeout.Token)), name);
            if (hash == null) return null;
            using var file = await OpenDownloadAsync(client, url, timeout.Token);
            return file.Content.Headers.ContentLength is > 0 and <= MaxAssetSize and long size ? new Asset(url, name, size, hash, tag) : null;
        }
        catch (Exception) { ct.ThrowIfCancellationRequested(); return null; }
    }

    // Client must have AllowAutoRedirect=false. Do not follow unexpected redirects.
    public static async Task<HttpResponseMessage> OpenDownloadAsync(HttpClient client, Uri url, CancellationToken ct)
    {
        for (int i = 0; i < 6; i++)
        {
            if (!IsDownloadHost(url))
                throw new InvalidDataException("Unexpected installer download host.");
            var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
            if ((int)response.StatusCode is 301 or 302 or 303 or 307 or 308)
            {
                var location = response.Headers.Location;
                response.Dispose();
                if (location == null) throw new InvalidDataException("Download redirect has no destination.");
                url = location.IsAbsoluteUri ? location : new Uri(url, location);
                continue;
            }
            if (response.IsSuccessStatusCode) return response;
            using (response) response.EnsureSuccessStatusCode();
        }
        throw new InvalidDataException("Too many installer download redirects.");
    }

    /// <summary>Write a new file, enforce advertised size and SHA-256, remove incomplete output on failure.</summary>
    public static Task DownloadAsync(HttpClient client, Asset asset, string path, IProgress<double>? progress, CancellationToken ct) =>
        SaveAsync(client, asset, path, progress, ct, OpenDownloadAsync);

    internal static async Task SaveAsync(HttpClient client, Asset asset, string path, IProgress<double>? progress, CancellationToken ct,
        Func<HttpClient, Uri, CancellationToken, Task<HttpResponseMessage>> open)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromMinutes(30));
        ct = timeout.Token;
        bool created = false;
        try
        {
            using var response = await open(client, asset.Url, ct);
            if (response.Content.Headers.ContentLength is long length && length != asset.Size)
                throw new InvalidDataException("Installer size mismatch.");
            await using var src = await response.Content.ReadAsStreamAsync(ct);
            await using (var dst = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true))
            using (var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
            {
                created = true;
                var buffer = new byte[81920];
                long total = 0;
                long lastProgress = Environment.TickCount64;
                int n;
                while ((n = await src.ReadAsync(buffer.AsMemory(), ct)) != 0)
                {
                    total += n;
                    if (total > asset.Size) throw new InvalidDataException("Installer exceeds advertised size.");
                    hash.AppendData(buffer, 0, n);
                    await dst.WriteAsync(buffer.AsMemory(0, n), ct);
                    if (Environment.TickCount64 - lastProgress >= 100 || total == asset.Size)
                    {
                        progress?.Report((double)total / asset.Size);
                        lastProgress = Environment.TickCount64;
                    }
                }
                if (total != asset.Size || !Convert.ToHexString(hash.GetHashAndReset()).Equals(asset.Sha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Installer integrity check failed (size or SHA-256).");
                await dst.FlushAsync(ct);
                ct.ThrowIfCancellationRequested();
            }
        }
        catch
        {
            if (created) try { File.Delete(path); } catch { }
            throw;
        }
    }
}

public sealed class ReleaseLimitException(DateTimeOffset retryAt) : IOException("GitHub rate limit")
{
    public DateTimeOffset RetryAt { get; } = retryAt;
}

/// <summary>One read per batch. Only a live, independently selected tag can use the index.</summary>
public sealed class AndroidReleases(HttpClient client)
{
    private const string Index = "https://raw.githubusercontent.com/jkusa87-art/Paker-Menedzer/apk-index/android.json";
    private readonly SemaphoreSlim gate = new(1, 1);
    private string? snapshot;
    private DateTimeOffset expires, retryAt;

    private async Task<string?> SnapshotAsync(CancellationToken ct)
    {
        if (DateTimeOffset.UtcNow < expires) return snapshot;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(8));
        try
        {
            using var response = await client.GetAsync(Index, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            var bytes = await ReleaseIntegrity.ReadBoundedAsync(response.EnsureSuccessStatusCode().Content, 512 * 1024, timeout.Token);
            snapshot = System.Text.Encoding.UTF8.GetString(bytes);
            expires = DateTimeOffset.UtcNow.AddMinutes(5);
        }
        catch (Exception e) when (!ct.IsCancellationRequested && e is HttpRequestException or IOException or InvalidDataException or OperationCanceledException)
        {
            snapshot = null;
            expires = DateTimeOffset.UtcNow.AddSeconds(30);
        }
        return snapshot;
    }

    public async Task<ReleaseIntegrity.Asset?> FindAsync(string repo, string? asset, CancellationToken ct, string? tag)
    {
        if (!ReleaseIntegrity.IsRepo(repo) || (tag != null && !ReleaseIntegrity.IsTag(tag)) ||
            (!string.IsNullOrEmpty(asset) && !ReleaseIntegrity.IsAssetTemplate(asset, ".apk")))
            throw new InvalidDataException("Invalid repository, tag or APK name.");
        await gate.WaitAsync(ct);
        try
        {
            if (tag != null && await SnapshotAsync(ct) is string index)
            {
                try
                {
                    using var doc = JsonDocument.Parse(index);
                    if (doc.RootElement.TryGetProperty(repo, out var item) && item.GetProperty("tag_name").GetString() == tag)
                    {
                        var name = string.IsNullOrEmpty(asset) ? null : ReleaseIntegrity.ResolveAsset(asset, tag, ".apk");
                        var match = ReleaseIntegrity.ReadAsset(item.GetRawText(), repo, tag, name, ".apk");
                        if (match != null) return match;
                    }
                }
                catch (Exception e) when (e is JsonException or InvalidDataException or InvalidOperationException or KeyNotFoundException or FormatException)
                {
                    // Ignore unusable metadata. The independent API path performs the same checks.
                }
            }
            // The index can lag behind a fresh release; the checksum list in the release itself does not.
            if (tag != null && !string.IsNullOrEmpty(asset) &&
                await ReleaseIntegrity.FindBySumsAsync(client, repo, tag, ReleaseIntegrity.ResolveAsset(asset, tag, ".apk"), ".apk", ct) is { } listed) return listed;
            if (DateTimeOffset.UtcNow < retryAt) throw new ReleaseLimitException(retryAt);
            var endpoint = tag == null ? "latest" : "tags/" + Uri.EscapeDataString(tag);
            using var req = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{repo}/releases/{endpoint}");
            req.Headers.Accept.ParseAdd("application/vnd.github+json");
            using var resp = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
            if (resp.StatusCode == HttpStatusCode.NotFound) return null;
            if (resp.StatusCode == HttpStatusCode.TooManyRequests ||
                (resp.StatusCode == HttpStatusCode.Forbidden &&
                (resp.Headers.RetryAfter != null || resp.Headers.TryGetValues("X-RateLimit-Remaining", out var left) && left.Contains("0") ||
                 resp.ReasonPhrase?.Contains("rate limit", StringComparison.OrdinalIgnoreCase) == true)))
            {
                var now = DateTimeOffset.UtcNow;
                retryAt = resp.Headers.RetryAfter?.Date ?? now.Add(resp.Headers.RetryAfter?.Delta ?? TimeSpan.FromMinutes(1));
                if (resp.Headers.TryGetValues("X-RateLimit-Reset", out var times) &&
                    long.TryParse(times.FirstOrDefault(), out var seconds) && seconds is > 0 and < 253402300800 &&
                    DateTimeOffset.FromUnixTimeSeconds(seconds) > retryAt)
                    retryAt = DateTimeOffset.FromUnixTimeSeconds(seconds);
                throw new ReleaseLimitException(retryAt);
            }
            var json = await ReleaseIntegrity.ReadJsonAsync(resp, ct);
            if (!string.IsNullOrEmpty(asset))
            {
                using var doc = JsonDocument.Parse(json);
                var actual = doc.RootElement.GetProperty("tag_name").GetString();
                if (!ReleaseIntegrity.IsTag(actual)) throw new InvalidDataException("Invalid release tag.");
                asset = ReleaseIntegrity.ResolveAsset(asset, actual!, ".apk");
            }
            return ReleaseIntegrity.ReadAsset(json, repo, tag, string.IsNullOrEmpty(asset) ? null : asset, ".apk");
        }
        finally { gate.Release(); }
    }
}

/// <summary>One explicitly selected Windows beta, hosted on pakersoft.com. The catalogue only shows it: the address,
/// bytes and installed identity are pinned here, so a changed catalogue or website file cannot be installed.</summary>
public static class SecurityWindowsBeta
{
    public const string AppId = "security";
    public const string VersionName = "0.25.1-beta.1";
    public const string Tag = "ai-security-v" + VersionName;
    public const string UninstallKey = "PakerSecurity";
    public const string Exe = "AI-Security-by-Paker.exe";
    public const string ArchiveName = "AI-Security-by-Paker-" + VersionName + "-Windows-x64.zip";
    public const long ArchiveSize = 18054245;
    public const string ArchiveSha256 = "57b51a11bb6b4ba7424556420416750b3f2b7699f2f6cea4c9dee86a33fc382b";
    public const string SetupName = "AI-Security-by-Paker-" + VersionName + "-Windows-x64.exe";
    public const long SetupSize = 18067879;
    public const string SetupSha256 = "5646af27340877c96a8eaf21af38a07f1e41943e226bbff4335691ca63e8ab96";
    public const string DownloadUrl = "https://pakersoft.com/ai-security/" + ArchiveName;

    /// <summary>Downloads the pinned archive into an existing empty folder and returns the verified installer.</summary>
    public static async Task<string> DownloadAsync(HttpClient client, string folder, IProgress<double>? progress, CancellationToken ct)
    {
        var archive = Path.Combine(folder, ArchiveName);
        await ReleaseIntegrity.SaveAsync(client, new ReleaseIntegrity.Asset(new Uri(DownloadUrl), ArchiveName, ArchiveSize, ArchiveSha256, Tag), archive, progress, ct, OpenAsync);
        try { return Extract(archive, folder, SetupSize, SetupSha256); }
        finally { File.Delete(archive); }
    }

    // The client does not follow redirects; anything but a direct answer from the pinned address is refused.
    private static async Task<HttpResponseMessage> OpenAsync(HttpClient client, Uri url, CancellationToken ct)
    {
        var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        if (response.StatusCode == HttpStatusCode.OK) return response;
        using (response) throw new InvalidDataException("Unexpected answer from the beta download address: " + (int)response.StatusCode);
    }

    private static byte[] Sha256(Stream data) { using var sha = SHA256.Create(); return sha.ComputeHash(data); }

    public static string Extract(string archive, string folder, long size, string sha256)
    {
        var path = Path.Combine(folder, SetupName);
        using var zip = System.IO.Compression.ZipFile.OpenRead(archive);
        if (zip.Entries.Count != 1 || zip.Entries[0].FullName != SetupName || zip.Entries[0].Length != size)
            throw new InvalidDataException("Unexpected contents of the beta archive.");
        try
        {
            using (var src = zip.Entries[0].Open())
            using (var dst = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                var buffer = new byte[81920];
                long total = 0;
                int n;
                while ((n = src.Read(buffer)) != 0)
                {
                    if ((total += n) > size) throw new InvalidDataException("Beta installer exceeds the pinned size.");
                    dst.Write(buffer, 0, n);
                }
            }
            using (var check = File.OpenRead(path))
                if (check.Length != size || !Convert.ToHexString(Sha256(check)).Equals(sha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Beta installer integrity check failed (size or SHA-256).");
            return path;
        }
        catch { try { File.Delete(path); } catch { } throw; }
    }
}

/// <summary>One explicitly selected Android beta. Never used by stable lookup or batch installs.
/// Pin exact artifact bytes and signer until a reviewed newer beta is shipped.</summary>
public static class SecurityAndroidBeta
{
    public const string Repo = "jkusa87-art/Paker-Menedzer";
    public const string Tag = "security-v0.20.0-beta.1";
    public const string Package = "io.github.jkusa87art.security";
    public const string VersionName = "0.20.0-beta.1";
    public const long VersionCode = 25;
    public const string Name = "Ochrona-AI-by-Paker-Android.apk";
    public const long Size = 295945;
    public const string Sha256 = "199a311e63e06be70c1ed6bd48103c25794d42ff37cdd6d8846d8d99aadb81a0";
    public const string Certificate = "41cfeca5c189ed0f0ecea3f90f7b012234dab2f45ddd4f7878f026061ae8f03e";
    public const string MetadataUrl = "https://api.github.com/repos/" + Repo + "/releases/tags/" + Tag;
    public const string DownloadUrl = "https://github.com/" + Repo + "/releases/download/" + Tag + "/" + Name;

    public static bool MatchesIdentity(string? package, string? version, long code, IReadOnlyList<string> signers) =>
        package == Package && version == VersionName && code == VersionCode && signers.Count == 1 &&
        string.Equals(signers[0], Certificate, StringComparison.OrdinalIgnoreCase);

    public static ReleaseIntegrity.Asset ReadAsset(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.GetProperty("tag_name").GetString() != Tag ||
            root.GetProperty("draft").GetBoolean() || !root.GetProperty("prerelease").GetBoolean())
            throw new InvalidDataException("Expected public Security Android beta.");
        var candidates = root.GetProperty("assets").EnumerateArray()
            .Where(a => a.GetProperty("name").GetString() == Name).ToArray();
        if (candidates.Length != 1) throw new InvalidDataException("Expected exactly one pinned beta APK.");
        var asset = candidates[0];
        if (asset.GetProperty("state").GetString() != "uploaded" ||
            asset.GetProperty("browser_download_url").GetString() != DownloadUrl ||
            asset.GetProperty("size").GetInt64() != Size ||
            !string.Equals(asset.GetProperty("digest").GetString(), "sha256:" + Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Beta APK metadata does not match the reviewed release.");
        return new ReleaseIntegrity.Asset(new Uri(DownloadUrl), Name, Size, Sha256, Tag);
    }
}
