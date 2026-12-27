using System.Drawing.Drawing2D;
using System.Globalization;
using Paker.Desktop;

namespace PakerMenedzer;

/// <summary>Okno z listą w kolorach Menedżera: opis u góry, lista, komunikat i przyciski. Da się je rozciągać.</summary>
internal abstract class PulpitListForm : Form
{
    protected sealed record Row(string Title, string Detail, string Side, Action<Graphics, Rectangle> Icon, object Tag);

    internal readonly ListBox List; internal readonly Label Status;
    private readonly Label note; private readonly FlowLayoutPanel buttons; private readonly Panel top;
    protected readonly CancellationTokenSource Life = new();
    /// <summary>Co zrobić po zamknięciu okna, np. pokazać plik na Pulpicie.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Action? After { get; protected set; }
    protected int S(int v) => LogicalToDeviceUnits(v);

    protected PulpitListForm(string title)
    {
        Text = title; Font = new Font("Segoe UI", 10F); AutoScaleMode = AutoScaleMode.None; BackColor = MainForm.Surface; ForeColor = MainForm.Ink;
        MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false; ShowIcon = false; StartPosition = FormStartPosition.CenterParent; KeyPreview = true;
        Padding = new Padding(S(16)); ClientSize = new Size(S(660), S(500)); MinimumSize = new Size(S(460), S(360));
        note = new Label { AutoSize = true, UseMnemonic = false, ForeColor = MainForm.Muted, Location = Point.Empty };
        top = new Panel { Dock = DockStyle.Top, BackColor = MainForm.Surface }; top.Controls.Add(note);
        List = new ListBox { Dock = DockStyle.Fill, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = S(50), BorderStyle = BorderStyle.None, BackColor = MainForm.Surface, ForeColor = MainForm.Ink, IntegralHeight = false, AccessibleName = title };
        Status = new Label { Dock = DockStyle.Bottom, AutoSize = true, UseMnemonic = false, ForeColor = MainForm.Notice, Padding = new Padding(0, S(8), 0, 0), AccessibleRole = AccessibleRole.Alert };
        buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(0, S(10), 0, 0), BackColor = MainForm.Surface };
        Controls.Add(List); Controls.Add(top); Controls.Add(Status); Controls.Add(buttons);
        List.DrawItem += Draw;
        List.Format += (_, e) => e.Value = e.ListItem is Row r ? $"{r.Title}, {r.Detail}, {r.Side}" : ""; // czytniki ekranu
        List.SelectedIndexChanged += (_, _) => Picked();
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) { e.Handled = true; Close(); } };
        FormClosed += (_, _) => Life.Cancel();
        Shown += (_, _) => { Fit(); List.Focus(); }; SizeChanged += (_, _) => Fit();
    }

    // długie tłumaczenia zawijają się do szerokości okna
    private void Fit()
    {
        if (note == null) return;
        int width = Math.Max(S(200), ClientSize.Width - Padding.Horizontal);
        note.MaximumSize = new Size(width, 0); Status.MaximumSize = new Size(width, 0);
        int y = note.GetPreferredSize(new Size(width, 0)).Height + S(10);
        foreach (Control c in top.Controls) if (c != note) { c.SetBounds(0, y, width, c.Height); y += c.Height + S(10); }
        top.Height = y; List.Invalidate();
    }

    protected void Note(string text) => note.Text = text;
    protected void AddTop(Control c) => top.Controls.Add(c);
    protected virtual void Picked() { }

    protected Button Button(string text, bool primary, Action click)
    {
        var b = new Button { Text = text, UseMnemonic = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlatStyle = FlatStyle.Flat, Padding = new Padding(S(10), S(4), S(10), S(4)), Margin = new Padding(S(8), 0, 0, S(4)),
            BackColor = primary ? MainForm.Accent : MainForm.Surface, ForeColor = primary ? MainForm.OnAccent : MainForm.Ink };
        b.FlatAppearance.BorderColor = primary ? MainForm.Accent : MainForm.Line; b.Click += (_, _) => click();
        // wyłączony przycisk główny nie może udawać czynnego
        b.EnabledChanged += (_, _) => { if (primary) { b.BackColor = b.Enabled ? MainForm.Accent : MainForm.Line; b.FlatAppearance.BorderColor = b.BackColor; } };
        // Windows rysuje napis wyłączonego przycisku ciemnym cieniem, którego na ciemnym tle nie widać
        b.Paint += (_, e) =>
        {
            if (b.Enabled) return;
            using var back = new SolidBrush(b.BackColor); e.Graphics.FillRectangle(back, Rectangle.Inflate(b.ClientRectangle, -2, -2));
            var dim = Color.FromArgb((MainForm.Muted.R + b.BackColor.R) / 2, (MainForm.Muted.G + b.BackColor.G) / 2, (MainForm.Muted.B + b.BackColor.B) / 2);
            TextRenderer.DrawText(e.Graphics, b.Text, b.Font, b.ClientRectangle, dim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        };
        buttons.Controls.Add(b); return b;
    }

    protected void Fill(IEnumerable<Row> rows)
    {
        List.BeginUpdate(); List.Items.Clear(); foreach (var r in rows) List.Items.Add(r); List.EndUpdate();
        Picked();
    }

    protected T? Chosen<T>() where T : class => (List.SelectedItem as Row)?.Tag as T;

    private void Draw(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= List.Items.Count) return;
        var r = (Row)List.Items[e.Index]; var g = e.Graphics; var box = e.Bounds;
        using (var back = new SolidBrush((e.State & DrawItemState.Selected) != 0 ? MainForm.Line : MainForm.Surface)) g.FillRectangle(back, box);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        r.Icon(g, new Rectangle(box.X + S(8), box.Y + (box.Height - S(30)) / 2, S(30), S(30)));
        const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
        using var small = new Font("Segoe UI", 8.75F); int x = box.X + S(48), half = box.Height / 2;
        int side = r.Side.Length == 0 ? 0 : TextRenderer.MeasureText(g, r.Side, small).Width + S(4);
        TextRenderer.DrawText(g, r.Side, small, new Rectangle(box.Right - side - S(6), box.Y + S(3), side, half - S(2)), MainForm.Muted, flags | TextFormatFlags.Right);
        TextRenderer.DrawText(g, r.Title, Font, new Rectangle(x, box.Y + S(3), box.Right - side - x - S(12), half - S(2)), MainForm.Ink, flags | TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(g, r.Detail, small, new Rectangle(x, box.Y + half, box.Right - x - S(8), half - S(3)), MainForm.Muted, flags | TextFormatFlags.EndEllipsis);
        if ((e.State & DrawItemState.Focus) != 0) e.DrawFocusRectangle();
    }

    protected override void Dispose(bool disposing) { if (disposing) Life.Cancel(); base.Dispose(disposing); }
}

