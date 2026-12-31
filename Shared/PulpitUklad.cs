namespace Paker.Desktop;

/// <summary>Układanie ikon na siatce, wspólne dla Windows i Linuxa.</summary>
public static class PulpitUklad
{
    public sealed record Icon(string Key, string Title, bool Folder, bool App);

    /// <summary>Miejsca systemowe na początku, kosz na końcu. Rodzaj: foldery, programy, potem pliki według rozszerzenia.</summary>
    public static List<string> Sort(IEnumerable<Icon> icons, bool byKind) => icons.OrderBy(i => i.Key == ":kosz" ? 2 : i.Key.StartsWith(':') ? 0 : 1)
        .ThenBy(i => i.Key.StartsWith(':') || !byKind ? 0 : i.Folder ? 0 : i.App ? 1 : 2).ThenBy(i => i.Key.StartsWith(':') || !byKind || i.Folder || i.App ? "" : Path.GetExtension(i.Key).ToLowerInvariant(), StringComparer.Ordinal)
        .ThenBy(i => i.Key.StartsWith(':') ? "" : PulpitSearch.Plain(i.Title), StringComparer.Ordinal).ThenBy(i => i.Title, StringComparer.Ordinal).Select(i => i.Key).ToList();

    /// <summary>Kolejne wolne pola kolumnami, z pominięciem ramek i zasłoniętych miejsc. Ikony spoza listy zostają tam, gdzie są.</summary>
    public static Dictionary<string, (int X, int Y)> Fill(IReadOnlyList<string> order, IReadOnlyDictionary<string, (int X, int Y)> now, IReadOnlyList<PulpitLayout.Area> areas, IReadOnlySet<(int, int)> covered, int cols, int rows)
    {
        var moving = order.ToHashSet(StringComparer.OrdinalIgnoreCase); var next = now.Where(c => !moving.Contains(c.Key)).ToDictionary(c => c.Key, c => c.Value, StringComparer.OrdinalIgnoreCase); var taken = next.Values.ToHashSet();
        int n = 0; foreach (var key in order) { while (n < cols * rows && (taken.Contains((n / rows, n % rows)) || covered.Contains((n / rows, n % rows)) || areas.Any(a => a.Has(n / rows, n % rows)))) n++; next[key] = n < cols * rows ? (n / rows, n++ % rows) : now.GetValueOrDefault(key); }
        return next;
    }

    /// <summary>Skróty do folderów z nazwami kategorii; istniejący folder o tej nazwie jest używany dalej.</summary>
    public static void Tidy(PulpitStore store, IEnumerable<(string Title, List<string> Paths)> groups)
    {
        foreach (var (title, paths) in groups) { var name = PulpitStore.SafeName(title); var box = Path.Combine(store.Root, name); if (!Directory.Exists(box)) box = store.NewFolder(store.Root, name); foreach (var p in paths) store.Move(p, box); }
    }
}
