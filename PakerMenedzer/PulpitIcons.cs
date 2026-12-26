using System.Collections.Specialized;
using System.Drawing.Drawing2D;
using Paker.Desktop;

namespace PakerMenedzer;

/// <summary>Powierzchnia z ikonami: pulpit, zawartość folderu albo kosz. Zaznaczanie, przeciąganie, klawiatura i zmiana nazwy.</summary>
internal sealed class PulpitIcons : Control
{
    public enum Place { Desktop, Folder, Trash }

    private sealed class Item
    {
        public string Key = "", Title = "";
        public PulpitStore.Entry? Entry; public PulpitStore.Trashed? Trashed;
        public Rectangle Box; public Point Cell;
        public string? AppId => Entry?.AppId ?? Trashed?.AppId;
        public bool IsFolder => Entry?.IsFolder ?? Trashed?.IsFolder ?? false;
        public bool IsSystem => Entry == null && Trashed == null;
        public string? Path => Entry?.Path ?? Trashed?.DataPath;
    }

    // przeciąganie i wycinanie dotyczą całego pulpitu, nie jednej powierzchni
    private static (PulpitIcons From, List<Item> Items, Point Start)? drag;
    private static HashSet<string> cut = new(StringComparer.OrdinalIgnoreCase);
    private const string InnerFormat = "Paker.Pulpit";

    private readonly PulpitView view;
    private readonly Place place;
    private readonly VScrollBar scroll = new() { Dock = DockStyle.Right, Visible = false };
    private readonly HashSet<string> selected = new(StringComparer.OrdinalIgnoreCase);
    private List<Item> items = new();
    private Item? focused, pressed, over;
    private Point down;
    private bool collapseOnUp, laying;
    private Rectangle? band;
    private TextBox? renaming;
    private Bitmap? wallpaper;
    private int cols = 1, rows = 1; private (int Cols, int Rows) size;
    private readonly System.Windows.Forms.Timer settle = new() { Interval = 1000 };

    public string Dir { get; private set; }
    public bool Renaming => renaming != null;
    public event Action? Navigated;

    public PulpitIcons(PulpitView view, Place place, string dir)
    {
        this.view = view; this.place = place; Dir = dir;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true; AllowDrop = place != Place.Trash; BackColor = MainForm.Surface; ForeColor = MainForm.Ink; Dock = DockStyle.Fill;
        AccessibleRole = AccessibleRole.List;
        Controls.Add(scroll);
        settle.Tick += (_, _) => Settle();
        scroll.ValueChanged += (_, _) => { EndRename(true); Arrange(); Invalidate(); };
        Reload();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { if (settle.Enabled) Settle(); settle.Dispose(); wallpaper?.Dispose(); }
        base.Dispose(disposing);
    }

    private int S(int v) => LogicalToDeviceUnits(v);
    private Size Cell => new(S(104), S(104));

    // ───────── zawartość ─────────
    public void Go(string dir) { Dir = dir; selected.Clear(); focused = null; if (scroll.Visible) scroll.Value = 0; Reload(); Navigated?.Invoke(); }

    public void Reload()
    {
        if (renaming != null) return; // odświeżenie przyjdzie po zapisaniu nazwy
        var next = new List<Item>();
        if (place == Place.Desktop)
            foreach (var (id, title) in PulpitView.SystemIcons) next.Add(new Item { Key = id, Title = title });
        try
        {
            if (place == Place.Trash) foreach (var t in view.Store.TrashItems()) next.Add(new Item { Key = t.Id, Title = TitleOf(t.Name, t.AppId), Trashed = t });
            else foreach (var e in view.Store.List(Dir)) next.Add(new Item { Key = e.Name, Title = TitleOf(e.Name, e.AppId), Entry = e });
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            if (place == Place.Folder && !Same(Dir, view.Store.Root)) { Go(view.Store.Root); return; } // folder przeniesiono albo usunięto
        }
        items = next;
        selected.RemoveWhere(k => !items.Any(i => Same(i.Key, k)));
        focused = items.FirstOrDefault(i => focused != null && Same(i.Key, focused.Key));
        Arrange(); Invalidate();
    }

    private string TitleOf(string file, string? app) => app == null ? file : view.Host.Apps.FirstOrDefault(a => a.Id == app)?.Title ?? app;
    private static bool Same(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);
    private IEnumerable<Item> Picked => items.Where(i => selected.Contains(i.Key));

