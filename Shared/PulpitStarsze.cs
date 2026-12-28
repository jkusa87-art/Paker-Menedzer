#if WIN7
global using HttpIOException = System.IO.IOException;
#endif
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

/// <summary>Metody z nowszego .NET dla wydania na starsze Windows (.NET 6).</summary>
internal static class StarszeNet
{
    public static bool IsAsciiDigit(char c) => c is >= '0' and <= '9';
    public static bool IsAsciiLetter(char c) => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z';
    public static bool IsAsciiLetterOrDigit(char c) => IsAsciiDigit(c) || IsAsciiLetter(c);
    public static bool IsAsciiHexDigit(char c) => IsAsciiDigit(c) || c is >= 'a' and <= 'f' or >= 'A' and <= 'F';
    public static TimeSpan GetElapsedTime(long start) => TimeSpan.FromSeconds((System.Diagnostics.Stopwatch.GetTimestamp() - start) / (double)System.Diagnostics.Stopwatch.Frequency);
#if WIN7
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
#endif
}
