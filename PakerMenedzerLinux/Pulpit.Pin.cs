using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Paker.Desktop;

namespace Paker.Menedzer.Linux;

/// <summary>PIN na wejście i kopiowanie ze Zdjęć Google.</summary>
internal sealed partial class Pulpit
{
    public PulpitPin Pin { get; } = new(System.IO.Path.Combine(Store.Data, "pulpit-pin.json"));
    private bool pinned; public bool PinLocked => pinned;
    private readonly Panel curtain = new() { IsVisible = false }; private readonly Rys.Tapeta curtainWall = new(); private readonly TextBox pin = new() { PasswordChar = '•', MaxLength = 12, FontSize = 20, TextAlignment = TextAlignment.Center, Width = 280, Watermark = "PIN" }; private readonly TextBlock pinNote = new() { TextWrapping = TextWrapping.Wrap, MaxWidth = 280 }; private readonly Border pinCard = new() { CornerRadius = new CornerRadius(16), Padding = new Thickness(26), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

    private void BuildCurtain()
    {
        var go = Main(L.Pick("Odblokuj", "Unlock")); go.Click += (_, _) => TryPin(); var help = new Button { Content = L.Pick("Nie pamiętam PIN-u", "I forgot the PIN"), Background = Brushes.Transparent, Padding = new Thickness(0, 4) };
        help.Click += (_, _) => pinNote.Text = L.Pick("Usuń plik {0} i uruchom Menedżera ponownie. Sejf dalej będzie wymagał hasła.", "Delete the file {0} and restart the manager. The vault will still require its password.").Replace("{0}", Pin.File);
        pin.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; TryPin(); } };
        pinCard.Child = new StackPanel { Spacing = 12, Children = { new TextBlock { Text = L.Pick("Pulpit jest zablokowany", "The desktop is locked"), FontSize = 19, FontWeight = FontWeight.Bold }, pin, pinNote, go, help } }; curtain.Children.Add(curtainWall); curtain.Children.Add(pinCard);
    }

    private void StyleCurtain() { curtainWall.Name2 = set.Wallpaper; curtainWall.Own = wall.Own; curtainWall.InvalidateVisual(); pinCard.Background = Rys.Card; pinNote.Foreground = Rys.B(Rys.Dark ? "#fdba74" : "#9a3412"); }

    private void TryPin()
    {
        if (Pin.Check(pin.Text ?? "", DateTime.UtcNow)) { pinned = false; curtain.IsVisible = false; Usable(true); Used = DateTime.UtcNow; Focus(); return; }
        pin.Text = ""; pin.Focus(); var wait = Pin.Wait(DateTime.UtcNow);
        pinNote.Text = wait > TimeSpan.Zero ? L.Pick("Za dużo prób. Poczekaj {0} s.", "Too many attempts. Wait {0} s.").Replace("{0}", Math.Ceiling(wait.TotalSeconds).ToString("0")) : L.Pick("Nieprawidłowy PIN.", "Wrong PIN.");
    }

    // wyłączone okna pod zasłoną: klawiaturą też nie da się do nich dostać
    private void Usable(bool on) { foreach (var c in new Control[] { deskScroll, glass, finder, bar }) c.IsEnabled = on; }

    /// <summary>Zasłania Pulpit i zamyka Sejfy. Bez ustawionego PIN-u nic nie robi.</summary>
    public void LockPin()
    {
        if (!Pin.On || pinned) return;
        pinned = true; foreach (var w in dialogs.ToList()) w.Close(); Vaults.LockAll(); CloseFinder(); toast.IsVisible = false; Usable(false); pin.Text = ""; pinNote.Text = ""; curtain.IsVisible = true; Avalonia.Threading.Dispatcher.UIThread.Post(() => pin.Focus());
    }

    /// <summary>Ekran zablokowany albo komputer był uśpiony.</summary>
    public void Away() { Vaults.LockAll(); LockPin(); }

    private async void SetPin()
    {
        if (Owner is not { } owner) return; var d = Track(new Okienko(L.Pick("PIN na wejście", "Entry PIN")));
        d.Note(L.Pick("PIN tylko zasłania Pulpit przed domownikami i ciekawskimi. To słaba ochrona: pliki leżą w zwykłym folderze w Dokumentach i widać je w menedżerze plików. Ważne pliki trzymaj w Sejfie.", "The PIN only hides the desktop from family and curious eyes. It is weak protection: the files are in an ordinary folder in Documents and are visible in the file manager. Keep important files in the vault."));
        var one = d.Field(L.Pick("PIN (4–12 cyfr)", "PIN (4–12 digits)"), true, 12); var two = d.Field(L.Pick("Powtórz PIN", "Repeat PIN"), true, 12); d.AddCancel();
        d.Button(L.Pick("Ustaw PIN", "Set PIN"), true, () =>
        {
            if (!PulpitPin.Valid(one.Text ?? "")) { d.Fail(L.Pick("PIN musi mieć od 4 do 12 cyfr.", "The PIN must have 4 to 12 digits.")); return; }
            if (one.Text != two.Text) { d.Fail(L.Pick("PIN-y nie są takie same.", "The PINs don’t match.")); return; }
            try { Pin.Set(one.Text!); d.Done(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { d.Fail(Explain(e)); }
        });
        if (await d.Open(owner)) Toast(L.Pick("PIN ustawiony. Pulpit zapyta o niego przy starcie, po zablokowaniu ekranu i po 10 minutach bezczynności.", "PIN set. The desktop will ask for it at start, after the screen is locked and after 10 minutes of inactivity."));
    }

    private void ClearPin() { try { Pin.Clear(); Toast(L.Pick("PIN wyłączony.", "PIN turned off.")); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Fail(e); } }

    private async void CopyPhotos() { if (Owner is not { } owner) return; var photos = Cloud.Photos(); await Track(photos.Window).Open(owner); if (!pinned && photos.Show is { } dir) OpenFolder(dir); }
}

/// <summary>Okno kopiowania ze Zdjęć Google: zgoda i wybór w przeglądarce, postęp i podsumowanie. To samo co na Windows.</summary>
internal sealed class PulpitZdjecia
{
    public Okienko Window { get; }
    /// <summary>Folder ze zdjęciami, gdy użytkownik chce go zobaczyć po zamknięciu okna.</summary>
    public string? Show { get; private set; }
    private readonly PulpitStore store; private readonly PulpitPhotos photos; private readonly Func<Task<GoogleLogin.Keys>> keys; private readonly string hint; private readonly Action<GoogleLogin.Saved?> keep; private readonly Action copied;
    private readonly TextBlock status; private readonly ProgressBar bar = new() { IsVisible = false }; private readonly Button go, again, leave, forget;
    private readonly CancellationTokenSource life = new(); private PhotoSession? session; private string address = "", folder = ""; private bool running, finished;

    /// <param name="keep">zapisuje zgodę; null = usuwa zapisaną</param>
    /// <param name="copied">na Pulpicie są nowe pliki</param>
    public PulpitZdjecia(PulpitStore store, PulpitPhotos photos, Func<Task<GoogleLogin.Keys>> keys, string hint, bool synced, bool known, Action<GoogleLogin.Saved?> keep, Action copied)
    {
        (this.store, this.photos, this.keys, this.hint, this.keep, this.copied) = (store, photos, keys, hint, keep, copied); Window = new Okienko(L.Pick("Zdjęcia Google", "Google Photos"));
        Window.Note(L.Pick("Zaznaczysz zdjęcia i filmy na stronie Google, a program skopiuje je do folderu „Zdjęcia Google” na Pulpicie. Zobaczy tylko to, co zaznaczysz. Oryginały zostaną w Zdjęciach Google.", "You choose photos and videos on the Google page, and the program copies them to the “Google Photos” folder on the desktop. It sees only what you choose. The originals stay in Google Photos."));
        Window.Note(L.Pick("Google usuwa z kopii miejsce zrobienia zdjęcia, a filmy zamienia na MP4.", "Google removes the location from the copies and converts videos to MP4.") + (synced ? " " + L.Pick("Kopie trafią też na Dysk Google i zajmą tam miejsce.", "The copies will also go to Google Drive and take up space there.") : ""));
        status = Window.Note("", true); status.IsVisible = false; Window.Put(bar);
        forget = Window.Link(L.Pick("Usuń zapisaną zgodę na Zdjęcia Google", "Remove the saved Google Photos permission"), () => { keep(null); forget!.IsVisible = false; Say(L.Pick("Zgoda usunięta z programu. Dysk Google działa dalej.", "The permission was removed from the program. Google Drive keeps working.")); }); forget.IsVisible = known;
        again = Window.Button(L.Pick("Otwórz stronę ponownie", "Open the page again"), false, () => { if (address.Length > 0) Browse(address); }); again.IsVisible = false; leave = Window.AddCancel(); go = Window.Button(L.Pick("Wybierz zdjęcia…", "Choose photos…"), true, Start);
        Window.Closed += (_, _) => life.Cancel();
    }

    private void Say(string text) { status.Text = text; status.IsVisible = text.Length > 0; }
    private void Browse(string url) { try { Installer.Open(url); } catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { Say(Pulpit.Explain(e)); } }
    private string Folder()
    {
        if (Directory.Exists(folder)) return folder; var name = L.Pick("Zdjęcia Google", "Google Photos"); var path = System.IO.Path.Combine(store.Root, name); return folder = Directory.Exists(path) ? path : store.NewFolder(store.Root, name);
    }

    private async void Start()
    {
        if (finished) { Show = folder; Window.Done(); return; }
        if (running) return;
        running = true; go.IsEnabled = false; forget.IsVisible = false; bool retry = false;
        var progress = new Progress<PulpitPhotos.Progress>(p =>
        {
            if (life.IsCancellationRequested || !running) return; bool copying = p.Step == PulpitPhotos.Step.Copying; again.IsVisible = !copying; bar.IsVisible = copying; if (copying) { bar.Maximum = Math.Max(1, p.Total); bar.Value = p.Done; }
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
                void Open(string url) => Avalonia.Threading.Dispatcher.UIThread.Post(() => { if (life.IsCancellationRequested) return; address = url; Browse(url); });
                var pages = new PulpitPhotos.Pages(L.Pick("Gotowe. Możesz zamknąć tę kartę i wrócić do Pulpitu Paker.", "Done. You can close this tab and return to Paker Desktop."), L.Pick("Nie udało się. Zamknij tę kartę i wróć do Pulpitu Paker.", "It didn’t work. Close this tab and return to Paker Desktop."));
                session = await Task.Run(() => photos.StartAsync(keys, Open, pages, hint, s => keep(s), progress, limit.Token)); address = session.Uri;
            }
            var s = session; var report = await Task.Run(() => photos.FinishAsync(s, Folder, progress, life.Token)); if (report.Copied > 0 || report.Already > 0) copied();
            if (life.IsCancellationRequested) return;
            running = false; Say(PhotoTexts.Summary(report, L.Pick)); if (report.Failed > 0) { session = s with { Ready = true }; retry = true; } else { session = null; finished = report.Copied + report.Already > 0; }
            if (finished) { go.Content = L.Pick("Pokaż folder", "Show the folder"); leave.Content = L.Pick("Zamknij", "Close"); }
        }
        catch (Exception e)
        {
            var old = session; session = null; if (life.IsCancellationRequested) { if (old != null) _ = Task.Run(() => photos.ForgetAsync(old)); copied(); return; } // część zdjęć mogła się już skopiować
            running = false; retry = true; Say(PhotoTexts.Explain(e, L.Pick));
        }
        finally { running = false; if (!life.IsCancellationRequested) { again.IsVisible = bar.IsVisible = false; go.IsEnabled = true; if (retry) go.Content = L.Pick("Spróbuj ponownie", "Try again"); Window.Activate(); } }
    }
}
