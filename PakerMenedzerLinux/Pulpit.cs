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
    void ToggleFullScreen();
    bool FullScreen { get; }
}

/// <summary>Ustawienia tego komputera: miejsca ikon i tapeta. Same pliki leżą w zwykłym folderze w Dokumentach.</summary>
internal sealed class PulpitUstawienia
{
    public const string Own = "wlasna";
    public string Root { get; set; } = ""; public string Wallpaper { get; set; } = PulpitTapeta.Name; public bool Locked { get; set; }
    public List<string>? Given { get; set; } public PulpitLayout Layout { get; set; } = new();
    private static string File => Path.Combine(Store.Data, "pulpit.json");
    public static string OwnFile => Path.Combine(Store.Data, "pulpit-tapeta.img");

    public static PulpitUstawienia Load()
    {
        PulpitUstawienia? s = null; try { s = JsonSerializer.Deserialize<PulpitUstawienia>(System.IO.File.ReadAllText(File)); } catch { }
        s ??= new(); s.Layout = (s.Layout ?? new()).Clean();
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
internal sealed record Ikona(string Key, string Path, string Title, bool Folder, string? App, PulpitStore.Trashed? Trashed = null)
{
    public bool System => Key.StartsWith(':');
    public bool Vault => Folder && PulpitVault.IsVault(Path);
}

/// <summary>Kafelek ikony na tapecie albo w oknie folderu.</summary>
internal sealed class Kafel : Border
{
    public const int W = 104, H = 104;
    public Ikona Item { get; }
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
    private readonly IPulpitHost host; private readonly PulpitUstawienia set; public PulpitStore Files { get; } public PulpitChmura Cloud { get; }
    private readonly Rys.Tapeta wall = new(); private readonly Canvas desk = new() { Background = Brushes.Transparent }; private readonly ScrollViewer deskScroll;
    private readonly Canvas ghost = new() { IsHitTestVisible = false }; private readonly Border toast; private readonly Border bar = new() { Height = 48 };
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
        foreach (var c in new Control[] { wall, deskScroll, window, finder, toast, ghost }) { SetRow(c, 0); Children.Add(c); }
        SetRow(bar, 1); Children.Add(bar);
        LoadOwn(); Seed();
        extras = new PulpitExtras(System.IO.Path.Combine(Store.Data, "pulpit-dodatki.json"));
        BuildWindow(); BuildFinder();
        desk.PointerPressed += (_, e) => { Focus(); if (!e.Handled) ClearMarks(); };
        desk.ContextRequested += (_, e) => { e.Handled = true; ClearMarks(); DeskMenu().ShowAt(desk, true); };
        deskScroll.SizeChanged += (_, _) => Arrange();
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
        Cloud = new PulpitChmura(this); Restyle();
    }

    public void Dispose() { SaveExtras(); Cloud.Dispose(); watcher?.Dispose(); soon.Stop(); hide.Stop(); second.Stop(); }
    public void Front() => (TopLevel.GetTopLevel(this) as Window)?.Activate();

    // ───────── wygląd ─────────
    /// <summary>Nowa tapeta albo motyw: wszystko rysuje się w nowych barwach.</summary>
    public void Restyle()
    {
        Rys.Soft = set.Wallpaper == PulpitTapeta.Name; wall.Name2 = set.Wallpaper; wall.InvalidateVisual();
        toast.Background = Rys.Card; toast.BorderBrush = Rys.Line; bar.Background = Rys.Card; bar.BorderBrush = Rys.Line; bar.BorderThickness = new Thickness(0, 1, 0, 0);
        BuildBar(); StyleWindow(); StyleFinder(); BuildExtras(); RefreshAll();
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
        hide.Stop(); toast.Child = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, MaxWidth = 700, Foreground = Rys.Ink }; toast.IsVisible = text.Length > 0; hide.Start();
    }

    public static string Explain(Exception e) => e.Message switch
    {
        "exists" => L.Pick("Taka nazwa już jest w tym folderze.", "This name already exists in this folder."),
        "loop" => L.Pick("Nie można włożyć folderu do niego samego.", "A folder can’t be placed inside itself."),
        "missing" => L.Pick("Tego pliku już nie ma.", "This file no longer exists."),
        _ => L.Pick("Nie udało się: {0}", "Failed: {0}").Replace("{0}", e.Message),
    };
    private void Fail(Exception e) => Toast(Explain(e));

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
        : e.IsFolder && PulpitVault.IsVault(e.Name) ? PulpitVault.Title(e.Name) : e.Name;

