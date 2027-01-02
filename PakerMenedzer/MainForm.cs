using System.Diagnostics;
using System.Reflection;
using Paker.Security;

namespace PakerMenedzer;

/// <summary>
/// Katalog programów z wyszukiwaniem i responsywną siatką kart.
/// </summary>
public sealed partial class MainForm : Form
{
    internal static readonly Color Accent = Color.FromArgb(249, 115, 22);
    internal static readonly Color OnAccent = Color.FromArgb(16, 24, 40);
    internal static readonly bool Dark = Registry2.Theme == "dark" || (Registry2.Theme != "light" && Registry2.SystemDark());
    private static readonly Color Bg = Dark ? Color.FromArgb(11, 16, 27) : Color.FromArgb(246, 247, 250);
    internal static readonly Color Surface = Dark ? Color.FromArgb(20, 27, 42) : Color.White;
    internal static readonly Color Line = Dark ? Color.FromArgb(38, 49, 71) : Color.FromArgb(225, 230, 238);
    internal static readonly Color Muted = Dark ? Color.FromArgb(179, 191, 211) : Color.FromArgb(75, 88, 112);
    internal static readonly Color Ink = Dark ? Color.FromArgb(243, 246, 251) : Color.FromArgb(16, 24, 40);
    internal static readonly Color Notice = Dark ? Color.FromArgb(253, 186, 116) : Color.FromArgb(154, 52, 18);
    private static readonly Color Disabled = Line;
    private readonly TextBox search = new() { BackColor = Surface, ForeColor = Ink, BorderStyle = BorderStyle.None,
        AccessibleName = Paker.CatalogFilter.Label(L.Lang), PlaceholderText = Paker.CatalogFilter.Label(L.Lang) };

