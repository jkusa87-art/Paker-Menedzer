using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Paker.Desktop;

/// <summary>
/// Szyfrowanie Sejfu. Tylko gotowe klocki z .NET (AES-256-GCM, HKDF, PBKDF2); własny jest jedynie scrypt według RFC 7914,
/// sprawdzany w testach na wektorach z tego dokumentu. Błędne dane zawsze kończą się wyjątkiem, nigdy cichym wynikiem.
/// </summary>
public static class VaultCrypto
{
    private const int Chunk = 1 << 20, Tag = 16, Nonce = 12, Salt = 16;
    private static readonly byte[] Magic = "PKSEJF1\n"u8.ToArray();

    // ───────── hasło ─────────
    /// <summary>scrypt (RFC 7914): celowo powolny i pamięciożerny, żeby odgadywanie hasła z pliku skopiowanego z Dysku było drogie.</summary>
    /// <param name="stride">co który blok zostaje w pamięci (1 = każdy). Wynik jest ten sam: 4 to ćwierć pamięci i ok. 1,75× dłużej, 8 to jedna ósma i ok. 2,75× dłużej.</param>
    public static byte[] Scrypt(byte[] password, byte[] salt, int n, int r, int p, int length, int stride = 0)
    {
        if (stride > 0) return Derive(password, salt, n, r, p, length, stride);
        for (stride = Stride((long)n * r * 128); ; stride *= 4)
            try { return Derive(password, salt, n, r, p, length, stride); } catch (OutOfMemoryException) when (stride < 64) { }
    }

    /// <summary>Ile pamięci wolno zająć: dostaje pełne zapotrzebowanie w bajtach, oddaje stride. Android ustawia to według wolnej pamięci telefonu.</summary>
    public static Func<long, int> Stride { get; set; } = _ => 1;

    private static byte[] Derive(byte[] password, byte[] salt, int n, int r, int p, int length, int stride)
    {
        if (stride < 1 || !BitOperations.IsPow2(stride)) throw new ArgumentOutOfRangeException(nameof(stride));
        stride = Math.Min(stride, Math.Max(1, n));
        if (n < 2 || !BitOperations.IsPow2(n) || r < 1 || p < 1 || (long)n * r * 128 > 1L << 30) throw new ArgumentOutOfRangeException(nameof(n));
        var b = Rfc2898DeriveBytes.Pbkdf2(password, salt, 1, HashAlgorithmName.SHA256, p * 128 * r);
        int words = 32 * r; var x = new uint[words]; var y = new uint[words]; var v = new uint[(long)words * (n / stride)]; var t = stride > 1 ? new uint[words] : Array.Empty<uint>();
        for (int part = 0; part < p; part++)
        {
            var block = b.AsSpan(part * 128 * r, 128 * r);
            for (int i = 0; i < words; i++) x[i] = BinaryPrimitives.ReadUInt32LittleEndian(block[(i * 4)..]);
            for (int i = 0; i < n; i++) { if (i % stride == 0) x.CopyTo(v.AsSpan(i / stride * words, words)); Mix(x, y, r); }
            for (int i = 0; i < n; i++)
            {
                int j = (int)(x[words - 16] & (uint)(n - 1)); var from = v.AsSpan(j / stride * words, words);
                // brakujący blok liczymy od najbliższego zapamiętanego
                if (j % stride != 0) { from.CopyTo(t); for (int k = j % stride; k > 0; k--) Mix(t, y, r); from = t; }
                Xor(x, from); Mix(x, y, r);
            }
            for (int i = 0; i < words; i++) BinaryPrimitives.WriteUInt32LittleEndian(block[(i * 4)..], x[i]);
        }
        var result = Rfc2898DeriveBytes.Pbkdf2(password, b, 1, HashAlgorithmName.SHA256, length);
        CryptographicOperations.ZeroMemory(b); CryptographicOperations.ZeroMemory(MemoryMarshal.AsBytes(v.AsSpan()));
        return result;
    }

    private static void Xor(Span<uint> a, ReadOnlySpan<uint> b)
    {
        var va = MemoryMarshal.Cast<uint, Vector<uint>>(a); var vb = MemoryMarshal.Cast<uint, Vector<uint>>(b);
        for (int i = 0; i < va.Length; i++) va[i] ^= vb[i];
        for (int i = va.Length * Vector<uint>.Count; i < a.Length; i++) a[i] ^= b[i];
    }

