using Paker.Security;

namespace PakerMenedzer.Droid;

/// <summary>Web navigation is for publisher pages, not executable downloads or installer hand-off.</summary>
internal static class SafeLinks
{
    internal static bool IsPublisherPage(string? value)
    {
        if (!ReleaseIntegrity.IsHttps(value) || !Uri.TryCreate(value, UriKind.Absolute, out var u)
            || u.Host != "jkusa87-art.github.io" || u.Query.Length != 0) return false;
        // Allow normal pages and image assets; never direct executable/package links.
        var path = Uri.UnescapeDataString(u.AbsolutePath);
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0) return path == "/";
        // Only ordinary publisher page paths. Reject encoded separators, dot directories and paths with executable suffixes followed by a slash.
        if (path.Contains('\\') || path.Contains('%') || u.AbsolutePath.Contains("%", StringComparison.Ordinal) || path.Contains("//")) return false;
        for (int i = 0; i < segments.Length; i++)
        {
            var segment = segments[i];
            var extension = Path.GetExtension(segment).ToLowerInvariant();
            if (i < segments.Length - 1 || path.EndsWith('/'))
            {
                if (extension.Length != 0) return false;
            }
            else if (extension is not ("" or ".html" or ".htm" or ".png" or ".jpg" or ".jpeg" or ".webp" or ".svg" or ".gif" or ".ico")) return false;
            var stem = extension.Length == 0 ? segment : segment[..^extension.Length];
            if (stem.Length == 0 || !stem.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')) return false;
        }
        return true;
    }

    internal static bool IsFeedback(string? value) =>
        ReleaseIntegrity.IsHttps(value) && Uri.TryCreate(value, UriKind.Absolute, out var u)
        && u.Host == "github.com" && u.AbsolutePath == "/jkusa87-art/Paker-Menedzer/issues/new";
}
