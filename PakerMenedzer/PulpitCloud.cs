using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Paker.Desktop;

namespace PakerMenedzer;

/// <summary>Połączenie Pulpitu z Dyskiem Google: logowanie, zapisana zgoda (zaszyfrowana przez Windows) i synchronizacja w tle.</summary>
internal sealed class PulpitCloud : IDisposable
{
    public enum Mood { Off, Connecting, Working, Good, Problem }
    private const string KeysUrl = "https://pakersoft.com/clouds/config.js";
    private static readonly byte[] Purpose = "Paker.Pulpit.Google"u8.ToArray();
    private static string TokenFile => Path.Combine(App.DataDir, "pulpit-google.bin");
    // osobna zgoda: można ją usunąć, a Dysk działa dalej
    private static string PhotosFile => Path.Combine(App.DataDir, "pulpit-zdjecia.bin");
    private static string StateFile => Path.Combine(App.DataDir, "pulpit-sync.json");

    private readonly PulpitView view;
    private readonly HttpClient http = new(new HttpClientHandler { AllowAutoRedirect = false
#if WIN7 // Windows 7 zna TLS 1.2, ale sam go nie wybiera
            , SslProtocols = System.Security.Authentication.SslProtocols.Tls12
#endif
        }) { Timeout = TimeSpan.FromMinutes(30) };
    private readonly System.Windows.Forms.Timer soon = new() { Interval = 5000 }, every = new() { Interval = 120_000 };
    private readonly CancellationTokenSource life = new();
    private GoogleLogin login; private SyncState state;
    private CancellationTokenSource? signing; private bool running, again;

    public PulpitHistory History { get; } = new(Path.Combine(App.DataDir, "pulpit-historia.json"));
    // ścieżka → id na Dysku. Migawka, bo samą listę zmienia synchronizacja w tle
    private volatile Dictionary<string, string> ids = new();

    public Mood Now { get; private set; }
    public string Message { get; private set; } = "";
    public bool Connected => login.Session != null;
    public string Email => login.Session?.Email ?? "";
    public string? FolderUrl => Connected && state.RootId.Length > 0 ? "https://drive.google.com/drive/folders/" + Uri.EscapeDataString(state.RootId) : null;

    public PulpitCloud(PulpitView view)
    {
        this.view = view;
        login = new GoogleLogin(http, LoadToken(TokenFile)); state = LoadState(); Snapshot();
        soon.Tick += (_, _) => { soon.Stop(); _ = SyncAsync(false); };
        every.Tick += (_, _) => _ = SyncAsync(false);
        if (Connected) { Set(Mood.Good, ""); soon.Start(); every.Start(); }
    }

    public void Dispose() { life.Cancel(); signing?.Cancel(); soon.Dispose(); every.Dispose(); }

    private void Set(Mood mood, string message) { Now = mood; Message = message; view.CloudChanged(); }

    /// <summary>Zmiana na pulpicie: synchronizacja po 5 sekundach spokoju.</summary>
    public void Changed() { if (!Connected || life.IsCancellationRequested) return; soon.Stop(); soon.Start(); }

    // ───────── logowanie ─────────
    private async Task<GoogleLogin.Keys> KeysAsync(CancellationToken ct) => GoogleLogin.ReadKeys(await http.GetStringAsync(KeysUrl, ct)) ?? throw new HttpRequestException("config");

    public bool PhotosShown => PhotosApi.Ready || File.Exists(PhotosFile);
    /// <summary>Kopiowanie ze Zdjęć Google na osobnej zgodzie. Działa też bez połączenia z Dyskiem.</summary>
    public PulpitPhotosWindow Photos()
    {
        var saved = LoadToken(PhotosFile); var photos = new GoogleLogin(http, saved, scope: PhotosApi.Scope);
        return new PulpitPhotosWindow(view.Store, new PulpitPhotos(view.Store, photos, new PhotosApi(http, photos)), () => KeysAsync(life.Token), url => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose(),
            Email.Length > 0 ? Email : saved?.Email ?? "", Connected, saved != null, s => { if (s != null) SaveToken(PhotosFile, s); else { photos.Forget(); try { File.Delete(PhotosFile); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } } },
            () => { view.RefreshAll(); Changed(); });
    }

