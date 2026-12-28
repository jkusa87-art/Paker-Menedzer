using System.Security.Cryptography;

namespace Paker.Desktop;

/// <summary>Stan z ostatniej udanej synchronizacji: po nim widać, co zmieniło się tutaj, a co na Dysku.</summary>
public sealed class SyncState
{
    public sealed class Base { public string Id { get; set; } = ""; public bool Folder { get; set; } public string Md5 { get; set; } = ""; public long Size { get; set; } public long Ticks { get; set; } }
    public string RootId { get; set; } = "";
    public Dictionary<string, Base> Items { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class SyncReport
{
    public int Uploaded, Downloaded, Moved, Deleted, Conflicts;
    public List<string> Errors { get; } = new();
    /// <summary>Tyle elementów miałoby zniknąć naraz – nic nie usunięto, trzeba zapytać użytkownika. FromDrive: znikłyby z Dysku (true) albo z tego komputera (false).</summary>
    public int ConfirmDeletes; public bool FromDrive;
    public int Changes => Uploaded + Downloaded + Moved + Deleted;
    /// <summary>To samo po kolei, do historii synchronizacji.</summary>
    public List<SyncEvent> Events { get; } = new();

    internal void Log(SyncEvent.What kind, string path, bool folder = false, string detail = "")
    {
        if (PulpitVault.Around(path) is { } vault && kind != SyncEvent.What.Problem)
        {
            // zaszyfrowane kawałki Sejfu nic by nie mówiły: jeden wpis na przebieg i kierunek
            kind = kind is SyncEvent.What.Got or SyncEvent.What.GotChange or SyncEvent.What.TrashedHere ? SyncEvent.What.GotChange : kind == SyncEvent.What.Conflict ? kind : SyncEvent.What.SentChange;
            (path, folder, detail) = (vault, true, "");
            if (Events.Any(e => e.Path == path && (e.Kind == kind || e.Kind is SyncEvent.What.Sent or SyncEvent.What.Got))) return;
        }
        Events.Add(new SyncEvent(DateTime.UtcNow, kind, path, folder, detail));
    }
    internal void Problem(string path, string message) { Errors.Add(path + ": " + message); Log(SyncEvent.What.Problem, path, false, message); }
}

/// <summary>
/// Dwukierunkowa synchronizacja folderu pulpitu z folderem na Dysku Google.
/// Zasady: usunięte trafia do kosza (tu albo na Dysku), nigdy nie znika od razu; przy zmianie w obu miejscach zostają obie wersje;
/// edycja wygrywa z usunięciem; duże usunięcie wymaga potwierdzenia.
/// </summary>
public sealed class PulpitSync
{
    private sealed record Local(bool Folder, long Size, long Ticks, string Md5, bool Locked);
    private readonly PulpitStore store; private readonly DriveApi api; private readonly SyncState state; private readonly string rootName, computer;
    private readonly Action save;
    private static readonly StringComparer Cmp = StringComparer.OrdinalIgnoreCase;
    private Dictionary<string, Local> local = new(Cmp);
    private Dictionary<string, DriveItem> remote = new(Cmp);
    private Dictionary<string, SyncState.Base> Known => state.Items;

    /// <summary>Wypełnia się w trakcie, więc po przerwanym przebiegu mówi, co zdążyło się stać.</summary>
    public SyncReport Report { get; private set; } = new();

    public PulpitSync(PulpitStore store, DriveApi api, SyncState state, string rootName, string computer, Action save)
    { this.store = store; this.api = api; this.state = state; this.rootName = rootName; this.computer = computer; this.save = save; }

    private string Full(string rel) => Path.Combine(store.Root, rel.Replace('/', Path.DirectorySeparatorChar));
    private static string Dir(string rel) => rel.LastIndexOf('/') is var i && i < 0 ? "" : rel[..i];
    private static string Leaf(string rel) => rel[(rel.LastIndexOf('/') + 1)..];
    private static int Depth(string rel) => rel.Count(c => c == '/');
    private static bool Under(string folder, string rel) => rel.StartsWith(folder + "/", StringComparison.OrdinalIgnoreCase);
    internal static bool Temporary(string name) => name.StartsWith("~$") || name.StartsWith(".~") || name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".crdownload", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".partial", StringComparison.OrdinalIgnoreCase) || name.EndsWith(PulpitStore.PhoneExt, StringComparison.OrdinalIgnoreCase);

    public async Task<SyncReport> RunAsync(bool allowDeletes, CancellationToken ct)
    {
        var report = Report = new SyncReport();
        await RootAsync(ct);
        remote = await ReadRemoteAsync(ct);
        local = ReadLocal();
        try
        {
            FollowDriveMoves(report);
            await ApplyAsync(report, allowDeletes, ct);
        }
        finally { save(); }
        return report;
    }

    // ───────── odczyt obu stron ─────────
    private async Task RootAsync(CancellationToken ct)
    {
        if (state.RootId.Length > 0 && await api.GetAsync(state.RootId, ct) is { Trashed: false }) return;
        // folder na Dysku wyrzucono: nie usuwamy niczego tutaj, tylko zakładamy go od nowa i wysyłamy całość
        Known.Clear();
        var found = (await api.ListAsync("trashed=false and mimeType='application/vnd.google-apps.folder' and appProperties has { key='paker' and value='pulpit' }", ct)).FirstOrDefault();
        state.RootId = (found ?? await api.CreateFolderAsync(rootName, null, true, ct)).Id;
        save();
    }

    private async Task<Dictionary<string, DriveItem>> ReadRemoteAsync(CancellationToken ct)
    {
        var children = (await api.ListAsync("trashed=false", ct)).Where(i => !i.Trashed && !i.Native).ToLookup(i => i.Parent);
        var knownIds = Known.Values.Select(b => b.Id).ToHashSet();
        var result = new Dictionary<string, DriveItem>(Cmp); var visited = new HashSet<string> { state.RootId };
        var queue = new Queue<(string Id, string Path)>(); queue.Enqueue((state.RootId, ""));
        while (queue.Count > 0)
        {
            var (id, path) = queue.Dequeue();
            foreach (var child in children[id].OrderBy(c => knownIds.Contains(c.Id) ? 0 : 1).ToList())
            {
                // nazwa z Dysku staje się ścieżką na dysku, więc przepuszczamy tylko zwykłe nazwy
                if (!PulpitStore.ValidName(child.Name) || !visited.Add(child.Id)) continue;
                var item = child; var rel = path.Length == 0 ? item.Name : path + "/" + item.Name;
                if (result.ContainsKey(rel))
                {
                    // Dysk pozwala na dwie takie same nazwy w folderze, Windows nie
                    string ext = item.IsFolder ? "" : Path.GetExtension(item.Name), stem = ext.Length == 0 ? item.Name : item.Name[..^ext.Length], name; int n = 2;
                    do { name = $"{stem} ({n++}){ext}"; rel = path.Length == 0 ? name : path + "/" + name; } while (result.ContainsKey(rel) || children[id].Any(c => Cmp.Equals(c.Name, name)));
                    item = await api.ChangeAsync(item.Id, name, null, null, false, ct);
                }
                result[rel] = item;
                if (item.IsFolder) queue.Enqueue((item.Id, rel));
            }
        }
        return result;
    }

    private Dictionary<string, Local> ReadLocal()
    {
        var result = new Dictionary<string, Local>(Cmp);
        // błąd odczytu folderu przerywa całość: niewidoczny plik nie może wyglądać jak usunięty
        void Walk(string dir, string rel)
        {
            foreach (var e in store.List(dir))
            {
                if (Temporary(e.Name)) continue;
                var path = rel.Length == 0 ? e.Name : rel + "/" + e.Name;
                if ((File.GetAttributes(e.Path) & FileAttributes.ReparsePoint) != 0 && e.IsFolder) continue;
                if (e.IsFolder) { result[path] = new Local(true, 0, 0, "", false); Walk(e.Path, path); continue; }
                var info = new FileInfo(e.Path); long size = info.Length, ticks = info.LastWriteTimeUtc.Ticks;
                var known = Known.GetValueOrDefault(path);
                if (known is { Folder: false } && known.Size == size && known.Ticks == ticks) { result[path] = new Local(false, size, ticks, known.Md5, false); continue; }
                try { using var file = Open(e.Path); result[path] = new Local(false, size, ticks, Convert.ToHexString(Md5(file)).ToLowerInvariant(), false); }
                catch (Exception x) when (x is IOException or UnauthorizedAccessException) { result[path] = new Local(false, size, ticks, "", true); } // otwarty w programie – następnym razem
            }
        }
        if (!Directory.Exists(store.Root)) throw new DirectoryNotFoundException(store.Root);
        Walk(store.Root, "");
        return result;
    }

    internal static FileStream Open(string path) => new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    private static byte[] Md5(Stream data) { using var md5 = MD5.Create(); return md5.ComputeHash(data); }
    private static async Task<byte[]> Md5Hash(Stream data, CancellationToken ct) { using var md5 = MD5.Create(); return await md5.ComputeHashAsync(data, ct); }
    internal static async Task<string> Md5Async(Stream data, CancellationToken ct) => Convert.ToHexString(await Md5Hash(data, ct)).ToLowerInvariant();

    // ───────── zmiana nazwy albo miejsca na Dysku ─────────
    private void FollowDriveMoves(SyncReport report)
    {
        var byId = remote.ToDictionary(p => p.Value.Id, p => p.Key);
        foreach (var from in Known.Keys.OrderBy(Depth).ToList())
        {
            if (!Known.TryGetValue(from, out var b) || !byId.TryGetValue(b.Id, out var to) || to == from) continue;
            if (!local.TryGetValue(from, out var l) || l.Locked || l.Folder != b.Folder || (!Cmp.Equals(from, to) && (local.ContainsKey(to) || remote.ContainsKey(from)))) continue;
            if (b.Folder && Under(from, to)) continue;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Full(to))!);
                for (var d = Dir(to); d.Length > 0; d = Dir(d)) if (local.TryAdd(d, new Local(true, 0, 0, "", false)) && remote.TryGetValue(d, out var r)) Known[d] = new SyncState.Base { Id = r.Id, Folder = true };
                if (b.Folder) { if (Cmp.Equals(from, to)) { var step = PulpitStore.Free(store.Root, "~" + Leaf(to), true); Directory.Move(Full(from), step); Directory.Move(step, Full(to)); } else Directory.Move(Full(from), Full(to)); }
                else File.Move(Full(from), Full(to));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { report.Problem(from, e.Message); continue; }
            Rekey(local, from, to); Rekey(Known, from, to); report.Moved++; report.Log(SyncEvent.What.Moved, to, b.Folder, from);
        }
    }

    private static void Rekey<T>(Dictionary<string, T> map, string from, string to)
    {
        foreach (var key in map.Keys.Where(k => Cmp.Equals(k, from) || Under(from, k)).ToList()) { var v = map[key]; map.Remove(key); map[to + key[from.Length..]] = v; }
    }

    // ───────── decyzje i wykonanie ─────────
    private enum Do { None, Upload, Update, Download, Both, DropRemote, DropLocal, Forget, Skip }

    private Do Decide(string rel)
    {
        var b = Known.GetValueOrDefault(rel); var l = local.GetValueOrDefault(rel); var r = remote.GetValueOrDefault(rel);
        if (l is { Locked: true }) return Do.Skip;
        if (l != null && r != null && l.Folder != r.IsFolder) return Do.Skip;
        if (l == null && r == null) return Do.Forget;
        if (b != null && b.Folder != (l?.Folder ?? r!.IsFolder)) b = null;
        if (l?.Folder ?? r!.IsFolder) return l != null && r != null ? Do.None : b == null ? (l != null ? Do.Upload : Do.Download) : l == null ? Do.DropRemote : Do.DropLocal;
        bool localNew = l != null && (b == null || l.Md5 != b.Md5), remoteNew = r != null && (b == null || r.Md5 != b.Md5 || r.Id != b.Id);
        if (l != null && r != null) return l.Md5 == r.Md5 ? Do.None : localNew && remoteNew ? Do.Both : localNew ? Do.Update : Do.Download;
        if (l == null) return remoteNew ? Do.Download : Do.DropRemote;
        return localNew ? Do.Upload : Do.DropLocal;
    }

    private void Remember(string rel, DriveItem r)
    {
        var l = local.GetValueOrDefault(rel);
        Known[rel] = new SyncState.Base { Id = r.Id, Folder = r.IsFolder, Md5 = r.Md5, Size = l?.Size ?? r.Size, Ticks = l?.Ticks ?? 0 };
    }

    private async Task ApplyAsync(SyncReport report, bool allowDeletes, CancellationToken ct)
    {
        var plan = Known.Keys.Union(local.Keys, Cmp).Union(remote.Keys, Cmp).ToDictionary(p => p, Decide, Cmp);

        // plik przeniesiony tutaj: ta sama treść zniknęła w jednym miejscu, a pojawiła się w innym – na Dysku wystarczy go przenieść
        var moves = new List<(string From, string To)>(); var gone = plan.Where(p => p.Value == Do.DropRemote && !remote[p.Key].IsFolder && remote[p.Key].Size > 0).Select(p => p.Key).ToList();
        foreach (var to in plan.Where(p => p.Value == Do.Upload && !local[p.Key].Folder).Select(p => p.Key).ToList())
        {
            var from = gone.Where(g => Known[g].Md5 == local[to].Md5).OrderByDescending(g => Cmp.Equals(Leaf(g), Leaf(to))).FirstOrDefault();
            if (from == null) continue;
            gone.Remove(from); moves.Add((from, to)); plan[from] = Do.Forget; plan[to] = Do.None;
        }

        // lista z Dysku bywa chwilę spóźniona, więc każde „nie ma na Dysku” sprawdzamy osobno, zanim coś trafi do kosza
        var ids = remote.Values.Select(r => r.Id).Append(state.RootId).ToHashSet();
        foreach (var rel in plan.Where(p => p.Value == Do.DropLocal).Select(p => p.Key).OrderBy(Depth).ToList())
        {
            if (plan.GetValueOrDefault(Dir(rel)) == Do.DropLocal) continue; // sprawdzony razem z folderem
            if (await api.GetAsync(Known[rel].Id, ct) is { Trashed: false } still && ids.Contains(still.Parent))
                foreach (var p in plan.Keys.Where(k => Cmp.Equals(k, rel) || Under(rel, k)).ToList()) plan[p] = Do.Skip;
        }

        // folder zostaje, jeśli jest w nim cokolwiek, co ma zostać
        foreach (var rel in plan.Where(p => p.Value is Do.DropRemote or Do.DropLocal && (local.GetValueOrDefault(p.Key)?.Folder ?? remote[p.Key].IsFolder)).Select(p => p.Key).OrderByDescending(Depth).ToList())
            if (plan.Any(p => Under(rel, p.Key) && p.Value is not (Do.DropRemote or Do.DropLocal or Do.Forget)) || moves.Any(m => Under(rel, m.To))) plan[rel] = plan[rel] == Do.DropRemote ? Do.Download : Do.Upload;

        foreach (var side in new[] { Do.DropRemote, Do.DropLocal })
        {
            int count = plan.Count(p => p.Value == side);
            if (allowDeletes || count < 3 || !(count >= 10 && count * 2 > Known.Count || count == Known.Count)) continue;
            report.ConfirmDeletes = count; report.FromDrive = side == Do.DropRemote;
            return;
        }

        async Task Each(IEnumerable<string> list, Func<string, Task> act)
        {
            foreach (var rel in list.ToList())
            {
                ct.ThrowIfCancellationRequested();
                try { await act(rel); }
                catch (DriveFullException) { throw; }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException || e is HttpRequestException { StatusCode: { } code } && (int)code is >= 400 and < 500 and not 429) { report.Problem(rel, e.Message); }
            }
        }
        IEnumerable<string> Folders(Do what) => plan.Where(p => p.Value == what && (local.GetValueOrDefault(p.Key)?.Folder ?? remote[p.Key].IsFolder)).Select(p => p.Key).OrderBy(Depth);
        IEnumerable<string> Files(Do what) => plan.Where(p => p.Value == what && !(local.GetValueOrDefault(p.Key)?.Folder ?? remote[p.Key].IsFolder)).Select(p => p.Key).OrderBy(p => p, Cmp);
        string Parent(string rel) => Dir(rel) is { Length: > 0 } d ? (remote.TryGetValue(d, out var r) ? r.Id : throw new IOException("no folder")) : state.RootId;

        foreach (var rel in plan.Where(p => p.Value == Do.Forget && !moves.Any(m => m.From == p.Key)).Select(p => p.Key).ToList()) Known.Remove(rel);
        foreach (var rel in plan.Where(p => p.Value == Do.None && remote.ContainsKey(p.Key) && local.ContainsKey(p.Key)).Select(p => p.Key).ToList()) Remember(rel, remote[rel]);

        await Each(Folders(Do.Upload), async rel => { remote[rel] = await api.CreateFolderAsync(Leaf(rel), Parent(rel), false, ct); Remember(rel, remote[rel]); report.Log(SyncEvent.What.Sent, rel, true); });
        await Each(Folders(Do.Download), rel => { Directory.CreateDirectory(Full(rel)); local[rel] = new Local(true, 0, 0, "", false); Remember(rel, remote[rel]); report.Log(SyncEvent.What.Got, rel, true); return Task.CompletedTask; });

        await Each(moves.Select(m => m.To), async to =>
        {
            var from = moves.First(m => m.To == to).From; var item = remote[from];
            var done = await api.ChangeAsync(item.Id, Leaf(to), item.Parent, Parent(to), false, ct);
            remote.Remove(from); Known.Remove(from); remote[to] = done; Remember(to, done); report.Moved++; report.Log(SyncEvent.What.Moved, to, false, from);
        });
        await Each(Files(Do.Upload), async rel => await UploadAsync(rel, null, Parent(rel), report, ct));
        await Each(Files(Do.Update), async rel => await UploadAsync(rel, remote[rel].Id, Parent(rel), report, ct));
        await Each(Files(Do.Download), async rel => await DownloadAsync(rel, report, ct));
        await Each(Files(Do.Both), async rel =>
        {
            var ext = Path.GetExtension(rel); var full = Full(rel);
            var copy = PulpitStore.Free(Path.GetDirectoryName(full)!, $"{Path.GetFileNameWithoutExtension(rel)} ({computer}){ext}");
            File.Move(full, copy);
            var other = (Dir(rel).Length > 0 ? Dir(rel) + "/" : "") + Path.GetFileName(copy);
            local[other] = local[rel]; local.Remove(rel); report.Conflicts++; report.Log(SyncEvent.What.Conflict, rel, false, other);
            await DownloadAsync(rel, report, ct);
            await UploadAsync(other, null, Parent(other), report, ct);
        });

        // usuwanie na końcu i tylko po bezbłędnym przebiegu – folder mógłby zabrać ze sobą plik, którego nie udało się przenieść
        if (report.Errors.Count > 0) return;
        foreach (var side in new[] { Do.DropRemote, Do.DropLocal })
        {
            var drop = plan.Where(p => p.Value == side).Select(p => p.Key).OrderBy(Depth).ToList();
            await Each(drop.Where(rel => plan.GetValueOrDefault(Dir(rel)) != side), async rel =>
            {
                if (side == Do.DropRemote) await api.ChangeAsync(remote[rel].Id, null, null, null, true, ct);
                else { if (!Unchanged(rel)) return; store.Trash(Full(rel)); }
                report.Log(side == Do.DropRemote ? SyncEvent.What.TrashedOnDrive : SyncEvent.What.TrashedHere, rel, Known.GetValueOrDefault(rel)?.Folder ?? false);
                foreach (var p in drop.Where(p => Cmp.Equals(p, rel) || Under(rel, p))) Known.Remove(p);
                report.Deleted++;
            });
        }
    }

    /// <summary>Czy plik jest taki jak przy odczycie na początku (użytkownik mógł go w międzyczasie zapisać).</summary>
    private bool Unchanged(string rel)
    {
        var full = Full(rel); var l = local.GetValueOrDefault(rel);
        if (l == null) return !File.Exists(full) && !Directory.Exists(full);
        if (l.Folder) return Directory.Exists(full);
        var info = new FileInfo(full);
        return info.Exists && info.Length == l.Size && info.LastWriteTimeUtc.Ticks == l.Ticks;
    }

    private async Task UploadAsync(string rel, string? id, string parent, SyncReport report, CancellationToken ct)
    {
        await using var file = Open(Full(rel));
        remote[rel] = await api.UploadAsync(id, Leaf(rel), parent, file, ct);
        Remember(rel, remote[rel]); report.Uploaded++; report.Log(id == null ? SyncEvent.What.Sent : SyncEvent.What.SentChange, rel);
    }

    private async Task DownloadAsync(string rel, SyncReport report, CancellationToken ct)
    {
        var item = remote[rel]; var temp = Path.Combine(store.Root, PulpitStore.TrashName, "pobierane-" + Guid.NewGuid().ToString("N"));
        try
        {
            await api.DownloadAsync(item.Id, temp, ct);
            await using (var check = Open(temp))
                if (item.Md5.Length > 0 && await Md5Async(check, ct) != item.Md5) throw new IOException("md5");
            File.SetLastWriteTimeUtc(temp, item.Modified);
            if (!Unchanged(rel)) return; // zmieniony w trakcie – rozstrzygnie następny przebieg
            bool fresh = !local.ContainsKey(rel); File.Move(temp, Full(rel), true);
            var info = new FileInfo(Full(rel)); local[rel] = new Local(false, info.Length, info.LastWriteTimeUtc.Ticks, item.Md5, false);
            Remember(rel, item); report.Downloaded++; report.Log(fresh ? SyncEvent.What.Got : SyncEvent.What.GotChange, rel);
        }
        finally { try { File.Delete(temp); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
    }
}
