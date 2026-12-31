using System.Text.Json;
using Android.Content;
using Android.Net;
using Android.Security.Keystore;
using Javax.Crypto;
using Javax.Crypto.Spec;
using Paker.Desktop;
using CipherMode = Javax.Crypto.CipherMode;

namespace PakerMenedzer.Droid;

/// <summary>Pliki Pulpitu na tym urządzeniu i ich synchronizacja z Dyskiem Google. Jeden obiekt na cały program; wszystkie metody woła się z wątku okna.</summary>
internal sealed class PulpitLink
{
    public enum Mood { Off, Connecting, Working, Waiting, Good, Problem }
    private const string KeysUrl = "https://pakersoft.com/clouds/config.js", KeyName = "paker-pulpit-google";
    private static PulpitLink? one;
    public static PulpitLink Get() => one ??= new PulpitLink();

    private static Context App => Android.App.Application.Context;
    // zgoda, stan i historia leżą poza kopią zapasową Androida
    private static string Data(string name) => Path.Combine(App.NoBackupFilesDir!.AbsolutePath, name);
    private static ISharedPreferences Prefs => App.GetSharedPreferences("pulpit", FileCreationMode.Private)!;

    public PulpitStore Store { get; } = new(Path.Combine(App.FilesDir!.AbsolutePath, "Pulpit"));
    public PulpitHistory History { get; } = new(Data("pulpit-historia.json"));
    private readonly HttpClient http; private GoogleLogin login; private SyncState state;
    private volatile Dictionary<string, string> ids = new();
    private CancellationTokenSource? signing; private bool running, again; private int stamp;

    public Mood Now { get; private set; }
    public string Message { get; private set; } = "";
    public bool Connected => login.Session != null;
    public string Email => login.Session?.Email ?? "";
    public string? FolderUrl => Connected && state.RootId.Length > 0 ? "https://drive.google.com/drive/folders/" + System.Uri.EscapeDataString(state.RootId) : null;
    public bool WifiOnly { get => Prefs.GetBoolean("tylko-wifi", true); set => Prefs.Edit()!.PutBoolean("tylko-wifi", value)!.Apply(); }
    public string Wallpaper { get => PulpitWidzet.Wallpaper(Prefs); set => Prefs.Edit()!.PutString("tapeta", value)!.PutBoolean("tapeta-paker", true)!.Apply(); }

    // ───────── układ ikon ─────────
    public bool IconsLocked { get => Prefs.GetBoolean("ikony-zablokowane", false); set => Prefs.Edit()!.PutBoolean("ikony-zablokowane", value)!.Apply(); }
    private sealed record Kept(DateTime At, string Order, PulpitLayout Layout);
    private static Kept? Load() { try { return Prefs.GetString("uklad-zapisany", null) is { } t && JsonSerializer.Deserialize<Kept>(t) is { Order: not null, Layout: not null } k ? k : null; } catch (JsonException) { return null; } }
    /// <summary>Kiedy zapisano układ; null = jeszcze nigdy.</summary>
    public DateTime? KeptAt => Load()?.At;
    public void KeepIcons() => Prefs.Edit()!.PutString("uklad-zapisany", JsonSerializer.Serialize(new Kept(DateTime.Now, PulpitKolejnosc.Export(), Layout.Copy())))!.Apply();
    public void RestoreIcons() { if (Load() is not { } k) return; PulpitKolejnosc.Import(k.Order); if (k.Layout.Clean().Frames.Count > 0) Layout.Frames = k.Layout.Frames; SaveLayout(); }

    /// <summary>Własny obraz na tapetę, już obrócony i zmniejszony.</summary>
    public const string OwnWall = "wlasna"; public static string OwnFile => Path.Combine(App.FilesDir!.AbsolutePath, "pulpit-tapeta.jpg");

    public PulpitFoto Photos { get; }
    // poza Pulpitem, więc odszyfrowana kopia nie trafi na Dysk Google; z kopii zapasowej Androida też jest wyłączona
    public PulpitSejf Sejf { get; } = new(Path.Combine(App.FilesDir!.AbsolutePath, "sejf-otwarte"), Prefs);

    // ───────── PIN, karteczki i ramki ─────────
    public PulpitPin Pin { get; } = new(Data("pulpit-pin.json"));
    /// <summary>Pulpit czeka na PIN.</summary>
    public bool Locked { get; set; }
    public event Action? LockChanged;
    private DateTime? left;
    public void LockNow() { if (!Pin.On) return; Locked = true; Sejf.Close(true); LockChanged?.Invoke(); }
    public void Left() => left = DateTime.UtcNow;
    /// <summary>Powrót na Pulpit: po minucie gdzie indziej trzeba podać PIN, a Sejf mógł się już zamknąć.</summary>
    public void Back() { if (left is { } at && Pin.On && DateTime.UtcNow - at > TimeSpan.FromMinutes(1)) { Locked = true; Sejf.Close(); } left = null; Sejf.Check(); }

