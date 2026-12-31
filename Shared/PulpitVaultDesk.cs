using System.Collections.Concurrent;
using System.Text.Json;

namespace Paker.Desktop;

/// <summary>
/// Pliki z Sejfu otwarte w zwykłych programach. Program (np. Word) potrzebuje odszyfrowanego pliku, więc kopia trafia na chwilę do prywatnego folderu użytkownika;
/// zapisane zmiany wracają do Sejfu, a kopia znika przy zamknięciu. Spis leży obok na dysku, więc po awarii niczego nie gubimy: niezapisane zmiany wracają do Sejfu po następnym otwarciu.
/// </summary>
public sealed class VaultDesk
{
    private sealed class Entry { public string Item { get; set; } = ""; public string Blob { get; set; } = ""; public long Size { get; set; } public long Ticks { get; set; } }
    private sealed class Box { public string Vault { get; set; } = ""; public string Parent { get; set; } = ""; public Dictionary<string, Entry> Files { get; set; } = new(); }

    private readonly string root; private readonly object gate = new();
    private readonly ConcurrentDictionary<string, Box> boxes = new(); // nazwa folderu → spis

    public VaultDesk(string root)
    {
        this.root = root; Directory.CreateDirectory(root);
        foreach (var dir in Directory.GetDirectories(root))
        {
            var name = Path.GetFileName(dir);
            try { if (JsonSerializer.Deserialize<Box>(File.ReadAllText(Path.Combine(root, name + ".json"))) is { Files: not null } b) boxes[name] = b; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { }
            // folder bez spisu powstał tuż przed awarią i jest tylko kopią
            if (!boxes.ContainsKey(name)) try { Directory.Delete(dir, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        // po poprzednim uruchomieniu zostają tylko kopie ze zmianami, których nie ma jeszcze w Sejfie
        foreach (var name in boxes.Keys.ToList()) if (!Changed(name)) Remove(name);
    }

    private string Dir(string box) => Path.Combine(root, box);
    private void Save(string box) { var path = Path.Combine(root, box + ".json"); File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(boxes[box])); File.Move(path + ".tmp", path, true); }
    private static bool Same(Entry e, FileInfo f) => e.Size == f.Length && e.Ticks == f.LastWriteTimeUtc.Ticks;

    /// <summary>Pliki użytkownika w folderze roboczym: otwarty plik i to, co program zapisał obok („Zapisz jako”).</summary>
    private IEnumerable<FileInfo> Files(string box) => new DirectoryInfo(Dir(box)).EnumerateFiles().Where(f => !PulpitSync.Temporary(f.Name) && (f.Attributes & FileAttributes.Hidden) == 0 && PulpitStore.ValidName(f.Name));

    private bool Changed(string box)
    {
        try { return Files(box).Any(f => !boxes[box].Files.TryGetValue(f.Name, out var e) || !Same(e, f)) || Directory.GetDirectories(Dir(box)).Length > 0; }
        catch (DirectoryNotFoundException) { return false; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return true; }
    }

    /// <summary>Usuwa odszyfrowaną kopię, o ile żaden program jej nie trzyma.</summary>
    private bool Remove(string box)
    {
        try
        {
            if (Directory.Exists(Dir(box)))
            {
                if (Held(Dir(box))) return false;
                var all = new DirectoryInfo(Dir(box)).GetFiles("*", SearchOption.AllDirectories);
                // najpierw sprawdzamy wszystkie, żeby nie usunąć połowy
                foreach (var f in all) { if (f.IsReadOnly) f.IsReadOnly = false; using var _ = new FileStream(f.FullName, FileMode.Open, FileAccess.ReadWrite, FileShare.None); }
                Directory.Delete(Dir(box), true);
            }
            File.Delete(Path.Combine(root, box + ".json")); boxes.TryRemove(box, out _); return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    /// <summary>
    /// Linux pozwala usunąć plik, który inny program ma otwarty, i zapis przepadłby bez śladu. Dlatego sprawdzamy to sami:
    /// otwarte pliki programów tego użytkownika i pliki blokady LibreOffice („.~lock.nazwa#”).
    /// </summary>
    private static bool Held(string dir)
    {
        if (!OperatingSystem.IsLinux()) return false;
        if (Directory.EnumerateFiles(dir, ".~lock.*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0 }).Any()) return true;
        foreach (var process in Directory.EnumerateDirectories("/proc").Where(p => int.TryParse(Path.GetFileName(p), out var id) && id != Environment.ProcessId))
            try { foreach (var fd in Directory.EnumerateFileSystemEntries(process + "/fd")) if (new FileInfo(fd).LinkTarget is { } to && to.StartsWith(dir + "/", StringComparison.Ordinal)) return true; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // cudzy albo właśnie zakończony program
        return false;
    }

    // bez blokady: pyta o to okno programu, a w tle może akurat trwać otwieranie dużego pliku
    public int Count(string vault) => boxes.Values.Count(b => b.Vault == vault);

    /// <summary>Sprząta kopie z Sejfów, które są zamknięte, a które po poprzednim uruchomieniu trzymał jeszcze inny program.</summary>
    public void Sweep(Func<string, bool> open) { lock (gate) foreach (var (name, b) in boxes.ToList()) if (!open(b.Vault) && !Changed(name)) Remove(name); }

    /// <summary>Ścieżka odszyfrowanej kopii. Drugie otwarcie tego samego pliku daje tę samą kopię.</summary>
    public string Open(PulpitVault vault, string id, CancellationToken ct = default)
    {
        lock (gate)
        {
            var item = vault.Find(id) ?? throw new FileNotFoundException("missing");
            foreach (var (name, b) in boxes.Where(b => b.Value.Vault == vault.Id).ToList())
                if (b.Files.FirstOrDefault(f => f.Value.Item == id) is { Key: not null } known && File.Exists(Path.Combine(Dir(name), known.Key)))
                {
                    if (known.Value.Blob == item.Blob || Changed(name) || !Remove(name)) return Path.Combine(Dir(name), known.Key);
                    break; // w Sejfie jest nowsza wersja, np. z innego komputera
                }
            var box = Guid.NewGuid().ToString("N"); Directory.CreateDirectory(Dir(box));
            try
            {
                var path = vault.Extract(id, Dir(box), ct); var info = new FileInfo(path);
                boxes[box] = new Box { Vault = vault.Id, Parent = item.Parent, Files = { [info.Name] = new Entry { Item = id, Blob = item.Blob, Size = info.Length, Ticks = info.LastWriteTimeUtc.Ticks } } };
                Save(box); return path;
            }
            catch { boxes.TryRemove(box, out _); try { Directory.Delete(Dir(box), true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } throw; }
        }
    }

    /// <summary>Zapisuje w Sejfie zmienione kopie. Failed – ile zmian czeka, bo pliku nie dało się teraz odczytać albo zapisać.</summary>
    public (int Saved, int Failed) Save(PulpitVault vault)
    {
        lock (gate)
        {
            int saved = 0, failed = 0;
            foreach (var (name, b) in boxes.Where(b => b.Value.Vault == vault.Id).ToList())
                try
                {
                    if (!Directory.Exists(Dir(name))) continue;
                    foreach (var f in Files(name).ToList())
                    {
                        var known = b.Files.GetValueOrDefault(f.Name); if (known != null && Same(known, f)) continue;
                        long size = f.Length, ticks = f.LastWriteTimeUtc.Ticks;
                        PulpitVault.Item done;
                        using (var data = new FileStream(f.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                        {
                            var now = known == null ? null : vault.Find(known.Item);
                            // plik usunięto z Sejfu albo zmieniono też na innym komputerze: zostają obie wersje
                            done = now != null && now.Blob == known!.Blob ? vault.Replace(now.Id, data, f.LastWriteTimeUtc) : vault.Add(data, f.Name, vault.Find(b.Parent) is { Folder: true } ? b.Parent : "", f.LastWriteTimeUtc);
                        }
                        b.Files[f.Name] = new Entry { Item = done.Id, Blob = done.Blob, Size = size, Ticks = ticks }; Save(name); saved++;
                    }
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { failed++; }
            return (saved, failed);
        }
    }

    /// <summary>Zamykanie Sejfu: zapisuje zmiany i usuwa kopie. Zwraca, ile plików trzymają jeszcze inne programy.</summary>
    public int Close(PulpitVault vault)
    {
        lock (gate)
        {
            Save(vault);
            foreach (var (name, b) in boxes.Where(b => b.Value.Vault == vault.Id).ToList())
            {
                try
                {
                    // foldery zapisane obok, np. „strona_pliki”
                    if (Directory.Exists(Dir(name))) foreach (var d in Directory.GetDirectories(Dir(name))) { vault.Add(d, vault.Find(b.Parent) is { Folder: true } ? b.Parent : ""); Directory.Delete(d, true); }
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { continue; }
                if (!Changed(name)) Remove(name);
            }
            return Count(vault.Id);
        }
    }
}
