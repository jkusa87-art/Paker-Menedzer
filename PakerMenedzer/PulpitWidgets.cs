using System.Drawing.Drawing2D;
using System.Globalization;
using Paker.Desktop;

namespace PakerMenedzer;

/// <summary>Karteczki, zegar i kalendarz na Pulpicie: tworzenie, zapis i układanie. Leżą na tapecie, więc okna Pulpitu je zasłaniają.</summary>
internal sealed class PulpitWidgets : IDisposable
{
    private readonly PulpitView view; private readonly PulpitIcons desktop; private readonly PulpitExtras store;
    private readonly List<PulpitWidget> shown = new(); private readonly System.Windows.Forms.Timer later = new() { Interval = 1000 };
    private int cols, rows; private Size room;

    /// <summary>Kolory karteczek i ramek: tło, belka, nazwa.</summary>
    public static readonly (string Id, Color Back, Color Head, string Title)[] Colors =
    {
        ("zolty", Color.FromArgb(254, 240, 138), Color.FromArgb(250, 204, 21), L.Pick("Żółty", "Yellow")), ("zielony", Color.FromArgb(187, 247, 208), Color.FromArgb(74, 222, 128), L.Pick("Zielony", "Green")),
        ("niebieski", Color.FromArgb(191, 219, 254), Color.FromArgb(96, 165, 250), L.Pick("Niebieski", "Blue")), ("rozowy", Color.FromArgb(251, 207, 232), Color.FromArgb(244, 114, 182), L.Pick("Różowy", "Pink")),
        ("szary", Color.FromArgb(226, 232, 240), Color.FromArgb(148, 163, 184), L.Pick("Szary", "Grey")),
    };
    public static (string Id, Color Back, Color Head, string Title) ColorOf(string id) => Colors[Math.Max(0, Array.FindIndex(Colors, c => c.Id == id))];

    public PulpitWidgets(PulpitView view, PulpitIcons desktop)
    {
        this.view = view; this.desktop = desktop; store = new PulpitExtras(Path.Combine(App.DataDir, "pulpit-dodatki.json"));
        later.Tick += (_, _) => Save(); foreach (var e in store.List) Show(e);
    }

    public void Dispose() { Save(); later.Dispose(); }