    public void NewWallpaper() { wallpaper?.Dispose(); wallpaper = null; Invalidate(); }

    // ───────── układ ─────────
    protected override void OnResize(EventArgs e) { base.OnResize(e); if (place == Place.Desktop) { wallpaper?.Dispose(); wallpaper = null; } EndRename(true); Arrange(); }

    private void Arrange()
    {
        if (laying || Width < 2 || Height < 2) return;
        laying = true;
        try
        {
            var cell = Cell; int edge = S(10);
            int visible = Math.Max(1, (Height - edge) / cell.Height);
            cols = Math.Max(1, (Width - edge) / cell.Width);
            int wide = cols;
            bool need = items.Count > cols * visible;
            if (need) cols = Math.Max(1, (Width - edge - scroll.Width) / cell.Width);
            rows = Math.Max(visible, (items.Count + cols - 1) / cols);
            if (need)
            {
                int extra = rows * cell.Height + edge * 2 - Height;
                scroll.LargeChange = Math.Max(1, Height); scroll.SmallChange = S(40);
                scroll.Maximum = Math.Max(0, extra + scroll.LargeChange - 1);
                if (scroll.Value > extra) scroll.Value = Math.Max(0, extra);
            }
            else if (scroll.Value != 0) scroll.Value = 0;
            scroll.Visible = need;

            if (place == Place.Desktop)
            {
                size = (wide, visible);
                var cells = view.Settings.Layout.Place(items.Select(i => i.Key).ToList(), wide, visible, cols, rows);
                foreach (var item in items) item.Cell = new Point(cells[item.Key].X, cells[item.Key].Y);
                settle.Stop(); settle.Start();
            }
            else for (int n = 0; n < items.Count; n++) items[n].Cell = new Point(n % cols, n / cols);
            foreach (var item in items) item.Box = new Rectangle(edge + item.Cell.X * cell.Width, edge + item.Cell.Y * cell.Height - (need ? scroll.Value : 0), cell.Width - S(6), cell.Height - S(4));
        }
        finally { laying = false; }
    }

    private Point CellAt(Point p) => new(Math.Clamp((p.X - S(10)) / Cell.Width, 0, cols - 1), Math.Clamp((p.Y - S(10) + (scroll.Visible ? scroll.Value : 0)) / Cell.Height, 0, rows - 1));

    /// <summary>Układ jest zapamiętywany chwilę po ostatniej zmianie, osobno dla każdego rozmiaru pulpitu.</summary>
    private void Settle()
    {
        settle.Stop();
        if (place != Place.Desktop || items.Count == 0 || size.Cols == 0) return;
        if (view.Settings.Layout.Keep(size.Cols, size.Rows, items.ToDictionary(i => i.Key, i => (i.Cell.X, i.Cell.Y), StringComparer.OrdinalIgnoreCase))) view.Settings.Save();
    }

