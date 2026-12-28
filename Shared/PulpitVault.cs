using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Paker.Desktop;

/// <summary>
/// Sejf: folder „Sejf XXXXXX.pakersejf” na pulpicie. W środku są wyłącznie zaszyfrowane pliki, więc zwykła synchronizacja wysyła na Dysk tylko szyfrogram:
/// klucz*.json – klucz główny zaszyfrowany hasłem i osobno kluczem awaryjnym, id.wpis – nazwa, folder i klucz jednego pliku, id.dane – jego treść.
/// Treść zapisana raz już się nie zmienia; nowa wersja to nowy plik .dane i podmieniony wpis. Dzięki temu w konflikcie synchronizacji może stanąć tylko mały wpis.
/// </summary>
public sealed class PulpitVault : IDisposable
{
    public const string Ext = ".pakersejf";
    public const int MinPassword = 8;
    private const string MetaExt = ".wpis", DataExt = ".dane", HeadName = "klucz.json", HeadCopy = "klucz-kopia.json";

    public sealed class Item
    {
        public string Id { get; set; } = ""; public string Parent { get; set; } = ""; public string Name { get; set; } = ""; public bool Folder { get; set; }
        public long Size { get; set; } public DateTime Time { get; set; } public string Blob { get; set; } = ""; public byte[] Key { get; set; } = Array.Empty<byte>();
        public Item Copy() => (Item)MemberwiseClone();
    }
    private sealed class Head
    {
        public int Format { get; set; } = 1; public string Id { get; set; } = ""; public int N { get; set; } = 1 << 17; public int R { get; set; } = 8; public int P { get; set; } = 1;
        public byte[] Salt { get; set; } = Array.Empty<byte>(); public byte[] Password { get; set; } = Array.Empty<byte>(); public byte[] Recovery { get; set; } = Array.Empty<byte>();
    }

    /// <summary>Koszt scrypt dla nowych haseł (128 MB pamięci). Testy zmniejszają go, żeby nie trwały wieczność.</summary>
    public static int Cost { get; set; } = 1 << 17;

    private readonly PulpitStore store; private readonly byte[] master; private Head head; private bool closed;
    private readonly object gate = new();
    private readonly Dictionary<string, Item> items = new(); // id → wpis
    private readonly Dictionary<string, (long Ticks, long Size, string Id)> seen = new(StringComparer.OrdinalIgnoreCase); // plik wpisu → to, co już odczytano

    public string Dir { get; }
    public string Id => head.Id;
    /// <summary>Wpisy, których nie da się odczytać (uszkodzone albo podmienione).</summary>
    public int Damaged { get; private set; }
    public bool Closed => closed;

    private PulpitVault(PulpitStore store, string dir, Head head, byte[] master) { this.store = store; Dir = dir; this.head = head; this.master = master; Scan(); }

    // ───────── zakładanie i otwieranie ─────────
    public static bool IsVault(string path) => path.EndsWith(Ext, StringComparison.OrdinalIgnoreCase);
    /// <summary>Czy ścieżka leży wewnątrz Sejfu (sam Sejf się nie liczy).</summary>
    public static bool IsInside(string path) => path.Replace('/', '\\').Contains(Ext + "\\", StringComparison.OrdinalIgnoreCase);

    /// <summary>„A/Sejf 1.pakersejf/x.dane” → „A/Sejf 1.pakersejf”; null, gdy to nie wnętrze Sejfu.</summary>
    public static string? Around(string rel) => rel.IndexOf(Ext + "/", StringComparison.OrdinalIgnoreCase) is var i && i < 0 ? null : rel[..(i + Ext.Length)];

