using Paker.Desktop;

namespace PakerMenedzer;

/// <summary>Okno kopiowania ze Zdjęć Google: zgoda i wybór w przeglądarce, postęp i podsumowanie.</summary>
internal sealed class PulpitPhotosWindow : IDisposable
{
    public readonly PulpitDialog Window; internal readonly Label Status; internal readonly Button Go, Again, Leave; internal readonly ProgressBar Bar; internal readonly LinkLabel Forget;
    /// <summary>Folder ze zdjęciami, gdy użytkownik chce go zobaczyć po zamknięciu okna.</summary>
    public string? Show { get; private set; }
    private readonly PulpitStore store; private readonly PulpitPhotos photos; private readonly Func<Task<GoogleLogin.Keys>> keys; private readonly Action<string> browser; private readonly string hint; private readonly Action<GoogleLogin.Saved?> keep; private readonly Action copied;
    private readonly CancellationTokenSource life = new(); private PhotoSession? session; private string address = "", folder = ""; private bool running, finished;

    /// <param name="keep">zapisuje zgodę; null = usuwa zapisaną</param>
    /// <param name="copied">na Pulpicie są nowe pliki</param>
    public PulpitPhotosWindow(PulpitStore store, PulpitPhotos photos, Func<Task<GoogleLogin.Keys>> keys, Action<string> browser, string hint, bool synced, bool known, Action<GoogleLogin.Saved?> keep, Action copied)
    {
        (this.store, this.photos, this.keys, this.browser, this.hint, this.keep, this.copied) = (store, photos, keys, browser, hint, keep, copied);
        Window = new PulpitDialog(L.Pick("Zdjęcia Google", "Google Photos"));
        Window.Note(L.Pick("Zaznaczysz zdjęcia i filmy na stronie Google, a program skopiuje je do folderu „Zdjęcia Google” na Pulpicie. Zobaczy tylko to, co zaznaczysz. Oryginały zostaną w Zdjęciach Google.",
            "You choose photos and videos on the Google page, and the program copies them to the “Google Photos” folder on the desktop. It sees only what you choose. The originals stay in Google Photos."));
        Window.Note(L.Pick("Google usuwa z kopii miejsce zrobienia zdjęcia, a filmy zamienia na MP4.", "Google removes the location from the copies and converts videos to MP4.") + (synced ? " " + L.Pick("Kopie trafią też na Dysk Google i zajmą tam miejsce.", "The copies will also go to Google Drive and take up space there.") : ""));
        Status = Window.Note("", true); Status.Visible = false; Status.AccessibleRole = AccessibleRole.Alert; Bar = Window.Progress(); Bar.Visible = false;
        Forget = Window.Link(L.Pick("Usuń zapisaną zgodę na Zdjęcia Google", "Remove the saved Google Photos permission"), () => { keep(null); Forget!.Visible = false; Say(L.Pick("Zgoda usunięta z programu. Dysk Google działa dalej.", "The permission was removed from the program. Google Drive keeps working.")); }); Forget.Visible = known;
        Go = Window.Button(L.Pick("Wybierz zdjęcia…", "Choose photos…"), true, Start); Leave = Window.AddCancel();
        Again = Window.Button(L.Pick("Otwórz stronę ponownie", "Open the page again"), false, () => { if (address.Length > 0) browser(address); }); Again.Visible = false;
        Window.FormClosed += (_, _) => life.Cancel();
    }

    public void Dispose() { life.Cancel(); Window.Dispose(); }
    private bool Gone => Window.IsDisposed || life.IsCancellationRequested;
    private void Say(string text) { Status.Text = text; Status.Visible = text.Length > 0; }

    private string Folder()
    {
        if (Directory.Exists(folder)) return folder;
        var name = L.Pick("Zdjęcia Google", "Google Photos"); var path = Path.Combine(store.Root, name);
        return folder = Directory.Exists(path) ? path : store.NewFolder(store.Root, name);
    }

    private async void Start()
    {
        if (finished) { Show = folder; Window.Done(); return; }
        if (running) return;
        running = true; Go.Enabled = false; Forget.Visible = false; bool retry = false;
        var progress = new Progress<PulpitPhotos.Progress>(p =>
        {
            if (Gone || !running) return;
            Again.Visible = p.Step != PulpitPhotos.Step.Copying; Bar.Visible = p.Step == PulpitPhotos.Step.Copying;
            if (p.Step == PulpitPhotos.Step.Copying) { Bar.Maximum = Math.Max(1, p.Total); Bar.Value = Math.Min(p.Done, Bar.Maximum); }
            Say(p.Step switch
            {
                PulpitPhotos.Step.SignIn => L.Pick("Dokończ logowanie w przeglądarce…", "Finish signing in in your browser…"),
                PulpitPhotos.Step.Choosing => L.Pick("Zaznacz zdjęcia w przeglądarce i kliknij tam „Gotowe”. To okno samo zauważy koniec.", "Choose photos in the browser and click “Done” there. This window will notice by itself."),
                _ => L.Pick("Kopiowanie: {0} z {1}", "Copying: {0} of {1}").Replace("{0}", Math.Min(p.Done + 1, p.Total).ToString()).Replace("{1}", p.Total.ToString()),
            });
        });
        try
        {
            Say(L.Pick("Łączenie ze Zdjęciami Google…", "Connecting to Google Photos…"));
            if (session == null)
            {
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(life.Token); limit.CancelAfter(TimeSpan.FromMinutes(5));
                void Open(string url) => Window.BeginInvoke(new Action(() => { if (Gone) return; address = url; try { browser(url); } catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { Say(PulpitView.Explain(e)); } }));
                var pages = new PulpitPhotos.Pages(L.Pick("Gotowe. Możesz zamknąć tę kartę i wrócić do Pulpitu Paker.", "Done. You can close this tab and return to Paker Desktop."), L.Pick("Nie udało się. Zamknij tę kartę i wróć do Pulpitu Paker.", "It didn’t work. Close this tab and return to Paker Desktop."));
                session = await Task.Run(() => photos.StartAsync(keys, Open, pages, hint, s => keep(s), progress, limit.Token)); address = session.Uri;
            }
            var s = session; var report = await Task.Run(() => photos.FinishAsync(s, Folder, progress, life.Token));
            if (report.Copied > 0 || report.Already > 0) copied();
            if (Gone) return;
            running = false; Say(PhotoTexts.Summary(report, L.Pick));
            if (report.Failed > 0) { session = s with { Ready = true }; retry = true; } else { session = null; finished = report.Copied + report.Already > 0; }
            if (finished) { Go.Text = L.Pick("Pokaż folder", "Show the folder"); Leave.Text = L.Pick("Zamknij", "Close"); }
        }
        catch (Exception e)
        {
            var old = session; session = null;
            if (life.IsCancellationRequested) { if (old != null) _ = Task.Run(() => photos.ForgetAsync(old)); copied(); return; } // część zdjęć mogła się już skopiować
            running = false; retry = true; Say(PhotoTexts.Explain(e, L.Pick));
        }
        finally
        {
            running = false;
            if (!Gone) { Again.Visible = Bar.Visible = false; Go.Enabled = true; if (retry) Go.Text = L.Pick("Spróbuj ponownie", "Try again"); Window.Activate(); }
        }
    }
}