    /// <summary>Ustawia wskazane ikony; zajęte pole zastępuje najbliższym wolnym.</summary>
    private void Put(List<(string Key, Point Want)> wanted)
    {
        var moving = wanted.Select(w => w.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var cells = items.Where(i => !moving.Contains(i.Key)).ToDictionary(i => i.Key, i => (i.Cell.X, i.Cell.Y), StringComparer.OrdinalIgnoreCase);
        var taken = cells.Values.ToHashSet();
        foreach (var (key, want) in wanted)
        {
            (int X, int Y)? best = null; int distance = int.MaxValue;
            for (int x = 0; x < cols; x++)
                for (int y = 0; y < rows; y++)
                {
                    int d = (x - want.X) * (x - want.X) + (y - want.Y) * (y - want.Y);
                    if (d < distance && !taken.Contains((x, y))) { best = (x, y); distance = d; }
                }
            if (best is { } cell) { taken.Add(cell); cells[key] = cell; }
        }
        if (view.Settings.Layout.Keep(size.Cols, size.Rows, cells)) view.Settings.Save();
    }

    private void PutPaths(IEnumerable<string> paths, Point at)
    {
        if (place == Place.Desktop) Put(paths.Select(p => (Path.GetFileName(p), CellAt(at))).ToList());
    }

    // ───────── rysowanie ─────────
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        if (place == Place.Desktop)
        {
            wallpaper ??= PulpitArt.Wallpaper(view.Settings.Wallpaper, view.OwnWallpaper, ClientSize);
            g.DrawImageUnscaled(wallpaper, 0, 0);
        }
        else g.Clear(BackColor);
        g.TextRenderingHint = place == Place.Desktop ? System.Drawing.Text.TextRenderingHint.AntiAliasGridFit : System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        using var format = new StringFormat(StringFormatFlags.LineLimit) { Alignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
        using var light = new SolidBrush(Color.White); using var shade = new SolidBrush(Color.FromArgb(190, 0, 0, 0)); using var ink = new SolidBrush(ForeColor);
        foreach (var item in items)
        {
            if (!item.Box.IntersectsWith(e.ClipRectangle)) continue;
            bool on = selected.Contains(item.Key);
            if (on || item == over)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using var path = PulpitArt.Box(item.Box, S(8));
                using var fill = new SolidBrush(Color.FromArgb(item == over ? 130 : 85, MainForm.Accent)); using var pen = new Pen(MainForm.Accent, S(1));
                g.FillPath(fill, path); g.DrawPath(pen, path);
            }
            int size = S(48);
            var at = new Rectangle(item.Box.X + (item.Box.Width - size) / 2, item.Box.Y + S(6), size, size);
            DrawIcon(g, item, at);
            if (item.Entry != null && cut.Contains(item.Entry.Path)) { using var veil = new SolidBrush(Color.FromArgb(120, BackColor)); g.FillRectangle(veil, at); }
            var label = new RectangleF(item.Box.X + S(1), at.Bottom + S(4), item.Box.Width - S(2), item.Box.Bottom - at.Bottom - S(4));
            if (place == Place.Desktop)
            {
                // cień z czterech stron: podpis czytelny na każdej tapecie
                foreach (var (dx, dy) in new[] { (1, 1), (-1, 1), (1, -1), (-1, -1) }) g.DrawString(item.Title, Font, shade, new RectangleF(label.X + dx, label.Y + dy, label.Width, label.Height), format);
                g.DrawString(item.Title, Font, light, label, format);
            }
            else g.DrawString(item.Title, Font, ink, label, format);
            if (item == focused && Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, item.Box);
        }
        if (items.Count == 0)
            TextRenderer.DrawText(g, place == Place.Trash ? L.Pick("Kosz jest pusty.", "The trash is empty.") : L.Pick("Folder jest pusty.", "This folder is empty."), Font, ClientRectangle, MainForm.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        if (band is { } b)
        {
            using var fill = new SolidBrush(Color.FromArgb(60, MainForm.Accent)); using var pen = new Pen(MainForm.Accent);
            g.FillRectangle(fill, b); g.DrawRectangle(pen, b);
        }
    }

    private void DrawIcon(Graphics g, Item item, Rectangle at)
    {
        if (item.IsSystem) { PulpitArt.SystemIcon(g, at, item.Key, view.TrashFull); return; }
        if (item.AppId is { } id)
        {
            var app = view.Host.Apps.FirstOrDefault(a => a.Id == id);
            if (app?.Icon != null) PulpitArt.Picture(g, at, app.Icon); else PulpitArt.FileIcon(g, at, ".app");
            if (app is { Ready: false }) PulpitArt.DownloadMark(g, at);
            return;
        }
        if (item.IsFolder) { PulpitArt.Folder(g, at); return; }
        if (item.Path != null && view.Thumbnail(item.Path) is { } picture) { PulpitArt.Picture(g, at, picture); return; }
        PulpitArt.FileIcon(g, at, Path.GetExtension(item.Title));
    }

    // ───────── mysz ─────────
    private Item? At(Point p) => items.LastOrDefault(i => i.Box.Contains(p));

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        view.CloseSearch(); EndRename(true); Focus();
        down = e.Location; pressed = null; collapseOnUp = false;
        var item = At(e.Location);
        bool ctrl = (ModifierKeys & Keys.Control) != 0;
        if (item == null)
        {
            if (!ctrl) selected.Clear();
            focused = null;
            if (e.Button == MouseButtons.Left) band = new Rectangle(e.Location, Size.Empty);
        }
        else
        {
            focused = item;
            if (ctrl && e.Button == MouseButtons.Left) { if (!selected.Remove(item.Key)) selected.Add(item.Key); }
            else if (!selected.Contains(item.Key)) { selected.Clear(); selected.Add(item.Key); }
            else collapseOnUp = e.Button == MouseButtons.Left;
            if (e.Button == MouseButtons.Left && selected.Contains(item.Key)) pressed = item;
        }
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (e.Button != MouseButtons.Left) return;
        if (band != null)
        {
            band = Rectangle.FromLTRB(Math.Min(down.X, e.X), Math.Min(down.Y, e.Y), Math.Max(down.X, e.X), Math.Max(down.Y, e.Y));
            if ((ModifierKeys & Keys.Control) == 0) selected.Clear();
            foreach (var i in items.Where(i => i.Box.IntersectsWith(band.Value))) selected.Add(i.Key);
            Invalidate();
        }
        else if (pressed != null && place != Place.Trash && (Math.Abs(e.X - down.X) > SystemInformation.DragSize.Width || Math.Abs(e.Y - down.Y) > SystemInformation.DragSize.Height)) StartDrag();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        band = null; pressed = null;
        if (collapseOnUp && focused != null) { selected.Clear(); selected.Add(focused.Key); }
        collapseOnUp = false; Invalidate();
        if (e.Button == MouseButtons.Right) ShowMenu(e.Location);
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (e.Button == MouseButtons.Left && At(e.Location) is { } item) { pressed = null; Open(item); }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (scroll.Visible) scroll.Value = Math.Clamp(scroll.Value - Math.Sign(e.Delta) * S(80), 0, Math.Max(0, scroll.Maximum - scroll.LargeChange + 1));
    }

    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    // ───────── przeciąganie ─────────
    private void StartDrag()
    {
        var picked = Picked.ToList();
        pressed = null; collapseOnUp = false;
        if (picked.Count == 0) return;
        var data = new DataObject(InnerFormat, "1");
        var paths = picked.Where(i => i.Entry != null).Select(i => i.Entry!.Path).ToArray();
        if (paths.Length > 0) data.SetData(DataFormats.FileDrop, paths);
        drag = (this, picked, down);
        try { DoDragDrop(data, DragDropEffects.Copy | DragDropEffects.Move); }
        finally { drag = null; over = null; Invalidate(); view.RefreshSoon(); }
    }

