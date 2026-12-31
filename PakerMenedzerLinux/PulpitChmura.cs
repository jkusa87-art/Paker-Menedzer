using System.Text.Json;
using Avalonia.Threading;
using Paker.Desktop;

namespace Paker.Menedzer.Linux;

/// <summary>Połączenie Pulpitu z Dyskiem Google: logowanie w przeglądarce, zgoda w pliku tylko dla właściciela konta i synchronizacja w tle. Wszystko z wątku okna.</summary>
internal sealed class PulpitChmura : IDisposable
{
    public enum Mood { Off, Connecting, Working, Good, Problem }
    private const string KeysUrl = "https://pakersoft.com/clouds/config.js";
    private static string TokenFile => Path.Combine(Store.Data, "pulpit-google.json");
    // osobna zgoda: można ją usunąć, a Dysk działa dalej
    private static string PhotosFile => Path.Combine(Store.Data, "pulpit-zdjecia.json");
    private static string StateFile => Path.Combine(Store.Data, "pulpit-sync.json");

    private readonly Pulpit view; private readonly HttpClient http; private readonly CancellationTokenSource life = new();
    private readonly DispatcherTimer soon = new() { Interval = TimeSpan.FromSeconds(5) }, every = new() { Interval = TimeSpan.FromMinutes(2) };
    private GoogleLogin login; private SyncState state; private CancellationTokenSource? signing; private bool running, again;
    private Dictionary<string, string> ids = new();

    public PulpitHistory History { get; } = new(Path.Combine(Store.Data, "pulpit-historia.json"));
    public Mood Now { get; private set; }
    public string Message { get; private set; } = "";
    public bool Connected => login.Session != null;
    public string Email => login.Session?.Email ?? "";
    public string? FolderUrl => Connected && state.RootId.Length > 0 ? "https://drive.google.com/drive/folders/" + Uri.EscapeDataString(state.RootId) : null;

    public PulpitChmura(Pulpit view)
    {
        this.view = view;
#if PULPIT_TEST
        // próba: ten sam program, tylko zamiast Google odpowiada udawany Dysk
        http = new HttpClient(Pulpit.TestDrive); login = new GoogleLogin(http, new GoogleLogin.Saved { Id = "1", Secret = "s", Refresh = "r", Email = "test@example.com" }); state = new SyncState();
#else
        http = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, ConnectTimeout = TimeSpan.FromSeconds(20) }) { Timeout = TimeSpan.FromMinutes(30) };
        login = new GoogleLogin(http, LoadToken(TokenFile)); state = LoadState();
