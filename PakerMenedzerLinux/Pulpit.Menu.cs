using Avalonia.Controls;
using Paker.Desktop;

namespace Paker.Menedzer.Linux;

/// <summary>Otwieranie, polecenia na plikach i menu pod prawym przyciskiem.</summary>
internal sealed partial class Pulpit
{
    private void Open(Ikona i, Okno? home)
    {
        try
        {
            if (i.Trashed != null) { Toast(L.Pick("Najpierw przywróć ten element z kosza.", "Restore this item from the trash first.")); return; }
            if (i.Inside is { } x) { if (home == null) return; if (x.Folder) Go(home, home.Dir, x.Id); else if (Vaults.Get(home.Dir) is { } v) Vaults.OpenItem(v, x); return; }
            if (i.System) { OpenSystem(i.Key); return; }
            if (i.App != null) Installer.Start(i.App); else if (i.Vault) _ = Vaults.Open(i.Path); else if (!i.Folder) OpenFile(i.Path); else if (home != null) Go(home, i.Path); else OpenFolder(i.Path);
        }
        catch (Exception e) { Console.Error.WriteLine(e.Message); Toast(string.Format(L.T("noStart"), i.Title)); }
    }

    private static readonly (string Key, string Pl, string En)[] Places = { (":dokumenty", "Moje dokumenty", "My documents"), (":dysk", "Dysk Google", "Google Drive"), (":zdjecia", "Zdjęcia Google", "Google Photos"), (":kosz", "Kosz", "Trash") };
    private void OpenSystem(string key)
    {
        switch (key)
        {
            case ":kosz": Show(Okno.Rodzaj.Trash, Files.Root); break;
            case ":dokumenty": Installer.Open(Path.GetDirectoryName(Files.Root)!); break;
            case ":dysk": Installer.Open(Cloud.FolderUrl ?? "https://drive.google.com/"); break;
            case ":zdjecia": Installer.Open("https://photos.google.com/"); break;
        }
    }

