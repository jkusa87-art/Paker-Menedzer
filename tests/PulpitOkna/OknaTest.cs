using System.Drawing.Imaging;
using System.Text;
using Microsoft.Win32;
using Paker.Desktop;
using PakerMenedzer;
using What = Paker.Desktop.SyncEvent.What;

/// <summary>Historia synchronizacji i wcześniejsze wersje: prawdziwe okna, udawany Dysk. Argumenty: folder na zdjęcia, język, motyw.</summary>
static class OknaTest
{
    private static int bad, shots; private static string dir = "", tag = "";
    private static void Check(bool ok, string what) { Console.WriteLine((ok ? "OK   " : "BŁĄD ") + tag + " " + what); if (!ok) bad++; }
    private static void Shot(Form f, string name)
    {
        f.Activate(); Application.DoEvents(); Thread.Sleep(250); Application.DoEvents();
        using var image = new Bitmap(f.Width, f.Height); using (var g = Graphics.FromImage(image)) g.CopyFromScreen(f.Location, Point.Empty, f.Size);
        image.Save(Path.Combine(dir, $"okna-{tag}-{++shots:00}-{name}.png"), ImageFormat.Png);
    }

    /// <summary>Pokazuje okno i wykonuje kroki; błąd w kroku też zamyka okno, żeby test nie wisiał.</summary>
    private static void Run(Form f, Func<Task> steps)
    {
        f.Shown += async (_, _) => { try { await steps(); } catch (Exception e) { Check(false, e.ToString()); } finally { if (!f.IsDisposed) f.Close(); } };
        f.ShowDialog(); (f as PulpitListForm)?.After?.Invoke();
    }
    private static async Task Until(Func<bool> ready) { for (int i = 0; i < 100 && !ready(); i++) await Task.Delay(100); }

    /// <summary>Stopka okna głównego: napis ma być cały także wtedy, gdy okno zaraz po zmianie przestaje odpowiadać (zdjęcie bez obsługi komunikatów).</summary>
    private static void Footer()
    {
        Registry2.AutoUpdate = false;
        using var f = new MainForm(afterSelfUpdate: false, startOnPulpit: false);
        const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var set = typeof(MainForm).GetMethod("SetStatus", any)!; T Get<T>(string n) => (T)typeof(MainForm).GetField(n, any)!.GetValue(f)!;
        Run(f, async () =>
        {
            await Task.Delay(9000); var status = Get<StatusLine>("status"); var auto = Get<CheckBox>("chkAuto"); var foot = status.Parent!;
            Bitmap Photo() { var r = foot.RectangleToScreen(new Rectangle(0, 0, foot.Width, foot.Height)); var b = new Bitmap(r.Width, r.Height); using var g = Graphics.FromImage(b); g.CopyFromScreen(r.Location, Point.Empty, r.Size); return b; }
            bool Same(Bitmap a, Bitmap b) { if (a.Size != b.Size) return false; for (int y = 0; y < a.Height; y++) for (int x = 0; x < a.Width; x++) if (a.GetPixel(x, y) != b.GetPixel(x, y)) return false; return true; }
            set.Invoke(f, new object?[] { "", null, true }); await Task.Delay(300); var box = foot.Bounds; int n = 0;
            foreach (var (text, p) in new (string, double?)[] { (L.S("downloading", "Wszystkie Twoje Chmury by Paker", 9), 0.09), (L.S("downloading", "Wszystkie Twoje Chmury by Paker", 99), 0.99), (L.S("installing", "Wszystkie Twoje Chmury by Paker"), null), (L.S("done"), null) })
            {
                set.Invoke(f, new object?[] { text, p, true }); Thread.Sleep(150); using var frozen = Photo(); Check(foot.Bounds == box, "stopka się nie przesuwa: " + text);
                frozen.Save(Path.Combine(dir, $"okna-{tag}-stopka-{++n}.png"), ImageFormat.Png); await Task.Delay(400); using var later = Photo(); Check(Same(frozen, later), "napis od razu cały: " + text);
                Check(TextRenderer.MeasureText(status.Text, status.Font).Width + (p == null ? 0 : 192 * status.DeviceDpi / 96) <= status.Width && status.Height >= status.Font.Height && auto.Height >= auto.PreferredSize.Height && status.Bottom <= foot.ClientSize.Height && auto.Top >= 0 && auto.Bottom <= foot.ClientSize.Height && auto.Right <= status.Left, "napisy mieszczą się w stopce");
                if (n == 2) Shot(f, "okno-pobieranie");
            }
        });
    }

