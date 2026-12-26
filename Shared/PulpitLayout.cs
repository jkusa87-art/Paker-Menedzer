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
        Frames = (Frames ?? new()).Where(f => f is { Id: not null, Places: not null, Items: not null }).ToList();
        foreach (var f in Frames) { f.Title ??= ""; f.Color ??= ""; f.Items.RemoveAll(i => i == null); foreach (var bad in f.Places.Where(p => p.Value is not { Length: 4 }).Select(p => p.Key).ToList()) f.Places.Remove(bad); }
        return this;
    }

    public PulpitLayout Copy() => new() { Frames = Frames.Select(f => f.Copy()).ToList(), Sizes = Sizes.ToDictionary(s => s.Key, s => s.Value.ToDictionary(c => c.Key, c => c.Value.ToArray(), StringComparer.OrdinalIgnoreCase)), Used = Used.ToList() };

    internal static int Distance(string key, int cols, int rows) { var p = key.Split('x'); return p.Length == 2 && int.TryParse(p[0], out var c) && int.TryParse(p[1], out var r) ? Math.Abs(c - cols) + Math.Abs(r - rows) : 1000; }

    private Dictionary<string, int[]>? Source(int cols, int rows)
    {
        if (Sizes.TryGetValue(Key(cols, rows), out var own)) return own;
        // układ ze starszej wersji ma pierwszeństwo, dopóki nie trafi na ekran, na którym cały się mieści
        if (Sizes.TryGetValue("*", out var old)) return old;
        // pierwszy raz w tym rozmiarze: punktem wyjścia jest najbardziej podobny
        return Sizes.OrderBy(s => Distance(s.Key, cols, rows)).ThenByDescending(s => Used.IndexOf(s.Key)).Select(s => s.Value).FirstOrDefault();
    }

    // ───────── ramki ─────────
    /// <summary>Ramka z tytułem, zajmuje prostokąt pól siatki. Zna swoje ikony po nazwie, więc trzyma je razem także na innym ekranie.</summary>
    public sealed class Frame
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N"); public string Title { get; set; } = ""; public string Color { get; set; } = "";
        public List<string> Items { get; set; } = new();
        /// <summary>„kolumny x rzędy” → [kolumna, rząd, szerokość, wysokość].</summary>
        public Dictionary<string, int[]> Places { get; set; } = new();
        public Frame Copy() => new() { Id = Id, Title = Title, Color = Color, Items = Items.ToList(), Places = Places.ToDictionary(p => p.Key, p => p.Value.ToArray()) };
    }
    public sealed record Area(Frame Frame, int X, int Y, int W, int H)
    {
        public bool Has(int x, int y) => x >= X && y >= Y && x < X + W && y < Y + H;
        public bool Hits(int x, int y, int w, int h) => x < X + W && X < x + w && y < Y + H && Y < y + h;
    }
    public List<Frame> Frames { get; set; } = new();

    /// <summary>Najbliższe wolne miejsce na prostokąt tej wielkości; null, gdy nie ma żadnego.</summary>
    private static (int X, int Y)? Room(List<Area> taken, int cols, int rows, int x, int y, int w, int h)
    {
        (int X, int Y)? best = null; int least = int.MaxValue;
        for (int c = 0; c + w <= cols; c++)
            for (int r = 0; r + h <= rows; r++) { int d = (c - x) * (c - x) + (r - y) * (r - y); if (d < least && !taken.Any(a => a.Hits(c, r, w, h))) { best = (c, r); least = d; } }
        return best;
    }

    /// <summary>Ramki na ekranie tej wielkości. Gdy brakuje miejsca, ramka się zmniejsza, a w ostateczności jej tu nie widać (ikony zostają).</summary>
    public List<Area> Areas(int cols, int rows, int room = int.MaxValue)
    {
        // room: kolumny, które zostały obok paska przewijania; zapisane miejsca należą do pełnego rozmiaru
        var key = Key(cols, rows); int all = cols; cols = Math.Min(cols, room); var result = new List<Area>();
        foreach (var f in Frames.OrderBy(f => f.Places.ContainsKey(key) ? 0 : 1))
        {
            var p = f.Places.GetValueOrDefault(key) ?? f.Places.OrderBy(s => Distance(s.Key, all, rows)).Select(s => s.Value).FirstOrDefault() ?? new[] { 0, 0, 2, 2 };
            foreach (var (w, h) in new[] { (p[2], p[3]), (Math.Min(p[2], 2), Math.Min(p[3], 2)), (Math.Min(p[2], 2), 1), (1, 1) })
            {
                int cw = Math.Clamp(w, 1, cols), ch = Math.Clamp(h, 1, rows);
                if (Room(result, cols, rows, p[0], p[1], cw, ch) is { } at) { result.Add(new Area(f, at.X, at.Y, cw, ch)); break; }
            }
        }
        return result;
    }

    public Frame AddFrame(string title, string color, int cols, int rows, int x, int y, int w, int h, IEnumerable<string> icons)
    {
        var f = new Frame { Title = title, Color = color }; var names = icons.ToHashSet(StringComparer.OrdinalIgnoreCase);
        w = Math.Clamp(w, 1, cols); h = Math.Clamp(h, 1, rows); var areas = Areas(cols, rows);
        var at = Room(areas, cols, rows, x, y, w, h);
        if (at == null) { w = h = 1; at = Room(areas, cols, rows, x, y, 1, 1) ?? throw new IOException("noroom"); }
        foreach (var other in Frames) other.Items.RemoveAll(names.Contains);
        f.Items.AddRange(names); f.Places[Key(cols, rows)] = new[] { at.Value.X, at.Value.Y, w, h }; Frames.Add(f); return f;
    }

    /// <summary>Przesuwa ramkę razem z ikonami albo zmienia jej rozmiar (wtedy ikony, które znalazły się w środku, zostają jej). false = nie ma tu miejsca.</summary>
    public bool ChangeFrame(Frame f, int cols, int rows, int x, int y, int w, int h, IReadOnlyDictionary<string, (int X, int Y)> cells)
    {
        var areas = Areas(cols, rows); var now = areas.FirstOrDefault(a => a.Frame == f);
        if (now == null || x < 0 || y < 0 || w < 1 || h < 1 || x + w > cols || y + h > rows || areas.Any(a => a.Frame != f && a.Hits(x, y, w, h))) return false;
        var next = new Area(f, x, y, w, h); var moved = cells.ToDictionary(c => c.Key, c => c.Value, StringComparer.OrdinalIgnoreCase);
        if (w == now.W && h == now.H) { foreach (var c in cells.Where(c => now.Has(c.Value.X, c.Value.Y))) moved[c.Key] = (c.Value.X + x - now.X, c.Value.Y + y - now.Y); }
        else
        {
            f.Items.RemoveAll(cells.ContainsKey);
            foreach (var name in cells.Where(c => next.Has(c.Value.X, c.Value.Y)).Select(c => c.Key)) { foreach (var o in Frames) o.Items.RemoveAll(i => i.Equals(name, StringComparison.OrdinalIgnoreCase)); f.Items.Add(name); }
        }
        f.Places[Key(cols, rows)] = new[] { x, y, w, h }; Keep(cols, rows, moved); return true;
    }

    /// <summary>Po ręcznym przeniesieniu ikon: należą do ramki, w której leżą.</summary>
    public void Settle(int cols, int rows, IReadOnlyDictionary<string, (int X, int Y)> cells, IEnumerable<string> moved)
    {
        var areas = Areas(cols, rows);
        foreach (var name in moved)
        {
            foreach (var f in Frames) f.Items.RemoveAll(i => i.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (cells.TryGetValue(name, out var c) && areas.FirstOrDefault(a => a.Has(c.X, c.Y)) is { } area) { area.Frame.Items.Add(name); if (area.Frame.Items.Count > 1000) area.Frame.Items.RemoveAt(0); }
        }
    }

    /// <summary>
    /// Miejsce każdej ikony. cols i rows to rozmiar ekranu, allCols i allRows – siatka z przewijaniem, gdy ikon jest więcej niż miejsc.
    /// blocked – pola zasłonięte karteczką, zegarem albo kalendarzem; ikona spod nich przechodzi na najbliższe wolne pole.
    /// </summary>
    public Dictionary<string, (int X, int Y)> Place(IReadOnlyList<string> keys, int cols, int rows, int allCols, int allRows, IReadOnlySet<(int, int)>? blocked = null)
    {
        var source = Source(cols, rows); var result = new Dictionary<string, (int, int)>(StringComparer.OrdinalIgnoreCase); var taken = new HashSet<(int, int)>();
        var areas = Areas(cols, rows, allCols); var owner = new Dictionary<string, Area>(StringComparer.OrdinalIgnoreCase);
        foreach (var a in areas) foreach (var i in a.Frame.Items) owner[i] = a;
        bool Blocked(int x, int y) => blocked != null && blocked.Contains((x, y));
        (int X, int Y)? Old(string key) => source != null && source.TryGetValue(key, out var c) && c[0] >= 0 && c[1] >= 0 && c[0] < allCols && c[1] < allRows ? (c[0], c[1]) : null;
        foreach (var key in keys)
            if (Old(key) is { } c && !Blocked(c.X, c.Y) && areas.FirstOrDefault(a => a.Has(c.X, c.Y)) == owner.GetValueOrDefault(key) && taken.Add(c)) result[key] = c;
        // ikony ramki: rzędami, w jej środku
        foreach (var key in keys)
            if (!result.ContainsKey(key) && owner.TryGetValue(key, out var a))
                for (int i = 0; i < a.W * a.H; i++) if (!Blocked(a.X + i % a.W, a.Y + i / a.W) && taken.Add((a.X + i % a.W, a.Y + i / a.W))) { result[key] = (a.X + i % a.W, a.Y + i / a.W); break; }
        var outside = new List<(int X, int Y)>(); var inside = new List<(int X, int Y)>(); var covered = new List<(int X, int Y)>();
        for (int n = 0; n < allCols * allRows; n++) { var spot = (n / allRows, n % allRows); if (!taken.Contains(spot)) (Blocked(spot.Item1, spot.Item2) ? covered : areas.Any(a => a.Has(spot.Item1, spot.Item2)) ? inside : outside).Add(spot); }
        foreach (var key in keys)
        {
            if (result.ContainsKey(key)) continue;
            var from = outside.Count > 0 ? outside : inside.Count > 0 ? inside : covered; var spot = from[0];
            // ikona wypchnięta przez ramkę albo karteczkę zostaje w okolicy, nowa idzie na pierwsze wolne pole
            if (Old(key) is { } old && !result.ContainsValue(old)) spot = from.MinBy(p => (p.X - old.X) * (p.X - old.X) + (p.Y - old.Y) * (p.Y - old.Y));
            from.Remove(spot); result[key] = spot;
        }
        return result;
    }

    /// <summary>Zapamiętuje układ dla tego rozmiaru. Zwraca false, gdy nic się nie zmieniło.</summary>
    public bool Keep(int cols, int rows, IReadOnlyDictionary<string, (int X, int Y)> cells)
    {
        var key = Key(cols, rows); var before = Sizes.GetValueOrDefault(key); bool fresh = false;
        foreach (var a in Areas(cols, rows)) if (!a.Frame.Places.ContainsKey(key)) { a.Frame.Places[key] = new[] { a.X, a.Y, a.W, a.H }; fresh = true; }
        if (!fresh && before != null && cells.All(c => before.TryGetValue(c.Key, out var b) && b[0] == c.Value.X && b[1] == c.Value.Y) && Used.LastOrDefault() == key) return false;
        var taken = cells.Values.ToHashSet();
        // ikona, której teraz nie ma (np. w koszu), pamięta miejsce, dopóki nie zajmie go inna
        var next = (before ?? Source(cols, rows) ?? new()).Where(b => !cells.ContainsKey(b.Key) && !taken.Contains((b.Value[0], b.Value[1]))).TakeLast(300).ToDictionary(b => b.Key, b => b.Value.ToArray(), StringComparer.OrdinalIgnoreCase);
        foreach (var (name, cell) in cells) next[name] = new[] { cell.X, cell.Y };
        Sizes[key] = next; Used.Remove(key); Used.Add(key);
        if (Sizes.TryGetValue("*", out var old) && old.Values.All(c => c[0] < cols && c[1] < rows)) Sizes.Remove("*");
        while (Used.Count > MaxSizes) { Sizes.Remove(Used[0]); foreach (var f in Frames) if (f.Places.Count > 1) f.Places.Remove(Used[0]); Used.RemoveAt(0); }
        return true;
    }

    public void Rename(string from, string to)
    {
        foreach (var cells in Sizes.Values) if (cells.Remove(from, out var cell)) cells[to] = cell;
        foreach (var f in Frames) if (f.Items.FindIndex(i => i.Equals(from, StringComparison.OrdinalIgnoreCase)) is >= 0 and var i) f.Items[i] = to;
    }

    /// <summary>Uporządkowanie ikon: dotyczy tylko bieżącego rozmiaru.</summary>
    public void Reset(int cols, int rows) => Sizes[Key(cols, rows)] = new(StringComparer.OrdinalIgnoreCase);
}
