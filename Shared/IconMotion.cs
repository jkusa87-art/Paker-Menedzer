using System.Net.Http;
using System.Buffers.Binary;
using System.Text.RegularExpressions;

namespace Paker.Security;

// Shared native Paker Design System: optional, bounded preview assets only.
// No executable code and no changes to catalogue or release security.
public static class IconMotion
{
    public const int MaxBytes = 256 * 1024;
    public const int PlaybackMs = 1600;
    private static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = false });
    private static readonly SemaphoreSlim Slots = new(3);

    public static Uri? PreviewUri(string? value)
    {
        if (!ReleaseIntegrity.IsHttps(value) || !Uri.TryCreate(value, UriKind.Absolute, out var u)) return null;
        if (u.Host != "pakersoft.com" && u.Host != "www.pakersoft.com" && u.Host != "jkusa87-art.github.io") return null;
        if (u.Fragment.Length != 0 || !Regex.IsMatch(u.AbsolutePath, @"^/(?:gry/)?img/[a-z0-9-]+-anim\.gif$", RegexOptions.CultureInvariant)) return null;
        if (u.Query.Length != 0 && !Regex.IsMatch(u.Query, @"^\?v=[0-9]+$", RegexOptions.CultureInvariant)) return null;
        return new Uri("https://pakersoft.com" + u.PathAndQuery);
    }

    // Validate the logical canvas, frame count, frame bounds and all block lengths before invoking a native decoder.
    public static bool ValidGif(byte[] data)
    {
        if (data.Length < 14 || data.Length > MaxBytes ||
            !(data.AsSpan(0, 6).SequenceEqual("GIF89a"u8) || data.AsSpan(0, 6).SequenceEqual("GIF87a"u8))) return false;
        int N(int p) => BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(p, 2));
        int w = N(6), h = N(8);
        if (w < 1 || h < 1 || w > 128 || h > 128) return false;
        int pos = 13, frames = 0;
        bool ColorTable(int flags)
        {
            if ((flags & 128) != 0) pos += 3 * (1 << ((flags & 7) + 1));
            return pos <= data.Length;
        }
        bool Blocks()
        {
            while (pos < data.Length)
            {
                int n = data[pos++];
                if (n == 0) return true;
                if (n > data.Length - pos) return false;
                pos += n;
            }
            return false;
        }
        if (!ColorTable(data[10])) return false;
        while (pos < data.Length)
        {
            int marker = data[pos++];
            if (marker == 0x3b) return frames >= 2 && pos == data.Length;
            if (marker == 0x21)
            {
                if (pos >= data.Length) return false;
                pos++; // extension identifier
                if (!Blocks()) return false;
                continue;
            }
            if (marker != 0x2c || data.Length - pos < 9 || ++frames > 10) return false;
            int x = N(pos), y = N(pos + 2), fw = N(pos + 4), fh = N(pos + 6), flags = data[pos + 8];
            if (fw < 1 || fh < 1 || x + fw > w || y + fh > h) return false;
            pos += 9;
            if (!ColorTable(flags) || pos >= data.Length || data[pos] < 2 || data[pos] > 8) return false;
            pos++;
            if (!Blocks()) return false;
        }
        return false;
    }

    public static async Task<byte[]?> LoadAsync(string? value, CancellationToken token)
    {
        var url = PreviewUri(value);
        if (url == null) return null;
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(token);
        cts.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            await Slots.WaitAsync(cts.Token);
            try
            {
                using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cts.Token);
                response.EnsureSuccessStatusCode();
                var bytes = await ReleaseIntegrity.ReadBoundedAsync(response.Content, MaxBytes, cts.Token);
                return ValidGif(bytes) ? bytes : null;
            }
            finally { Slots.Release(); }
        }
        catch { return null; }
    }
}
