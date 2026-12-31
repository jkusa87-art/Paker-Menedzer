using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Paker.Desktop;

namespace Paker.Menedzer.Linux;

/// <summary>Okno folderu i kosza, szukanie, pasek zadań, pytania i wersje z Dysku.</summary>
internal sealed partial class Pulpit
{
    // ───────── okna folderów, kosza i Sejfów ─────────
    private readonly List<Okno> windows = new(); /* ostatnie = na wierzchu */ private Okno? active;

    private void OpenFolder(string dir) => Show(Okno.Rodzaj.Folder, dir);
    public void OpenVaultWindow(string dir) => Show(Okno.Rodzaj.Vault, dir);

    private void Show(Okno.Rodzaj kind, string dir)
    {
        CloseFinder();
        if (windows.FirstOrDefault(w => w.Kind == kind && w.Dir.Equals(dir, StringComparison.OrdinalIgnoreCase)) is { } open) { ClearMarks(); Activate(open); return; }
        var n = new Okno(kind, dir); var room = deskScroll.Bounds.Size; double w = Math.Min(680, room.Width - 20), h = Math.Min(430, room.Height - 20); int step = 30 * (windows.Count % 6);
        n.Place(new Rect(Math.Clamp((room.Width - w) / 2 + step, 0, Math.Max(0, room.Width - w)), Math.Clamp((room.Height - h) / 3 + step, 0, Math.Max(0, room.Height - h)), Math.Max(300, w), Math.Max(190, h)));
        n.Closed += () => Close(n); n.Minimized += () => { n.IsVisible = false; Activate(windows.LastOrDefault(x => x.IsVisible)); }; n.Activated += () => { if (active != n) { ClearMarks(); Activate(n); } }; n.Back.Click += (_, _) => Up(n);
        if (kind == Okno.Rodzaj.Vault) { n.Extra.Content = L.Pick("Zamknij Sejf", "Close the vault"); n.Extra.Click += (_, _) => Vaults.Lock(n.Dir); } else { n.Extra.Content = L.Pick("Opróżnij kosz", "Empty trash"); n.Extra.Click += (_, _) => EmptyTrash(); }
        n.Area.PointerPressed += (_, e) => { if (e.Handled) return; CloseFinder(); Activate(n); ClearMarks(); };
        n.Area.ContextRequested += (_, e) => { e.Handled = true; Activate(n); ClearMarks(); Menu(AreaMenu(n)).ShowAt(n.Area, true); };
        if (kind == Okno.Rodzaj.Vault) n.AddHandler(PointerMovedEvent, (_, _) => Vaults.Touch(), Avalonia.Interactivity.RoutingStrategies.Tunnel);
        windows.Add(n); glass.Children.Add(n); ClearMarks(); Activate(n); FillWindow(n);
    }

    private void Activate(Okno? w)
    {
        active = w; if (w != null) { w.IsVisible = true; windows.Remove(w); windows.Add(w); for (int i = 0; i < windows.Count; i++) windows[i].ZIndex = i; }
        foreach (var x in windows) x.Style(x == w); BuildTasks(); if (!pinned) Focus();
    }

    private void Close(Okno w)
    {
        if (!windows.Remove(w)) return; glass.Children.Remove(w); if (w.Kind == Okno.Rodzaj.Vault) Vaults.Lock(w.Dir); // zamknięcie okna zamyka Sejf
        Activate(windows.LastOrDefault(x => x.IsVisible));
    }

