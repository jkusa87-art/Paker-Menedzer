using System;
using System.Text.RegularExpressions;

namespace Paker.Security;

/// <summary>Fixed-origin link to the local-only feedback form. No diagnostics, user text, or inventory.</summary>
public static class FeedbackLink
{
    private const string Portal = "https://jkusa87-art.github.io/feedback/index.html";
    public static string Build(string? app, string? version, string? platform, string? language)
    {
        var result = Portal + "#lang=" + (language == "pl" ? "pl" : "en");
        if (app != null && Regex.IsMatch(app, @"\A[A-Za-z0-9][A-Za-z0-9._ -]{0,79}\z"))
            result += "&app=" + Uri.EscapeDataString(app);
        if (version != null && Regex.IsMatch(version, @"\A[A-Za-z0-9][A-Za-z0-9.+_-]{0,39}\z"))
            result += "&version=" + Uri.EscapeDataString(version);
        if (platform is "Windows" or "Android" or "Linux" or "macOS" or "iOS" or "Web" or "Other")
            result += "&platform=" + Uri.EscapeDataString(platform);
        return result;
    }
}
