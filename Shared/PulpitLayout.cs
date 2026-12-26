namespace Paker.Desktop;

/// <summary>
/// Miejsca ikon osobno dla każdego rozmiaru pulpitu (liczba kolumn i rzędów). Zmiana monitora, rozdzielczości albo rozmiaru okna
/// nie rusza układu zapisanego dla innego rozmiaru, a nowy plik nie przesuwa ikon, które już mają swoje miejsce.
/// </summary>
public sealed class PulpitLayout
{
    private const int MaxSizes = 12;
    /// <summary>„kolumny x rzędy” → nazwa ikony → [kolumna, rząd]. Klucz „*” to układ z wersji sprzed 1.2.55.</summary>
    public Dictionary<string, Dictionary<string, int[]>> Sizes { get; set; } = new();
    /// <summary>Rozmiary od najdawniej używanego.</summary>
    public List<string> Used { get; set; } = new();

    private static string Key(int cols, int rows) => cols + "x" + rows;

    /// <summary>Porządkuje dane wczytane z pliku.</summary>
    public PulpitLayout Clean()
    {
        Sizes = (Sizes ?? new()).Where(s => s.Value != null).ToDictionary(s => s.Key, s => new Dictionary<string, int[]>(s.Value.Where(c => c.Value is { Length: 2 }), StringComparer.OrdinalIgnoreCase));
        Used = (Used ?? new()).Where(Sizes.ContainsKey).Distinct().ToList();
        return this;
    }

    public PulpitLayout Copy() => new() { Sizes = Sizes.ToDictionary(s => s.Key, s => s.Value.ToDictionary(c => c.Key, c => c.Value.ToArray(), StringComparer.OrdinalIgnoreCase)), Used = Used.ToList() };

    private Dictionary<string, int[]>? Source(int cols, int rows)
    {
        if (Sizes.TryGetValue(Key(cols, rows), out var own)) return own;
        // układ ze starszej wersji ma pierwszeństwo, dopóki nie trafi na ekran, na którym cały się mieści
        if (Sizes.TryGetValue("*", out var old)) return old;
        // pierwszy raz w tym rozmiarze: punktem wyjścia jest najbardziej podobny
        int Distance(string key) { var p = key.Split('x'); return p.Length == 2 && int.TryParse(p[0], out var c) && int.TryParse(p[1], out var r) ? Math.Abs(c - cols) + Math.Abs(r - rows) : 1000; }
        return Sizes.OrderBy(s => Distance(s.Key)).ThenByDescending(s => Used.IndexOf(s.Key)).Select(s => s.Value).FirstOrDefault();
    }

    /// <summary>Miejsce każdej ikony. cols i rows to rozmiar ekranu, allCols i allRows – siatka z przewijaniem, gdy ikon jest więcej niż miejsc.</summary>
    public Dictionary<string, (int X, int Y)> Place(IReadOnlyList<string> keys, int cols, int rows, int allCols, int allRows)
    {
        var source = Source(cols, rows); var result = new Dictionary<string, (int, int)>(StringComparer.OrdinalIgnoreCase); var taken = new HashSet<(int, int)>();
        foreach (var key in keys)
            if (source != null && source.TryGetValue(key, out var c) && c[0] >= 0 && c[1] >= 0 && c[0] < allCols && c[1] < allRows && taken.Add((c[0], c[1]))) result[key] = (c[0], c[1]);
        int n = 0;
        foreach (var key in keys)
        {
            if (result.ContainsKey(key)) continue;
            (int, int) spot;
            do { spot = (n / allRows, n % allRows); n++; } while (!taken.Add(spot));
            result[key] = spot;
        }
        return result;
    }

    /// <summary>Zapamiętuje układ dla tego rozmiaru. Zwraca false, gdy nic się nie zmieniło.</summary>
    public bool Keep(int cols, int rows, IReadOnlyDictionary<string, (int X, int Y)> cells)
    {
        var key = Key(cols, rows); var before = Sizes.GetValueOrDefault(key);
        if (before != null && cells.All(c => before.TryGetValue(c.Key, out var b) && b[0] == c.Value.X && b[1] == c.Value.Y) && Used.LastOrDefault() == key) return false;
        var taken = cells.Values.ToHashSet();
        // ikona, której teraz nie ma (np. w koszu), pamięta miejsce, dopóki nie zajmie go inna
        var next = (before ?? Source(cols, rows) ?? new()).Where(b => !cells.ContainsKey(b.Key) && !taken.Contains((b.Value[0], b.Value[1]))).TakeLast(300).ToDictionary(b => b.Key, b => b.Value.ToArray(), StringComparer.OrdinalIgnoreCase);
        foreach (var (name, cell) in cells) next[name] = new[] { cell.X, cell.Y };
        Sizes[key] = next; Used.Remove(key); Used.Add(key);
        if (Sizes.TryGetValue("*", out var old) && old.Values.All(c => c[0] < cols && c[1] < rows)) Sizes.Remove("*");
        while (Used.Count > MaxSizes) { Sizes.Remove(Used[0]); Used.RemoveAt(0); }
        return true;
    }

    public void Rename(string from, string to)
    {
        foreach (var cells in Sizes.Values) if (cells.Remove(from, out var cell)) cells[to] = cell;
    }

    /// <summary>Uporządkowanie ikon: dotyczy tylko bieżącego rozmiaru.</summary>
    public void Reset(int cols, int rows) => Sizes[Key(cols, rows)] = new(StringComparer.OrdinalIgnoreCase);
}
