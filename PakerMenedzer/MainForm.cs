using System.Diagnostics;
using System.Reflection;

namespace PakerMenedzer;

/// <summary>
/// Główne okno: zakładki kategorii u góry (np. Biurowe, Sieciowe), pod nimi lista programów (jeden wiersz = jeden program),
/// po prawej przyciski: Otwórz online, jeden przycisk Aktualizuj / Uruchom / Zainstaluj (zależnie od stanu programu) i Odinstaluj.
/// </summary>
public sealed partial class MainForm : Form
{
    private static readonly Color Accent = Color.FromArgb(240, 138, 36);
    private static readonly bool Dark = Registry2.Theme == "dark" || (Registry2.Theme != "light" && Registry2.SystemDark());
    private static readonly Color Bg = Dark ? Color.FromArgb(24, 24, 27) : Color.FromArgb(247, 245, 242);
    private static readonly Color Surface = Dark ? Color.FromArgb(37, 37, 41) : Color.White;
    private static readonly Color Line = Dark ? Color.FromArgb(62, 62, 68) : Color.FromArgb(230, 226, 220);
    private static readonly Color Muted = Dark ? Color.FromArgb(160, 160, 168) : Color.FromArgb(93, 93, 99);
    private static readonly Color Ink = Dark ? Color.FromArgb(236, 236, 239) : Color.FromArgb(29, 29, 31);
    private static readonly Color Disabled = Dark ? Color.FromArgb(70, 70, 76) : Color.FromArgb(214, 210, 204);

