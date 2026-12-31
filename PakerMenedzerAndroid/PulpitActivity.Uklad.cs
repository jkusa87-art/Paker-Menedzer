using System.Globalization;
using Android.Appwidget;
using Android.Content;
using Android.Graphics;
using Android.Text;
using Android.Views;
using Android.Widget;
using Paker.Desktop;
using Path = System.IO.Path;

namespace PakerMenedzer.Droid;

/// <summary>Układanie ikon palcem, okno „Dodaj” z rozwijanymi kategoriami, aplikacje z telefonu i widżet.</summary>
public sealed partial class PulpitActivity
{
    private string Here => Path.GetRelativePath(Store.Root, dir).Replace('\\', '/');

    // ───────── przeciąganie ─────────
    private readonly List<(View View, int Index)> spots = new(); private readonly List<(View View, PulpitLayout.Frame Frame)> plates = new();
    private Cell? held; private View? heldView, raised; private View line = null!; private View? trashButton, upButton; private float touchX, touchY; private bool away; private int creep;
    private enum Drop { None, Folder, Vault, Join, Beside, Frame, Trash, Up }
    private sealed record Target(Drop What, View? View = null, int Index = -1, bool After = false, PulpitLayout.Frame? Frame = null);

    public override bool DispatchTouchEvent(MotionEvent? e) { if (e != null) { touchX = e.GetX(); touchY = e.GetY(); } return base.DispatchTouchEvent(e); }

    /// <summary>Przytrzymanie ikony: puszczenie w miejscu pokazuje menu, a przesunięcie ją przenosi.</summary>
    private void Hold(Cell c, View v)
    {
        if (c.Inner != null || c.Trashed != null || !v.IsInTouchMode || held != null || link.IconsLocked) { CellMenu(c); return; }
        held = c; heldView = v; away = false;
        if (!v.StartDragAndDrop(ClipData.NewPlainText("", ""), new View.DragShadowBuilder(v), null, 0)) { held = null; heldView = null; CellMenu(c); return; }
        v.Alpha = 0.35f; Creep();
    }

    private Rect Place(View v) { var at = new int[2]; var from = new int[2]; v.GetLocationInWindow(at); root.GetLocationInWindow(from); int x = at[0] - from[0], y = at[1] - from[1]; return new Rect(x, y, x + v.Width, y + v.Height); }

    private bool OnDrag(DragEvent e)
    {
        if (held is not { } c) return false;
        switch (e.Action)
        {
            case DragAction.Started: return true;
            case DragAction.Location:
                var from = new int[2]; root.GetLocationInWindow(from);
                if (!away && Math.Abs(e.GetX() + from[0] - touchX) + Math.Abs(e.GetY() + from[1] - touchY) > D(22)) away = true;
                if (away) { Point(Aim(e.GetX(), e.GetY())); var zone = Place(HasBoard ? board : view); creep = e.GetY() < zone.Top + D(44) && e.GetY() > zone.Top ? -1 : e.GetY() > zone.Bottom - D(44) && e.GetY() < zone.Bottom ? 1 : 0; }
                return true;
            case DragAction.Drop:
                var to = away ? Aim(e.GetX(), e.GetY()) : null; Still(); root.Post(() => { if (IsDestroyed || link.Locked) return; if (to == null) CellMenu(c); else Land(c, to); }); return true;
            case DragAction.Ended: Still(); return true;
        }
        return true;
    }

    private void Still() { if (heldView != null) heldView.Alpha = 1; held = null; heldView = null; creep = 0; Point(null); }

    /// <summary>Palec przy krawędzi przewija Pulpit.</summary>
    private async void Creep() { while (held != null && !IsDestroyed) { if (creep != 0) { if (HasBoard) board.ScrollBy(0, creep * D(7)); else view.ScrollListBy(creep * D(7)); } await Task.Delay(16); } }

