using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text.Json;
using Paker.Desktop;

namespace PakerMenedzer;

/// <summary>Program widoczny na pulpicie. Ready = da się go od razu uruchomić (zainstalowany, gra albo wersja online).</summary>
internal sealed record PulpitApp(string Id, string Title, Image? Icon, bool Ready, bool Installed, string Category);

/// <summary>Co Pulpit dostaje od Menedżera: lista programów, uruchamianie i komunikaty.</summary>
internal interface IPulpitHost
{
    IReadOnlyList<PulpitApp> Apps { get; }
    /// <param name="args">pliki i przełączniki dla programu</param>
    void OpenApp(string id, params string[] args);
    /// <summary>Zainstalowany program Paker, który otwiera pliki z tym rozszerzeniem.</summary>
    string? OpenerFor(string extension);
    void Say(string text);
    void ToggleFullScreen();
}

/// <summary>Ustawienia tego komputera: miejsca ikon i tapeta. Same pliki leżą w folderze pulpitu.</summary>
internal sealed class PulpitSettings
{
    public const string OwnWallpaper = "wlasna";
    public string Root { get; set; } = "";
    public string Wallpaper { get; set; } = PulpitTapeta.Name;
    /// <summary>Tapeta „Paker” była już ustawiona; bez tego dawna domyślna „Noc” raz na nią przechodzi.</summary>
    public bool SoftSeen { get; set; }
    /// <summary>Zainstalowane programy, które dostały już ikonę; null = jeszcze żaden (albo wersja sprzed 1.2.64).</summary>
    public List<string>? Given { get; set; }
    public PulpitLayout Layout { get; set; } = new();
    public PulpitLayout? SavedLayout { get; set; }
    public DateTime? SavedAt { get; set; }
    public bool Locked { get; set; }
    /// <summary>Po tylu minutach bezczynności Sejf zamyka się sam.</summary>
    public int VaultMinutes { get; set; } = 5;
    /// <summary>Układ z wersji sprzed 1.2.55 – tylko do odczytu starego pliku.</summary>
    public Dictionary<string, int[]>? Cells { get; set; }

    private static string File => Path.Combine(App.DataDir, "pulpit.json");
    public static string OwnFile => Path.Combine(App.DataDir, "pulpit-tapeta.img");