    public void VaultClosed(string dir) { foreach (var w in windows.Where(w => w.Kind == Okno.Rodzaj.Vault && w.Dir.Equals(dir, StringComparison.OrdinalIgnoreCase)).ToList()) Close(w); RefreshAll(); }
    private void Go(Okno w, string dir, string node = "") { w.Dir = dir; w.Node = node; FillWindow(w); BuildTasks(); }
    private bool CanUp(Okno w) => w.Kind == Okno.Rodzaj.Vault ? w.Node.Length > 0 : w.Kind == Okno.Rodzaj.Folder && System.IO.Path.GetDirectoryName(w.Dir) is { } p && Files.Owns(p);
    private void Up(Okno w) { if (!CanUp(w)) return; if (w.Kind == Okno.Rodzaj.Vault) Go(w, w.Dir, Vaults.Get(w.Dir)?.Find(w.Node)?.Parent ?? ""); else Go(w, System.IO.Path.GetDirectoryName(w.Dir)!); }
    private string TitleOf(Okno w) => w.Kind switch { Okno.Rodzaj.Trash => L.Pick("Kosz", "Trash"), Okno.Rodzaj.Vault => PulpitVault.Title(w.Dir) + (w.Node.Length > 0 ? " › " + Vaults.Get(w.Dir)?.PathOf(w.Node) : ""), _ => System.IO.Path.GetFileName(w.Dir) };

    private void FillWindow(Okno w)
    {
        List<Ikona> list; var marked = w.Tiles.Where(t => t.On).Select(t => t.Item.Key).ToHashSet();
        if (w.Kind == Okno.Rodzaj.Vault)
        {
            if (Vaults.Get(w.Dir) is not { } v) { Close(w); return; }
            if (w.Node.Length > 0 && v.Find(w.Node) is not { Folder: true }) w.Node = "";
            list = v.Children(w.Node).Select(x => new Ikona(x.Id, "", x.Name, x.Folder, null, null, x)).ToList();
        }
        else if (w.Kind == Okno.Rodzaj.Trash) list = Files.TrashItems().Where(t => !t.Inner).Select(t => new Ikona(t.Id, t.DataPath, t.AppId is { } a && host.InstalledApps.FirstOrDefault(x => x.Id == a) is { } app ? PulpitTapeta.Short(app.Title) : t.Name, t.IsFolder, t.AppId, t)).ToList();
        else { if (!Directory.Exists(w.Dir)) { Close(w); return; } list = Read(w.Dir); }
        w.Tiles.Clear(); w.List.Children.Clear(); foreach (var i in list) { var t = Tile(i, w); t.On = marked.Contains(i.Key); w.Tiles.Add(t); w.List.Children.Add(t); }
        w.Title.Text = TitleOf(w); w.Back.IsVisible = CanUp(w); w.Extra.IsVisible = w.Kind == Okno.Rodzaj.Vault || w.Kind == Okno.Rodzaj.Trash && list.Count > 0; w.Empty.IsVisible = list.Count == 0;
        w.Empty.Text = w.Kind == Okno.Rodzaj.Trash ? L.Pick("Kosz jest pusty.", "The trash is empty.") : w.Kind == Okno.Rodzaj.Vault && w.Node.Length == 0 ? L.Pick("Sejf jest pusty. Przeciągnij tu pliki.", "The vault is empty. Drag files here.") : L.Pick("Folder jest pusty.", "This folder is empty.");
    }