    private readonly FlowLayoutPanel tabs = new() { AutoSize = true, WrapContents = true, Margin = Padding.Empty, BackColor = Color.Transparent };
    private readonly FlowLayoutPanel list = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = Bg };
    private readonly Label status = new() { AutoSize = true, ForeColor = Muted, Margin = new Padding(0, 6, 0, 0) };
    private readonly ProgressBar progress = new() { Visible = false };
    private readonly Button btnAll = new(), btnRefresh = new(), btnFb = new();
    private readonly CheckBox chkAuto = new() { AutoSize = true, Text = L.S("auto"), Checked = Registry2.AutoUpdate, Margin = new Padding(0, 6, 0, 0) };

    private Catalog catalog = new();
    private string? currentCat;
    private readonly List<Row> rows = new();
    private bool busy;
    private bool assistantSnapshotReady;
    private readonly bool startedByUpdate;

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

    public MainForm(bool afterSelfUpdate)
    {
        startedByUpdate = afterSelfUpdate;
        Text = L.S("title");
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Font = new Font("Segoe UI", 10F);
        BackColor = Bg;
        ForeColor = Ink;
        MinimumSize = new Size(1000, 460);
        Size = new Size(1100, 660);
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
        titles.Controls.Add(new Label { Text = L.S("subtitle") + " · " + L.S("version", App.Version), AutoSize = true, ForeColor = Muted });
        var site = new LinkLabel { Text = L.S("website"), AutoSize = true, Anchor = AnchorStyles.Right, LinkColor = Accent };
        site.LinkClicked += (_, _) => OpenUrl("https://jkusa87-art.github.io/");
        // wybór języka i motywu: dwa małe okrągłe przyciski (flaga języka, ikona motywu); zmiana uruchamia Menedżera ponownie
        var tips = new ToolTip();
        var assistantTitle = Paker.Core.Assistant.AssistantWords.For(L.Lang).Title;
        var assistantBtn = new Button { Text = "AI", Size = new Size(36, 36), Margin = new Padding(0, 0, 8, 6), FlatStyle = FlatStyle.Flat, BackColor = Surface, ForeColor = Ink, AccessibleName = assistantTitle };
        assistantBtn.FlatAppearance.BorderColor = Line;
        tips.SetToolTip(assistantBtn, assistantTitle);
        assistantBtn.Click += (_, _) => ShowAssistant();
        var langBtn = new PakerRoundButton(36) { Margin = new Padding(0, 0, 8, 6), Picture = PakerFlags.Circle(L.Lang, 64, Muted, Ink), AccessibleName = L.S("language") };
        tips.SetToolTip(langBtn, L.S("language") + ": " + L.Names[L.Lang]);
        langBtn.Click += (_, _) =>
        {
            var fmenu = new ContextMenuStrip { BackColor = Surface, ForeColor = Ink, ShowImageMargin = true, ImageScalingSize = new Size(22, 22) };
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
                fmenu.Items.Add(fitem);
            }
            fmenu.Closed += (_, _) => BeginInvoke(new Action(fmenu.Dispose));
            fmenu.Show(langBtn, new Point(0, langBtn.Height));
        };
        var themeCodes = new[] { "auto", "light", "dark" };
        var themeBtn = new PakerRoundButton(36) { Margin = new Padding(0, 0, 0, 6), Picture = PakerFlags.ThemeIcon(Registry2.Theme, 64, Ink), AccessibleName = L.Pick("Motyw", "Theme") };
        tips.SetToolTip(themeBtn, Registry2.Theme == "light" ? L.Pick("Motyw: jasny", "Theme: light") : Registry2.Theme == "dark" ? L.Pick("Motyw: ciemny", "Theme: dark") : L.Pick("Motyw: jak w systemie", "Theme: follow system"));
        themeBtn.Click += (_, _) =>
        {
            if (busy) { SetStatus(L.S("busy")); return; }
            var code = themeCodes[(Math.Max(0, Array.IndexOf(themeCodes, Registry2.Theme)) + 1) % themeCodes.Length];
            Registry2.Theme = code;
            try { Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--restart") { UseShellExecute = false }); } catch { return; }
            Close();
        };
        var gearBtn = new PakerRoundButton(36) { Margin = new Padding(8, 0, 0, 6), Picture = PakerFlags.GearIcon(64, Ink), AccessibleName = L.Pick("Ustawienia", "Settings") };
        tips.SetToolTip(gearBtn, L.Pick("Ustawienia", "Settings"));
        gearBtn.Click += (_, _) =>
        {
            var gmenu = new ContextMenuStrip { BackColor = Surface, ForeColor = Ink };
            var gauto = new ToolStripMenuItem(chkAuto.Text) { Checked = chkAuto.Checked, CheckOnClick = true, BackColor = Surface, ForeColor = Ink };
            gauto.CheckedChanged += (_, _) => chkAuto.Checked = gauto.Checked;
            gmenu.Items.Add(gauto);
            var smart = new ToolStripMenuItem("Smart Scan") { BackColor = Surface, ForeColor = Ink, Enabled = !busy };
            smart.Click += async (_, _) => await SmartScanAsync();
            gmenu.Items.Add(smart);
            var reset = new ToolStripMenuItem(SText("Usuń zapisany profil", "Reset saved profile")) { Enabled = !busy };
            reset.Click += (_, _) => SetSmartProfiles(Array.Empty<string>(),false);
            gmenu.Items.Add(reset);
            var export = new ToolStripMenuItem(SText("Eksportuj zestaw aplikacji", "Export app pack")) { Enabled = !busy };
            export.Click += (_, _) => ExportSmartPack();
            gmenu.Items.Add(export);
            var import = new ToolStripMenuItem(SText("Importuj zestaw aplikacji", "Import app pack")) { Enabled = !busy };
            import.Click += async (_, _) => await ImportSmartPackAsync();
            gmenu.Items.Add(import);
            var diagnostics = new ToolStripMenuItem("Smart Hardware / Repair") { Enabled = !busy };
            diagnostics.Click += (_,_)=>ShowHardwareAndRepair();gmenu.Items.Add(diagnostics);
            var repair = new ToolStripMenuItem(SText("Smart Repair – napraw wybraną aplikację","Smart Repair – repair selected app")) { Enabled = !busy };
            repair.Click += async (_,_)=>await ShowRepairReviewAsync();gmenu.Items.Add(repair);
            var cleanup = new ToolStripMenuItem("Smart Cleanup") { Enabled = !busy };
            cleanup.Click += (_,_)=>ShowCleanupReview();gmenu.Items.Add(cleanup);
            var portable = new ToolStripMenuItem("Smart Portable") { Enabled = !busy };
            portable.Click += async (_,_)=>await ShowPortableAsync();gmenu.Items.Add(portable);
            var gsite = new ToolStripMenuItem(L.Pick("Strona programu", "Program website")) { BackColor = Surface, ForeColor = Ink };
            gsite.Click += (_, _) => { try { Process.Start(new ProcessStartInfo("https://jkusa87-art.github.io/") { UseShellExecute = true }); } catch { } };
            gmenu.Items.Add(gsite);
            gmenu.Closed += (_, _) => BeginInvoke(new Action(gmenu.Dispose));
            gmenu.Show(gearBtn, new Point(0, gearBtn.Height));
        };
        var btns = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right, Margin = Padding.Empty };
        btns.Controls.Add(assistantBtn); btns.Controls.Add(langBtn); btns.Controls.Add(themeBtn); btns.Controls.Add(gearBtn);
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
        smartSearch = new TextBox{Width=150, PlaceholderText=SText("Szukaj dla mnie","Search for me"),Visible=false,BackColor=Surface,ForeColor=Ink};
        smartSearch.TextChanged += (_,_)=>{smartQuery=smartSearch.Text;if(currentCat==SmartCategory){BuildTiles();UpdateAllButton();}};
        acts.Controls.Add(smartSearch);
        acts.Controls.Add(btnAll); acts.Controls.Add(btnFb); acts.Controls.Add(btnRefresh);
        bar.Controls.Add(tabs, 0, 0); bar.Controls.Add(acts, 1, 0);

        // stopka
        var foot = new TableLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, ColumnCount = 2, Padding = new Padding(16, 6, 16, 10), BackColor = Bg };
        foot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foot.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220));
        chkAuto.CheckedChanged += (_, _) => Registry2.AutoUpdate = chkAuto.Checked;
        progress.Dock = DockStyle.Fill; progress.Margin = new Padding(0, 9, 0, 0);
        foot.Controls.Add(chkAuto, 0, 0); foot.SetColumnSpan(chkAuto, 2);
        foot.Controls.Add(status, 0, 1); foot.Controls.Add(progress, 1, 1);

        list.Padding = new Padding(16, 4, 16, 8);
        list.Resize += (_, _) => FitRows();
        Controls.Add(list); Controls.Add(bar); Controls.Add(head); Controls.Add(foot);
        PakerAds.Attach(this, "menedzer"); // baner z programami Paker
        Shown += async (_, _) => await StartAsync();
    }

    private static void Style(Button b, bool primary)
    {
        b.AutoSize = true; b.FlatStyle = FlatStyle.Flat; b.Cursor = Cursors.Hand; b.UseVisualStyleBackColor = false;
        b.Padding = new Padding(10, 4, 10, 4); b.Margin = new Padding(0, 0, 8, 0);
        b.Font = new Font("Segoe UI Semibold", 10F);
        void paint()
        {
            var on = b.Enabled;
            b.BackColor = !on ? Disabled : primary ? Accent : Surface;
            b.ForeColor = !on ? Muted : primary ? Color.White : Ink;
            b.FlatAppearance.BorderColor = !on ? Disabled : primary ? Accent : Line;
            b.Cursor = on ? Cursors.Hand : Cursors.Default;
        }
        b.EnabledChanged += (_, _) => paint();
        paint();
    }

    private void SetStatus(string s, double? p = null)
    {
        status.Text = s;
        progress.Visible = p != null;
        if (p != null) progress.Value = (int)Math.Clamp(p.Value * 100, 0, 100);
    }

    // ───────── start: aktualizacja Menedżera, katalog, automatyczne aktualizacje ─────────
    private async Task StartAsync()
    {
        if (!startedByUpdate && await SelfUpdateAsync()) return;
        await RefreshAsync();
        if (chkAuto.Checked && rows.Any(r => r.NeedsUpdate)) await RunInstallsAsync(rows.Where(r => r.NeedsUpdate).ToList());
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
            Process.Start(new ProcessStartInfo(file, "/S /RUN") { UseShellExecute = true });
            Close();
            return true;
        }
        catch (Exception e) { if (file != null) Net.TryDeleteDownload(file); SetStatus(L.S("failed", App.Repo, Friendly(e))); return false; }
    }

    private void ShowAssistant()
    {
        if (MessageBox.Show(this, SText("Udostępnić lokalnemu asystentowi kopię katalogu, wykryte wersje i wybrane profile? Bez wysyłania danych i bez nowego skanowania.", "Share the catalogue snapshot, detected versions and selected profiles with the local assistant? No data transmission or new scan."), "Paker Assistant", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        bool ready = !busy && assistantSnapshotReady;
        var snapshot = ready ? rows.Select(r => new Paker.Assistant.Catalogue.CatalogEntry(r.App.Id, r.App.Title, r.Inst?.Version?.ToString(), r.Latest?.ToString(), r.NeedsUpdate)).ToArray() : Array.Empty<Paker.Assistant.Catalogue.CatalogEntry>();
        // Recommendations in this assistant are advice, not a hardware check or authorization to install.
        var appSnapshot = ready ? SmartApps() : Array.Empty<Paker.Intelligence.SmartApp>();
        var assistant = new Paker.Assistant.Catalogue.CatalogAssistant(L.Lang, snapshot, ready, appSnapshot, smartProfiles);
        using var dialog = new AssistantForm(assistant, L.Lang, Bg, Surface, Ink, Line);
        dialog.ShowDialog(this);
    }

    private async Task RefreshAsync()
    {
        if (busy) return;
        SetBusy(true);
        assistantSnapshotReady = false;
        SetStatus(L.S("checking"));
        try
        {
            catalog = await CatalogStore.LoadAsync();
            if (catalog.Categories.Count == 0) catalog.Categories.Add(new Category { Id = "", Name = new() { ["pl"] = L.S("catAll"), ["en"] = L.S("catAll") } });
            foreach (var a in catalog.Apps)
                if (!catalog.Categories.Any(c => c.Id == a.Category)) a.Category = catalog.Categories[0].Id;
            if (currentCat == null && smartProfiles.Length>0) currentCat=SmartCategory;
            if (currentCat != SmartCategory && (currentCat == null || !catalog.Apps.Any(a => a.Category == currentCat))) currentCat = catalog.Categories.FirstOrDefault(c => catalog.Apps.Any(a => a.Category == c.Id))?.Id ?? catalog.Categories[0].Id;

            var seen = Registry2.Seen;
            bool firstRun = seen.Count == 0;
            rows.Clear();
            foreach (var a in catalog.Apps)
                rows.Add(new Row { App = a, Inst = a.NoInstall ? null : Registry2.Find(a.UninstallKey), IconImage = a.Game != null ? Games.Icon(a.Game) : null, IsNew = !firstRun && !seen.Contains(a.Id) });
            Registry2.Seen = new HashSet<string>(seen.Concat(catalog.Apps.Select(a => a.Id)));
            BuildTabs();
            BuildTiles();

            // gry też biorą ikonę ze strony (jedno źródło); wbudowana zostaje, gdy nie ma internetu
            var webOnly = rows.Where(r => r.App.NoInstall).ToList();
            _ = Task.WhenAll(webOnly.Select(LoadIconAsync));
            var programs = rows.Where(r => !r.App.NoInstall).ToList();
            var results = await Task.WhenAll(programs.Select(async r => (r, await Net.LatestAsync(r.App.Repo))));
            foreach (var (r, (v, tag)) in results) { r.Latest = v; r.Tag = tag; r.BadRelease = tag != null && Registry2.BadTag(r.App.Id) == tag && r.Inst?.Version != null && v != null && v > r.Inst.Version; }
            await Task.WhenAll(programs.Where(r => r.Tag != null && r.Latest != null && (r.Inst == null || (r.Inst.Version != null && r.Latest > r.Inst.Version)))
                .Select(async r => r.Building = !await Net.AssetReadyAsync(r.App, r.Tag!)));
            _ = Task.WhenAll(programs.Select(LoadIconAsync));
            assistantSnapshotReady = true;
            var offline = programs.All(r => r.Latest == null);
            SetStatus(offline ? L.S("offline") : !CatalogStore.FromWeb ? L.S("catalogOffline") : programs.Any(r => r.NeedsUpdate || r.Inst == null) ? "" : L.S("allUpToDate"));
        }
        finally { SetBusy(false); }
    }

    /// <summary>Blokuje lub odblokowuje przyciski i odświeża stan wszystkich kart.</summary>
    private void SetBusy(bool on)
    {
        busy = on;
        btnRefresh.Enabled = !on;
        foreach (var r in rows) RefreshRow(r);
        UpdateAllButton();
    }

    private IEnumerable<Row> VisibleRows => currentCat==SmartCategory ? PersonalRows() : rows.Where(r => r.App.Category == currentCat);

    private void UpdateAllButton()
    {
        if(currentCat==SmartCategory){btnAll.Text="Smart Scan";btnAll.Enabled=!busy;return;}
        var upd = rows.Any(r => r.NeedsUpdate);
        var miss = VisibleRows.Any(r => r.Inst == null && r.Latest != null && !r.Building);
        btnAll.Text = upd ? L.S("updateAll") : L.S("installAll");
        btnAll.Enabled = !busy && (upd || miss);
    }

    // ───────── zakładki kategorii ─────────
    private void BuildTabs()
    {
        tabs.SuspendLayout();
        tabs.Controls.Clear();
        smartSearch.Visible=currentCat==SmartCategory;
        foreach (var c in DisplayCategories())
        {
            var b = new Button { Text = c.Id == "" ? L.S("catAll") : TextOf(c.Name), AutoSize = true, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
                Padding = new Padding(12, 3, 12, 3), Margin = new Padding(0, 0, 6, 0), Font = new Font("Segoe UI Semibold", 10F), UseVisualStyleBackColor = false, Tag = c.Id };
            var sel = c.Id == currentCat;
            b.BackColor = sel ? Ink : Surface;
            b.ForeColor = sel ? Bg : Ink;
            b.FlatAppearance.BorderColor = sel ? Ink : Line;
            b.Click += (_, _) => { currentCat = (string)b.Tag!; BuildTabs(); BuildTiles(); UpdateAllButton(); };
            tabs.Controls.Add(b);
        }
        tabs.ResumeLayout();
    }

    private static string TextOf(Dictionary<string, string> d) =>
        d.TryGetValue(L.Lang, out var s) ? s : d.TryGetValue("en", out s) ? s : d.Values.FirstOrDefault() ?? "";

    // ───────── lista programów (wiersze) ─────────
    private int RowWidth => Math.Max(Px(300), list.ClientSize.Width - list.Padding.Horizontal - (list.VerticalScroll.Visible ? 0 : 0));

    private void FitRows()
    {
        foreach (Control c in list.Controls)
        {
            if (c is TableLayoutPanel) c.Width = RowWidth;
            else if (c is FlowLayoutPanel { Tag: "grid" }) c.MaximumSize = new Size(RowWidth, 0);
        }
    }

    private void BuildTiles()
    {
        list.SuspendLayout();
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
        else foreach (var r in visible) list.Controls.Add(RowPanel(r));
        if (list.Controls.Count == 0)
            list.Controls.Add(new Label { Text = L.S("soon"), AutoSize = true, ForeColor = Muted, Margin = new Padding(Px(4), Px(16), 0, 0), Font = new Font("Segoe UI", 11F) });
        FitRows();
        list.ResumeLayout();
    }

    private Control GameTile(Row r)
    {
        var game = r.App.Game!;
        var tile = new Panel { Size = new Size(Px(168), Px(176)), BackColor = Surface, Margin = new Padding(0, 0, Px(10), Px(10)), Cursor = Cursors.Hand };
        tile.Paint += (_, e) => { using var p = new Pen(Line); e.Graphics.DrawRectangle(p, 0, 0, tile.Width - 1, tile.Height - 1); };
        var icon = new PictureBox { Size = new Size(Px(64), Px(64)), SizeMode = PictureBoxSizeMode.Zoom, Image = r.IconImage, Location = new Point((tile.Width - Px(64)) / 2, Px(12)), Cursor = Cursors.Hand };
        var name = new Label { Text = r.App.Title, AutoSize = false, TextAlign = ContentAlignment.MiddleCenter, AutoEllipsis = true, Font = new Font("Segoe UI Semibold", 10.5F),
            Location = new Point(Px(6), Px(82)), Size = new Size(tile.Width - Px(12), Px(34)), Cursor = Cursors.Hand };
        var play = RowButton(L.S("play"), true);
        play.Size = new Size(tile.Width - Px(28), Px(34)); play.Location = new Point(Px(14), Px(126)); play.Margin = Padding.Empty;
        async void start()
        {
            try { await Games.StartAsync(game); }
            catch (Exception e) { SetStatus(L.S("failed", r.App.Title, Friendly(e))); }
        }
        foreach (Control c in new Control[] { play, icon, name, tile }) c.Click += (_, _) => start();
        tile.Controls.AddRange(new Control[] { icon, name, play });
        r.Panel = tile; r.Icon = icon;
        return tile;
    }

    private Control RowPanel(Row r)
    {
        var row = new TableLayoutPanel
        {
            Width = RowWidth, Height = Px(92), ColumnCount = 4, RowCount = 1, BackColor = Surface,
            Margin = new Padding(0, 0, 0, Px(8)), Padding = new Padding(Px(12), Px(8), Px(12), Px(8))
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Px(64)));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Px(170)));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        row.Paint += (_, e) => { using var p = new Pen(Line); e.Graphics.DrawRectangle(p, 0, 0, row.Width - 1, row.Height - 1); };
        r.Panel = row;

        r.Icon = new PictureBox { Size = new Size(Px(52), Px(52)), SizeMode = PictureBoxSizeMode.Zoom, Anchor = AnchorStyles.Left, Image = r.IconImage, Cursor = Cursors.Hand };

        var info = new TableLayoutPanel { ColumnCount = 1, RowCount = 3, Dock = DockStyle.Fill, Margin = Padding.Empty };
        info.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        info.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        info.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        info.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var nameRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        var name = new Label { Text = r.App.Title, AutoSize = true, Font = new Font("Segoe UI Semibold", 11.5F), Margin = new Padding(0, 0, Px(6), 0), Cursor = Cursors.Hand };
        r.Badge = new Label { Text = L.S("new"), AutoSize = true, BackColor = Accent, ForeColor = Color.White, Padding = new Padding(Px(5), 1, Px(5), 1), Margin = new Padding(0, Px(3), 0, 0), Visible = r.IsNew, Font = new Font("Segoe UI Semibold", 8.5F) };
        nameRow.Controls.Add(name); nameRow.Controls.Add(r.Badge);
        info.Controls.Add(nameRow, 0, 0);
        info.Controls.Add(new Label { Text = r.App.Text(r.App.Tagline), AutoSize = false, AutoEllipsis = true, Dock = DockStyle.Fill, Height = Px(20), ForeColor = Accent, Font = new Font("Segoe UI Semibold", 9F), Margin = Padding.Empty }, 0, 1);
        info.Controls.Add(new Label { Text = r.App.Text(r.App.Description), AutoSize = false, AutoEllipsis = true, Dock = DockStyle.Fill, ForeColor = Muted, Font = new Font("Segoe UI", 9F), Margin = Padding.Empty }, 0, 2);
        info.RowStyles[1] = new RowStyle(SizeType.Absolute, Px(20));

        r.Status = new Label { AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Font = new Font("Segoe UI", 9F) };

        var btns = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right, Margin = Padding.Empty };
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
            btns.Controls.Add(play);
            row.Controls.Add(r.Icon, 0, 0); row.Controls.Add(info, 1, 0); row.Controls.Add(r.Status, 2, 0); row.Controls.Add(btns, 3, 0);
            return row;
        }
        // kolejność: Otwórz online · [Aktualizuj / Uruchom / Zainstaluj] · Odinstaluj
        r.BtnMain = RowButton(L.S("install"), true);
        r.BtnMain.Click += async (_, _) =>
        {
            if (busy) return;
            if (r.NeedsUpdate || r.Inst == null) await RunInstallsAsync(new[] { r });
            else Launch(r);
        };
        // „Otwórz online” jest zawsze (żeby przyciski były w tym samym miejscu we wszystkich wierszach); bez wersji online – wyszarzony
        r.BtnWeb = RowButton(L.S("openOnline"), false);
        r.BtnWeb.Width = Px(128);
        r.BtnWeb.Enabled = !string.IsNullOrWhiteSpace(r.App.Web);
        r.BtnWeb.Click += (_, _) => { try { Process.Start(new ProcessStartInfo(r.App.Web!) { UseShellExecute = true }); } catch { } };
        btns.Controls.Add(r.BtnWeb);
        btns.Controls.Add(r.BtnMain);
        r.BtnUninstall = RowButton(L.S("uninstall"), false);
        r.BtnUninstall.Click += async (_, _) => await UninstallAsync(r);
        r.BtnUninstall.Margin = Padding.Empty;
        btns.Controls.Add(r.BtnUninstall);
        // kliknięcie nazwy lub ikony uruchamia zainstalowany program
        foreach (Control c in new Control[] { r.Icon, name }) c.Click += (_, _) => { if (r.Inst != null && !busy) Launch(r); };
        row.Controls.Add(r.Icon, 0, 0); row.Controls.Add(info, 1, 0); row.Controls.Add(r.Status, 2, 0); row.Controls.Add(btns, 3, 0);
        RefreshRow(r);
        return row;
    }

    private Button RowButton(string text, bool primary)
    {
        var b = new Button { Text = text, AutoSize = false, Size = new Size(Px(104), Px(34)), Margin = new Padding(0, 0, Px(8), 0) };
        Style(b, primary);
        b.AutoSize = false; b.Size = new Size(Px(104), Px(34)); b.Padding = Padding.Empty;
        return b;
    }

    private void RefreshRow(Row r)
    {
        if (r.BtnMain == null || r.BtnMain.IsDisposed) return;
        var inst = r.Inst;
        r.BtnMain.Text = r.NeedsUpdate ? L.S("update") : inst != null ? L.S("open") : L.S("install");
        r.BtnUninstall.Enabled = inst?.UninstallCmd is { Length: > 0 } && !busy;
        r.BtnMain.Enabled = !busy && (inst != null || (r.Latest != null && !r.Building));
        if (inst == null)
        {
            r.Status.ForeColor = Muted;
            r.Status.Text = r.App.NoInstall ? L.S("webOnlyStatus") : r.Building ? L.S("building", r.Latest) : r.Latest != null ? L.S("notInstalled", r.Latest) : L.S("notInstalledNoNet");
        }
        else
        {
            var v = inst.Version?.ToString() ?? "?";
            r.Status.ForeColor = r.NeedsUpdate || r.BadRelease ? Accent : Muted;
            r.Status.Text = r.BadRelease ? L.S("badVersion", v, r.Latest!) : r.Latest == null ? L.S("installedOnly", v) : r.Building ? L.S("building", r.Latest) : r.NeedsUpdate ? L.S("updateAvail", v, r.Latest) : L.S("upToDate", v);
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
    private async Task UninstallAsync(Row r)
    {
        if (r.Inst?.UninstallCmd is not { Length: > 0 } cmd) return;
        if (MessageBox.Show(this, L.S("confirmUninstall", r.App.Name), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        SetBusy(true);
        try
        {
            var (exe, args) = SplitCommand(cmd);
            await Setup.RunAsync(exe, args);
            SetStatus(L.S("done"));
        }
        catch (Exception e) { SetStatus(L.S("failed", r.App.Name, Friendly(e))); }
        r.Inst = Registry2.Find(r.App.UninstallKey);
        SetBusy(false);
    }

    private async Task InstallAllAsync()
    {
        if(currentCat==SmartCategory){await SmartScanAsync();return;}
        // najpierw aktualizacje; gdy wszystko aktualne – instalacja brakujących programów z bieżącej zakładki
        var todo = rows.Where(r => r.NeedsUpdate).ToList();
        if (todo.Count == 0) todo = VisibleRows.Where(r => r.Inst == null && r.Latest != null && !r.Building).ToList();
        await RunInstallsAsync(todo);
    }

    private async Task RunInstallsAsync(IEnumerable<Row> todo)
    {
        if (busy) { SetStatus(L.S("busy")); return; }
        SetBusy(true);
        var errors = new List<string>();
        try
        {
            foreach (var r in todo)
            {
                if (r.Tag == null) continue;
                int? exit = null;
                string? file = null;
                try
                {
                    var name = r.App.Asset.Replace("{version}", r.Tag.TrimStart('v', 'V'));
                    file = await Net.DownloadAsync(r.App.Repo, r.Tag, name, new Progress<double>(p => SetStatus(L.S("downloading", r.App.Name, (int)(p * 100)), p)));
                    SetStatus(L.S("installing", r.App.Name));
                    exit = await Setup.RunAsync(file, "/S");
                    if (exit != 0) throw new IOException(L.Pick("Instalator zakończył się kodem: ", "Installer exited with code: ") + exit);
                }
                catch (Exception e) { errors.Add(L.S("failed", r.App.Name, Friendly(e))); }
                finally { if (file != null) Net.TryDeleteDownload(file); }
                r.Inst = Registry2.Find(r.App.UninstallKey);
                // instalator skończył bez błędu, a wersja nadal starsza niż w wydaniu → nie proponuj go w kółko
                r.BadRelease = exit == 0 && r.Inst?.Version != null && r.Latest != null && r.Latest > r.Inst.Version;
                if (r.BadRelease)
                {
                    Registry2.SetBadTag(r.App.Id, r.Tag);
                    errors.Add(L.S("badRelease", r.App.Name, r.Latest!, r.Inst!.Version!));
                }
                else if (exit==0 && !Paker.Intelligence.SmartRepair.InstalledVersionConfirmed(exit,r.Latest,r.Inst?.Version))
                    errors.Add(SText("Instalator zakończył pracę, ale nie potwierdzono wersji: ","Installer exited, but installed version was not confirmed: ")+r.App.Title);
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

    private void Launch(Row r)
    {
        var p = r.Inst?.ExePath;
        if (p != null && Directory.Exists(p)) p = Path.Combine(p, r.App.Exe);
        if (p == null || !File.Exists(p)) { SetStatus(L.S("cannotOpen", r.App.Name)); return; }
        try { Process.Start(new ProcessStartInfo(p) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(p)! }); }
        catch (Exception e) { SetStatus(L.S("failed", r.App.Name, Friendly(e))); }
    }

    // ───────── Prześlij uwagi: zrzut okna + dane techniczne, wysyłka przez Gmail lub GitHub ─────────
    private void OpenFeedback()
    {
        Bitmap? shot = null;
        try { shot = new Bitmap(Width, Height); using var g = Graphics.FromImage(shot); g.CopyFromScreen(Location, Point.Empty, Size); }
        catch { shot?.Dispose(); shot = null; }
        var targets = new List<(string Name, string Repo)> { (L.S("title"), "jkusa87-art/Paker-Menedzer") };
        foreach (var r in rows) targets.Add((r.App.Title, r.App.Repo));
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("- Menedżer: wersja " + App.Version);
        sb.AppendLine("- System: " + System.Runtime.InteropServices.RuntimeInformation.OSDescription + " (" + (Environment.Is64BitOperatingSystem ? "x64" : "x86") + ")");
        sb.AppendLine("- Język interfejsu: " + L.Lang);
        sb.AppendLine("- Programy:");
        foreach (var r in rows)
        {
            var st = r.App.Game != null ? "gra online" : r.App.NoInstall ? "tylko online" : r.Inst == null ? "nie zainstalowano" : "zainstalowano " + (r.Inst.Version?.ToString() ?? "?");
            sb.AppendLine("  - " + r.App.Title + ": " + st + (r.Latest != null && !r.App.NoInstall ? ", najnowsza " + r.Latest : ""));
        }
        using var f = new FeedbackForm(targets, sb.ToString().TrimEnd(), status.Text, shot);
        f.ShowDialog(this);
    }

    private static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }
}