    public void SaveSoon() { later.Stop(); later.Start(); }
    private void Save() { later.Stop(); try { store.Save(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { if (!view.IsDisposed && !view.Disposing) view.Fail(e); } }

    private PulpitWidget Show(PulpitExtra e)
    {
        PulpitWidget w = e.Kind switch { PulpitExtra.Clock => new PulpitClock(view, this, e), PulpitExtra.Calendar => new PulpitCalendar(view, this, e), _ => new PulpitNote(view, this, e) };
        w.Visible = false; shown.Add(w); desktop.Controls.Add(w); return w;
    }

    public bool Has(string kind) => store.List.Any(e => e.Kind == kind);

    public void Add(string kind, Point? at)
    {
        var e = new PulpitExtra { Kind = kind }; var (w, h) = e.Default;
        // zegar w prawym górnym rogu, kalendarz pod nim, karteczka tam, gdzie kliknięto
        var p = at is { } click ? new Point(Down(click.X), Down(click.Y)) : new Point(Down(room.Width) - w - 16, kind == PulpitExtra.Calendar && Has(PulpitExtra.Clock) ? 132 : 16);
        e.Put(cols, rows, Math.Clamp(p.X, 0, Math.Max(0, Down(room.Width) - w)), Math.Clamp(p.Y, 0, Math.Max(0, Down(room.Height) - h)), w, h, Down(room.Width), Down(room.Height));
        store.List.Add(e); var made = Show(e); desktop.Rearrange(); SaveSoon();
        if (!made.Fits) view.Toast(L.Pick("Na tak małym oknie to się nie zmieści. Powiększ okno albo włącz pełny ekran (F11).", "This doesn’t fit in such a small window. Enlarge the window or use full screen (F11)."));
        else { made.BringToFront(); if (made is PulpitNote note) note.Edit(); }
    }

    public void Toggle(string kind) { if (shown.FirstOrDefault(w => w.Data.Kind == kind) is { } w) Remove(w); else Add(kind, null); }

    public void Remove(PulpitWidget w)
    {
        if (w.Data.Text.Trim().Length > 0 && !view.Ask(L.Pick("Usunąć tę karteczkę? Tego nie da się cofnąć.", "Delete this note? This can’t be undone."))) return;
        store.List.Remove(w.Data); shown.Remove(w); desktop.Controls.Remove(w); view.BeginInvoke(new Action(w.Dispose)); desktop.Rearrange(); desktop.Focus(); SaveSoon();
    }

    public void Tick() { foreach (var w in shown) w.Tick(); }

    // ───────── układanie; w pliku wymiary przy skali 100% ─────────
    private float Scale => desktop.DeviceDpi / 96f;
    private int Down(int v) => (int)Math.Round(v / Scale);
    private int Up(int v) => (int)Math.Round(v * Scale);

    /// <summary>Ustawia wszystko na ekranie tej wielkości.</summary>
    public void Fit(int cols, int rows, Size size)
    {
        this.cols = cols; this.rows = rows; room = size;
        foreach (var w in shown)
        {
            if (w.Moving) continue;
            var at = w.Data.At(cols, rows, Down(size.Width), Down(size.Height)); w.Fits = at != null;
            if (at is { } p) { w.Bounds = new Rectangle(Up(p.X), Up(p.Y), Up(p.W), Up(p.H)); w.Place = w.Bounds; }
            w.Visible = w.Fits;
        }
    }

    public void Moved(PulpitWidget w)
    {
        w.Data.Put(cols, rows, Down(w.Left), Down(w.Top), Down(w.Width), Down(w.Height), Down(room.Width), Down(room.Height)); SaveSoon(); desktop.Rearrange();
    }

    public bool Writing => shown.Any(w => w.ContainsFocus);
    public Size Room => room;
    /// <summary>Miejsca zajęte przez dodatki; ikony je omijają.</summary>
    public IEnumerable<Rectangle> Taken => shown.Where(w => w.Fits).Select(w => w.Place);
}

/// <summary>Wspólne dla karteczki, zegara i kalendarza: przesuwanie, zmiana rozmiaru i menu.</summary>
internal abstract class PulpitWidget : Control
{
    protected readonly PulpitView View; protected readonly PulpitWidgets Owner; private Point grab; private Rectangle start; private int mode; // 1 przesuwanie, 2 rozmiar
    public PulpitExtra Data { get; }
    public bool Moving => mode != 0;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool Fits { get; set; }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Rectangle Place { get; set; }
    protected int S(int v) => LogicalToDeviceUnits(v);

    protected PulpitWidget(PulpitView view, PulpitWidgets owner, PulpitExtra data)
    {
        View = view; Owner = owner; Data = data; Font = view.Font; ForeColor = Color.White;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true); BackColor = Color.Transparent;
    }

    public virtual void Tick() { }
    // przezroczyste tło trzeba narysować na nowo w każdym miejscu
    protected override void OnLocationChanged(EventArgs e) { base.OnLocationChanged(e); Invalidate(); }
    protected virtual bool CanDrag(Point p) => true;
    protected virtual bool CanResize(Point p) => false;
    protected abstract void Menu(PulpitMenu menu);

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e); View.CloseSearch();
        if (e.Button != MouseButtons.Left || !(CanResize(e.Location) || CanDrag(e.Location))) return;
        BringToFront();
        if (View.Settings.Locked) { View.Host.Say(L.Pick("Ikony są zablokowane. Odblokujesz je w menu pod prawym przyciskiem.", "Icons are locked. Unlock them in the right-click menu.")); return; }
        mode = CanResize(e.Location) ? 2 : 1; grab = Cursor.Position; start = Bounds;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (mode == 0) { Cursor = CanResize(e.Location) ? Cursors.SizeNWSE : Cursors.Default; return; }
        int dx = Cursor.Position.X - grab.X, dy = Cursor.Position.Y - grab.Y; var room = Owner.Room; var (lw, lh) = Data.Least;
        if (mode == 1) Location = new Point(Math.Clamp(start.X + dx, 0, Math.Max(0, room.Width - Width)), Math.Clamp(start.Y + dy, 0, Math.Max(0, room.Height - Height)));
        else Size = new Size(Math.Clamp(start.Width + dx, S(lw), Math.Max(S(lw), room.Width - Left)), Math.Clamp(start.Height + dy, S(lh), Math.Max(S(lh), room.Height - Top)));
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e); bool changed = mode != 0 && Bounds != start; mode = 0;
        if (changed) Owner.Moved(this);
        if (e.Button == MouseButtons.Right) Open(e.Location);
    }
    protected override void OnMouseCaptureChanged(EventArgs e) { base.OnMouseCaptureChanged(e); if (mode != 0 && !Capture) { mode = 0; if (Bounds != start) Owner.Moved(this); } }

    private void Open(Point at) { var menu = new PulpitMenu(this); Menu(menu); menu.Add(Data.Kind == PulpitExtra.Note ? L.Pick("Usuń karteczkę", "Delete note") : L.Pick("Usuń z Pulpitu", "Remove from the desktop"), () => Owner.Remove(this)); menu.Show(this, at); }

    /// <summary>Ciemna półprzezroczysta płytka, czytelna na każdej tapecie.</summary>
    protected void Plate(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using var path = PulpitArt.Box(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), S(12)); using var fill = new SolidBrush(Color.FromArgb(175, 15, 23, 42)); using var pen = new Pen(Color.FromArgb(70, 255, 255, 255)); g.FillPath(fill, path); g.DrawPath(pen, path);
    }
    protected static readonly StringFormat Middle = new(StringFormatFlags.NoWrap) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
    /// <summary>Nazwy dni i miesięcy w języku programu.</summary>
    protected static CultureInfo Words { get; } = Culture();
    private static CultureInfo Culture() { try { return L.Lang == CultureInfo.CurrentCulture.TwoLetterISOLanguageName ? CultureInfo.CurrentCulture : new CultureInfo(L.Lang); } catch (CultureNotFoundException) { return CultureInfo.CurrentCulture; } }
}