    // ───────── szukanie ─────────
    private readonly Border finder = new() { IsVisible = false, Width = 460, MaxHeight = 520, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(10), CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), Padding = new Thickness(12), BoxShadow = BoxShadows.Parse("0 10 34 0 #55000000") };
    private readonly TextBox query = new(); private readonly StackPanel results = new() { Spacing = 2 }; private List<PulpitSearch.Hit> index = new(); private CancellationTokenSource? indexing;

    private void BuildFinder()
    {
        query.Watermark = L.Pick("Szukaj programów i plików…", "Search programs and files…"); query.TextChanged += (_, _) => Find();
        query.AddHandler(KeyDownEvent, (_, e) => { if (e.Key == Key.Enter && results.Children.OfType<Button>().FirstOrDefault()?.Tag is (Action run, Action show)) { e.Handled = true; if (e.KeyModifiers.HasFlag(KeyModifiers.Control)) show(); else run(); } }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        var scroll = new ScrollViewer { Content = results, Margin = new Thickness(0, 8, 0, 0), MaxHeight = 440 }; SetRow(scroll, 1); finder.Child = new Grid { RowDefinitions = new("Auto,*"), Children = { query, scroll } };
    }

    private void StyleFinder() { finder.Background = Rys.Card; finder.BorderBrush = Rys.Line; }
    private void CloseFinder() { indexing?.Cancel(); if (finder.IsVisible) { finder.IsVisible = false; Focus(); } }

    private async void OpenFinder(string start)
    {
        if (finder.IsVisible) { CloseFinder(); return; }
        finder.IsVisible = true; query.Text = start; Find(); query.Focus(); query.CaretIndex = start.Length;
        var stop = indexing = new CancellationTokenSource(); var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        try { var list = await Task.Run(() => PulpitSearch.Index(new[] { Files.Root, System.IO.Path.GetDirectoryName(Files.Root)!, home }, 60000, stop.Token)); if (!stop.IsCancellationRequested) { index = list; Find(); } } catch (OperationCanceledException) { }
    }

    /// <summary>Bez wpisanego tekstu pokazuje zainstalowane programy, czyli działa jak menu.</summary>
    private void Find()
    {
        results.Children.Clear(); var words = PulpitSearch.Words(query.Text ?? "");
        void Add(IImage icon, string name, string about, Action run, Action? reveal = null)
        {
            void Go() { CloseFinder(); try { run(); } catch (Exception e) { Fail(e); } }
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { new TextBlock { Text = name, Foreground = Rys.Ink, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis } } };
            if (about.Length > 0) text.Children.Add(new TextBlock { Text = about, Foreground = Rys.Muted, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis });
            var g = new Grid { ColumnDefinitions = new("Auto,*"), ColumnSpacing = 10, Children = { new Image { Source = icon, Width = 32, Height = 32 }, text } }; SetColumn(text, 1);
            var b = new Button { Content = g, Tag = ((Action)Go, (Action)(() => { CloseFinder(); if (reveal == null) return; try { reveal(); } catch (Exception e) { Fail(e); } })), Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(8, 6) }; b.Click += (_, _) => Go(); results.Children.Add(b);
        }
        foreach (var a in host.InstalledApps.Where(a => words.Length == 0 || words.All(a.Search.Contains) || PulpitSearch.Score(a.Title, words) > 0)) Add(host.IconOf(a.Id) ?? Rys.FileIcon(""), PulpitTapeta.Short(a.Title), "", () => Installer.Start(a.Id));
        if (words.Length > 0)
            foreach (var h in index.Select(h => (h, s: PulpitSearch.Score(h.Name, words))).Where(p => p.s > 0).OrderByDescending(p => p.s).Take(30).Select(p => p.h))
                Add(h.IsFolder ? Rys.Folder : Rys.FileIcon(h.Name), h.Name, System.IO.Path.GetDirectoryName(h.Path) ?? "", () => { if (h.IsFolder && Files.Owns(h.Path)) OpenFolder(h.Path); else if (h.IsFolder) Installer.Open(h.Path); else OpenFile(h.Path); }, () => Reveal(h.Path));
        if (results.Children.Count == 0) results.Children.Add(new TextBlock { Text = L.Pick("Nic nie znaleziono.", "Nothing found."), Foreground = Rys.Muted, Margin = new Thickness(8) });
        else if (words.Length > 0) results.Children.Add(new TextBlock { Text = L.Pick("Enter otwiera, Ctrl+Enter pokazuje w folderze. Szukam tylko na tym komputerze.", "Enter opens, Ctrl+Enter shows in folder. Searches this computer only."), Foreground = Rys.Muted, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(8, 8, 8, 2) });
    }

    /// <summary>Plik z Pulpitu zaznacza na miejscu, inny pokazuje w menedżerze plików.</summary>
    private void Reveal(string path)
    {
        var dir = System.IO.Path.GetDirectoryName(path)!; if (!Files.Owns(path)) { Installer.Open(dir); return; }
        if (dir == Files.Root) { foreach (var w in windows) w.IsVisible = false; Activate(null); } else OpenFolder(dir);
        ClearMarks(); if (In(active).FirstOrDefault(t => t.Item.Key == System.IO.Path.GetFileName(path)) is { } t) { t.On = true; t.BringIntoView(); }
    }

    // ───────── pasek zadań ─────────
    private readonly TextBlock time = new() { TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center, FontSize = 12, Margin = new Thickness(8, 0, 4, 0) }; private Button? cloudButton; private Image? cloudImage;

    private static readonly Avalonia.Media.Imaging.Bitmap Logo = new(Avalonia.Platform.AssetLoader.Open(new Uri("avares://paker-menedzer/Assets/menedzer.png")));

    private void BuildBar()
    {
        (time.Parent as Panel)?.Children.Remove(time);
        Button Icon(IImage image, string name, Action run) { var b = new Button { Content = new Image { Source = image, Width = 22, Height = 22 }, Background = Brushes.Transparent, Width = 40, Height = 36, Padding = new Thickness(0), HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center, CornerRadius = new CornerRadius(8) }; ToolTip.SetTip(b, name); Avalonia.Automation.AutomationProperties.SetName(b, name); b.Click += (_, _) => run(); return b; }
        var start = new Button { Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { new Image { Source = Logo, Width = 24, Height = 24 }, new TextBlock { Text = "Paker", FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center } } }, Background = Rys.Accent, Foreground = Rys.OnAccent, CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 5), VerticalAlignment = VerticalAlignment.Center }; start.Click += (_, _) => StartMenu().ShowAt(start);
        var mood = Rys.Dark ? "ciemny" : "jasny"; var left = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center, Children = { start, Icon(Rys.Mini("szukaj" + mood), L.Pick("Szukaj programów i plików…", "Search programs and files…") + " (Ctrl+F)", () => OpenFinder("")) } };
        cloudButton = Icon(Rys.Cloud(Cloud?.Now ?? PulpitChmura.Mood.Off), L.Pick("Dysk Google", "Google Drive"), () => CloudMenu().ShowAt(cloudButton!)); cloudImage = (Image)cloudButton.Content!;
        var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center, Children = { cloudButton, Icon(Rys.Mini("ekran" + mood), L.Pick("Pełny ekran", "Full screen") + " (F11)", host.ToggleFullScreen), time } };
        (tasks.Parent as Panel)?.Children.Remove(tasks); SetColumn(tasks, 1); SetColumn(right, 2); bar.Child = new Grid { ColumnDefinitions = new("Auto,*,Auto"), Margin = new Thickness(10, 0), Children = { left, tasks, right } }; BuildTasks();
        time.Cursor = new Cursor(StandardCursorType.Hand); time.Foreground = Rys.Ink; Tick();
    }

    // przyciski otwartych okien w kolejności otwierania, żeby nie przeskakiwały
    private readonly UniformGrid tasks = new() { Rows = 1, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(10, 0) };
    private void BuildTasks()
    {
        tasks.Children.Clear();
        foreach (var w in windows.OrderBy(w => w.Number))
        {
            bool on = w == active; var b = new Button { Content = new TextBlock { Text = TitleOf(w), TextTrimming = TextTrimming.CharacterEllipsis }, MaxWidth = 170, Margin = new Thickness(0, 0, 6, 0), CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(0, 0, 0, 3), BorderBrush = on ? Rys.Accent : Brushes.Transparent, Background = on ? Rys.Line : Brushes.Transparent, Foreground = Rys.Ink, HorizontalAlignment = HorizontalAlignment.Stretch };
            b.Click += (_, _) => { if (on) { w.IsVisible = false; ClearMarks(); Activate(windows.LastOrDefault(x => x.IsVisible)); } else { ClearMarks(); Activate(w); } }; tasks.Children.Add(b);
        }
    }

    /// <summary>Menu „Paker” na pasku: programy według kategorii i miejsca.</summary>
    private MenuFlyout StartMenu()
    {
        var m = Menu(host.InstalledApps.GroupBy(host.CategoryOf).Select(g => (Control?)Sub(g.Key, g.Select(a => (Control?)AppItem(a, () => { try { Installer.Start(a.Id); } catch (Exception e) { Fail(e); } })).ToArray())).Append(new Separator())
            .Concat(Places.Select(p => (Control?)Item(L.Pick(p.Pl, p.En), () => { try { OpenSystem(p.Key); } catch (Exception e) { Fail(e); } }))).Append(Cloud.PhotosShown ? Item(L.Pick("Kopiuj ze Zdjęć Google…", "Copy from Google Photos…"), CopyPhotos) : null)
            .Append(new Separator()).Append(Pin.On ? Item(L.Pick("Zablokuj Pulpit", "Lock the desktop"), LockPin) : null)); m.Placement = PlacementMode.TopEdgeAlignedLeft; return m;
    }

    private void Tick() { var now = DateTime.Now; var text = now.ToString("HH:mm") + "\n" + L.Date(now); if (time.Text != text) time.Text = text; TickExtras(now); }

    public void CloudChanged()
    {
        if (cloudImage == null || cloudButton == null) return; cloudImage.Source = Rys.Cloud(Cloud.Now);
        ToolTip.SetTip(cloudButton, Cloud.Message.Length > 0 ? Cloud.Message : Cloud.Connected ? Cloud.Email : L.Pick("Połącz z Dyskiem Google…", "Connect to Google Drive…"));
    }

    private MenuFlyout CloudMenu()
    {
        if (!Cloud.Connected) return Cloud.Now == PulpitChmura.Mood.Connecting ? Menu(Item(Cloud.Message, () => { }, on: false), Item(L.Pick("Anuluj", "Cancel"), async () => await Cloud.ConnectAsync())) : Menu(Item(L.Pick("Połącz z Dyskiem Google…", "Connect to Google Drive…"), ConnectCloud), Cloud.History.Items.Count > 0 ? Item(L.Pick("Historia synchronizacji", "Sync history") + "…", ShowHistory) : null);
        return Menu(Item(Cloud.Email, () => { }, on: false), Cloud.Message.Length > 0 ? Item(Cloud.Message, () => { }, on: false) : null, new Separator(), Item(L.Pick("Synchronizuj teraz", "Sync now"), async () => await Cloud.SyncAsync(false)),
            Item(L.Pick("Historia synchronizacji", "Sync history"), ShowHistory), Cloud.FolderUrl is { } url ? Item(L.Pick("Otwórz folder na Dysku Google", "Open the folder on Google Drive"), () => Installer.Open(url)) : null, new Separator(),
            Item(L.Pick("Odłącz to konto", "Disconnect this account"), async () => { if (await Ask(L.Pick("Odłączyć konto Google? Pliki zostaną na tym komputerze i na Dysku, ale przestaną się synchronizować.", "Disconnect the Google account? Your files stay on this computer and on Drive but will no longer sync."), L.Pick("Odłącz to konto", "Disconnect this account"))) Cloud.Disconnect(); }));
    }

    private async void ConnectCloud()
    {
        if (await Ask(L.Pick("Pliki z Pulpitu będą zapisywane w folderze „Pulpit Paker” na Twoim Dysku Google i na innych komputerach z tym kontem. Program zobaczy tylko pliki utworzone przez programy Paker, nie resztę Dysku. Połączyć?", "Files from the desktop will be saved in the “Paker Desktop” folder on your Google Drive and on other computers using this account. The program will see only files created by Paker programs, not the rest of your Drive. Connect?"), L.Pick("Połącz z Dyskiem Google…", "Connect to Google Drive…"))) await Cloud.ConnectAsync();
    }

    // ───────── okienka ─────────
    private readonly List<Window> dialogs = new();
    /// <summary>Okienka, które znikają po zablokowaniu Pulpitu.</summary>
    public T Track<T>(T w) where T : Window { dialogs.Add(w); w.Closed += (_, _) => dialogs.Remove(w); return w; }
    private Window Dialog(string head, Control body, bool wide = false)
    {
        var w = new Window { Title = head, SizeToContent = wide ? SizeToContent.Manual : SizeToContent.WidthAndHeight, CanResize = wide, Background = Rys.Card, WindowStartupLocation = WindowStartupLocation.CenterOwner, Icon = (TopLevel.GetTopLevel(this) as Window)?.Icon, Content = new Border { Padding = new Thickness(22), Child = body } };
        if (wide) { w.Width = 620; w.Height = 520; }
        w.KeyDown += (_, e) => { if (e.Key == Key.Escape) w.Close(); }; return Track(w);
    }

    private static StackPanel Buttons(params Button[] all) { var p = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right }; p.Children.AddRange(all); return p; }
    private static Button Main(string text) => new() { Content = text, Background = Rys.Accent, Foreground = Rys.OnAccent };

    public async Task<bool> Ask(string text, string yes, Window? over = null)
    {
        if (pinned || Owner is not { } owner) return false;
        var ok = Main(yes); var no = new Button { Content = L.Pick("Anuluj", "Cancel"), IsDefault = true }; bool result = false;
        var w = Dialog(L.Pick("Pulpit Paker", "Paker Desktop"), new StackPanel { Spacing = 18, MaxWidth = 440, Children = { new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap }, Buttons(no, ok) } });
        Okienko.Front(w, () => no); ok.Click += (_, _) => { result = true; w.Close(); }; no.Click += (_, _) => w.Close(); await w.ShowDialog(over ?? owner); return result;
    }

    private async Task<string?> Input(string head, string value, bool isFolder, bool file = true)
    {
        if (TopLevel.GetTopLevel(this) is not Window owner) return null;
        var box = new TextBox { Text = value, Width = 380, MaxLength = file ? 200 : 60 }; var ok = Main("OK"); ok.IsDefault = true; var no = new Button { Content = L.Pick("Anuluj", "Cancel") }; string? result = null;
        var w = Dialog(head, new StackPanel { Spacing = 16, Children = { box, Buttons(no, ok) } });
        box.TextChanged += (_, _) => ok.IsEnabled = file ? PulpitStore.ValidName(box.Text?.Trim() ?? "") : box.Text?.Trim().Length > 0;
        w.Opened += (_, _) => { box.Focus(); box.SelectionStart = 0; box.SelectionEnd = isFolder ? value.Length : value.Length - System.IO.Path.GetExtension(value).Length; };
        ok.Click += (_, _) => { result = box.Text!.Trim(); w.Close(); }; no.Click += (_, _) => w.Close(); await w.ShowDialog(owner); return result;
    }

    private static string Describe(SyncEvent e) => e.Kind switch
    {
        SyncEvent.What.Sent => L.Pick("Wysłano na Dysk Google", "Uploaded to Google Drive"), SyncEvent.What.SentChange => L.Pick("Wysłano zmiany na Dysk Google", "Changes uploaded to Google Drive"),
        SyncEvent.What.Got => L.Pick("Pobrano z Dysku Google", "Downloaded from Google Drive"), SyncEvent.What.GotChange => L.Pick("Pobrano zmiany z Dysku Google", "Changes downloaded from Google Drive"),
        SyncEvent.What.Moved => e.Detail.Length == 0 ? L.Pick("Przeniesiono", "Moved") : L.Pick("Przeniesiono, wcześniej: {0}", "Moved, previously: {0}").Replace("{0}", e.Detail.Replace("/", " › ")),
        SyncEvent.What.TrashedOnDrive => L.Pick("Przeniesiono do kosza na Dysku Google", "Moved to the trash on Google Drive"), SyncEvent.What.TrashedHere => L.Pick("Przeniesiono do kosza na tym komputerze", "Moved to the trash on this computer"),
        SyncEvent.What.Conflict => L.Pick("Zmieniono w dwóch miejscach, zostały obie wersje", "Changed in two places, both versions were kept"), SyncEvent.What.Restored => L.Pick("Przywrócono wcześniejszą wersję", "An earlier version was restored"), _ => e.Detail,
    };

    private static Control Row(string head, string about, params Button[] more)
    {
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { new TextBlock { Text = head, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis }, new TextBlock { Text = about, FontSize = 12.5, Foreground = Rys.Muted, TextWrapping = TextWrapping.Wrap } } };
        var tail = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center }; tail.Children.AddRange(more); SetColumn(tail, 1);
        return new Border { Padding = new Thickness(0, 8), BorderBrush = Rys.Line, BorderThickness = new Thickness(0, 0, 0, 1), Child = new Grid { ColumnDefinitions = new("*,Auto"), ColumnSpacing = 10, Children = { text, tail } } };
    }

    private void ShowHistory()
    {
        if (Owner is not { } owner) return; var list = new StackPanel(); var find = new TextBox { Watermark = L.Pick("Szukaj w historii…", "Search the history…"), Margin = new Thickness(0, 8) }; Window w = null!;
        void Fill()
        {
            list.Children.Clear(); var words = PulpitSearch.Words(find.Text ?? ""); int shown = 0;
            foreach (var e in Cloud.History.Items.Reverse())
            {
                var name = e.Path.Length == 0 ? L.Pick("Dysk Google", "Google Drive") : PulpitVault.IsVault(e.Path) ? PulpitVault.Title(e.Path) : e.Path.Replace("/", " › "); var about = Describe(e); if (words.Length > 0 && PulpitSearch.Score(name + " " + about, words) == 0) continue;
                if (++shown > 300) break; var path = e.Path.Length == 0 ? "" : System.IO.Path.Combine(Files.Root, e.Path); var more = new List<Button>();
                if (path.Length > 0 && (File.Exists(path) || Directory.Exists(path))) { var b = new Button { Content = L.Pick("Pokaż plik", "Show the file") }; b.Click += (_, _) => { w.Close(); Reveal(path); }; more.Add(b); }
                if (path.Length > 0 && File.Exists(path) && PulpitStore.AppIdOf(path) == null) { var b = new Button { Content = L.Pick("Wcześniejsze wersje…", "Earlier versions…") }; b.Click += (_, _) => { w.Close(); ShowVersions(path); }; more.Add(b); }
                list.Children.Add(Row(name, about + "  ·  " + L.Date(e.Time.ToLocalTime()) + " " + e.Time.ToLocalTime().ToString("HH:mm"), more.ToArray()));
            }
            if (shown == 0) list.Children.Add(new TextBlock { Text = Cloud.History.Items.Count == 0 ? L.Pick("Nie ma jeszcze żadnych wpisów.", "There are no entries yet.") : L.Pick("Nic nie znaleziono.", "Nothing found."), Foreground = Rys.Muted });
        }
        var note = new TextBlock { Text = L.Pick("Ostatnie zmiany między tym komputerem a Dyskiem Google. Ta lista jest tylko na tym komputerze.", "Recent changes between this computer and Google Drive. This list stays on this computer only."), TextWrapping = TextWrapping.Wrap, Foreground = Rys.Muted };
        var clear = new Button { Content = L.Pick("Wyczyść historię", "Clear history"), Margin = new Thickness(0, 10, 0, 0) }; clear.Click += async (_, _) => { if (Cloud.History.Items.Count > 0 && await Ask(L.Pick("Wyczyścić historię synchronizacji? Pliki zostaną bez zmian.", "Clear the sync history? Your files will not change."), L.Pick("Wyczyść historię", "Clear history"), w)) { Cloud.History.Clear(); Fill(); } };
        var scroll = new ScrollViewer { Content = list }; SetRow(find, 1); SetRow(scroll, 2); SetRow(clear, 3); find.TextChanged += (_, _) => Fill(); Fill();
        w = Dialog(L.Pick("Historia synchronizacji", "Sync history"), new Grid { RowDefinitions = new("Auto,Auto,*,Auto"), Children = { note, find, scroll, clear } }, true); w.Width = 760; _ = w.ShowDialog(owner);
    }

    private async void ShowVersions(string path)
    {
        if (!Cloud.Connected) { Toast(L.Pick("Wcześniejsze wersje przechowuje Dysk Google. Połącz z nim Pulpit: kliknij chmurę na pasku.", "Google Drive keeps earlier versions. Connect the desktop to it: click the cloud on the taskbar.")); return; }
        if (Cloud.Versions(path) is not { } versions) { Toast(L.Pick("Tego pliku nie ma jeszcze na Dysku Google. Spróbuj po synchronizacji.", "This file is not on Google Drive yet. Try again after syncing.")); return; }
        if (TopLevel.GetTopLevel(this) is not Window owner) return;
        var list = new StackPanel(); var status = new TextBlock { Text = L.Pick("Sprawdzam wersje na Dysku Google…", "Checking versions on Google Drive…"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) };
        var note = new TextBlock { Text = L.Pick("Starsze wersje przechowuje Dysk Google, zwykle przez 30 dni. Po przywróceniu obecny plik trafi do kosza, więc nic nie zginie.", "Google Drive keeps older versions, usually for 30 days. After restoring, the current file goes to the trash, so nothing is lost."), TextWrapping = TextWrapping.Wrap, Foreground = Rys.Muted, Margin = new Thickness(0, 0, 0, 8) };
        var scroll = new ScrollViewer { Content = list }; SetRow(scroll, 1); SetRow(status, 2); using var stop = new CancellationTokenSource();
        var w = Dialog(System.IO.Path.GetFileName(path), new Grid { RowDefinitions = new("Auto,*,Auto"), Children = { note, scroll, status } }, true); w.Closed += (_, _) => stop.Cancel();
        async Task Run(Func<Task<string>> go)
        {
            list.IsEnabled = false; status.Text = L.Pick("Pobieram tę wersję…", "Downloading this version…");
            try { var said = await go(); if (!stop.IsCancellationRequested) w.Close(); RefreshAll(); Toast(said); }
            catch (OperationCanceledException) { }
            catch (Exception e) { status.Text = PulpitChmura.Explain(e); list.IsEnabled = true; }
        }
        async void Load()
        {
            try
            {
                var (all, local) = await versions.ReadAsync(stop.Token); status.Text = all.Count == 0 ? L.Pick("Tego pliku nie ma już na Dysku Google.", "This file is no longer on Google Drive.") : all.Count == 1 ? L.Pick("Ten plik nie ma jeszcze wcześniejszych wersji.", "This file has no earlier versions yet.") : "";
                foreach (var v in all)
                {
                    var when = L.Date(v.Time.ToLocalTime()) + " " + v.Time.ToLocalTime().ToString("HH:mm"); var same = v.Md5 == local;
                    var back = new Button { Content = L.Pick("Przywróć tę wersję", "Restore this version") }; back.Click += async (_, _) => await Run(async () => { await versions.RestoreAsync(v, stop.Token); Cloud.Restored(path); return L.Pick("Przywrócono wersję: {0}. Poprzedni plik jest w koszu.", "Version restored: {0}. The previous file is in the trash.").Replace("{0}", when); });
                    var copy = new Button { Content = L.Pick("Zapisz jako osobny plik", "Save as a separate file") }; copy.Click += async (_, _) => await Run(async () => { var made = await versions.CopyAsync(v, stop.Token); Cloud.Changed(); return L.Pick("Zapisano obok pliku: {0}", "Saved next to the file: {0}").Replace("{0}", System.IO.Path.GetFileName(made)); });
                    var about = $"{Math.Max(1, v.Size / 1024)} KB" + (same ? "  ·  " + L.Pick("taka sama jak plik na Pulpicie", "same as the file on the desktop") : v.Latest ? "  ·  " + L.Pick("najnowsza na Dysku Google", "latest on Google Drive") : ""); list.Children.Add(same ? Row(when, about) : Row(when, about, back, copy));
                }
            }
            catch (OperationCanceledException) { } catch (Exception e) { status.Text = PulpitChmura.Explain(e); }
        }
        Load(); await w.ShowDialog(owner);
    }
}