    private static void Mix(uint[] b, uint[] y, int r)
    {
        Span<uint> x = stackalloc uint[16]; b.AsSpan((2 * r - 1) * 16, 16).CopyTo(x);
        for (int i = 0; i < 2 * r; i++) { Xor(x, b.AsSpan(i * 16, 16)); Salsa(x); x.CopyTo(y.AsSpan((i / 2 + (i & 1) * r) * 16, 16)); }
        y.CopyTo(b, 0);
    }

    private static void Salsa(Span<uint> s)
    {
        static uint R(uint a, int n) => BitOperations.RotateLeft(a, n);
        uint a0 = s[0], a1 = s[1], a2 = s[2], a3 = s[3], a4 = s[4], a5 = s[5], a6 = s[6], a7 = s[7], a8 = s[8], a9 = s[9], a10 = s[10], a11 = s[11], a12 = s[12], a13 = s[13], a14 = s[14], a15 = s[15];
        for (int i = 0; i < 4; i++)
        {
            a4 ^= R(a0 + a12, 7); a8 ^= R(a4 + a0, 9); a12 ^= R(a8 + a4, 13); a0 ^= R(a12 + a8, 18);
            a9 ^= R(a5 + a1, 7); a13 ^= R(a9 + a5, 9); a1 ^= R(a13 + a9, 13); a5 ^= R(a1 + a13, 18);
            a14 ^= R(a10 + a6, 7); a2 ^= R(a14 + a10, 9); a6 ^= R(a2 + a14, 13); a10 ^= R(a6 + a2, 18);
            a3 ^= R(a15 + a11, 7); a7 ^= R(a3 + a15, 9); a11 ^= R(a7 + a3, 13); a15 ^= R(a11 + a7, 18);
            a1 ^= R(a0 + a3, 7); a2 ^= R(a1 + a0, 9); a3 ^= R(a2 + a1, 13); a0 ^= R(a3 + a2, 18);
            a6 ^= R(a5 + a4, 7); a7 ^= R(a6 + a5, 9); a4 ^= R(a7 + a6, 13); a5 ^= R(a4 + a7, 18);
            a11 ^= R(a10 + a9, 7); a8 ^= R(a11 + a10, 9); a9 ^= R(a8 + a11, 13); a10 ^= R(a9 + a8, 18);
            a12 ^= R(a15 + a14, 7); a13 ^= R(a12 + a15, 9); a14 ^= R(a13 + a12, 13); a15 ^= R(a14 + a13, 18);
        }
        s[0] += a0; s[1] += a1; s[2] += a2; s[3] += a3; s[4] += a4; s[5] += a5; s[6] += a6; s[7] += a7; s[8] += a8; s[9] += a9; s[10] += a10; s[11] += a11; s[12] += a12; s[13] += a13; s[14] += a14; s[15] += a15;
    }

    // ───────── małe dane: klucze i wpisy ─────────
    /// <summary>Każde szyfrowanie ma własny klucz z HKDF i losowej soli, więc ten sam klucz główny można bezpiecznie używać dowolnie wiele razy.</summary>
    public static byte[] Seal(byte[] key, byte[] plain, string purpose)
    {
        var result = new byte[Salt + Tag + plain.Length]; RandomNumberGenerator.Fill(result.AsSpan(0, Salt));
        var sub = HKDF.DeriveKey(HashAlgorithmName.SHA256, key, 32, result[..Salt], Encoding.UTF8.GetBytes(purpose));
        using var aes = Gcm(sub); CryptographicOperations.ZeroMemory(sub);
        aes.Encrypt(new byte[Nonce], plain, result.AsSpan(Salt + Tag), result.AsSpan(Salt, Tag));
        return result;
    }

    /// <summary>null, gdy klucz nie pasuje albo dane zmieniono.</summary>
    public static byte[]? Unseal(byte[] key, byte[] data, string purpose)
    {
        if (data.Length < Salt + Tag) return null;
        var sub = HKDF.DeriveKey(HashAlgorithmName.SHA256, key, 32, data[..Salt], Encoding.UTF8.GetBytes(purpose));
        using var aes = Gcm(sub); CryptographicOperations.ZeroMemory(sub);
        var plain = new byte[data.Length - Salt - Tag];
        try { aes.Decrypt(new byte[Nonce], data.AsSpan(Salt + Tag), data.AsSpan(Salt, Tag), plain); return plain; }
        catch (CryptographicException) { return null; }
    }