    public PulpitExtras Extras { get; } = new(Path.Combine(App.FilesDir!.AbsolutePath, "pulpit-dodatki.json"));
    private static string LayoutFile => Path.Combine(App.FilesDir!.AbsolutePath, "pulpit-uklad.json");
    public PulpitLayout Layout { get; } = LoadLayout();
    private static PulpitLayout LoadLayout() { try { if (File.Exists(LayoutFile)) return (JsonSerializer.Deserialize<PulpitLayout>(File.ReadAllText(LayoutFile)) ?? new()).Clean(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { } return new(); }
    public void SaveLayout() { File.WriteAllText(LayoutFile + ".tmp", JsonSerializer.Serialize(Layout)); File.Move(LayoutFile + ".tmp", LayoutFile, true); }

    /// <summary>Zmienił się stan (Message, Now); true = zmieniły się też pliki.</summary>
    public event Action<bool>? Changed;
    public event Action<string>? Said;
    /// <summary>Duże usunięcie czeka na zgodę.</summary>
    public SyncReport? Asking { get; private set; }

    private PulpitLink()
    {
#if PULPIT_TEST
        // próba na emulatorze: ten sam program, tylko zamiast Google odpowiada udawany Dysk
        http = new HttpClient(PulpitProba.Google()); login = new GoogleLogin(http, new GoogleLogin.Saved { Id = "1", Secret = "s", Refresh = "r", Email = "test@example.com" }); state = new SyncState(); var foto = login.Session;
#else
        http = new HttpClient(Handler()) { Timeout = TimeSpan.FromMinutes(30) };
        login = new GoogleLogin(http, LoadToken("pulpit-google.bin")); state = LoadState(); var foto = LoadToken("pulpit-zdjecia.bin");
#endif
        Photos = new PulpitFoto(Store, http, foto, KeysAsync, Prefs, s => { if (s != null) SaveToken("pulpit-zdjecia.bin", s); else try { File.Delete(Data("pulpit-zdjecia.bin")); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } });
        Snapshot(); if (Connected) Now = Mood.Good;
        Locked = Pin.On; Sejf.Failed += e => Said?.Invoke(Explain(e));
        App.RegisterReceiver(new PulpitSejf.Screen(() => { Sejf.ScreenOff(); LockNow(); }), new IntentFilter(Intent.ActionScreenOff));
    }

    /// <summary>Przekierowania wyłączone, żeby token nie trafił pod inny adres.</summary>
    internal static HttpMessageHandler Handler() => new SocketsHttpHandler { AllowAutoRedirect = false, ConnectTimeout = TimeSpan.FromSeconds(20) };

    private void Set(Mood mood, string message, bool files = false) { Now = mood; Message = message; Changed?.Invoke(files); if (files) PulpitWidzet.Refresh(App); }

    // ───────── logowanie ─────────
    private async Task<GoogleLogin.Keys> KeysAsync(CancellationToken ct) => GoogleLogin.ReadKeys(await http.GetStringAsync(KeysUrl, ct)) ?? throw new HttpRequestException("config");

    public async Task ConnectAsync(Action<string> browser)
    {
        if (Now == Mood.Connecting) { signing?.Cancel(); return; }
        using var cancel = signing = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        Set(Mood.Connecting, L.Pick("Dokończ logowanie w przeglądarce…", "Finish signing in in your browser…"));
        try
        {
            var done = L.Pick("Gotowe. Możesz zamknąć tę kartę i wrócić do Pulpitu Paker.", "Done. You can close this tab and return to Paker Desktop.");
            var main = SynchronizationContext.Current!; Exception? failed = null;
            await Task.Run(async () =>
            {
                var keys = await KeysAsync(cancel.Token);
                await login.SignInAsync(keys, url => main.Post(_ => { try { browser(url); } catch (Exception e) { failed = e; cancel.Cancel(); } }, null), done, cancel.Token);
            });
            state = new SyncState(); SaveState(); Snapshot(); SaveToken("pulpit-google.bin", login.Session); // inne konto = zaczynamy od porównania obu stron
            Set(Mood.Good, ""); await SyncAsync(false, true);
        }
        catch (Exception e)
        {
            var text = e switch
            {
                System.OperationCanceledException => L.Pick("Logowanie przerwane.", "Sign-in cancelled."),
                DriveSignedOutException { Message: "scope" } => L.Pick("Na stronie Google zaznacz zgodę na pliki i połącz ponownie.", "On the Google page, tick the permission for files and connect again."),
                _ => Explain(e),
            };
            Set(Connected ? Mood.Problem : Mood.Off, text); Said?.Invoke(text);
        }
        finally { signing = null; }
    }

    /// <summary>Usuwa zgodę z tego urządzenia. Pliki zostają tu i na Dysku.</summary>
    public void Disconnect()
    {
        stamp++; login = new GoogleLogin(http, null); state = new SyncState(); Asking = null; Snapshot();
        foreach (var f in new[] { Data("pulpit-google.bin"), Data("pulpit-sync.json") }) try { File.Delete(f); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        Set(Mood.Off, "");
    }

    // ───────── wcześniejsze wersje ─────────
    private void Snapshot() => ids = state.Items.Where(p => !p.Value.Folder).ToDictionary(p => p.Key, p => p.Value.Id, StringComparer.OrdinalIgnoreCase);
    private string Rel(string path) => Path.GetRelativePath(Store.Root, path).Replace('\\', '/');
    public PulpitVersions? Versions(string path) => ids.TryGetValue(Rel(path), out var id) ? new PulpitVersions(Store, new DriveApi(http, login), id, path) : null;
    public void Restored(string path) { History.Add(new[] { new SyncEvent(DateTime.UtcNow, SyncEvent.What.Restored, Rel(path)) }); Soon(); }

    // ───────── synchronizacja ─────────
    /// <summary>Po zmianie na Pulpicie: synchronizacja po chwili spokoju.</summary>
    public async void Soon(int wait = 4000)
    {
        if (!Connected) return;
        int mine = ++stamp; await Task.Delay(wait); if (mine == stamp && Asking == null) await SyncAsync(false);
    }

    private static bool Metered => (App.GetSystemService(Context.ConnectivityService) as ConnectivityManager)?.IsActiveNetworkMetered ?? false;

    /// <param name="now">użytkownik sam o to poprosił, więc wolno też przez płatną sieć</param>
    public async Task SyncAsync(bool allowDeletes, bool now = false)
    {
        if (!Connected || Now == Mood.Connecting) return;
        if (running) { again = true; return; }
        if (!now && WifiOnly && Metered) { Set(Mood.Waiting, L.Pick("Czekam na Wi‑Fi.", "Waiting for Wi‑Fi.")); return; }
        running = true; stamp++; Asking = null; PulpitSync? sync = null; SyncEvent? trouble = null; var (session, current) = (login, state); bool files = false;
        try
        {
            Set(Mood.Working, L.Pick("Synchronizowanie z Dyskiem Google…", "Syncing with Google Drive…"));
            sync = new PulpitSync(Store, new DriveApi(http, session), current, L.Pick("Pulpit Paker", "Paker Desktop"), Device, () => { if (ReferenceEquals(current, state)) { SaveState(); Snapshot(); } });
            var report = await Task.Run(() => sync.RunAsync(allowDeletes, CancellationToken.None));
            if (!ReferenceEquals(session, login)) return;
            files = report.Changes + report.Conflicts > 0;
            if (report.ConfirmDeletes > 0) { Asking = report; Set(Mood.Problem, L.Pick("Synchronizacja czeka na Twoją decyzję.", "Sync is waiting for your decision."), files); return; }
            if (report.Conflicts > 0) Said?.Invoke(L.Pick("Ten sam plik zmieniono w dwóch miejscach. Zostawiłem obie wersje.", "The same file was changed in two places. Both versions were kept."));
            if (report.Errors.Count > 0) Set(Mood.Problem, L.Pick("Nie zsynchronizowano: {0}", "Not synced: {0}").Replace("{0}", report.Errors[0]), files);
            else Set(Mood.Good, L.Pick("Zapisano na Dysku Google · {0}", "Saved to Google Drive · {0}").Replace("{0}", DateTime.Now.ToString("t")), files);
        }
        catch (Exception e)
        {
            if (!ReferenceEquals(session, login)) return;
            bool offline = Offline(e); if (!offline) trouble = new SyncEvent(DateTime.UtcNow, SyncEvent.What.Problem, "", false, Explain(e));
            if (e is DriveSignedOutException) { Disconnect(); Said?.Invoke(Explain(e)); } else Set(Mood.Problem, Explain(e), true);
        }
        finally
        {
            running = false;
            if (sync != null) History.Add(trouble == null ? sync.Report.Events : sync.Report.Events.Append(trouble));
            if (again) { again = false; Soon(); }
        }
    }

    public void Refused() { Asking = null; stamp++; }

    private static string Device => new string((Android.OS.Build.Model ?? "").Where(c => char.IsLetterOrDigit(c) || c is '-' or '_' or ' ').Take(20).DefaultIfEmpty('2').ToArray()).Trim() is { Length: > 0 } s ? s : "2";
    internal static bool Offline(Exception e) => e is HttpRequestException { StatusCode: null } or System.OperationCanceledException or HttpIOException;

    internal static string Explain(Exception e) => e switch
    {
        DriveFullException => L.Pick("Na Dysku Google brakuje miejsca.", "Google Drive is out of space."),
        DriveSignedOutException { Message: "access_denied" } => L.Pick("Nie wyrażono zgody na stronie Google.", "Permission was not granted on the Google page."),
        DriveSignedOutException => L.Pick("Zgoda Google wygasła. Połącz Pulpit z Dyskiem ponownie.", "The Google permission has expired. Connect the desktop to Drive again."),
        ActivityNotFoundException => L.Pick("Na tym urządzeniu nie ma przeglądarki internetowej.", "There is no web browser on this device."),
        IOException { Message: "md5" } => L.Pick("Ta wersja pobrała się z błędem. Spróbuj ponownie.", "This version was downloaded with an error. Try again."),
        IOException { Message: "damaged" } => L.Pick("Zaszyfrowany plik jest uszkodzony.", "The encrypted file is damaged."),
        IOException { Message: "locked" } => L.Pick("Sejf jest zamknięty.", "The vault is closed."),
        IOException { Message: "nohead" } => L.Pick("Brakuje pliku z kluczem Sejfu. Poczekaj, aż skończy się synchronizacja z Dyskiem Google.", "The vault’s key file is missing. Wait until syncing with Google Drive finishes."),
        IOException { Message: "notyet" } => L.Pick("Ten plik nie pobrał się jeszcze z Dysku Google.", "This file has not been downloaded from Google Drive yet."),
        IOException { Message: "link" } => L.Pick("Folder zawiera łącze do innego miejsca, więc nie da się go włożyć do Sejfu.", "The folder contains a link to another place, so it can’t be put in the vault."),
        IOException { Message: "missing" } => L.Pick("Tego pliku już nie ma.", "This file no longer exists."),
        IOException { Message: "exists" } => L.Pick("Taka nazwa już jest w tym folderze.", "This name already exists in this folder."),
        IOException { Message: "loop" } => L.Pick("Nie można włożyć folderu do niego samego.", "A folder can’t be placed inside itself."),
        _ when Offline(e) => L.Pick("Brak połączenia z Dyskiem Google. Spróbuję ponownie.", "No connection to Google Drive. It will be tried again."),
        _ => L.Pick("Nie udało się: {0}", "Failed: {0}").Replace("{0}", e.Message),
    };

    // ───────── zapis: zgoda zaszyfrowana kluczem, którego Android nie oddaje programom ─────────
    private static Java.Security.IKey Secret()
    {
        var keys = Java.Security.KeyStore.GetInstance("AndroidKeyStore")!; keys.Load(null);
        if (keys.GetKey(KeyName, null) is { } old) return old;
        var make = KeyGenerator.GetInstance("AES", "AndroidKeyStore")!;
        make.Init(new KeyGenParameterSpec.Builder(KeyName, KeyStorePurpose.Encrypt | KeyStorePurpose.Decrypt).SetBlockModes("GCM")!.SetEncryptionPaddings("NoPadding")!.Build());
        return make.GenerateKey()!;
    }

    internal static byte[] Lock(byte[] plain) { var c = Cipher.GetInstance("AES/GCM/NoPadding")!; c.Init(CipherMode.EncryptMode, Secret()); var body = c.DoFinal(plain)!; return c.GetIV()!.Concat(body).ToArray(); }
    internal static byte[] Unlock(byte[] data) { var c = Cipher.GetInstance("AES/GCM/NoPadding")!; c.Init(CipherMode.DecryptMode, Secret(), new GCMParameterSpec(128, data[..12])); return c.DoFinal(data[12..])!; }

    private static GoogleLogin.Saved? LoadToken(string file)
    {
        try { return File.Exists(Data(file)) && JsonSerializer.Deserialize<GoogleLogin.Saved>(Unlock(File.ReadAllBytes(Data(file)))) is { Refresh.Length: > 0 } s ? s : null; }
        catch { return null; }
    }
    private static void SaveToken(string file, GoogleLogin.Saved? session) { try { File.WriteAllBytes(Data(file), Lock(JsonSerializer.SerializeToUtf8Bytes(session))); } catch { } }

    private static SyncState LoadState()
    {
        try
        {
            if (File.Exists(Data("pulpit-sync.json")) && JsonSerializer.Deserialize<SyncState>(File.ReadAllText(Data("pulpit-sync.json"))) is { Items: not null, RootId: not null } s) { s.Items = new(s.Items, StringComparer.OrdinalIgnoreCase); return s; }
        }
        catch { }
        return new SyncState();
    }
    private void SaveState()
    {
        try { var file = Data("pulpit-sync.json"); File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(state)); File.Move(file + ".tmp", file, true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