    /// <summary>„Sejf 4F2A1C.pakersejf” → „Sejf”. Losowa końcówka chroni przed zlaniem się dwóch Sejfów założonych osobno na dwóch komputerach.</summary>
    public static string Title(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path); int cut = name.Length - 7;
        return cut > 0 && name[cut] == ' ' && name[(cut + 1)..].All(StarszeNet.IsAsciiHexDigit) ? name[..cut] : name;
    }

    public static (PulpitVault Vault, string Recovery) Create(PulpitStore store, string dir, string name, string password)
    {
        if (password.Length < MinPassword) throw new IOException("short");
        var path = store.NewFolder(dir, $"{name} {Convert.ToHexString(RandomNumberGenerator.GetBytes(3))}{Ext}");
        var master = RandomNumberGenerator.GetBytes(32); var head = new Head { Id = NewId() };
        var recovery = SetRecovery(head, master); SetPassword(head, master, password); WriteHead(path, head);
        return (new PulpitVault(store, path, head, master), recovery);
    }

    /// <summary>null = złe hasło. IOException("nohead") = nie ma pliku z kluczem, np. nie pobrał się jeszcze z Dysku.</summary>
    public static PulpitVault? Open(PulpitStore store, string dir, string password) => Try(store, dir, h =>
    {
        var key = PasswordKey(h, password); var master = VaultCrypto.Unseal(key, h.Password, "haslo " + h.Id); CryptographicOperations.ZeroMemory(key); return master;
    });

    /// <summary>Otwiera kluczem awaryjnym; null = to nie ten klucz.</summary>
    public static PulpitVault? OpenRecovery(PulpitStore store, string dir, string recovery) =>
        VaultCrypto.RecoveryBytes(recovery) is { } raw ? Try(store, dir, h => VaultCrypto.Unseal(raw, h.Recovery, "awaryjny " + h.Id)) : null;

    private static PulpitVault? Try(PulpitStore store, string dir, Func<Head, byte[]?> unwrap)
    {
        dir = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dir)); var heads = ReadHeads(dir);
        if (heads.Count == 0) throw new IOException("nohead");
        foreach (var head in heads) if (unwrap(head) is { Length: 32 } master) return new PulpitVault(store, dir, head, master);
        return null;
    }

    // po konflikcie synchronizacji (hasło zmienione na dwóch komputerach) kluczy bywa kilka; pasuje każdy
    private static List<Head> ReadHeads(string dir)
    {
        var result = new List<Head>(); var known = new HashSet<string>();
        if (!Directory.Exists(dir)) throw new DirectoryNotFoundException(dir);
        foreach (var file in new DirectoryInfo(dir).EnumerateFiles("klucz*.json").OrderBy(f => f.Name.Length))
            try
            {
                if (file.Length > 8192) continue;
                var text = File.ReadAllText(file.FullName); if (!known.Add(text)) continue;
                var h = JsonSerializer.Deserialize<Head>(text);
                // granice: podstawiony plik nie może zająć całej pamięci
                if (h is { Format: 1, Id.Length: 32, R: 8, P: 1, N: >= 2 and <= 1 << 20, Salt: not null, Password: not null, Recovery: not null } && (h.N & (h.N - 1)) == 0) result.Add(h);
            }
            catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { }
        return result;
    }

    private static byte[] PasswordKey(Head h, string password) => VaultCrypto.Scrypt(Encoding.UTF8.GetBytes(password.Normalize(NormalizationForm.FormC)), h.Salt, h.N, h.R, h.P, 32);
    private static void SetPassword(Head h, byte[] master, string password)
    {
        h.Salt = RandomNumberGenerator.GetBytes(16); h.N = Cost; var key = PasswordKey(h, password);
        h.Password = VaultCrypto.Seal(key, master, "haslo " + h.Id); CryptographicOperations.ZeroMemory(key);
    }
    private static string SetRecovery(Head h, byte[] master)
    {
        var raw = RandomNumberGenerator.GetBytes(20); h.Recovery = VaultCrypto.Seal(raw, master, "awaryjny " + h.Id); return VaultCrypto.RecoveryText(raw);
    }
    private static void WriteHead(string dir, Head h)
    {
        var data = JsonSerializer.SerializeToUtf8Bytes(h);
        foreach (var name in new[] { HeadName, HeadCopy }) WriteSafe(Path.Combine(dir, name), data);
        foreach (var old in Directory.GetFiles(dir, "klucz*.json")) if (Path.GetFileName(old) is not (HeadName or HeadCopy)) File.Delete(old);
    }

    private Head HeadCopyOf() => JsonSerializer.Deserialize<Head>(JsonSerializer.SerializeToUtf8Bytes(head))!;

    public bool CheckPassword(string password)
    {
        var key = PasswordKey(head, password); var found = VaultCrypto.Unseal(key, head.Password, "haslo " + head.Id);
        CryptographicOperations.ZeroMemory(key); if (found == null) return false; CryptographicOperations.ZeroMemory(found); return true;
    }

    public void ChangePassword(string password)
    {
        if (password.Length < MinPassword) throw new IOException("short");
        lock (gate) { Alive(); var h = HeadCopyOf(); SetPassword(h, master, password); WriteHead(Dir, h); head = h; }
    }

    /// <summary>Nowy klucz awaryjny; poprzedni wydruk przestaje działać.</summary>
    public string NewRecovery() { lock (gate) { Alive(); var h = HeadCopyOf(); var text = SetRecovery(h, master); WriteHead(Dir, h); head = h; return text; } }

    /// <summary>Zamyka Sejf i czyści klucz z pamięci.</summary>
    public void Dispose()
    {
        lock (gate)
        {
            if (closed) return;
            closed = true; CryptographicOperations.ZeroMemory(master);
            foreach (var i in items.Values) CryptographicOperations.ZeroMemory(i.Key);
            items.Clear(); seen.Clear();
        }
    }

    private void Alive() { if (closed) throw new IOException("locked"); }

    // ───────── wpisy ─────────
    private static string NewId() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
    private static bool ValidId(string id) => id.Length == 32 && id.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');
    private string MetaPath(string id) => Path.Combine(Dir, id + MetaExt);
    private string DataPath(string blob) => Path.Combine(Dir, blob + DataExt);

    private static void WriteSafe(string path, byte[] data)
    {
        var temp = path + ".tmp"; // synchronizacja pomija .tmp
        using (var f = new FileStream(temp, FileMode.Create, FileAccess.Write)) { f.Write(data); f.Flush(true); }
        File.Move(temp, path, true);
    }

    private void Write(Item item)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(item);
        // dopełnienie spacjami: z rozmiaru wpisu nie widać długości nazwy
        var padded = new byte[(json.Length + 511) / 512 * 512]; padded.AsSpan().Fill((byte)' '); json.CopyTo(padded, 0);
        WriteSafe(MetaPath(item.Id), VaultCrypto.Seal(master, padded, "wpis"));
        CryptographicOperations.ZeroMemory(json); CryptographicOperations.ZeroMemory(padded);
        var info = new FileInfo(MetaPath(item.Id)); seen[info.Name] = (info.LastWriteTimeUtc.Ticks, info.Length, item.Id); items[item.Id] = item;
    }

    private Item? Read(string path)
    {
        var plain = VaultCrypto.Unseal(master, File.ReadAllBytes(path), "wpis"); if (plain == null) return null;
        var i = JsonSerializer.Deserialize<Item>(plain); CryptographicOperations.ZeroMemory(plain);
        return i != null && ValidId(i.Id) && i.Name is { Length: > 0 } && i.Parent != null && (i.Folder || ValidId(i.Blob) && i.Key is { Length: 32 }) ? i : null;
    }

    /// <summary>Odczytuje to, co zmieniło się na dysku (np. po synchronizacji). Zwraca true, gdy jest co odświeżyć.</summary>
    public bool Scan()
    {
        lock (gate)
        {
            Alive(); bool changed = false; int damaged = 0;
            var files = new DirectoryInfo(Dir).EnumerateFiles("*" + MetaExt).Where(f => f.Name.EndsWith(MetaExt, StringComparison.OrdinalIgnoreCase)).ToDictionary(f => f.Name, StringComparer.OrdinalIgnoreCase);
            foreach (var gone in seen.Keys.Where(k => !files.ContainsKey(k)).ToList()) { var id = seen[gone].Id; seen.Remove(gone); if (id.Length > 0 && gone.Equals(id + MetaExt, StringComparison.OrdinalIgnoreCase)) items.Remove(id); changed = true; }
            // najpierw wpisy pod własną nazwą, potem kopie z konfliktów, np. „id (LAPTOP).wpis”
            foreach (var file in files.Values.OrderBy(f => f.Name.Length))
            {
                if (seen.TryGetValue(file.Name, out var was) && was.Ticks == file.LastWriteTimeUtc.Ticks && was.Size == file.Length) { if (was.Id.Length == 0) damaged++; continue; }
                Item? item; byte[] hash;
                try { item = Read(file.FullName); hash = item == null || file.Name.Length == 32 + MetaExt.Length ? Array.Empty<byte>() : SHA256.HashData(File.ReadAllBytes(file.FullName)); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { continue; } // w trakcie zapisu – następnym razem
                catch (JsonException) { item = null; hash = Array.Empty<byte>(); }
                changed = true;
                if (item == null) { seen[file.Name] = (file.LastWriteTimeUtc.Ticks, file.Length, ""); damaged++; continue; }
                if (file.Name.Equals(item.Id + MetaExt, StringComparison.OrdinalIgnoreCase)) { seen[file.Name] = (file.LastWriteTimeUtc.Ticks, file.Length, item.Id); items[item.Id] = item; continue; }
                Adopt(file.FullName, item, hash);
            }
            Damaged = damaged; return changed;
        }
    }

    /// <summary>Ten sam wpis zmieniony na dwóch komputerach: gdy treść jest inna, zostają oba pliki. Id zależy od kopii, więc każdy komputer dojdzie do tego samego.</summary>
    private void Adopt(string path, Item item, byte[] hash)
    {
        try
        {
            if (!items.TryGetValue(item.Id, out var main)) { if (File.Exists(MetaPath(item.Id))) return; Write(item); }
            else if (!item.Folder && item.Blob != main.Blob && !items.Values.Any(i => i.Blob == item.Blob)) { item.Id = Convert.ToHexString(hash, 0, 16).ToLowerInvariant(); if (!items.ContainsKey(item.Id)) Write(item); }
            File.Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    private Item Need(string id) { Alive(); return items.TryGetValue(id, out var i) ? i : throw new FileNotFoundException("missing"); }
    public Item? Find(string id) { lock (gate) return items.TryGetValue(id, out var i) ? i.Copy() : null; }
    public int Count { get { lock (gate) return items.Count; } }

    // folder, który gdzie indziej usunięto albo włożono do własnego podfolderu, nie może zabrać plików z widoku: trafiają na wierzch
    private string ParentOf(Item item)
    {
        var next = item.Parent;
        for (int i = 0; next.Length > 0; i++)
        {
            if (next == item.Id || i > items.Count || !items.TryGetValue(next, out var up) || !up.Folder) return "";
            next = up.Parent;
        }
        return item.Parent;
    }

    /// <summary>Zawartość folderu; „” = wierzch Sejfu. Powtórzone nazwy dostają „ (2)”.</summary>
    public IReadOnlyList<Item> Children(string parent)
    {
        lock (gate)
        {
            if (closed) return Array.Empty<Item>();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var result = new List<Item>();
            foreach (var i in items.Values.Where(i => ParentOf(i) == parent).OrderBy(i => i.Id, StringComparer.Ordinal))
            {
                var copy = i.Copy(); copy.Parent = parent; copy.Name = Unique(PulpitStore.ValidName(i.Name) ? i.Name : i.Folder ? "folder" : "plik", i.Folder, names.Contains); names.Add(copy.Name); result.Add(copy);
            }
            return result.OrderBy(i => i.Folder ? 0 : 1).ThenBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
    }

    private static string Unique(string name, bool folder, Func<string, bool> taken)
    {
        if (!taken(name)) return name;
        var ext = folder ? "" : Path.GetExtension(name); var stem = ext.Length == 0 ? name : name[..^ext.Length];
        for (int i = 2; ; i++) if (!taken($"{stem} ({i}){ext}")) return $"{stem} ({i}){ext}";
    }

    private string FreeName(string name, bool folder, string parent, string? but = null)
    {
        var names = items.Values.Where(i => i.Id != but && ParentOf(i) == parent).Select(i => i.Name).ToHashSet(StringComparer.OrdinalIgnoreCase); return Unique(name, folder, names.Contains);
    }

    public string PathOf(string id) { lock (gate) { var parts = new List<string>(); for (int i = 0; id.Length > 0 && items.TryGetValue(id, out var at) && i < 100; i++) { parts.Insert(0, at.Name); id = ParentOf(at); } return string.Join(" › ", parts); } }

    // ───────── zmiany ─────────
    private void Folder(string parent) { if (parent.Length > 0 && !Need(parent).Folder) throw new IOException("missing"); }

    public Item NewFolder(string parent, string name)
    {
        if (!PulpitStore.ValidName(name)) throw new IOException("Invalid name.");
        lock (gate) { Alive(); Folder(parent); var i = new Item { Id = NewId(), Parent = parent, Name = FreeName(name, true, parent), Folder = true, Time = DateTime.UtcNow }; Write(i); return i.Copy(); }
    }

    public void Rename(string id, string name)
    {
        if (!PulpitStore.ValidName(name)) throw new IOException("Invalid name.");
        lock (gate)
        {
            var i = Need(id).Copy(); if (Children(ParentOf(i)).Any(c => c.Id != id && c.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) throw new IOException("exists");
            i.Name = name; Write(i);
        }
    }

    public void Move(string id, string parent)
    {
        lock (gate)
        {
            var i = Need(id).Copy(); Folder(parent); if (ParentOf(i) == parent) return;
            for (var up = parent; up.Length > 0; up = ParentOf(items[up])) if (up == id) throw new IOException("loop");
            i.Name = FreeName(i.Name, i.Folder, parent); i.Parent = parent; Write(i);
        }
    }

    /// <summary>Usuwa na zawsze (folder z całą zawartością). Gdy Sejf jest na Dysku Google, zaszyfrowane pliki trafiają tam do kosza.</summary>
    public void Delete(string id)
    {
        lock (gate)
        {
            var i = Need(id); if (i.Folder) foreach (var child in Children(id)) Delete(child.Id);
            File.Delete(MetaPath(id)); items.Remove(id); seen.Remove(id + MetaExt); if (!i.Folder) Drop(i.Blob);
        }
    }

    private void Drop(string blob)
    {
        if (items.Values.Any(i => i.Blob == blob)) return;
        try { File.Delete(DataPath(blob)); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // zostanie zaszyfrowany plik bez klucza
    }

    /// <summary>Szyfruje i od razu odczytuje z powrotem dla sprawdzenia – dopiero potem wolno usunąć oryginał.</summary>
    private (string Blob, byte[] Key, long Size) Store(Stream from, CancellationToken ct)
    {
        Alive(); var blob = NewId(); var key = RandomNumberGenerator.GetBytes(32); var temp = DataPath(blob) + ".tmp";
        try
        {
            (long Size, byte[] Hash) put, check;
            using (var to = new FileStream(temp, FileMode.CreateNew, FileAccess.Write)) { put = VaultCrypto.Encrypt(from, to, key, ct); to.Flush(true); }
            using (var back = new FileStream(temp, FileMode.Open, FileAccess.Read)) check = VaultCrypto.Decrypt(back, Stream.Null, key, ct);
            if (put.Size != check.Size || !put.Hash.AsSpan().SequenceEqual(check.Hash)) throw new IOException("damaged");
            File.Move(temp, DataPath(blob)); return (blob, key, put.Size);
        }
        catch { try { File.Delete(temp); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } throw; }
    }

    public Item Add(Stream from, string name, string parent, DateTime time, CancellationToken ct = default)
    {
        if (!PulpitStore.ValidName(name)) throw new IOException("Invalid name.");
        lock (gate) { Alive(); Folder(parent); }
        var (blob, key, size) = Store(from, ct);
        lock (gate)
        {
            try { Alive(); Folder(parent); }
            catch (IOException) { try { File.Delete(DataPath(blob)); } catch (IOException) { } throw; }
            var i = new Item { Id = NewId(), Parent = parent, Name = FreeName(name, false, parent), Size = size, Time = time, Blob = blob, Key = key }; Write(i); return i.Copy();
        }
    }

    private static FileStream Reading(string path) => new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    /// <summary>Dodaje plik albo cały folder. Przy błędzie w środku folderu wycofuje to, co już dodał.</summary>
    public Item Add(string path, string parent, CancellationToken ct = default)
    {
        path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        if (IsVault(path) || (path + Path.DirectorySeparatorChar).StartsWith(Dir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || (Dir + Path.DirectorySeparatorChar).StartsWith(path + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new IOException("loop");
        if (!Directory.Exists(path)) { using var file = Reading(path); return Add(file, Path.GetFileName(path), parent, File.GetLastWriteTimeUtc(path), ct); }
        var folder = NewFolder(parent, Path.GetFileName(path));
        try
        {
            foreach (var e in new DirectoryInfo(path).EnumerateFileSystemInfos())
            {
                ct.ThrowIfCancellationRequested();
                // łącze do folderu prowadzi gdzie indziej; razem z „usuń oryginał” dałoby fałszywe poczucie, że tamto też jest zaszyfrowane
                if (e is DirectoryInfo && (e.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("link");
                Add(e.FullName, folder.Id, ct);
            }
            return folder;
        }
        catch { try { Delete(folder.Id); } catch (IOException) { } throw; }
    }

    /// <summary>Nowa treść istniejącego pliku.</summary>
    public Item Replace(string id, Stream from, DateTime time, CancellationToken ct = default)
    {
        lock (gate) if (Need(id).Folder) throw new IOException("missing");
        var (blob, key, size) = Store(from, ct);
        lock (gate)
        {
            Item i;
            try { i = Need(id).Copy(); } catch (IOException) { try { File.Delete(DataPath(blob)); } catch (IOException) { } throw; }
            var old = i.Blob; i.Blob = blob; i.Key = key; i.Size = size; i.Time = time; Write(i); Drop(old); return i.Copy();
        }
    }

    /// <summary>Czy treść jest na tym komputerze. Plik wyrzucony przez synchronizację wraca z kosza Pulpitu, jeśli jakiś wpis nadal go potrzebuje.</summary>
    public bool Ready(Item item)
    {
        if (item.Folder || File.Exists(DataPath(item.Blob))) return true;
        try
        {
            var lost = store.TrashItems().FirstOrDefault(t => t.Name.Equals(item.Blob + DataExt, StringComparison.OrdinalIgnoreCase));
            if (lost != null) { var back = store.Restore(lost); if (!File.Exists(DataPath(item.Blob))) File.Move(back, DataPath(item.Blob)); }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return File.Exists(DataPath(item.Blob));
    }

    /// <summary>Odszyfrowuje plik albo folder do wskazanego zwykłego folderu. Zwraca ścieżkę.</summary>
    public string Extract(string id, string dir, CancellationToken ct = default)
    {
        Item item; lock (gate) { var raw = Need(id); item = Children(ParentOf(raw)).First(c => c.Id == id); }
        var target = PulpitStore.Free(dir, item.Name, item.Folder);
        if (item.Folder)
        {
            Directory.CreateDirectory(target);
            try { foreach (var child in Children(id)) Extract(child.Id, target, ct); }
            catch { try { Directory.Delete(target, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } throw; }
            return target;
        }
        if (!Ready(item)) throw new IOException("notyet");
        var temp = target + ".tmp";
        try
        {
            using (var from = Reading(DataPath(item.Blob))) using (var to = new FileStream(temp, FileMode.CreateNew, FileAccess.Write)) VaultCrypto.Decrypt(from, to, item.Key, ct);
            File.SetLastWriteTimeUtc(temp, item.Time); File.Move(temp, target); return target;
        }
        catch { try { File.Delete(temp); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } throw; }
    }

    /// <summary>Odszyfrowuje plik do pamięci, bez kopii na dysku. Nadaje się do małych plików.</summary>
    public byte[] Read(string id, CancellationToken ct = default)
    {
        Item item; lock (gate) item = Need(id).Copy();
        if (item.Folder) throw new IOException("missing"); if (!Ready(item)) throw new IOException("notyet");
        using var from = Reading(DataPath(item.Blob)); using var to = new MemoryStream((int)Math.Min(item.Size, int.MaxValue / 2)); VaultCrypto.Decrypt(from, to, item.Key, ct); return to.ToArray();
    }

    /// <summary>Lista plików z rozmiarami i datami: czy oryginał nie zmienił się od zaszyfrowania.</summary>
    public static string Snapshot(string path)
    {
        if (!Directory.Exists(path)) { var f = new FileInfo(path); return f.Length + ":" + f.LastWriteTimeUtc.Ticks; }
        return string.Join('|', new DirectoryInfo(path).EnumerateFileSystemInfos("*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0 })
            .OrderBy(e => e.FullName, StringComparer.Ordinal).Select(e => Path.GetRelativePath(path, e.FullName) + (e is FileInfo f ? ":" + f.Length + ":" + f.LastWriteTimeUtc.Ticks : "")));
    }
}