internal sealed class PulpitClock : PulpitWidget
{
    private DateTime drawn;
    public PulpitClock(PulpitView view, PulpitWidgets owner, PulpitExtra data) : base(view, owner, data) { AccessibleName = L.Pick("Zegar", "Clock"); }

    public override void Tick() { var now = DateTime.Now; if (now.Minute != drawn.Minute || now.Date != drawn.Date || now.Hour != drawn.Hour) Invalidate(); }

    protected override void Menu(PulpitMenu menu)
    {
        menu.Add(L.Pick("Tarcza ze wskazówkami", "Clock face with hands"), () =>
        {
            // prawa krawędź zostaje na miejscu, bo zegar zwykle stoi po prawej
            int right = Right; Data.Hands = !Data.Hands; var (w, h) = Data.Default; Bounds = new Rectangle(Math.Max(0, right - S(w)), Math.Clamp(Top, 0, Math.Max(0, Owner.Room.Height - S(h))), S(w), S(h)); Invalidate(); Owner.Moved(this);
        }).Checked = Data.Hands;
        menu.Line();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; var now = drawn = DateTime.Now; Plate(g); using var white = new SolidBrush(Color.White);
        var date = now.ToString("dddd", Words) + ", " + now.ToString("M", Words);
        if (!Data.Hands)
        {
            using var big = new Font("Segoe UI Semibold", 32F); using var small = new Font("Segoe UI", 11F);
            g.DrawString(now.ToString("t", CultureInfo.CurrentCulture), big, white, new RectangleF(0, S(4), Width, S(62)), Middle); g.DrawString(date, small, white, new RectangleF(S(6), S(64), Width - S(12), S(28)), Middle); return;
        }
        float cx = Width / 2f, cy = S(82), r = S(68);
        for (int i = 0; i < 60; i++) { double t = i * Math.PI / 30; float from = i % 5 == 0 ? r - S(9) : r - S(3); using var mark = new Pen(Color.FromArgb(i % 5 == 0 ? 255 : 120, 255, 255, 255), i % 5 == 0 ? S(2) : 1); g.DrawLine(mark, cx + (float)Math.Sin(t) * from, cy - (float)Math.Cos(t) * from, cx + (float)Math.Sin(t) * r, cy - (float)Math.Cos(t) * r); }
        void Hand(double turn, float length, int width, Color color) { using var pen = new Pen(color, S(width)) { StartCap = LineCap.Round, EndCap = LineCap.Round }; double t = turn * 2 * Math.PI; g.DrawLine(pen, cx, cy, cx + (float)Math.Sin(t) * length, cy - (float)Math.Cos(t) * length); }
        Hand((now.Hour % 12 + now.Minute / 60.0) / 12, r * 0.52f, 5, Color.White); Hand(now.Minute / 60.0, r * 0.8f, 3, MainForm.Accent);
        using var hub = new SolidBrush(MainForm.Accent); g.FillEllipse(hub, cx - S(5), cy - S(5), S(10), S(10));
        using var under = new Font("Segoe UI", 9.5F); g.DrawString(date, under, white, new RectangleF(S(4), S(156), Width - S(8), S(28)), Middle);
    }
}