    private Target Aim(float fx, float fy)
    {
        int x = (int)fx, y = (int)fy;
        if (trashButton is { IsShown: true } bin && Place(bin).Contains(x, y)) return new(Drop.Trash, bin);
        if (upButton is { IsShown: true } up && !AtRoot && Place(up).Contains(x, y)) return new(Drop.Up, up);
        foreach (var (v, i) in HasBoard ? spots : Enumerable.Range(0, view.ChildCount).Select(k => (view.GetChildAt(k)!, view.FirstVisiblePosition + k)).ToList())
        {
            if (i >= cells.Count || !v.IsShown) continue;
            var r = Place(v); if (!r.Contains(x, y)) continue;
            var c = cells[i]; if (c.Path == held?.Path) return new(Drop.None);
            float at = (fx - r.Left) / Math.Max(1, r.Width()); bool folder = c.Folder && !c.Vault, solid = held is { Folder: true };
            if (at is > 0.24f and < 0.76f)
            {
                if (folder) return new(Drop.Folder, v, i);
                if (c.Vault && held is { App: null, Phone: null, Vault: false }) return new(Drop.Vault, v, i);
                if (!solid && !c.Vault) return new(Drop.Join, v, i);
            }
            return new(Drop.Beside, v, i, at > 0.5f);
        }
        if (HasBoard) foreach (var (v, f) in plates) if (v.IsShown && Place(v).Contains(x, y)) return new(Drop.Frame, v, Frame: f);
        return Place(HasBoard ? board : view).Contains(x, y) ? new(Drop.Beside, null, cells.Count - 1, true) : new(Drop.None);
    }

    /// <summary>Kreska = tu stanie ikona; powiększenie = wpadnie do środka.</summary>
    private void Point(Target? t)
    {
        var big = t is { What: not (Drop.None or Drop.Beside) } ? t.View : null;
        if (raised != big) { if (raised != null) { raised.ScaleX = 1; raised.ScaleY = 1; } raised = big; if (big != null) { float s = t!.What == Drop.Frame ? 1.02f : 1.16f; big.ScaleX = s; big.ScaleY = s; } }
        if (t is { What: Drop.Beside, View: { } v } && line.Parent is View box)
        {
            var r = Place(v); var b = Place(box); line.TranslationX = (t.After ? r.Right : r.Left) - b.Left - D(2.5f); line.TranslationY = r.Top - b.Top + D(6); line.Visibility = ViewStates.Visible;
        }
        else line.Visibility = ViewStates.Gone;
    }

    private void Land(Cell c, Target t)
    {
        var hit = t.Index >= 0 && t.Index < cells.Count ? cells[t.Index] : null; bool frames = AtRoot && link.Layout.Frames.Count > 0;
        switch (t.What)
        {
            case Drop.Trash: if (c.Vault) CellMenu(c); else Try(() => Store.Trash(c.Path)); break; // Sejf pyta w menu
            case Drop.Up: Try(() => Store.Move(c.Path, Path.GetDirectoryName(dir)!)); break;
            case Drop.Folder when hit != null: Try(() => Store.Move(c.Path, hit.Path)); break;
            case Drop.Vault: IntoVault(c); break;
            case Drop.Frame when t.Frame != null: Put(c.Name, t.Frame); SaveExtras(); break;
            case Drop.Join when hit != null:
                var same = Kind(c) is { } kind && kind == Kind(hit) ? CategoryTitle(kind) : null; var name = same ?? L.Pick("Nowy folder", "New folder");
                AskName(L.Pick("Nowy folder", "New folder"), PulpitStore.SafeName(name), n => Try(() =>
                {
                    var names = cells.Select(x => x.Name).ToList(); var box = Store.NewFolder(dir, n); var made = Path.GetFileName(box); Store.Move(hit.Path, box); Store.Move(c.Path, box);
                    names.Remove(c.Name); int at = names.IndexOf(hit.Name); if (at >= 0) names[at] = made; PulpitKolejnosc.Set(Here, names);
                    if (frames) { Put(c.Name, null); link.Layout.Rename(hit.Name, made); link.SaveLayout(); }
                }));
                break;
            case Drop.Beside when hit != null:
                var order = cells.Select(x => x.Name).ToList(); order.Remove(c.Name); int to = order.IndexOf(hit.Name); order.Insert(to < 0 ? order.Count : to + (t.After ? 1 : 0), c.Name); PulpitKolejnosc.Set(Here, order);
                if (frames) { var into = t.View == null ? null : link.Layout.Frames.FirstOrDefault(f => f.Items.Contains(hit.Name, StringComparer.OrdinalIgnoreCase)); Put(c.Name, into); SaveExtras(); } else Reload();
                break;
        }
    }

    /// <summary>To samo co przeciąganie, tylko z pilota.</summary>
    private void Shift(Cell c, int by)
    {
        if (IconsLocked()) return;
        var order = cells.Select(x => x.Name).ToList(); int at = order.IndexOf(c.Name), to = at + by; if (at < 0 || to < 0 || to >= order.Count) return;
        (order[at], order[to]) = (order[to], order[at]); PulpitKolejnosc.Set(Here, order); Reload(); if (!HasBoard) view.SetSelection(to);
    }