    public static PulpitSettings Load()
    {
        PulpitSettings? s = null;
        try { if (System.IO.File.Exists(File)) s = JsonSerializer.Deserialize<PulpitSettings>(System.IO.File.ReadAllText(File)); } catch { }
        s ??= new PulpitSettings();
        s.Layout = (s.Layout ?? new()).Clean(); s.SavedLayout = s.SavedLayout?.Clean();
        if (s.Cells is { Count: > 0 } old && s.Layout.Sizes.Count == 0) { s.Layout.Sizes["*"] = old; s.Layout.Clean(); }
        s.Cells = null;
        if (!s.SoftSeen) { s.SoftSeen = true; if (s.Wallpaper == "noc") s.Wallpaper = PulpitTapeta.Name; }
        if (!PulpitVaults.Minutes.Contains(s.VaultMinutes)) s.VaultMinutes = 5;
        if (!Path.IsPathFullyQualified(s.Root ?? ""))
            s.Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), L.Pick("Pulpit Paker", "Paker Desktop"));
        return s;
    }

    public void Save()
    {
        try
        {
            var temp = File + ".tmp";
            System.IO.File.WriteAllText(temp, JsonSerializer.Serialize(this));
            System.IO.File.Move(temp, File, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}

/// <summary>Pulpit Paker: ikony na tapecie, okna folderów i pasek zadań.</summary>
internal sealed class PulpitView : Panel
{
    public static readonly (string Id, string Title)[] SystemIcons =
    {
        (":dokumenty", L.Pick("Moje dokumenty", "My documents")), (":dysk", L.Pick("Dysk Google", "Google Drive")),
        (":zdjecia", L.Pick("Zdjęcia Google", "Google Photos")), (":kosz", L.Pick("Kosz", "Trash")),
    };

    public IPulpitHost Host { get; }
    public PulpitSettings Settings { get; }
    public PulpitStore Store { get; }
    public Image? OwnWallpaper { get; private set; }
    public bool TrashFull { get; private set; }
    public PulpitCloud Cloud { get; }
    public PulpitVaults Vaults { get; }
    public PulpitWidgets? Widgets { get; }
    public PulpitPin Pin { get; } = new(Path.Combine(App.DataDir, "pulpit-pin.json"));
    private readonly PulpitPinScreen pinScreen;

    private readonly PulpitIcons desktop;
    private readonly TaskBar bar;
    private readonly PulpitSearchPanel search;
    private readonly List<PulpitWindow> windows = new(); // ostatnie = na wierzchu
    private readonly System.Windows.Forms.Timer soon = new() { Interval = 250 }, clock = new() { Interval = 1000 }, toastTimer = new() { Interval = 6000 };
    private readonly Label toast;
    private readonly FileSystemWatcher? watcher;
    private readonly Dictionary<string, (DateTime Time, Image? Image)> thumbs = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim thumbGate = new(2);

    public PulpitView(IPulpitHost host)
    {
        Host = host; Settings = PulpitSettings.Load(); Store = new PulpitStore(Settings.Root);
        Dock = DockStyle.Fill; Font = new Font("Segoe UI", 9.5F); BackColor = MainForm.Surface;
        if (Settings.Wallpaper == PulpitSettings.OwnWallpaper) OwnWallpaper = LoadPicture(PulpitSettings.OwnFile, 3840);
        Vaults = new PulpitVaults(this); Seed();
        try { TrashFull = !Store.TrashEmpty; } catch { }
        desktop = new PulpitIcons(this, PulpitIcons.Place.Desktop, Store.Root) { AccessibleName = L.Pick("Pulpit Paker", "Paker Desktop") };
        bar = new TaskBar(this) { Dock = DockStyle.Bottom, Height = LogicalToDeviceUnits(46) };
        toast = new Label { AutoSize = true, Visible = false, BackColor = MainForm.Surface, ForeColor = MainForm.Ink, BorderStyle = BorderStyle.FixedSingle, Padding = new Padding(LogicalToDeviceUnits(12), LogicalToDeviceUnits(8), LogicalToDeviceUnits(12), LogicalToDeviceUnits(8)) };
        toast.Click += (_, _) => toast.Hide();
        search = new PulpitSearchPanel(this);
        pinScreen = new PulpitPinScreen(this); Controls.Add(pinScreen);
        Controls.Add(toast); Controls.Add(search); Controls.Add(desktop); Controls.Add(bar);
        Widgets = new PulpitWidgets(this, desktop); desktop.Rearrange();
        soon.Tick += (_, _) => { soon.Stop(); RefreshAll(); };
        toastTimer.Tick += (_, _) => { toastTimer.Stop(); toast.Hide(); };
        clock.Tick += (_, _) => { bar.Tick(); Widgets?.Tick(); }; clock.Start();
        try
        {
            // zmiany zrobione poza Pulpitem (Eksplorator, zapis z programu) widać od razu
            watcher = new FileSystemWatcher(Store.Root) { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite };
            void Changed(string path)
            {
                bool trash = path.Contains(Path.DirectorySeparatorChar + PulpitStore.TrashName, StringComparison.OrdinalIgnoreCase);
                try { if (IsHandleCreated && !IsDisposed) BeginInvoke(new Action(() => { RefreshSoon(); if (!trash) Cloud?.Changed(); })); } catch (InvalidOperationException) { }
            }
            watcher.Created += (_, e) => Changed(e.FullPath); watcher.Deleted += (_, e) => Changed(e.FullPath); watcher.Renamed += (_, e) => Changed(e.FullPath); watcher.Changed += (_, e) => Changed(e.FullPath);
            watcher.EnableRaisingEvents = true;
        }
        catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException) { }
        Cloud = new PulpitCloud(this);
        LockPin();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Widgets?.Dispose(); Vaults.Dispose(); Cloud.Dispose(); watcher?.Dispose(); soon.Dispose(); clock.Dispose(); toastTimer.Dispose(); OwnWallpaper?.Dispose();
            foreach (var t in thumbs.Values) t.Image?.Dispose();
        }
        base.Dispose(disposing);
    }

    public bool Renaming => desktop.Renaming || windows.Any(w => w.Icons.Renaming);
    /// <summary>Kursor stoi w karteczce: Esc ma wyjść z niej, a nie z pełnego ekranu.</summary>
    public bool Writing => Widgets is { Writing: true };
    public bool Searching => search.Visible;
    public void OpenSearch(string start) { if (!PinLocked) search.Open(start); }
    public void CloseSearch() => search?.CloseSearch();
    public void FocusTop() { if (Active is { } w) w.Icons.Focus(); else desktop.Focus(); }
    public void Select(string name) { foreach (var w in windows.ToList()) if (w.Visible) Minimize(w); desktop.SelectName(name); }

    // ───────── PIN na wejście ─────────
    public bool PinLocked => pinned;

    /// <summary>Zasłania Pulpit i zamyka Sejfy. Bez ustawionego PIN-u nic nie robi.</summary>
    public void LockPin()
    {
        if (!Pin.On || pinned) return;
        pinned = true; modal?.Close(); Vaults.LockAll(); CloseSearch(); toast.Hide(); Usable(false); pinScreen.Open();
    }

    private bool pinned;
    // wyłączone okna pod zasłoną: klawiaturą też nie da się do nich dostać
    private void Usable(bool on) { desktop.Enabled = on; bar.Enabled = on; search.Enabled = on; foreach (var w in windows) w.Enabled = on; }
    public void UnlockPin() { pinned = false; pinScreen.Hide(); Usable(true); FocusTop(); }

    public void SetPin()
    {
        using var d = new PulpitDialog(L.Pick("PIN na wejście", "Entry PIN"));
        d.Note(L.Pick("PIN tylko zasłania Pulpit przed domownikami i ciekawskimi. To słaba ochrona: pliki leżą w zwykłym folderze w Dokumentach i widać je w Eksploratorze. Ważne pliki trzymaj w Sejfie.", "The PIN only hides the desktop from family and curious eyes. It is weak protection: the files are in a normal folder in Documents and can be seen in File Explorer. Keep important files in the vault."), true);
        var one = d.Field(L.Pick("PIN (4–12 cyfr)", "PIN (4–12 digits)"), true, 12); var two = d.Field(L.Pick("Powtórz PIN", "Repeat PIN"), true, 12);
        d.Button(L.Pick("Ustaw PIN", "Set PIN"), true, () =>
        {
            if (!PulpitPin.Valid(one.Text)) { d.Fail(L.Pick("PIN musi mieć od 4 do 12 cyfr.", "The PIN must have 4 to 12 digits.")); return; }
            if (one.Text != two.Text) { d.Fail(L.Pick("PIN-y nie są takie same.", "The PINs don’t match.")); return; }
            try { Pin.Set(one.Text); d.Done(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { d.Fail(Explain(e)); }
        });
        d.AddCancel(); if (d.Open(FindForm()) == DialogResult.OK) Toast(L.Pick("PIN ustawiony. Pulpit zapyta o niego przy starcie, po zablokowaniu Windows i po 10 minutach bezczynności.", "PIN set. The desktop will ask for it at start, after Windows is locked and after 10 minutes of inactivity."));
    }

    public void ClearPin() { try { Pin.Clear(); Toast(L.Pick("PIN wyłączony.", "PIN turned off.")); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Fail(e); } }

    /// <summary>Programy zainstalowane przez Menedżera – tylko takie widać na Pulpicie, w menu i w szukaniu.</summary>
    public IEnumerable<PulpitApp> Installed => Host.Apps.Where(a => a.Installed);
    /// <summary>Skrót do programu, którego nie ma na tym komputerze.</summary>
    public bool Absent(string? appId) => appId != null && !Installed.Any(a => a.Id == appId);

    /// <summary>Każdy zainstalowany program dostaje ikonę: przy pierwszym uruchomieniu i po każdej nowej instalacji.</summary>
    private void Seed()
    {
        if (Host.Apps.Count == 0) return;
        var ids = Installed.Select(a => a.Id).ToList();
        if (Settings.Given is { } given && given.Count == ids.Count && !ids.Except(given).Any()) return;
        try { Settings.Given = Store.GiveIcons(ids, Settings.Given); Settings.Save(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    // ───────── odświeżanie i komunikaty ─────────
    public void RefreshSoon() { soon.Stop(); soon.Start(); }

    public void RefreshAll()
    {
        try { TrashFull = !Store.TrashEmpty; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        Vaults.Scan(); desktop.Reload();
        foreach (var w in windows.ToList()) w.Icons.Reload();
        bar.Invalidate();
    }

    public void InvalidateIcons() { desktop.Invalidate(); foreach (var w in windows) w.Icons.Invalidate(); }

    /// <summary>Menedżer ma nową listę programów, ikony albo stan instalacji.</summary>
    public void AppsChanged() { Seed(); RefreshAll(); }

    public void Toast(string text)
    {
        toastTimer.Stop();
        if (string.IsNullOrWhiteSpace(text) || pinned) { toast.Hide(); return; }
        toast.MaximumSize = new Size(Math.Max(200, Width - 40), 0); toast.Text = text; toast.Show();
        toast.Location = new Point((Width - toast.Width) / 2, Height - bar.Height - toast.Height - LogicalToDeviceUnits(14));
        toast.BringToFront(); toastTimer.Start();
    }

    public void Fail(Exception e) => Host.Say(Explain(e));

    public static string Explain(Exception e) => e.Message switch
    {
        "damaged" => L.Pick("Zaszyfrowany plik jest uszkodzony.", "The encrypted file is damaged."),
        "locked" => L.Pick("Sejf jest zamknięty.", "The vault is closed."),
        "nohead" => L.Pick("Brakuje pliku z kluczem Sejfu. Poczekaj, aż skończy się synchronizacja z Dyskiem Google.", "The vault’s key file is missing. Wait until syncing with Google Drive finishes."),
        "notyet" => L.Pick("Ten plik nie pobrał się jeszcze z Dysku Google.", "This file has not been downloaded from Google Drive yet."),
        "missing" => L.Pick("Tego pliku już nie ma.", "This file no longer exists."),
        "link" => L.Pick("Folder zawiera łącze do innego miejsca, więc nie da się go włożyć do Sejfu.", "The folder contains a link to another place, so it can’t be put in the vault."),
        "exists" => L.Pick("Taka nazwa już jest w tym folderze.", "This name already exists in this folder."),
        "loop" => L.Pick("Nie można włożyć folderu do niego samego.", "A folder can’t be placed inside itself."),
        _ => L.Pick("Nie udało się: {0}", "Failed: {0}").Replace("{0}", e.Message),
    };

    public bool Ask(string text, params object[] a) =>
        MessageBox.Show(FindForm(), string.Format(text, a), L.Pick("Pulpit Paker", "Paker Desktop"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;

    /// <summary>Wykonuje kolejne operacje; błąd jednej nie zatrzymuje pozostałych.</summary>
    public void Try(IEnumerable<Action> actions)
    {
        Exception? error = null;
        foreach (var act in actions.ToList())
            try { act(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { error = e; }
        RefreshAll();
        if (error != null) Fail(error);
    }

    // ───────── pliki ─────────
    public void ToTrash(string[] paths)
    {
        if (paths.Any(PulpitVault.IsVault) && !Ask(L.Pick("Przenieść Sejf do kosza? Po opróżnieniu kosza nie da się odzyskać jego zawartości.", "Move the vault to the trash? Once the trash is emptied, its contents can’t be recovered."))) return;
        Vaults.LockUnder(paths); Try(paths.Select(p => (Action)(() => Store.Trash(p))));
    }

    public void EmptyTrash()
    {
        var list = Store.TrashItems(); int shown = list.Count(t => !t.Inner);
        if (shown > 0 && Ask(L.Pick("Usunąć na zawsze wszystko z kosza ({0})? Tego nie da się cofnąć.", "Permanently delete everything in the trash ({0})? This can’t be undone."), shown))
            Try(list.Select(t => (Action)(() => Store.Purge(t.Id))));
    }

    /// <summary>Przenosi (w obrębie pulpitu) albo kopiuje. Pliki spoza pulpitu zawsze tylko kopiuje.</summary>
    public async Task<List<string>> Transfer(string[] paths, string dir, bool move)
    {
        var done = new List<string>(); Exception? error = null;
        if (move) Vaults.LockUnder(paths);
        if (!move) Toast(L.Pick("Kopiowanie…", "Copying…"));
        await Task.Run(() =>
        {
            foreach (var p in paths)
                try { done.Add(move && Store.Owns(p) ? Store.Move(p, dir) : Store.Copy(p, dir)); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { error = e; }
        });
        if (IsDisposed) return done;
        if (error != null) Fail(error); else if (!move) toast.Hide();
        RefreshAll();
        return done;
    }

    public void OpenFile(string path, bool windowsDefault)
    {
        if (!windowsDefault && Host.OpenerFor(Path.GetExtension(path)) is { } app) { Host.OpenApp(app, path); return; }
        Start(path);
    }

    /// <summary>Podmenu „Zrób z tym plikiem”: co z zaznaczonymi plikami umieją programy Paker.</summary>
    public void TaskMenu(PulpitMenu menu, IReadOnlyCollection<(string Path, bool Folder)> picked)
    {
        var tasks = PulpitZadania.For(picked, windows: true).Select(z => (Task: z, App: Host.Apps.FirstOrDefault(a => a.Id == z.App))).Where(t => t.App != null).ToList();
        if (tasks.Count == 0) return;
        var sub = menu.Sub(picked.Count == 1 ? L.Pick("Zrób z tym plikiem", "Do with this file") : L.Pick("Zrób z tymi plikami", "Do with these files"));
        foreach (var (task, app) in tasks)
        {
            var text = L.Pick(task.Pl, task.En) + (app!.Installed ? "" : " (" + L.S("install").ToLower() + ": " + PulpitTapeta.Short(app.Title) + ")");
            menu.Add(sub, text, () => Host.OpenApp(app.Id, task.Args(true, picked.Select(p => p.Path))), true, app.Icon).ToolTipText = app.Title;
        }
    }

    private void Start(string what)
    {
        try { Process.Start(new ProcessStartInfo(what) { UseShellExecute = true })?.Dispose(); }
        catch (System.ComponentModel.Win32Exception e) when (e.NativeErrorCode == 1223) { } // użytkownik zrezygnował
        catch (Exception e) { Fail(e); }
    }

    public void Explore(string dir) => Start(dir);

    public void OpenSystem(string id)
    {
        switch (id)
        {
            case ":kosz": Show(new PulpitWindow(this, PulpitIcons.Place.Trash, Store.Root)); break;
            case ":dokumenty": Start(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)); break;
            case ":dysk": Start(Cloud.FolderUrl ?? "https://drive.google.com/"); break;
            case ":zdjecia": Start("https://photos.google.com/"); break;
        }
    }

    // ───────── tapeta i miniatury ─────────
    public void SetWallpaper(string name)
    {
        OwnWallpaper?.Dispose(); OwnWallpaper = name == PulpitSettings.OwnWallpaper ? LoadPicture(PulpitSettings.OwnFile, 3840) : null;
        Settings.Wallpaper = name; Settings.Save(); desktop.NewWallpaper();
    }

    public void PickWallpaper()
    {
        using var dialog = new OpenFileDialog { Filter = L.Pick("Obrazy", "Pictures") + "|*.jpg;*.jpeg;*.png;*.bmp;*.gif" };
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
        using var picture = LoadPicture(dialog.FileName, 3840);
        if (picture == null) { Host.Say(L.Pick("Nie udało się wczytać tego obrazu.", "This picture could not be loaded.")); return; }
        try { File.Copy(dialog.FileName, PulpitSettings.OwnFile, true); SetWallpaper(PulpitSettings.OwnWallpaper); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Fail(e); }
    }

    /// <summary>Wczytuje obraz bez blokowania pliku, obrócony według EXIF i zmniejszony.</summary>
    private static Image? LoadPicture(string path, int max)
    {
        try
        {
            using var memory = new MemoryStream(File.ReadAllBytes(path));
            using var source = Image.FromStream(memory);
            if (source.PropertyIdList.Contains(0x112) && source.GetPropertyItem(0x112)?.Value is { Length: > 0 } turn)
                source.RotateFlip(turn[0] switch { 3 => RotateFlipType.Rotate180FlipNone, 6 => RotateFlipType.Rotate90FlipNone, 8 => RotateFlipType.Rotate270FlipNone, _ => RotateFlipType.RotateNoneFlipNone });
            float k = Math.Min(1, max / (float)Math.Max(source.Width, source.Height));
            var copy = new Bitmap(Math.Max(1, (int)(source.Width * k)), Math.Max(1, (int)(source.Height * k)));
            using var g = Graphics.FromImage(copy);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(source, 0, 0, copy.Width, copy.Height);
            return copy;
        }
        catch { return null; }
    }

    /// <summary>Miniatura zdjęcia albo null, dopóki jej nie ma (wtedy ładuje się w tle i pulpit rysuje się ponownie).</summary>
    public Image? Thumbnail(string path)
    {
        if (Path.GetExtension(path).ToLowerInvariant() is not (".jpg" or ".jpeg" or ".png" or ".bmp" or ".gif")) return null;
        DateTime time;
        try { var info = new FileInfo(path); if (info.Length > 30_000_000) return null; time = info.LastWriteTimeUtc; } catch { return null; }
        if (thumbs.TryGetValue(path, out var known) && known.Time == time) return known.Image;
        if (known.Image != null) known.Image.Dispose();
        thumbs[path] = (time, null);
        int size = LogicalToDeviceUnits(96);
        _ = Task.Run(async () =>
        {
            Image? image;
            await thumbGate.WaitAsync();
            try { image = LoadPicture(path, size); } finally { thumbGate.Release(); }
            if (image == null) return;
            try { BeginInvoke(new Action(() => { if (IsDisposed || !thumbs.TryGetValue(path, out var now) || now.Time != time) { image.Dispose(); return; } thumbs[path] = (time, image); InvalidateIcons(); })); }
            catch (InvalidOperationException) { image.Dispose(); }
        });
        return null;
    }

    // ───────── okna ─────────
    public void OpenFolder(string dir) => Show(new PulpitWindow(this, PulpitIcons.Place.Folder, dir));
    public void OpenVault(string dir) => Show(new PulpitWindow(this, PulpitIcons.Place.Vault, dir));

    private void Show(PulpitWindow window)
    {
        if (windows.FirstOrDefault(w => w.Place == window.Place && w.Icons.Dir.Equals(window.Icons.Dir, StringComparison.OrdinalIgnoreCase)) is { } open) { window.Dispose(); Activate(open); return; }
        int step = LogicalToDeviceUnits(32) * (windows.Count % 6);
        var room = desktop.Bounds;
        var size = new Size(Math.Min(LogicalToDeviceUnits(660), room.Width - 20), Math.Min(LogicalToDeviceUnits(430), room.Height - 20));
        window.Bounds = new Rectangle(new Point(Math.Max(0, Math.Min((room.Width - size.Width) / 2 + step, room.Width - size.Width)), Math.Max(0, Math.Min((room.Height - size.Height) / 3 + step, room.Height - size.Height))), size);
        windows.Add(window); Controls.Add(window); Activate(window);
    }

    public Rectangle Room => desktop.Bounds;
    public PulpitWindow? Active => windows.LastOrDefault(w => w.Visible);
    public IReadOnlyList<PulpitWindow> Windows => windows;

    public void Activate(PulpitWindow window)
    {
        window.Visible = true; windows.Remove(window); windows.Add(window); window.BringToFront(); if (toast.Visible) toast.BringToFront();
        if (!window.ContainsFocus) window.Icons.Focus();
        foreach (var w in windows) w.Invalidate(); bar.Invalidate();
    }

    public void Close(PulpitWindow window)
    {
        windows.Remove(window); Controls.Remove(window); BeginInvoke(new Action(window.Dispose));
        if (window.Place == PulpitIcons.Place.Vault) Vaults.Lock(window.Icons.Dir); // zamknięcie okna zamyka Sejf
        if (Active is { } next) Activate(next); else desktop.Focus();
        bar.Invalidate();
    }

    public void Minimize(PulpitWindow window) { window.Visible = false; if (Active is { } next) Activate(next); else desktop.Focus(); bar.Invalidate(); }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (windows == null) return;
        foreach (var w in windows) w.Fit();
        CloseSearch(); if (pinned) pinScreen.Bounds = ClientRectangle;
    }

    protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); if (Visible && pinned && IsHandleCreated) BeginInvoke(new Action(pinScreen.FocusBox)); }

    public void CloudChanged() { if (!IsDisposed) bar?.Invalidate(); }

    /// <summary>Menu Dysku Google: stan, połączenie i rozłączenie.</summary>
    public void CloudMenu(Control owner, Point at, ToolStripDropDownDirection where)
    {
        var menu = new PulpitMenu(this);
        if (Cloud.Connected && Cloud.Email.Length > 0) menu.Add(Cloud.Email, null, false);
        if (Cloud.Message.Length > 0) menu.Add(Cloud.Message.Length > 90 ? Cloud.Message[..90] + "…" : Cloud.Message, null, false);
        if (menu.Items.Count > 0) menu.Line();
        if (Cloud.Now == PulpitCloud.Mood.Connecting) menu.Add(L.Pick("Anuluj", "Cancel"), () => _ = Cloud.ConnectAsync());
        else if (!Cloud.Connected) menu.Add(L.Pick("Połącz z Dyskiem Google…", "Connect to Google Drive…"), ConnectCloud);
        else
        {
            menu.Add(L.Pick("Synchronizuj teraz", "Sync now"), () => _ = Cloud.SyncAsync(false), Cloud.Now != PulpitCloud.Mood.Working);
            menu.Add(L.Pick("Otwórz folder na Dysku Google", "Open the folder on Google Drive"), () => OpenSystem(":dysk"));
            menu.Add(L.Pick("Odłącz to konto", "Disconnect this account"), () => { if (Ask(L.Pick("Odłączyć konto Google? Pliki zostaną na tym komputerze i na Dysku, ale przestaną się synchronizować.", "Disconnect the Google account? Your files stay on this computer and on Drive but will no longer sync."))) Cloud.Disconnect(); });
        }
        if (Cloud.Now != PulpitCloud.Mood.Connecting && (Cloud.Connected || Cloud.History.Items.Count > 0)) { menu.Line(); menu.Add(L.Pick("Historia synchronizacji", "Sync history") + "…", ShowHistory); }
        menu.Show(owner, at, where);
    }

    // ───────── historia i wcześniejsze wersje ─────────
    private Form? modal;

    private void Modal(PulpitListForm form)
    {
        using (modal = form) try { form.ShowDialog(FindForm()); } finally { modal = null; }
        if (!pinned && !IsDisposed) form.After?.Invoke();
    }

    /// <summary>Kopiowanie wybranych zdjęć i filmów ze Zdjęć Google.</summary>
    public void CopyPhotos()
    {
        using var photos = Cloud.Photos(); modal = photos.Window;
        try { photos.Window.Open(FindForm()); } finally { modal = null; }
        if (!pinned && !IsDisposed && photos.Show is { } dir) OpenFolder(dir);
    }

    public void ShowHistory() => Modal(new PulpitHistoryForm(Cloud.History, Store.Root, path =>
    {
        var dir = Path.GetDirectoryName(path)!;
        if (dir.Equals(Store.Root, StringComparison.OrdinalIgnoreCase)) Select(Path.GetFileName(path)); else OpenFolder(dir);
    }, ShowVersions));

    public void ShowVersions(string path)
    {
        if (!Cloud.Connected) { Host.Say(L.Pick("Wcześniejsze wersje przechowuje Dysk Google. Połącz z nim Pulpit: kliknij chmurę na pasku.", "Google Drive keeps earlier versions. Connect the desktop to it: click the cloud on the taskbar.")); return; }
        if (Cloud.Versions(path) is not { } versions) { Host.Say(L.Pick("Tego pliku nie ma jeszcze na Dysku Google. Spróbuj po synchronizacji.", "This file is not on Google Drive yet. Try again after syncing.")); return; }
        Modal(new PulpitVersionsForm(versions,
            v => { Cloud.Restored(path); RefreshAll(); Toast(L.Pick("Przywrócono wersję: {0}. Poprzedni plik jest w koszu.", "Version restored: {0}. The previous file is in the trash.").Replace("{0}", v.Time.ToLocalTime().ToString("g", CultureInfo.CurrentCulture))); },
            copy => { RefreshAll(); Toast(L.Pick("Zapisano obok pliku: {0}", "Saved next to the file: {0}").Replace("{0}", Path.GetFileName(copy))); }));
    }

    private void ConnectCloud()
    {
        if (Ask(L.Pick("Pliki z Pulpitu będą zapisywane w folderze „Pulpit Paker” na Twoim Dysku Google i na innych komputerach z tym kontem. Program zobaczy tylko pliki utworzone przez programy Paker, nie resztę Dysku. Połączyć?",
            "Files from the desktop will be saved in the “Paker Desktop” folder on your Google Drive and on other computers using this account. The program will see only files created by Paker programs, not the rest of your Drive. Connect?"))) _ = Cloud.ConnectAsync();
    }

    /// <summary>Menu „Paker” na pasku: programy według kategorii.</summary>
    private void StartMenu(Point at)
    {
        var menu = new PulpitMenu(this);
        foreach (var group in Installed.GroupBy(a => a.Category))
        {
            var sub = menu.Sub(group.Key);
            foreach (var app in group) menu.Add(sub, app.Title, () => Host.OpenApp(app.Id), true, app.Icon);
        }
        if (Installed.Any()) menu.Line();
        foreach (var (id, title) in SystemIcons) menu.Add(title, () => OpenSystem(id));
        if (Cloud.PhotosShown) menu.Add(L.Pick("Kopiuj ze Zdjęć Google…", "Copy from Google Photos…"), CopyPhotos);
        if (Pin.On) { menu.Line(); menu.Add(L.Pick("Zablokuj Pulpit", "Lock the desktop"), LockPin); }
        menu.Show(bar, at, ToolStripDropDownDirection.AboveRight);
    }

    private sealed class TaskBar : Control
    {
        private readonly PulpitView view;
        private readonly List<(Rectangle Box, Action Click)> zones = new();
        private Point mouse = new(-1, -1);
        private string time = "";
        private readonly Image? logo;

        public TaskBar(PulpitView view)
        {
            this.view = view;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = MainForm.Surface; ForeColor = MainForm.Ink; Font = new Font("Segoe UI Semibold", 9.5F);
            AccessibleName = L.Pick("Pasek zadań", "Taskbar"); AccessibleRole = AccessibleRole.ToolBar;
            using var s = typeof(TaskBar).Assembly.GetManifestResourceStream("menedzer.ico");
            if (s != null) using (var icon = new Icon(s, 64, 64)) logo = icon.ToBitmap();
        }

        protected override void Dispose(bool disposing) { if (disposing) logo?.Dispose(); base.Dispose(disposing); }
        public void Tick() { if (Now() != time) Invalidate(); }
        private static string Now() => DateTime.Now.ToString("t", CultureInfo.CurrentCulture) + "\n" + DateTime.Now.ToString("d", CultureInfo.CurrentCulture);

        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); mouse = e.Location; Cursor = zones.Any(z => z.Box.Contains(mouse)) ? Cursors.Hand : Cursors.Default; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); mouse = new Point(-1, -1); Invalidate(); }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            foreach (var z in zones.ToList()) if (z.Box.Contains(e.Location)) { z.Click(); return; }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            int S(int v) => LogicalToDeviceUnits(v);
            var g = e.Graphics; g.Clear(BackColor); g.SmoothingMode = SmoothingMode.AntiAlias; zones.Clear();
            using (var line = new Pen(MainForm.Line)) g.DrawLine(line, 0, 0, Width, 0);
            const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            void Button(Rectangle box, bool primary, bool active, Action click)
            {
                bool hover = box.Contains(mouse);
                using var path = PulpitArt.Box(box, S(8));
                using var fill = new SolidBrush(primary ? (hover ? Color.FromArgb(234, 88, 12) : MainForm.Accent) : hover || active ? MainForm.Line : BackColor);
                g.FillPath(fill, path);
                if (active) { using var mark = new SolidBrush(MainForm.Accent); g.FillRectangle(mark, box.X + S(10), box.Bottom - S(3), box.Width - S(20), S(3)); }
                zones.Add((box, click));
            }
            int h = Height - S(12), y = S(6), x = S(8);
            var start = new Rectangle(x, y, S(40) + TextRenderer.MeasureText(g, "Paker", Font).Width + S(8), h);
            Button(start, true, false, () => view.StartMenu(new Point(S(8), 0)));
            if (logo != null) PulpitArt.Picture(g, new Rectangle(start.X + S(8), y + (h - S(24)) / 2, S(24), S(24)), logo);
            TextRenderer.DrawText(g, "Paker", Font, new Rectangle(start.X + S(38), y, start.Width - S(38), h), MainForm.OnAccent, flags);
            var find = new Rectangle(start.Right + S(6), y, h, h);
            Button(find, false, view.Searching, () => { if (view.Searching) view.CloseSearch(); else view.OpenSearch(""); });
            using (var pen = new Pen(ForeColor, S(2))) { int cx = find.X + h / 2 - S(2), cy = find.Y + h / 2 - S(2), r = S(6); g.DrawEllipse(pen, cx - r, cy - r, 2 * r, 2 * r); g.DrawLine(pen, cx + S(4), cy + S(4), cx + S(10), cy + S(10)); }
            x = find.Right + S(10);

            time = Now();
            using var small = new Font("Segoe UI", 9F);
            int clockWidth = TextRenderer.MeasureText(g, time, small).Width + S(10);
            TextRenderer.DrawText(g, time, small, new Rectangle(Width - clockWidth - S(6), 0, clockWidth, Height), ForeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            zones.Add((new Rectangle(Width - clockWidth - S(6), 0, clockWidth, Height), () => view.Widgets?.Toggle(PulpitExtra.Calendar)));
            var full = new Rectangle(Width - clockWidth - S(12) - h, y, h, h);
            Button(full, false, false, view.Host.ToggleFullScreen);
            using (var pen = new Pen(ForeColor, S(2)))
            {
                var r = Rectangle.Inflate(full, -S(10), -S(10)); int c = S(5);
                foreach (var (px, py, dx, dy) in new[] { (r.Left, r.Top, 1, 1), (r.Right, r.Top, -1, 1), (r.Left, r.Bottom, 1, -1), (r.Right, r.Bottom, -1, -1) })
                    g.DrawLines(pen, new[] { new Point(px + dx * c, py), new Point(px, py), new Point(px, py + dy * c) });
            }

            // chmura: kreska = niepołączona, kropka = stan
            var cloud = new Rectangle(full.X - h - S(6), y, h, h); var mood = view.Cloud?.Now ?? PulpitCloud.Mood.Off;
            Button(cloud, false, false, () => view.CloudMenu(this, new Point(cloud.Right, 0), ToolStripDropDownDirection.AboveLeft));
            PulpitArt.SystemIcon(g, Rectangle.Inflate(cloud, -S(5), -S(5)), ":dysk", false);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (mood == PulpitCloud.Mood.Off) { using var off = new Pen(ForeColor, S(3)); g.DrawLine(off, cloud.X + S(7), cloud.Bottom - S(7), cloud.Right - S(7), cloud.Y + S(7)); }
            else { using var dot = new SolidBrush(mood switch { PulpitCloud.Mood.Good => Color.FromArgb(34, 197, 94), PulpitCloud.Mood.Problem => Color.FromArgb(239, 68, 68), _ => Color.FromArgb(250, 204, 21) }); using var ring = new Pen(BackColor, S(2)); var at = new Rectangle(cloud.Right - S(15), cloud.Bottom - S(14), S(11), S(11)); g.FillEllipse(dot, at); g.DrawEllipse(ring, at); }

            // kolejność otwierania, nie aktywności – przyciski nie przeskakują
            var open = view.windows.OrderBy(w => w.Number).ToList();
            if (open.Count == 0) return;
            int width = Math.Min(S(180), (cloud.Left - S(10) - x) / open.Count - S(6));
            if (width < S(30)) return;
            foreach (var w in open)
            {
                var box = new Rectangle(x, y, width, h); bool active = w == view.Active;
                Button(box, false, active, () => { if (active) view.Minimize(w); else view.Activate(w); });
                TextRenderer.DrawText(g, w.Title, Font, new Rectangle(box.X + S(10), y, width - S(16), h), ForeColor, flags);
                x += width + S(6);
            }
        }
    }
}

/// <summary>Okno folderu albo kosza wewnątrz Pulpitu: przesuwanie, zmiana rozmiaru, minimalizacja i powiększenie.</summary>
internal sealed class PulpitWindow : Panel
{
    private static int counter;
    private readonly PulpitView view;
    private Rectangle normal; private bool maximized;
    private Point grab; private Rectangle start; private int edges; // 1 lewo, 2 góra, 4 prawo, 8 dół, 16 przesuwanie
    private int hover = -1;

    public int Number { get; } = ++counter;
    public PulpitIcons.Place Place { get; }
    public PulpitIcons Icons { get; }
    public string Title => Place switch { PulpitIcons.Place.Trash => L.Pick("Kosz", "Trash"), PulpitIcons.Place.Vault => PulpitVault.Title(Icons.Dir) + (Icons.Node.Length > 0 ? " › " + Icons.Vault?.PathOf(Icons.Node) : ""), _ => Path.GetFileName(Icons.Dir) };

    private int S(int v) => LogicalToDeviceUnits(v);
    private int Head => S(36);

    public PulpitWindow(PulpitView view, PulpitIcons.Place place, string dir)
    {
        this.view = view; Place = place;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = MainForm.Surface; Font = view.Font;
        Padding = new Padding(S(5), Head, S(5), S(5));
        Icons = new PulpitIcons(view, place, dir);
        Icons.AccessibleName = Title; // dopiero teraz: tytuł bierze się z folderu w Icons
        Controls.Add(Icons);
        Icons.GotFocus += (_, _) => { if (view.Active != this && !IsDisposed) view.Activate(this); };
        Icons.Navigated += () => { Icons.AccessibleName = Title; Invalidate(); view.InvalidateIcons(); };
    }

    public void Fit()
    {
        var room = view.Room;
        if (room.Width < 50 || room.Height < 50) return;
        if (maximized) { Bounds = room; return; }
        Width = Math.Min(Width, room.Width); Height = Math.Min(Height, room.Height);
        Location = new Point(Math.Clamp(Left, 0, room.Width - Width), Math.Clamp(Top, 0, room.Height - Height));
    }

    // 0 zamknij, 1 powiększ, 2 minimalizuj, 3 w górę
    private Rectangle Zone(int i) => i == 3 ? new Rectangle(S(6), S(4), S(30), Head - S(8)) : new Rectangle(Width - S(6) - (i + 1) * S(38), S(4), S(36), Head - S(8));
    private int ZoneAt(Point p) => Zone(0).Contains(p) ? 0 : Zone(1).Contains(p) ? 1 : Zone(2).Contains(p) ? 2 : Icons.CanUp && Zone(3).Contains(p) ? 3 : -1;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; bool active = view.Active == this;
        g.Clear(BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var head = new SolidBrush(MainForm.Line)) g.FillRectangle(head, 0, 0, Width, Head);
        if (hover >= 0) { using var fill = new SolidBrush(hover == 0 ? Color.FromArgb(185, 28, 28) : MainForm.Surface); using var path = PulpitArt.Box(Zone(hover), S(6)); g.FillPath(fill, path); }
        using var pen = new Pen(MainForm.Ink, S(2) * 0.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var white = new Pen(Color.White, S(2) * 0.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        Point Mid(int i) { var z = Zone(i); return new Point(z.X + z.Width / 2, z.Y + z.Height / 2); }
        int d = S(5);
        var c = Mid(0); var cross = hover == 0 ? white : pen; g.DrawLine(cross, c.X - d, c.Y - d, c.X + d, c.Y + d); g.DrawLine(cross, c.X + d, c.Y - d, c.X - d, c.Y + d);
        c = Mid(1); g.DrawRectangle(pen, c.X - d, c.Y - d, 2 * d, 2 * d);
        c = Mid(2); g.DrawLine(pen, c.X - d, c.Y + d - S(1), c.X + d, c.Y + d - S(1));
        int x = S(12);
        if (Icons.CanUp) { c = Mid(3); g.DrawLine(pen, c.X - d, c.Y, c.X + d, c.Y); g.DrawLines(pen, new[] { new Point(c.X, c.Y - d), new Point(c.X - d, c.Y), new Point(c.X, c.Y + d) }); x = Zone(3).Right + S(6); }
        using var bold = new Font("Segoe UI Semibold", 10F);
        TextRenderer.DrawText(g, Title, bold, new Rectangle(x, 0, Zone(2).Left - x, Head), active ? MainForm.Ink : MainForm.Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        using var edge = new Pen(active ? MainForm.Accent : MainForm.Muted);
        g.SmoothingMode = SmoothingMode.None; g.DrawRectangle(edge, 0, 0, Width - 1, Height - 1);
    }

    private int EdgesAt(Point p)
    {
        if (maximized) return p.Y < Head ? 16 : 0;
        int b = S(6), corner = S(16), r = 0;
        if (p.X < b) r |= 1; if (p.Y < b) r |= 2; if (p.X >= Width - b) r |= 4; if (p.Y >= Height - b) r |= 8;
        if ((r & 8) != 0 && p.X >= Width - corner || (r & 4) != 0 && p.Y >= Height - corner) r = 12;
        return r != 0 ? r : p.Y < Head ? 16 : 0;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        view.Activate(this);
        if (e.Button != MouseButtons.Left || ZoneAt(e.Location) >= 0) return;
        edges = EdgesAt(e.Location); grab = Cursor.Position; start = Bounds;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int zone = ZoneAt(e.Location);
        if (zone != hover) { hover = zone; Invalidate(); }
        if (edges == 0)
        {
            Cursor = zone >= 0 ? Cursors.Hand : EdgesAt(e.Location) switch { 1 or 4 => Cursors.SizeWE, 2 or 8 => Cursors.SizeNS, 12 or 3 => Cursors.SizeNWSE, 6 or 9 => Cursors.SizeNESW, _ => Cursors.Default };
            return;
        }
        int dx = Cursor.Position.X - grab.X, dy = Cursor.Position.Y - grab.Y; var room = view.Room;
        if (edges == 16)
        {
            if (maximized)
            {
                if (Math.Abs(dx) + Math.Abs(dy) < S(8)) return;
                maximized = false; // przeciągnięcie paska przywraca rozmiar, a okno zostaje pod kursorem
                start = new Rectangle(new Point(Math.Max(0, e.X - normal.Width / 2), 0), normal.Size); grab = Cursor.Position; Bounds = start; return;
            }
            Location = new Point(Math.Clamp(start.X + dx, S(80) - Width, room.Width - S(80)), Math.Clamp(start.Y + dy, 0, Math.Max(0, room.Height - Head)));
            return;
        }
        int minW = S(280), minH = S(180), l = start.Left, t = start.Top, r = start.Right, b = start.Bottom;
        if ((edges & 1) != 0) l = Math.Min(l + dx, r - minW); if ((edges & 4) != 0) r = Math.Max(r + dx, l + minW);
        if ((edges & 2) != 0) t = Math.Clamp(t + dy, 0, Math.Max(0, b - minH)); if ((edges & 8) != 0) b = Math.Max(Math.Min(b + dy, room.Height), t + minH);
        Bounds = Rectangle.FromLTRB(l, t, r, b);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (edges != 0) { edges = 0; return; }
        if (e.Button != MouseButtons.Left) return;
        switch (ZoneAt(e.Location)) { case 0: view.Close(this); break; case 1: Toggle(); break; case 2: view.Minimize(this); break; case 3: Icons.Up(); break; }
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e) { base.OnMouseDoubleClick(e); if (e.Y < Head && ZoneAt(e.Location) < 0) { edges = 0; Toggle(); } }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (hover >= 0) { hover = -1; Invalidate(); } }

    private void Toggle()
    {
        if (maximized) { maximized = false; Bounds = normal; Fit(); }
        else { normal = Bounds; maximized = true; Bounds = view.Room; }
        Invalidate();
    }
}
