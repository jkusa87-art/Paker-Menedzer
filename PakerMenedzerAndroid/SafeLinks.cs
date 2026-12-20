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
        var extension = Path.GetExtension(path).ToLowerInvariant();
        return extension is "" or ".html" or ".htm" or ".png" or ".jpg" or ".jpeg" or ".webp" or ".svg" or ".gif" or ".ico";
    }

    internal static bool IsFeedback(string? value) =>
        ReleaseIntegrity.IsHttps(value) && Uri.TryCreate(value, UriKind.Absolute, out var u)
        && u.Host == "github.com" && u.AbsolutePath == "/jkusa87-art/Paker-Menedzer/issues/new";
}