    // ───────── porządkowanie ─────────
    private void SortMenu()
    {
        if (trash || V != null || IconsLocked()) return;
        Menu(L.Pick("Ułóż ikony", "Arrange icons"), (L.Pick("Według nazwy", "By name"), () => { PulpitKolejnosc.Set(Here, null); Reload(); }),
            (L.Pick("Według rodzaju", "By type"), () => { PulpitKolejnosc.Set(Here, cells.OrderBy(c => c.Folder ? 0 : c.App != null ? 1 : c.Phone != null ? 2 : 3).ThenBy(c => c.Folder || c.App != null || c.Phone != null ? "" : Path.GetExtension(c.Name).ToLowerInvariant()).ThenBy(Shown, StringComparer.CurrentCultureIgnoreCase).Select(c => c.Name).ToList()); Reload(); }),
            (L.Pick("Aplikacje do folderów według kategorii", "Apps into folders by category"), () => Confirm(L.Pick("Skróty do aplikacji trafią do folderów z nazwami kategorii. Pliki i ikony w ramkach zostaną na miejscu.", "App shortcuts will go into folders named after categories. Files and icons in frames stay where they are."), L.Pick("Ułóż ikony", "Arrange icons"), Tidy)));
    }

    private async void Tidy()
    {
        await LoadPhone(); if (IsDestroyed || link.Locked || trash || V != null) return;
        var framed = AtRoot ? link.Layout.Frames.SelectMany(f => f.Items).ToHashSet(StringComparer.OrdinalIgnoreCase) : new();
        var groups = cells.Where(c => !framed.Contains(c.Name)).Select(c => (Cell: c, Kind: Kind(c))).Where(x => x.Kind != null).GroupBy(x => x.Kind!).Where(g => g.Count() > 1).ToList();
        if (groups.Count == 0) { Say(L.Pick("Za mało skrótów, żeby zrobić z nich foldery.", "There are too few shortcuts to make folders from them.")); return; }
        Try(() => { foreach (var g in groups) { var name = PulpitStore.SafeName(CategoryTitle(g.Key)); var box = Path.Combine(dir, name); if (!Directory.Exists(box)) box = Store.NewFolder(dir, name); foreach (var (c, _) in g) Store.Move(c.Path, box); } });
    }

    // ───────── kategorie ─────────
    private static readonly string[] KindOrder = { "multimedia", "rozrywka", "rozmowy", "siec", "biuro", "pliki", "narzedzia", "bezpieczenstwo", "mapy", "wiadomosci", "inne" };
    private static List<PulpitTelefon.App>? phone;

    private async Task LoadPhone()
    {
        var skip = (catalog?.Apps ?? new()).Where(a => a.Android != null).Select(a => a.Android!.Package).ToHashSet();
        try { phone = await Task.Run(() => PulpitTelefon.All(this, skip)); } catch (Java.Lang.Exception e) { Android.Util.Log.Warn("PAKER", "apps: " + e.Message); phone ??= new(); }
    }

    private string KindOf(string id) => id is "rozmowy" or "mapy" or "wiadomosci" or "inne" || catalog?.Categories.Any(c => c.Id == id) == true ? id : id is "siec" or "pliki" or "bezpieczenstwo" && catalog?.Categories.Any(c => c.Id == "narzedzia") == true ? "narzedzia" : "inne";
    private string? Kind(Cell c) => c.App != null ? KindOf(c.App.Category ?? "inne") : c.Phone != null ? KindOf(phone?.FirstOrDefault(p => p.Component == c.Phone)?.Category ?? "inne") : null;
    private string CategoryTitle(string id) => id switch
    {
        "rozmowy" => L.Pick("Rozmowy i społeczności", "Chat and social"), "mapy" => L.Pick("Mapy i podróże", "Maps and travel"), "wiadomosci" => L.Pick("Wiadomości", "News"), "inne" => L.Pick("Inne aplikacje", "Other apps"),
        _ => catalog?.Categories.FirstOrDefault(c => c.Id == id)?.Name is { } n ? n.GetValueOrDefault(L.Lang) ?? n.GetValueOrDefault("en") ?? id : id,
    };