    /// <summary>Zawartość folderu. Skrótów do programów, których tu nie ma, i ikon z telefonu nie widać.</summary>
    private List<Ikona> Read(string dir) => Files.List(dir)
        .Where(e => (e.AppId == null || host.InstalledApps.Any(a => a.Id == e.AppId)) && !e.Name.EndsWith(PulpitStore.PhoneExt, StringComparison.OrdinalIgnoreCase) && !e.Name.StartsWith('.'))
        .Select(e => new Ikona(e.Name, e.Path, TitleOf(e), e.IsFolder, e.AppId)).ToList();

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
            foreach (var i in list) { var t = Tile(i, true); t.On = marked.Contains(i.Key); tiles[i.Key] = t; desk.Children.Insert(0, t); }
            Arrange(); FillWindow();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Fail(e); }
    }

    private Kafel Tile(Ikona i, bool onWall)
    {
        var t = new Kafel(i, onWall); t.Picture.Source = PictureOf(i);
        if (i is { App: null, Folder: false, System: false } && System.IO.Path.GetExtension(i.Path).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif" or ".webp") Thumb(i.Path, t); // zapamiętana miniatura wchodzi od razu
        t.PointerPressed += Pressed; t.PointerMoved += Moved; t.PointerReleased += Released; t.PointerCaptureLost += (_, _) => EndDrag();
        t.DoubleTapped += (_, e) => { e.Handled = true; Open(i); };
        t.ContextRequested += (_, e) => { e.Handled = true; if (!t.On) { ClearMarks(); t.On = true; } ItemMenu(t).ShowAt(t, true); };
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
        if (i.Vault) return Rys.Vault;
        return i.Folder ? Rys.Folder : Rys.FileIcon(i.Path);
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
        int last = 0;
        foreach (var (key, c) in cells) { Canvas.SetLeft(tiles[key], c.X * Kafel.W); Canvas.SetTop(tiles[key], c.Y * Kafel.H + 6); last = Math.Max(last, c.X); }
        desk.Width = Math.Max(w, (last + 1) * Kafel.W); desk.Height = h;
    }

    // ───────── zaznaczanie, przeciąganie ─────────
    private IEnumerable<Kafel> Group(Kafel t) => tiles.ContainsValue(t) ? tiles.Values : inside;
    private void ClearMarks() { foreach (var t in tiles.Values.Concat(inside)) t.On = false; }
    private List<Kafel> Marked() { var a = inside.Where(t => t.On).ToList(); return a.Count > 0 ? a : tiles.Values.Where(t => t.On).ToList(); }

    private Kafel? held; private Point from; private bool dragging, wasOn;
    private void Pressed(object? sender, PointerPressedEventArgs e)
    {
        var t = (Kafel)sender!; Focus(); e.Handled = true; if (!e.GetCurrentPoint(t).Properties.IsLeftButtonPressed) return;
        bool more = e.KeyModifiers.HasFlag(KeyModifiers.Control); wasOn = t.On;
        if (more) t.On = !t.On; else if (!t.On) { ClearMarks(); t.On = true; }
        held = t; from = e.GetPosition(this); dragging = false; e.Pointer.Capture(t);
    }

    private void Moved(object? sender, PointerEventArgs e)
    {
        if (held == null) return; var at = e.GetPosition(this);
        if (!dragging)
        {
            if (Math.Abs(at.X - from.X) + Math.Abs(at.Y - from.Y) < 8) return;
            if (set.Locked && tiles.ContainsValue(held)) return;
            dragging = true; held.On = true; int n = 0;
            foreach (var t in Group(held).Where(t => t.On).Take(8)) { var p = t.TranslatePoint(default, this) ?? default; var i = new Image { Source = t.Picture.Source, Width = 48, Height = 48, Opacity = .85, Tag = new Point(p.X + 28 - from.X, p.Y + 5 - from.Y), ZIndex = -n++ }; ghost.Children.Add(i); }
        }
        foreach (var i in ghost.Children) { var o = (Point)i.Tag!; Canvas.SetLeft(i, at.X + o.X); Canvas.SetTop(i, at.Y + o.Y); }
    }

    private void EndDrag() { held = null; dragging = false; ghost.Children.Clear(); }

    private void Released(object? sender, PointerReleasedEventArgs e)
    {
        var t = held; bool moved = dragging; var at = e.GetPosition(this); EndDrag(); e.Pointer.Capture(null); if (t == null) return;
        if (!moved) { if (wasOn && !e.KeyModifiers.HasFlag(KeyModifiers.Control)) { ClearMarks(); t.On = true; } return; }
        var group = Group(t).Where(x => x.On).ToList(); bool fromDesk = tiles.ContainsValue(t); var paths = group.Where(x => x.Item.Path.Length > 0).Select(x => x.Item.Path).ToList();
        if (window.IsVisible && window.Bounds.Contains(at))
        {
            if (inTrash) { if (fromDesk) ToTrash(paths); return; }
            var into = inside.FirstOrDefault(x => x.Item.Folder && !x.Item.Vault && !group.Contains(x) && Over(x, at))?.Item.Path ?? folder;
            if (fromDesk || into != folder) Send(paths.Where(p => p != into), into);
            return;
        }
        if (group[0].Item.Trashed != null) { Try(group.Select(x => (Action)(() => Files.Restore(x.Item.Trashed!)))); return; }
        if (tiles.Values.FirstOrDefault(x => !group.Contains(x) && Over(x, at)) is { } target)
        {
            if (target.Item.Key == ":kosz") { ToTrash(paths); return; }
            if (target.Item.Vault) { NoVault(); return; }
            if (target.Item.Folder) { Send(paths, target.Item.Path); return; }
        }
        if (!fromDesk) { Send(paths, Files.Root); return; }
        // zwykłe przestawienie: zajęte miejsce zamienia się z ikoną, którą trzymamy
        var drop = this.TranslatePoint(at, desk) ?? at; var (x0, y0) = cells[t.Item.Key]; int dx = Math.Clamp((int)(drop.X / Kafel.W), 0, Math.Max(cols, cells.Values.Max(c => c.X)) - 0) - x0, dy = Math.Clamp((int)(drop.Y / Kafel.H), 0, rows - 1) - y0;
        if (dx == 0 && dy == 0) return;
        dx = Math.Min(dx, Math.Max(cols - 1, cells.Values.Max(c => c.X)) - x0);
        var next = new Dictionary<string, (int X, int Y)>(cells, StringComparer.OrdinalIgnoreCase); var names = group.Select(g => g.Item.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var n in names) { var c = cells[n]; var to = (X: Math.Max(0, c.X + dx), Y: Math.Clamp(c.Y + dy, 0, rows - 1)); foreach (var (other, _) in next.Where(o => o.Value == to && !names.Contains(o.Key)).ToList()) next[other] = c; next[n] = to; }
        set.Layout.Settle(cols, rows, next, names); set.Layout.Keep(cols, rows, next); set.Save(); Arrange();
    }

    private bool Over(Kafel t, Point at) => t.TranslatePoint(default, this) is { } p && new Rect(p, t.Bounds.Size).Contains(at);
    private void Send(IEnumerable<string> paths, string dir) => Try(paths.ToList().Select(p => (Action)(() => Files.Move(p, dir))));

    private async void OnDrop(object? sender, DragEventArgs e)
    {
        e.Handled = true; var list = e.DataTransfer.TryGetFiles()?.Select(f => f.TryGetLocalPath()).OfType<string>().ToList(); if (list is not { Count: > 0 }) return;
        await CopyIn(list, window.IsVisible && !inTrash && window.Bounds.Contains(e.GetPosition(this)) ? folder : Files.Root);
    }

    /// <summary>Pliki spoza Pulpitu zawsze tylko kopiuje – oryginał zostaje na miejscu.</summary>
    private async Task CopyIn(List<string> paths, string dir)
    {
        Toast(L.Pick("Kopiowanie…", "Copying…"));
        var error = await Task.Run(() => { Exception? bad = null; foreach (var p in paths) try { Files.Copy(p, dir); } catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { bad = e; } return bad; });
        RefreshAll(); if (error != null) Fail(error); else toast.IsVisible = false;
    }

    private async Task PickFiles(string dir)
    {
        if (TopLevel.GetTopLevel(this) is not { } top) return;
        var list = (await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { AllowMultiple = true, Title = L.Pick("Dodaj pliki…", "Add files…") })).Select(f => f.TryGetLocalPath()).OfType<string>().ToList();
        if (list.Count > 0) await CopyIn(list, dir);
    }

    // ───────── otwieranie ─────────
    private void NoVault() => Toast(L.Pick("Sejf otworzysz na razie tylko w Menedżerze na Windows albo Androidzie.", "For now the vault only opens in the manager for Windows or Android."));

    private void Open(Ikona i)
    {
        try
        {
            if (i.Trashed != null) { Toast(L.Pick("Najpierw przywróć ten element z kosza.", "Restore this item from the trash first.")); return; }
            switch (i.Key)
            {
                case ":kosz": ShowTrash(); return;
                case ":dokumenty": Installer.Open(System.IO.Path.GetDirectoryName(Files.Root)!); return;
                case ":dysk": Installer.Open(Cloud.FolderUrl ?? "https://drive.google.com/"); return;
                case ":zdjecia": Installer.Open("https://photos.google.com/"); return;
            }
            if (i.App != null) Installer.Start(i.App); else if (i.Vault) NoVault(); else if (i.Folder) ShowFolder(i.Path); else OpenFile(i.Path);
        }
        catch (Exception e) { Console.Error.WriteLine(e.Message); Toast(string.Format(L.T("noStart"), i.Title)); }
    }

    /// <summary>Dokumenty, PDF-y i zdjęcia w zainstalowanym programie Paker, reszta w domyślnym programie systemu.</summary>
    private void OpenFile(string path)
    {
        var id = System.IO.Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".docx" or ".odt" or ".xlsx" or ".ods" or ".pptx" or ".odp" or ".csv" => "office", ".pdf" => "pdf-reader", ".jpg" or ".jpeg" or ".png" or ".bmp" or ".gif" or ".webp" => "photo", _ => null,
        };
        if (id != null && host.InstalledApps.Any(a => a.Id == id)) Installer.Start(id, path); else Installer.Open(path);
    }

    // ───────── pliki ─────────
    private async void ToTrash(List<string> paths)
    {
        if (paths.Count == 0) return;
        if (paths.Any(PulpitVault.IsVault) && !await Ask(L.Pick("Przenieść Sejf do kosza? Po opróżnieniu kosza nie da się odzyskać jego zawartości.", "Move the vault to the trash? Once the trash is emptied, its contents can’t be recovered."), L.Pick("Przenieś do kosza", "Move to trash"))) return;
        Try(paths.Select(p => (Action)(() => Files.Trash(p))));
    }

    private async void EmptyTrash()
    {
        var list = Files.TrashItems(); int shown = list.Count(t => !t.Inner);
        if (shown > 0 && await Ask(L.Pick("Usunąć na zawsze wszystko z kosza ({0})? Tego nie da się cofnąć.", "Permanently delete everything in the trash ({0})? This can’t be undone.").Replace("{0}", shown.ToString()), L.Pick("Opróżnij kosz", "Empty trash"))) Try(list.Select(t => (Action)(() => Files.Purge(t.Id))));
    }

    private async void Rename(Kafel t)
    {
        var i = t.Item; if (i.System || i.App != null || i.Trashed != null) return;
        var ext = i.Vault ? PulpitVault.Ext : ""; if (await Input(L.Pick("Zmień nazwę", "Rename"), i.Vault ? i.Title : i.Key, i.Folder) is not { } name || name + ext == i.Key) return;
        Try(new Action[] { () => { var made = System.IO.Path.GetFileName(Files.Rename(i.Path, name + ext)); if (System.IO.Path.GetDirectoryName(i.Path) == Files.Root) { set.Layout.Rename(i.Key, made); set.Save(); } } });
    }

    private void New(string dir, PulpitStore.DocKind? kind)
    {
        Try(new Action[] { () => { if (kind is { } k) Files.NewDocument(dir, k switch { PulpitStore.DocKind.Document => L.Pick("Dokument", "Document"), PulpitStore.DocKind.Sheet => L.Pick("Arkusz", "Spreadsheet"), PulpitStore.DocKind.Slides => L.Pick("Prezentacja", "Presentation"), _ => L.Pick("Plik tekstowy", "Text file") }, k); else Files.NewFolder(dir, L.Pick("Nowy folder", "New folder")); } });
    }

    // ───────── menu ─────────
    private static MenuItem Item(string text, Action run, bool check = false, bool on = true) { var m = new MenuItem { Header = text, IsEnabled = on }; if (check) { m.ToggleType = MenuItemToggleType.Radio; m.IsChecked = true; } m.Click += (_, _) => run(); return m; }
    private static MenuItem Sub(string text, params MenuItem[] items) { var m = new MenuItem { Header = text }; foreach (var i in items) m.Items.Add(i); return m; }
    private static MenuFlyout Menu(params Control?[] items) { var m = new MenuFlyout(); foreach (var i in items) if (i != null) m.Items.Add(i); return m; }

    private MenuItem NewMenu(string dir) => Sub(L.Pick("Nowy", "New"), Item(L.Pick("Folder", "Folder"), () => New(dir, null)), Item(L.Pick("Plik tekstowy", "Text file"), () => New(dir, PulpitStore.DocKind.Text)),
        Item(L.Pick("Dokument", "Document"), () => New(dir, PulpitStore.DocKind.Document)), Item(L.Pick("Arkusz", "Spreadsheet"), () => New(dir, PulpitStore.DocKind.Sheet)), Item(L.Pick("Prezentacja", "Presentation"), () => New(dir, PulpitStore.DocKind.Slides)));

    private MenuFlyout DeskMenu()
    {
        var absent = host.InstalledApps.Where(a => tiles.Values.All(t => t.Item.App != a.Id)).ToList();
        return Menu(NewMenu(Files.Root), Item(L.Pick("Dodaj pliki…", "Add files…"), async () => await PickFiles(Files.Root)),
            absent.Count == 0 ? null : Sub(L.Pick("Dodaj skrót do programu", "Add a program shortcut"), absent.Select(a => Item(PulpitTapeta.Short(a.Title), () => Try(new Action[] { () => Files.AddShortcut(Files.Root, a.Id) }))).ToArray()),
            Sub(L.Pick("Dodaj na Pulpit", "Add to the desktop"), Item(L.Pick("Karteczka", "Sticky note"), () => AddExtra(PulpitExtra.Note)), Item(L.Pick("Zegar", "Clock"), () => AddExtra(PulpitExtra.Clock)), Item(L.Pick("Kalendarz", "Calendar"), () => AddExtra(PulpitExtra.Calendar))),
            new Separator(),
            Sub(L.Pick("Tapeta", "Wallpaper"), Rys.Wallpapers.Select(n => Item(n switch { "noc" => L.Pick("Noc", "Night"), "swit" => L.Pick("Świt", "Dawn"), "las" => L.Pick("Las", "Forest"), "jasna" => L.Pick("Jasna", "Light"), _ => "Paker" }, () => SetWallpaper(n), set.Wallpaper == n))
                .Append(Item(L.Pick("Własny obraz…", "Your own picture…"), async () => await PickWallpaper(), set.Wallpaper == PulpitUstawienia.Own)).ToArray()),
            Item(L.Pick("Uporządkuj ikony", "Tidy up icons"), () => { set.Layout.Reset(cols, rows); set.Save(); Arrange(); }),
            Item(L.Pick("Zablokuj ikony", "Lock icons"), () => { set.Locked = !set.Locked; set.Save(); }, set.Locked),
            Item(L.Pick("Pokaż w folderze", "Show in folder"), () => Installer.Open(Files.Root)), new Separator(), Item(L.Pick("Pełny ekran", "Full screen") + "  (F11)", host.ToggleFullScreen, host.FullScreen));
    }

    private MenuFlyout ItemMenu(Kafel t)
    {
        var i = t.Item; var group = Marked(); var paths = group.Where(g => g.Item.Path.Length > 0 && g.Item.Trashed == null).Select(g => g.Item.Path).ToList();
        if (i.Trashed != null) return Menu(Item(L.Pick("Przywróć", "Restore"), () => Try(group.Select(g => (Action)(() => Files.Restore(g.Item.Trashed!))))), Item(L.Pick("Usuń na zawsze", "Delete permanently"), async () =>
        {
            if (await Ask(L.Pick("Usunąć na zawsze zaznaczone elementy ({0})? Tego nie da się cofnąć.", "Permanently delete the selected items ({0})? This can’t be undone.").Replace("{0}", group.Count.ToString()), L.Pick("Usuń na zawsze", "Delete permanently"))) Try(group.Select(g => (Action)(() => Files.Purge(g.Item.Trashed!.Id))));
        }));
        var open = Item(L.Pick("Otwórz", "Open"), () => Open(i));
        if (i.Key == ":kosz") return Menu(open, Item(L.Pick("Opróżnij kosz", "Empty trash"), EmptyTrash));
        if (i.System) return Menu(open);
        return Menu(open, i.App != null || i.Folder ? null : Item(L.Pick("Wcześniejsze wersje…", "Earlier versions…"), () => ShowVersions(i.Path)),
            i.App != null ? null : Item(L.Pick("Pokaż w folderze", "Show in folder"), () => Installer.Open(System.IO.Path.GetDirectoryName(i.Path)!)), new Separator(),
            i.App != null ? null : Item(L.Pick("Zmień nazwę", "Rename"), () => Rename(t)), Item(i.App != null ? L.Pick("Usuń z Pulpitu", "Remove from the desktop") : L.Pick("Przenieś do kosza", "Move to trash"), () => ToTrash(paths)));
    }

    // ───────── klawiatura ─────────
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e); if (e.Handled || e.Source is TextBox && e.Key is not (Key.F11 or Key.Escape)) return;
        if (e.Source is TextBox && e.Key == Key.Escape && !finder.IsVisible) { e.Handled = true; Focus(); return; } // z karteczki, a nie z pełnego ekranu
        bool ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control); var one = Marked().FirstOrDefault(); e.Handled = true;
        switch (e.Key)
        {
            case Key.Escape when finder.IsVisible: CloseFinder(); break;
            case Key.Escape when window.IsVisible: CloseWindow(); break;
            case Key.Escape when host.FullScreen: host.ToggleFullScreen(); break;
            case Key.F when ctrl: OpenFinder(); break;
            case Key.F11: host.ToggleFullScreen(); break;
            case Key.F5: RefreshAll(); break;
            case Key.A when ctrl: foreach (var t in window.IsVisible ? inside : tiles.Values.Where(t => !t.Item.System)) t.On = true; break;
            case Key.Enter when one != null: Open(one.Item); break;
            case Key.F2 when one != null: Rename(one); break;
            case Key.Delete when one is { Item.Trashed: null }: ToTrash(Marked().Where(t => t.Item.Path.Length > 0).Select(t => t.Item.Path).ToList()); break;
            case Key.Back when window.IsVisible: Up(); break;
            case Key.Left or Key.Right or Key.Up or Key.Down: Step(one, e.Key); break;
            default: e.Handled = false; break;
        }
    }

    /// <summary>Strzałki przechodzą na najbliższą ikonę w tę stronę.</summary>
    private void Step(Kafel? now, Key key)
    {
        var all = (window.IsVisible ? inside : (IEnumerable<Kafel>)tiles.Values).ToList(); if (all.Count == 0) return;
        Point At(Kafel t) => t.TranslatePoint(default, this) ?? default;
        if (now == null || !all.Contains(now)) { ClearMarks(); all.MinBy(t => At(t).X * 3 + At(t).Y)!.On = true; return; }
        var a = At(now); var (dx, dy) = key switch { Key.Left => (-1, 0), Key.Right => (1, 0), Key.Up => (0, -1), _ => (0, 1) };
        var best = all.Where(t => t != now).Select(t => (t, d: At(t) - a)).Where(p => p.d.X * dx + p.d.Y * dy > 20).OrderBy(p => Math.Abs(p.d.X * dx + p.d.Y * dy) + 3 * Math.Abs(p.d.X * dy + p.d.Y * dx)).Select(p => p.t).FirstOrDefault();
        if (best != null) { ClearMarks(); best.On = true; best.BringIntoView(); }
    }
}