internal sealed class PulpitCalendar : PulpitWidget
{
    private DateTime month = First(DateTime.Today), day = DateTime.Today; private Point mouse = new(-1, -1);
    private static DateTime First(DateTime d) => new(d.Year, d.Month, 1);
    public PulpitCalendar(PulpitView view, PulpitWidgets owner, PulpitExtra data) : base(view, owner, data) { AccessibleName = L.Pick("Kalendarz", "Calendar"); }

    public override void Tick() { if (day == DateTime.Today) return; if (month == First(day)) month = First(DateTime.Today); day = DateTime.Today; Invalidate(); }
    private Rectangle Back => new(S(8), S(8), S(30), S(30)); private Rectangle Next => new(Width - S(38), S(8), S(30), S(30)); private Rectangle Title => new(S(40), S(8), Width - S(80), S(30));
    protected override bool CanDrag(Point p) => !Back.Contains(p) && !Next.Contains(p);
    protected override void Menu(PulpitMenu menu) { menu.Add(L.Pick("Dzisiaj", "Today"), () => { month = First(DateTime.Today); Invalidate(); }); menu.Line(); }

    private void Step(int by) { if (month.Year is > 1900 and < 2200) month = month.AddMonths(by); Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { if (Back.Contains(e.Location)) Step(-1); else if (Next.Contains(e.Location)) Step(1); } }
    protected override void OnMouseDoubleClick(MouseEventArgs e) { base.OnMouseDoubleClick(e); if (Title.Contains(e.Location)) { month = First(DateTime.Today); Invalidate(); } }
    protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Step(e.Delta > 0 ? -1 : 1); }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); bool was = !CanDrag(mouse), now = !CanDrag(e.Location); mouse = e.Location; if (now) Cursor = Cursors.Hand; if (was || now) Invalidate(new Rectangle(0, 0, Width, S(40))); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); mouse = new(-1, -1); Invalidate(new Rectangle(0, 0, Width, S(40))); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; Plate(g);
        using var white = new SolidBrush(Color.White); using var pale = new SolidBrush(Color.FromArgb(203, 213, 225)); using var faint = new SolidBrush(Color.FromArgb(110, 255, 255, 255)); using var sunday = new SolidBrush(Color.FromArgb(253, 186, 116)); using var accent = new SolidBrush(MainForm.Accent); using var onAccent = new SolidBrush(MainForm.OnAccent);
        using var bold = new Font("Segoe UI Semibold", 11F); using var normal = new Font("Segoe UI", 10F); using var small = new Font("Segoe UI", 8.5F);
        g.DrawString(month.ToString("Y", Words), bold, white, Title, Middle);
        foreach (var (box, side) in new[] { (Back, -1), (Next, 1) })
        {
            if (box.Contains(mouse)) { using var path = PulpitArt.Box(box, S(6)); using var hover = new SolidBrush(Color.FromArgb(60, 255, 255, 255)); g.FillPath(hover, path); }
            int cx = box.X + box.Width / 2, cy = box.Y + box.Height / 2, d = S(5); using var pen = new Pen(Color.White, S(2)) { StartCap = LineCap.Round, EndCap = LineCap.Round }; g.DrawLines(pen, new[] { new Point(cx - side * d / 2, cy - d), new Point(cx + side * d / 2, cy), new Point(cx - side * d / 2, cy + d) });
        }
        // pierwszy dzień tygodnia jak w ustawieniach Windows
        int start = (int)CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek; float w = (Width - S(16)) / 7f, h = S(28); var first = month.AddDays(-(((int)month.DayOfWeek - start + 7) % 7));
        for (int i = 0; i < 7; i++) g.DrawString(Words.DateTimeFormat.ShortestDayNames[(start + i) % 7], small, pale, new RectangleF(S(8) + i * w, S(40), w, S(22)), Middle);
        for (int i = 0; i < 42; i++)
        {
            var d = first.AddDays(i); var box = new RectangleF(S(8) + i % 7 * w, S(64) + i / 7 * h, w, h); bool today = d == DateTime.Today;
            if (today) g.FillEllipse(accent, box.X + (box.Width - S(26)) / 2, box.Y + (box.Height - S(26)) / 2, S(26), S(26));
            g.DrawString(d.Day.ToString(), today ? bold : normal, today ? onAccent : d.Month != month.Month ? faint : d.DayOfWeek == DayOfWeek.Sunday ? sunday : white, box, Middle);
        }
    }
}