    private static string[] Paths(IDataObject? data) =>
        drag is { } d ? d.Items.Where(i => i.Entry != null).Select(i => i.Entry!.Path).ToArray() : data?.GetData(DataFormats.FileDrop) as string[] ?? Array.Empty<string>();

    private (Item? Target, DragDropEffects Effect) Plan(DragEventArgs e)
    {
        var paths = Paths(e.Data);
        bool inner = drag != null, ctrl = (e.KeyState & 8) != 0;
        var hit = At(PointToClient(new Point(e.X, e.Y)));
        if (inner && drag!.Value.From == this && hit != null && drag.Value.Items.Any(i => Same(i.Key, hit.Key))) hit = null;
        if (hit?.Key == ":kosz") return paths.Length > 0 && inner ? (hit, DragDropEffects.Move) : (null, DragDropEffects.None);
        if (paths.Length == 1 && hit?.AppId != null && PulpitStore.AppIdOf(paths[0]) == null && File.Exists(paths[0])) return (hit, DragDropEffects.Copy);
        if (hit is { IsFolder: true } && paths.Length > 0) return (hit, inner && !ctrl ? DragDropEffects.Move : DragDropEffects.Copy);
        if (inner && drag!.Value.From == this) return (null, paths.Length > 0 && ctrl ? DragDropEffects.Copy : place == Place.Desktop ? DragDropEffects.Move : DragDropEffects.None);
        return (null, paths.Length == 0 ? DragDropEffects.None : inner && !ctrl ? DragDropEffects.Move : DragDropEffects.Copy);
    }

    protected override void OnDragOver(DragEventArgs e)
    {
        base.OnDragOver(e);
        var (target, effect) = Plan(e);
        e.Effect = effect & e.AllowedEffect;
        if (target != over) { over = target; Invalidate(); }
    }

    protected override void OnDragLeave(EventArgs e) { base.OnDragLeave(e); over = null; Invalidate(); }

