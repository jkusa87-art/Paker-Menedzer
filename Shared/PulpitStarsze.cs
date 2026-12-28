#if WIN7
using System.IO;
using System.Threading;
using System.Threading.Tasks;

/// <summary>Metody z nowszego .NET dla wydania na starsze Windows (.NET 6).</summary>
internal static class StarszeNet
{
    public static int ReadAtLeast(this Stream s, Span<byte> buffer, int least, bool throwOnEnd = true)
    {
        int have = 0;
        while (have < least) { int n = s.Read(buffer[have..]); if (n == 0) { if (throwOnEnd) throw new EndOfStreamException(); break; } have += n; }
        return have;
    }
    public static void ReadExactly(this Stream s, Span<byte> buffer) => s.ReadAtLeast(buffer, buffer.Length);
    public static async Task ReadExactlyAsync(this Stream s, Memory<byte> buffer, CancellationToken ct = default)
    {
        for (int have = 0; have < buffer.Length;) { int n = await s.ReadAsync(buffer[have..], ct); if (n == 0) throw new EndOfStreamException(); have += n; }
    }
    public static Task<string?> ReadLineAsync(this TextReader r, CancellationToken ct) => r.ReadLineAsync().WaitAsync(ct);
}
#endif