    /// <summary>Zamykanie otwartego programu przed aktualizacją: zapis pracy, odmowa i programy, których nie wolno zabić.</summary>
    private static async Task Closing()
    {
        var home = Directory.CreateTempSubdirectory("zamykanie").FullName; Environment.SetEnvironmentVariable("PAKER_WZNOWIENIE", home);
        var exe = Path.Combine(home, "Proba by Paker.exe"); File.Copy(Path.Combine(Environment.SystemDirectory, "ping.exe"), exe); var ready = Path.Combine(home, "Proba by Paker.gotowy");
        System.Diagnostics.Process Start() { var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe, "-t 127.0.0.1") { UseShellExecute = false, CreateNoWindow = true })!; Thread.Sleep(700); return p; }
        async Task<string> Request() { for (int i = 0; i < 100; i++) { if (Directory.GetFiles(home, "Proba by Paker-*.zamknij").FirstOrDefault() is { } f) return f; await Task.Delay(50); } return ""; }
        Check(await AppClose.CloseAsync("radio", exe, null), "zamknięty program nie przeszkadza");
        var a = Start(); Check(await AppClose.CloseAsync("radio", exe, null) && a.HasExited, "zwykły program zamknięty");
        var b = Start(); Check(AppClose.Blocked("office", exe, null) && !await AppClose.CloseAsync("office", exe, null) && !b.HasExited, "program z pracą, bez zapisu: nietknięty");
        File.WriteAllText(ready, "1"); Check(!AppClose.Blocked("office", exe, null), "umie zapisać pracę");
        var no = Task.Run(async () => File.Delete(await Request())); Check(!await AppClose.CloseAsync("office", exe, null) && !b.HasExited, "odmowa programu uszanowana"); await no;
        var yes = Task.Run(async () => { await Request(); await Task.Delay(800); b.Kill(); }); Check(await AppClose.CloseAsync("office", exe, null) && b.HasExited, "zapisał pracę i się zamknął"); await yes;
        File.Delete(ready); var c = Start(); Check(AppClose.Blocked("photo", exe, new Version(2, 0, 20)) && !await AppClose.CloseAsync("photo", exe, new Version(2, 0, 20)) && !await AppClose.CloseAsync("mail", exe, null) && !c.HasExited, "starsza wersja, która nie zapisuje pracy: nietknięta");
        Check(!AppClose.Blocked("photo", exe, new Version(2, 0, 21)) && await AppClose.CloseAsync("photo", exe, new Version(2, 0, 21)) && c.HasExited, "wersja z zapisem pracy nie jest już wyjątkiem");
        var d = Start(); Check(AppClose.Blocked("security", exe, new Version(9, 0)) && AppClose.Blocked("partition-tools", exe, new Version(0, 3, 31)) && !AppClose.Blocked("partition-tools", exe, new Version(0, 3, 32)) && AppClose.Blocked("office", exe, new Version(0, 65, 60)) && !AppClose.Blocked("office", exe, new Version(0, 65, 61)), "granica wersji z zapisem pracy"); d.Kill(); d.WaitForExit();
        Check(Directory.GetFiles(home, "*.zamknij").Length == 0, "prośby posprzątane"); Environment.SetEnvironmentVariable("PAKER_WZNOWIENIE", null);
    }

    [STAThread]
    private static int Main(string[] args)
    {
        dir = Directory.CreateDirectory(args[0]).FullName; tag = args[1];
        using (var key = Registry.CurrentUser.CreateSubKey(@"Software\Paker\Menedzer")) { key.SetValue("Language", args[1]); key.SetValue("Theme", args[2]); }
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2); Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
        Check(L.Lang == args[1], "język");
        Footer(); Closing().GetAwaiter().GetResult();
        var tmp = Directory.CreateTempSubdirectory("pulpit-okna").FullName; var store = new PulpitStore(Path.Combine(tmp, "Pulpit")); var drive = new FakeDrive(); var http = new HttpClient(drive);
        var api = new DriveApi(http, new GoogleLogin(http, new GoogleLogin.Saved { Id = "1", Secret = "s", Refresh = "r" })) { RetryDelay = TimeSpan.Zero }; var state = new SyncState();
        var file = Path.Combine(store.Root, "Umowa najmu.docx"); var lone = Path.Combine(store.Root, "nowy.txt"); File.WriteAllText(lone, "x");
        for (int i = 1; i <= 3; i++) { File.WriteAllText(file, new string('a', i * 1500)); File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddMinutes(i - 60)); Task.Run(() => new PulpitSync(store, api, state, "P", "K", () => { }).RunAsync(false, default)).GetAwaiter().GetResult(); }
        PulpitVersions Versions(string path) => new(store, api, state.Items[Path.GetFileName(path)].Id, path);

        DriveVersion? restored = null; string copied = "";
        PulpitVersionsForm Window(string path) => new(Versions(path), v => restored = v, p => copied = p);
        using (var f = Window(file)) Run(f, async () =>
        {
            Check(!f.Restore.Enabled && !f.Copy.Enabled, "przyciski czekają na listę"); await Until(() => f.List.Items.Count > 0);
            Check(f.List.Items.Count == 3 && f.List.SelectedIndex == 1 && f.Restore.Enabled, "lista wersji, zaznaczona pierwsza inna niż obecna"); Shot(f, "wersje");
            f.List.SelectedIndex = 0; Check(!f.Restore.Enabled && f.Copy.Enabled, "obecnej nie da się przywrócić"); f.Size = f.MinimumSize; Shot(f, "wersje-male"); f.List.SelectedIndex = 1;
            using (File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.Read)) { f.Restore.PerformClick(); await Until(() => f.Restore.Enabled); Check(f.Status.Text.Length > 0 && !f.IsDisposed, "plik otwarty w innym programie: " + f.Status.Text); Shot(f, "wersje-plik-zajety"); }
            Check(new FileInfo(file).Length == 4500 && store.TrashEmpty, "plik i kosz bez zmian");
            f.List.SelectedIndex = 2; f.Restore.PerformClick(); await Until(() => f.IsDisposed || !f.Visible);
        });
        Check(restored?.Size == 1500 && new FileInfo(file).Length == 1500 && store.TrashItems().Single().Name == "Umowa najmu.docx", "przywrócenie najstarszej, obecny plik w koszu");
        using (var f = Window(file)) Run(f, async () => { await Until(() => f.List.Items.Count > 0); f.List.SelectedIndex = 1; f.Copy.PerformClick(); await Until(() => f.IsDisposed || !f.Visible); });
        Check(File.Exists(copied) && new FileInfo(copied).Length == 3000 && new FileInfo(file).Length == 1500, "zapis obok pliku: " + Path.GetFileName(copied));
        using (var f = Window(lone)) Run(f, async () => { await Until(() => f.List.Items.Count > 0); Check(!f.Restore.Enabled && f.Status.Text.Length > 0, "jedna wersja: " + f.Status.Text); });
        drive.Revoked = true; using (var f = new PulpitVersionsForm(new PulpitVersions(store, new DriveApi(http, new GoogleLogin(http, new GoogleLogin.Saved { Refresh = "r" })), "f1", file), _ => { }, _ => { })) Run(f, async () => { var before = f.Status.Text; await Until(() => f.Status.Text != before); Check(f.List.Items.Count == 0 && !f.Restore.Enabled, "wygasła zgoda: " + f.Status.Text); });

        var history = new PulpitHistory(Path.Combine(tmp, "h.json")); var now = DateTime.UtcNow; int minute = 0; Directory.CreateDirectory(Path.Combine(store.Root, "Faktury"));
        SyncEvent Ev(What k, string p, bool folder = false, string d = "") => new(now.AddMinutes(minute += 7).AddDays(-1), k, p, folder, d);
        history.Add(new[] { Ev(What.Problem, "", false, PulpitCloud.Explain(new DriveFullException())), Ev(What.Problem, "raport.xlsx", false, "The process cannot access the file"), Ev(What.Restored, "Umowa najmu.docx"), Ev(What.Conflict, "Faktury/styczeń.pdf", false, "Faktury/styczeń (LAPTOP).pdf"), Ev(What.TrashedHere, "stary plik.txt"),
            Ev(What.TrashedOnDrive, "Faktury/2019", true), Ev(What.Moved, "Faktury/luty.pdf", false, "luty.pdf"), Ev(What.SentChange, "Sejf A1B2C3.pakersejf", true), Ev(What.Got, "office.pakerapp"), Ev(What.GotChange, "Umowa najmu.docx"), Ev(What.Sent, "Faktury", true), Ev(What.SentChange, "Umowa najmu.docx") });
        string shown = "", older = "";
        using (var f = new PulpitHistoryForm(history, store.Root, p => shown = p, p => older = p)) Run(f, async () =>
        {
            await Task.Delay(200); f.Height = f.Height * 3 / 2; Check(f.List.Items.Count == 12 && f.Reveal.Enabled && f.Older.Enabled, "wszystkie wpisy, najnowszy zaznaczony"); Shot(f, "historia");
            f.List.SelectedIndex = 1; Check(f.Reveal.Enabled && !f.Older.Enabled, "folder nie ma wersji"); f.List.SelectedIndex = 7; Check(!f.Reveal.Enabled, "pliku już nie ma");
            f.Find.Text = "umowa"; Check(f.List.Items.Count == 3, "szukanie w historii"); f.Find.Text = "qqq"; Check(f.List.Items.Count == 0 && f.Status.Text.Length > 0 && !f.Reveal.Enabled, "nic nie pasuje"); f.Find.Text = "faktury"; f.Size = f.MinimumSize; Shot(f, "historia-szukanie-male");
            f.Find.Text = "umowa"; f.Older.PerformClick();
        });
        Check(older == file && shown == "", "przejście do wersji pliku"); using (var f = new PulpitHistoryForm(history, store.Root, p => shown = p, p => older = p)) Run(f, async () => { await Task.Delay(100); f.Reveal.PerformClick(); }); Check(shown == file, "pokaż plik");
        // kopiowanie ze Zdjęć Google
        var google = new FakePhotos(new FakeDrive()) { After = 1 }; var web = new HttpClient(google); foreach (var (name, mime, status) in new[] { ("IMG_1.jpg", "image/jpeg", ""), ("Film.mov", "video/mp4", "READY"), ("Nowy.mp4", "video/mp4", "PROCESSING") }) google.Picked.Add(new() { Id = name.Split('.')[0], Name = name, Mime = mime, Status = status, Data = new byte[5000] });
        GoogleLogin.Saved? kept = new() { Id = "1", Secret = "s", Refresh = "r" }; int copies = 0; string site = "";
        PulpitPhotosWindow Photos() { var login = new GoogleLogin(web, kept, scope: PhotosApi.Scope); return new(store, new PulpitPhotos(store, login, new PhotosApi(web, login) { RetryDelay = TimeSpan.Zero }), () => Task.FromResult(new GoogleLogin.Keys("1", "s")), u => site = u, "", true, kept != null, s => kept = s, () => copies++); }
        void RunPhotos(PulpitPhotosWindow w, Func<Task> steps) { w.Window.Shown += async (_, _) => { try { await steps(); } catch (Exception e) { Check(false, e.ToString()); } finally { if (!w.Window.IsDisposed) w.Window.Close(); } }; w.Window.Open(null); }
        using (var w = Photos()) RunPhotos(w, async () =>
        {
            Check(w.Forget.Visible && !w.Bar.Visible && !w.Again.Visible, "okno Zdjęć na start"); Shot(w.Window, "zdjecia-start"); w.Go.PerformClick(); await Until(() => w.Again.Visible && site.Length > 0); Check(site == "https://photos.google.com/picker/s1" && !w.Go.Enabled, "otwarta strona wyboru: " + w.Status.Text); Shot(w.Window, "zdjecia-wybor");
            await Until(() => w.Go.Enabled); Check(copies == 1 && w.Status.Text.Contains('2') && w.Status.Text.Contains('1') && !w.Bar.Visible, "podsumowanie: " + w.Status.Text); Shot(w.Window, "zdjecia-koniec"); w.Go.PerformClick(); Check(w.Show != null && Directory.GetFiles(w.Show).Select(Path.GetFileName).Order().SequenceEqual(new[] { "Film.mp4", "IMG_1.jpg" }), "pokaż folder: " + w.Show);
        });
        foreach (var p in google.Picked) p.Code = 404; using (var w = Photos()) RunPhotos(w, async () => { w.Go.PerformClick(); await Until(() => !w.Go.Enabled); await Until(() => w.Go.Enabled); Shot(w.Window, "zdjecia-blad"); foreach (var p in google.Picked) p.Code = 0; int made = google.Created; w.Go.PerformClick(); await Until(() => !w.Go.Enabled); await Until(() => w.Go.Enabled); Check(google.Created == made && w.Status.Text.Length > 0, "ponowienie bez nowego wyboru: " + w.Status.Text); });
        google.Off = true; using (var w = Photos()) RunPhotos(w, async () => { w.Go.PerformClick(); await Until(() => !w.Go.Enabled); await Until(() => w.Go.Enabled); Check(w.Status.Text == PhotoTexts.Explain(new GoogleOffException(), L.Pick), "usługa wyłączona: " + w.Status.Text); Shot(w.Window, "zdjecia-wylaczone"); });
        google.Off = false; google.After = 1000; int dropped = google.Deleted, begun = google.Created; using (var w = Photos()) RunPhotos(w, async () => { w.Go.PerformClick(); await Until(() => w.Again.Visible && google.Created > begun); await Task.Delay(300); }); for (int i = 0; i < 50 && google.Deleted == dropped; i++) { Application.DoEvents(); Thread.Sleep(100); } Check(google.Deleted == dropped + 1, "zamknięcie okna kasuje wybór u Google");
        using (var w = Photos()) RunPhotos(w, async () => { typeof(LinkLabel).GetMethod("OnLinkClicked", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(w.Forget, new object[] { new LinkLabelLinkClickedEventArgs(w.Forget.Links[0]) }); await Task.Delay(50); Check(kept == null && !w.Forget.Visible, "usunięcie zgody: " + w.Status.Text); });
        try { Directory.Delete(tmp, true); } catch (IOException) { }
        return bad > 0 ? 1 : 0;
    }
}
