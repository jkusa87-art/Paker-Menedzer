namespace Paker.Desktop;

/// <summary>
/// „Zrób z tym plikiem”: czynności, które programy Paker umieją wykonać na pliku wskazanym na Pulpicie.
/// Jedna lista dla Windows i Linuxa; programy dostają plik tak samo jak z menu systemu.
/// </summary>
public static class PulpitZadania
{
    /// <param name="App">program z katalogu</param>
    /// <param name="Windows">przełącznik przed plikami na Windows; "" = bez przełącznika, null = na Windows niedostępne</param>
    /// <param name="Linux">to samo na Linuksie</param>
    /// <param name="Many">program przyjmuje kilka plików naraz</param>
    /// <param name="Kinds">rozszerzenia; pusta lista = każdy plik, także folder</param>
    public sealed record Zadanie(string App, string Pl, string En, string? Windows, string? Linux, bool Many, params string[] Kinds)
    {
        public string? Switch(bool windows) => windows ? Windows : Linux;
        public string[] Args(bool windows, IEnumerable<string> paths) => Switch(windows) is { Length: > 0 } s ? paths.Prepend(s).ToArray() : paths.ToArray();
    }

    private static readonly string[] Zdjecia = { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".webp" },
        Dokumenty = { ".docx", ".odt", ".xlsx", ".ods", ".pptx", ".odp", ".rtf", ".txt" },
        Dzwieki = { ".mp3", ".flac", ".wav", ".m4a", ".aac", ".ogg", ".opus", ".wma" },
        Filmy = { ".mp4", ".mkv", ".avi", ".mov", ".webm" },
        Archiwa = { ".zip", ".rar", ".7z", ".tar", ".gz" };

    public static readonly Zadanie[] Wszystkie =
    {
        new("pdf-editor", "Popraw lub podpisz PDF", "Edit or sign the PDF", "", "", false, ".pdf"),
        new("print-to-pdf", "Połącz w jeden PDF", "Merge into one PDF", "", null, true, ".pdf"),
        new("photo", "Popraw zdjęcie", "Edit the photo", "", "", false, Zdjecia),
        new("print-to-pdf", "Zamień na PDF", "Convert to PDF", "", null, true, Zdjecia.Concat(Dokumenty).ToArray()),
        new("audio-discs", "Zmień format dźwięku", "Convert the audio", "--convert", "--convert", true, Dzwieki),
        new("audio-discs", "Wyciągnij dźwięk z filmu", "Extract the audio from the video", "--convert", "--convert", true, Filmy),
        new("audio-discs", "Nagraj na płytę", "Burn to disc", "--burn", "--burn", false, ".iso"),
        new("paker", "Rozpakuj do folderu", "Extract to a folder", "/extract-folder", "--extract-folder", true, Archiwa),
        new("paker", "Spakuj do ZIP", "Pack into a ZIP", "/zip", "--zip", true),
        new("paker", "Wyślij na inne urządzenie", "Send to another device", "/send", null, true),
    };

    /// <summary>Tyle znaków ścieżek bezpiecznie mieści się w poleceniu uruchamiającym program.</summary>
    private const int Limit = 8000;

    /// <summary>Czynności wspólne dla wszystkich wskazanych plików. Folder można tylko spakować albo wysłać.</summary>
    public static List<Zadanie> For(IReadOnlyCollection<(string Path, bool Folder)> picked, bool windows)
    {
        if (picked.Count == 0 || picked.Sum(p => p.Path.Length + 3) > Limit) return new();
        bool Fits(Zadanie z, (string Path, bool Folder) p)
        {
            var kind = p.Folder ? "" : Path.GetExtension(p.Path).ToLowerInvariant();
            // archiwum się rozpakowuje, a nie pakuje drugi raz
            return z.Kinds.Length > 0 ? z.Kinds.Contains(kind) : z.Pl != "Spakuj do ZIP" || !Archiwa.Contains(kind);
        }
        return Wszystkie.Where(z => z.Switch(windows) != null && (z.Many || picked.Count == 1) && picked.All(p => Fits(z, p))
            && !(z.Pl == "Połącz w jeden PDF" && picked.Count < 2)).ToList();
    }
}