    // ───────── pliki dowolnej wielkości: kawałki po 1 MB, numer kawałka i znacznik ostatniego w nonce ─────────
    private static byte[] NonceOf(long index, bool last) { var n = new byte[Nonce]; BinaryPrimitives.WriteInt64BigEndian(n, index); n[11] = last ? (byte)1 : (byte)0; return n; }

    /// <summary>Klucz musi być nowy dla każdego pliku. Zwraca długość i skrót SHA-256 odczytanej treści.</summary>
    public static (long Size, byte[] Hash) Encrypt(Stream from, Stream to, byte[] key, CancellationToken ct)
    {
        using var aes = Gcm(key); using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] now = new byte[Chunk], next = new byte[Chunk], cipher = new byte[Chunk]; var tag = new byte[Tag]; long size = 0;
        to.Write(Magic);
        try
        {
            int have = from.ReadAtLeast(now, Chunk, false);
            for (long i = 0; ; i++)
            {
                ct.ThrowIfCancellationRequested();
                int more = have == Chunk ? from.ReadAtLeast(next, Chunk, false) : 0;
                aes.Encrypt(NonceOf(i, more == 0), now.AsSpan(0, have), cipher.AsSpan(0, have), tag, Magic);
                to.Write(cipher, 0, have); to.Write(tag); hash.AppendData(now, 0, have); size += have;
                if (more == 0) return (size, hash.GetHashAndReset());
                (now, next) = (next, now); have = more;
            }
        }
        finally { CryptographicOperations.ZeroMemory(now); CryptographicOperations.ZeroMemory(next); }
    }

    /// <summary>Wyjątek IOException("damaged"), gdy choć jeden bajt się nie zgadza, brakuje końca albo coś dopisano.</summary>
    public static (long Size, byte[] Hash) Decrypt(Stream from, Stream to, byte[] key, CancellationToken ct)
    {
        using var aes = Gcm(key); using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        const int Part = Chunk + Tag;
#if WIN7
        private static AesGcm Gcm(ReadOnlySpan<byte> key) => new(key);
#else
        private static AesGcm Gcm(ReadOnlySpan<byte> key) => new(key, Tag);
#endif
        byte[] now = new byte[Part], next = new byte[Part], plain = new byte[Chunk]; var magic = new byte[Magic.Length]; long size = 0;
        if (from.ReadAtLeast(magic, magic.Length, false) != magic.Length || !magic.AsSpan().SequenceEqual(Magic)) throw new IOException("damaged");
        try
        {
            int have = from.ReadAtLeast(now, Part, false);
            for (long i = 0; ; i++)
            {
                ct.ThrowIfCancellationRequested();
                int more = have == Part ? from.ReadAtLeast(next, Part, false) : 0, length = have - Tag;
                if (length < 0) throw new IOException("damaged");
                try { aes.Decrypt(NonceOf(i, more == 0), now.AsSpan(0, length), now.AsSpan(length, Tag), plain.AsSpan(0, length), Magic); }
                catch (CryptographicException) { throw new IOException("damaged"); }
                to.Write(plain, 0, length); hash.AppendData(plain, 0, length); size += length;
                if (more == 0) return (size, hash.GetHashAndReset());
                (now, next) = (next, now); have = more;
            }
        }
        finally { CryptographicOperations.ZeroMemory(plain); }
    }

    // ───────── klucz awaryjny: 160 losowych bitów, 8 grup po 4 znaki bez liter mylonych z cyframi ─────────
    private const string Letters = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    public static string RecoveryText(byte[] raw)
    {
        var bits = new BigInteger(raw, true, true); var text = new char[32];
        for (int i = 31; i >= 0; i--) { text[i] = Letters[(int)(bits & 31)]; bits >>= 5; }
        return string.Join('-', Enumerable.Range(0, 8).Select(i => new string(text, i * 4, 4)));
    }

    /// <summary>Wybacza małe litery, spacje, brak kresek oraz O zamiast 0 i I albo L zamiast 1.</summary>
    public static byte[]? RecoveryBytes(string text)
    {
        var bits = BigInteger.Zero; int count = 0;
        foreach (var c in text.ToUpperInvariant())
        {
            if (c is '-' or '–' or '—' || char.IsWhiteSpace(c)) continue;
            int value = Letters.IndexOf(c switch { 'O' => '0', 'I' or 'L' => '1', _ => c });
            if (value < 0 || ++count > 32) return null;
            bits = (bits << 5) | value;
        }
        if (count != 32) return null;
        var raw = new byte[20]; var part = bits.ToByteArray(true, true); part.CopyTo(raw, 20 - part.Length);
        return raw;
    }
}