#endif
        Snapshot();
        soon.Tick += (_, _) => { soon.Stop(); _ = SyncAsync(false); }; every.Tick += (_, _) => _ = SyncAsync(false);
        if (Connected) { Now = Mood.Good; soon.Start(); every.Start(); }
    }

    public void Dispose() { life.Cancel(); signing?.Cancel(); soon.Stop(); every.Stop(); }
    private void Set(Mood mood, string message) { Now = mood; Message = message; view.CloudChanged(); }

    /// <summary>Zmiana na pulpicie: synchronizacja po 5 sekundach spokoju.</summary>
    public void Changed() { if (!Connected || life.IsCancellationRequested) return; soon.Stop(); soon.Start(); }

    private async Task<GoogleLogin.Keys> KeysAsync(CancellationToken ct) => GoogleLogin.ReadKeys(await http.GetStringAsync(KeysUrl, ct)) ?? throw new HttpRequestException("config");

    public bool PhotosShown => PhotosApi.Ready || File.Exists(PhotosFile);
    /// <summary>Kopiowanie ze Zdjęć Google na osobnej zgodzie. Działa też bez połączenia z Dyskiem.</summary>
    public PulpitZdjecia Photos()
    {
        var saved = LoadToken(PhotosFile); var photos = new GoogleLogin(http, saved, scope: PhotosApi.Scope);
        return new PulpitZdjecia(view.Files, new PulpitPhotos(view.Files, photos, new PhotosApi(http, photos)), () => KeysAsync(life.Token), Email.Length > 0 ? Email : saved?.Email ?? "", Connected, saved != null,
            s => { if (s != null) SaveToken(PhotosFile, s); else { photos.Forget(); try { File.Delete(PhotosFile); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } } }, () => { view.RefreshAll(); Changed(); });
    }

    public async Task ConnectAsync()
    {
        if (Now == Mood.Connecting) { signing?.Cancel(); return; }
        using var cancel = signing = CancellationTokenSource.CreateLinkedTokenSource(life.Token); cancel.CancelAfter(TimeSpan.FromMinutes(5));
        Set(Mood.Connecting, L.Pick("Dokończ logowanie w przeglądarce…", "Finish signing in in your browser…"));
        try
        {
            var keys = await KeysAsync(cancel.Token);
            await login.SignInAsync(keys, Installer.Open, L.Pick("Gotowe. Możesz zamknąć tę kartę i wrócić do Pulpitu Paker.", "Done. You can close this tab and return to Paker Desktop."), cancel.Token);
            if (life.IsCancellationRequested) return;
            state = new SyncState(); SaveState(); Snapshot(); SaveToken(TokenFile, login.Session!); // inne konto = zaczynamy od porównania obu stron
            view.Front(); every.Start(); Set(Mood.Good, ""); await SyncAsync(false);
        }
        catch (Exception e)
        {
            if (life.IsCancellationRequested) return;
            var text = e switch
            {
                OperationCanceledException => L.Pick("Logowanie przerwane.", "Sign-in cancelled."),
                DriveSignedOutException { Message: "scope" } => L.Pick("Na stronie Google zaznacz zgodę na pliki i połącz ponownie.", "On the Google page, tick the permission for files and connect again."),
                _ => Explain(e),
            };
            Set(Connected ? Mood.Problem : Mood.Off, text); view.Toast(text);
        }
        finally { signing = null; }
    }

    /// <summary>Usuwa zgodę z tego komputera. Pliki zostają tu i na Dysku.</summary>
    public void Disconnect()
    {
        soon.Stop(); every.Stop(); login = new GoogleLogin(http, null); state = new SyncState(); Snapshot();
        foreach (var f in new[] { TokenFile, StateFile }) try { File.Delete(f); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        Set(Mood.Off, "");
    }

    private void Snapshot() => ids = state.Items.Where(p => !p.Value.Folder).ToDictionary(p => p.Key, p => p.Value.Id, StringComparer.OrdinalIgnoreCase);
    private string Rel(string path) => Path.GetRelativePath(view.Files.Root, path);
    /// <summary>null, gdy pliku nie ma jeszcze na Dysku.</summary>
    public PulpitVersions? Versions(string path) => ids.TryGetValue(Rel(path), out var id) ? new PulpitVersions(view.Files, new DriveApi(http, login), id, path) : null;
    public void Restored(string path) { History.Add(new[] { new SyncEvent(DateTime.UtcNow, SyncEvent.What.Restored, Rel(path)) }); Changed(); }

    public async Task SyncAsync(bool allowDeletes)
    {
        if (!Connected || Now == Mood.Connecting || life.IsCancellationRequested) return;
        if (running) { again = true; return; }
        running = true; soon.Stop();
        var (session, now) = (login, state); PulpitSync? sync = null; SyncEvent? trouble = null;
        try
        {
            Set(Mood.Working, L.Pick("Synchronizowanie z Dyskiem Google…", "Syncing with Google Drive…"));
            sync = new PulpitSync(view.Files, new DriveApi(http, session), now, L.Pick("Pulpit Paker", "Paker Desktop"), Computer, () => { if (ReferenceEquals(now, state)) SaveState(); });
            var report = await Task.Run(() => sync.RunAsync(allowDeletes, life.Token));
            if (life.IsCancellationRequested || !ReferenceEquals(session, login)) return;
            Snapshot(); if (report.Changes + report.Conflicts > 0) view.RefreshAll();
            if (report.ConfirmDeletes > 0) { ConfirmLater(report); return; }
            if (report.Conflicts > 0) view.Toast(L.Pick("Ten sam plik zmieniono w dwóch miejscach. Zostawiłem obie wersje.", "The same file was changed in two places. Both versions were kept."));
            if (report.Errors.Count > 0) Set(Mood.Problem, L.Pick("Nie zsynchronizowano: {0}", "Not synced: {0}").Replace("{0}", report.Errors[0]));
            else Set(Mood.Good, L.Pick("Zapisano na Dysku Google · {0}", "Saved to Google Drive · {0}").Replace("{0}", DateTime.Now.ToString("HH:mm")));
        }
        catch (Exception e)
        {
            if (life.IsCancellationRequested || !ReferenceEquals(session, login)) return;
            if (e is not (OperationCanceledException or HttpRequestException { StatusCode: null })) trouble = new SyncEvent(DateTime.UtcNow, SyncEvent.What.Problem, "", false, Explain(e)); // brak internetu to nie wydarzenie
            if (e is DriveSignedOutException) { Disconnect(); view.Toast(Explain(e)); } else Set(Mood.Problem, Explain(e));
        }
        finally
        {
            running = false;
            if (sync != null) History.Add(trouble == null ? sync.Report.Events : sync.Report.Events.Append(trouble));
            if (again) { again = false; Changed(); }
        }
    }

    private void ConfirmLater(SyncReport report)
    {
        soon.Stop(); every.Stop(); // bez zgody nie pytamy co dwie minuty
        var text = (report.FromDrive
            ? L.Pick("Na tym komputerze usunięto dużo elementów ({0}). Przenieść je do kosza także na Dysku Google?", "Many items ({0}) were deleted on this computer. Move them to the trash on Google Drive too?")
            : L.Pick("Na Dysku Google usunięto dużo elementów ({0}). Przenieść je do kosza także na tym komputerze?", "Many items ({0}) were deleted on Google Drive. Move them to the trash on this computer too?")).Replace("{0}", report.ConfirmDeletes.ToString());
        Set(Mood.Problem, L.Pick("Synchronizacja czeka na Twoją decyzję.", "Sync is waiting for your decision."));
        Dispatcher.UIThread.Post(async () => { if (await view.Ask(text, L.Pick("Przenieś do kosza", "Move to trash")) && !life.IsCancellationRequested) { every.Start(); await SyncAsync(true); } });
    }

    private static string Computer => new(Environment.MachineName.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_').Take(20).DefaultIfEmpty('2').ToArray());

    public static string Explain(Exception e) => e switch
    {
        DriveFullException => L.Pick("Na Dysku Google brakuje miejsca.", "Google Drive is out of space."),
        DriveSignedOutException { Message: "access_denied" } => L.Pick("Nie wyrażono zgody na stronie Google.", "Permission was not granted on the Google page."),
        DriveSignedOutException => L.Pick("Zgoda Google wygasła. Połącz Pulpit z Dyskiem ponownie.", "The Google permission has expired. Connect the desktop to Drive again."),
        HttpRequestException { StatusCode: null } or OperationCanceledException => L.Pick("Brak połączenia z Dyskiem Google. Spróbuję ponownie.", "No connection to Google Drive. It will be tried again."),
        _ => L.Pick("Nie udało się: {0}", "Failed: {0}").Replace("{0}", e.Message),
    };

    private static GoogleLogin.Saved? LoadToken(string file) { try { return JsonSerializer.Deserialize<GoogleLogin.Saved>(File.ReadAllText(file)) is { Refresh.Length: > 0 } s ? s : null; } catch { return null; } }

    /// <summary>Plik od początku ma prawa 600, więc inni użytkownicy komputera nigdy go nie odczytają.</summary>
    private static void SaveToken(string file, GoogleLogin.Saved s)
    {
        try
        {
            Directory.CreateDirectory(Store.Data); File.Delete(file);
            using var f = new FileStream(file, new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite });
            JsonSerializer.Serialize(f, s);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Console.Error.WriteLine(e.Message); }
    }

    private static SyncState LoadState()
    {
        try { if (JsonSerializer.Deserialize<SyncState>(File.ReadAllText(StateFile)) is { Items: not null, RootId: not null } s) { s.Items = new(s.Items, StringComparer.OrdinalIgnoreCase); return s; } } catch { }
        return new SyncState();
    }

    private void SaveState()
    {
        try { File.WriteAllText(StateFile + ".tmp", JsonSerializer.Serialize(state)); File.Move(StateFile + ".tmp", StateFile, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