    // ───────── aplikacje z telefonu ─────────
    private async void PhoneIcon(ImageView into, string component, string tag)
    {
        into.SetImageResource(Resource.Mipmap.appicon); into.ImageAlpha = 70; int size = D(54);
        var got = await Task.Run(() => PulpitTelefon.Icon(this, component, size)); if (IsDestroyed || into.Tag?.ToString() != tag) return;
        if (got != null) { into.ImageAlpha = 255; into.SetImageBitmap(got); }
    }

    private void OpenPhone(Cell c)
    {
        if (PulpitTelefon.Launch(this, c.Phone!)) return;
        Confirm(L.Pick("Tej aplikacji nie ma już na tym urządzeniu. Usunąć skrót?", "This app is no longer on this device. Remove the shortcut?"), L.S("uninstall"), () => Try(() => Store.Trash(c.Path)));
    }

    private void AppInfo(Cell c)
    {
        try { StartActivity(new Intent(Android.Provider.Settings.ActionApplicationDetailsSettings, Android.Net.Uri.FromParts("package", c.Phone!.Split('/')[0], null))); } catch (ActivityNotFoundException e) { Say(PulpitLink.Explain(e)); }
    }

    // ───────── okno „Dodaj” ─────────
    private sealed record Tile(string Text, Func<int, Bitmap>? Art = null, AppEntry? App = null, PulpitTelefon.App? Phone = null, Action? Run = null);
    private LinearLayout? sheet; private static readonly HashSet<string> unfolded = new() { "utworz", "multimedia" };

    private void HideSheet()
    {
        if (sheet == null) return;
        (GetSystemService(InputMethodService) as Android.Views.InputMethods.InputMethodManager)?.HideSoftInputFromWindow(sheet.WindowToken, 0);
        root.RemoveView(sheet); sheet = null; for (int i = 0; i < root.ChildCount; i++) root.GetChildAt(i)!.Visibility = ViewStates.Visible;
        Reload(); if (Window?.DecorView is { IsInTouchMode: false }) tasks.GetChildAt(0)?.RequestFocus();
    }

