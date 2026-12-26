using System.Text.Json;

namespace Paker.Desktop;

/// <summary>Karteczka, zegar albo kalendarz na Pulpicie. Wymiary w pikselach przy skali 100%.</summary>
public sealed class PulpitExtra
{
    public const string Note = "karteczka", Clock = "zegar", Calendar = "kalendarz";
    public string Id { get; set; } = Guid.NewGuid().ToString("N"); public string Kind { get; set; } = Note; public string Color { get; set; } = ""; public string Text { get; set; } = ""; public bool Hands { get; set; }
    /// <summary>„kolumny x rzędy” → [x, y, szerokość, wysokość, szerokość ekranu, wysokość ekranu]. Osobno dla każdego rozmiaru, jak ikony.</summary>
    public Dictionary<string, int[]> Places { get; set; } = new();

    public (int W, int H) Default => Kind switch { Clock => Hands ? (190, 190) : (240, 104), Calendar => (252, 244), _ => (208, 180) };
    public (int W, int H) Least => Kind == Note ? (130, 90) : Default;

    /// <summary>Miejsce na tym ekranie; null, gdy się nie mieści. Na nowym ekranie zachowuje odległość od bliższej krawędzi.</summary>
    public (int X, int Y, int W, int H)? At(int cols, int rows, int width, int height)
    {
        var p = Places.GetValueOrDefault(cols + "x" + rows) ?? Places.OrderBy(s => PulpitLayout.Distance(s.Key, cols, rows)).Select(s => s.Value).FirstOrDefault();
        var (lw, lh) = Least; if (lw > width || lh > height) return null;
        if (p == null) return (Math.Max(0, width - Default.W - 16), 16, Math.Min(Default.W, width), Math.Min(Default.H, height));
        int w = Kind == Note ? Math.Clamp(p[2], lw, width) : lw, h = Kind == Note ? Math.Clamp(p[3], lh, height) : lh;
        int x = p[0] + p[2] / 2 > p[4] / 2 ? width - (p[4] - p[0]) + (p[2] - w) : p[0], y = p[1] + p[3] / 2 > p[5] / 2 ? height - (p[5] - p[1]) + (p[3] - h) : p[1];
        return (Math.Clamp(x, 0, width - w), Math.Clamp(y, 0, height - h), w, h);
    }

    public void Put(int cols, int rows, int x, int y, int w, int h, int width, int height)
    {
        var key = cols + "x" + rows; if (Places.Count >= 12 && !Places.ContainsKey(key)) Places.Remove(Places.Keys.First());
        Places[key] = new[] { x, y, w, h, width, height };
    }
}

/// <summary>Plik z karteczkami. Obok leży poprzednia wersja, bo utrata notatek boli bardziej niż utrata ustawień.</summary>
public sealed class PulpitExtras
{
    private readonly string file; private string saved = "";
    public List<PulpitExtra> List { get; private set; } = new();

    public PulpitExtras(string file)
    {
        this.file = file; bool broken = false;
        foreach (var f in new[] { file, file + ".bak" })
            try
            {
                if (!File.Exists(f)) continue;
                var text = File.ReadAllText(f); var list = JsonSerializer.Deserialize<List<PulpitExtra>>(text) ?? throw new JsonException();
                List = list.Where(e => e is { Id: not null, Kind: PulpitExtra.Note or PulpitExtra.Clock or PulpitExtra.Calendar, Places: not null }).ToList();
                foreach (var e in List) { e.Text ??= ""; e.Color ??= ""; foreach (var bad in e.Places.Where(p => p.Value is not { Length: 6 }).Select(p => p.Key).ToList()) e.Places.Remove(bad); }
                saved = broken ? "" : text; return;
            }
            // uszkodzonego pliku nie nadpisujemy: da się z niego jeszcze odczytać tekst
            catch (JsonException) { broken = true; if (f == file) try { File.Copy(file, file + ".uszkodzony", true); } catch (IOException) { } }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public void Save()
    {
        var text = JsonSerializer.Serialize(List); if (text == saved) return;
        File.WriteAllText(file + ".tmp", text);
        if (saved.Length > 0 && File.Exists(file)) File.Copy(file, file + ".bak", true);
        File.Move(file + ".tmp", file, true); saved = text;
    }
}