    protected override async void OnDragDrop(DragEventArgs e)
    {
        base.OnDragDrop(e);
        var (target, effect) = Plan(e);
        effect &= e.AllowedEffect;
        over = null; Invalidate();
        if (effect == DragDropEffects.None) return;
        var at = PointToClient(new Point(e.X, e.Y)); var paths = Paths(e.Data);
        // plik z pulpitu upuszczony na pulpicie to samo ustawienie ikon
        if (target == null && drag is { } d && d.From == this && effect == DragDropEffects.Move)
        {
            if (view.Settings.Locked) { view.Host.Say(L.Pick("Ikony są zablokowane. Odblokujesz je w menu pod prawym przyciskiem.", "Icons are locked. Unlock them in the right-click menu.")); return; }
            var from = CellAt(d.Start); var to = CellAt(at);
            Put(d.Items.Select(i => (i.Key, new Point(i.Cell.X + to.X - from.X, i.Cell.Y + to.Y - from.Y))).ToList());
            Arrange(); Invalidate(); return;
        }
        if (target?.Key == ":kosz") { e.Effect = DragDropEffects.None; view.ToTrash(paths); return; }
        // pliki przenosimy sami, więc program źródłowy (np. Eksplorator) nie może ich usunąć po swojej stronie
        e.Effect = effect == DragDropEffects.Move ? DragDropEffects.None : DragDropEffects.Copy;
        if (target?.AppId is { } app) { view.Host.OpenApp(app, paths[0]); return; }
        await Transfer(paths, target?.Entry?.Path ?? Dir, effect == DragDropEffects.Move, target == null ? at : null);
    }

    private async Task Transfer(string[] paths, string dir, bool move, Point? at)
    {
        var done = await view.Transfer(paths, dir, move);
        if (IsDisposed) return;
        if (at is { } p) PutPaths(done, p);
        Reload();
        if (Same(dir, Dir)) { selected.Clear(); foreach (var path in done) selected.Add(Path.GetFileName(path)); Invalidate(); }
    }

