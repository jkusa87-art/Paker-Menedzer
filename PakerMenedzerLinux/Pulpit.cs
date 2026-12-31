using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Paker.Desktop;

namespace Paker.Menedzer.Linux;

/// <summary>Co Pulpit dostaje od Menedżera.</summary>
internal interface IPulpitHost
{
    IReadOnlyList<AppEntry> InstalledApps { get; }
    Bitmap? IconOf(string id);
    string CategoryOf(AppEntry app);
    void ToggleFullScreen();
    bool FullScreen { get; }
}

/// <summary>Ustawienia tego komputera: miejsca ikon i tapeta. Same pliki leżą w zwykłym folderze w Dokumentach.</summary>
internal sealed class PulpitUstawienia
{
    public const string Own = "wlasna";
    public string Root { get; set; } = ""; public string Wallpaper { get; set; } = PulpitTapeta.Name; public bool Locked { get; set; }
    public PulpitLayout? SavedLayout { get; set; } public DateTime? SavedAt { get; set; }
    /// <summary>Po tylu minutach bezczynności Sejf zamyka się sam.</summary>
    public int VaultMinutes { get; set; } = 5;
    public List<string>? Given { get; set; } public PulpitLayout Layout { get; set; } = new();
    private static string File => Path.Combine(Store.Data, "pulpit.json");
    public static string OwnFile => Path.Combine(Store.Data, "pulpit-tapeta.img");

