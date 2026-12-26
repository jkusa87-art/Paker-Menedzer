using System.Text.Json;
using Android.Content;
using Paker.Desktop;

namespace PakerMenedzer.Droid;

/// <summary>Kopiowanie ze Zdjęć Google na osobnej zgodzie. Rozpoczęty wybór jest zapisany, bo Android może zamknąć Menedżera, gdy użytkownik jest w przeglądarce.</summary>
internal sealed class PulpitFoto
{
    private sealed record Pending(PhotoSession Session, string Folder);
    private readonly PulpitStore store; private readonly GoogleLogin login; private readonly PulpitPhotos photos; private readonly Func<CancellationToken, Task<GoogleLogin.Keys>> keys;
    private readonly ISharedPreferences prefs; private readonly Action<GoogleLogin.Saved?> keep; private CancellationTokenSource? stop; private Pending? left;

    /// <summary>Co się teraz dzieje; pusty tekst = nic.</summary>
    public string Message { get; private set; } = "";
    public bool Busy => stop != null;
    /// <summary>Adres wyboru, gdy użytkownik zamknął kartę przez pomyłkę.</summary>
    public string Address { get; private set; } = "";
    public bool Known => login.Session != null;
    public string Email => login.Session?.Email ?? "";
    /// <summary>true = są nowe pliki.</summary>
    public event Action<bool>? Changed;
    /// <summary>Koniec: komunikat i czy można ponowić bez wybierania od nowa.</summary>
    public event Action<string, bool>? Done;

    public PulpitFoto(PulpitStore store, HttpClient http, GoogleLogin.Saved? saved, Func<CancellationToken, Task<GoogleLogin.Keys>> keys, ISharedPreferences prefs, Action<GoogleLogin.Saved?> keep)
    {
        (this.store, this.keys, this.prefs, this.keep) = (store, keys, prefs, keep);
        login = new GoogleLogin(http, saved, scope: PhotosApi.Scope); photos = new PulpitPhotos(store, login, new PhotosApi(http, login));
    }

    private void Save(Pending? p) { var e = prefs.Edit()!; if (p == null) e.Remove("zdjecia-wybor"); else e.PutString("zdjecia-wybor", JsonSerializer.Serialize(p)); e.Commit(); }
    private void Set(string text, bool files = false) { Message = text; Changed?.Invoke(files); }
    public void Cancel() => stop?.Cancel();
    public void Forget() { login.Forget(); keep(null); }

    /// <summary>Zaczyna nowy wybór. Na samym Pulpicie zdjęcia trafiają do folderu „Zdjęcia Google”, w innym folderze – prosto do niego.</summary>
    public Task StartAsync(string dir, string hint, Action<string> browser) => RunAsync(null, dir, hint, browser);
    public Task RetryAsync() => left is { } p ? RunAsync(p, p.Folder, "", _ => { }) : Task.CompletedTask;

    /// <summary>Po powrocie do programu, który Android w międzyczasie zamknął.</summary>
    public void Resume()
    {
        if (Busy || prefs.GetString("zdjecia-wybor", null) is not { } text) return;
        Pending? p = null; try { p = JsonSerializer.Deserialize<Pending>(text); } catch (JsonException) { }
        if (p?.Session is not { Id.Length: > 0 } s || s.Until < DateTime.UtcNow || !Known) { Save(null); return; }
        _ = RunAsync(p, p.Folder, "", _ => { });
    }

    private async Task RunAsync(Pending? old, string dir, string hint, Action<string> browser)
    {
        if (Busy) return;
        using var cancel = stop = new CancellationTokenSource(); var main = SynchronizationContext.Current!; Exception? broken = null; left = null; PhotoSession? session = old?.Session;
        var progress = new Progress<PulpitPhotos.Progress>(p =>
        {
            if (stop != cancel) return;
            if (p.Step == PulpitPhotos.Step.Copying) Address = "";
            Set(p.Step switch
            {
                PulpitPhotos.Step.SignIn => L.Pick("Dokończ logowanie w przeglądarce…", "Finish signing in in your browser…"),
                PulpitPhotos.Step.Choosing => L.Pick("Zaznacz zdjęcia na stronie Google, dotknij tam „Gotowe” i wróć tutaj.", "Choose photos on the Google page, tap “Done” there and come back here."),
                _ => L.Pick("Kopiowanie: {0} z {1}", "Copying: {0} of {1}").Replace("{0}", Math.Min(p.Done + 1, p.Total).ToString()).Replace("{1}", p.Total.ToString()),
            }, p.Step == PulpitPhotos.Step.Copying && p.Done > 0 && p.Done % 10 == 0);
        });
        string text; bool retry = false, files = false;
        try
        {
            Set(L.Pick("Łączenie ze Zdjęciami Google…", "Connecting to Google Photos…"));
            if (session == null)
            {
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel.Token); limit.CancelAfter(TimeSpan.FromMinutes(5));
                void Open(string url) => main.Post(_ => { Address = url; try { browser(url); } catch (Exception e) { broken = e; cancel.Cancel(); } }, null);
                var pages = new PulpitPhotos.Pages(L.Pick("Gotowe. Możesz zamknąć tę kartę i wrócić do Pulpitu Paker.", "Done. You can close this tab and return to Paker Desktop."), L.Pick("Nie udało się. Zamknij tę kartę i wróć do Pulpitu Paker.", "It didn’t work. Close this tab and return to Paker Desktop."));
                session = await Task.Run(() => photos.StartAsync(() => keys(limit.Token), Open, pages, hint, s => keep(s), progress, limit.Token)); Address = session.Uri; Save(new Pending(session, dir));
            }
            var report = await Task.Run(() => photos.FinishAsync(session, () => Folder(dir), progress, cancel.Token)); files = report.Copied > 0;
            text = PhotoTexts.Summary(report, L.Pick); if (report.Failed > 0) { retry = true; left = new Pending(session with { Ready = true }, dir); }
        }
        catch (Exception e)
        {
            files = true; // część zdjęć mogła się już skopiować
            if (cancel.IsCancellationRequested && session is { } s) _ = Task.Run(() => photos.ForgetAsync(s));
            text = broken != null ? PulpitLink.Explain(broken) : cancel.IsCancellationRequested ? "" : PhotoTexts.Explain(e, L.Pick);
        }
        stop = null; Address = ""; Save(null); Set("", files); if (text.Length > 0) Done?.Invoke(text, retry);
    }

    private string Folder(string dir)
    {
        if (Directory.Exists(dir) && !dir.Equals(store.Root, StringComparison.OrdinalIgnoreCase)) return dir;
        var name = L.Pick("Zdjęcia Google", "Google Photos"); var path = Path.Combine(store.Root, name);
        return Directory.Exists(path) ? path : store.NewFolder(store.Root, name);
    }
}