    private string? OpenerFor(string path)
    {
        var id = Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".docx" or ".odt" or ".xlsx" or ".ods" or ".pptx" or ".odp" or ".csv" => "office", ".pdf" => "pdf-reader", ".jpg" or ".jpeg" or ".png" or ".bmp" or ".gif" or ".webp" => "photo", _ => null,
        };
        return id != null && host.InstalledApps.Any(a => a.Id == id) ? id : null;
    }

    /// <summary>Dokumenty, PDF-y i zdjęcia w zainstalowanym programie Paker, reszta w domyślnym programie systemu.</summary>
    public void OpenFile(string path) { if (OpenerFor(path) is { } id) Installer.Start(id, path); else Installer.Open(path); }

    // ───────── pliki ─────────
    private async void ToTrash(List<string> paths)
    {
        if (paths.Count == 0) return;
        if (paths.Any(PulpitVault.IsVault) && !await Ask(L.Pick("Przenieść Sejf do kosza? Po opróżnieniu kosza nie da się odzyskać jego zawartości.", "Move the vault to the trash? Once the trash is emptied, its contents can’t be recovered."), L.Pick("Przenieś do kosza", "Move to trash"))) return;
        Vaults.LockUnder(paths); Try(paths.Select(p => (Action)(() => Files.Trash(p))));
    }

    private async void EmptyTrash()
    {
        var list = Files.TrashItems(); int shown = list.Count(t => !t.Inner);
        if (shown > 0 && await Ask(L.Pick("Usunąć na zawsze wszystko z kosza ({0})? Tego nie da się cofnąć.", "Permanently delete everything in the trash ({0})? This can’t be undone.").Replace("{0}", shown.ToString()), L.Pick("Opróżnij kosz", "Empty trash"))) Try(list.Select(t => (Action)(() => Files.Purge(t.Id))));
    }

    private async void Delete(List<Kafel> group)
    {
        if (group.Count == 0) return;
        if (group[0].Home is { Kind: Okno.Rodzaj.Vault } w) { if (Vaults.Get(w.Dir) is { } v) await Vaults.Delete(v, group.Select(g => g.Item.Key).ToList()); }
        else if (group[0].Item.Trashed == null) ToTrash(group.Where(g => g.Item.OnDisk).Select(g => g.Item.Path).ToList());
        else if (await Ask(L.Pick("Usunąć na zawsze zaznaczone elementy ({0})? Tego nie da się cofnąć.", "Permanently delete the selected items ({0})? This can’t be undone.").Replace("{0}", group.Count.ToString()), L.Pick("Usuń na zawsze", "Delete permanently"))) Try(group.Select(g => (Action)(() => Files.Purge(g.Item.Trashed!.Id))));
    }

    private async void Rename(Kafel t)
    {
        var i = t.Item; if (i.System || i.App != null || i.Trashed != null || i.Vault) return; var now = i.Inside?.Name ?? i.Key;
        if (await Input(L.Pick("Zmień nazwę", "Rename"), now, i.Folder) is not { } name || name == now) return;
        Try(new Action[] { () =>
        {
            if (i.Inside != null) { ((t.Home is { } w ? Vaults.Get(w.Dir) : null) ?? throw new IOException("locked")).Rename(i.Key, name); return; }
            Vaults.LockUnder(new[] { i.Path }); var made = Path.GetFileName(Files.Rename(i.Path, name)); if (t.Home == null) { set.Layout.Rename(i.Key, made); set.Save(); }
        } });
    }

    private static readonly PulpitStore.DocKind[] Kinds = { PulpitStore.DocKind.Document, PulpitStore.DocKind.Sheet, PulpitStore.DocKind.Slides, PulpitStore.DocKind.Text };
    private static string NameOf(PulpitStore.DocKind k) => k switch { PulpitStore.DocKind.Document => L.Pick("Dokument", "Document"), PulpitStore.DocKind.Sheet => L.Pick("Arkusz", "Spreadsheet"), PulpitStore.DocKind.Slides => L.Pick("Prezentacja", "Presentation"), _ => L.Pick("Plik tekstowy", "Text file") };

    /// <summary>Nowa rzecz w miejscu kliknięcia, od razu z pytaniem o nazwę.</summary>
    private void Create(Okno? w, (int X, int Y)? at, Func<string> make)
    {
        string? key = null; Try(new Action[] { () => key = make() }); if (key == null) return;
        if (w == null && at is { } c) Put(new() { (key, c) });
        if (In(w).FirstOrDefault(t => t.Item.Key == key) is { } made) { ClearMarks(); made.On = true; if (made.Item.App == null) Rename(made); }
    }

    // ───────── menu ─────────
    private static MenuItem Item(string text, Action run, bool check = false, bool on = true) { var m = new MenuItem { Header = text.Replace("_", "__"), IsEnabled = on }; if (check) { m.ToggleType = MenuItemToggleType.CheckBox; m.IsChecked = true; } m.Click += (_, _) => run(); return m; }
    private static MenuItem Sub(string text, params Control?[] items) { var m = new MenuItem { Header = text }; foreach (var i in items) if (i != null) m.Items.Add(i); m.IsEnabled = m.Items.Count > 0; return m; }
    private static MenuFlyout Menu(params Control?[] items) => Menu((IEnumerable<Control?>)items);
    /// <summary>Kreska tylko między poleceniami: nigdy na początku, na końcu ani podwójnie.</summary>
    private static MenuFlyout Menu(IEnumerable<Control?> items)
    {
        var m = new MenuFlyout(); foreach (var i in items) if (i != null && !(i is Separator && (m.Items.Count == 0 || m.Items[^1] is Separator))) m.Items.Add(i);
        if (m.Items.Count > 0 && m.Items[^1] is Separator) m.Items.RemoveAt(m.Items.Count - 1); return m;
    }
    private MenuItem AppItem(AppEntry a, Action run) { var m = Item(PulpitTapeta.Short(a.Title), run); if (host.IconOf(a.Id) is { } icon) m.Icon = new Image { Source = icon, Width = 20, Height = 20 }; return m; }

    private MenuItem NewMenu(Okno? w, (int X, int Y)? at)
    {
        if (w is { Kind: Okno.Rodzaj.Vault })
            return Sub(L.Pick("Nowy", "New"), Kinds.Select(k => Item(NameOf(k), () => Create(w, null, () => (Vaults.Get(w.Dir) ?? throw new IOException("locked")).Add(new MemoryStream(PulpitDocs.Empty(k)), NameOf(k) + PulpitStore.ExtOf(k), w.Node, DateTime.UtcNow).Id)))
                .Prepend(Item(L.Pick("Folder", "Folder"), () => Create(w, null, () => (Vaults.Get(w.Dir) ?? throw new IOException("locked")).NewFolder(w.Node, L.Pick("Nowy folder", "New folder")).Id))).ToArray());
        var dir = w?.Dir ?? Files.Root;
        return Sub(L.Pick("Nowy", "New"), Kinds.Select(k => Item(NameOf(k), () => Create(w, at, () => Path.GetFileName(Files.NewDocument(dir, NameOf(k), k))))).Prepend(Item(L.Pick("Folder", "Folder"), () => Create(w, at, () => Path.GetFileName(Files.NewFolder(dir, L.Pick("Nowy folder", "New folder"))))))
            .Append(Item(L.Pick("Sejf", "Vault") + "…", async () => await Vaults.Create(dir, path => { RefreshAll(); if (w == null && at is { } c) Put(new() { (Path.GetFileName(path), c) }); }))).ToArray());
    }

    private MenuItem AppsMenu(string title, Action<AppEntry> run) => Sub(title, host.InstalledApps.GroupBy(host.CategoryOf).Select(g => (Control?)Sub(g.Key, g.Select(a => (Control?)AppItem(a, () => run(a))).ToArray())).ToArray());

    /// <summary>Menu okna folderu albo Sejfu na pustym miejscu.</summary>
    private IEnumerable<Control?> AreaMenu(Okno w)
    {
        if (w.Kind == Okno.Rodzaj.Trash) return new Control?[] { Item(L.Pick("Opróżnij kosz", "Empty trash"), EmptyTrash, on: w.Tiles.Count > 0) };
        var common = new Control?[] { NewMenu(w, null), Item(L.Pick("Dodaj pliki…", "Add files…"), async () => await PickFiles(w)), Item(L.Pick("Wklej", "Paste"), () => Paste(null)), new Separator() };
        if (w.Kind == Okno.Rodzaj.Folder) return common.Append(Item(L.Pick("Pokaż w folderze", "Show in folder"), () => Installer.Open(w.Dir)));
        if (Vaults.Get(w.Dir) is not { } v) return Array.Empty<Control?>();
        return common.Concat(new Control?[]
        {
            Sub(L.Pick("Zamykaj po bezczynności", "Close after inactivity"), PulpitSejfy.Minutes.Select(m => (Control?)Item(m + " min", () => { set.VaultMinutes = m; set.Save(); }, set.VaultMinutes == m)).ToArray()),
            Item(L.Pick("Zmień hasło", "Change password") + "…", async () => await Vaults.ChangePassword(v)), Item(L.Pick("Nowy klucz awaryjny", "New emergency key") + "…", async () => await Vaults.NewRecovery(v)), new Separator(), Item(L.Pick("Zamknij Sejf", "Close the vault"), () => Vaults.Lock(w.Dir)),
        });
    }

    private IEnumerable<Control?> DeskMenu(Avalonia.Point at)
    {
        var cell = (X: Math.Max(0, (int)(at.X / Kafel.W)), Y: Math.Clamp((int)(at.Y / Kafel.H), 0, rows - 1)); bool Has(string kind) => extras.List.Any(e => e.Kind == kind);
        return new Control?[]
        {
            NewMenu(null, cell),
            host.InstalledApps.Count == 0 ? null : AppsMenu(L.Pick("Dodaj skrót do programu", "Add a program shortcut"), a => Create(null, cell, () => Path.GetFileName(Files.AddShortcut(Files.Root, a.Id)))),
            Sub(L.Pick("Dodaj na Pulpit", "Add to the desktop"), Item(L.Pick("Karteczka", "Sticky note"), () => AddExtra(PulpitExtra.Note, at)), Item(L.Pick("Ramka na ikony", "Icon frame"), () => NewFrame(cell, Array.Empty<string>()), on: !set.Locked),
                Item(L.Pick("Zegar", "Clock"), () => Toggle(PulpitExtra.Clock), Has(PulpitExtra.Clock)), Item(L.Pick("Kalendarz", "Calendar"), () => Toggle(PulpitExtra.Calendar), Has(PulpitExtra.Calendar)), Cloud.PhotosShown ? Item(L.Pick("Kopiuj ze Zdjęć Google…", "Copy from Google Photos…"), CopyPhotos) : null),
            Item(L.Pick("Dodaj pliki…", "Add files…"), async () => await PickFiles(null)), Item(L.Pick("Wklej", "Paste"), () => Paste(cell)), new Separator(),
            Sub(L.Pick("Ułóż ikony", "Arrange icons"), Item(L.Pick("Według nazwy", "By name"), () => Sort(false), on: !set.Locked), Item(L.Pick("Według rodzaju", "By type"), () => Sort(true), on: !set.Locked), Item(L.Pick("Aplikacje do folderów według kategorii", "Apps into folders by category"), Tidy, on: !set.Locked)),
            Sub(L.Pick("Układ ikon", "Icon layout"), Item(L.Pick("Zablokuj ikony", "Lock icons"), () => { set.Locked = !set.Locked; set.Save(); }, set.Locked),
                Item(L.Pick("Zapisz ten układ", "Save this layout"), () => { set.SavedLayout = set.Layout.Copy(); set.SavedAt = DateTime.Now; set.Save(); Toast(L.Pick("Układ ikon zapisany.", "Icon layout saved.")); }),
                Item(L.Pick("Przywróć zapisany układ", "Restore saved layout") + (set.SavedAt is { } when && set.SavedLayout != null ? " (" + L.Date(when) + " " + when.ToString("HH:mm") + ")" : ""), () => { var back = set.SavedLayout!.Copy(); if (back.Frames.Count == 0) back.Frames = set.Layout.Frames; set.Layout = back; set.Save(); RefreshAll(); }, on: set.SavedLayout != null && !set.Locked),
                Item(L.Pick("Uporządkuj ikony", "Tidy up icons"), () => { set.Layout.Reset(cols, rows); set.Save(); Arrange(); }, on: !set.Locked)),
            Sub(L.Pick("Tapeta", "Wallpaper"), Rys.Wallpapers.Select(n => (Control?)Item(n switch { "noc" => L.Pick("Noc", "Night"), "swit" => L.Pick("Świt", "Dawn"), "las" => L.Pick("Las", "Forest"), "jasna" => L.Pick("Jasna", "Light"), _ => "Paker" }, () => SetWallpaper(n), set.Wallpaper == n))
                .Append(Item(L.Pick("Własny obraz…", "Your own picture…"), async () => await PickWallpaper(), set.Wallpaper == PulpitUstawienia.Own)).ToArray()),
            Sub(L.Pick("PIN na wejście", "Entry PIN"), Pin.On ? Item(L.Pick("Zablokuj Pulpit", "Lock the desktop"), LockPin) : null, Item((Pin.On ? L.Pick("Zmień PIN", "Change PIN") : L.Pick("Ustaw PIN", "Set PIN")) + "…", SetPin), Pin.On ? Item(L.Pick("Wyłącz PIN", "Turn off PIN"), ClearPin) : null),
            Item(L.Pick("Pełny ekran", "Full screen") + "  (F11)", host.ToggleFullScreen, host.FullScreen), Item(L.Pick("Pokaż w folderze", "Show in folder"), () => Installer.Open(Files.Root)),
        };
    }

    /// <summary>Podmenu „Zrób z tym plikiem”: co z zaznaczonymi plikami umieją zainstalowane programy Paker.</summary>
    private Control? TaskMenu(IReadOnlyCollection<(string Path, bool Folder)> picked)
    {
        var items = PulpitZadania.For(picked, windows: false).Select(z => (Task: z, App: host.InstalledApps.FirstOrDefault(a => a.Id == z.App))).Where(t => t.App != null).Select(t =>
        {
            var m = Item(L.Pick(t.Task.Pl, t.Task.En), () => { try { Installer.Start(t.App!.Id, t.Task.Args(false, picked.Select(p => p.Path))); } catch (Exception e) { Fail(e); } });
            if (host.IconOf(t.App!.Id) is { } icon) m.Icon = new Image { Source = icon, Width = 20, Height = 20 };
            ToolTip.SetTip(m, t.App.Title); return (Control?)m;
        }).ToArray();
        return items.Length == 0 ? null : Sub(picked.Count == 1 ? L.Pick("Zrób z tym plikiem", "Do with this file") : L.Pick("Zrób z tymi plikami", "Do with these files"), items);
    }

    private IEnumerable<Control?> ItemMenu(Kafel t)
    {
        var i = t.Item; var group = Marked(); var one = group.Count == 1; void OpenAll() { foreach (var g in group) Open(g.Item, g.Home); }
        if (i.Trashed != null) return new Control?[] { Item(L.Pick("Przywróć", "Restore"), () => Try(group.Select(g => (Action)(() => Files.Restore(g.Item.Trashed!))))), Item(L.Pick("Usuń na zawsze", "Delete permanently"), () => Delete(group)), new Separator(), Item(L.Pick("Opróżnij kosz", "Empty trash"), EmptyTrash) };
        if (i.Inside != null) return new Control?[]
        {
            Item(L.Pick("Otwórz", "Open"), OpenAll), Item(L.Pick("Kopiuj na Pulpit bez szyfrowania", "Copy to the desktop unencrypted"), async () => { if (Vaults.Get(t.Home!.Dir) is { } v) await Vaults.ExtractAsync(v, group.Select(g => g.Item.Key).ToList(), Files.Root); }),
            new Separator(), one ? Item(L.Pick("Zmień nazwę", "Rename"), () => Rename(t)) : null, Item(L.Pick("Usuń na zawsze", "Delete permanently"), () => Delete(group)),
        };
        bool file = one && i is { OnDisk: true, App: null, Folder: false }, disk = group.Any(g => g.Item.OnDisk);
        return new Control?[]
        {
            Item(L.Pick("Otwórz", "Open"), OpenAll), file && OpenerFor(i.Path) != null ? Item(L.Pick("Otwórz w domyślnym programie", "Open in the default program"), () => Installer.Open(i.Path)) : null,
            group.All(g => g.Item is { OnDisk: true, App: null, Vault: false }) ? TaskMenu(group.Select(g => (g.Item.Path, g.Item.Folder)).ToList()) : null,
            file ? Item(L.Pick("Wcześniejsze wersje…", "Earlier versions…"), () => ShowVersions(i.Path)) : null,
            one && i.Key == ":dysk" && !Cloud.Connected ? Item(L.Pick("Połącz z Dyskiem Google…", "Connect to Google Drive…"), ConnectCloud) : null, one && i.Key == ":zdjecia" && Cloud.PhotosShown ? Item(L.Pick("Kopiuj ze Zdjęć Google…", "Copy from Google Photos…"), CopyPhotos) : null,
            one && i.Key == ":kosz" ? Item(L.Pick("Opróżnij kosz", "Empty trash"), EmptyTrash) : null, one && i.Vault && Vaults.Get(i.Path) != null ? Item(L.Pick("Zamknij Sejf", "Close the vault"), () => Vaults.Lock(i.Path)) : null,
            new Separator(), disk ? Item(L.Pick("Wytnij", "Cut"), () => ToClipboard(true)) : null, disk ? Item(L.Pick("Kopiuj", "Copy"), () => ToClipboard(false)) : null, new Separator(),
            one && i is { OnDisk: true, App: null, Vault: false } ? Item(L.Pick("Zmień nazwę", "Rename"), () => Rename(t)) : null, disk ? Item(L.Pick("Przenieś do kosza", "Move to trash"), () => Delete(group)) : null, one && i.OnDisk && i.App == null ? Item(L.Pick("Pokaż w folderze", "Show in folder"), () => Installer.Open(Path.GetDirectoryName(i.Path)!)) : null,
            new Separator(), t.Home == null && !one ? Item(L.Pick("Zrób ramkę z zaznaczonych", "Make a frame from the selection"), () => NewFrame(cells[group.MinBy(g => cells[g.Item.Key].X + cells[g.Item.Key].Y)!.Item.Key], group.Select(g => g.Item.Key).ToArray()), on: !set.Locked) : null,
        };
    }

    private IEnumerable<Control?> FrameMenu(PulpitLayout.Frame f) => new Control?[]
    {
        Item(L.Pick("Zmień nazwę", "Rename"), () => RenameFrame(f)), Sub(L.Pick("Kolor", "Colour"), NoteColors.Select(c => (Control?)Item(L.Pick(c.Pl, c.En), () => { f.Color = c.Id; set.Save(); Arrange(); }, NoteColor(f.Color).Id == c.Id)).ToArray()),
        new Separator(), Item(L.Pick("Usuń ramkę (ikony zostaną)", "Remove the frame (icons stay)"), () => { set.Layout.Frames.Remove(f); set.Save(); Arrange(); }),
    };

    // ───────── układanie ─────────
    /// <summary>Ikony po kolei kolumnami; te w ramkach zostają na miejscu.</summary>
    private void Sort(bool byKind)
    {
        var free = PulpitUklad.Sort(tiles.Values.Where(t => !areas.Any(a => a.Frame.Items.Contains(t.Item.Key, StringComparer.OrdinalIgnoreCase))).Select(t => new PulpitUklad.Icon(t.Item.Key, t.Item.Title, t.Item.Folder, t.Item.App != null)), byKind);
        var next = PulpitUklad.Fill(free, cells, areas, covered, Math.Max(cols, cells.Values.Max(c => c.X) + 1), rows); set.Layout.Keep(cols, rows, next); set.Save(); Arrange();
    }

    private async void Tidy()
    {
        if (!await Ask(L.Pick("Skróty do aplikacji trafią do folderów z nazwami kategorii. Pliki i ikony w ramkach zostaną na miejscu.", "App shortcuts will go into folders named after categories. Files and icons in frames stay where they are."), L.Pick("Aplikacje do folderów według kategorii", "Apps into folders by category"))) return;
        var groups = tiles.Values.Where(t => t.Item.App != null && !areas.Any(a => a.Frame.Items.Contains(t.Item.Key, StringComparer.OrdinalIgnoreCase))).GroupBy(t => host.CategoryOf(host.InstalledApps.First(a => a.Id == t.Item.App))).Where(g => g.Count() > 1).ToList();
        if (groups.Count == 0) { Toast(L.Pick("Za mało skrótów, żeby zrobić z nich foldery.", "There are too few shortcuts to make folders from them.")); return; }
        Try(new Action[] { () => PulpitUklad.Tidy(Files, groups.Select(g => (g.Key, g.Select(t => t.Item.Path).ToList()))) });
    }
}
