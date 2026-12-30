using System.Buffers.Binary;
using System.Net.Http;

namespace Paker.Security;

/// <summary>Animacja ze strony (pole „motion”): klatki obok siebie w jednym pliku PNG i czas każdej w milisekundach.</summary>
public sealed class IconMotion
{
    [System.Text.Json.Serialization.JsonPropertyName("url")] public string? Url { get; set; }
    [System.Text.Json.Serialization.JsonPropertyName("ms")] public int[]? Ms { get; set; }
}

// Animations supplied by the owner as five separate frames; the others come as one strip (IconMotion).
// Keep the original RGBA PNG pixels; no GIF conversion and no decoder for arbitrary animated data.
public static class ApprovedPngMotion
{
    public const int FrameSize = 384;
    public const int MaxFrameBytes = 512 * 1024;
    public const int DelayMs = 200;
    private static readonly HashSet<string> Approved = new(StringComparer.Ordinal)
        { "backup", "speedtest", "monitor", "downloads", "cad", "notepad", "books", "termo-s0-40",
          "audio-discs", "music", "video", "iptv", "tv-samsung-lg", "radio", "photo", "recorder",
          "security", "phone-backup", "imei", "mail", "web-browser", "messengers", "phone-link" };
    private static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = false
#if WIN7 // Windows 7 zna TLS 1.2, ale sam go nie wybiera
            , SslProtocols = System.Security.Authentication.SslProtocols.Tls12
#endif
        });
    private static readonly SemaphoreSlim Slots = new(2);

    public static Uri[]? Sources(string id, string[]? frames)
    {
        if (!Approved.Contains(id) || frames?.Length != 5) return null;
        var urls = new Uri[5];
        for (int i = 0; i < urls.Length; i++)
        {
            var expected = $"https://pakersoft.com/img/{id}-original-f0{i + 1}.png";
            if (!string.Equals(frames[i], expected, StringComparison.Ordinal)) return null;
            urls[i] = new Uri(expected);
        }
        return urls;
    }

    public const int StripSide = 200;
    public const int MaxStripBytes = 2 * 1024 * 1024;

    public static Uri? Strip(string id, IconMotion? motion) =>
        ReleaseIntegrity.IsId(id) && motion?.Ms is { Length: >= 2 and <= 24 } ms && ms.All(t => t is >= 20 and <= 3000)
        && motion.Url == $"https://pakersoft.com/img/ruch/{id}.png" ? new Uri(motion.Url) : null;

    public static bool ValidStrip(byte[] data, int frames) => data.Length <= MaxStripBytes && Rgba(data, StripSide * frames, StripSide);

    public static bool ValidFrame(byte[] data) => data.Length <= MaxFrameBytes && Rgba(data, FrameSize, FrameSize);

    public static async Task<byte[]?> LoadStripAsync(string id, IconMotion? motion, CancellationToken token)
    {
        if (Strip(id, motion) is not { } url) return null;
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(token);
        cts.CancelAfter(TimeSpan.FromSeconds(12));
        try
        {
            await Slots.WaitAsync(cts.Token);
            try
            {
                using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cts.Token);
                response.EnsureSuccessStatusCode();
                var bytes = await ReleaseIntegrity.ReadBoundedAsync(response.Content, MaxStripBytes, cts.Token);
                return ValidStrip(bytes, motion!.Ms!.Length) ? bytes : null;
            }
            finally { Slots.Release(); }
        }
        catch { return null; }
    }

    private static bool Rgba(byte[] data, int width, int height)
    {
        if (data.Length < 33 ||
            !data.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) ||
            !data.AsSpan(12, 4).SequenceEqual("IHDR"u8)) return false;
        return BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(8, 4)) == 13 &&
            BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(16, 4)) == width &&
            BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(20, 4)) == height &&
            data[24] == 8 && data[25] == 6;
    }

    public static async Task<byte[][]?> LoadAsync(string id, string[]? frames, CancellationToken token)
    {
        var sources = Sources(id, frames);
        if (sources == null) return null;
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(token);
        cts.CancelAfter(TimeSpan.FromSeconds(8));
        try
        {
            await Slots.WaitAsync(cts.Token);
            try
            {
                var result = new byte[5][];
                // Fetch in parallel only after explicit interaction, at most two animations at once.
                await Task.WhenAll(sources.Select(async (url, i) =>
                {
                    using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cts.Token);
                    response.EnsureSuccessStatusCode();
                    var bytes = await ReleaseIntegrity.ReadBoundedAsync(response.Content, MaxFrameBytes, cts.Token);
                    if (!ValidFrame(bytes)) throw new InvalidDataException("Invalid approved PNG frame.");
                    result[i] = bytes;
                }));
                return result;
            }
            finally { Slots.Release(); }
        }
        catch { return null; }
    }
}
