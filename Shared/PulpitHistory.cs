using System.Text.Json;

namespace Paker.Desktop;

/// <summary>Jedno zdarzenie synchronizacji. Path jest względem pulpitu, z ukośnikami „/”; pusta = dotyczy całego pulpitu.</summary>
public sealed record SyncEvent(DateTime Time, SyncEvent.What Kind, string Path, bool Folder = false, string Detail = "")
{
    // liczby trafiają do pliku historii: nowe rodzaje tylko na końcu
    public enum What { Sent, SentChange, Got, GotChange, Moved, TrashedOnDrive, TrashedHere, Conflict, Restored, Problem }
}

/// <summary>Historia synchronizacji na tym komputerze: ostatnie zdarzenia w zwykłym pliku, najnowsze na końcu.</summary>
public sealed class PulpitHistory
{
    public const int Max = 1000;
    private readonly string file; private readonly List<SyncEvent> items = new();
    public IReadOnlyList<SyncEvent> Items => items;

    public PulpitHistory(string file)
    {
        this.file = file;
        try
        {
            if (File.Exists(file) && JsonSerializer.Deserialize<List<SyncEvent?>>(File.ReadAllText(file)) is { } list)
                items.AddRange(list.Where(e => e is { Path: not null, Detail: not null } && Enum.IsDefined(e.Kind)).TakeLast(Max)!);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { } // historia nie jest warta zatrzymania Pulpitu
    }

    public void Add(IEnumerable<SyncEvent> events)
    {
        int before = items.Count, added = 0;
        foreach (var e in events)
        {
            // ten sam kłopot wraca co dwie minuty, dopóki trwa – wystarczy raz na pół dnia
            if (e.Kind == SyncEvent.What.Problem && items.Any(o => o.Kind == e.Kind && o.Path == e.Path && o.Detail == e.Detail && e.Time - o.Time < TimeSpan.FromHours(12))) continue;
            items.Add(e); added++;
        }
        if (added == 0) return;
        if (items.Count > Max) items.RemoveRange(0, items.Count - Max);
        Save();
    }

    public void Clear() { items.Clear(); Save(); }

    private void Save()
    {
        try { File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(items)); File.Move(file + ".tmp", file, true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}

/// <summary>Wcześniejsze wersje pliku z Dysku Google. Google trzyma je samo, więc na tym komputerze nie zajmują miejsca.</summary>
public sealed class PulpitVersions
{
    private readonly PulpitStore store; private readonly DriveApi api; private readonly string id;
    public string Path { get; }

    public PulpitVersions(PulpitStore store, DriveApi api, string id, string path) { this.store = store; this.api = api; this.id = id; Path = path; }

    /// <summary>Najnowsza na początku. Local = suma md5 pliku na pulpicie; pusta, gdy nie da się go teraz odczytać.</summary>
    public async Task<(List<DriveVersion> List, string Local)> ReadAsync(CancellationToken ct)
    {
        var list = await api.VersionsAsync(id, ct); string local = "";
        try { await using var f = PulpitSync.Open(Path); local = await PulpitSync.Md5Async(f, ct); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return (list, local);
    }

    /// <summary>Podmienia plik na pulpicie na wskazaną wersję. Dotychczasowy plik trafia do kosza.</summary>
    public Task RestoreAsync(DriveVersion v, CancellationToken ct) => FetchAsync(v, temp => { store.Replace(Path, temp); return Path; }, ct);

    /// <summary>Zapisuje wersję obok pliku, z datą w nazwie. Niczego nie podmienia.</summary>
    public Task<string> CopyAsync(DriveVersion v, CancellationToken ct) => FetchAsync(v, temp =>
    {
        string ext = System.IO.Path.GetExtension(Path), stem = System.IO.Path.GetFileNameWithoutExtension(Path);
        if (stem.Length > 160) stem = stem[..160].TrimEnd();
        var target = PulpitStore.Free(System.IO.Path.GetDirectoryName(Path)!, $"{stem} ({v.Time.ToLocalTime():yyyy-MM-dd HH.mm}){ext}");
        File.Move(temp, target); return target;
    }, ct);

    private async Task<string> FetchAsync(DriveVersion v, Func<string, string> place, CancellationToken ct)
    {
        var temp = System.IO.Path.Combine(store.Root, PulpitStore.TrashName, "pobierane-" + Guid.NewGuid().ToString("N"));
        try
        {
            await api.DownloadVersionAsync(id, v, temp, ct);
            await using (var check = PulpitSync.Open(temp)) if (v.Md5.Length > 0 && await PulpitSync.Md5Async(check, ct) != v.Md5) throw new IOException("md5");
            return place(temp);
        }
        finally { try { File.Delete(temp); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
    }
}
