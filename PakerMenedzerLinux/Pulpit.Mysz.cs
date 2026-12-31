using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Paker.Desktop;

namespace Paker.Menedzer.Linux;

/// <summary>Zaznaczanie, przeciąganie, ramki, schowek i klawiatura.</summary>
internal sealed partial class Pulpit
{
    private IEnumerable<Kafel> In(Okno? w) => w?.Tiles ?? (IEnumerable<Kafel>)tiles.Values;
    private void ClearMarks() { foreach (var t in tiles.Values.Concat(windows.SelectMany(w => w.Tiles))) t.On = false; }
    private List<Kafel> Marked() => In(active).Where(t => t.On).ToList();
    private void LockedNote() => Toast(L.Pick("Ikony są zablokowane. Odblokujesz je w menu pod prawym przyciskiem.", "Icons are locked. Unlock them in the right-click menu."));

    // ───────── zaznaczanie prostokątem ─────────
    private readonly Border band = new() { BorderBrush = Rys.Accent, BorderThickness = new Thickness(1), Background = Rys.B("#30f97316"), IsHitTestVisible = false }; private Point? bandFrom;
    private void BandStart(object? sender, PointerPressedEventArgs e)
    {
        if (e.Handled) return; Activate(null); CloseFinder(); if (!e.KeyModifiers.HasFlag(KeyModifiers.Control)) ClearMarks();
        if (!e.GetCurrentPoint(desk).Properties.IsLeftButtonPressed) return;
        bandFrom = e.GetPosition(this); band.Width = band.Height = 0; ghost.Children.Add(band); e.Pointer.Capture(desk);
    }
    private void BandMove(object? sender, PointerEventArgs e)
    {
        if (bandFrom is not { } f) return; var r = new Rect(f, e.GetPosition(this)).Normalize(); Canvas.SetLeft(band, r.X); Canvas.SetTop(band, r.Y); band.Width = r.Width; band.Height = r.Height;
        foreach (var t in tiles.Values) t.On = t.TranslatePoint(default, this) is { } p && new Rect(p, t.Bounds.Size).Intersects(r);
    }
    private void BandEnd(IPointer? p) { if (bandFrom == null) return; bandFrom = null; ghost.Children.Remove(band); p?.Capture(null); }

