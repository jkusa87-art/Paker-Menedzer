using System.Diagnostics;
using System.Net;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;

namespace Paker.Menedzer.Linux;

internal sealed class MainWindow : Window, IPulpitHost
{
    private static readonly IBrush Accent = Brush("#f97316"), OnAccent = Brush("#160c03");
    // bez samoczynnych przekierowań: ReleaseIntegrity sprawdza każdy adres
    private readonly HttpClient _http = new(new SocketsHttpHandler { AllowAutoRedirect = false, AutomaticDecompression = DecompressionMethods.All, ConnectTimeout = TimeSpan.FromSeconds(15) }) { Timeout = TimeSpan.FromMinutes(35) };
    private readonly StackPanel _groups = new() { Spacing = 10, Margin = new Thickness(20, 4, 20, 20) };
    private readonly WrapPanel _tabs = new() { VerticalAlignment = VerticalAlignment.Top };
    private readonly Grid _body = new() { RowDefinitions = new("Auto,*"), ColumnDefinitions = new("Auto,*"), MaxWidth = 1280 };
    private readonly List<(Button Tab, Control Head)> _marks = new();
    private readonly ScrollViewer _scroll = new();
    private readonly TextBox _search = new() { Width = 240, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    private readonly ProgressBar _bar = new() { Minimum = 0, Maximum = 1, Width = 180, IsVisible = false };
    private readonly Dictionary<string, Bitmap> _icons = new();
    private readonly Dictionary<string, List<Image>> _waiting = new();
    private readonly SemaphoreSlim _icon = new(6);
    private Catalog? _catalog;
    private string? _busy;

    public MainWindow()
    {
        Width = 1240; Height = 780; MinWidth = 520; MinHeight = 420;
        Icon = new WindowIcon(new Bitmap(new MemoryStream(Logo())));
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("Paker-Menedzer-Linux/" + Program.Version);
        _search.TextChanged += (_, _) => Fill();
        ActualThemeVariantChanged += (_, _) => { Background = Brush(Dark ? "#0b101b" : "#f6f7fa"); if (_catalog != null) Refresh(); _pulpit?.Restyle(); };
        Closed += (_, _) => _pulpit?.Dispose();
        Closing += async (_, e) =>
        {
            // odszyfrowana kopia otwarta w innym programie: najpierw pytamy
            if (_leave || _pulpit == null || e.CloseReason == WindowCloseReason.OSShutdown || _pulpit.Vaults.ReadyToExit()) return;
            e.Cancel = true; if (await Ask(L.Pick("Plik z Sejfu jest jeszcze otwarty w innym programie. Zamknij go najpierw, bo inaczej jego niezaszyfrowana kopia zostanie na dysku do następnego otwarcia Sejfu. Zamknąć Menedżera mimo to?", "A file from the vault is still open in another program. Close it first, otherwise its unencrypted copy will stay on the disk until the vault is opened again. Close the manager anyway?"), L.Pick("Zamknij", "Close"))) { _leave = true; Close(); }
        };
        Build();
        Opened += async (_, _) =>
        {
            try { Installer.Settle(Logo()); } catch (Exception e) { Console.Error.WriteLine(e.Message); }
            await Load();
        };
    }

    private static IBrush Brush(string c) => new SolidColorBrush(Color.Parse(c));
    private static byte[] Logo() { using var s = AssetLoader.Open(new Uri("avares://paker-menedzer/Assets/menedzer.png")); using var m = new MemoryStream(); s.CopyTo(m); return m.ToArray(); }
    private bool Dark => ActualThemeVariant == ThemeVariant.Dark;

    private void Build()
    {
        _pulpit?.Dispose(); if (_pulpit != null) _body.Children.Remove(_pulpit); _pulpit = null;
        if (FullScreen) ToggleFullScreen(); _onPulpit = false; _body.Children.Clear();
        Title = L.T("name"); Background = Brush(Dark ? "#0b101b" : "#f6f7fa");
        _search.Watermark = L.T("search");
        foreach (Control c in new Control[] { _search, _tabs, _scroll, _body, _status, _bar }) (c.Parent as Panel)?.Children.Remove(c);
        var gear = new Button { Content = new PakerGlyph("gear", 20), Width = 36, Height = 36, CornerRadius = new CornerRadius(18), Padding = new Thickness(0), HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center };
        ToolTip.SetTip(gear, L.T("settings")); gear.Click += async (_, _) => await Settings();
        var head = new Grid { ColumnDefinitions = new("Auto,*,Auto,Auto"), MaxWidth = 1280, Margin = new Thickness(20, 14, 20, 12), ColumnSpacing = 14 };
        Add(head, 0, new Image { Source = new Bitmap(new MemoryStream(Logo())), Width = 44, Height = 44 });
        Add(head, 1, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { new TextBlock { Text = L.T("name"), FontSize = 20, FontWeight = FontWeight.Bold, TextTrimming = TextTrimming.CharacterEllipsis }, new TextBlock { Text = L.T("tag"), FontSize = 13, Opacity = .7, TextTrimming = TextTrimming.CharacterEllipsis } } });
        Add(head, 2, _search); Add(head, 3, gear);
        _scroll.Content = _groups;
        _body.Children.Add(_tabs); _body.Children.Add(_scroll);
        _body.SizeChanged -= Resized; _body.SizeChanged += Resized;
        _scroll.ScrollChanged -= Scrolled; _scroll.ScrollChanged += Scrolled;
        Arrange();
        var state = new Grid { ColumnDefinitions = new("*,Auto"), MaxWidth = 1280, Margin = new Thickness(20, 6), MinHeight = 30 };
        Add(state, 0, _status); Add(state, 1, _bar);
        var ads = PakerAds.Create("menedzer");
        var mail = new Button { Content = "✉  " + L.T("feedback"), Margin = new Thickness(6, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
        mail.Click += (_, _) => Browse($"https://pakersoft.com/feedback/index.html#app=menedzer&version={Program.Version}&platform=linux&lang={L.Language}");
        var foot = new Grid { ColumnDefinitions = new("*,Auto") };
        Add(foot, 0, ads); Add(foot, 1, mail);
        var root = new Grid { RowDefinitions = new("Auto,*,Auto,Auto") };
        var rows = new Control[] { head, _body, state, new Border { BorderThickness = new Thickness(0, 1, 0, 0), BorderBrush = Brush("#40808080"), Child = foot } };
        _chrome = new[] { head, rows[2], rows[3], _tabs };
        for (var i = 0; i < rows.Length; i++) { Grid.SetRow(rows[i], i); root.Children.Add(rows[i]); }
        Content = root;
    }

    private void Resized(object? sender, SizeChangedEventArgs e) { Arrange(); FitTiles(); }
    private void Scrolled(object? sender, ScrollChangedEventArgs e) => Mark();

    // jak na pakersoft.com: w szerokim oknie stałe menu kategorii po lewej, w wąskim rząd przycisków nad listą
    private const double MenuWidth = 220;
    private double BodyWidth => Math.Min(1280, _body.Bounds.Width > 0 ? _body.Bounds.Width : Width);
    private bool Side => BodyWidth >= 860 && !_onPulpit;

    // ───────── Pulpit Paker ─────────
    private Pulpit? _pulpit; private bool _onPulpit, _leave; private Control[] _chrome = Array.Empty<Control>(); private WindowState _beforeFull;
    private List<AppEntry> _installed = new(); private string _shown = "";
    IReadOnlyList<AppEntry> IPulpitHost.InstalledApps => _installed;
    string IPulpitHost.CategoryOf(AppEntry app) => _catalog?.Sections.FirstOrDefault(s => s.Id == app.Section) is { } s ? AppEntry.Pick(s.Name) : L.T("installed");
    Bitmap? IPulpitHost.IconOf(string id) => _icons.GetValueOrDefault(id);
    public bool FullScreen { get; private set; }

    /// <summary>Pulpit (i jego folder na dysku) powstaje dopiero przy pierwszym otwarciu.</summary>
    private void ShowPulpit(bool on)
    {
        if (on && _pulpit == null)
        {
            try { _pulpit = new Pulpit(this); _body.Children.Add(_pulpit); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _status.Text = Pulpit.Explain(e); return; }
        }
        _onPulpit = on; if (!on && FullScreen) ToggleFullScreen();
        _body.MaxWidth = on ? double.PositiveInfinity : 1280; _scroll.IsVisible = !on; if (_pulpit != null) { _pulpit.IsVisible = on; if (on) _pulpit.Focus(); }
        Arrange();
    }

    public void ToggleFullScreen()
    {
        if (!FullScreen && !_onPulpit) return;
        FullScreen = !FullScreen; foreach (var c in _chrome) c.IsVisible = !FullScreen;
        if (FullScreen) { _beforeFull = WindowState; WindowState = WindowState.FullScreen; } else WindowState = _beforeFull == WindowState.FullScreen ? WindowState.Normal : _beforeFull;
    }

    private void Arrange()
    {
        var side = Side;
        _tabs.Orientation = side ? Orientation.Vertical : Orientation.Horizontal;
        _tabs.Width = side ? MenuWidth : double.NaN;
        _tabs.Margin = side ? new Thickness(20, 18, 0, 0) : new Thickness(12, 0);
        Grid.SetColumn(_tabs, 0); Grid.SetRow(_tabs, 0); Grid.SetRowSpan(_tabs, side ? 2 : 1); Grid.SetColumnSpan(_tabs, side ? 1 : 2);
        Grid.SetColumn(_scroll, side ? 1 : 0); Grid.SetRow(_scroll, side ? 0 : 1); Grid.SetRowSpan(_scroll, side ? 2 : 1); Grid.SetColumnSpan(_scroll, side ? 1 : 2);
        if (_pulpit != null) { Grid.SetColumn(_pulpit, 0); Grid.SetRow(_pulpit, 1); Grid.SetColumnSpan(_pulpit, 2); }
        foreach (var (tab, _) in _marks) { tab.Width = side ? MenuWidth : double.NaN; tab.Margin = side ? new Thickness(0, 0, 0, 2) : new Thickness(0, 0, 4, 4); }
        Mark();
    }

    /// <summary>Podświetla w menu kategorię, którą właśnie widać.</summary>
    private void Mark()
    {
        if (_marks.Count == 0) return;
        var first = _marks[0].Head is PulpitMark ? 1 : 0; // zakładka Pulpitu nie ma swojego nagłówka na liście
        var end = _scroll.Offset.Y > 0 && _scroll.Offset.Y + _scroll.Viewport.Height >= _scroll.Extent.Height - 2;
        var now = _onPulpit ? 0 : end ? _marks.Count - 1 : Math.Max(first, _marks.FindLastIndex(m => m.Head is not PulpitMark && m.Head.Bounds.Top <= _scroll.Offset.Y + 60));
        for (var i = 0; i < _marks.Count; i++)
        {
            var on = i == now; var t = _marks[i].Tab;
            t.Background = on ? Brush(Dark ? "#33f97316" : "#fff0e2") : Brushes.Transparent;
            t.Foreground = on ? Brush(Dark ? "#fdba74" : "#b43a0c") : Brush(Dark ? "#c3ccda" : "#45546c");
            t.BorderBrush = on ? Accent : Brushes.Transparent;
            // Fluent pod myszą bierze własne kolory; wybrana kategoria ma zostać pomarańczowa
            foreach (var k in new[] { "PointerOver", "Pressed" })
            {
                t.Resources["ButtonBackground" + k] = on ? t.Background : Brush("#1f808080");
                t.Resources["ButtonForeground" + k] = t.Foreground; t.Resources["ButtonBorderBrush" + k] = t.BorderBrush;
            }
        }
    }
    private static void Add(Grid g, int column, Control c) { Grid.SetColumn(c, column); g.Children.Add(c); }

    private async Task Load()
    {
        _status.Text = L.T("loading");
        try { _catalog = await Catalog.LoadAsync(_http); }
        catch (Exception e) { Console.Error.WriteLine(e.Message); _status.Text = L.T("offline"); return; }
        Fill();
        _status.Text = L.T(_catalog.Online ? "fresh" : "offline");
        if (!_catalog.Online) return;
        foreach (var app in _catalog.Apps.Where(a => Installer.HasUpdate(_catalog, a.Id)).ToList()) await Install(app);   // aktualizacje same, jak w Menedżerze na Windows
        try { if (await Installer.UpdateSelf(_http, Program.Version)) _status.Text = L.T("selfReady"); }
        catch (Exception e) { Console.Error.WriteLine(e.Message); }
    }

    private void Fill()
    {
        if (_catalog is not { } c) return;
        _groups.Children.Clear(); _tabs.Children.Clear(); _marks.Clear(); _waiting.Clear();
        _installed = c.Apps.Where(a => !a.Game && Installer.Installed(a.Id) != null).ToList();
        foreach (var a in _installed) ShowIcon(a, new Image());
        var ids = string.Join(' ', _installed.Select(a => a.Id)); if (ids != _shown) { _shown = ids; _pulpit?.AppsChanged(); }
        var word = Catalog.Fold(_search.Text?.Trim() ?? "");
        if (word.Length > 0) Group(null, c.Apps.Where(a => a.Search.Contains(word)));
        else
        {
            var desk = Tab(L.Pick("Pulpit Paker (wersja testowa)", "Paker Desktop (test version)"), new PulpitMark()); desk.Click += (_, _) => ShowPulpit(true);
            Group(L.T("installed"), c.Apps.Where(a => Installer.Installed(a.Id) != null));
            foreach (var s in c.Sections) Group(AppEntry.Pick(s.Name), c.Apps.Where(a => a.Section == s.Id));
        }
        if (word.Length > 0 && _onPulpit) ShowPulpit(false); // szukanie w nagłówku dotyczy listy programów
        _tabs.IsVisible = word.Length == 0 && !FullScreen;
        Arrange();
        if (_groups.Children.Count == 0) _groups.Children.Add(new TextBlock { Text = L.T("empty"), Margin = new Thickness(0, 20) });
    }

    /// <summary>Miejsce zakładki Pulpitu wśród kategorii.</summary>
    private sealed class PulpitMark : Control { }

    private Button Tab(string title, Control head)
    {
        var tab = new Button { Content = new TextBlock { Text = title, TextWrapping = TextWrapping.Wrap }, FontWeight = FontWeight.SemiBold, FontSize = 15, Padding = new Thickness(12, 9), CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(3, 0, 0, 0), HorizontalContentAlignment = HorizontalAlignment.Left };
        ToolTip.SetTip(tab, title); _marks.Add((tab, head)); _tabs.Children.Add(tab); return tab;
    }

    private void Group(string? title, IEnumerable<AppEntry> apps)
    {
        var list = apps.ToList();
        if (list.Count == 0) return;
        if (title != null)
        {
            var head = new TextBlock { Text = title, FontSize = 20, FontWeight = FontWeight.Bold, Margin = new Thickness(0, 14, 0, 2) };
            Tab(title, head).Click += (_, _) => { if (_onPulpit) { ShowPulpit(false); UpdateLayout(); } _scroll.Offset = new Vector(0, head.Bounds.Top); };
            _groups.Children.Add(head);
        }
        var tiles = new UniformGrid { Tag = list[0].Game, Margin = new Thickness(-Gap / 2, 0), Columns = Columns(list[0].Game) };
        foreach (var a in list) tiles.Children.Add(Card(a));
        _groups.Children.Add(tiles);
    }

    // układ jak na pakersoft.com: treść najwyżej 1280 px na środku okna, trzy kafle obok siebie, w wąskim oknie dwa albo jeden
    private const double Gap = 16;
    private double RowWidth => BodyWidth - 40 - (Side ? MenuWidth + 20 : 0);
    private int Columns(bool games) => games ? Math.Clamp((int)(RowWidth / 240), 1, 5) : RowWidth >= 900 ? 3 : RowWidth >= 620 ? 2 : 1;
    private void FitTiles() { foreach (var g in _groups.Children.OfType<UniformGrid>()) g.Columns = Columns(g.Tag is true); }

    /// <summary>Ciemny motyw: granat okna podbarwiony barwą programu (na stronie color-mix).</summary>
    private static Color Tint(int hue, double part)
    {
        var c = HslColor.ToRgb(hue, .75, .45);
        byte Mix(int a, int b) => (byte)Math.Round(a + (b - a) * part);
        return Color.FromRgb(Mix(20, c.R), Mix(27, c.G), Mix(42, c.B));
    }

    private static string Upper(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];

    private Control Card(AppEntry a)
    {
        var have = a.Game ? null : Installer.Installed(a.Id);
        var update = have != null && Installer.HasUpdate(_catalog!, a.Id);
        var picture = new Image { Width = a.Game ? 56 : 92, Height = a.Game ? 56 : 92 };
        ShowIcon(a, picture);
        var main = new Button { Content = L.T(a.Game ? "play" : have == null ? "install" : update ? "update" : "open"), CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 6), IsEnabled = _busy == null || a.Game || have != null && !update, FontWeight = FontWeight.SemiBold };
        if (have == null || update) { main.Background = Accent; main.Foreground = OnAccent; }
        main.Click += async (_, _) => { if (a.Game) Browse(a.Web!); else if (have == null || update) await Install(a); else Start(a); };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 8, 0, 0), Children = { main } };
        if (have != null)
        {
            var del = new Button { Content = L.T("remove"), Background = Brushes.Transparent, IsEnabled = _busy == null };
            del.Click += async (_, _) => await Remove(a);
            row.Children.Add(del);
        }
        var title = new TextBlock { TextWrapping = TextWrapping.Wrap, MaxLines = 3, TextTrimming = TextTrimming.CharacterEllipsis, FontSize = a.Game ? 15 : 18, FontWeight = FontWeight.Bold, };
        title.Inlines!.Add(new Run(a.Title.EndsWith(" by Paker") ? a.Title[..^9] : a.Title));
        if (a.Title.EndsWith(" by Paker") && a.Title != "Paker by Paker") title.Inlines.Add(new Run(" by\u00a0Paker") { FontSize = 12.5, FontWeight = FontWeight.Normal }); // jak na stronie: mniejszą, lżejszą czcionką
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { title } };
        if (!a.Game) text.Children.Add(new TextBlock { Text = Upper(AppEntry.Pick(a.Tagline)) + (have != null ? "  ·  " + have.Value.Version : ""), TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 13, Opacity = .75 });
        text.Children.Add(row);
        var g = new Grid { ColumnDefinitions = new("Auto,*"), ColumnSpacing = 14 };
        Add(g, 0, picture); Add(g, 1, text);
        return new Border
        {
            Height = a.Game ? 96 : 164, Margin = new Thickness(Gap / 2), Padding = new Thickness(16, a.Game ? 16 : 8), CornerRadius = new CornerRadius(16), Child = g,
            Background = new LinearGradientBrush { StartPoint = RelativePoint.TopLeft, EndPoint = RelativePoint.BottomRight, GradientStops = { new GradientStop(Dark ? Tint(a.Hue, .38) : HslColor.ToRgb(a.Hue, .62, .92), 0), new GradientStop(Dark ? Tint(a.Hue, .14) : HslColor.ToRgb(a.Hue, .62, .84), 1) } },
        };
    }

    // ikony ze strony, z pamięcią na dysku --------------------------------------
    private static string IconFile(AppEntry a) => Path.Combine(Store.Cache, "ikony", a.Id + "-" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(a.Icon)))[..8] + ".png");

    private void ShowIcon(AppEntry a, Image target)
    {
        if (_icons.TryGetValue(a.Id, out var ready)) { target.Source = ready; return; }
        if (_waiting.TryGetValue(a.Id, out var list)) { list.Add(target); return; }
        _waiting[a.Id] = list = new() { target };
        _ = Task.Run(async () =>
        {
            await _icon.WaitAsync();
            try
            {
                var bytes = await IconBytes(a);
                var bitmap = bytes == null ? null : Bitmap.DecodeToWidth(new MemoryStream(bytes), 144);
                if (bitmap != null) Dispatcher.UIThread.Post(() => { _icons[a.Id] = bitmap; foreach (var i in list) i.Source = bitmap; if (_installed.Any(x => x.Id == a.Id)) _pulpit?.RefreshAll(); });
            }
            catch (Exception e) { Console.Error.WriteLine(a.Id + ": " + e.Message); }
            finally { _icon.Release(); }
        });
    }

    private async Task<byte[]?> IconBytes(AppEntry a)
    {
        var file = IconFile(a);
        var old = File.Exists(file) ? await File.ReadAllBytesAsync(file) : null;
        // raz dziennie sprawdzamy, czy pod tym samym adresem nie ma nowej ikony; bez internetu zostaje poprzednia
        if (old != null && File.GetLastWriteTimeUtc(file) > DateTime.UtcNow.AddDays(-1)) return old;
        if (!Catalog.IsOurs(a.Icon)) return old;
        try
        {
            using var r = await _http.GetAsync("https://pakersoft.com" + new Uri(a.Icon).PathAndQuery, HttpCompletionOption.ResponseHeadersRead);
            var bytes = await Security.ReleaseIntegrity.ReadBoundedAsync(r.EnsureSuccessStatusCode().Content, 2 * 1024 * 1024, default);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            var temp = file + "." + Guid.NewGuid().ToString("N");
            await File.WriteAllBytesAsync(temp, bytes); File.Move(temp, file, true);
            return bytes;
        }
        catch when (old != null) { return old; }
    }

    // czynności --------------------------------------------------------------------
    private async Task Install(AppEntry a)
    {
        if (_busy != null || _catalog == null) return;
        _busy = a.Id; _bar.Value = 0; _bar.IsVisible = true; Refresh();
        _status.Text = string.Format(L.T("downloading"), a.Title, 0);
        try
        {
            byte[]? icon = null;
            try { icon = await IconBytes(a); } catch (Exception e) { Console.Error.WriteLine(e.Message); }
            var progress = new Progress<double>(p => { if (_busy == a.Id) { _bar.Value = p; _status.Text = string.Format(L.T("downloading"), a.Title, (int)(p * 100)); } });
            await Task.Run(() => Installer.Install(_http, _catalog, a, icon, progress));
            _busy = null; _status.Text = string.Format(L.T("done"), a.Title);
        }
        catch (Exception e) { Console.Error.WriteLine(e); _busy = null; _status.Text = string.Format(L.T(e is InvalidDataException ? "damaged" : "failed"), a.Title); }
        finally { _busy = null; _bar.IsVisible = false; Refresh(); }
    }

    private void Refresh() { var at = _scroll.Offset; Fill(); Dispatcher.UIThread.Post(() => _scroll.Offset = at, DispatcherPriority.Loaded); }

    private void Start(AppEntry a)
    {
        try { Installer.Start(a.Id); } catch (Exception e) { Console.Error.WriteLine(e.Message); _status.Text = string.Format(L.T("noStart"), a.Title); }
    }

    private async Task Remove(AppEntry a)
    {
        if (!await Ask(string.Format(L.T("removeAsk"), a.Title), L.T("remove"))) return;
        try { Installer.Remove(a.Id); _status.Text = string.Format(L.T("removed"), a.Title); } catch (Exception e) { _status.Text = e.Message; }
        Refresh();
    }

    private static void Browse(string url)
    {
        if (!Catalog.IsOurs(url)) return;
        var p = new ProcessStartInfo("xdg-open") { UseShellExecute = false }; p.ArgumentList.Add(url);
        foreach (var k in new[] { "APPIMAGE", "APPDIR", "LD_LIBRARY_PATH" }) p.Environment.Remove(k);
        try { Process.Start(p); } catch (Exception e) { Console.Error.WriteLine(e.Message); }
    }

    private Window Dialog(string title, Control body) 
    {
        var w = new Window { Title = title, SizeToContent = SizeToContent.WidthAndHeight, CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner, Icon = Icon, Content = new Border { Padding = new Thickness(24), Child = body } };
        w.KeyDown += (_, e) => { if (e.Key == Key.Escape) w.Close(); };
        return w;
    }

    private async Task<bool> Ask(string question, string yes)
    {
        var ok = new Button { Content = yes, Background = Accent, Foreground = OnAccent }; var no = new Button { Content = L.T("cancel"), IsCancel = true };
        var w = Dialog(L.T("name"), new StackPanel { Spacing = 18, MaxWidth = 420, Children = { new TextBlock { Text = question, TextWrapping = TextWrapping.Wrap }, new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right, Children = { no, ok } } } });
        var result = false; ok.Click += (_, _) => { result = true; w.Close(); }; no.Click += (_, _) => w.Close();
        await w.ShowDialog(this);
        return result;
    }

    private async Task Settings()
    {
        var themes = new UniformGrid { Columns = 3 };
        foreach (var k in new[] { "auto", "light", "dark" })
        {
            var b = new ToggleButton { Content = L.T(k), Height = 40, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, Margin = new Thickness(2), IsChecked = (Store.Get("theme") is "light" or "dark" ? Store.Get("theme") : "auto") == k };
            b.Click += (_, _) => { foreach (var x in themes.Children.OfType<ToggleButton>()) x.IsChecked = x == b; Store.Set("theme", k); App.ApplyTheme(); };
            themes.Children.Add(b);
        }
        var langs = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, Height = 40 };
        langs.Items.Add(L.T("sysLang"));
        for (var i = 0; i < L.Codes.Length; i++) langs.Items.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { new PakerGlyph("flag:" + L.Codes[i], 20), new TextBlock { Text = L.Names[i], VerticalAlignment = VerticalAlignment.Center } } });
        langs.SelectedIndex = Array.IndexOf(L.Codes, Store.Get("lang")) + 1;
        var ok = new Button { Content = L.T("ok"), IsDefault = true, HorizontalAlignment = HorizontalAlignment.Right, MinWidth = 90, HorizontalContentAlignment = HorizontalAlignment.Center };
        var site = new Button { Content = "pakersoft.com", Background = Brushes.Transparent, Foreground = Accent, Padding = new Thickness(0) }; site.Click += (_, _) => Browse("https://pakersoft.com/#linux");
        var w = Dialog(L.T("settings"), new StackPanel { Spacing = 12, Width = 360, Children = { themes, new TextBlock { Text = L.T("language"), FontWeight = FontWeight.Bold }, langs, new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { new TextBlock { Text = $"{L.T("name")} {Program.Version} · GPL v3 ·", Opacity = .7, FontSize = 12, VerticalAlignment = VerticalAlignment.Center }, site } }, ok } });
        ok.Click += (_, _) => w.Close();
        await w.ShowDialog(this);
        var code = langs.SelectedIndex <= 0 ? "" : L.Codes[langs.SelectedIndex - 1];
        if (code == Store.Get("lang")) return;
        Store.Set("lang", code); L.Init(code); Build(); Fill(); _status.Text = "";
    }
}