    public static PulpitUstawienia Load()
    {
        PulpitUstawienia? s = null; try { s = JsonSerializer.Deserialize<PulpitUstawienia>(System.IO.File.ReadAllText(File)); } catch { }
        s ??= new(); s.Layout = (s.Layout ?? new()).Clean(); s.SavedLayout = s.SavedLayout?.Clean(); if (!PulpitSejfy.Minutes.Contains(s.VaultMinutes)) s.VaultMinutes = 5;
        if (!Path.IsPathFullyQualified(s.Root ?? ""))
        {
            var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments, Environment.SpecialFolderOption.DoNotVerify);
            s.Root = Path.Combine(docs.Length > 0 ? docs : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), L.Pick("Pulpit Paker", "Paker Desktop"));
        }
        return s;
    }

    public void Save()
    {
        try { Directory.CreateDirectory(Store.Data); System.IO.File.WriteAllText(File + ".tmp", JsonSerializer.Serialize(this)); System.IO.File.Move(File + ".tmp", File, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}

/// <summary>Jedna ikona: plik, folder, skrót do programu albo miejsce systemowe (Key zaczyna się od „:”).</summary>
internal sealed record Ikona(string Key, string Path, string Title, bool Folder, string? App, PulpitStore.Trashed? Trashed = null, PulpitVault.Item? Inside = null)
{
    public bool System => Key.StartsWith(':');
    public bool Vault => Folder && Inside == null && PulpitVault.IsVault(Path);
    /// <summary>Zwykły plik, folder, skrót albo Sejf leżący w folderze Pulpitu.</summary>
    public bool OnDisk => Path.Length > 0 && Trashed == null && Inside == null;
}

/// <summary>Kafelek ikony na tapecie albo w oknie folderu.</summary>
internal sealed class Kafel : Border
{
    public const int W = 104, H = 104;
    public Ikona Item { get; }
    /// <summary>Okno, w którym leży; null = tapeta.</summary>
    public Okno? Home { get; init; }
    /// <summary>W pierwszym rzędzie ramki u góry jest jej tytuł, więc podpis ma jeden wiersz.</summary>
    public bool Low { set { Height = value ? H - 20 : H; text.MaxLines = value ? 1 : 2; } }
    public Image Picture { get; } = new() { Width = 48, Height = 48 };
    private readonly TextBlock text; private bool on;
    public Kafel(Ikona item, bool wall)
    {
        Item = item; Width = W; Height = H; Padding = new Thickness(4, 5); Background = Brushes.Transparent; CornerRadius = new CornerRadius(10); Focusable = false;
        text = new TextBlock { Text = item.Title, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 12.5, FontWeight = FontWeight.SemiBold, Foreground = wall ? Rys.Fore : Rys.Ink };
        if (wall && !Rys.Soft) text.Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 3, OffsetX = 0, OffsetY = 1, Opacity = 1 };
        Child = new StackPanel { Spacing = 5, Children = { Picture, text } };
        Avalonia.Automation.AutomationProperties.SetName(this, item.Title); ToolTip.SetTip(this, item.Title); ToolTip.SetShowDelay(this, 900);
    }
    public bool On { get => on; set { on = value; Background = value ? Rys.Mark : Brushes.Transparent; } }
}

/// <summary>Pulpit Paker: ikony na tapecie, okno folderu i pasek zadań.</summary>
internal sealed partial class Pulpit : Grid, IDisposable
{
#if PULPIT_TEST
    public static HttpMessageHandler TestDrive = new FakeDrive();
#endif
    private readonly IPulpitHost host; private readonly PulpitUstawienia set; public PulpitUstawienia Set => set; public PulpitStore Files { get; } public PulpitChmura Cloud { get; } public PulpitSejfy Vaults { get; }
    private readonly Rys.Tapeta wall = new(); private readonly Canvas desk = new() { Background = Brushes.Transparent }; private readonly ScrollViewer deskScroll;
    private readonly Canvas glass = new(); private readonly Canvas ghost = new() { IsHitTestVisible = false }; private readonly Border toast; private readonly Border bar = new() { Height = 48 };
    private readonly Dictionary<string, Kafel> tiles = new(StringComparer.OrdinalIgnoreCase); private Dictionary<string, (int X, int Y)> cells = new(StringComparer.OrdinalIgnoreCase);
    private readonly DispatcherTimer soon = new() { Interval = TimeSpan.FromMilliseconds(300) }, hide = new() { Interval = TimeSpan.FromSeconds(6) }, second = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly FileSystemWatcher? watcher; private readonly Dictionary<string, (DateTime Time, Bitmap? Image)> thumbs = new(); private readonly SemaphoreSlim gate = new(2);
    private int cols = 1, rows = 1;

    public Pulpit(IPulpitHost host)
    {
        this.host = host; set = PulpitUstawienia.Load(); Files = new PulpitStore(set.Root); set.Root = Files.Root;
        RowDefinitions = new("*,Auto"); ClipToBounds = true; Focusable = true;
        deskScroll = new ScrollViewer { Content = desk, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
        toast = new Border { IsVisible = false, CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 9), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(20, 0, 20, 14), BorderThickness = new Thickness(1) };
        toast.PointerPressed += (_, _) => toast.IsVisible = false;
        foreach (var c in new Control[] { wall, deskScroll, glass, finder, toast, ghost }) { SetRow(c, 0); Children.Add(c); }
        SetRow(bar, 1); Children.Add(bar); SetRowSpan(curtain, 2); Children.Add(curtain);
        LoadOwn(); Seed();
        extras = new PulpitExtras(System.IO.Path.Combine(Store.Data, "pulpit-dodatki.json"));
        time.PointerPressed += (_, _) => Toggle(PulpitExtra.Calendar); BuildFinder(); BuildCurtain(); Vaults = new PulpitSejfy(this);
        desk.PointerPressed += BandStart; desk.PointerMoved += BandMove; desk.PointerReleased += (_, e) => BandEnd(e.Pointer); desk.PointerCaptureLost += (_, _) => BandEnd(null);
        AddHandler(PointerMovedEvent, (_, _) => Used = DateTime.UtcNow, RoutingStrategies.Tunnel); AddHandler(KeyDownEvent, (_, _) => { Used = DateTime.UtcNow; if (active?.Kind == Okno.Rodzaj.Vault) Vaults.Touch(); }, RoutingStrategies.Tunnel);
        desk.ContextRequested += (_, e) => { e.Handled = true; ClearMarks(); Activate(null); Menu(DeskMenu(e.TryGetPosition(desk, out var at) ? at : default)).ShowAt(desk, true); };
        deskScroll.SizeChanged += (_, _) => { Arrange(); foreach (var w in windows) w.Fit(); };
        soon.Tick += (_, _) => { soon.Stop(); RefreshAll(); }; hide.Tick += (_, _) => { hide.Stop(); toast.IsVisible = false; }; second.Tick += (_, _) => Tick(); second.Start();
        DragDrop.SetAllowDrop(this, true); AddHandler(DragDrop.DropEvent, OnDrop);
        try
        {
            // zmiany zrobione poza Pulpitem (menedżer plików, zapis z programu) widać od razu
            watcher = new FileSystemWatcher(Files.Root) { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite };
            void Changed(string path) { bool trash = path.Contains("/" + PulpitStore.TrashName); Dispatcher.UIThread.Post(() => { soon.Stop(); soon.Start(); if (!trash) Cloud?.Changed(); }); }
            watcher.Created += (_, e) => Changed(e.FullPath); watcher.Deleted += (_, e) => Changed(e.FullPath); watcher.Renamed += (_, e) => Changed(e.FullPath); watcher.Changed += (_, e) => Changed(e.FullPath);
            watcher.EnableRaisingEvents = true;
        }
        catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException) { }
        Cloud = new PulpitChmura(this); Restyle(); LockPin();
    }

    /// <summary>Ostatni ruch myszy albo klawisz na Pulpicie.</summary>
    public DateTime Used { get; private set; } = DateTime.UtcNow;
    public Window? Owner => TopLevel.GetTopLevel(this) as Window;
    public void Dispose() { SaveExtras(); Vaults.Dispose(); Cloud.Dispose(); watcher?.Dispose(); soon.Stop(); hide.Stop(); second.Stop(); }
    public void Front() => (TopLevel.GetTopLevel(this) as Window)?.Activate();

    // ───────── wygląd ─────────
    /// <summary>Nowa tapeta albo motyw: wszystko rysuje się w nowych barwach.</summary>
    public void Restyle()
    {
        Rys.Soft = set.Wallpaper == PulpitTapeta.Name; wall.Name2 = set.Wallpaper; wall.InvalidateVisual();
        toast.Background = Rys.Card; toast.BorderBrush = Rys.Line; bar.Background = Rys.Card; bar.BorderBrush = Rys.Line; bar.BorderThickness = new Thickness(0, 1, 0, 0);
        BuildBar(); foreach (var w in windows) w.Style(w == active); StyleFinder(); StyleCurtain(); BuildExtras(); RefreshAll();
    }

    private void LoadOwn()
    {
        wall.Own = null; if (set.Wallpaper != PulpitUstawienia.Own) return;
        try { using var f = File.OpenRead(PulpitUstawienia.OwnFile); wall.Own = Bitmap.DecodeToWidth(f, 2560); } catch (Exception) { set.Wallpaper = PulpitTapeta.Name; }
    }

    private void SetWallpaper(string name) { set.Wallpaper = name; LoadOwn(); set.Save(); Restyle(); }

    private async Task PickWallpaper()
    {
        if (TopLevel.GetTopLevel(this) is not { } top) return;
        var list = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { FileTypeFilter = new[] { new FilePickerFileType(L.Pick("Obrazy", "Pictures")) { Patterns = new[] { "*.jpg", "*.jpeg", "*.png", "*.bmp", "*.gif", "*.webp" } } } });
        if (list.Count == 0 || list[0].TryGetLocalPath() is not { } path) return;
        try { using (var f = File.OpenRead(path)) Bitmap.DecodeToWidth(f, 64).Dispose(); }
        catch (Exception) { Toast(L.Pick("Nie udało się wczytać tego obrazu.", "This picture could not be loaded.")); return; }
        try { File.Copy(path, PulpitUstawienia.OwnFile, true); SetWallpaper(PulpitUstawienia.Own); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Fail(e); }
    }

    // ───────── komunikaty ─────────
    public void Toast(string text)
    {
        hide.Stop(); if (pinned) { toast.IsVisible = false; return; }
        toast.Child = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, MaxWidth = 700, Foreground = Rys.Ink }; toast.IsVisible = text.Length > 0; hide.Start();
    }

    public static string Explain(Exception e) => e.Message switch
    {
        "damaged" => L.Pick("Zaszyfrowany plik jest uszkodzony.", "The encrypted file is damaged."),
        "locked" => L.Pick("Sejf jest zamknięty.", "The vault is closed."),
        "nohead" => L.Pick("Brakuje pliku z kluczem Sejfu. Poczekaj, aż skończy się synchronizacja z Dyskiem Google.", "The vault’s key file is missing. Wait until syncing with Google Drive finishes."),
        "notyet" => L.Pick("Ten plik nie pobrał się jeszcze z Dysku Google.", "This file has not been downloaded from Google Drive yet."),
        "link" => L.Pick("Folder zawiera łącze do innego miejsca, więc nie da się go włożyć do Sejfu.", "The folder contains a link to another place, so it can’t be put in the vault."),
        "exists" => L.Pick("Taka nazwa już jest w tym folderze.", "This name already exists in this folder."),
        "loop" => L.Pick("Nie można włożyć folderu do niego samego.", "A folder can’t be placed inside itself."),
        "missing" => L.Pick("Tego pliku już nie ma.", "This file no longer exists."),
        _ => L.Pick("Nie udało się: {0}", "Failed: {0}").Replace("{0}", e.Message),
    };
    public void Fail(Exception e) => Toast(Explain(e));

    /// <summary>Wykonuje kolejne operacje; błąd jednej nie zatrzymuje pozostałych.</summary>
    private void Try(IEnumerable<Action> actions)
    {
        Exception? error = null;
        foreach (var act in actions.ToList()) try { act(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { error = e; }
        RefreshAll(); if (error != null) Fail(error);
    }

    // ───────── ikony ─────────
    /// <summary>Każdy program zainstalowany z Menedżera dostaje ikonę przy pierwszym uruchomieniu i po każdej nowej instalacji.</summary>
    private void Seed()
    {
        var now = host.InstalledApps.Select(a => a.Id).ToList();
        if (set.Given is { } g && g.Count == now.Count && !now.Except(g).Any()) return;
        try { set.Given = Files.GiveIcons(now, set.Given); set.Save(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
    public void AppsChanged() { Seed(); RefreshAll(); }

    private string TitleOf(PulpitStore.Entry e) => e.AppId is { } id && host.InstalledApps.FirstOrDefault(a => a.Id == id) is { } app ? PulpitTapeta.Short(app.Title)
        : e.Name;

    /// <summary>Zawartość folderu. Skrótów do programów, których tu nie ma, i ikon z telefonu nie widać.</summary>
    private List<Ikona> Read(string dir) => Files.List(dir)
        .Where(e => (e.AppId == null || host.InstalledApps.Any(a => a.Id == e.AppId)) && !e.Name.EndsWith(PulpitStore.PhoneExt, StringComparison.OrdinalIgnoreCase) && !e.Name.StartsWith('.'))
        .Select(e => new Ikona(e.Name, e.Path, TitleOf(e), e.IsFolder, e.AppId)).GroupBy(i => i.Vault ? PulpitVault.Title(i.Key) : "\n" + i.Key)
        // dwa Sejfy obok siebie: dopiero wtedy potrzebna jest losowa końcówka nazwy
        .SelectMany(g => g.Key[0] == '\n' ? g : g.Select(i => i with { Title = g.Count() == 1 ? g.Key : System.IO.Path.GetFileNameWithoutExtension(i.Key) })).ToList();

    public void RefreshAll()
    {
        if (held != null) { soon.Stop(); soon.Start(); return; } // w trakcie przeciągania ikony muszą zostać na miejscu
        try
        {
            var list = new List<Ikona>
            {
                new(":dokumenty", "", L.Pick("Moje dokumenty", "My documents"), false, null), new(":dysk", "", L.Pick("Dysk Google", "Google Drive"), false, null), new(":zdjecia", "", L.Pick("Zdjęcia Google", "Google Photos"), false, null),
            };
            list.AddRange(Read(Files.Root)); list.Add(new(":kosz", "", L.Pick("Kosz", "Trash"), false, null));
            var marked = tiles.Where(t => t.Value.On).Select(t => t.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var t in tiles.Values) desk.Children.Remove(t);
            tiles.Clear();
            foreach (var i in list) { var t = Tile(i, null); t.On = marked.Contains(i.Key); t.ZIndex = 2; tiles[i.Key] = t; desk.Children.Add(t); }
            Vaults.Scan(); Arrange(); foreach (var w in windows.ToList()) FillWindow(w);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Fail(e); }
    }

    private Kafel Tile(Ikona i, Okno? home)
    {
        var t = new Kafel(i, home == null) { Home = home }; t.Picture.Source = PictureOf(i);
        if (i is { App: null, Folder: false, System: false, Inside: null } && System.IO.Path.GetExtension(i.Path).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif" or ".webp") Thumb(i.Path, t); // zapamiętana miniatura wchodzi od razu
        t.PointerPressed += Pressed; t.PointerMoved += Moved; t.PointerReleased += Released; t.PointerCaptureLost += (_, _) => EndDrag();
        t.DoubleTapped += (_, e) => { e.Handled = true; Open(i, home); };
        t.ContextRequested += (_, e) => { e.Handled = true; Activate(home); if (!t.On) { ClearMarks(); t.On = true; } Menu(ItemMenu(t)).ShowAt(t, true); };
        return t;
    }

    private IImage PictureOf(Ikona i)
    {
        switch (i.Key)
        {
            case ":dokumenty": return Rys.Folder; case ":dysk": return Rys.Cloud(null); case ":zdjecia": return Rys.Photos;
            case ":kosz": bool full = false; try { full = !Files.TrashEmpty; } catch (IOException) { } return Rys.Trash(full);
        }
        if (i.App != null) return host.IconOf(i.App) ?? Rys.FileIcon(i.Path);
        if (i.Vault) return Rys.Vault(Vaults?.Get(i.Path) != null);
        return i.Folder ? Rys.Folder : Rys.FileIcon(i.Inside?.Name ?? i.Path);
    }

    private async void Thumb(string path, Kafel t)
    {
        DateTime time; try { time = File.GetLastWriteTimeUtc(path); } catch (Exception) { return; }
        if (!thumbs.TryGetValue(path, out var had) || had.Time != time)
        {
            Bitmap? made = null;
            await gate.WaitAsync();
            try { made = await Task.Run(() => { if (new FileInfo(path).Length > 60 << 20) return null; using var f = File.OpenRead(path); return Bitmap.DecodeToWidth(f, 144); }); }
            catch (Exception) { } // uszkodzony albo jeszcze zapisywany obraz ma zwykłą ikonę
            finally { gate.Release(); }
            thumbs[path] = had = (time, made); if (thumbs.Count > 400) thumbs.Remove(thumbs.Keys.First());
        }
        if (had.Image != null) t.Picture.Source = had.Image;
    }

    private void Arrange()
    {
        double w = deskScroll.Bounds.Width, h = deskScroll.Bounds.Height; if (w < Kafel.W || h < Kafel.H || tiles.Count == 0) return;
        cols = Math.Max(1, (int)(w / Kafel.W)); rows = Math.Max(1, (int)(h / Kafel.H));
        PlaceExtras(w, h);
        // stałe ikony i foldery najpierw, kosz na końcu – jak na Windows
        var keys = tiles.Keys.OrderBy(k => k == ":kosz" ? 1 : 0).ToList(); int need = Math.Max(cols, (int)Math.Ceiling((keys.Count + covered.Count) / (double)rows) + 1);
        cells = set.Layout.Place(keys, cols, rows, keys.Count + covered.Count > cols * rows ? need : cols, rows, covered);
        if (set.Layout.Keep(cols, rows, cells)) set.Save();
        areas = set.Layout.Areas(cols, rows); int last = 0;
        foreach (var (key, c) in cells) 
        {
            bool low = areas.Any(a => a.Y == c.Y && a.Has(c.X, c.Y)); tiles[key].Low = low; last = Math.Max(last, c.X);
            Canvas.SetLeft(tiles[key], c.X * Kafel.W); Canvas.SetTop(tiles[key], c.Y * Kafel.H + (low ? 27 : 6));
        }
        desk.Width = Math.Max(w, (last + 1) * Kafel.W); desk.Height = h; DrawFrames();
    }

    /// <summary>Pliki spoza Pulpitu zawsze tylko kopiuje – oryginał zostaje na miejscu.</summary>
    private async Task CopyIn(List<string> paths, string dir)
    {
        Toast(L.Pick("Kopiowanie…", "Copying…"));
        var error = await Task.Run(() => { Exception? bad = null; foreach (var p in paths) try { Files.Copy(p, dir); } catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { bad = e; } return bad; });
        RefreshAll(); if (error != null) Fail(error); else toast.IsVisible = false;
    }

    /// <summary>Do Sejfu szyfruje, do zwykłego folderu kopiuje.</summary>
    private Task Into(Okno? w, List<string> paths) => w is { Kind: Okno.Rodzaj.Vault } && Vaults.Get(w.Dir) is { } v ? Vaults.AddAsync(v, w.Node, paths) : CopyIn(paths, w is { Kind: Okno.Rodzaj.Folder } ? w.Dir : Files.Root);

    private async Task PickFiles(Okno? into)
    {
        if (TopLevel.GetTopLevel(this) is not { } top) return;
        var list = (await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { AllowMultiple = true, Title = L.Pick("Dodaj pliki…", "Add files…") })).Select(f => f.TryGetLocalPath()).OfType<string>().ToList();
        if (list.Count > 0) await Into(into, list);
    }

}
