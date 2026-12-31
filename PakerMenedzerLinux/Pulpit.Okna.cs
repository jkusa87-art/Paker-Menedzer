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
    // ───────── okno folderu albo kosza ─────────
    private readonly Border window = new() { IsVisible = false, Margin = new Thickness(40, 26), MaxWidth = 860, MaxHeight = 600, CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), BoxShadow = BoxShadows.Parse("0 14 44 0 #55000000"), ClipToBounds = true };
    private readonly TextBlock title = new() { FontSize = 16, FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly WrapPanel content = new() { Margin = new Thickness(10) }; private readonly TextBlock blank = new() { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private readonly Button up = Flat("←"), empty = Flat(""); private readonly List<Kafel> inside = new(); private string folder = ""; private bool inTrash;

    private static Button Flat(string text) => new() { Content = text, Background = Brushes.Transparent, CornerRadius = new CornerRadius(8), VerticalAlignment = VerticalAlignment.Center };

    private void BuildWindow()
    {
        var close = Flat("✕"); close.Click += (_, _) => CloseWindow(); up.Click += (_, _) => Up(); empty.Content = L.Pick("Opróżnij kosz", "Empty trash"); empty.Click += (_, _) => EmptyTrash();
        var head = new Grid { ColumnDefinitions = new("Auto,*,Auto,Auto"), Margin = new Thickness(10, 8), ColumnSpacing = 6, Children = { up, title, empty, close } }; SetColumn(title, 1); SetColumn(empty, 2); SetColumn(close, 3);
        var area = new Panel { Background = Brushes.Transparent, Children = { new ScrollViewer { Content = content }, blank } };
        area.PointerPressed += (_, e) => { Focus(); if (!e.Handled) ClearMarks(); };
        area.ContextRequested += (_, e) => { e.Handled = true; ClearMarks(); if (!inTrash) Menu(NewMenu(folder), Item(L.Pick("Dodaj pliki…", "Add files…"), async () => await PickFiles(folder)), Item(L.Pick("Pokaż w folderze", "Show in folder"), () => Installer.Open(folder))).ShowAt(area, true); };
        SetRow(area, 1); window.Child = new Grid { RowDefinitions = new("Auto,*"), Children = { head, area } };
    }

    private void StyleWindow() { window.Background = Rys.Card; window.BorderBrush = Rys.Line; title.Foreground = Rys.Ink; blank.Foreground = Rys.Muted; }
    private void ShowFolder(string path) { CloseFinder(); ClearMarks(); inTrash = false; folder = path; window.IsVisible = true; FillWindow(); }
    private void ShowTrash() { CloseFinder(); ClearMarks(); inTrash = true; window.IsVisible = true; FillWindow(); }
    private void CloseWindow() { window.IsVisible = false; inside.Clear(); content.Children.Clear(); Focus(); }
    private void Up() { if (inTrash || System.IO.Path.GetDirectoryName(folder) is not { } p || !Files.Owns(p)) CloseWindow(); else ShowFolder(p); }

    private void FillWindow()
    {
        if (!window.IsVisible) return;
        if (!inTrash && !Directory.Exists(folder)) { CloseWindow(); return; }
        var marked = inside.Where(t => t.On).Select(t => t.Item.Trashed?.Id ?? t.Item.Key).ToHashSet();
        var list = inTrash ? Files.TrashItems().Where(t => !t.Inner).Select(t => new Ikona(t.Id, t.DataPath, t.AppId is { } a && host.InstalledApps.FirstOrDefault(x => x.Id == a) is { } app ? PulpitTapeta.Short(app.Title) : t.Name, t.IsFolder, t.AppId, t)).ToList() : Read(folder);
        inside.Clear(); content.Children.Clear();
        foreach (var i in list) { var t = Tile(i, false); t.On = marked.Contains(i.Trashed?.Id ?? i.Key); inside.Add(t); content.Children.Add(t); }
        title.Text = inTrash ? L.Pick("Kosz", "Trash") : System.IO.Path.GetRelativePath(Files.Root, folder).Replace("/", " › "); up.IsVisible = !inTrash; empty.IsVisible = inTrash && list.Count > 0;
        blank.Text = inTrash ? L.Pick("Kosz jest pusty.", "The trash is empty.") : L.Pick("Folder jest pusty.", "This folder is empty."); blank.IsVisible = list.Count == 0;
    }

    // ───────── szukanie ─────────
    private readonly Border finder = new() { IsVisible = false, Width = 460, MaxHeight = 520, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(10), CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), Padding = new Thickness(12), BoxShadow = BoxShadows.Parse("0 10 34 0 #55000000") };
    private readonly TextBox query = new(); private readonly StackPanel results = new() { Spacing = 2 }; private List<PulpitSearch.Hit> index = new(); private CancellationTokenSource? indexing;

    private void BuildFinder()
    {
        query.Watermark = L.Pick("Szukaj programów i plików…", "Search programs and files…"); query.TextChanged += (_, _) => Find();
        query.KeyDown += (_, e) => { if (e.Key == Key.Enter && results.Children.OfType<Button>().FirstOrDefault()?.Tag is Action run) { e.Handled = true; run(); } };
        var scroll = new ScrollViewer { Content = results, Margin = new Thickness(0, 8, 0, 0), MaxHeight = 440 }; SetRow(scroll, 1); finder.Child = new Grid { RowDefinitions = new("Auto,*"), Children = { query, scroll } };
    }

    private void StyleFinder() { finder.Background = Rys.Card; finder.BorderBrush = Rys.Line; }
    private void CloseFinder() { indexing?.Cancel(); if (finder.IsVisible) { finder.IsVisible = false; Focus(); } }

    private async void OpenFinder()
    {
        if (finder.IsVisible) { CloseFinder(); return; }
        finder.IsVisible = true; query.Text = ""; Find(); query.Focus();
        var stop = indexing = new CancellationTokenSource(); var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        try { var list = await Task.Run(() => PulpitSearch.Index(new[] { Files.Root, System.IO.Path.GetDirectoryName(Files.Root)!, home }, 60000, stop.Token)); if (!stop.IsCancellationRequested) { index = list; Find(); } } catch (OperationCanceledException) { }
    }

    /// <summary>Bez wpisanego tekstu pokazuje zainstalowane programy, czyli działa jak menu.</summary>
    private void Find()
    {
        results.Children.Clear(); var words = PulpitSearch.Words(query.Text ?? "");
        void Add(IImage icon, string name, string about, Action run)
        {
            void Go() { CloseFinder(); try { run(); } catch (Exception e) { Fail(e); } }
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { new TextBlock { Text = name, Foreground = Rys.Ink, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis } } };
            if (about.Length > 0) text.Children.Add(new TextBlock { Text = about, Foreground = Rys.Muted, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis });
            var g = new Grid { ColumnDefinitions = new("Auto,*"), ColumnSpacing = 10, Children = { new Image { Source = icon, Width = 32, Height = 32 }, text } }; SetColumn(text, 1);
            var b = new Button { Content = g, Tag = (Action)Go, Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(8, 6) }; b.Click += (_, _) => Go(); results.Children.Add(b);
        }
        foreach (var a in host.InstalledApps.Where(a => words.Length == 0 || words.All(a.Search.Contains) || PulpitSearch.Score(a.Title, words) > 0)) Add(host.IconOf(a.Id) ?? Rys.FileIcon(""), PulpitTapeta.Short(a.Title), "", () => Installer.Start(a.Id));
        if (words.Length > 0)
            foreach (var h in index.Select(h => (h, s: PulpitSearch.Score(h.Name, words))).Where(p => p.s > 0).OrderByDescending(p => p.s).Take(30).Select(p => p.h))
                Add(h.IsFolder ? Rys.Folder : Rys.FileIcon(h.Name), h.Name, System.IO.Path.GetDirectoryName(h.Path) ?? "", () => { if (h.IsFolder && Files.Owns(h.Path)) ShowFolder(h.Path); else if (h.IsFolder) Installer.Open(h.Path); else OpenFile(h.Path); });
        if (results.Children.Count == 0) results.Children.Add(new TextBlock { Text = L.Pick("Nic nie znaleziono.", "Nothing found."), Foreground = Rys.Muted, Margin = new Thickness(8) });
    }

    // ───────── pasek zadań ─────────
    private readonly TextBlock time = new() { TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center, FontSize = 12, Margin = new Thickness(8, 0, 4, 0) }; private Button? cloudButton; private Image? cloudImage;

    private static readonly Avalonia.Media.Imaging.Bitmap Logo = new(Avalonia.Platform.AssetLoader.Open(new Uri("avares://paker-menedzer/Assets/menedzer.png")));

    private void BuildBar()
    {
        (time.Parent as Panel)?.Children.Remove(time);
        Button Icon(IImage image, string name, Action run) { var b = new Button { Content = new Image { Source = image, Width = 22, Height = 22 }, Background = Brushes.Transparent, Width = 40, Height = 36, Padding = new Thickness(0), HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center, CornerRadius = new CornerRadius(8) }; ToolTip.SetTip(b, name); Avalonia.Automation.AutomationProperties.SetName(b, name); b.Click += (_, _) => run(); return b; }
        var start = new Button { Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { new Image { Source = Logo, Width = 24, Height = 24 }, new TextBlock { Text = "Paker", FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center } } }, Background = Rys.Accent, Foreground = Rys.OnAccent, CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 5), VerticalAlignment = VerticalAlignment.Center }; start.Click += (_, _) => OpenFinder();
        var mood = Rys.Dark ? "ciemny" : "jasny"; var left = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center, Children = { start, Icon(Rys.Mini("szukaj" + mood), L.Pick("Szukaj programów i plików…", "Search programs and files…") + " (Ctrl+F)", OpenFinder) } };
        cloudButton = Icon(Rys.Cloud(Cloud?.Now ?? PulpitChmura.Mood.Off), L.Pick("Dysk Google", "Google Drive"), () => CloudMenu().ShowAt(cloudButton!)); cloudImage = (Image)cloudButton.Content!;
        var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center, Children = { cloudButton, Icon(Rys.Mini("ekran" + mood), L.Pick("Pełny ekran", "Full screen") + " (F11)", host.ToggleFullScreen), time } };
        SetColumn(right, 1); bar.Child = new Grid { ColumnDefinitions = new("*,Auto"), Margin = new Thickness(10, 0), Children = { left, right } }; time.Foreground = Rys.Ink; Tick();
    }

    private void Tick() { var now = DateTime.Now; var text = now.ToString("HH:mm") + "\n" + L.Date(now); if (time.Text != text) time.Text = text; TickExtras(now); }

    public void CloudChanged()
    {
        if (cloudImage == null || cloudButton == null) return; cloudImage.Source = Rys.Cloud(Cloud.Now);
        ToolTip.SetTip(cloudButton, Cloud.Message.Length > 0 ? Cloud.Message : Cloud.Connected ? Cloud.Email : L.Pick("Połącz z Dyskiem Google…", "Connect to Google Drive…"));
    }

    private MenuFlyout CloudMenu()
    {
        if (!Cloud.Connected) return Cloud.Now == PulpitChmura.Mood.Connecting ? Menu(Item(Cloud.Message, () => { }, on: false), Item(L.Pick("Anuluj", "Cancel"), async () => await Cloud.ConnectAsync())) : Menu(Item(L.Pick("Połącz z Dyskiem Google…", "Connect to Google Drive…"), async () => await Cloud.ConnectAsync()));
        return Menu(Item(Cloud.Email, () => { }, on: false), Cloud.Message.Length > 0 ? Item(Cloud.Message, () => { }, on: false) : null, new Separator(), Item(L.Pick("Synchronizuj teraz", "Sync now"), async () => await Cloud.SyncAsync(false)),
            Item(L.Pick("Historia synchronizacji", "Sync history"), ShowHistory), Cloud.FolderUrl is { } url ? Item(L.Pick("Otwórz folder na Dysku Google", "Open the folder on Google Drive"), () => Installer.Open(url)) : null, new Separator(),
            Item(L.Pick("Odłącz to konto", "Disconnect this account"), async () => { if (await Ask(L.Pick("Odłączyć konto Google? Pliki zostaną na tym komputerze i na Dysku, ale przestaną się synchronizować.", "Disconnect the Google account? Your files stay on this computer and on Drive but will no longer sync."), L.Pick("Odłącz to konto", "Disconnect this account"))) Cloud.Disconnect(); }));
    }

    // ───────── okienka ─────────
    private Window Dialog(string head, Control body, bool wide = false)
    {
        var w = new Window { Title = head, SizeToContent = wide ? SizeToContent.Manual : SizeToContent.WidthAndHeight, CanResize = wide, Background = Rys.Card, WindowStartupLocation = WindowStartupLocation.CenterOwner, Icon = (TopLevel.GetTopLevel(this) as Window)?.Icon, Content = new Border { Padding = new Thickness(22), Child = body } };
        if (wide) { w.Width = 620; w.Height = 520; }
        w.KeyDown += (_, e) => { if (e.Key == Key.Escape) w.Close(); }; return w;
    }

    private static StackPanel Buttons(params Button[] all) { var p = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right }; p.Children.AddRange(all); return p; }
    private static Button Main(string text) => new() { Content = text, Background = Rys.Accent, Foreground = Rys.OnAccent };

    public async Task<bool> Ask(string text, string yes)
    {
        if (TopLevel.GetTopLevel(this) is not Window owner) return false;
        var ok = Main(yes); var no = new Button { Content = L.Pick("Anuluj", "Cancel"), IsDefault = true }; bool result = false;
        var w = Dialog(L.Pick("Pulpit Paker", "Paker Desktop"), new StackPanel { Spacing = 18, MaxWidth = 440, Children = { new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap }, Buttons(no, ok) } });
        ok.Click += (_, _) => { result = true; w.Close(); }; no.Click += (_, _) => w.Close(); await w.ShowDialog(owner); return result;
    }

    private async Task<string?> Input(string head, string value, bool isFolder)
    {
        if (TopLevel.GetTopLevel(this) is not Window owner) return null;
        var box = new TextBox { Text = value, Width = 380 }; var ok = Main("OK"); ok.IsDefault = true; var no = new Button { Content = L.Pick("Anuluj", "Cancel") }; string? result = null;
        var w = Dialog(head, new StackPanel { Spacing = 16, Children = { box, Buttons(no, ok) } });
        box.TextChanged += (_, _) => ok.IsEnabled = PulpitStore.ValidName(box.Text?.Trim() ?? "");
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
        if (TopLevel.GetTopLevel(this) is not Window owner) return; var list = new StackPanel();
        foreach (var e in Cloud.History.Items.Reverse().Take(300)) list.Children.Add(Row(e.Path.Length > 0 ? e.Path.Replace("/", " › ") : L.Pick("Pulpit Paker", "Paker Desktop"), Describe(e) + "  ·  " + L.Date(e.Time.ToLocalTime()) + " " + e.Time.ToLocalTime().ToString("HH:mm")));
        if (list.Children.Count == 0) list.Children.Add(new TextBlock { Text = L.Pick("Nie ma jeszcze żadnych wpisów.", "There are no entries yet.") });
        _ = Dialog(L.Pick("Historia synchronizacji", "Sync history"), new ScrollViewer { Content = list }, true).ShowDialog(owner);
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