    // ───────── przeciąganie ─────────
    private Kafel? held; private Point from; private bool dragging, wasOn;
    private void Pressed(object? sender, PointerPressedEventArgs e)
    {
        var t = (Kafel)sender!; Activate(t.Home); CloseFinder(); e.Handled = true; if (!e.GetCurrentPoint(t).Properties.IsLeftButtonPressed) return;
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
            dragging = true; held.On = true; int n = 0;
            foreach (var t in In(held.Home).Where(t => t.On).Take(8)) { var p = t.TranslatePoint(default, this) ?? default; ghost.Children.Add(new Image { Source = t.Picture.Source, Width = 48, Height = 48, Opacity = .85, Tag = new Point(p.X + 28 - from.X, p.Y + 5 - from.Y), ZIndex = -n++ }); }
        }
        foreach (var i in ghost.Children) if (i.Tag is Point o) { Canvas.SetLeft(i, at.X + o.X); Canvas.SetTop(i, at.Y + o.Y); }
    }

    private void EndDrag() { held = null; dragging = false; foreach (var i in ghost.Children.OfType<Image>().ToList()) ghost.Children.Remove(i); }
    private bool Over(Kafel t, Point at) => t.TranslatePoint(default, this) is { } p && new Rect(p, t.Bounds.Size).Contains(at);
    private Okno? WindowAt(Point p) => windows.LastOrDefault(w => w.IsVisible && w.Bounds.Contains(p));

    private async void Released(object? sender, PointerReleasedEventArgs e)
    {
        var t = held; bool moved = dragging, ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control); var at = e.GetPosition(this); EndDrag(); e.Pointer.Capture(null); if (t == null) return;
        if (!moved) { if (wasOn && !ctrl) { ClearMarks(); t.On = true; } return; }
        var group = In(t.Home).Where(x => x.On).ToList(); var home = t.Home; var to = WindowAt(at); var hit = In(to).LastOrDefault(x => !group.Contains(x) && Over(x, at)); if (group.Count == 0) return;
        var paths = group.Where(x => x.Item.OnDisk).Select(x => x.Item.Path).ToList();
        if (home is { Kind: Okno.Rodzaj.Vault })
        {
            // z Sejfu: wewnątrz niego przenosi, na Pulpit i do zwykłego folderu odszyfrowuje kopię
            if (Vaults.Get(home.Dir) is not { } v) return; var ids = group.Select(x => x.Item.Key).ToList();
            if (to == home) { if (hit?.Item.Inside is { Folder: true } box) Try(ids.Select(id => (Action)(() => v.Move(id, box.Id)))); return; }
            if (to is { Kind: not Okno.Rodzaj.Folder } || hit is { Item: { Vault: true } or { App: not null } or { System: true } }) return;
            await Vaults.ExtractAsync(v, ids, hit is { Item: { Folder: true } } ? hit.Item.Path : to?.Dir ?? Files.Root); return;
        }
        if (home is { Kind: Okno.Rodzaj.Trash }) { if (to != home) Try(group.Select(x => (Action)(() => Files.Restore(x.Item.Trashed!)))); return; }
        if (to is { Kind: Okno.Rodzaj.Vault }) { if (Vaults.Get(to.Dir) is { } v) await Vaults.AddAsync(v, hit?.Item.Inside is { Folder: true } box ? box.Id : to.Node, paths); return; }
        if (to is { Kind: Okno.Rodzaj.Trash } || hit?.Item.Key == ":kosz") { ToTrash(paths); return; }
        if (hit is { Item.Vault: true }) { if (paths.Count > 0 && !paths.Any(PulpitVault.IsVault) && await Vaults.Open(hit.Item.Path) && Vaults.Get(hit.Item.Path) is { } into) await Vaults.AddAsync(into, "", paths); return; }
        if (hit is { Item.App: { } app } && paths.Count == 1 && File.Exists(paths[0]) && PulpitStore.AppIdOf(paths[0]) == null) { try { Installer.Start(app, paths[0]); } catch (Exception x) { Fail(x); } return; }
        if (hit is { Item.Folder: true }) { await Send(paths, hit.Item.Path, ctrl); return; }
        if (to != home) { await Send(paths, to?.Dir ?? Files.Root, ctrl, to == null ? CellAt(at) : null); return; }
        if (to != null) return;
        if (ctrl) { await Send(paths, Files.Root, true, CellAt(at)); return; }
        if (set.Locked) { LockedNote(); return; }
        var a = CellAt(from); var b = CellAt(at); if (a != b) Put(group.Select(g => (g.Item.Key, (cells[g.Item.Key].X + b.X - a.X, cells[g.Item.Key].Y + b.Y - a.Y))).ToList());
    }

    /// <summary>Przenosi w obrębie Pulpitu albo kopiuje; at = miejsce na tapecie.</summary>
    private async Task Send(List<string> paths, string dir, bool copy, (int X, int Y)? at = null)
    {
        if (paths.Count == 0) return; if (!copy) Vaults.LockUnder(paths); else Toast(L.Pick("Kopiowanie…", "Copying…"));
        var done = new List<string>(); var error = await Task.Run(() => { Exception? bad = null; foreach (var p in paths) try { done.Add(!copy && Files.Owns(p) ? Files.Move(p, dir) : Files.Copy(p, dir)); } catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { bad = e; } return bad; });
        RefreshAll(); if (at is { } c) Put(done.Select(p => (System.IO.Path.GetFileName(p), c)).ToList());
        if (error != null) Fail(error); else if (copy) toast.IsVisible = false;
    }

    private async void OnDrop(object? sender, DragEventArgs e)
    {
        e.Handled = true; if (pinned) return; var list = e.DataTransfer.TryGetFiles()?.Select(f => f.TryGetLocalPath()).OfType<string>().ToList(); if (list is not { Count: > 0 }) return;
        var w = WindowAt(e.GetPosition(this)); if (w is not { Kind: Okno.Rodzaj.Trash }) await Into(w, list);
    }

    private (int X, int Y) CellAt(Point p) { var d = this.TranslatePoint(p, desk) ?? p; return (Math.Max(0, (int)(d.X / Kafel.W)), Math.Clamp((int)(d.Y / Kafel.H), 0, rows - 1)); }

    /// <summary>Ustawia wskazane ikony; zajęte pole zastępuje najbliższym wolnym.</summary>
    private void Put(List<(string Key, (int X, int Y) Want)> wanted)
    {
        wanted = wanted.Where(w => cells.ContainsKey(w.Key)).ToList(); if (wanted.Count == 0) return;
        var moving = wanted.Select(w => w.Key).ToHashSet(StringComparer.OrdinalIgnoreCase); var next = cells.Where(c => !moving.Contains(c.Key)).ToDictionary(c => c.Key, c => c.Value, StringComparer.OrdinalIgnoreCase);
        var taken = next.Values.ToHashSet(); taken.UnionWith(covered); int wide = Math.Max(cols, cells.Values.Max(c => c.X) + 1);
        foreach (var (key, want) in wanted)
        {
            (int, int)? best = null; int least = int.MaxValue;
            for (int x = 0; x < wide; x++) for (int y = 0; y < rows; y++) { int d = (x - want.X) * (x - want.X) + (y - want.Y) * (y - want.Y); if (d < least && !taken.Contains((x, y))) { best = (x, y); least = d; } }
            if (best is { } c) { taken.Add(c); next[key] = c; }
        }
        set.Layout.Settle(cols, rows, next, moving); set.Layout.Keep(cols, rows, next); set.Save(); Arrange();
    }

    // ───────── ramki ─────────
    private List<PulpitLayout.Area> areas = new(); private readonly List<Control> frames = new();
    private static Rect BoxOf(int x, int y, int w, int h) => new(x * Kafel.W + 2, y * Kafel.H + 2, w * Kafel.W - 4, h * Kafel.H - 2);

    private void DrawFrames()
    {
        foreach (var f in frames) desk.Children.Remove(f); frames.Clear();
        foreach (var a in areas)
        {
            var c = NoteColor(a.Frame.Color); var box = BoxOf(a.X, a.Y, a.W, a.H);
            var head = new Border { Background = Rys.B(c.Head), Height = 24, VerticalAlignment = VerticalAlignment.Top, Cursor = new Cursor(StandardCursorType.SizeAll), Child = new TextBlock { Text = a.Frame.Title, FontWeight = FontWeight.SemiBold, FontSize = 13, Foreground = Rys.B("#1c1917"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis } };
            var grip = new Border { Width = 16, Height = 16, Background = Rys.B(c.Head), CornerRadius = new CornerRadius(8, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Cursor = new Cursor(StandardCursorType.BottomRightCorner) };
            var plate = new Border { Width = box.Width, Height = box.Height, Background = Rys.Plate, BorderBrush = Rys.B(c.Head), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), ClipToBounds = true, ZIndex = 1, Child = new Panel { Children = { head } } };
            // uchwyt nad ikonami, żeby ostatnia go nie zasłoniła
            grip.ZIndex = 3; Canvas.SetLeft(grip, box.Right - 17); Canvas.SetTop(grip, box.Bottom - 17); Canvas.SetLeft(plate, box.X); Canvas.SetTop(plate, box.Y); desk.Children.Add(plate); desk.Children.Add(grip); frames.Add(plate); frames.Add(grip);
            Avalonia.Automation.AutomationProperties.SetName(plate, L.Pick("Ramka", "Frame") + ": " + a.Frame.Title);
            Pull(head, a, false); Pull(grip, a, true); head.DoubleTapped += (_, _) => RenameFrame(a.Frame); head.ContextRequested += (_, e) => { e.Handled = true; Menu(FrameMenu(a.Frame)).ShowAt(head, true); };
        }
    }

    private void Pull(Control handle, PulpitLayout.Area a, bool grow)
    {
        Point? start = null; Avalonia.Controls.Shapes.Rectangle? shade = null; (int X, int Y, int W, int H) to = (a.X, a.Y, a.W, a.H);
        void End() { start = null; if (shade != null) desk.Children.Remove(shade); shade = null; }
        handle.PointerPressed += (_, e) => { if (!e.GetCurrentPoint(handle).Properties.IsLeftButtonPressed) return; e.Handled = true; Activate(null); ClearMarks(); if (set.Locked) { LockedNote(); return; } start = e.GetPosition(desk); e.Pointer.Capture(handle); };
        handle.PointerMoved += (_, e) =>
        {
            if (start is not { } s) return; var p = e.GetPosition(desk); int dx = (int)Math.Round((p.X - s.X) / Kafel.W), dy = (int)Math.Round((p.Y - s.Y) / Kafel.H);
            to = grow ? (a.X, a.Y, Math.Clamp(a.W + dx, 1, cols - a.X), Math.Clamp(a.H + dy, 1, rows - a.Y)) : (Math.Clamp(a.X + dx, 0, cols - a.W), Math.Clamp(a.Y + dy, 0, rows - a.H), a.W, a.H);
            if (shade == null) desk.Children.Add(shade = new() { Stroke = Rys.Accent, StrokeThickness = 2, StrokeDashArray = new() { 4, 3 }, RadiusX = 10, RadiusY = 10, ZIndex = 9, IsHitTestVisible = false });
            var b = BoxOf(to.X, to.Y, to.W, to.H); Canvas.SetLeft(shade, b.X); Canvas.SetTop(shade, b.Y); shade.Width = b.Width; shade.Height = b.Height;
        };
        handle.PointerReleased += (_, e) =>
        {
            if (start == null) return; End(); e.Pointer.Capture(null); if (to == (a.X, a.Y, a.W, a.H)) return;
            if (set.Layout.ChangeFrame(a.Frame, cols, rows, to.X, to.Y, to.W, to.H, cells)) { set.Save(); Arrange(); } else Toast(L.Pick("W tym miejscu stoi już inna ramka.", "Another frame is already there."));
        };
    }

    /// <summary>Nowa ramka: pusta we wskazanym miejscu albo od razu z zaznaczonymi ikonami.</summary>
    private void NewFrame((int X, int Y) at, string[] icons)
    {
        int w = icons.Length == 0 ? 3 : Math.Min(Math.Min(4, cols), icons.Length), h = icons.Length == 0 ? 2 : (icons.Length + w - 1) / w;
        try { var f = set.Layout.AddFrame(L.Pick("Ramka", "Frame"), "niebieski", cols, rows, at.X, at.Y, w, h, icons); set.Save(); ClearMarks(); Arrange(); RenameFrame(f); }
        catch (IOException) { Toast(L.Pick("Nie ma miejsca na nową ramkę.", "There is no room for a new frame.")); }
    }

    private async void RenameFrame(PulpitLayout.Frame f) { if (await Input(L.Pick("Zmień nazwę", "Rename"), f.Title, true, false) is { } name) { f.Title = name; set.Save(); Arrange(); } }

    // ───────── schowek ─────────
    private HashSet<string> cut = new();
    // Avalonia 11 wysyła text/uri-list pustą (nie opróżnia bufora), więc adresy idą też w formatach menedżerów plików:
    // GNOME, Cinnamon i Xfce czytają pierwszy, KDE drugi; trzeci mówi KDE „wytnij”
    private static readonly DataFormat<byte[]> Gnome = DataFormat.CreateBytesPlatformFormat("x-special/gnome-copied-files"), KdeList = DataFormat.CreateBytesPlatformFormat("application/x-kde4-urilist"), KdeCut = DataFormat.CreateBytesPlatformFormat("application/x-kde-cutselection");

    private async void ToClipboard(bool cutting)
    {
        var paths = Marked().Where(t => t.Item.OnDisk).Select(t => t.Item.Path).ToList(); if (paths.Count == 0 || TopLevel.GetTopLevel(this) is not { Clipboard: { } board } top) return;
        try
        {
            var data = new DataTransfer(); var item = new DataTransferItem(); var list = paths.Select(p => new Uri(p).AbsoluteUri).ToList(); byte[] B(string s) => System.Text.Encoding.UTF8.GetBytes(s);
            item.Set(Gnome, B((cutting ? "cut" : "copy") + "\n" + string.Join('\n', list))); item.Set(KdeList, B(string.Concat(list.Select(l => l + "\r\n")))); item.Set(KdeCut, B(cutting ? "1" : "0")); data.Add(item);
            foreach (var p in paths) if ((Directory.Exists(p) ? await top.StorageProvider.TryGetFolderFromPathAsync(p) : (IStorageItem?)await top.StorageProvider.TryGetFileFromPathAsync(p)) is { } file) data.Add(DataTransferItem.CreateFile(file));
            await board.SetDataAsync(data); cut = cutting ? paths.ToHashSet() : new();
        }
        catch (Exception e) { Console.Error.WriteLine(e.Message); Toast(L.Pick("Schowek jest zajęty przez inny program.", "The clipboard is in use by another program.")); }
    }

    private async void Paste((int X, int Y)? at)
    {
        var w = active; if (w is { Kind: Okno.Rodzaj.Trash } || TopLevel.GetTopLevel(this)?.Clipboard is not { } board) return; List<string> paths;
        try
        {
            paths = (await board.TryGetFilesAsync())?.Select(f => f.TryGetLocalPath()).OfType<string>().ToList() ?? new();
            if (paths.Count == 0 && await board.TryGetValueAsync(Gnome) is { } bytes) paths = System.Text.Encoding.UTF8.GetString(bytes).Split('\n').Select(l => Uri.TryCreate(l.Trim('\r', '\0', ' '), UriKind.Absolute, out var u) && u.IsFile ? u.LocalPath : "").ToList();
        }
        catch (Exception e) { Console.Error.WriteLine(e.Message); return; }
        paths = paths.Where(p => File.Exists(p) || Directory.Exists(p)).ToList(); if (paths.Count == 0) return;
        bool move = cut.Count > 0 && cut.SetEquals(paths); cut = new();
        if (w is { Kind: Okno.Rodzaj.Vault }) { if (Vaults.Get(w.Dir) is { } v) await Vaults.AddAsync(v, w.Node, paths); return; }
        await Send(paths, w?.Dir ?? Files.Root, !move, at);
    }

    // ───────── klawiatura ─────────
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e); if (e.Handled || pinned || e.Source is TextBox && e.Key is not (Key.F11 or Key.Escape)) return;
        if (e.Source is TextBox && e.Key == Key.Escape && !finder.IsVisible) { e.Handled = true; Focus(); return; } // z karteczki, a nie z pełnego ekranu
        bool ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control); var marked = Marked(); var one = marked.FirstOrDefault(); e.Handled = true;
        switch (e.Key)
        {
            case Key.Escape when finder.IsVisible: CloseFinder(); break;
            case Key.Escape when active != null: Close(active); break;
            case Key.Escape when host.FullScreen: host.ToggleFullScreen(); break;
            case Key.F when ctrl: OpenFinder(""); break;
            case Key.F11: host.ToggleFullScreen(); break;
            case Key.F5: RefreshAll(); break;
            case Key.A when ctrl: foreach (var t in In(active)) t.On = true; break;
            case Key.C when ctrl: ToClipboard(false); break;
            case Key.X when ctrl: ToClipboard(true); break;
            case Key.V when ctrl: Paste(null); break;
            case Key.Enter: foreach (var t in marked) Open(t.Item, t.Home); break;
            case Key.F2 when marked.Count == 1: Rename(one!); break;
            case Key.Delete when one != null: Delete(marked); break;
            case Key.Back when active != null: Up(active); break;
            case Key.Left or Key.Right or Key.Up or Key.Down: Step(one, e.Key); break;
            default: e.Handled = false; break;
        }
    }

    // pisanie na Pulpicie od razu szuka
    protected override void OnTextInput(TextInputEventArgs e)
    {
        base.OnTextInput(e); if (e.Handled || pinned || e.Source is TextBox || string.IsNullOrWhiteSpace(e.Text) || char.IsControl(e.Text[0])) return;
        e.Handled = true; OpenFinder(e.Text);
    }

    /// <summary>Strzałki przechodzą na najbliższą ikonę w tę stronę.</summary>
    private void Step(Kafel? now, Key key)
    {
        var all = In(active).ToList(); if (all.Count == 0) return; Point At(Kafel t) => t.TranslatePoint(default, this) ?? default;
        if (now == null) { ClearMarks(); all.MinBy(t => At(t).X * 3 + At(t).Y)!.On = true; return; }
        var a = At(now); var (dx, dy) = key switch { Key.Left => (-1, 0), Key.Right => (1, 0), Key.Up => (0, -1), _ => (0, 1) };
        var best = all.Where(t => t != now).Select(t => (t, d: At(t) - a)).Where(p => p.d.X * dx + p.d.Y * dy > 20).OrderBy(p => Math.Abs(p.d.X * dx + p.d.Y * dy) + 3 * Math.Abs(p.d.X * dy + p.d.Y * dx)).Select(p => p.t).FirstOrDefault();
        if (best != null) { ClearMarks(); best.On = true; best.BringIntoView(); }
    }
}