    private readonly FlowLayoutPanel tabs = new() { AutoSize = true, WrapContents = true, Margin = Padding.Empty, BackColor = Color.Transparent };
    private readonly FlowLayoutPanel list = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = Bg };
    private readonly StatusLine status;
    private readonly Button btnAll = new(), btnRefresh = new(), btnFb = new();
    private readonly CheckBox chkAuto = new() { AutoSize = true, Text = L.S("auto"), Checked = Registry2.AutoUpdate, Margin = new Padding(0, 0, 20, 0), Anchor = AnchorStyles.Left };

    private Catalog catalog = new();
    private string? currentCat;
    private readonly List<Row> rows = new();
    private bool busy;
    private readonly bool startedByUpdate;
    private readonly Control[] catalogBars; // nagłówek, wyszukiwarka z zakładkami i stopka: te same boczne odstępy co kafle
    private readonly ToolTip tips = new() { AutoPopDelay = 20000, InitialDelay = 600 };

    private sealed class Row
    {
        public AppEntry App = null!;
        public Installed? Inst;
        public Version? Latest; public string? Tag;
        public bool IsNew;
        public bool BadRelease; // instalator tego wydania nie podniósł numeru wersji
        public bool Building;   // wydanie jest już na GitHubie, ale instalator jeszcze nie został dołączony
        public Label Status = null!, Badge = null!;
        public Button BtnMain = null!, BtnWeb = null!, BtnUninstall = null!;
        public PictureBox Icon = null!;
        public Image? IconImage;
        public Control Panel = null!;
        public bool NeedsUpdate => !Building && !BadRelease && Inst?.Version != null && Latest != null && Latest > Inst.Version;
    }

    private int Px(int v) => (int)Math.Round(v * DeviceDpi / 96f);

    public MainForm(bool afterSelfUpdate, bool startOnPulpit = false)
    {
        startedByUpdate = afterSelfUpdate;
        if (startOnPulpit) currentCat = PulpitCategory;
        Text = L.S("title");
        status = new StatusLine(Muted, Line, Color.FromArgb(249, 115, 22), this.tips);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Font = new Font("Segoe UI", 10F);
        BackColor = Bg;
        ForeColor = Ink;
        MinimumSize = new Size(860, 560);
        Size = new Size(1220, 780);
        StartPosition = FormStartPosition.CenterScreen;
        WindowState = FormWindowState.Maximized;
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("menedzer.ico")) if (s != null) Icon = new Icon(s);

        // nagłówek
        var head = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 3, BackColor = Surface, Padding = new Padding(16, 12, 16, 12) };
        head.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        head.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var logo = new PictureBox { Size = new Size(56, 56), SizeMode = PictureBoxSizeMode.Zoom, Margin = new Padding(0, 0, 12, 0) };
        if (Icon != null) logo.Image = new Icon(Icon, 256, 256).ToBitmap();
        var titles = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Left };
        titles.Controls.Add(new Label { Text = L.S("title"), AutoSize = true, Font = new Font("Segoe UI Semibold", 16F) });
        titles.Controls.Add(new Label { Text = (StoreChannel.Active ? L.Pick("Katalog aplikacji PakerSoft", "PakerSoft app catalog") : L.S("subtitle")) + " · " + L.S("version", App.Version), AutoSize = true, ForeColor = Muted });
        var site = new LinkLabel { Text = L.S("website"), AutoSize = true, Anchor = AnchorStyles.Right, LinkColor = Notice, ActiveLinkColor = Notice, VisitedLinkColor = Notice };
        site.LinkClicked += (_, _) => OpenUrl("https://pakersoft.com/");
        // jeden przycisk: ustawienia, a w nich tryb i język; zmiana uruchamia Menedżera ponownie
        var tips = new ToolTip();
        void AddAppearance(ContextMenuStrip gmenu)
        {
            // jeden przycisk: każde kliknięcie to następny wygląd; menu zostaje otwarte, a zmiana działa po jego zamknięciu (Menedżer uruchamia się wtedy ponownie)
            var looks = new[] { ("auto", L.Pick("Automatyczny", "Automatic")), ("light", L.Pick("Jasny", "Light")), ("dark", L.Pick("Ciemny", "Dark")) };
            var first = Math.Max(0, Array.FindIndex(looks, x => x.Item1 == Registry2.Theme)); var look = first; var stay = false;
            string LookText() => L.Pick("Wygląd", "Appearance") + ": " + looks[look].Item2;
            var titem = new ToolStripMenuItem(LookText(), PakerFlags.ThemeIcon(looks[look].Item1, 44, Ink)) { BackColor = Surface, ForeColor = Ink };
            titem.Click += (_, _) => { look = (look + 1) % 3; titem.Text = LookText(); titem.Image = PakerFlags.ThemeIcon(looks[look].Item1, 44, Ink); stay = true; };
            gmenu.Closing += (_, e) => { if (stay && e.CloseReason == ToolStripDropDownCloseReason.ItemClicked) e.Cancel = true; stay = false; };
            gmenu.Closed += (_, _) => { if (look != first) BeginInvoke(() => SetTheme(looks[look].Item1)); };
            gmenu.Items.Add(titem);
            var fmenu = new ToolStripMenuItem(L.S("language") + ": " + (L.Names.TryGetValue(L.Setting, out var chosenName) ? chosenName : L.S("langAuto")), PakerFlags.Circle(L.Setting == "auto" ? "auto" : L.Setting, 44, Muted, Ink)) { BackColor = Surface, ForeColor = Ink };
            fmenu.DropDown.Renderer = gmenu.Renderer; fmenu.DropDown.BackColor = Surface; fmenu.DropDown.ForeColor = Ink;
            if (fmenu.DropDown is ToolStripDropDownMenu languages) languages.ImageScalingSize = gmenu.ImageScalingSize;
            var fcodes = new List<string> { "auto" }; fcodes.AddRange(L.Codes);
            foreach (var fcode in fcodes)
            {
                var fc = fcode;
                var fitem = new ToolStripMenuItem(fc == "auto" ? L.S("langAuto") : L.Names[fc], PakerFlags.Circle(fc == "auto" ? "auto" : fc, 44, Muted, Ink)) { BackColor = Surface, ForeColor = Ink, Checked = fc == L.Setting };
                fitem.Click += (_, _) =>
                {
                    if (fc == L.Setting) return;
                    if (busy) { SetStatus(L.S("busy")); return; }
                    Registry2.Language = fc;
                    if (L.Detect(fc) == L.Lang) return;
                    try { Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--restart") { UseShellExecute = false }); } catch { return; }
                    Close();
                };
                fmenu.DropDownItems.Add(fitem);
            }
            gmenu.Items.Add(fmenu); gmenu.Items.Add(new ToolStripSeparator());
        }
        void SetTheme(string code)
        {
            if (busy) { SetStatus(L.S("busy")); return; }
            if (Registry2.Theme == code) return;
            Registry2.Theme = code;
            try { Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--restart") { UseShellExecute = false }); } catch { return; }
            Close();
        }
        var gearBtn = new PakerRoundButton(36) { Margin = new Padding(8, 0, 0, 6), Picture = PakerFlags.GearIcon(64, Ink), AccessibleName = L.Pick("Ustawienia", "Settings") };
        tips.SetToolTip(gearBtn, L.Pick("Ustawienia", "Settings"));
        gearBtn.Click += (_, _) =>
        {
            var gmenu = new PulpitMenu(this);
            AddAppearance(gmenu);
            var gauto = new ToolStripMenuItem(chkAuto.Text) { Checked = chkAuto.Checked, CheckOnClick = true, BackColor = Surface, ForeColor = Ink };
            gauto.CheckedChanged += (_, _) => chkAuto.Checked = gauto.Checked;
            if (!StoreChannel.Active) gmenu.Items.Add(gauto);
            var smart = new ToolStripMenuItem("Smart Scan") { BackColor = Surface, ForeColor = Ink, Enabled = !busy };
            smart.Click += async (_, _) => await SmartScanAsync(); gmenu.Items.Add(smart);
            var reset = new ToolStripMenuItem(SText("Usuń zapisany profil", "Reset saved profile")) { Enabled = !busy };
            reset.Click += (_, _) => SetSmartProfiles(Array.Empty<string>(),false); gmenu.Items.Add(reset);
            var resetHidden = new ToolStripMenuItem(SText("Resetuj ukryte rekomendacje","Reset hidden recommendations")) { Enabled = !busy };
            resetHidden.Click += (_, _) => { SaveHiddenSuggestions(Array.Empty<string>()); BuildTiles(); UpdateAllButton(); }; gmenu.Items.Add(resetHidden);
            var usage = new ToolStripMenuItem("Smart Usage") { Enabled = !busy };
            usage.Click += (_,_)=>ShowUsage(); gmenu.Items.Add(usage);
            var export = new ToolStripMenuItem(SText("Eksportuj zestaw aplikacji", "Export app pack")) { Enabled = !busy };
            export.Click += (_, _) => ExportSmartPack(); gmenu.Items.Add(export);
            var import = new ToolStripMenuItem(SText("Importuj zestaw aplikacji", "Import app pack")) { Enabled = !busy };
            import.Click += async (_, _) => await ImportSmartPackAsync(); gmenu.Items.Add(import);
            var gsite = new ToolStripMenuItem(L.Pick("Strona programu", "Program website")) { BackColor = Surface, ForeColor = Ink };
            gsite.Click += (_, _) => { try { Process.Start(new ProcessStartInfo("https://pakersoft.com/") { UseShellExecute = true }); } catch { } };
            var smartExtra0 = new ToolStripMenuItem("Paker Assistant") { BackColor=Surface,ForeColor=Ink,Enabled=!busy };
            smartExtra0.Click += (_,_)=>ShowAssistant(); gmenu.Items.Add(smartExtra0);
            var smartExtra1 = new ToolStripMenuItem("Smart Hardware / Repair") { BackColor=Surface,ForeColor=Ink,Enabled=!busy };
            smartExtra1.Click += (_,_)=>ShowHardwareAndRepair(); gmenu.Items.Add(smartExtra1);
            var smartExtra2 = new ToolStripMenuItem("Smart Cleanup") { BackColor=Surface,ForeColor=Ink,Enabled=!busy };
            smartExtra2.Click += (_,_)=>ShowCleanupReview(); gmenu.Items.Add(smartExtra2);
            var smartExtra3 = new ToolStripMenuItem("Smart Repair") { BackColor=Surface,ForeColor=Ink,Enabled=!busy };
            smartExtra3.Click += async (_,_)=>await ShowRepairReviewAsync(); gmenu.Items.Add(smartExtra3);
            var smartExtra4 = new ToolStripMenuItem("Smart Portable") { BackColor=Surface,ForeColor=Ink,Enabled=!busy };
            smartExtra4.Click += async (_,_)=>await ShowPortableAsync(); gmenu.Items.Add(smartExtra4);
            gmenu.Items.Add(gsite);
            gmenu.Show(gearBtn, new Point(gearBtn.Width, gearBtn.Height + Px(4)), ToolStripDropDownDirection.BelowLeft);
        };
        var btns = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right, Margin = Padding.Empty };
        btns.Controls.Add(gearBtn);
        var side = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right, Margin = Padding.Empty };
        site.Anchor = AnchorStyles.Right;
        side.Controls.Add(btns); side.Controls.Add(site);
        head.Controls.Add(logo, 0, 0); head.Controls.Add(titles, 1, 0); head.Controls.Add(side, 2, 0);

        // pasek: zakładki kategorii po lewej, akcje po prawej
        var bar = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Padding = new Padding(16, 12, 16, 8), BackColor = Bg };
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var acts = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right, Margin = Padding.Empty };
        Style(btnAll, primary: true); btnAll.Text = L.S("installAll"); btnAll.Click += async (_, _) => await InstallAllAsync();
        Style(btnRefresh, primary: false); btnRefresh.Text = L.S("refresh"); btnRefresh.Click += async (_, _) =>
        {
            if (!busy) foreach (var r in rows) Registry2.SetBadTag(r.App.Id, null); // ręczne odświeżenie = spróbuj jeszcze raz
            await RefreshAsync();
        };
        btnRefresh.Margin = Padding.Empty;
        Style(btnFb, primary: false); btnFb.Text = L.S("feedback"); btnFb.Click += (_, _) => OpenFeedback();
        acts.Controls.Add(btnAll); acts.Controls.Add(btnFb); acts.Controls.Add(btnRefresh);
        var field = new Panel { Dock = DockStyle.Fill, Height = 24, BackColor = Surface, // wysokość wiersza dają przyciski obok
            Margin = new Padding(0, 0, 16, 0), MinimumSize = new Size(160, 24) };
        field.Paint += (_, e) =>
        {
            Outline(field, e.Graphics, search.Focused ? Notice : Line);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var pen = new Pen(Muted, Px(2));
            int cy = field.Height / 2;
            e.Graphics.DrawEllipse(pen, Px(12), cy - Px(8), Px(12), Px(12)); // lupka kończy się na Px(28), napis zaczyna na Px(38)
            e.Graphics.DrawLine(pen, Px(22), cy + Px(2), Px(28), cy + Px(8));
        };
        field.Click += (_, _) => search.Focus();
        field.Layout += (_, _) => search.SetBounds(Px(38), (field.Height - search.Height) / 2, Math.Max(1, field.Width - Px(50)), search.Height); // według skali ekranu, żeby napis nie wchodził na lupkę
        search.GotFocus += (_, _) => field.Invalidate();
        search.LostFocus += (_, _) => field.Invalidate();
        search.KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) { search.Clear(); e.SuppressKeyPress = true; } };
        search.TextChanged += (_, _) => { BuildTabs(); BuildTiles(); UpdateAllButton(); };
        field.Controls.Add(search);
        bar.Controls.Add(field, 0, 0); bar.Controls.Add(acts, 1, 0);
        tabs.Dock = DockStyle.Fill;
        tabs.Padding = new Padding(0, 10, 0, 0);
        bar.Controls.Add(tabs, 0, 1); bar.SetColumnSpan(tabs, 2);

        // stopka
        // jeden niski wiersz: zgoda na aktualizacje, a obok bieżąca czynność z paskiem postępu
        var foot = new TableLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, ColumnCount = 3, Padding = new Padding(16, 5, 16, 5), BackColor = Bg };
        foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); foot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        chkAuto.CheckedChanged += (_, _) => Registry2.AutoUpdate = chkAuto.Checked;
        chkAuto.Visible = !StoreChannel.Active;
        status.Dock = DockStyle.Fill; status.Height = 26; status.Margin = Padding.Empty;
        foot.Controls.Add(chkAuto, 0, 0); foot.Controls.Add(status, 1, 0);
        foot.Controls.Add(usageIndicator, 2, 0); InitUsage();

        catalogBars = new[] { head, bar, foot };
        list.Resize += (_, _) => FitRows();
        if (Dark)
        {
            tips.OwnerDraw = true; tips.BackColor = Surface; tips.ForeColor = Ink;
            tips.Draw += (_, e) =>
            {
                e.DrawBackground();
                using (var edge = new Pen(Line)) e.Graphics.DrawRectangle(edge, 0, 0, e.Bounds.Width - 1, e.Bounds.Height - 1);
                TextRenderer.DrawText(e.Graphics, e.ToolTipText, e.Font, e.Bounds, Ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };
        }
        Controls.Add(list); Controls.Add(bar); Controls.Add(head); Controls.Add(foot);
        chrome = new Control[] { bar, head, foot };
        PakerAds.Attach(this, "menedzer"); // baner z programami Paker
        ActiveControl = btnRefresh;
        Shown += async (_, _) => await StartAsync();
    }

    private static string Upper(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s.Substring(1);

    private static void Outline(Control view, Graphics g, Color color)
    {
        if (view.Width < 2 || view.Height < 2) return;
        using var pen = new Pen(color);
        g.DrawRectangle(pen, 0, 0, view.Width - 1, view.Height - 1);
    }

    private static void Round(Control view, int radius)
    {
        void Apply()
        {
            int w = view.Width, h = view.Height;
            int d = Math.Min(Math.Min(w, h), radius * 2 * view.DeviceDpi / 96);
            if (d < 2) return;
            using var shape = new System.Drawing.Drawing2D.GraphicsPath();
            shape.AddArc(0, 0, d, d, 180, 90);
            shape.AddArc(w - d, 0, d, d, 270, 90);
            shape.AddArc(w - d, h - d, d, d, 0, 90);
            shape.AddArc(0, h - d, d, d, 90, 90);
            shape.CloseFigure();
            view.Region = new Region(shape);
        }
        view.SizeChanged += (_, _) => Apply();
        Apply();
    }

    private static void Style(Button b, bool primary, bool onTile = false)
    {
        // w ciemnym motywie przyciski na kaflu są jaśniejszą, półprzezroczystą warstwą na jego barwie
        bool glass = Dark && onTile && !primary, faint = Dark && onTile;
        b.AutoSize = true; b.FlatStyle = FlatStyle.Flat; b.Cursor = Cursors.Hand; b.UseVisualStyleBackColor = false;
        b.Padding = new Padding(10, 4, 10, 4); b.Margin = new Padding(0, 0, 8, 0);
        b.Font = new Font("Segoe UI Semibold", 10F);
        void paint()
        {
            var on = b.Enabled;
            b.BackColor = !on ? faint ? Color.FromArgb(14, 255, 255, 255) : Disabled : primary ? Accent : glass ? Color.FromArgb(34, 255, 255, 255) : Surface;
            b.ForeColor = !on ? Muted : primary ? OnAccent : Ink;
            if (faint) b.FlatAppearance.BorderSize = 0;
            else b.FlatAppearance.BorderColor = !on ? Disabled : primary ? Accent : Line;
            b.Cursor = on ? Cursors.Hand : Cursors.Default;
        }
        Round(b, 8);
        b.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(234, 88, 12) : glass ? Color.FromArgb(62, 255, 255, 255) : Line;
        if (Dark) b.Paint += (_, e) => PaintDisabled(b, e.Graphics, onTile);
        b.EnabledChanged += (_, _) => paint();
        paint();
    }

    /// <summary>Windows pisze na wyłączonym przycisku prawie czarnymi literami; na ciemnym tle piszemy sami, czytelnie.</summary>
    private static void PaintDisabled(Button b, Graphics g, bool onTile)
    {
        if (b.Enabled) return;
        if (onTile) ButtonRenderer.DrawParentBackground(g, b.ClientRectangle, b);
        using (var fill = new SolidBrush(b.BackColor)) g.FillRectangle(fill, b.ClientRectangle);
        TextRenderer.DrawText(g, b.Text, b.Font, b.ClientRectangle, Color.FromArgb(128, 141, 163), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (Dark) DarkWindow.Title(this); // od razu, bez mignięcia jasnej belki
    }

    /// <summary>Instalator nie podaje postępu: pasek idzie do przodu coraz wolniej, a obok rośnie licznik sekund, tak samo jak na Androidzie.</summary>
    private async Task InstallingAsync(string name, Func<Task> work)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        void Step(bool first = false) { var s = clock.Elapsed.TotalSeconds; SetStatus(L.S("installing", name) + (s < 1 ? "" : $"  {(int)s} s"), .96 * (1 - Math.Exp(-s / 12)), toast: first); }
        using var timer = new System.Windows.Forms.Timer { Interval = 250 };
        timer.Tick += (_, _) => Step();
        Step(true); timer.Start();
        try { await work(); } finally { timer.Stop(); }
    }

    private void SetStatus(string s, double? p = null, bool toast = true)
    {
        status.Show(s, p);
        if (fullScreen && toast) pulpit?.Toast(s); // pasek stanu jest wtedy schowany
    }

    // ───────── start: aktualizacja Menedżera, katalog, automatyczne aktualizacje ─────────
    private async Task StartAsync()
    {
        if (!StoreChannel.Active && !startedByUpdate && await SelfUpdateAsync()) return;
        await RefreshAsync();
        if (!StoreChannel.Active && chkAuto.Checked && rows.Any(r => r.NeedsUpdate && !r.App.PinnedBeta)) await RunInstallsAsync(rows.Where(r => r.NeedsUpdate && !r.App.PinnedBeta).ToList());
    }

    private async Task<bool> SelfUpdateAsync()
    {
        var (ver, tag) = await Net.LatestAsync(App.Repo);
        if (ver == null || tag == null || ver <= App.Version) return false;
        string? file = null;
        try
        {
            SetStatus(L.S("selfUpdate", ver), 0);
            file = await Net.DownloadAsync(App.Repo, tag, App.SelfAsset,
                new Progress<double>(p => SetStatus(L.S("selfUpdate", ver), p)));
            // instalator po cichu podmienia program i uruchamia go ponownie (/RUN)
            await Task.Run(() => Process.Start(new ProcessStartInfo(file, "/S /RUN") { UseShellExecute = true })?.Dispose());
            Close();
            return true;
        }
        catch (Exception e) { if (file != null) Net.TryDeleteDownload(file); SetStatus(L.S("failed", App.Repo, Friendly(e))); return false; }
    }

    private bool assistantSnapshotReady;
    private void ShowAssistant()
    {
        if (MessageBox.Show(this, SText("Udostępnić lokalnemu asystentowi kopię katalogu, wykryte wersje i wybrane profile? Bez wysyłania danych i bez nowego skanowania.", "Share the catalogue snapshot, detected versions and selected profiles with the local assistant? No data transmission or new scan."), "Paker Assistant", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        bool ready = !busy && assistantSnapshotReady;
        var snapshot = ready ? rows.Select(r => new Paker.Assistant.Catalogue.CatalogEntry(r.App.Id, r.App.Title, r.Inst?.Version?.ToString(), r.Latest?.ToString(), r.NeedsUpdate)).ToArray() : Array.Empty<Paker.Assistant.Catalogue.CatalogEntry>();
        // Recommendations in this assistant are advice, not a hardware check or authorization to install.
        var appSnapshot = ready ? Paker.Intelligence.SmartFeedback.Filter(SmartApps(),HiddenSuggestions()) : Array.Empty<Paker.Intelligence.SmartApp>();
        var assistant = new Paker.Assistant.Catalogue.CatalogAssistant(L.Lang, snapshot, ready, appSnapshot, smartProfiles);
        using var dialog = new AssistantForm(assistant, L.Lang, Bg, Surface, Ink, Line);
        dialog.ShowDialog(this);
    }

    private async Task RefreshAsync()
    {
        if (busy) return;
        assistantSnapshotReady = false;
        SetBusy(true);
        SetStatus(L.S("checking"));
        try { DesktopShortcuts.RemoveDead(); } catch { } // skróty po programach odinstalowanych poza Menedżerem
        try
        {
            catalog = await CatalogStore.LoadAsync();
            if (catalog.Categories.Count == 0) catalog.Categories.Add(new Category { Id = "", Name = new() { ["pl"] = L.S("catAll"), ["en"] = L.S("catAll") } });
            foreach (var a in catalog.Apps)
                if (!catalog.Categories.Any(c => c.Id == a.Category)) a.Category = catalog.Categories[0].Id;
            if(currentCat==null && smartProfiles.Length>0) currentCat=SmartCategory;
            if (currentCat != SmartCategory && currentCat != PulpitCategory && (currentCat == null || !catalog.Apps.Any(a => a.Category == currentCat))) currentCat = catalog.Categories.FirstOrDefault(c => catalog.Apps.Any(a => a.Category == c.Id))?.Id ?? catalog.Categories[0].Id;

            var seen = Registry2.Seen;
            bool firstRun = seen.Count == 0;
            rows.Clear();
            foreach (var a in catalog.Apps)
                rows.Add(new Row { App = a, Inst = FindInstalled(a), IconImage = a.Game != null ? Games.Icon(a.Game) : null, IsNew = !firstRun && !seen.Contains(a.Id) });
            foreach (var r in rows.Where(r => r.App.FormerNames.Count > 0 && r.Inst != null)) // program ma nową nazwę
                try { DesktopShortcuts.RenameOwned(r.App.Id, r.App.Name, r.App.FormerNames); } catch { }
            foreach (var r in rows.Where(r => !r.App.DesktopShortcut && r.Inst != null)) // skrót z wcześniejszej wersji Menedżera
                try { if (ShortcutTarget(r, r.Inst) is { } target) DesktopShortcuts.RemoveOwned(r.App.Id, target); } catch { }
            Registry2.Seen = new HashSet<string>(seen.Concat(catalog.Apps.Select(a => a.Id)));
            BuildTabs();
            BuildTiles();

            // gry też biorą ikonę ze strony (jedno źródło); wbudowana zostaje, gdy nie ma internetu
            var webOnly = rows.Where(r => r.App.NoInstall).ToList();
            _ = LoadIconsAsync(webOnly);
            var programs = rows.Where(r => !r.App.NoInstall).ToList();
            if (StoreChannel.Active)
            {
                _ = LoadIconsAsync(programs);
                assistantSnapshotReady = true;
                SetStatus(CatalogStore.FromWeb ? L.Pick("Instalacje i aktualizacje przez Microsoft Store", "Install and update through Microsoft Store") : L.S("catalogOffline"));
                return;
            }
            foreach (var r in programs.Where(r => r.App.PinnedBeta)) { r.Latest = Net.ParseVersion(SecurityWindowsBeta.VersionName); r.Tag = SecurityWindowsBeta.Tag; }
            var released = programs.Where(r => !r.App.PinnedBeta).ToList();
            var results = await Task.WhenAll(released.Select(async r => (r, await Net.LatestAsync(r.App.Repo))));
            foreach (var (r, (v, tag)) in results) { r.Latest = v; r.Tag = tag; r.BadRelease = tag != null && Registry2.BadTag(r.App.Id) == tag && r.Inst?.Version != null && v != null && v > r.Inst.Version; }
            await Task.WhenAll(released.Where(r => r.Tag != null && r.Latest != null && (r.Inst == null || (r.Inst.Version != null && r.Latest > r.Inst.Version)))
                .Select(async r => r.Building = !await Net.AssetReadyAsync(r.App, r.Tag!)));
            _ = LoadIconsAsync(programs);
            assistantSnapshotReady=true;
            var offline = released.All(r => r.Latest == null);
            SetStatus(offline ? L.S("offline") : !CatalogStore.FromWeb ? L.S("catalogOffline") : released.Any(r => r.NeedsUpdate || r.Inst == null) ? "" : L.S("allUpToDate"));
        }
        finally { SetBusy(false); }
    }

    /// <summary>Blokuje lub odblokowuje przyciski i odświeża stan wszystkich kart.</summary>
    private void SetBusy(bool on)
    {
        busy = on;
        btnRefresh.Enabled = !on;
        foreach (var r in rows) RefreshRow(r);
        PulpitAppsChanged();
        UpdateAllButton();
    }

    private bool Searching => !string.IsNullOrWhiteSpace(search.Text);
    private IEnumerable<Row> VisibleRows => !Searching && currentCat==SmartCategory ? PersonalRows() : 
        Searching ? Paker.CatalogFilter.Find(search.Text, rows, r => r.App.SearchCard) : rows.Where(r => r.App.Category == currentCat);

    private void UpdateAllButton()
    {
        if(!Searching && currentCat==SmartCategory){btnAll.Text="Smart Scan";btnAll.Enabled=!busy;return;}
        if (StoreChannel.Active) { btnAll.Text = "Smart Scan"; btnAll.Enabled = !busy; return; }
        var upd = rows.Any(r => r.NeedsUpdate && !r.App.PinnedBeta);
        var miss = VisibleRows.Any(r => !r.App.PinnedBeta && r.Inst == null && r.Latest != null && !r.Building);
        btnAll.Text = upd ? L.S("updateAll") : L.S("installAll");
        btnAll.Enabled = !busy && (upd || miss);
    }

    // ───────── zakładki kategorii ─────────
    private void BuildTabs()
    {
        tabs.SuspendLayout();
        foreach (var old in tabs.Controls.Cast<Control>().ToArray()) old.Dispose();
        foreach (var c in DisplayCategories())
        {
            var b = new Button { Text = c.Id == "" ? L.S("catAll") : TextOf(c.Name), AutoSize = true, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
                Padding = new Padding(12, 3, 12, 3), Margin = new Padding(0, 0, 6, 0), Font = new Font("Segoe UI Semibold", 10F), UseVisualStyleBackColor = false, Tag = c.Id };
            Round(b, 9);
            var sel = !Searching && c.Id == currentCat;
            b.BackColor = sel ? Ink : Bg;
            b.ForeColor = sel ? Bg : Muted;
            b.FlatAppearance.BorderColor = sel ? Ink : Bg;
            b.FlatAppearance.MouseOverBackColor = sel ? Ink : Line;
            b.Click += (_, _) => { currentCat = (string)b.Tag!; if (Searching) { search.Clear(); return; } BuildTabs(); BuildTiles(); UpdateAllButton(); };
            tabs.Controls.Add(b);
        }
        tabs.ResumeLayout();
    }

    private static string TextOf(Dictionary<string, string> d) =>
        d.TryGetValue(L.Lang, out var s) ? s : d.TryGetValue("en", out s) ? s : d.Values.FirstOrDefault() ?? "";

    // ───────── lista programów (wiersze) ─────────
    // układ jak na pakersoft.com: treść najwyżej 1280 px na środku okna, trzy kafle obok siebie, w wąskim oknie dwa albo jeden
    private int Gap => Px(16);
    private int SideSpace => Math.Max(Px(20), (list.Width - SystemInformation.VerticalScrollBarWidth - Px(1280)) / 2);
    private int RowWidth => Math.Max(Px(300), list.Width - SystemInformation.VerticalScrollBarWidth - 2 * SideSpace);
    private int CardColumns => RowWidth >= Px(1040) ? 3 : RowWidth >= Px(640) ? 2 : 1;
    private int CardWidth => (RowWidth + Gap) / CardColumns - Gap;
    private int GameWidth => (RowWidth + Gap) / Math.Clamp((RowWidth + Gap) / Px(176), 1, 7) - Gap; // najwyżej siedem gier w rzędzie: tyle układów obejmuje dobór barw na stronie

    private void FitRows()
    {
        int side = SideSpace;
        list.Padding = new Padding(side, Px(4), 0, Px(8));
        foreach (var part in catalogBars) part.Padding = new Padding(side, part.Padding.Top, side + SystemInformation.VerticalScrollBarWidth, part.Padding.Bottom);
        foreach (FlowLayoutPanel grid in list.Controls.OfType<FlowLayoutPanel>())
        {
            grid.SuspendLayout();
            grid.MaximumSize = new Size(RowWidth + Gap, 0); // odstęp po ostatnim kaflu w rzędzie
            int width = grid.Tag is "cards" ? CardWidth : GameWidth;
            foreach (Control card in grid.Controls) card.Width = width;
            grid.ResumeLayout();
        }
    }

    private void BuildTiles()
    {
        ShowPulpit();
        if (OnPulpit && !list.Visible) return;
        list.SuspendLayout();
        tips.RemoveAll();
        foreach (Control c in list.Controls.Cast<Control>().ToList()) c.Dispose();
        list.Controls.Clear();
        var visible = VisibleRows.ToList();
        if (visible.Count > 0 && visible.All(r => r.App.Game != null))
        {
            // gry: siatka kafelków (ikona, nazwa, „Graj”) zamiast długiej listy
            var grid = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, FlowDirection = FlowDirection.LeftToRight, Margin = Padding.Empty, Tag = "grid", BackColor = Bg };
            foreach (var r in visible) grid.Controls.Add(GameTile(r));
            list.Controls.Add(grid);
        }
        else if (visible.Count > 0)
        {
            var cards = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true,
                MaximumSize = new Size(RowWidth + Gap, 0), Margin = Padding.Empty, Tag = "cards", BackColor = Bg };
            cards.SuspendLayout();
            foreach (var r in visible) cards.Controls.Add(RowPanel(r));
            cards.ResumeLayout();
            list.Controls.Add(cards);
        }
        if (list.Controls.Count == 0)
            list.Controls.Add(new Label { Text = Searching ? Paker.CatalogFilter.Empty(L.Lang) : L.S("soon"), AutoSize = true, ForeColor = Muted, Margin = new Padding(Px(4), Px(16), 0, 0), Font = new Font("Segoe UI", 11F) });
        FitRows();
        list.ResumeLayout();
    }

    private Control GameTile(Row r)
    {
        var game = r.App.Game!;
        var tile = new TileCard(r.App.Hue ?? 25, Dark, Px(16)) { Size = new Size(GameWidth, Px(176)), BackColor = Bg, ColumnCount = 1, RowCount = 3, Margin = new Padding(0, 0, Gap, Gap), Padding = new Padding(Px(12)), Cursor = Cursors.Hand };
        tile.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        tile.RowStyles.Add(new RowStyle(SizeType.Absolute, Px(68)));
        tile.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        tile.RowStyles.Add(new RowStyle(SizeType.Absolute, Px(38)));
        var icon = new PictureBox { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Color.Transparent, SizeMode = PictureBoxSizeMode.Zoom, Image = r.IconImage, Cursor = Cursors.Hand };
        var name = new Label { Text = r.App.Title, Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleCenter, AutoEllipsis = true, Font = new Font("Segoe UI Semibold", 10.5F), Cursor = Cursors.Hand };
        var play = RowButton(L.S("play"), true);
        play.Dock = DockStyle.Fill; play.Margin = Padding.Empty;
        async void start()
        {
            try { await Games.StartAsync(game); }
            catch (Exception e) { SetStatus(L.S("failed", r.App.Title, Friendly(e))); }
        }
        foreach (Control c in new Control[] { play, icon, name, tile }) c.Click += (_, _) => start();
        tile.Controls.Add(icon, 0, 0); tile.Controls.Add(name, 0, 1); tile.Controls.Add(play, 0, 2);
        r.Panel = tile; r.Icon = icon;
        return tile;
    }

    private Control RowPanel(Row r)
    {
        // jak na pakersoft.com: duża ikona po lewej, obok nazwa i krótki opis; pod spodem stan i przyciski, dłuższy opis w dymku
        var row = new TileCard(r.App.Hue ?? 25, Dark, Px(16))
        {
            Width = CardWidth, Height = Px(214), ColumnCount = 2, RowCount = 3, BackColor = Bg,
            Margin = new Padding(0, 0, Gap, Gap), Padding = new Padding(Px(18), Px(14), Px(18), Px(16))
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Px(112)));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        row.RowStyles.Add(new RowStyle(SizeType.Absolute, Px(38)));
        row.RowStyles.Add(new RowStyle(SizeType.Absolute, Px(40)));
        r.Panel = row;

        r.Icon = new PictureBox { Size = new Size(Px(100), Px(100)), SizeMode = PictureBoxSizeMode.Zoom, Anchor = AnchorStyles.Left, Margin = Padding.Empty, BackColor = Color.Transparent, Image = r.IconImage, Cursor = Cursors.Hand };
        var name = new TileTitle(r.App.Title, Upper(r.App.Text(r.App.Tagline)), Ink, Muted) { Dock = DockStyle.Fill, Margin = Padding.Empty, Cursor = Cursors.Hand };
        r.Badge = new Label { Text = L.S("new"), AutoSize = true, BackColor = Accent, ForeColor = OnAccent, Padding = new Padding(Px(5), 1, Px(5), 1), Margin = Padding.Empty, Anchor = AnchorStyles.Right, Visible = r.IsNew, Font = new Font("Segoe UI Semibold", 8.5F) };
        r.Status = new Label { AutoSize = false, Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleLeft, Font = new Font("Segoe UI", 9F) };

        var state = new TableLayoutPanel { ColumnCount = 2, RowCount = 1, Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Color.Transparent };
        state.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        state.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        state.Controls.Add(r.Status, 0, 0); state.Controls.Add(r.Badge, 1, 0);
        var btns = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = Padding.Empty, BackColor = Color.Transparent };
        for (int i = 0; i < 3; i++) btns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 3));
        row.Controls.Add(r.Icon, 0, 0); row.Controls.Add(name, 1, 0);
        row.Controls.Add(state, 0, 1); row.SetColumnSpan(state, 2);
        row.Controls.Add(btns, 0, 2); row.SetColumnSpan(btns, 2);
        var description = r.App.Text(r.App.Description);
        foreach (Control c in new Control[] { row, r.Icon, name, state, r.Status }) tips.SetToolTip(c, Wrap(description, 70));
        if (r.App.Game is { } game)
        {
            // gra: jeden przycisk „Graj”, bez instalowania i aktualizowania
            var play = RowButton(L.S("play"), true);
            play.Width = Px(128); play.Margin = Padding.Empty;
            async void start()
            {
                try { await Games.StartAsync(game); }
                catch (Exception e) { SetStatus(L.S("failed", r.App.Title, Friendly(e))); }
            }
            foreach (Control c in new Control[] { play, r.Icon, name }) c.Click += (_, _) => start();
            r.Status.ForeColor = Muted; r.Status.Text = L.S("gameStatus");
            play.Dock = DockStyle.Fill; btns.Controls.Add(play, 2, 0);

            return row;
        }
        // kolejność: Otwórz online · [Aktualizuj / Uruchom / Zainstaluj] · Odinstaluj
        r.BtnMain = RowButton(L.S("install"), true);
        r.BtnMain.Click += async (_, _) =>
        {
            if (busy) return;
            if (StoreChannel.Active && r.Inst == null)
            {
                try { StoreChannel.Open(r.App.Id); }
                catch { SetStatus(L.Pick("Nie można otworzyć Microsoft Store.", "Cannot open Microsoft Store.")); }
                return;
            }
            if (r.NeedsUpdate || r.Inst == null)
            {
                if (r.App.PinnedBeta && MessageBox.Show(this, L.S("betaConfirm", r.App.Title + " " + SecurityWindowsBeta.VersionName), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes) return;
                await RunInstallsAsync(new[] { r });
            }
            else Launch(r);
        };
        // „Otwórz online” jest zawsze (żeby przyciski były w tym samym miejscu we wszystkich wierszach); bez wersji online – wyszarzony
        r.BtnWeb = RowButton(L.S("openOnline"), false);
        r.BtnWeb.Width = Px(128);
        r.BtnWeb.Enabled = !string.IsNullOrWhiteSpace(r.App.Web);
        r.BtnWeb.Click += (_, _) => { try { Process.Start(new ProcessStartInfo(r.App.Web!) { UseShellExecute = true }); } catch { } };

        r.BtnUninstall = RowButton(L.S("uninstall"), false);
        r.BtnUninstall.Click += async (_, _) => await UninstallAsync(r);
        foreach (var action in new[] { r.BtnWeb, r.BtnUninstall, r.BtnMain })
        {
            action.Dock = DockStyle.Fill;
            action.Margin = new Padding(0, Px(4), action == r.BtnMain ? 0 : Px(6), 0);
            action.Font = new Font("Segoe UI Semibold", 9.5F);
            btns.Controls.Add(action);
        }
        WindowsPngMotion.Bind(row, r.Icon, r.App.Id, r.App.AnimFrames, r.App.Motion);
        // kliknięcie nazwy lub ikony uruchamia zainstalowany program
        foreach (Control c in new Control[] { r.Icon, name }) c.Click += (_, _) => { if (r.Inst != null && !busy) Launch(r); };

        RefreshRow(r);
        return row;
    }

    /// <summary>Dymek nie zawija tekstu sam.</summary>
    private static string Wrap(string text, int width)
    {
        var lines = new System.Text.StringBuilder(); int used = 0;
        foreach (var word in text.Split(' '))
        {
            if (used > 0 && used + word.Length > width) { lines.Append('\n'); used = 0; }
            else if (used > 0) { lines.Append(' '); used++; }
            lines.Append(word); used += word.Length;
        }
        return lines.ToString();
    }

    private Button RowButton(string text, bool primary)
    {
        var b = new Button { Text = text, AutoSize = false, Size = new Size(Px(104), Px(34)), Margin = new Padding(0, 0, Px(8), 0) };
        Style(b, primary, onTile: true);
        b.AutoSize = false; b.Size = new Size(Px(104), Px(34)); b.Padding = Padding.Empty;
        return b;
    }

    private void RefreshRow(Row r)
    {
        if (r.BtnMain == null || r.BtnMain.IsDisposed) return;
        var inst = r.Inst;
        if (StoreChannel.Active && !r.App.NoInstall)
        {
            bool listed = StoreChannel.Product(r.App.Id) != null;
            r.BtnUninstall.Visible = false;
            r.BtnUninstall.Enabled = false;
            r.BtnMain.Text = inst != null ? L.S("open") : listed ? "Store" : "—";
            r.BtnMain.Enabled = !busy && (inst != null || listed);
            r.Status.ForeColor = Muted;
            r.Status.Text = inst != null ? L.Pick("Zainstalowano", "Installed") : listed ? "Microsoft Store" :
                L.Pick("Brak wersji w Microsoft Store", "No Microsoft Store listing");
            return;
        }
        r.BtnMain.Text = r.NeedsUpdate ? L.S("update") : inst != null ? L.S("open") : L.S("install");
        r.BtnUninstall.Enabled = inst != null && (r.App.Portable || inst.UninstallCmd is { Length: > 0 }) && !busy;
        r.BtnMain.Enabled = !busy && (inst != null || (r.Latest != null && !r.Building));
        if (inst == null)
        {
            r.Status.ForeColor = Muted;
            r.Status.Text = r.App.PinnedBeta ? L.S("betaReady", SecurityWindowsBeta.VersionName) : r.App.NoInstall ? L.S("webOnlyStatus") : r.Building ? L.S("building", r.Latest) : r.Latest != null ? L.S("notInstalled", r.Latest) : L.S("notInstalledNoNet");
        }
        else
        {
            var v = inst.Version?.ToString() ?? "?";
            r.Status.ForeColor = r.NeedsUpdate || r.BadRelease ? Notice : Muted;
            r.Status.Text = r.BadRelease ? L.S("badVersion", v, r.Latest!) : r.Latest == null ? L.S("installedOnly", v) : r.Building ? L.S("building", r.Latest) : r.NeedsUpdate ? L.S("updateAvail", v, r.Latest) : r.App.PinnedBeta ? L.S("betaInstalled", v) : L.S("upToDate", v);
        }
    }

    private static async Task LoadIconAsync(Row r)
    {
        if (string.IsNullOrEmpty(r.App.Icon)) return;
        try
        {
            var file = Path.Combine(App.DataDir, "ikona-" + r.App.Id + ".png");
            try { await File.WriteAllBytesAsync(file, await Net.Http.GetByteArrayAsync(r.App.Icon)); }
            catch { if (!File.Exists(file)) return; }
            using var ms = new MemoryStream(await File.ReadAllBytesAsync(file));
            using var img = Image.FromStream(ms);
            r.IconImage = new Bitmap(img);
            if (r.Icon is { IsDisposed: false }) r.Icon.Image = r.IconImage;
        }
        catch { }
    }

    // ───────── akcje ─────────
    private static Installed? FindInstalled(AppEntry a)
    {
        if (a.NoInstall) return null;
        if (a.PinnedBeta) return Registry2.Find(SecurityWindowsBeta.UninstallKey);
        if (!a.Portable) return Registry2.Find(a.UninstallKey);
        var found = PortableZip.Find(Path.Combine(App.DataDir, "portable", "termo-s0-40"));
        return found == null ? null : new Installed(Net.ParseVersion(found.Tag), found.Executable, null);
    }

    private static string? ShortcutTarget(Row r, Installed? inst)
    {
        if (inst?.ExePath is not { Length: > 0 } path) return null;
        if (r.App.Portable) return File.Exists(path) ? path : null; // PortableZip.Find validates the path.
        if (ProbeRegisteredExe(r, inst) != true) return null;
        return Directory.Exists(path) ? Path.Combine(path, r.App.Exe) : path;
    }

    private async Task UninstallAsync(Row r)
    {
        if (r.Inst == null || (!r.App.Portable && string.IsNullOrEmpty(r.Inst.UninstallCmd))) return;
        var message = r.App.Portable
            ? L.Pick("Usunąć przenośne wersje Termo S0-40 z folderu Menedżera? Pliki zapisane w tym folderze również zostaną usunięte.",
                     "Remove portable Termo S0-40 versions from the Manager folder? Files saved in this folder will also be removed.")
            : L.S("confirmUninstall", r.App.Name);
        if (MessageBox.Show(this, message, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        SetBusy(true);
        var oldTarget = ShortcutTarget(r, r.Inst);
        try
        {
            if (r.App.Portable) await Task.Run(() => PortableZip.Remove(Path.Combine(App.DataDir, "portable", "termo-s0-40")));
            else { var (exe, args) = SplitCommand(r.Inst!.UninstallCmd!); if (r.App.PinnedBeta) args = "/S"; if (await Setup.RunAsync(exe, args) != 0) throw new IOException(L.Pick("Dezinstalacja nie powiodła się.", "Uninstall did not succeed.")); }
            // dezinstalator NSIS kończy pracę w kopii z folderu tymczasowego – chwilę czekamy na zniknięcie wpisu
            for (int i = 0; !r.App.Portable && i < 60 && FindInstalled(r.App) != null; i++) await Task.Delay(500);
            if (oldTarget != null && FindInstalled(r.App) == null) DesktopShortcuts.RemoveOwned(r.App.Id, oldTarget);
            SetStatus(L.S("done"));
        }
        catch (Exception e) { SetStatus(L.S("failed", r.App.Name, Friendly(e))); }
        r.Inst = FindInstalled(r.App);
        SetBusy(false);
    }

    private async Task InstallAllAsync()
    {
        if(StoreChannel.Active || (!Searching && currentCat==SmartCategory)){await SmartScanAsync();return;}
        // najpierw aktualizacje; gdy wszystko aktualne – instalacja brakujących programów z bieżącej zakładki
        var todo = rows.Where(r => r.NeedsUpdate && !r.App.PinnedBeta).ToList();
        if (todo.Count == 0) todo = VisibleRows.Where(r => !r.App.PinnedBeta && r.Inst == null && r.Latest != null && !r.Building).ToList();
        await RunInstallsAsync(todo);
    }

    private async Task RunInstallsAsync(IEnumerable<Row> todo)
    {
        if (StoreChannel.Active) { SetStatus("Microsoft Store"); return; }
        if (busy) { SetStatus(L.S("busy")); return; }
        SetBusy(true);
        var errors = new List<string>();
        try
        {
            foreach (var r in todo)
            {
                if (r.Tag == null) continue;
                int? exit = null;
                var before = FindInstalled(r.App); // był już zainstalowany: to aktualizacja, więc nie dokładamy skrótu na pulpicie
                var oldTarget = ShortcutTarget(r, before);
                var wasRunning = Setup.IsRunning(oldTarget);
                string? file = null;
                try
                {
                    if (AppClose.Blocked(r.App.Id, oldTarget, before?.Version)) throw new IOException(L.Pick("Program jest otwarty. Zapisz w nim pracę i zamknij go, a potem ponów aktualizację.", "The program is open. Save your work, close it and update again."));
                    var report = new Progress<double>(p => SetStatus(L.S("downloading", r.App.Name, (int)(p * 100)), p));
                    if (r.App.PinnedBeta) file = await Net.DownloadBetaAsync(report);
                    else file = await Net.DownloadAsync(r.App.Repo, r.Tag, ReleaseIntegrity.ResolveAsset(r.App.DownloadTemplate, r.Tag, r.App.DownloadExtension), report, extension: r.App.DownloadExtension);
                    if (!await AppClose.CloseAsync(r.App.Id, oldTarget, before?.Version)) throw new IOException(L.Pick("Program jest otwarty. Zapisz w nim pracę i zamknij go, a potem ponów aktualizację.", "The program is open. Save your work, close it and update again."));
                    await InstallingAsync(r.App.Name, async () =>
                    {
                        if (!r.App.Portable) { exit = await Setup.RunAsync(file, "/S"); return; }
                        await Task.Run(() => PortableZip.Install(file, Path.Combine(App.DataDir, "portable", "termo-s0-40"), r.Tag));
                        exit = 0;
                    });
                    if (exit != 0) throw new IOException(L.Pick("Instalator zakończył się kodem: ", "Installer exited with code: ") + exit);
                }
                catch (Exception e) { errors.Add(L.S("failed", r.App.Name, Friendly(e))); }
                finally { if (file != null) Net.TryDeleteDownload(file); }
                r.Inst = FindInstalled(r.App);
                // program działał przed aktualizacją (np. Drukuj do PDF, Komunikatory) – niech działa dalej
                try { if (exit == 0 && wasRunning && ShortcutTarget(r, r.Inst) is { } again && !Setup.IsRunning(again)) Setup.Restart(again); } catch { }
                // instalator skończył bez błędu, a wersja nadal starsza niż w wydaniu → nie proponuj go w kółko
                r.BadRelease = exit == 0 && r.Inst?.Version != null && r.Latest != null && r.Latest > r.Inst.Version;
                if (r.BadRelease)
                {
                    Registry2.SetBadTag(r.App.Id, r.Tag);
                    errors.Add(L.S("badRelease", r.App.Name, r.Latest!, r.Inst!.Version!));
                }
                else if (exit==0 && !Paker.Intelligence.SmartRepair.InstalledVersionConfirmed(exit,r.Latest,r.Inst?.Version))
                    errors.Add(SText("Instalator zakończył pracę, ale nie potwierdzono wersji: ","Installer exited, but installed version was not confirmed: ")+r.App.Title);
                else if (exit == 0)
                {
                    try
                    {
                        var target = ShortcutTarget(r, r.Inst) ?? throw new IOException(L.Pick("Nie potwierdzono ścieżki EXE.", "Executable path not confirmed."));
                        if (r.App.DesktopShortcut) DesktopShortcuts.Ensure(r.App.Id, r.App.Name, target, oldTarget, create: before == null);
                        else DesktopShortcuts.RemoveOwned(r.App.Id, target);
                    }
                    catch (Exception e) { errors.Add(r.App.Title + ": " + L.Pick("Zainstalowano, ale nie utworzono skrótu: ", "Installed, but shortcut could not be created: ") + Friendly(e)); }
                }
                if (r.Badge is { IsDisposed: false }) r.Badge.Visible = false;
            }
        }
        finally
        {
            SetBusy(false);
            SetStatus(errors.Count > 0 ? string.Join("  ", errors) : rows.Any(r => r.NeedsUpdate) ? "" : L.S("done"));
        }
    }

    private static string Friendly(Exception e) =>
        e is System.ComponentModel.Win32Exception { NativeErrorCode: 1223 } ? L.S("cancelledUac") : e.Message;

    private static (string exe, string args) SplitCommand(string cmd)
    {
        cmd = cmd.Trim();
        if (cmd.StartsWith('"'))
        {
            var end = cmd.IndexOf('"', 1);
            return (cmd[1..end], cmd[(end + 1)..].Trim());
        }
        var i = cmd.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        return i > 0 ? (cmd[..(i + 4)], cmd[(i + 4)..].Trim()) : (cmd, "");
    }

    private void Launch(Row r, params string[] args)
    {
        var p = (r.App.Portable ? FindInstalled(r.App) : r.Inst)?.ExePath;
        if (p != null && Directory.Exists(p)) p = Path.Combine(p, r.App.Exe);
        if (p == null || !File.Exists(p)) { SetStatus(L.S("cannotOpen", r.App.Name)); return; }
        try
        {
            var start = new ProcessStartInfo(p) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(p)! };
            foreach (var a in args) start.ArgumentList.Add(a);
            Process.Start(start);
        }
        catch (Exception e) { SetStatus(L.S("failed", r.App.Name, Friendly(e))); }
    }

    // ───────── Prześlij uwagi: zrzut okna + dane techniczne, wysyłka przez Gmail lub GitHub ─────────
    private void OpenFeedback()
    {
        var targets = new List<(string Name, string Id)> { (L.S("title"), "paker-menedzer") };
        foreach (var r in rows) targets.Add((r.App.Title, r.App.Id));
        using var picker = new FeedbackForm(targets.Select(t => t.Name), L.Lang == "pl", Surface, Ink);
        if (picker.ShowDialog(this) != DialogResult.OK) return;
        var target = targets[picker.SelectedIndex];
        var own = picker.SelectedIndex == 0;
        var url = FeedbackLink.Build(target.Id, own ? App.Version.ToString() : null, own ? "Windows" : null, L.Lang);
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch { MessageBox.Show(this, L.Lang == "pl" ? "Nie można otworzyć przeglądarki." : "Unable to open the browser."); }
    }

    private static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }
}