/// <summary>Co i kiedy zrobiła synchronizacja na tym komputerze.</summary>
internal sealed class PulpitHistoryForm : PulpitListForm
{
    private readonly PulpitHistory history; private readonly string root; internal readonly TextBox Find; internal readonly Button Reveal, Older;

    /// <param name="show">pokazuje plik na Pulpicie</param>
    /// <param name="older">otwiera okno wersji pliku</param>
    public PulpitHistoryForm(PulpitHistory history, string root, Action<string> show, Action<string> older) : base(L.Pick("Historia synchronizacji", "Sync history"))
    {
        this.history = history; this.root = root;
        Note(L.Pick("Ostatnie zmiany między tym komputerem a Dyskiem Google. Ta lista jest tylko na tym komputerze.", "Recent changes between this computer and Google Drive. This list stays on this computer only."));
        Find = new TextBox { BackColor = MainForm.Surface, ForeColor = MainForm.Ink, BorderStyle = BorderStyle.FixedSingle, MaxLength = 200, PlaceholderText = L.Pick("Szukaj w historii…", "Search the history…"), AccessibleName = L.Pick("Szukaj w historii…", "Search the history…") };
        Find.TextChanged += (_, _) => Reload(); AddTop(Find);
        Button(L.Pick("Zamknij", "Close"), false, Close);
        Reveal = Button(L.Pick("Pokaż plik", "Show the file"), true, () => Go(show));
        Older = Button(L.Pick("Wcześniejsze wersje…", "Earlier versions…"), false, () => Go(older));
        Button(L.Pick("Wyczyść historię", "Clear history"), false, () =>
        {
            if (history.Items.Count == 0 || MessageBox.Show(this, L.Pick("Wyczyścić historię synchronizacji? Pliki zostaną bez zmian.", "Clear the sync history? Your files will not change."), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            history.Clear(); Reload();
        });
        List.DoubleClick += (_, _) => { if (Reveal.Enabled) Go(show); };
        Reload();
    }

    private string? Full() => Chosen<SyncEvent>() is { Path.Length: > 0 } e ? Path.Combine(root, e.Path.Replace('/', Path.DirectorySeparatorChar)) : null;
    private void Go(Action<string> act) { if (Full() is not { } path) return; After = () => act(path); Close(); }

    private void Reload()
    {
        var words = PulpitSearch.Words(Find.Text);
        var rows = history.Items.Reverse().Select(e => (Event: e, Name: Name(e), Text: Describe(e))).Where(r => words.Length == 0 || PulpitSearch.Score(r.Name + " " + r.Event.Path + " " + r.Text, words) > 0)
            .Select(r => new Row(r.Name, r.Text + Where(r.Event), r.Event.Time.ToLocalTime().ToString("g", CultureInfo.CurrentCulture), (g, box) => Mark(g, box, r.Event.Kind), r.Event)).ToList();
        Fill(rows); if (rows.Count > 0) List.SelectedIndex = 0;
        Status.Text = history.Items.Count == 0 ? L.Pick("Nie ma jeszcze żadnych wpisów.", "There are no entries yet.") : rows.Count == 0 ? L.Pick("Nic nie znaleziono.", "Nothing found.") : "";
    }

    protected override void Picked()
    {
        if (Reveal == null || Older == null) return;
        var path = Full(); bool file = path != null && File.Exists(path);
        Reveal.Enabled = file || path != null && Directory.Exists(path); Older.Enabled = file && PulpitStore.AppIdOf(path!) == null;
    }

    private static string Name(SyncEvent e)
    {
        if (e.Path.Length == 0) return L.Pick("Dysk Google", "Google Drive");
        if (PulpitVault.IsVault(e.Path)) return PulpitVault.Title(e.Path);
        var name = e.Path[(e.Path.LastIndexOf('/') + 1)..];
        return name.EndsWith(PulpitStore.ShortcutExt, StringComparison.OrdinalIgnoreCase) ? name[..^PulpitStore.ShortcutExt.Length] : name;
    }

    private static string Where(SyncEvent e) => e.Path.LastIndexOf('/') is var i && i > 0 ? "  ·  " + e.Path[..i].Replace("/", " › ") : "";

    internal static string Describe(SyncEvent e) => e.Kind switch
    {
        SyncEvent.What.Sent => L.Pick("Wysłano na Dysk Google", "Uploaded to Google Drive"),
        SyncEvent.What.SentChange => L.Pick("Wysłano zmiany na Dysk Google", "Changes uploaded to Google Drive"),
        SyncEvent.What.Got => L.Pick("Pobrano z Dysku Google", "Downloaded from Google Drive"),
        SyncEvent.What.GotChange => L.Pick("Pobrano zmiany z Dysku Google", "Changes downloaded from Google Drive"),
        SyncEvent.What.Moved => e.Detail.Length == 0 ? L.Pick("Przeniesiono", "Moved") : L.Pick("Przeniesiono, wcześniej: {0}", "Moved, previously: {0}").Replace("{0}", e.Detail.Replace("/", " › ")),
        SyncEvent.What.TrashedOnDrive => L.Pick("Przeniesiono do kosza na Dysku Google", "Moved to the trash on Google Drive"),
        SyncEvent.What.TrashedHere => L.Pick("Przeniesiono do kosza na tym komputerze", "Moved to the trash on this computer"),
        SyncEvent.What.Conflict => e.Detail.Length == 0 ? L.Pick("Zmieniono w dwóch miejscach, zostały obie wersje", "Changed in two places, both versions were kept") : L.Pick("Zmieniono w dwóch miejscach. Druga wersja: {0}", "Changed in two places. The other version: {0}").Replace("{0}", e.Detail[(e.Detail.LastIndexOf('/') + 1)..]),
        SyncEvent.What.Restored => L.Pick("Przywrócono wcześniejszą wersję", "An earlier version was restored"),
        _ => L.Pick("Nie zsynchronizowano: {0}", "Not synced: {0}").Replace("{0}", e.Detail),
    };

    /// <summary>Kółko ze strzałką: w górę = na Dysk, w dół = na komputer.</summary>
    private static void Mark(Graphics g, Rectangle at, SyncEvent.What kind)
    {
        var color = kind switch
        {
            SyncEvent.What.Sent or SyncEvent.What.SentChange => Color.FromArgb(21, 128, 61), SyncEvent.What.Got or SyncEvent.What.GotChange => Color.FromArgb(29, 78, 216),
            SyncEvent.What.Problem => Color.FromArgb(185, 28, 28), SyncEvent.What.Conflict => Color.FromArgb(180, 83, 9), SyncEvent.What.Restored => Color.FromArgb(109, 40, 217), _ => Color.FromArgb(71, 85, 105),
        };
        using var fill = new SolidBrush(color); g.FillEllipse(fill, at);
        float w = at.Width; PointF P(double x, double y) => new((float)(at.X + x * w), (float)(at.Y + y * w));
        using var pen = new Pen(Color.White, w * 0.09f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        switch (kind)
        {
            case SyncEvent.What.Sent or SyncEvent.What.SentChange: g.DrawLine(pen, P(.5, .73), P(.5, .28)); g.DrawLines(pen, new[] { P(.32, .46), P(.5, .28), P(.68, .46) }); break;
            case SyncEvent.What.Got or SyncEvent.What.GotChange: g.DrawLine(pen, P(.5, .27), P(.5, .72)); g.DrawLines(pen, new[] { P(.32, .54), P(.5, .72), P(.68, .54) }); break;
            case SyncEvent.What.Moved: g.DrawLine(pen, P(.27, .5), P(.72, .5)); g.DrawLines(pen, new[] { P(.54, .32), P(.72, .5), P(.54, .68) }); break;
            case SyncEvent.What.Restored: g.DrawArc(pen, at.X + w * .3f, at.Y + w * .3f, w * .4f, w * .4f, 200, 290); g.DrawLines(pen, new[] { P(.27, .27), P(.31, .44), P(.48, .41) }); break;
            case SyncEvent.What.TrashedOnDrive or SyncEvent.What.TrashedHere: g.DrawLine(pen, P(.35, .35), P(.65, .65)); g.DrawLine(pen, P(.65, .35), P(.35, .65)); break;
            default: g.DrawLine(pen, P(.5, .27), P(.5, .55)); using (var dot = new SolidBrush(Color.White)) g.FillEllipse(dot, at.X + w * .44f, at.Y + w * .67f, w * .12f, w * .12f); break;
        }
    }
}

/// <summary>Wcześniejsze wersje jednego pliku: przywrócenie albo zapis obok.</summary>
internal sealed class PulpitVersionsForm : PulpitListForm
{
    private readonly PulpitVersions versions; private string local = ""; private bool busy = true;
    internal readonly Button Restore, Copy;

    /// <param name="restored">po podmianie pliku</param>
    /// <param name="copied">po zapisaniu wersji obok; dostaje ścieżkę nowego pliku</param>
    public PulpitVersionsForm(PulpitVersions versions, Action<DriveVersion> restored, Action<string> copied) : base(L.Pick("Wcześniejsze wersje", "Earlier versions") + " – " + Path.GetFileName(versions.Path))
    {
        this.versions = versions;
        Note(L.Pick("Starsze wersje przechowuje Dysk Google, zwykle przez 30 dni. Po przywróceniu obecny plik trafi do kosza, więc nic nie zginie.", "Google Drive keeps older versions, usually for 30 days. When you restore one, the current file goes to the trash, so nothing is lost."));
        Button(L.Pick("Zamknij", "Close"), false, Close);
        Restore = Button(L.Pick("Przywróć tę wersję", "Restore this version"), true, () => _ = Run(async v => { await versions.RestoreAsync(v, Life.Token); After = () => restored(v); Close(); }));
        Copy = Button(L.Pick("Zapisz jako osobny plik", "Save as a separate file"), false, () => _ = Run(async v => { var path = await versions.CopyAsync(v, Life.Token); After = () => copied(path); Close(); }));
        Picked(); Shown += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        Status.Text = L.Pick("Sprawdzam wersje na Dysku Google…", "Checking versions on Google Drive…");
        try
        {
            var (list, md5) = await Task.Run(() => versions.ReadAsync(Life.Token)); if (IsDisposed || Life.IsCancellationRequested) return;
            local = md5; busy = false;
            Fill(list.Select(v => new Row(v.Time.ToLocalTime().ToString("g", CultureInfo.CurrentCulture), string.Join("  ·  ", new[] { SizeText(v.Size), Same(v) ? L.Pick("taka sama jak plik na Pulpicie", "same as the file on the desktop") : "", v.Latest ? L.Pick("najnowsza na Dysku Google", "latest on Google Drive") : "" }.Where(t => t.Length > 0)), "",
                (g, box) => PulpitArt.FileIcon(g, box, Path.GetExtension(versions.Path)), v)));
            int first = list.FindIndex(v => !Same(v)); if (list.Count > 0) List.SelectedIndex = Math.Max(0, first);
            Status.Text = list.Count == 0 ? L.Pick("Tego pliku nie ma już na Dysku Google.", "This file is no longer on Google Drive.") : first < 0 ? L.Pick("Ten plik nie ma jeszcze wcześniejszych wersji.", "This file has no earlier versions yet.") : "";
        }
        catch (Exception e) when (e is HttpRequestException or IOException or DriveSignedOutException or OperationCanceledException) { if (IsDisposed || Life.IsCancellationRequested) return; Status.Text = Explain(e); }
    }

    private bool Same(DriveVersion v) => local.Length > 0 && v.Md5 == local;
    protected override void Picked() { if (Restore == null || Copy == null) return; var v = Chosen<DriveVersion>(); Restore.Enabled = !busy && v != null && !Same(v); Copy.Enabled = !busy && v != null; }

    private async Task Run(Func<DriveVersion, Task> work)
    {
        if (busy || Chosen<DriveVersion>() is not { } v) return;
        busy = true; Picked(); List.Enabled = false; Status.Text = L.Pick("Pobieram tę wersję…", "Downloading this version…");
        try { await work(v); }
        catch (Exception e) when (e is HttpRequestException or IOException or UnauthorizedAccessException or DriveSignedOutException or OperationCanceledException) { if (IsDisposed || Life.IsCancellationRequested) return; Status.Text = Explain(e); }
        finally { if (!IsDisposed) { busy = false; List.Enabled = true; Picked(); } }
    }

    private static string Explain(Exception e) => e switch
    {
        IOException { Message: "md5" } => L.Pick("Ta wersja pobrała się z błędem. Spróbuj ponownie.", "This version was downloaded with an error. Try again."),
        UnauthorizedAccessException or IOException { HResult: unchecked((int)0x80070020) } => L.Pick("Nie można podmienić pliku. Zamknij go w innym programie i spróbuj ponownie.", "The file can’t be replaced. Close it in the other program and try again."),
        HttpIOException => PulpitCloud.Explain(new HttpRequestException()),
        HttpRequestException or DriveSignedOutException or OperationCanceledException => PulpitCloud.Explain(e),
        _ => PulpitView.Explain(e),
    };

    private static string SizeText(long bytes) => bytes < 1024 ? bytes + " B" : bytes < 1024 * 1024 ? (bytes / 1024.0).ToString("0.#", CultureInfo.CurrentCulture) + " KB" : (bytes / 1048576.0).ToString("0.#", CultureInfo.CurrentCulture) + " MB";
}