internal sealed class PulpitNote : PulpitWidget
{
    private readonly TextBox box; private bool over;
    private int Head => S(26);

    public PulpitNote(PulpitView view, PulpitWidgets owner, PulpitExtra data) : base(view, owner, data)
    {
        AccessibleName = L.Pick("Karteczka", "Sticky note");
        box = new TextBox { Multiline = true, BorderStyle = BorderStyle.None, Text = data.Text, MaxLength = 20_000, ForeColor = Color.FromArgb(28, 25, 23), Font = new Font("Segoe UI", 10.5F), ScrollBars = ScrollBars.None, AccessibleName = AccessibleName };
        box.TextChanged += (_, _) => { Data.Text = box.Text; Bars(); Owner.SaveSoon(); }; box.SizeChanged += (_, _) => Bars();
        box.KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; Parent?.Focus(); } };
        box.GotFocus += (_, _) => { BringToFront(); View.CloseSearch(); };
        Controls.Add(box); Paint_();
    }

    public void Edit() { box.Focus(); box.SelectionStart = box.TextLength; }
    private void Paint_() { box.BackColor = PulpitWidgets.ColorOf(Data.Color).Back; Invalidate(); }

    // pasek przewijania dopiero, gdy tekst się nie mieści
    private bool measuring;
    private void Bars()
    {
        if (measuring || box.Width < 20) return;
        measuring = true;
        var need = TextRenderer.MeasureText(box.Text + " ", box.Font, new Size(box.Width - S(4), int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix).Height > box.Height ? ScrollBars.Vertical : ScrollBars.None;
        if (box.ScrollBars != need) { int at = box.SelectionStart; box.ScrollBars = need; box.SelectionStart = at; box.ScrollToCaret(); }
        measuring = false;
    }

    private Rectangle Cross => new(Width - S(26), 0, S(26), Head);
    protected override bool CanDrag(Point p) => p.Y < Head && !Cross.Contains(p);
    protected override bool CanResize(Point p) => p.X >= Width - S(14) && p.Y >= Height - S(14);
    protected override void Menu(PulpitMenu menu)
    {
        menu.Add(L.Pick("Nowa karteczka", "New note"), () => Owner.Add(PulpitExtra.Note, new Point(Left + S(28), Top + S(28))));
        var colors = menu.Sub(L.Pick("Kolor", "Colour")); foreach (var c in PulpitWidgets.Colors) menu.Add(colors, c.Title, () => { Data.Color = c.Id; Paint_(); Owner.SaveSoon(); }).Checked = PulpitWidgets.ColorOf(Data.Color).Id == c.Id;
        menu.Line();
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); if (box != null) box.Bounds = new Rectangle(S(10), Head + S(6), Math.Max(1, Width - S(16)), Math.Max(1, Height - Head - S(20))); }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); bool now = Cross.Contains(e.Location); if (now != over) { over = now; Invalidate(); } }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); over = false; Invalidate(); }
    protected override void OnMouseClick(MouseEventArgs e) { base.OnMouseClick(e); if (e.Button == MouseButtons.Left && Cross.Contains(e.Location)) Owner.Remove(this); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; var c = PulpitWidgets.ColorOf(Data.Color); g.Clear(c.Back);
        using (var head = new SolidBrush(c.Head)) g.FillRectangle(head, 0, 0, Width, Head);
        g.SmoothingMode = SmoothingMode.AntiAlias; var ink = Color.FromArgb(28, 25, 23);
        if (over) { using var hover = new SolidBrush(Color.FromArgb(60, ink)); g.FillRectangle(hover, Cross); }
        using var pen = new Pen(ink, S(2) * 0.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round }; int cx = Cross.X + Cross.Width / 2, cy = Head / 2, d = S(4); g.DrawLine(pen, cx - d, cy - d, cx + d, cy + d); g.DrawLine(pen, cx + d, cy - d, cx - d, cy + d);
        using var grip = new Pen(Color.FromArgb(120, ink), 1); foreach (int k in new[] { 4, 8, 12 }) g.DrawLine(grip, Width - S(k), Height - S(2), Width - S(2), Height - S(k));
    }
}