    // ───────── klawiatura ─────────
    protected override bool IsInputKey(Keys key) => (key & Keys.KeyCode) is Keys.Up or Keys.Down or Keys.Left or Keys.Right or Keys.Enter || base.IsInputKey(key);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        e.Handled = true;
        if (e.Control)
        {
            if (e.KeyCode == Keys.A) { foreach (var i in items) selected.Add(i.Key); Invalidate(); }
            else if (e.KeyCode == Keys.C) ToClipboard(false);
            else if (e.KeyCode == Keys.X) ToClipboard(true);
            else if (e.KeyCode == Keys.V) Paste(null);
            else e.Handled = false;
            return;
        }
        switch (e.KeyCode)
        {
            case Keys.Enter: foreach (var i in Picked.ToList()) Open(i); break;
            case Keys.Delete: if (place == Place.Trash) Purge(); else view.ToTrash(Picked.Where(i => i.Entry != null).Select(i => i.Entry!.Path).ToArray()); break;
            case Keys.F2: if (Picked.Take(2).ToList() is { Count: 1 } one) Rename(one[0]); break;
            case Keys.F5: view.RefreshAll(); break;
            case Keys.Back: Up(); break;
            case Keys.Apps: ShowMenu(focused != null ? new Point(focused.Box.X + S(40), focused.Box.Y + S(40)) : new Point(S(40), S(40))); break;
            case Keys.Up: Step(0, -1); break;
            case Keys.Down: Step(0, 1); break;
            case Keys.Left: Step(-1, 0); break;
            case Keys.Right: Step(1, 0); break;
            default: e.Handled = false; break;
        }
    }

    // pisanie na pulpicie od razu szuka
    protected override void OnKeyPress(KeyPressEventArgs e)
    {
        base.OnKeyPress(e);
        if (e.Handled || char.IsControl(e.KeyChar) || e.KeyChar == ' ') return;
        e.Handled = true; view.OpenSearch(e.KeyChar.ToString());
    }

    public void SelectName(string name)
    {
        if (items.FirstOrDefault(i => Same(i.Key, name)) is not { } item) return;
        selected.Clear(); selected.Add(item.Key); focused = item; Focus(); Invalidate();
    }

    private void Step(int dx, int dy)
    {
        var next = focused == null ? items.OrderBy(i => i.Cell.X + i.Cell.Y).FirstOrDefault()
            : items.Where(i => dx != 0 ? Math.Sign(i.Cell.X - focused.Cell.X) == dx : Math.Sign(i.Cell.Y - focused.Cell.Y) == dy)
                .OrderBy(i => dx != 0 ? Math.Abs(i.Cell.X - focused.Cell.X) + 4 * Math.Abs(i.Cell.Y - focused.Cell.Y) : Math.Abs(i.Cell.Y - focused.Cell.Y) + 4 * Math.Abs(i.Cell.X - focused.Cell.X)).FirstOrDefault();
        if (next == null) return;
        focused = next; selected.Clear(); selected.Add(next.Key);
        if (scroll.Visible && (next.Box.Top < 0 || next.Box.Bottom > Height))
            scroll.Value = Math.Clamp(scroll.Value + (next.Box.Top < 0 ? next.Box.Top - S(10) : next.Box.Bottom - Height + S(10)), 0, Math.Max(0, scroll.Maximum - scroll.LargeChange + 1));
        Invalidate();
    }

    public bool CanUp => place == Place.Folder && !Same(Dir, view.Store.Root);
    public void Up() { if (CanUp) Go(Path.GetDirectoryName(Dir)!); }

    // ───────── polecenia ─────────
    private void Open(Item item)
    {
        if (item.IsSystem) { view.OpenSystem(item.Key); return; }
        if (item.Trashed != null) { view.Host.Say(L.Pick("Najpierw przywróć ten element z kosza.", "Restore this item from the trash first.")); return; }
        if (item.AppId is { } app) { view.Host.OpenApp(app, null); return; }
        if (item.IsFolder) { if (place == Place.Folder) Go(item.Entry!.Path); else view.OpenFolder(item.Entry!.Path); return; }
        view.OpenFile(item.Entry!.Path, false);
    }

    private void ToClipboard(bool cutting)
    {
        var paths = Picked.Where(i => i.Entry != null).Select(i => i.Entry!.Path).ToArray();
        if (paths.Length == 0) return;
        try
        {
            var list = new StringCollection(); list.AddRange(paths);
            var data = new DataObject(); data.SetFileDropList(list);
            // „przenieś” albo „kopiuj” także dla Eksploratora
            data.SetData("Preferred DropEffect", new MemoryStream(new byte[] { (byte)(cutting ? 2 : 5), 0, 0, 0 }));
            Clipboard.SetDataObject(data, true, 10, 50);
            cut = new(cutting ? paths : Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        }
        catch (System.Runtime.InteropServices.ExternalException) { view.Host.Say(L.Pick("Schowek jest zajęty przez inny program.", "The clipboard is in use by another program.")); }
        view.InvalidateIcons();
    }

    private static string[]? FromClipboard()
    {
        // schowek bywa przez chwilę zajęty przez inny program
        for (int i = 0; ; i++)
            try { return Clipboard.ContainsFileDropList() ? Clipboard.GetFileDropList().Cast<string>().ToArray() : Array.Empty<string>(); }
            catch (System.Runtime.InteropServices.ExternalException) { if (i >= 5) return null; Thread.Sleep(50); }
    }

    private async void Paste(Point? at)
    {
        var paths = FromClipboard();
        if (paths == null) { view.Host.Say(L.Pick("Schowek jest zajęty przez inny program.", "The clipboard is in use by another program.")); return; }
        if (paths.Length == 0 || place == Place.Trash) return;
        bool move = cut.Count > 0 && cut.SetEquals(paths);
        cut = new(StringComparer.OrdinalIgnoreCase);
        await Transfer(paths, Dir, move, at);
    }

    private void Create(Func<string> make, Point at)
    {
        try
        {
            var path = make();
            PutPaths(new[] { path }, at); Reload(); view.RefreshSoon();
            if (items.FirstOrDefault(i => Same(i.Key, Path.GetFileName(path))) is { } item)
            {
                selected.Clear(); selected.Add(item.Key); focused = item; Invalidate();
                if (item.AppId == null) Rename(item);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { view.Fail(e); }
    }

    private void Rename(Item item)
    {
        if (item.Entry == null || item.AppId != null) return;
        EndRename(false);
        var box = new TextBox { Text = item.Entry.Name, Tag = item, TextAlign = HorizontalAlignment.Center, BorderStyle = BorderStyle.FixedSingle, BackColor = MainForm.Surface, ForeColor = MainForm.Ink, MaxLength = 200,
            AccessibleName = L.Pick("Zmień nazwę", "Rename") };
        box.SetBounds(item.Box.X - S(12), item.Box.Y + S(56), item.Box.Width + S(24), box.Height);
        renaming = box; Controls.Add(box); box.BringToFront(); box.Focus();
        box.Select(0, item.IsFolder ? box.TextLength : Path.GetFileNameWithoutExtension(item.Entry.Name).Length);
        box.KeyDown += (_, e) => { if (e.KeyCode is Keys.Enter or Keys.Escape) { e.SuppressKeyPress = true; EndRename(e.KeyCode == Keys.Enter); Focus(); } };
        box.LostFocus += (_, _) => { if (renaming == box) EndRename(true); };
    }

    private void EndRename(bool save)
    {
        if (renaming is not { } box) return;
        renaming = null; // najpierw, bo usunięcie pola wywoła LostFocus
        var item = (Item)box.Tag!; var name = box.Text.Trim();
        Controls.Remove(box);
        if (IsHandleCreated) BeginInvoke(new Action(box.Dispose)); else box.Dispose();
        if (save && name != item.Entry!.Name)
        {
            if (!PulpitStore.ValidName(name)) view.Host.Say(L.Pick("Tej nazwy nie można użyć. Usuń z niej znaki \\ / : * ? \" < > |", "This name can’t be used. Remove the characters \\ / : * ? \" < > |"));
            else try
            {
                var path = view.Store.Rename(item.Entry.Path, name);
                if (place == Place.Desktop) view.Settings.Layout.Rename(item.Key, Path.GetFileName(path));
                view.Settings.Save(); selected.Clear(); selected.Add(Path.GetFileName(path));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { view.Fail(e); }
        }
        Reload(); view.RefreshSoon(); // od razu, żeby zaznaczenie wskazywało plik pod nową nazwą
    }

    private void Purge()
    {
        var picked = Picked.Where(i => i.Trashed != null).ToList();
        if (picked.Count == 0 || !view.Ask(L.Pick("Usunąć na zawsze zaznaczone elementy ({0})? Tego nie da się cofnąć.", "Permanently delete the selected items ({0})? This can’t be undone."), picked.Count)) return;
        view.Try(picked.Select(i => (Action)(() => view.Store.Purge(i.Trashed!.Id))));
    }

    private void ShowMenu(Point at)
    {
        var menu = new PulpitMenu(this); var picked = Picked.ToList(); var one = picked.Count == 1 ? picked[0] : null;
        if (place == Place.Trash)
        {
            if (picked.Count > 0)
            {
                menu.Add(L.Pick("Przywróć", "Restore"), () => view.Try(picked.Select(i => (Action)(() => view.Store.Restore(i.Trashed!)))));
                menu.Add(L.Pick("Usuń na zawsze", "Delete permanently"), Purge);
                menu.Line();
            }
            menu.Add(L.Pick("Opróżnij kosz", "Empty trash"), view.EmptyTrash, items.Count > 0);
        }
        else if (picked.Count == 0) SurfaceMenu(menu, at);
        else
        {
            var app = one?.AppId is { } id ? view.Host.Apps.FirstOrDefault(a => a.Id == id) : null;
            menu.Add(app is { Ready: false } ? L.S("install") : L.Pick("Otwórz", "Open"), () => { foreach (var i in picked) Open(i); }).Font = new Font(menu.Font, FontStyle.Bold);
            if (one is { Entry: not null, AppId: null, IsFolder: false } && view.Host.OpenerFor(Path.GetExtension(one.Entry.Name)) != null)
                menu.Add(L.Pick("Otwórz w domyślnym programie Windows", "Open in the default Windows program"), () => view.OpenFile(one.Entry.Path, true));
            if (one is { IsSystem: true, Key: ":dysk" } && !view.Cloud.Connected) menu.Add(L.Pick("Połącz z Dyskiem Google…", "Connect to Google Drive…"), () => view.CloudMenu(this, at, ToolStripDropDownDirection.BelowRight));
            if (one?.Key == ":kosz") menu.Add(L.Pick("Opróżnij kosz", "Empty trash"), view.EmptyTrash, view.TrashFull);
            if (picked.Any(i => i.Entry != null))
            {
                menu.Line();
                menu.Add(L.Pick("Wytnij", "Cut"), () => ToClipboard(true)); menu.Add(L.Pick("Kopiuj", "Copy"), () => ToClipboard(false));
                menu.Line();
                if (one is { Entry: not null, AppId: null }) menu.Add(L.Pick("Zmień nazwę", "Rename"), () => Rename(one));
                menu.Add(L.Pick("Przenieś do kosza", "Move to trash"), () => view.ToTrash(picked.Where(i => i.Entry != null).Select(i => i.Entry!.Path).ToArray()));
            }
        }
        menu.Show(this, at);
    }

    private void SurfaceMenu(PulpitMenu menu, Point at)
    {
        var fresh = menu.Sub(L.Pick("Nowy", "New"));
        menu.Add(fresh, L.Pick("Folder", "Folder"), () => Create(() => view.Store.NewFolder(Dir, L.Pick("Nowy folder", "New folder")), at));
        foreach (var (kind, title) in new[] {
            (PulpitStore.DocKind.Document, L.Pick("Dokument", "Document")), (PulpitStore.DocKind.Sheet, L.Pick("Arkusz", "Spreadsheet")),
            (PulpitStore.DocKind.Slides, L.Pick("Prezentacja", "Presentation")), (PulpitStore.DocKind.Text, L.Pick("Plik tekstowy", "Text file")) })
            menu.Add(fresh, title, () => Create(() => view.Store.NewDocument(Dir, title, kind), at));
        var programs = menu.Sub(L.Pick("Dodaj skrót do programu", "Add a program shortcut"));
        foreach (var group in view.Host.Apps.GroupBy(a => a.Category))
        {
            var sub = menu.Sub(group.Key, programs);
            foreach (var app in group) menu.Add(sub, app.Title, () => Create(() => view.Store.AddShortcut(Dir, app.Id), at), true, app.Icon);
        }
        menu.Add(L.Pick("Wklej", "Paste"), () => Paste(at), FromClipboard() is not { Length: 0 });
        menu.Line();
        if (place == Place.Desktop)
        {
            var layout = menu.Sub(L.Pick("Układ ikon", "Icon layout"));
            menu.Add(layout, L.Pick("Zablokuj ikony", "Lock icons"), () => { view.Settings.Locked = !view.Settings.Locked; view.Settings.Save(); }).Checked = view.Settings.Locked;
            menu.Add(layout, L.Pick("Zapisz ten układ", "Save this layout"), () => { Settle(); view.Settings.SavedLayout = view.Settings.Layout.Copy(); view.Settings.SavedAt = DateTime.Now; view.Settings.Save(); view.Host.Say(L.Pick("Układ ikon zapisany.", "Icon layout saved.")); });
            menu.Add(layout, L.Pick("Przywróć zapisany układ", "Restore saved layout") + (view.Settings.SavedAt is { } when && view.Settings.SavedLayout != null ? " (" + when.ToString("g") + ")" : ""),
                () => { settle.Stop(); view.Settings.Layout = view.Settings.SavedLayout!.Copy(); view.Settings.Save(); Reload(); }, view.Settings.SavedLayout != null && !view.Settings.Locked);
            menu.Add(layout, L.Pick("Uporządkuj ikony", "Tidy up icons"), () => { settle.Stop(); view.Settings.Layout.Reset(size.Cols, size.Rows); Reload(); }, !view.Settings.Locked);
            var walls = menu.Sub(L.Pick("Tapeta", "Wallpaper"));
            foreach (var (id, title) in new[] { ("noc", L.Pick("Noc", "Night")), ("swit", L.Pick("Świt", "Dawn")), ("las", L.Pick("Las", "Forest")), ("jasna", L.Pick("Jasna", "Light")) })
                menu.Add(walls, title, () => view.SetWallpaper(id)).Checked = view.Settings.Wallpaper == id;
            menu.Add(walls, L.Pick("Własny obraz…", "Your own picture…"), view.PickWallpaper).Checked = view.Settings.Wallpaper == PulpitSettings.OwnWallpaper;
            menu.Add(L.Pick("Pełny ekran", "Full screen") + " (F11)", view.Host.ToggleFullScreen);
        }
        menu.Add(L.Pick("Pokaż w Eksploratorze plików", "Show in File Explorer"), () => view.Explore(Dir));
    }
}
