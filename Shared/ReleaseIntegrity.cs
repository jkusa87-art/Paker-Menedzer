using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Paker.Security;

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
    public static bool IsHttps(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var u) &&
        u.Scheme == Uri.UriSchemeHttps && u.UserInfo.Length == 0 && u.IsDefaultPort;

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

    // Client must have AllowAutoRedirect=false. Do not follow unexpected redirects.
    public static async Task<HttpResponseMessage> OpenDownloadAsync(HttpClient client, Uri url, CancellationToken ct)
    {
        for (int i = 0; i < 6; i++)
        {
            if (!IsHttps(url.AbsoluteUri) || url.Host is not ("github.com" or "release-assets.githubusercontent.com" or "objects.githubusercontent.com"))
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
    public static async Task DownloadAsync(HttpClient client, Asset asset, string path, IProgress<double>? progress, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromMinutes(30));
        ct = timeout.Token;
        bool created = false;
        try
        {
            using var response = await OpenDownloadAsync(client, asset.Url, ct);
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
