using System.Diagnostics;

namespace PakerMenedzer;

/// <summary>Zamyka otwarty program przed aktualizacją. Program, który trzyma pracę użytkownika, najpierw sam ją zapisuje
/// (desktop/wznowienie.js w repozytoriach programów), a po aktualizacji otwiera się z tym samym.</summary>
internal static class AppClose
{
    // Bez obsługi zapisu nie wolno ich zabijać: przepadłaby praca albo przerwałaby się operacja na dysku, płycie czy drukarce.
    // Nowy program z pracą użytkownika trafia tutaj, a po wdrożeniu standardu (STANDARD.md, „Aktualizacja otwartego programu”) do SavesSince.
    // „security” Menedżer na razie tylko pokazuje: instaluje się ze strony.
    private static readonly HashSet<string> Careful = new(StringComparer.OrdinalIgnoreCase) { "security" };

    // Te programy zapisują pracę same albo odmawiają, gdy coś trwa, ale dopiero od podanej wersji. Starszej, jeszcze zainstalowanej, nadal nie wolno zabić.
    private static readonly Dictionary<string, Version> SavesSince = new(StringComparer.OrdinalIgnoreCase)
    {
        ["photo"] = new(2, 0, 21), ["mail"] = new(0, 14, 1), ["invoices"] = new(0, 2, 10), ["pdf-editor"] = new(0, 22, 1), ["pdf-reader"] = new(0, 11, 31),
        ["office"] = new(0, 65, 61), ["scan"] = new(0, 3, 26), ["recorder"] = new(1, 1, 20), ["downloads"] = new(0, 7, 8), ["audio-discs"] = new(1, 7, 21),
        ["partition-tools"] = new(0, 3, 32), ["disk-tools"] = new(0, 2, 35), ["file-recovery"] = new(0, 9, 2), ["file-manager-ai"] = new(0, 17, 2),
        ["backup"] = new(0, 1, 22), ["phone-backup"] = new(1, 13, 12), ["clouds"] = new(0, 9, 4), ["printer-service"] = new(0, 17, 3),
        ["system-repair"] = new(0, 4, 3), ["paker"] = new(1, 8, 39), ["drivers"] = new(0, 3, 16), ["cleaner-pro"] = new(1, 5, 6),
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
