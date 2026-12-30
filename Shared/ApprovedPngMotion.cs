using System.Buffers.Binary;
using System.Net.Http;

namespace Paker.Security;

// Only the sixteen animations explicitly supplied by the owner are eligible.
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

    public static bool ValidFrame(byte[] data)
    {
        if (data.Length < 33 || data.Length > MaxFrameBytes ||
            !data.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) ||
            !data.AsSpan(12, 4).SequenceEqual("IHDR"u8)) return false;
        return BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(8, 4)) == 13 &&
            BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(16, 4)) == FrameSize &&
            BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(20, 4)) == FrameSize &&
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
