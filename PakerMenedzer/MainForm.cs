using System.Diagnostics;
using System.Reflection;

namespace PakerMenedzer;

/// <summary>Główne okno: lista programów z rodziny Paker z przyciskami Zainstaluj / Aktualizuj / Uruchom.</summary>
public sealed class MainForm : Form
{
    private static readonly Color Accent = Color.FromArgb(240, 138, 36);
    private static readonly Color Bg = Color.FromArgb(247, 245, 242);
    private static readonly Color Line = Color.FromArgb(230, 226, 220);
    private static readonly Color Muted = Color.FromArgb(93, 93, 99);

    private readonly FlowLayoutPanel list = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(16, 8, 16, 8), BackColor = Bg };
    private readonly Label status = new() { AutoSize = true, ForeColor = Muted, Margin = new Padding(0, 6, 0, 0) };
    private readonly ProgressBar progress = new() { Width = 220, Height = 14, Visible = false, Margin = new Padding(12, 8, 0, 0) };
    private readonly Button btnAll = new(), btnRefresh = new();
    private readonly CheckBox chkAuto = new() { AutoSize = true, Text = L.S("auto"), Checked = Registry2.AutoUpdate, Margin = new Padding(0, 6, 0, 0) };

    private readonly List<Row> rows = new();
    private bool busy;
    private readonly bool startedByUpdate;

    private sealed class Row
    {
        public AppEntry App = null!;
        public Installed? Inst;
        public Version? Latest; public string? Tag;
        public bool IsNew;
        public Label Status = null!, Badge = null!;
        public Button Main = null!, Second = null!;
        public PictureBox Icon = null!;
        public bool NeedsUpdate => Inst?.Version != null && Latest != null && Latest > Inst.Version;
    }

    public MainForm(bool afterSelfUpdate)
    {
        startedByUpdate = afterSelfUpdate;
        Text = L.S("title");
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Font = new Font("Segoe UI", 10F);
        BackColor = Bg;
        MinimumSize = new Size(640, 480);
        Size = new Size(820, 640);
        StartPosition = FormStartPosition.CenterScreen;
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("menedzer.ico")) if (s != null) Icon = new Icon(s);

        // nagłówek
        var head = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 3, BackColor = Color.White, Padding = new Padding(16, 12, 16, 12) };
        head.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        head.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var logo = new PictureBox { Size = new Size(56, 56), SizeMode = PictureBoxSizeMode.Zoom, Margin = new Padding(0, 0, 12, 0) };
        if (Icon != null) logo.Image = new Icon(Icon, 64, 64).ToBitmap();
        var titles = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Left };
        titles.Controls.Add(new Label { Text = L.S("title"), AutoSize = true, Font = new Font("Segoe UI Semibold", 16F) });
        titles.Controls.Add(new Label { Text = L.S("subtitle") + " · " + L.S("version", App.Version), AutoSize = true, ForeColor = Muted });
        var site = new LinkLabel { Text = L.S("website"), AutoSize = true, Anchor = AnchorStyles.Right, LinkColor = Accent };
        site.LinkClicked += (_, _) => OpenUrl("https://jkusa87-art.github.io/");
        head.Controls.Add(logo, 0, 0); head.Controls.Add(titles, 1, 0); head.Controls.Add(site, 2, 0);

        // pasek akcji
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(16, 10, 16, 4), BackColor = Bg, WrapContents = true };
        Style(btnAll, primary: true); btnAll.Text = L.S("updateAll"); btnAll.Click += async (_, _) => await InstallAllAsync();
        Style(btnRefresh, primary: false); btnRefresh.Text = L.S("refresh"); btnRefresh.Click += async (_, _) => await RefreshAsync();
        bar.Controls.Add(btnAll); bar.Controls.Add(btnRefresh);

        // stopka
        var foot = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(16, 6, 16, 10), BackColor = Bg };
        chkAuto.CheckedChanged += (_, _) => Registry2.AutoUpdate = chkAuto.Checked;
        foot.Controls.Add(chkAuto);
        foot.SetFlowBreak(chkAuto, true);
        foot.Controls.Add(status); foot.Controls.Add(progress);

        Controls.Add(list); Controls.Add(bar); Controls.Add(head); Controls.Add(foot);
        list.Resize += (_, _) => FitCards();
        Shown += async (_, _) => await StartAsync();
    }

    private static void Style(Button b, bool primary)
    {
        b.AutoSize = true; b.FlatStyle = FlatStyle.Flat; b.Cursor = Cursors.Hand;
        b.Padding = new Padding(10, 4, 10, 4); b.Margin = new Padding(0, 0, 8, 0);
        b.FlatAppearance.BorderColor = primary ? Accent : Line;
        b.BackColor = primary ? Accent : Color.White;
        b.ForeColor = primary ? Color.White : Color.FromArgb(29, 29, 31);
        b.Font = new Font("Segoe UI Semibold", 10F);
    }

    private void FitCards()
    {
        var w = list.ClientSize.Width - list.Padding.Horizontal - SystemInformation.VerticalScrollBarWidth;
        foreach (Control c in list.Controls) c.Width = Math.Max(300, w);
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
        if (chkAuto.Checked && rows.Any(r => r.NeedsUpdate)) await InstallAllAsync(onlyUpdates: true);
    }

    private async Task<bool> SelfUpdateAsync()
    {
        var (ver, _) = await Net.LatestAsync(App.Repo);
        if (ver == null || ver <= App.Version) return false;
        try
        {
            SetStatus(L.S("selfUpdate", ver), 0);
            var file = await Net.DownloadAsync($"https://github.com/{App.Repo}/releases/latest/download/{App.SelfAsset}", App.SelfAsset,
                new Progress<double>(p => SetStatus(L.S("selfUpdate", ver), p)));
            // instalator po cichu podmienia program i uruchamia go ponownie (/RUN)
            Process.Start(new ProcessStartInfo(file, "/S /RUN") { UseShellExecute = true });
            Close();
            return true;
        }
        catch { SetStatus(""); return false; }
    }

    private async Task RefreshAsync()
    {
        if (busy) return;
        busy = true; btnAll.Enabled = btnRefresh.Enabled = false;
        SetStatus(L.S("checking"));
        try
        {
            var cat = await CatalogStore.LoadAsync();
            var seen = Registry2.Seen;
            bool firstRun = seen.Count == 0;
            list.SuspendLayout();
            list.Controls.Clear(); rows.Clear();
            foreach (var a in cat.Apps)
            {
                var r = new Row { App = a, Inst = Registry2.Find(a.UninstallKey), IsNew = !firstRun && !seen.Contains(a.Id) };
                rows.Add(r);
                list.Controls.Add(Card(r));
            }
            list.ResumeLayout();
            FitCards();
            Registry2.Seen = new HashSet<string>(seen.Concat(cat.Apps.Select(a => a.Id)));

            var results = await Task.WhenAll(rows.Select(async r => (r, await Net.LatestAsync(r.App.Repo))));
            foreach (var (r, (v, tag)) in results) { r.Latest = v; r.Tag = tag; RefreshRow(r); }
            _ = Task.WhenAll(rows.Select(LoadIconAsync));
            var offline = rows.All(r => r.Latest == null);
            UpdateAllButton();
            SetStatus(offline ? L.S("offline") : rows.Any(r => r.NeedsUpdate || r.Inst == null) ? "" : L.S("allUpToDate"));
        }
        finally { busy = false; btnRefresh.Enabled = true; UpdateAllButton(); }
    }

    private void UpdateAllButton()
    {
        var upd = rows.Any(r => r.NeedsUpdate);
        var miss = rows.Any(r => r.Inst == null && r.Latest != null);
        btnAll.Text = upd ? L.S("updateAll") : L.S("installAll");
        btnAll.Enabled = !busy && (upd || miss);
    }

    // ───────── karta programu ─────────
    private Control Card(Row r)
    {
        var card = new TableLayoutPanel { ColumnCount = 3, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = Color.White, Padding = new Padding(14), Margin = new Padding(0, 0, 0, 10) };
        card.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        card.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        card.Paint += (_, e) => { using var p = new Pen(Line); e.Graphics.DrawRectangle(p, 0, 0, card.Width - 1, card.Height - 1); };

        r.Icon = new PictureBox { Size = new Size(64, 64), SizeMode = PictureBoxSizeMode.Zoom, Margin = new Padding(0, 0, 14, 0) };
        var text = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Dock = DockStyle.Fill };
        var nameRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        nameRow.Controls.Add(new Label { Text = r.App.Name, AutoSize = true, Font = new Font("Segoe UI Semibold", 12.5F), Margin = new Padding(0, 0, 8, 0) });
        r.Badge = new Label { Text = L.S("new"), AutoSize = true, BackColor = Accent, ForeColor = Color.White, Padding = new Padding(6, 1, 6, 1), Margin = new Padding(0, 4, 0, 0), Visible = r.IsNew, Font = new Font("Segoe UI Semibold", 8.5F) };
        nameRow.Controls.Add(r.Badge);
        text.Controls.Add(nameRow);
        text.Controls.Add(new Label { Text = r.App.Text(r.App.Tagline), AutoSize = true, ForeColor = Accent, Font = new Font("Segoe UI Semibold", 9.5F) });
        var desc = new Label { Text = r.App.Text(r.App.Description), AutoSize = true, ForeColor = Muted, MaximumSize = new Size(420, 0) };
        text.Controls.Add(desc);
        r.Status = new Label { Text = L.S("checking"), AutoSize = true, Margin = new Padding(3, 6, 3, 0) };
        text.Controls.Add(r.Status);
        text.Resize += (_, _) => desc.MaximumSize = new Size(Math.Max(200, text.Width - 10), 0);

        var btns = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right };
        r.Main = new Button(); Style(r.Main, true); r.Main.Margin = new Padding(0, 0, 0, 6);
        r.Second = new Button(); Style(r.Second, false); r.Second.Margin = Padding.Empty;
        r.Main.Click += async (_, _) => await MainActionAsync(r);
        r.Second.Click += async (_, _) => await SecondActionAsync(r);
        btns.Controls.Add(r.Main); btns.Controls.Add(r.Second);

        card.Controls.Add(r.Icon, 0, 0); card.Controls.Add(text, 1, 0); card.Controls.Add(btns, 2, 0);
        RefreshRow(r);
        return card;
    }

    private void RefreshRow(Row r)
    {
        var inst = r.Inst;
        if (inst == null)
        {
            r.Status.Text = r.Latest != null ? L.S("notInstalled", r.Latest) : L.S("notInstalledNoNet");
            r.Main.Text = L.S("install"); r.Main.Enabled = r.Latest != null && !busy;
            r.Second.Visible = false;
        }
        else
        {
            var v = inst.Version?.ToString() ?? "?";
            r.Status.Text = r.Latest == null ? L.S("installedOnly", v) : r.NeedsUpdate ? L.S("updateAvail", v, r.Latest) : L.S("upToDate", v);
            r.Main.Text = r.NeedsUpdate ? L.S("update") : L.S("open");
            r.Main.Enabled = !busy;
            r.Second.Text = r.NeedsUpdate ? L.S("open") : L.S("uninstall");
            r.Second.Visible = true; r.Second.Enabled = !busy;
        }
    }

    private static async Task LoadIconAsync(Row r)
    {
        if (string.IsNullOrEmpty(r.App.Icon)) return;
        try
        {
            var file = Path.Combine(App.DataDir, "ikona-" + r.App.Id + ".png");
            try
            {
                var bytes = await Net.Http.GetByteArrayAsync(r.App.Icon);
                await File.WriteAllBytesAsync(file, bytes);
            }
            catch { if (!File.Exists(file)) return; }
            using var ms = new MemoryStream(await File.ReadAllBytesAsync(file));
            var img = Image.FromStream(ms);
            r.Icon.Image = new Bitmap(img);
        }
        catch { }
    }

    // ───────── akcje ─────────
    private async Task MainActionAsync(Row r)
    {
        if (r.Inst != null && !r.NeedsUpdate) { Launch(r); return; }
        await RunInstallsAsync(new[] { r });
    }

    private async Task SecondActionAsync(Row r)
    {
        if (r.NeedsUpdate) { Launch(r); return; }
        if (r.Inst?.UninstallCmd is not { Length: > 0 } cmd) return;
        if (MessageBox.Show(this, L.S("confirmUninstall", r.App.Name), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        try
        {
            var (exe, args) = SplitCommand(cmd);
            await Setup.RunAsync(exe, args);
        }
        catch (Exception e) { SetStatus(L.S("failed", r.App.Name, Friendly(e))); }
        r.Inst = Registry2.Find(r.App.UninstallKey);
        RefreshRow(r); UpdateAllButton();
    }

    private async Task InstallAllAsync(bool onlyUpdates = false)
    {
        // najpierw aktualizacje; gdy wszystko aktualne – instalacja brakujących programów
        var todo = rows.Where(r => r.NeedsUpdate).ToList();
        if (todo.Count == 0 && !onlyUpdates) todo = rows.Where(r => r.Inst == null && r.Latest != null).ToList();
        await RunInstallsAsync(todo);
    }

    private async Task RunInstallsAsync(IEnumerable<Row> todo)
    {
        if (busy) { SetStatus(L.S("busy")); return; }
        busy = true; btnAll.Enabled = btnRefresh.Enabled = false;
        foreach (var x in rows) RefreshRow(x);
        var errors = new List<string>();
        try
        {
            foreach (var r in todo)
            {
                if (r.Tag == null) continue;
                try
                {
                    var url = Net.AssetUrl(r.App, r.Tag);
                    var name = r.App.Asset.Replace("{version}", r.Tag.TrimStart('v', 'V'));
                    var file = await Net.DownloadAsync(url, name, new Progress<double>(p => SetStatus(L.S("downloading", r.App.Name, (int)(p * 100)), p)));
                    SetStatus(L.S("installing", r.App.Name));
                    await Setup.RunAsync(file, r.App.SilentArgs);
                    try { File.Delete(file); } catch { }
                }
                catch (Exception e) { errors.Add(L.S("failed", r.App.Name, Friendly(e))); }
                r.Inst = Registry2.Find(r.App.UninstallKey);
                r.Badge.Visible = false;
            }
        }
        finally
        {
            busy = false; btnRefresh.Enabled = true;
            foreach (var x in rows) RefreshRow(x);
            UpdateAllButton();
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
        if (p == null || !File.Exists(p)) return;
        try { Process.Start(new ProcessStartInfo(p) { UseShellExecute = true }); } catch { }
    }

    private static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }
}