    public async Task ConnectAsync()
    {
        if (Now == Mood.Connecting) { signing?.Cancel(); return; }
        using var cancel = signing = CancellationTokenSource.CreateLinkedTokenSource(life.Token); cancel.CancelAfter(TimeSpan.FromMinutes(5));
        Set(Mood.Connecting, L.Pick("Dokończ logowanie w przeglądarce…", "Finish signing in in your browser…"));
        try
        {
            var keys = await KeysAsync(cancel.Token);
            await login.SignInAsync(keys, url => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose(),
                L.Pick("Gotowe. Możesz zamknąć tę kartę i wrócić do Pulpitu Paker.", "Done. You can close this tab and return to Paker Desktop."), cancel.Token);
            if (life.IsCancellationRequested) return;
            state = new SyncState(); SaveState(); SaveToken(TokenFile, login.Session); // inne konto = zaczynamy od porównania obu stron
            view.FindForm()?.Activate(); every.Start();
            Set(Mood.Good, ""); await SyncAsync(false);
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
            Set(Connected ? Mood.Problem : Mood.Off, text); view.Host.Say(text);
        }
        finally { signing = null; }
    }

    /// <summary>Usuwa zgodę z tego komputera. Pliki zostają tu i na Dysku. Zgody nie cofamy u Google, bo jest wspólna z innymi programami Paker.</summary>
    public void Disconnect()
    {
        soon.Stop(); every.Stop(); login = new GoogleLogin(http, null); state = new SyncState(); Snapshot();
        foreach (var f in new[] { TokenFile, StateFile }) try { File.Delete(f); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        Set(Mood.Off, "");
    }

    // ───────── wcześniejsze wersje ─────────
    private void Snapshot() => ids = state.Items.Where(p => !p.Value.Folder).ToDictionary(p => p.Key, p => p.Value.Id, StringComparer.OrdinalIgnoreCase);
    private string Rel(string path) => Path.GetRelativePath(view.Store.Root, path).Replace('\\', '/');
    /// <summary>null, gdy pliku nie ma jeszcze na Dysku (nowy albo dopiero co przeniesiony).</summary>
    public PulpitVersions? Versions(string path) => ids.TryGetValue(Rel(path), out var id) ? new PulpitVersions(view.Store, new DriveApi(http, login), id, path) : null;
    public void Restored(string path) { History.Add(new[] { new SyncEvent(DateTime.UtcNow, SyncEvent.What.Restored, Rel(path)) }); Changed(); }

    // ───────── synchronizacja ─────────
    public async Task SyncAsync(bool allowDeletes)
    {
        if (!Connected || Now == Mood.Connecting || life.IsCancellationRequested) return;
        if (running) { again = true; return; }
        running = true; soon.Stop();
        var (session, now) = (login, state); PulpitSync? sync = null; SyncEvent? trouble = null;
        try
        {
            Set(Mood.Working, L.Pick("Synchronizowanie z Dyskiem Google…", "Syncing with Google Drive…"));
            sync = new PulpitSync(view.Store, new DriveApi(http, session), now, L.Pick("Pulpit Paker", "Paker Desktop"), Computer, () => { if (ReferenceEquals(now, state)) { SaveState(); Snapshot(); } });
            var report = await Task.Run(() => sync.RunAsync(allowDeletes, life.Token));
            if (life.IsCancellationRequested || !ReferenceEquals(session, login)) return;
            if (report.Changes + report.Conflicts > 0) view.RefreshAll();
            if (report.ConfirmDeletes > 0) { ConfirmLater(report); return; }
            if (report.Conflicts > 0) view.Host.Say(L.Pick("Ten sam plik zmieniono w dwóch miejscach. Zostawiłem obie wersje.", "The same file was changed in two places. Both versions were kept."));
            if (report.Errors.Count > 0) Set(Mood.Problem, L.Pick("Nie zsynchronizowano: {0}", "Not synced: {0}").Replace("{0}", report.Errors[0]));
            else Set(Mood.Good, L.Pick("Zapisano na Dysku Google · {0}", "Saved to Google Drive · {0}").Replace("{0}", DateTime.Now.ToString("t")));
        }
        catch (Exception e)
        {
            if (life.IsCancellationRequested || !ReferenceEquals(session, login)) return;
            if (e is not (OperationCanceledException or HttpRequestException { StatusCode: null })) trouble = new SyncEvent(DateTime.UtcNow, SyncEvent.What.Problem, "", false, Explain(e)); // brak internetu to nie wydarzenie
            if (e is DriveSignedOutException) { Disconnect(); view.Host.Say(Explain(e)); }
            else Set(Mood.Problem, Explain(e));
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
            : L.Pick("Na Dysku Google usunięto dużo elementów ({0}). Przenieść je do kosza także na tym komputerze?", "Many items ({0}) were deleted on Google Drive. Move them to the trash on this computer too?"));
        Set(Mood.Problem, L.Pick("Synchronizacja czeka na Twoją decyzję.", "Sync is waiting for your decision."));
        view.BeginInvoke(new Action(() => { if (life.IsCancellationRequested || !view.Ask(text, report.ConfirmDeletes)) return; every.Start(); _ = SyncAsync(true); }));
    }

    private static string Computer => new(Environment.MachineName.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_').Take(20).DefaultIfEmpty('2').ToArray());

    internal static string Explain(Exception e) => e switch
    {
        DriveFullException => L.Pick("Na Dysku Google brakuje miejsca.", "Google Drive is out of space."),
        DriveSignedOutException { Message: "access_denied" } => L.Pick("Nie wyrażono zgody na stronie Google.", "Permission was not granted on the Google page."),
        DriveSignedOutException => L.Pick("Zgoda Google wygasła. Połącz Pulpit z Dyskiem ponownie.", "The Google permission has expired. Connect the desktop to Drive again."),
        HttpRequestException { StatusCode: null } or OperationCanceledException => L.Pick("Brak połączenia z Dyskiem Google. Spróbuję ponownie.", "No connection to Google Drive. It will be tried again."),
        _ => L.Pick("Nie udało się: {0}", "Failed: {0}").Replace("{0}", e.Message),
    };

    // ───────── zapis na tym komputerze ─────────
    private static GoogleLogin.Saved? LoadToken(string file)
    {
        try { return File.Exists(file) ? JsonSerializer.Deserialize<GoogleLogin.Saved>(ProtectedData.Unprotect(File.ReadAllBytes(file), Purpose, DataProtectionScope.CurrentUser)) is { Refresh.Length: > 0 } s ? s : null : null; }
        catch { return null; }
    }

    private static void SaveToken(string file, GoogleLogin.Saved? session) { try { File.WriteAllBytes(file, ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(session), Purpose, DataProtectionScope.CurrentUser)); } catch (Exception e) when (e is IOException or UnauthorizedAccessException or CryptographicException) { } }

    private static SyncState LoadState()
    {
        try
        {
            if (File.Exists(StateFile) && JsonSerializer.Deserialize<SyncState>(File.ReadAllText(StateFile)) is { Items: not null, RootId: not null } s) { s.Items = new(s.Items, StringComparer.OrdinalIgnoreCase); return s; }
        }
        catch { }
        return new SyncState();
    }

    private void SaveState()
    {
        try { var temp = StateFile + ".tmp"; File.WriteAllText(temp, JsonSerializer.Serialize(state)); File.Move(temp, StateFile, true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
