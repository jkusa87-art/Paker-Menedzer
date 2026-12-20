using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Paker.Assistant.Connect;

/// <summary>Experimental signed metadata and exact byte verification. No file opening, process launch, network or trust store.
/// Only the trusted host may supply the pinned publisher public key and expected app/version.
/// Success does NOT authenticate a running process or allow executing an installed binary.</summary>
public static class ConnectManifest
{
    private static readonly HashSet<string> Supported = new(StringComparer.Ordinal) { "cleaner-pro", "system-repair", "security" };
    private static readonly HashSet<string> Fields = new(StringComparer.Ordinal) { "schema","appId","platform","version","protocol","artifactSha256","artifactBytes","issuedAt","expiresAt" };
    private const long MaxArtifact = 512L * 1024 * 1024;
    private const long MaxLifetime = 30L * 24 * 60 * 60;
    private static bool ValidVersion(string v) => Regex.IsMatch(v, @"\A[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5}\z");
    public static bool Verify(ReadOnlySpan<byte> manifest, ReadOnlySpan<byte> signature, RSA pinnedKey,
        string expectedApp, string expectedVersion, Stream artifact, DateTimeOffset now)
    {
        if (manifest.Length is < 2 or > 4096 || signature.Length is < 256 or > 1024
            || !Supported.Contains(expectedApp) || !ValidVersion(expectedVersion)) return false;
        try
        {
            if (pinnedKey.KeySize < 2048 || !artifact.CanRead || !artifact.CanSeek || artifact.Position != 0) return false;
            // Signature is over exact bytes; no reserialization ambiguities. A real pinned key is NOT bundled yet.
            if (!pinnedKey.VerifyData(manifest, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pss)) return false;
            using var doc = JsonDocument.Parse(manifest.ToArray(), new JsonDocumentOptions { MaxDepth = 4 });
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return false;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in root.EnumerateObject()) if (!Fields.Contains(p.Name) || !seen.Add(p.Name)) return false;
            if (seen.Count != Fields.Count) return false;
            if (root.GetProperty("schema").GetInt32() != 1 || root.GetProperty("protocol").GetInt32() != 1
                || root.GetProperty("appId").GetString() != expectedApp || root.GetProperty("version").GetString() != expectedVersion
                || root.GetProperty("platform").GetString() != "windows") return false;
            var digest = root.GetProperty("artifactSha256").GetString();
            if (digest is null || !Regex.IsMatch(digest, @"\A[a-f0-9]{64}\z")) return false;
            long length = root.GetProperty("artifactBytes").GetInt64();
            long issued = root.GetProperty("issuedAt").GetInt64(), expiry = root.GetProperty("expiresAt").GetInt64();
            long t = now.ToUnixTimeSeconds();
            if (length <= 0 || length > MaxArtifact || length != artifact.Length || issued < 0 || issued > t
                || expiry <= t || expiry-issued > MaxLifetime) return false;
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            byte[] buffer = new byte[65536]; long consumed = 0;
            while (true)
            {
                int n = artifact.Read(buffer, 0, (int)Math.Min(buffer.Length, length-consumed+1));
                if (n == 0) break;
                consumed += n; if (consumed > length) return false;
                hash.AppendData(buffer, 0, n);
            }
            return consumed == length && artifact.Length == length
                && CryptographicOperations.FixedTimeEquals(hash.GetHashAndReset(), Convert.FromHexString(digest));
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException or IOException or CryptographicException or NotSupportedException or ArgumentException)
        { return false; }
    }
}