    /// <summary>Wszystko, co da się położyć na Pulpicie: nowe pliki, dodatki, programy Paker i aplikacje z telefonu. Baner na dole zostaje.</summary>
    private void AddSheet()
    {
        if (link.Locked || trash || V != null || sheet != null) return;
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical }; sheet = box; box.SetBackgroundColor(Ui.Bg);
        var top = new LinearLayout(this); top.SetGravity(GravityFlags.CenterVertical); top.SetPadding(D(6), D(4), D(10), D(4)); top.SetBackgroundColor(Ui.Card);
        var search = new EditText(this) { Hint = L.Pick("Szukaj…", "Search…") }; search.SetSingleLine(true); search.SetTextColor(Ui.Ink); search.SetHintTextColor(Ui.Muted); search.SetTextSize(Android.Util.ComplexUnitType.Sp, 16); search.ImeOptions = Android.Views.InputMethods.ImeAction.Search; PakerKlawiatura.Attach(this, search);
        top.AddView(search, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f)); top.AddView(Ui.Btn(this, L.Pick("Gotowe", "Done"), true, HideSheet), Ui.Lp(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent, 0, 8, 0, 0, 0, this));
        box.AddView(top); var scroll = new ScrollView(this); var list = new LinearLayout(this) { Orientation = Orientation.Vertical }; list.SetPadding(D(8), D(4), D(8), D(12)); scroll.AddView(list); box.AddView(scroll, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, 0, 1f));
        for (int i = 0; i < root.ChildCount - 1; i++) root.GetChildAt(i)!.Visibility = ViewStates.Gone;
        root.AddView(box, 0, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, 0, 1f));

        void Draw() => PakerPilot.Keep(list, () =>
        {
            list.RemoveAllViews(); var words = search.Text?.Trim() ?? ""; int shown = 0;
            foreach (var (id, title, tiles) in Sections())
            {
                var match = words.Length == 0 ? tiles : tiles.Where(t => CultureInfo.CurrentCulture.CompareInfo.IndexOf(t.Text, words, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0).ToList();
                if (match.Count == 0) continue;
                shown++; bool open = words.Length > 0 || unfolded.Contains(id);
                var head = Ui.Label(this, (open ? "▾  " : "▸  ") + title + "  (" + match.Count + ")", 16, Ui.Ink, true); head.SetPadding(D(12), D(12), D(12), D(12)); head.Background = Ui.Round(this, Ui.Card, 10, Ui.Line); head.Clickable = true; head.Focusable = true; head.Tag = "rozdzial";
                head.Click += (_, _) => { if (words.Length > 0) return; if (!unfolded.Remove(id)) unfolded.Add(id); Draw(); };
                list.AddView(head, Ui.Lp(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, 0, 0, 6, 0, 0, this)); if (!open) continue;
                var flow = new Flow(this, D(88), D(2)); foreach (var t in match) flow.AddView(TileView(t)); list.AddView(flow, Ui.Lp(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, 0, 0, 4, 0, 4, this));
            }
            var hint = Ui.Label(this, shown == 0 ? L.Pick("Nic nie znaleziono.", "Nothing found.") : L.Pick("Na Pulpicie przytrzymaj ikonę, żeby otworzyć jej menu, albo przeciągnij ją: obok innej, na folder lub na drugą ikonę.", "On the desktop, hold an icon to open its menu, or drag it: next to another one, onto a folder or onto a second icon."), 13, Ui.Muted);
            hint.SetPadding(D(8), D(12), D(8), 0); list.AddView(hint);
        });
        search.TextChanged += (_, _) => Draw(); Draw(); if (!root.IsInTouchMode) list.GetChildAt(0)?.RequestFocus();
        async void Fresh() { bool first = phone == null; int was = phone?.Count ?? 0; await LoadPhone(); if (!IsDestroyed && sheet == box && (first || phone!.Count != was)) Draw(); }
        Fresh();
    }

    private IEnumerable<(string Id, string Title, List<Tile> Tiles)> Sections()
    {
        void Then(Action run) { HideSheet(); run(); }
        Tile Doc(string name, PulpitStore.DocKind kind) => new(name, s => PulpitRys.FileIcon(PulpitStore.ExtOf(kind), s), Run: () => Then(() => AskName(name, name, n => Try(() => { var path = Store.NewDocument(dir, n, kind); if (kind == PulpitStore.DocKind.Text) Edit(path); }))));
        string Mark(string kind) => link.Extras.List.Any(e => e.Kind == kind) ? "☑ " : "☐ ";
        var folder = L.Pick("Nowy folder", "New folder");
        var make = new List<Tile> { new(L.Pick("Dodaj pliki…", "Add files…"), s => PulpitRys.FileIcon("", s), Run: () => Then(Pick)), new(L.Pick("Folder", "Folder"), PulpitRys.Folder, Run: () => Then(() => AskName(folder, folder, n => Try(() => Store.NewFolder(dir, n))))) };
        if (PhotosApi.Ready || link.Photos.Known) make.Add(new(L.Pick("Kopiuj ze Zdjęć Google…", "Copy from Google Photos…"), s => PulpitRys.FileIcon(".jpg", s), Run: () => Then(PhotosMenu)));
        make.Add(Doc(L.Pick("Plik tekstowy", "Text file"), PulpitStore.DocKind.Text)); make.Add(Doc(L.Pick("Dokument", "Document"), PulpitStore.DocKind.Document)); make.Add(Doc(L.Pick("Arkusz", "Spreadsheet"), PulpitStore.DocKind.Sheet)); make.Add(Doc(L.Pick("Prezentacja", "Presentation"), PulpitStore.DocKind.Slides));
        if (AtRoot)
        {
            make.Add(new(L.Pick("Nowy Sejf", "New vault") + "…", PulpitRys.Vault, Run: () => Then(() => NewVault()))); make.Add(new(L.Pick("Karteczka", "Sticky note"), PulpitRys.Note, Run: () => Then(() => EditNote(null)))); make.Add(new(L.Pick("Ramka na ikony", "Icon frame"), PulpitRys.Frame, Run: () => Then(NewFrame)));
            make.Add(new(Mark(PulpitExtra.Clock) + L.Pick("Zegar", "Clock"), PulpitRys.ClockIcon, Run: () => Then(() => Toggle(PulpitExtra.Clock)))); make.Add(new(Mark(PulpitExtra.Calendar) + L.Pick("Kalendarz", "Calendar"), PulpitRys.CalendarIcon, Run: () => Then(() => Toggle(PulpitExtra.Calendar))));
        }
        make.Add(new(L.Pick("Ułóż ikony", "Arrange icons"), PulpitRys.SortIcon, Run: () => Then(SortMenu))); if (!PulpitTelefon.Tv(this)) make.Add(new(L.Pick("Widżet na ekranie telefonu", "Widget on the phone’s screen"), PulpitRys.WidgetIcon, Run: () => Then(PinWidget)));
        yield return ("utworz", L.Pick("Utwórz", "Create"), make);
        var apps = (catalog?.Apps ?? new()).Where(IsHere).Select(a => (Kind: KindOf(a.Category ?? "inne"), Tile: new Tile(a.Title, App: a))).Concat((phone ?? new()).Select(p => (Kind: KindOf(p.Category), Tile: new Tile(p.Label, Phone: p)))).ToLookup(x => x.Kind, x => x.Tile);
        foreach (var id in KindOrder) if (apps[id].Any()) yield return (id, CategoryTitle(id), apps[id].ToList());
    }

    private string? Shortcut(Tile t)
    {
        if (t.App != null) return Path.Combine(dir, t.App.Id + PulpitStore.ShortcutExt) is var p && File.Exists(p) ? p : null;
        try { return Directory.EnumerateFiles(dir, "*" + PulpitStore.PhoneExt).FirstOrDefault(f => PulpitStore.PhoneOf(f) == t.Phone!.Component); } catch (IOException) { return null; }
    }

    private View TileView(Tile t)
    {
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical, Clickable = true, Focusable = true }; box.SetGravity(GravityFlags.CenterHorizontal); box.SetPadding(D(3), D(8), D(3), D(6));
        box.Background = new Android.Graphics.Drawables.RippleDrawable(Android.Content.Res.ColorStateList.ValueOf(Color.Argb(60, 127, 127, 127)), null, Ui.Round(this, Color.White, 10));
        var icon = new ImageView(this) { Tag = t.App?.Id ?? t.Phone?.Component ?? "" }; icon.SetScaleType(ImageView.ScaleType.FitCenter); box.AddView(icon, new LinearLayout.LayoutParams(D(48), D(48)));
        var text = Ui.Label(this, t.Text, 12, Ui.Ink); text.Gravity = GravityFlags.CenterHorizontal; text.SetLines(2); text.Ellipsize = TextUtils.TruncateAt.End; text.SetPadding(0, D(4), 0, 0); box.AddView(text, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        if (t.Art != null) icon.SetImageBitmap(t.Art(D(48))); else if (t.App != null) AppIcon(icon, t.App, t.App.Id); else PhoneIcon(icon, t.Phone!.Component, t.Phone.Component);
        if (t.Run != null) { box.Click += (_, _) => t.Run(); return box; }
        void State() { bool on = Shortcut(t) != null; text.Text = (on ? "✓ " : "") + t.Text; text.SetTextColor(on ? Ui.Good : Ui.Ink); box.Selected = on; }
        // drugie dotknięcie cofa: skrót idzie do kosza
        box.Click += (_, _) => { try { if (Shortcut(t) is { } old) Store.Trash(old); else if (t.App != null) Store.AddShortcut(dir, t.App.Id); else Store.AddPhone(dir, t.Phone!.Component, t.Phone.Label); link.Soon(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Fail(e); } State(); };
        State(); return box;
    }

    // ───────── widżet ─────────
    private void PinWidget()
    {
        if (AppWidgetManager.GetInstance(this) is { IsRequestPinAppWidgetSupported: true } m && m.RequestPinAppWidget(PulpitWidzet.Me(this), null, null)) return;
        Say(L.Pick("Ten ekran główny nie przyjmuje widżetów z aplikacji. Przytrzymaj palcem puste miejsce na ekranie telefonu, wybierz „Widżety” i znajdź Pulpit Paker.", "This home screen doesn’t accept widgets from apps. Hold an empty spot on the phone’s screen, choose “Widgets” and find Paker Desktop."));
    }

    /// <summary>Wejście z widżetu: „Dodaj”, folder albo plik.</summary>
    private async void Follow(Intent? i)
    {
        if (i == null || link.Locked) return;
        bool add = i.GetBooleanExtra("dodaj", false); var name = i.GetStringExtra("co"); i.RemoveExtra("dodaj"); i.RemoveExtra("co"); if (!add && name == null) return;
        for (int k = 0; k < 150 && catalog == null; k++) await Task.Delay(100);
        if (IsDestroyed || link.Locked) return;
        HideSheet(); if (V != null) Sejf.Close(); trash = false; dir = Store.Root; Fill(); Reload();
        if (add) AddSheet(); else if (cells.FirstOrDefault(c => c.Name == name) is { } c) Open(c);
    }
}
