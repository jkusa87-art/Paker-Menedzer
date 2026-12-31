using System.Drawing.Drawing2D;
using Paker.Desktop;

namespace PakerMenedzer;

/// <summary>Wyszukiwarka Pulpitu: programy Paker i nazwy plików z tego komputera. Nic nie wysyła do internetu.</summary>
internal sealed class PulpitSearchPanel : Panel
{
    private sealed record Found(string Title, string Detail, int Score, PulpitApp? App, PulpitSearch.Hit? File);

    private readonly PulpitView view;
    private readonly TextBox box; private readonly ListBox list; private readonly Label note;
    private readonly System.Windows.Forms.Timer wait = new() { Interval = 120 };
    private static List<PulpitSearch.Hit>? index; private static DateTime indexed; private static bool indexing;

    public PulpitSearchPanel(PulpitView view)
    {
        this.view = view; int S(int v) => view.LogicalToDeviceUnits(v);
        BackColor = MainForm.Surface; ForeColor = MainForm.Ink; Visible = false; Padding = new Padding(S(12)); Font = view.Font;
        box = new TextBox { Dock = DockStyle.Top, Font = new Font("Segoe UI", 13F), BackColor = MainForm.Surface, ForeColor = MainForm.Ink, BorderStyle = BorderStyle.FixedSingle, MaxLength = 200,
            PlaceholderText = L.Pick("Szukaj programów i plików…", "Search programs and files…"), AccessibleName = L.Pick("Szukaj programów i plików…", "Search programs and files…") };
        note = new Label { Dock = DockStyle.Bottom, Height = S(24), ForeColor = MainForm.Muted, TextAlign = ContentAlignment.BottomLeft, AutoEllipsis = true };
        list = new ListBox { Dock = DockStyle.Fill, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = S(46), BorderStyle = BorderStyle.None, BackColor = MainForm.Surface, ForeColor = MainForm.Ink, IntegralHeight = false, AccessibleName = L.Pick("Wyniki wyszukiwania", "Search results") };
        var gap = new Panel { Dock = DockStyle.Top, Height = S(8), BackColor = MainForm.Surface };
        Controls.Add(list); Controls.Add(gap); Controls.Add(box); Controls.Add(note);
        Paint += (_, e) => { using var pen = new Pen(MainForm.Accent); e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1); };
        list.DrawItem += Draw;
        list.Format += (_, e) => e.Value = (e.ListItem as Found)?.Title; // czytniki ekranu
        list.MouseDoubleClick += (_, e) => { if (e.Button == MouseButtons.Left) Open(false); };
        list.MouseUp += (_, e) => { if (e.Button != MouseButtons.Right) return; int i = list.IndexFromPoint(e.Location); if (i < 0) return; list.SelectedIndex = i; Menu(e.Location); };
        list.KeyDown += Keyboard; box.KeyDown += Keyboard;
        wait.Tick += (_, _) => { wait.Stop(); Fill(); };
        box.TextChanged += (_, _) => { wait.Stop(); wait.Start(); };
    }

    protected override void Dispose(bool disposing) { if (disposing) wait.Dispose(); base.Dispose(disposing); }

    public void Open(string start)
    {
        int S(int v) => view.LogicalToDeviceUnits(v); var room = view.Room;
        var size = new Size(Math.Min(S(520), room.Width - S(16)), Math.Min(S(440), room.Height - S(16)));
        Bounds = new Rectangle(S(8), room.Height - size.Height - S(8), size.Width, size.Height);
        Show(); BringToFront(); box.Text = start; box.Focus(); box.SelectionStart = start.Length;
        Fill(); _ = IndexAsync();
    }

    public void CloseSearch() { if (!Visible) return; wait.Stop(); Hide(); view.FocusTop(); }

    private void Keyboard(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; if (wait.Enabled) { wait.Stop(); Fill(); } Open(e.Control); }
        else if (sender == box && e.KeyCode is Keys.Down or Keys.Up && list.Items.Count > 0) { e.SuppressKeyPress = true; list.SelectedIndex = Math.Clamp(list.SelectedIndex + (e.KeyCode == Keys.Down ? 1 : -1), 0, list.Items.Count - 1); }
        else if (sender == list && e.KeyCode == Keys.Apps) Menu(new Point(20, 20));
    }

    private static string[] Places(PulpitStore store) => new[]
    {
        store.Root, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"), Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
        Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
    }.Where(p => p.Length > 0).ToArray();

    private async Task IndexAsync()
    {
        if (indexing || (index != null && DateTime.UtcNow - indexed < TimeSpan.FromSeconds(30))) return;
        indexing = true; Note();
        try { var places = Places(view.Store); index = await Task.Run(() => PulpitSearch.Index(places, 300_000, CancellationToken.None)); indexed = DateTime.UtcNow; }
        finally { indexing = false; }
        if (!IsDisposed && Visible) Fill();
    }

    private void Note() => note.Text = indexing ? L.Pick("Przeglądam pliki…", "Looking through files…")
        : L.Pick("Enter otwiera, Ctrl+Enter pokazuje w folderze. Szukam tylko na tym komputerze.", "Enter opens, Ctrl+Enter shows in folder. Searches this computer only.");

    private void Fill()
    {
        var words = PulpitSearch.Words(box.Text); var found = new List<Found>(); var chosen = (list.SelectedItem as Found)?.Title;
        if (words.Length > 0)
        {
            foreach (var a in view.Installed) if (PulpitSearch.Score(a.Title, words) is > 0 and var s) found.Add(new Found(a.Title, a.Category, s + 5000, a, null));
            // świeżo dodane pliki z pulpitu, zanim odświeży się cały spis
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var hit in PulpitSearch.Index(new[] { view.Store.Root }, 5000, CancellationToken.None).Concat(index ?? new()))
                if (!hit.Name.EndsWith(PulpitStore.ShortcutExt, StringComparison.OrdinalIgnoreCase) && PulpitSearch.Score(hit.Name, words) is > 0 and var s && seen.Add(hit.Path))
                    found.Add(new Found(hit.Name, Path.GetDirectoryName(hit.Path) ?? "", s + (view.Store.Owns(hit.Path) ? 500 : 0), null, hit));
        }
        list.BeginUpdate(); list.Items.Clear();
        foreach (var f in found.OrderByDescending(f => f.Score).ThenBy(f => f.Title, StringComparer.CurrentCultureIgnoreCase).Take(60)) list.Items.Add(f);
        list.EndUpdate();
        if (list.Items.Count > 0) list.SelectedIndex = Math.Max(0, list.Items.Cast<Found>().ToList().FindIndex(f => f.Title == chosen && chosen != null && wait.Enabled));
        Note();
        if (words.Length > 0 && found.Count == 0 && !indexing) note.Text = L.Pick("Nic nie znaleziono.", "Nothing found.");
    }

    private void Draw(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= list.Items.Count) return;
        var f = (Found)list.Items[e.Index]; var g = e.Graphics; int S(int v) => view.LogicalToDeviceUnits(v);
        using (var back = new SolidBrush((e.State & DrawItemState.Selected) != 0 ? MainForm.Line : MainForm.Surface)) g.FillRectangle(back, e.Bounds);
        var icon = new Rectangle(e.Bounds.X + S(8), e.Bounds.Y + (e.Bounds.Height - S(32)) / 2, S(32), S(32));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (f.App != null) { if (f.App.Icon != null) PulpitArt.Picture(g, icon, f.App.Icon); else PulpitArt.FileIcon(g, icon, ".app"); if (!f.App.Ready) PulpitArt.DownloadMark(g, icon); }
        else if (f.File!.IsFolder) PulpitArt.Folder(g, icon); else PulpitArt.FileIcon(g, icon, Path.GetExtension(f.File.Name));
        const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
        int x = icon.Right + S(10), half = e.Bounds.Height / 2; using var small = new Font("Segoe UI", 8.5F);
        TextRenderer.DrawText(g, f.Title, Font, new Rectangle(x, e.Bounds.Y + S(3), e.Bounds.Right - x - S(8), half - S(2)), MainForm.Ink, flags | TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(g, f.Detail, small, new Rectangle(x, e.Bounds.Y + half, e.Bounds.Right - x - S(8), half - S(4)), MainForm.Muted, flags | TextFormatFlags.PathEllipsis);
    }

    private void Menu(Point at)
    {
        if (list.SelectedItem is not Found f) return;
        var menu = new PulpitMenu(view); menu.Add(L.Pick("Otwórz", "Open"), () => Open(false));
        if (f.File != null)
        {
            menu.Add(L.Pick("Pokaż w folderze", "Show in folder"), () => Open(true));
            view.TaskMenu(menu, new[] { (f.File.Path, f.File.IsFolder) });
        }
        menu.Show(list, at);
    }

    private void Open(bool folder)
    {
        if (list.SelectedItem is not Found f) return;
        CloseSearch();
        if (f.App != null) { view.Host.OpenApp(f.App.Id); return; }
        var hit = f.File!;
        if (!File.Exists(hit.Path) && !Directory.Exists(hit.Path)) { index = null; view.Host.Say(L.Pick("Tego pliku już nie ma.", "This file no longer exists.")); return; }
        var target = folder ? Path.GetDirectoryName(hit.Path)! : hit.Path;
        if (!folder && !hit.IsFolder) view.OpenFile(hit.Path, false);
        else if (view.Store.Owns(target)) view.OpenFolder(target);
        else if (folder && target.Equals(view.Store.Root, StringComparison.OrdinalIgnoreCase)) view.Select(hit.Name);
        else view.Explore(target);
    }
}
