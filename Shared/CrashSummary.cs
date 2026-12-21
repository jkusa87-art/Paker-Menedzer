using System;
using System.IO;
using System.Net.Http;
using System.Text.Json;

namespace Paker.Security;

/// <summary>Minimal crash summary; no device data, exception message, stack trace, paths or storage.</summary>
public static class CrashSummary
{
    public static string Category(Exception error) => error switch
    {
        OutOfMemoryException => "memory",
        UnauthorizedAccessException => "access",
        IOException => "io",
        HttpRequestException => "network",
        TimeoutException => "timeout",
        InvalidOperationException => "operation",
        _ => "unexpected"
    };

    public static string Build(Version? version, Exception error)
    {
        // Numeric assembly version only. Never serialize the exception itself.
        return JsonSerializer.Serialize(new
        {
            schema = "paker-crash-summary/1",
            app = "paker-menedzer",
            version = version?.ToString() ?? "unknown",
            platform = "Windows",
            category = Category(error)
        });
    }
}
