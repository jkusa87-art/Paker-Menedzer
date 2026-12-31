using System.Diagnostics;

namespace PakerMenedzer;

/// <summary>Zamyka otwarty program przed aktualizacją. Program, który trzyma pracę użytkownika, najpierw sam ją zapisuje
/// (desktop/wznowienie.js w repozytoriach programów), a po aktualizacji otwiera się z tym samym.</summary>
internal static class AppClose
{
    // Bez obsługi zapisu nie wolno ich zabijać: przepadłaby praca albo przerwałaby się operacja na dysku, płycie czy drukarce.
    private static readonly HashSet<string> Careful = new(StringComparer.OrdinalIgnoreCase)
    {
        "office", "recorder", "audio-discs", "partition-tools", "disk-tools",
        "file-recovery", "file-manager-ai", "backup", "phone-backup", "clouds", "downloads", "printer-service", "system-repair", "scan", "paker", "drivers", "cleaner-pro", "security",
    };

    // Te programy zapisują pracę same, ale dopiero od podanej wersji. Starszej, jeszcze zainstalowanej, nadal nie wolno zabić.
    private static readonly Dictionary<string, Version> SavesSince = new(StringComparer.OrdinalIgnoreCase)
    {
        ["photo"] = new(2, 0, 21), ["mail"] = new(0, 14, 1), ["invoices"] = new(0, 2, 10), ["pdf-editor"] = new(0, 22, 1), ["pdf-reader"] = new(0, 11, 31),
    };
    private static bool Protected(string id, Version? installed) => Careful.Contains(id) || (SavesSince.TryGetValue(id, out var since) && (installed == null || installed < since));

    internal static string Folder => Environment.GetEnvironmentVariable("PAKER_WZNOWIENIE") is { Length: > 0 } test ? test
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Paker", "aktualizacja");

    private static bool Listens(string exe) => File.Exists(Path.Combine(Folder, Path.GetFileNameWithoutExtension(exe) + ".gotowy"));

    /// <summary>Program otwarty, trzyma pracę i nie umie jej jeszcze sam zapisać: nie ma sensu nawet pobierać aktualizacji.</summary>
    public static bool Blocked(string id, string? exe, Version? installed) => exe != null && Protected(id, installed) && Setup.IsRunning(exe) && !Listens(exe);

    /// <summary>true = programu już nie ma albo zamknie go instalator; false = trzeba go zostawić w spokoju.</summary>
    public static async Task<bool> CloseAsync(string id, string? exe, Version? installed, int seconds = 25)
    {
        if (exe == null || !Setup.IsRunning(exe)) return true;
        var name = Path.GetFileNameWithoutExtension(exe);
        if (Listens(exe))
        {
            var request = Path.Combine(Folder, $"{name}-{Guid.NewGuid():N}.zamknij");
            try { File.WriteAllText(request, ""); }
            catch { return !Protected(id, installed); }
            try
            {
                for (var until = Stopwatch.StartNew(); until.Elapsed.TotalSeconds < seconds;)
                {
                    await Task.Delay(200);
                    if (!Setup.IsRunning(exe)) return true;
                    if (!File.Exists(request)) { await Task.Delay(1500); return !Setup.IsRunning(exe); } // odmowa albo właśnie się kończy
                }
                return false;
            }
            finally { try { File.Delete(request); } catch { } }
        }
        if (Protected(id, installed)) return false;
        // Reszta nie ma czego zapisywać. Część starszych instalatorów odmawia pracy przy otwartym programie (kod 2), więc zamykamy go tutaj.
        foreach (var p in Process.GetProcessesByName(name))
            using (p)
                try { if (string.Equals(p.MainModule?.FileName, exe, StringComparison.OrdinalIgnoreCase)) { p.Kill(); p.WaitForExit(5000); } }
                catch { /* uruchomiony jako administrator: zamknie go instalator */ }
        return true;
    }
}
