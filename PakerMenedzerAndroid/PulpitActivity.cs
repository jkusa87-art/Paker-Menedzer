using System.Text;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.OS;
using Android.Views;
using Android.Widget;
using AndroidX.Core.Content;
using Paker.Desktop;
using Path = System.IO.Path;
using Uri = Android.Net.Uri;

namespace PakerMenedzer.Droid;

/// <summary>Pulpit Paker na Androidzie: pliki, foldery i skróty na tapecie, kosz, synchronizacja z Dyskiem Google, historia i wcześniejsze wersje.</summary>
[Activity(Name = "io.github.jkusa87art.pakermenedzer.PulpitActivity", Label = "Paker", Exported = false, Theme = "@style/PakerTheme", WindowSoftInputMode = SoftInput.AdjustResize,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden | ConfigChanges.UiMode | ConfigChanges.Density | ConfigChanges.Navigation)]
public sealed partial class PulpitActivity : Activity
{
    private const int PickFiles = 71, SaveFile = 72, SaveKey = 73, PickWall = 74;
    private sealed record Cell(string Name, string Path, bool Folder, bool Vault, AppEntry? App, PulpitStore.Trashed? Trashed, PulpitVault.Item? Inner = null, string? Phone = null);

    private PulpitLink link = null!; private PulpitStore Store => link.Store;
    private Catalog? catalog; private string dir = ""; private bool trash, dark, side, front, asked;
    private List<Cell> cells = new(); private Items grid = null!; private GridView view = null!; private PulpitRys.Wall wall = null!;
    private TextView title = null!, note = null!, empty = null!; private LinearLayout tasks = null!, root = null!; private string? saving; private int round;
    private static readonly Dictionary<string, Bitmap?> AppIcons = new(); private static readonly Dictionary<string, (long Time, Bitmap? Image)> Thumbs = new(); private static readonly SemaphoreSlim ThumbGate = new(2);
    private int D(float v) => Ui.Dp(this, v);

    protected override void OnCreate(Bundle? state)
    {
#if PULPIT_TEST
        if (Intent?.GetStringExtra("lang") is { } lang) L.Setting = lang;
        if (Intent?.GetStringExtra("theme") is { } theme) PakerBar.Theme = theme;
#endif
        dark = PakerBar.IsDark(this); SetTheme(dark ? Resource.Style.PakerThemeDark : Resource.Style.PakerTheme);
        base.OnCreate(state); Ui.Init(dark); link = PulpitLink.Get();
        dir = state?.GetString("dir") is { } old && Directory.Exists(old) ? old : Store.Root; trash = state?.GetBoolean("kosz") ?? false; saving = state?.GetString("zapis"); node = V != null ? state?.GetString("wezel") ?? "" : ""; pickInto = state?.GetString("do-sejfu") ?? ""; if (V is { } still && state != null) dir = Path.GetDirectoryName(still.Dir)!; else Sejf.Close();
        if (OperatingSystem.IsAndroidVersionAtLeast(30)) { Window!.SetDecorFitsSystemWindows(false); }
        Build(); link.Changed += OnLink; link.Said += Say; link.Photos.Changed += OnPhotos; link.Photos.Done += PhotosDone; Sejf.Closed += OnVaultClosed; Sejf.Changed += OnVaultChanged; link.LockChanged += Shield; Shield();
        if (OperatingSystem.IsAndroidVersionAtLeast(30)) Window!.InsetsController?.SetSystemBarsAppearance(dark ? 0 : 24, 24);
        _ = LoadApps(); if (state == null) Follow(Intent);
#if PULPIT_TEST
        _ = PulpitProba.RunAsync(link);
#endif
    }

    protected override void OnDestroy() { link.Changed -= OnLink; link.Said -= Say; link.Photos.Changed -= OnPhotos; link.Photos.Done -= PhotosDone; Sejf.Closed -= OnVaultClosed; Sejf.Changed -= OnVaultChanged; link.LockChanged -= Shield; if (IsFinishing) Sejf.Close(); base.OnDestroy(); }
    protected override void OnSaveInstanceState(Bundle outState) { base.OnSaveInstanceState(outState); outState.PutString("dir", dir); outState.PutBoolean("kosz", trash); outState.PutString("zapis", saving); outState.PutString("wezel", node); outState.PutString("do-sejfu", pickInto); }

    protected override void OnResume()
    {
        base.OnResume(); front = true; bool was = link.Locked; link.Back(); if (link.Locked != was || link.Locked) Shield(); GiveIcons(); Reload(); link.Soon(800); Ask(); link.Photos.Resume(); if (told is { } t) { told = null; PhotosDone(t.Text, t.Retry); } _ = Rounds(++round); _ = Clock(round);
    }
    // plik mógł zostać zmieniony w innym programie, więc przy wyjściu i powrocie sprawdzamy od razu
    protected override void OnPause() { front = false; round++; link.Soon(300); base.OnPause(); }
    protected override void OnStop() { link.Left(); PulpitWidzet.Refresh(this); base.OnStop(); }
    protected override void OnNewIntent(Intent? intent) { base.OnNewIntent(intent); Follow(intent); }
    public override void OnUserInteraction() { base.OnUserInteraction(); Sejf.Touch(); }
    private async Task Clock(int mine) { while (mine == round && !IsDestroyed) { foreach (var t in ticks.ToList()) t(); await Task.Delay(60_050 - DateTime.Now.Second * 1000 - DateTime.Now.Millisecond); } }
    private async Task Rounds(int mine) { while (mine == round && !IsDestroyed) { await Task.Delay(120_000); if (mine == round) link.Soon(0); } }

    public override void OnConfigurationChanged(Android.Content.Res.Configuration newConfig)
    {
        base.OnConfigurationChanged(newConfig);
        if (dark != PakerBar.IsDark(this)) { Recreate(); return; }
        bool adding = sheet != null; Build(); Shield(); Reload(); if (adding && !link.Locked) AddSheet();
    }

    public override void OnBackPressed()
    {
        if (!link.Locked && sheet != null) { HideSheet(); return; }
        if (!link.Locked && Up()) return;
#pragma warning disable CA1422
        base.OnBackPressed();
#pragma warning restore CA1422
    }

    public override bool DispatchKeyEvent(KeyEvent? e)
    {
        if (e == null || view == null) return base.DispatchKeyEvent(e);
        if (link.Locked) return PinKey(e) || PakerPilot.Key(this, e) || base.DispatchKeyEvent(e);
        if (sheet != null) return PakerPilot.Key(this, e, sheet.FindViewWithTag("rozdzial") ?? sheet) || base.DispatchKeyEvent(e);
        if (e.Action == KeyEventActions.Down && e.KeyCode is Keycode.Menu or Keycode.Settings)
        {
            if (e.RepeatCount == 0) { if (HasBoard) { if (board.FindFocus() is not { } on || on == board || !on.PerformLongClick()) ShowSettings(); } else if (view.HasFocus && view.SelectedItemPosition is >= 0 and var i && i < cells.Count) CellMenu(cells[i]); else ShowSettings(); }
            return true;
        }
        return PakerPilot.Key(this, e, HasBoard ? boardBox : cells.Count > 0 ? view : tasks.GetChildAt(0)) || base.DispatchKeyEvent(e);
    }

    /// <summary>Folder wyżej albo z kosza na pulpit; false = jesteśmy już na samej górze.</summary>
    private bool Up()
    {
        if (trash) { trash = false; Fill(); Reload(); return true; }
        if (V is { } v) { if (node.Length > 0) { node = v.Find(node)?.Parent ?? ""; Reload(); } else Sejf.Close(); return true; }
        if (dir.Equals(Store.Root, StringComparison.OrdinalIgnoreCase)) return false;
        dir = Path.GetDirectoryName(dir)!; Reload(); return true;
    }

    // ───────── szkielet ekranu ─────────
    private void Build()
    {
        side = PakerAds.Sideways(this);
        root = new LinearLayout(this) { Orientation = Orientation.Vertical }; lockView = null; sheet = null; // tapeta leży pod całym ekranem, także pod belkami
        if (OperatingSystem.IsAndroidVersionAtLeast(30)) root.SetOnApplyWindowInsetsListener(new InsetsListener());
        wall = new PulpitRys.Wall(this) { Name = link.Wallpaper }; PulpitRys.Soft = wall.Name == PulpitTapeta.Name;
        var top = PakerBar.Build(this, ShowSettings); top.Tag = "paker-top"; top.Background = Ui.Round(this, PulpitRys.Glass, 20, PulpitRys.Edge); top.SetGravity(GravityFlags.CenterVertical);
        top.SetPadding(D(4), D(2), D(12), D(2)); top.SetMinimumHeight(D(side ? 44 : 52));
        var back = Ui.Label(this, "←", 24, Ui.Ink); upButton = back; back.Gravity = GravityFlags.Center; back.Focusable = true; back.ContentDescription = L.Pick("Wstecz", "Back"); back.Click += (_, _) => { if (!Up()) Finish(); };
        top.AddView(back, 0, new LinearLayout.LayoutParams(D(44), D(44)));
        var names = new LinearLayout(this) { Orientation = Orientation.Vertical };
        title = Ui.Label(this, "", 16, Ui.Ink, true); title.SetSingleLine(true); title.Ellipsize = Android.Text.TextUtils.TruncateAt.Start; names.AddView(title);
        names.AddView(Ui.Label(this, L.Pick("wersja testowa", "test version"), 12, Ui.Muted));
        top.AddView(names, 1, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
        root.AddView(top, Ui.Lp(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, 0, 8, 4, 8, 4, this));

        var place = new FrameLayout(this);
        grid = new Items(() => cells.Count, CellView);
        view = new GridView(this) { StretchMode = StretchMode.StretchColumnWidth, VerticalScrollBarEnabled = false, Adapter = grid, ContentDescription = L.Pick("Pulpit Paker", "Paker Desktop") };
        view.SetNumColumns(-1); view.SetColumnWidth(D(80)); view.SetVerticalSpacing(D(8)); view.SetHorizontalSpacing(D(8)); view.SetPadding(D(8), D(8), D(8), D(8)); view.SetClipToPadding(false);
        view.ItemClick += (_, e) => { if (e.Position < cells.Count) Open(cells[e.Position]); };
        view.ItemLongClick += (_, e) => { e.Handled = true; if (e.Position < cells.Count && e.View != null) Hold(cells[e.Position], e.View); };
        place.AddView(view, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));
        board = new ScrollView(this) { VerticalScrollBarEnabled = false, Visibility = ViewStates.Gone }; boardBox = new LinearLayout(this) { Orientation = Orientation.Vertical }; boardBox.SetPadding(D(8), D(10), D(8), D(10)); board.AddView(boardBox);
        place.AddView(board, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));
        empty = Ui.Label(this, "", 15, Color.White); empty.Gravity = GravityFlags.Center; empty.SetPadding(D(32), D(32), D(32), D(32)); PulpitRys.Caption(this, empty);
        place.AddView(empty, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, GravityFlags.Center));
        line = new View(this) { Visibility = ViewStates.Gone, Background = Ui.Round(this, Ui.Accent, 3) }; place.AddView(line, new FrameLayout.LayoutParams(D(5), D(70))); root.Drag += (_, e) => e.Handled = e.Event != null && OnDrag(e.Event);

        note = Ui.Label(this, "", 12, Ui.Muted); note.SetPadding(D(14), D(6), D(14), 0); note.SetMaxLines(side ? 14 : 4);
        tasks = new LinearLayout(this) { Orientation = side ? Orientation.Vertical : Orientation.Horizontal }; tasks.SetPadding(D(8), D(6), D(8), D(6));
        var bar = new LinearLayout(this) { Orientation = Orientation.Vertical }; var dock = Ui.Round(this, PulpitRys.Glass, 22, PulpitRys.Edge);
        if (side)
        {   // telewizor albo telefon bokiem: przyciski po lewej, ikony po prawej
            bar.AddView(tasks); bar.AddView(note); var left = new ScrollView(this) { VerticalScrollBarEnabled = false }; left.Background = dock; left.AddView(bar);
            var body = new LinearLayout(this); body.AddView(left, Ui.Lp(D(200), ViewGroup.LayoutParams.MatchParent, 0, 8, 0, 0, 6, this)); body.AddView(place, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.MatchParent, 1f));
            root.AddView(body, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, 0, 1f));
        }
        else
        {
            root.AddView(place, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, 0, 1f)); bar.Background = dock; bar.AddView(note); bar.AddView(tasks);
            root.AddView(bar, Ui.Lp(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, 0, 8, 2, 8, 8, this));
        }
        root.AddView(PakerAds.Create(this, "menedzer"), new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        var screen = new FrameLayout(this); screen.AddView(wall, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent)); screen.AddView(root, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));
        if (OperatingSystem.IsAndroidVersionAtLeast(30)) Window!.InsetsController?.SetSystemBarsAppearance(dark || !PulpitRys.Soft && !link.Locked ? 0 : 24, 24);
        SetContentView(screen); PakerPilot.Attach(Window); root.RequestApplyInsets(); Fill();
    }

    /// <summary>Przyciski pod Pulpitem.</summary>
    private void Fill() => PakerPilot.Keep(tasks, () =>
    {
        tasks.RemoveAllViews(); trashButton = null;
        void Add(string text, bool primary, Action run, Bitmap? icon = null)
        {
            var b = Ui.Btn(this, text, primary, run);
            if (icon != null) { var d = new Android.Graphics.Drawables.BitmapDrawable(Resources, icon); d.SetBounds(0, 0, D(24), D(24)); b.SetCompoundDrawables(d, null, null, null); b.CompoundDrawablePadding = D(6); }
            if (!side)
            {   // jak w doku launchera: ikona, pod nią podpis
                if (icon != null) { var t = b.GetCompoundDrawables()[0]; b.SetCompoundDrawables(null, t, null, null); b.CompoundDrawablePadding = D(2); }
                if (!primary) b.Background = new Android.Graphics.Drawables.RippleDrawable(Android.Content.Res.ColorStateList.ValueOf(Color.Argb(42, 127, 127, 127)), null, Ui.Round(this, Color.White, 16));
                else b.Background = new Android.Graphics.Drawables.RippleDrawable(Android.Content.Res.ColorStateList.ValueOf(Color.Argb(42, 127, 127, 127)), Ui.Round(this, Ui.Accent, 16), null);
            }
            tasks.AddView(b, side ? Ui.Lp(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, 0, 0, 3, 0, 3, this) : Ui.Lp(0, ViewGroup.LayoutParams.MatchParent, 1f, 3, 0, 3, 0, this));
        }
        if (trash) { Add(L.Pick("Opróżnij kosz", "Empty trash"), false, EmptyTrash); Add(L.Pick("Pulpit Paker", "Paker Desktop"), true, () => Up()); return; }
        if (V != null)
        {
            Add("＋ " + L.Pick("Nowy", "New"), true, VaultNew); Add(L.Pick("Zamknij Sejf", "Close the vault"), false, () => Sejf.Close(), PulpitRys.Vault(D(24))); Add(L.Pick("Hasło", "Password"), false, VaultMenu);
            note.Text = L.Pick("Pliki tutaj są zaszyfrowane. Sejf zamknie się sam po {0} min bezczynności.", "The files here are encrypted. The vault closes by itself after {0} min of inactivity.").Replace("{0}", Sejf.Minutes.ToString()); note.Visibility = ViewStates.Visible; return;
        }
        Add("＋ " + L.Pick("Dodaj", "Add"), true, AddSheet); Add(L.Pick("Kosz", "Trash"), false, () => { trash = true; Fill(); Reload(); }, PulpitRys.Trash(TrashFull(), D(24))); trashButton = tasks.GetChildAt(tasks.ChildCount - 1);
        Add(L.Pick("Dysk Google", "Google Drive"), false, CloudMenu, PulpitRys.Cloud(link.Now, D(24)));
        note.Text = link.Photos.Message.Length > 0 ? link.Photos.Message : !link.Connected && link.Message.Length == 0 ? L.Pick("Pliki są tylko na tym urządzeniu. Znikną razem z Menedżerem, jeśli go odinstalujesz. Połącz Dysk Google, żeby mieć kopię.", "The files are only on this device. If you uninstall the manager, they go with it. Connect Google Drive to have a copy.") : link.Message;
        note.Visibility = note.Text?.Length > 0 ? ViewStates.Visible : ViewStates.Gone;
    });

    private bool TrashFull() { try { return !Store.TrashEmpty; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; } }

    private void OnLink(bool files)
    {
        if (IsDestroyed) return;
        // zmiany Sejfu z Dysku; w trakcie synchronizacji folder jest w połowie drogi
        if (V is { } v && link.Now != PulpitLink.Mood.Working) try { if (Directory.Exists(v.Dir)) { if (v.Scan()) files = true; } else Sejf.Close(true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        Fill(); if (files) Reload(); Ask();
    }
    private void Say(string text)
    {
        if (IsDestroyed) return;
        // dymek mieści od Androida 12 tylko dwie linijki
        if (text.Length > 70 && front && !IsFinishing) Show(Dialog().SetMessage(text)!.SetPositiveButton(L.S("ok"), (_, _) => { })!); else Toast.MakeText(this, text, ToastLength.Long)?.Show();
    }
    private void Fail(Exception e) => Say(PulpitLink.Explain(e));

    private void Try(Action act) { try { act(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Fail(e); } Fill(); Reload(); link.Soon(); }

    // ───────── ikony ─────────
    private void Reload()
    {
        if (link.Locked) { cells = new(); grid.NotifyDataSetChanged(); ShowBoard(); return; }
        if (!Directory.Exists(dir)) dir = Store.Root;
        try
        {
            cells = V is { } v ? v.Children(node).Select(i => new Cell(i.Name, "sejf:" + i.Id, i.Folder, false, null, null, i)).ToList() : trash ? Store.TrashItems().Where(t => !t.Inner).Select(t => new Cell(t.Name, t.DataPath, t.IsFolder, PulpitVault.IsVault(t.Name), null, t)).ToList()
                : PulpitKolejnosc.Sort(Here, Store.List(dir), e => e.Name).Select(e => new Cell(e.Name, e.Path, e.IsFolder, PulpitVault.IsVault(e.Name), e.AppId is { } id ? catalog?.Apps.FirstOrDefault(a => a.Id == id) : null, null, null, PulpitStore.PhoneOf(e.Path)))
                    // widać tylko programy zainstalowane na tym urządzeniu; skróty do pozostałych zostają w plikach dla komputera i innych urządzeń
                    .Where(c => c.App != null ? IsHere(c.App) : !c.Name.EndsWith(PulpitStore.ShortcutExt, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { cells = new(); Fail(e); }
        var rel = Path.GetRelativePath(Store.Root, dir); title.Text = V is { } at ? PulpitVault.Title(at.Dir) + (node.Length > 0 ? " › " + at.PathOf(node) : "") : trash ? L.Pick("Kosz", "Trash") : rel == "." ? L.Pick("Pulpit Paker", "Paker Desktop") : rel.Replace("/", " › ");
        empty.Text = cells.Count > 0 ? "" : trash ? L.Pick("Kosz jest pusty.", "The trash is empty.") : L.Pick("Pusto. Dodaj coś przyciskiem „Dodaj”.", "Nothing here yet. Add something with “Add”.");
        grid.NotifyDataSetChanged(); ShowBoard();
    }

    private static string Shown(Cell c) => c.App?.Title ?? NameShown(c.Name);
    internal static string NameShown(string name) => PulpitVault.IsVault(name) ? PulpitVault.Title(name) : name.EndsWith(PulpitStore.PhoneExt, StringComparison.OrdinalIgnoreCase) ? name[..^PulpitStore.PhoneExt.Length] : name;

    private View CellView(int index, View? old, ViewGroup? parent)
    {
        var box = old as LinearLayout; ImageView icon; TextView text;
        if (box == null)
        {
            box = new LinearLayout(this) { Orientation = Orientation.Vertical }; box.SetGravity(GravityFlags.CenterHorizontal); box.SetPadding(D(3), D(8), D(3), D(4)); box.Background = Ui.Round(this, PulpitRys.Tile, 16, PulpitRys.Soft ? PulpitRys.Clear(Ui.Card, 150) : PulpitRys.Edge);
            icon = new ImageView(this); icon.SetScaleType(ImageView.ScaleType.FitCenter); box.AddView(icon, new LinearLayout.LayoutParams(D(54), D(54)));
            text = Ui.Label(this, "", 12, Color.White); text.Gravity = GravityFlags.CenterHorizontal; text.SetLines(2); text.Ellipsize = Android.Text.TextUtils.TruncateAt.End; PulpitRys.Caption(this, text); text.SetPadding(0, D(4), 0, 0);
            box.AddView(text, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        }
        else { icon = (ImageView)box.GetChildAt(0)!; text = (TextView)box.GetChildAt(1)!; }
        var c = cells[index]; text.Text = PulpitTapeta.Short(Shown(c)); box.ContentDescription = Shown(c); icon.Tag = c.Path; icon.ImageAlpha = 255; int size = D(54);
        if (c.App is { } app) AppIcon(icon, app, c.Path);
        else if (c.Phone != null) PhoneIcon(icon, c.Phone, c.Path);
        else if (c.Vault) icon.SetImageBitmap(PulpitRys.Vault(size));
        else if (c.Folder) icon.SetImageBitmap(PulpitRys.Folder(size));
        else { icon.SetImageBitmap(PulpitRys.FileIcon(Path.GetExtension(c.Name), size)); if (c.Inner == null) Thumb(icon, c.Path, size); }
        return box;
    }

    private async void AppIcon(ImageView into, AppEntry app, string tag)
    {
        if (AppIcons.TryGetValue(app.Id, out var known) && known != null) { into.SetImageBitmap(known); return; }
        into.SetImageResource(Resource.Mipmap.appicon); var got = await MainActivity.FetchWebIcon(this, app);
        if (got == null) return;
        AppIcons[app.Id] = got; if (!IsDestroyed && into.Tag?.ToString() == tag) into.SetImageBitmap(got);
    }

    private async void Thumb(ImageView into, string path, int size)
    {
        if (!IsPicture(path)) return;
        long time; try { time = File.GetLastWriteTimeUtc(path).Ticks; } catch (IOException) { return; }
        if (Thumbs.TryGetValue(path, out var known) && known.Time == time) { if (known.Image != null) into.SetImageBitmap(known.Image); return; }
        await ThumbGate.WaitAsync(); Bitmap? image;
        try { image = await Task.Run(() => Small(path, size)); } finally { ThumbGate.Release(); }
        if (Thumbs.Count > 400) Thumbs.Clear();
        Thumbs[path] = (time, image); if (image != null && !IsDestroyed && into.Tag?.ToString() == path) into.SetImageBitmap(image);
    }

    internal static bool IsPicture(string path) => Path.GetExtension(path).ToLowerInvariant() is ".jpg" or ".jpeg" or ".png" or ".webp" or ".gif" or ".bmp" or ".heic";
    internal static Bitmap? Small(string path, int size)
    {
        try
        {
            if (OperatingSystem.IsAndroidVersionAtLeast(29)) return Android.Media.ThumbnailUtils.CreateImageThumbnail(new Java.IO.File(path), new Android.Util.Size(size, size), null);
            var o = new BitmapFactory.Options { InJustDecodeBounds = true }; BitmapFactory.DecodeFile(path, o); int k = 1; while (Math.Max(o.OutWidth, o.OutHeight) / k > size * 2) k *= 2;
            return BitmapFactory.DecodeFile(path, new BitmapFactory.Options { InSampleSize = k });
        }
        catch { return null; }
    }

    private async Task LoadApps()
    {
        catalog = MainActivity.Loaded ?? await CatalogStore.LoadAsync(this); if (IsDestroyed) return;
        GiveIcons(); Reload(); if (!link.Locked && Window?.DecorView is { IsInTouchMode: false }) { if (HasBoard) boardBox.RequestFocus(); else view.RequestFocus(); } // pilot zaczyna od ikon
    }

    private bool IsHere(AppEntry a) => Installer.IsHere(this, a);

    /// <summary>Każdy zainstalowany program Paker dostaje ikonę: za pierwszym razem i po każdej nowej instalacji.</summary>
    private void GiveIcons()
    {
        if (catalog is not { Apps.Count: > 0 } || link.Locked) return;
        var saved = GetSharedPreferences("pulpit", FileCreationMode.Private)!; var given = saved.GetString("ikony", null)?.Split(',', StringSplitOptions.RemoveEmptyEntries);
        var ids = catalog.Apps.Where(IsHere).Select(a => a.Id).ToList(); if (given != null && given.Length == ids.Count && !ids.Except(given).Any()) return;
        try { saved.Edit()!.PutString("ikony", string.Join(',', Store.GiveIcons(ids, given)))!.Apply(); link.Soon(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    // ───────── otwieranie ─────────
    private void Open(Cell c)
    {
        if (c.Trashed != null) { CellMenu(c); return; }
        if (c.Inner != null) { if (V is { } v) OpenInner(v, c.Inner); return; }
        if (c.App is { } app) { OpenApp(app); return; }
        if (c.Phone != null) { OpenPhone(c); return; }
        if (c.Vault) { OpenVault(c.Path); return; }
        if (c.Folder) { dir = c.Path; Reload(); view.SetSelection(0); return; }
        if (Path.GetExtension(c.Name).ToLowerInvariant() is ".txt" or ".md" or ".csv" or ".log" && Edit(c.Path)) return;
        OpenWith(c.Path);
    }

    private Uri Address(string path) => FileProvider.GetUriForFile(this, PackageName + ".files", new Java.IO.File(path))!;
    private static string Mime(string path) => Android.Webkit.MimeTypeMap.Singleton?.GetMimeTypeFromExtension(Path.GetExtension(path).TrimStart('.').ToLowerInvariant()) ?? "application/octet-stream";

    private void OpenWith(string path)
    {
        try
        {
            var i = new Intent(Intent.ActionView); i.SetDataAndType(Address(path), Mime(path)); i.AddFlags(ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantWriteUriPermission);
            StartActivity(i);
        }
        catch (ActivityNotFoundException) { Say(L.Pick("Żadna aplikacja na tym urządzeniu nie otwiera takich plików.", "No app on this device opens files like this.")); }
        catch (Java.Lang.Exception e) { Say(L.Pick("Nie udało się: {0}", "Failed: {0}").Replace("{0}", e.Message ?? "")); }
    }

    private void Share(string path)
    {
        var i = new Intent(Intent.ActionSend); i.SetType(Mime(path)); var uri = Address(path); i.PutExtra(Intent.ExtraStream, uri); i.ClipData = ClipData.NewRawUri("", uri); i.AddFlags(ActivityFlags.GrantReadUriPermission);
        try { StartActivity(Intent.CreateChooser(i, Path.GetFileName(path))); } catch (ActivityNotFoundException) { }
    }

    private void OpenApp(AppEntry a)
    {
        if (a.Game != null) { StartActivity(new Intent(this, typeof(GameActivity)).PutExtra("game", a.Game)); return; }
        if (a.Android != null && Installer.InstalledVersion(this, a.Android.Package) != null) { Installer.Launch(this, a.Android.Package); return; }
        if (a.Android == null && a.Web is { Length: > 0 } web) { Browse(web); return; }
        Confirm(L.Pick("Program {0} nie jest jeszcze zainstalowany. Zainstalować go teraz?", "{0} is not installed yet. Install it now?").Replace("{0}", a.Title), L.S("install"), () => { MainActivity.Wanted = a.Title; StartActivity(new Intent(this, typeof(MainActivity)).AddFlags(ActivityFlags.ClearTop | ActivityFlags.SingleTop)); Finish(); });
    }

    private void Browse(string url) { try { if (Paker.Security.ReleaseIntegrity.IsHttps(url)) StartActivity(new Intent(Intent.ActionView, Uri.Parse(url))); } catch (ActivityNotFoundException e) { Say(PulpitLink.Explain(e)); } }

    // ───────── okna ─────────
    private AlertDialog.Builder Dialog() => new(this, dark ? Resource.Style.PakerDialogDark : Resource.Style.PakerDialogLight);
    private AlertDialog Show(AlertDialog.Builder b) { var d = b.Create()!; if (V != null) Private(d.Window); d.Show(); PakerPilot.Attach(d.Window); Track(d); return d; }
    private void Confirm(string text, string yes, Action run) => Show(Dialog().SetMessage(text)!.SetPositiveButton(yes, (_, _) => run())!.SetNegativeButton(L.S("cancel"), (_, _) => { })!);

    private void Menu(string head, params (string Text, Action Run)?[] items)
    {
        var list = items.Where(i => i != null).Select(i => i!.Value).ToList();
        Show(Dialog().SetTitle(head)!.SetItems(list.Select(i => i.Text).ToArray(), (_, e) => list[e.Which].Run())!.SetNegativeButton(L.S("cancel"), (_, _) => { })!);
    }

    private void AskName(string head, string text, Action<string> done)
    {
        var edit = new EditText(this) { Text = text }; edit.SetSingleLine(true); edit.SetTextColor(Ui.Ink); var pad = new FrameLayout(this); pad.SetPadding(D(20), D(8), D(20), 0); pad.AddView(edit);
        void Ok() { var name = edit.Text?.Trim() ?? ""; if (!PulpitStore.ValidName(name) || name.StartsWith('.')) { Say(L.Pick("Takiej nazwy nie można użyć.", "This name can’t be used.")); return; } done(name); }
        var d = Dialog().SetTitle(head)!.SetView(pad)!.SetPositiveButton(L.S("ok"), (_, _) => Ok())!.SetNegativeButton(L.S("cancel"), (_, _) => { })!.Create()!;
        PakerKlawiatura.Attach(this, edit, d.Window); if (V != null) Private(d.Window); d.Show(); PakerPilot.Attach(d.Window); Track(d);
        int dot = text.LastIndexOf('.'); edit.RequestFocus(); edit.SetSelection(0, dot > 0 ? dot : text.Length); d.Window?.SetSoftInputMode(SoftInput.StateVisible);
    }

    private void CellMenu(Cell c)
    {
        if (c.Inner != null) { if (V is { } v) InnerMenu(v, c.Inner); return; }
        if (c.Trashed is { } t)
        {
            Menu(Shown(c) + "  ·  " + t.Deleted.ToLocalTime().ToString("g"), (L.Pick("Przywróć", "Restore"), () => Try(() => Store.Restore(t))),
                (L.Pick("Usuń na zawsze", "Delete permanently"), () => Confirm(L.Pick("Usunąć na zawsze „{0}”? Tego nie da się cofnąć.", "Permanently delete “{0}”? This can’t be undone.").Replace("{0}", Shown(c)), L.Pick("Usuń na zawsze", "Delete permanently"), () => Try(() => Store.Purge(t.Id)))));
            return;
        }
        bool file = !c.Folder && c.App == null && c.Phone == null, remote = Window?.DecorView is { IsInTouchMode: false };
        Menu(Shown(c), (L.Pick("Otwórz", "Open"), () => Open(c)),
            file ? (L.Pick("Otwórz w innej aplikacji", "Open in another app"), () => OpenWith(c.Path)) : null,
            file ? (L.Pick("Wcześniejsze wersje…", "Earlier versions…"), () => ShowVersions(c.Path)) : null,
            file ? (L.Pick("Udostępnij", "Share"), () => Share(c.Path)) : null,
            file ? (L.Pick("Zapisz kopię poza Pulpitem…", "Save a copy outside the desktop…"), () => SaveOutside(c.Path)) : null,
            c.App == null && !c.Vault ? (L.Pick("Zmień nazwę", "Rename"), () => AskName(L.Pick("Zmień nazwę", "Rename"), c.Phone != null ? Shown(c) : c.Name, name => Try(() => { var now = Store.Rename(c.Path, c.Phone != null ? name + PulpitStore.PhoneExt : name); PulpitKolejnosc.Rename(Here, c.Name, Path.GetFileName(now)); if (AtRoot) { link.Layout.Rename(c.Name, Path.GetFileName(now)); link.SaveLayout(); } }))) : null,
            c.Phone != null ? (L.Pick("Informacje o aplikacji", "App info"), () => AppInfo(c)) : null,
            remote && cells.IndexOf(c) > 0 ? (L.Pick("Przesuń w lewo", "Move left"), () => Shift(c, -1)) : null, remote && cells.IndexOf(c) < cells.Count - 1 ? (L.Pick("Przesuń w prawo", "Move right"), () => Shift(c, 1)) : null,
            c.App == null && c.Phone == null && !c.Vault ? (L.Pick("Włóż do Sejfu…", "Put in the vault…"), () => IntoVault(c)) : null,
            AtRoot && link.Layout.Frames.Count > 0 ? (L.Pick("Do ramki…", "To a frame…"), () => IntoFrame(c)) : null,
            (L.Pick("Przenieś do folderu…", "Move to a folder…"), () => MoveMenu(c)),
            (L.Pick("Przenieś do kosza", "Move to trash"), () =>
            {
                if (c.Vault) Confirm(L.Pick("Przenieść Sejf do kosza? Po opróżnieniu kosza nie da się odzyskać jego zawartości.", "Move the vault to the trash? Once the trash is emptied, its contents can’t be recovered."), L.Pick("Przenieś do kosza", "Move to trash"), () => Try(() => Store.Trash(c.Path)));
                else Try(() => Store.Trash(c.Path));
            }));
    }

    private void MoveMenu(Cell c)
    {
        var places = new List<string>();
        void Walk(string at) { foreach (var e in Store.List(at)) if (e.IsFolder && !PulpitVault.IsVault(e.Name) && !e.Path.Equals(c.Path, StringComparison.OrdinalIgnoreCase) && places.Count < 500) { places.Add(e.Path); Walk(e.Path); } }
        try { Walk(Store.Root); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Fail(e); return; }
        places.Insert(0, Store.Root); places.RemoveAll(p => p.Equals(Path.GetDirectoryName(c.Path), StringComparison.OrdinalIgnoreCase));
        if (places.Count == 0) { Say(L.Pick("Nie ma jeszcze innego folderu. Najpierw go utwórz.", "There is no other folder yet. Create one first.")); return; }
        Menu(L.Pick("Przenieś do folderu…", "Move to a folder…"), places.Select(p => ((string, Action)?)(p == Store.Root ? L.Pick("Pulpit Paker", "Paker Desktop") : Path.GetRelativePath(Store.Root, p).Replace("/", " › "), () => Try(() => Store.Move(c.Path, p)))).ToArray());
    }

    private void EmptyTrash()
    {
        var list = Store.TrashItems(); int shown = list.Count(t => !t.Inner);
        if (shown > 0) Confirm(string.Format(L.Pick("Usunąć na zawsze wszystko z kosza ({0})? Tego nie da się cofnąć.", "Permanently delete everything in the trash ({0})? This can’t be undone."), shown), L.Pick("Opróżnij kosz", "Empty trash"), () => Try(() => { foreach (var t in list) Store.Purge(t.Id); }));
    }

    // ───────── pliki z telefonu i do telefonu ─────────
    private void Pick()
    {
        pickInto = V?.Id ?? "";
        var i = new Intent(Intent.ActionOpenDocument); i.AddCategory(Intent.CategoryOpenable); i.SetType("*/*"); i.PutExtra(Intent.ExtraAllowMultiple, true); Picker(i, PickFiles);
    }
    private void SaveOutside(string path)
    {
        saving = path; var i = new Intent(Intent.ActionCreateDocument); i.AddCategory(Intent.CategoryOpenable); i.SetType(Mime(path)); i.PutExtra(Intent.ExtraTitle, Path.GetFileName(path)); Picker(i, SaveFile);
    }
    private void Picker(Intent i, int code) { try { StartActivityForResult(i, code); } catch (ActivityNotFoundException) { Say(L.Pick("To urządzenie nie ma okna wyboru plików.", "This device has no file picker.")); } }

    protected override async void OnActivityResult(int code, Result result, Intent? data)
    {
        base.OnActivityResult(code, result, data); if (result != Result.Ok || data == null) { if (code == PickFiles) pickInto = ""; if (code == SaveKey) savingText = null; return; }
        var resolver = ContentResolver!; var into = Directory.Exists(dir) ? dir : Store.Root;
        try
        {
            if (code == PickWall)
            {
                if (data.Data is { } picture) await SetOwnWall(picture); return;
            }
            if (code == PickFiles)
            {
                var uris = new List<Uri>(); if (data.ClipData is { } clip) for (int i = 0; i < clip.ItemCount; i++) { if (clip.GetItemAt(i)?.Uri is { } u) uris.Add(u); } else if (data.Data is { } u) uris.Add(u);
                if (pickInto.Length > 0) { await PickedIntoVault(uris); if (IsDestroyed) return; Reload(); link.Soon(); return; }
                Say(L.Pick("Kopiowanie…", "Copying…"));
                await Task.Run(() => { foreach (var uri in uris) { using var from = resolver.OpenInputStream(uri) ?? throw new IOException("missing"); Store.Import(from, into, NameOf(uri)); } });
            }
            else if (code == SaveKey && savingText is { } key && data.Data is { } where)
            {
                savingText = null; await Task.Run(() => { using var file = resolver.OpenOutputStream(where, "wt") ?? throw new IOException("missing"); file.Write(Encoding.UTF8.GetBytes(string.Join("\r\n", key))); });
                Say(L.Pick("Kopia zapisana.", "Copy saved."));
            }
            else if (code == SaveFile && saving is { } path && data.Data is { } to)
            {
                await Task.Run(() => { using var from = File.OpenRead(path); using var file = resolver.OpenOutputStream(to, "wt") ?? throw new IOException("missing"); from.CopyTo(file); });
                Say(L.Pick("Kopia zapisana.", "Copy saved."));
            }
        }
        catch (Exception e) { Fail(e); } // obca aplikacja plików może rzucić dowolnym wyjątkiem Javy
        if (IsDestroyed) return;
        Reload(); link.Soon();
    }

    private string? NameOf(Uri uri)
    {
        try { using var c = ContentResolver!.Query(uri, new[] { Android.Provider.IOpenableColumns.DisplayName }, null, null, null); return c != null && c.MoveToFirst() ? c.GetString(0) : uri.LastPathSegment; }
        catch (Java.Lang.Exception) { return uri.LastPathSegment; }
    }

    // ───────── prosty edytor tekstu ─────────
    /// <summary>false = to nie jest mały plik w UTF-8, więc otwiera go inna aplikacja.</summary>
    private bool Edit(string path)
    {
        byte[] data; try { if (new FileInfo(path).Length > 300_000) return false; data = File.ReadAllBytes(path); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
        return EditData(Path.GetFileName(path), data, bytes => Try(() => { var temp = Path.Combine(Store.Root, PulpitStore.TrashName, "pobierane-" + Guid.NewGuid().ToString("N")); File.WriteAllBytes(temp, bytes); File.Move(temp, path, true); }));
    }

    /// <param name="inner">plik z Sejfu: niezapisany tekst zapisze się, gdy Sejf zamknie się sam</param>
    private bool EditData(string name, byte[] data, Action<byte[]> save, string inner = "")
    {
        string text; bool mark;
        try
        {
            mark = data.AsSpan().StartsWith(Encoding.UTF8.Preamble); text = new UTF8Encoding(false, true).GetString(data, mark ? 3 : 0, data.Length - (mark ? 3 : 0));
        }
        catch (DecoderFallbackException) { return false; }
        bool crlf = text.Contains("\r\n"); var plain = text.Replace("\r\n", "\n");
        var edit = new EditText(this) { Text = plain, Gravity = GravityFlags.Top | GravityFlags.Start, Background = null }; edit.SetTextColor(Ui.Ink); edit.SetTextSize(Android.Util.ComplexUnitType.Sp, 16); edit.SetMinLines(8);
        edit.InputType = Android.Text.InputTypes.ClassText | Android.Text.InputTypes.TextFlagMultiLine | Android.Text.InputTypes.TextFlagCapSentences; edit.SetPadding(D(24), D(8), D(24), D(8)); edit.SetSelection(edit.Text?.Length ?? 0);
        byte[]? Now()
        {
            var now = (edit.Text ?? "").Replace("\r\n", "\n"); if (now == plain) return null;
            var bytes = Encoding.UTF8.GetBytes(crlf ? now.Replace("\n", "\r\n") : now); return mark ? Encoding.UTF8.GetPreamble().Concat(bytes).ToArray() : bytes;
        }
        void Save() { if (inner.Length > 0) Sejf.Draft = null; if (Now() is { } bytes) save(bytes); }
        if (inner.Length > 0) { edit.TextChanged += (_, _) => Sejf.Touch(); Sejf.Draft = () => Now() is { } bytes ? (inner, bytes) : null; }
        var d = Dialog().SetTitle(name)!.SetView(edit)!.SetPositiveButton(L.Pick("Zapisz", "Save"), (_, _) => Save())!.SetNegativeButton(L.S("cancel"), (_, _) => { })!.Create()!;
        d.SetCanceledOnTouchOutside(false); PakerKlawiatura.Attach(this, edit, d.Window); if (inner.Length > 0) { Private(d.Window); d.DismissEvent += (_, _) => { if (V != null) Sejf.Draft = null; }; }
        d.Show(); PakerPilot.Attach(d.Window); Track(d, inner.Length > 0 ? null : Save); d.Window?.SetLayout(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent);
        return true;
    }

    // ───────── Zdjęcia Google ─────────
    private (string Text, bool Retry)? told; // skończyło się, gdy użytkownik był w innej aplikacji

    private void PhotosMenu()
    {
        var photos = link.Photos; var head = L.Pick("Zdjęcia Google", "Google Photos");
#if PULPIT_TEST
        void Browser(string url) => Android.Util.Log.Info("PAKERPROBA", "photos " + url); // na emulatorze nikt nie zaznaczy zdjęć na stronie Google
#else
        void Browser(string url) => StartActivity(new Intent(Intent.ActionView, Uri.Parse(url)));
#endif
        if (photos.Busy)
        {
            Menu(head, photos.Address.Length > 0 ? (L.Pick("Otwórz stronę ponownie", "Open the page again"), () => { try { if (photos.Address.Length > 0) Browser(photos.Address); } catch (ActivityNotFoundException e) { Fail(e); } }) : null, (L.Pick("Przerwij kopiowanie", "Stop copying"), photos.Cancel));
            return;
        }
        var text = L.Pick("Zaznaczysz zdjęcia i filmy na stronie Google, a program skopiuje je na Pulpit. Zobaczy tylko to, co zaznaczysz. Oryginały zostaną w Zdjęciach Google.", "You choose photos and videos on the Google page, and the program copies them to the desktop. It sees only what you choose. The originals stay in Google Photos.")
            + "\n\n" + L.Pick("Google usuwa z kopii miejsce zrobienia zdjęcia, a filmy zamienia na MP4.", "Google removes the location from the copies and converts videos to MP4.") + (link.Connected ? " " + L.Pick("Kopie trafią też na Dysk Google i zajmą tam miejsce.", "The copies will also go to Google Drive and take up space there.") : "");
        var b = Dialog().SetTitle(head)!.SetMessage(text)!.SetPositiveButton(L.Pick("Wybierz zdjęcia…", "Choose photos…"), (_, _) => _ = photos.StartAsync(dir, link.Email.Length > 0 ? link.Email : photos.Email, Browser))!.SetNegativeButton(L.S("cancel"), (_, _) => { })!;
        if (photos.Known) b.SetNeutralButton(L.Pick("Usuń zgodę", "Remove permission"), (_, _) => { photos.Forget(); Say(L.Pick("Zgoda usunięta z programu. Dysk Google działa dalej.", "The permission was removed from the program. Google Drive keeps working.")); });
        Show(b);
    }

    private void OnPhotos(bool files) { if (IsDestroyed) return; Fill(); if (files) { Reload(); link.Soon(); } }

    private void PhotosDone(string text, bool retry)
    {
        if (IsDestroyed || IsFinishing) return;
        if (!front || link.Locked) { told = (text, retry); return; }
        var b = Dialog().SetTitle(L.Pick("Zdjęcia Google", "Google Photos"))!.SetMessage(text)!;
        if (retry) b.SetPositiveButton(L.Pick("Spróbuj ponownie", "Try again"), (_, _) => _ = link.Photos.RetryAsync())!.SetNegativeButton(L.S("cancel"), (_, _) => { }); else b.SetPositiveButton(L.S("ok"), (_, _) => { });
        Show(b);
    }

    // ───────── Dysk Google ─────────
    private void CloudMenu()
    {
        var head = link.Connected && link.Email.Length > 0 ? link.Email : L.Pick("Dysk Google", "Google Drive");
        if (link.Now == PulpitLink.Mood.Connecting) { _ = link.ConnectAsync(_ => { }); return; } // drugie dotknięcie przerywa logowanie
        if (!link.Connected) { if (link.History.Items.Count == 0) Connect(); else Menu(head, (L.Pick("Połącz z Dyskiem Google…", "Connect to Google Drive…"), Connect), (L.Pick("Historia synchronizacji", "Sync history") + "…", ShowHistory)); return; }
        Menu(head, (L.Pick("Synchronizuj teraz", "Sync now"), () => _ = link.SyncAsync(false, true)), (L.Pick("Historia synchronizacji", "Sync history") + "…", ShowHistory),
            ((link.WifiOnly ? "☑ " : "☐ ") + L.Pick("Synchronizuj samoczynnie tylko przez Wi‑Fi", "Sync automatically over Wi‑Fi only"), () => { link.WifiOnly = !link.WifiOnly; link.Soon(500); }),
            (L.Pick("Otwórz folder na Dysku Google", "Open the folder on Google Drive"), () => Browse(link.FolderUrl ?? "https://drive.google.com/")),
            (L.Pick("Odłącz to konto", "Disconnect this account"), () => Confirm(L.Pick("Odłączyć konto Google? Pliki zostaną na tym urządzeniu i na Dysku, ale przestaną się synchronizować.", "Disconnect the Google account? Your files stay on this device and on Drive but will no longer sync."), L.Pick("Odłącz to konto", "Disconnect this account"), link.Disconnect)));
    }

    private void Connect() => Confirm(L.Pick("Pliki z folderu „Pulpit Paker” na Twoim Dysku Google pobiorą się na to urządzenie, a stąd trafią na Dysk i na inne komputery z tym kontem. Program zobaczy tylko pliki utworzone przez programy Paker, nie resztę Dysku. Połączyć?",
        "Files from the “Paker Desktop” folder on your Google Drive will download to this device, and files from here will go to Drive and to other computers using this account. The program will see only files created by Paker programs, not the rest of your Drive. Connect?"),
        L.S("ok"), () => _ = link.ConnectAsync(url => StartActivity(new Intent(Intent.ActionView, Uri.Parse(url)))));

    /// <summary>Zniknęło dużo naraz: bez zgody nic nie trafia do kosza.</summary>
    private void Ask()
    {
        if (link.Asking is not { } report || !front || link.Locked || asked || IsFinishing) return;
        asked = true;
        var text = report.FromDrive ? L.Pick("Na tym urządzeniu usunięto dużo elementów ({0}). Przenieść je do kosza także na Dysku Google?", "Many items ({0}) were deleted on this device. Move them to the trash on Google Drive too?")
            : L.Pick("Na Dysku Google usunięto dużo elementów ({0}). Przenieść je do kosza także na tym urządzeniu?", "Many items ({0}) were deleted on Google Drive. Move them to the trash on this device too?");
        var d = Dialog().SetMessage(string.Format(text, report.ConfirmDeletes))!.SetPositiveButton(L.Pick("Przenieś do kosza", "Move to trash"), (_, _) => _ = link.SyncAsync(true, true))!.SetNegativeButton(L.S("cancel"), (_, _) => { })!.Create()!;
        d.DismissEvent += (_, _) => asked = false; d.Show(); PakerPilot.Attach(d.Window);
    }

    // ───────── historia i wcześniejsze wersje ─────────
    private sealed record Row(Bitmap Icon, string Title, string Detail, string Side, Action Click);

    /// <summary>Okno z listą; zwraca funkcje do podmiany wierszy i komunikatu.</summary>
    private (AlertDialog Window, Action<List<Row>> Rows, Action<string> Status) ListWindow(string head, string about, Action<string>? find, (string Text, Action Run)? extra)
    {
        var rows = new List<Row>(); var box = new LinearLayout(this) { Orientation = Orientation.Vertical }; box.SetPadding(D(24), D(6), D(24), 0);
        box.AddView(Ui.Label(this, about, 13, Ui.Muted));
        if (find != null)
        {
            var edit = new EditText(this) { Hint = L.Pick("Szukaj w historii…", "Search the history…") }; edit.SetSingleLine(true); edit.SetTextColor(Ui.Ink); edit.SetHintTextColor(Ui.Muted); edit.SetTextSize(Android.Util.ComplexUnitType.Sp, 15);
            edit.TextChanged += (_, _) => find(edit.Text ?? ""); PakerKlawiatura.Attach(this, edit); box.AddView(edit);
        }
        var status = Ui.Label(this, "", 13, Ui.Notice); status.SetPadding(0, D(8), 0, D(4)); status.Visibility = ViewStates.Gone; box.AddView(status);
        var list = new ListView(this); var items = new Items(() => rows.Count, (i, old, _) =>
        {
            var line = new LinearLayout(this); line.SetGravity(GravityFlags.CenterVertical); line.SetPadding(0, D(8), 0, D(8));
            var icon = new ImageView(this); icon.SetImageBitmap(rows[i].Icon); line.AddView(icon, new LinearLayout.LayoutParams(D(30), D(30)));
            var col = new LinearLayout(this) { Orientation = Orientation.Vertical }; col.SetPadding(D(12), 0, 0, 0); col.AddView(Ui.Label(this, rows[i].Title, 15, Ui.Ink, true)); col.AddView(Ui.Label(this, rows[i].Detail, 13, Ui.Ink)); if (rows[i].Side.Length > 0) col.AddView(Ui.Label(this, rows[i].Side, 12, Ui.Muted));
            line.AddView(col, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f)); return line;
        });
        list.Adapter = items; list.ItemClick += (_, e) => { if (e.Position < rows.Count) rows[e.Position].Click(); }; box.AddView(list, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, 0, 1f));
        var b = Dialog().SetTitle(head)!.SetView(box)!.SetNegativeButton(L.Pick("Zamknij", "Close"), (_, _) => { })!; if (extra is { } x) b.SetNeutralButton(x.Text, (_, _) => x.Run());
        var d = b.Create()!; d.Show(); PakerPilot.Attach(d.Window); Track(d); d.Window?.SetLayout(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent); d.Window?.SetSoftInputMode(SoftInput.StateHidden | SoftInput.AdjustResize);
        return (d, r => { rows = r; items.NotifyDataSetChanged(); }, s => { status.Text = s; status.Visibility = s.Length > 0 ? ViewStates.Visible : ViewStates.Gone; });
    }

    private void ShowHistory()
    {
        AlertDialog? window = null; Action<List<Row>> rows = _ => { }; Action<string> status = _ => { };
        void Load(string text)
        {
            var words = PulpitSearch.Words(text); var all = link.History.Items;
            var list = all.Reverse().Select(e => (Event: e, Name: NameOf(e), Text: Describe(e))).Where(r => words.Length == 0 || PulpitSearch.Score(r.Name + " " + r.Event.Path + " " + r.Text, words) > 0)
                .Select(r => new Row(PulpitRys.Mark(r.Event.Kind, D(30)), r.Name, r.Text, r.Event.Time.ToLocalTime().ToString("g") + (r.Event.Path.LastIndexOf('/') is var i && i > 0 ? "  ·  " + r.Event.Path[..i].Replace("/", " › ") : ""), () => EventMenu(r.Event, () => window?.Dismiss()))).ToList();
            rows(list); status(all.Count == 0 ? L.Pick("Nie ma jeszcze żadnych wpisów.", "There are no entries yet.") : list.Count == 0 ? L.Pick("Nic nie znaleziono.", "Nothing found.") : "");
        }
        (window, rows, status) = ListWindow(L.Pick("Historia synchronizacji", "Sync history"), L.Pick("Ostatnie zmiany między tym urządzeniem a Dyskiem Google. Ta lista jest tylko na tym urządzeniu.", "Recent changes between this device and Google Drive. This list stays on this device only."), Load,
            (L.Pick("Wyczyść historię", "Clear history"), () => Confirm(L.Pick("Wyczyścić historię synchronizacji? Pliki zostaną bez zmian.", "Clear the sync history? Your files will not change."), L.Pick("Wyczyść historię", "Clear history"), link.History.Clear)));
        Load("");
    }

    private void EventMenu(SyncEvent e, Action close)
    {
        var path = e.Path.Length == 0 ? null : Path.Combine(Store.Root, e.Path); bool file = path != null && File.Exists(path), folder = path != null && Directory.Exists(path);
        if (!file && !folder) { Say(e.Path.Length == 0 ? Describe(e) : L.Pick("Tego pliku już nie ma.", "This file no longer exists.")); return; }
        Menu(NameOf(e), (L.Pick("Pokaż plik", "Show the file"), () =>
        {
            close(); Sejf.Close(); trash = false; dir = Path.GetDirectoryName(path)!; Fill(); Reload(); int at = cells.FindIndex(c => c.Path.Equals(path, StringComparison.OrdinalIgnoreCase)); if (at >= 0) { view.SetSelection(at); view.RequestFocus(); }
        }), file && PulpitStore.AppIdOf(path!) == null ? (L.Pick("Wcześniejsze wersje…", "Earlier versions…"), () => { close(); ShowVersions(path!); }) : null);
    }

    private string NameOf(SyncEvent e)
    {
        if (e.Path.Length == 0) return L.Pick("Dysk Google", "Google Drive");
        if (PulpitVault.IsVault(e.Path)) return PulpitVault.Title(e.Path);
        var name = e.Path[(e.Path.LastIndexOf('/') + 1)..]; if (!name.EndsWith(PulpitStore.ShortcutExt, StringComparison.OrdinalIgnoreCase)) return name;
        var id = name[..^PulpitStore.ShortcutExt.Length]; return catalog?.Apps.FirstOrDefault(a => a.Id == id)?.Title ?? id;
    }

    private static string Describe(SyncEvent e) => e.Kind switch
    {
        SyncEvent.What.Sent => L.Pick("Wysłano na Dysk Google", "Uploaded to Google Drive"),
        SyncEvent.What.SentChange => L.Pick("Wysłano zmiany na Dysk Google", "Changes uploaded to Google Drive"),
        SyncEvent.What.Got => L.Pick("Pobrano z Dysku Google", "Downloaded from Google Drive"),
        SyncEvent.What.GotChange => L.Pick("Pobrano zmiany z Dysku Google", "Changes downloaded from Google Drive"),
        SyncEvent.What.Moved => e.Detail.Length == 0 ? L.Pick("Przeniesiono", "Moved") : L.Pick("Przeniesiono, wcześniej: {0}", "Moved, previously: {0}").Replace("{0}", e.Detail.Replace("/", " › ")),
        SyncEvent.What.TrashedOnDrive => L.Pick("Przeniesiono do kosza na Dysku Google", "Moved to the trash on Google Drive"),
        SyncEvent.What.TrashedHere => L.Pick("Przeniesiono do kosza na tym urządzeniu", "Moved to the trash on this device"),
        SyncEvent.What.Conflict => e.Detail.Length == 0 ? L.Pick("Zmieniono w dwóch miejscach, zostały obie wersje", "Changed in two places, both versions were kept") : L.Pick("Zmieniono w dwóch miejscach. Druga wersja: {0}", "Changed in two places. The other version: {0}").Replace("{0}", e.Detail[(e.Detail.LastIndexOf('/') + 1)..]),
        SyncEvent.What.Restored => L.Pick("Przywrócono wcześniejszą wersję", "An earlier version was restored"),
        _ => L.Pick("Nie zsynchronizowano: {0}", "Not synced: {0}").Replace("{0}", e.Detail),
    };

    private async void ShowVersions(string path)
    {
        if (!link.Connected) { Say(L.Pick("Wcześniejsze wersje przechowuje Dysk Google. Połącz z nim Pulpit przyciskiem „Dysk Google”.", "Google Drive keeps earlier versions. Connect the desktop with the “Google Drive” button.")); return; }
        if (link.Versions(path) is not { } versions) { Say(L.Pick("Tego pliku nie ma jeszcze na Dysku Google. Spróbuj po synchronizacji.", "This file is not on Google Drive yet. Try again after syncing.")); return; }
        using var life = new CancellationTokenSource(); bool open = true, busy = false;
        var (window, rows, status) = ListWindow(L.Pick("Wcześniejsze wersje", "Earlier versions") + " – " + Path.GetFileName(path), L.Pick("Starsze wersje przechowuje Dysk Google, zwykle przez 30 dni. Po przywróceniu obecny plik trafi do kosza, więc nic nie zginie.", "Google Drive keeps older versions, usually for 30 days. When you restore one, the current file goes to the trash, so nothing is lost."), null, null);
        var closed = new TaskCompletionSource(); window.DismissEvent += (_, _) => { open = false; life.Cancel(); closed.TrySetResult(); };

        async void Run(DriveVersion v, bool replace)
        {
            if (busy || !open) return;
            busy = true; status(L.Pick("Pobieram tę wersję…", "Downloading this version…"));
            try
            {
                var copy = await Task.Run(async () => { if (!replace) return await versions.CopyAsync(v, life.Token); await versions.RestoreAsync(v, life.Token); return path; });
                if (replace) { link.Restored(path); Say(L.Pick("Przywrócono wersję: {0}. Poprzedni plik jest w koszu.", "Version restored: {0}. The previous file is in the trash.").Replace("{0}", v.Time.ToLocalTime().ToString("g"))); }
                else { link.Soon(); Say(L.Pick("Zapisano obok pliku: {0}", "Saved next to the file: {0}").Replace("{0}", Path.GetFileName(copy))); }
                if (open) window.Dismiss(); if (!IsDestroyed) { Fill(); Reload(); }
            }
            catch (Exception e) when (e is HttpRequestException or IOException or UnauthorizedAccessException or DriveSignedOutException or System.OperationCanceledException) { if (open) status(PulpitLink.Explain(e)); }
            finally { busy = false; }
        }

        status(L.Pick("Sprawdzam wersje na Dysku Google…", "Checking versions on Google Drive…"));
        try
        {
            var (list, local) = await Task.Run(() => versions.ReadAsync(life.Token)); if (!open) return;
            bool Same(DriveVersion v) => local.Length > 0 && v.Md5 == local;
            rows(list.Select(v => new Row(PulpitRys.FileIcon(Path.GetExtension(path), D(30)), v.Time.ToLocalTime().ToString("g"),
                string.Join("  ·  ", new[] { Android.Text.Format.Formatter.FormatShortFileSize(this, v.Size) ?? "", Same(v) ? L.Pick("taka sama jak plik na Pulpicie", "same as the file on the desktop") : "", v.Latest ? L.Pick("najnowsza na Dysku Google", "latest on Google Drive") : "" }.Where(t => t.Length > 0)), "",
                () => Menu(v.Time.ToLocalTime().ToString("g"), Same(v) ? null : (L.Pick("Przywróć tę wersję", "Restore this version"), () => Run(v, true)), (L.Pick("Zapisz jako osobny plik", "Save as a separate file"), () => Run(v, false))))).ToList());
            status(list.Count == 0 ? L.Pick("Tego pliku nie ma już na Dysku Google.", "This file is no longer on Google Drive.") : list.All(Same) ? L.Pick("Ten plik nie ma jeszcze wcześniejszych wersji.", "This file has no earlier versions yet.") : "");
        }
        catch (Exception e) when (e is HttpRequestException or IOException or DriveSignedOutException or System.OperationCanceledException) { if (open) status(PulpitLink.Explain(e)); }
        if (open) await closed.Task;
    }

    // ───────── ustawienia ─────────
    private void ShowSettings()
    {
        var links = new List<(string, Action)> { (L.Pick("Tapeta", "Wallpaper"), WallMenu), (L.Pick("Ułóż ikony", "Arrange icons"), SortMenu), (L.Pick("Układ ikon", "Icon layout"), LayoutMenu), (L.Pick("PIN na wejście", "Entry PIN"), PinMenu), (L.Pick("Historia synchronizacji", "Sync history"), ShowHistory), (L.S("website"), () => Browse("https://pakersoft.com/")) };
        PakerSettings.Show(this, dark, L.Lang, PakerBar.W(0), new[] { PakerBar.W(1), PakerBar.W(2), PakerBar.W(3) }, PakerBar.Theme, L.S("language"), L.S("langAuto"), L.Codes.Select(c => (c, L.Names[c])), L.Setting, links,
            t => { PakerBar.Theme = t; PulpitWidzet.Refresh(this); Recreate(); }, code => { var old = L.Lang; L.Setting = code; if (L.Lang != old) Recreate(); });
    }

    private void WallMenu() => Menu(L.Pick("Tapeta", "Wallpaper"), new[] { (PulpitTapeta.Name, "Paker"), ("noc", L.Pick("Noc", "Night")), ("swit", L.Pick("Świt", "Dawn")), ("las", L.Pick("Las", "Forest")), ("jasna", L.Pick("Jasna", "Light")) }
        .Select(w => ((string, Action)?)(w.Item2, () => { if (link.Wallpaper == w.Item1) return; link.Wallpaper = w.Item1; PulpitWidzet.Refresh(this); Recreate(); }))
        .Append((L.Pick("Własny obraz…", "Your own picture…"), () => { var i = new Intent(Intent.ActionOpenDocument); i.AddCategory(Intent.CategoryOpenable); i.SetType("image/*"); Picker(i, PickWall); })).ToArray());

    /// <summary>Kopiuje obraz do programu: obrócony według aparatu i zmniejszony, żeby duże zdjęcie nie zapchało pamięci.</summary>
    private async Task SetOwnWall(Uri from)
    {
        var resolver = ContentResolver!; bool ok = await Task.Run(() =>
        {
            var size = new BitmapFactory.Options { InJustDecodeBounds = true }; using (var s = resolver.OpenInputStream(from)) BitmapFactory.DecodeStream(s, null, size); if (size.OutWidth < 1) return false;
            int most = Math.Max(size.OutWidth, size.OutHeight), step = 1; while (most / step > 3200) step *= 2;
            Bitmap? b; using (var s = resolver.OpenInputStream(from)) b = BitmapFactory.DecodeStream(s, null, new BitmapFactory.Options { InSampleSize = step }); if (b == null) return false;
            int turn = 0; try { using var s = resolver.OpenInputStream(from)!; turn = new Android.Media.ExifInterface(s).GetAttributeInt(Android.Media.ExifInterface.TagOrientation, 1) switch { 3 => 180, 6 => 90, 8 => 270, _ => 0 }; } catch (Java.IO.IOException) { }
            float k = Math.Min(1f, 2560f / Math.Max(b.Width, b.Height)); if (turn != 0 || k < 1) { using var m = new Matrix(); m.PostScale(k, k); m.PostRotate(turn); b = Bitmap.CreateBitmap(b, 0, 0, b.Width, b.Height, m, true)!; }
            var temp = PulpitLink.OwnFile + ".tmp"; using (var file = File.Create(temp)) b.Compress(Bitmap.CompressFormat.Jpeg!, 88, file); File.Move(temp, PulpitLink.OwnFile, true); return true;
        });
        if (IsDestroyed) return; if (!ok) { Say(L.Pick("Nie udało się wczytać tego obrazu.", "This picture could not be loaded.")); return; }
        link.Wallpaper = PulpitLink.OwnWall; PulpitWidzet.Refresh(this); Recreate();
    }

    private void LayoutMenu() => Menu(L.Pick("Układ ikon", "Icon layout"), ((link.IconsLocked ? "☑ " : "☐ ") + L.Pick("Zablokuj ikony", "Lock icons"), () => link.IconsLocked = !link.IconsLocked),
        (L.Pick("Zapisz ten układ", "Save this layout"), () => { link.KeepIcons(); Say(L.Pick("Układ ikon zapisany.", "Icon layout saved.")); }),
        link.KeptAt is { } at && !link.IconsLocked ? (L.Pick("Przywróć zapisany układ", "Restore saved layout") + " (" + at.ToString("g") + ")", () => Try(link.RestoreIcons)) : null);

    /// <summary>Ikony zablokowane: mówi, gdzie je odblokować.</summary>
    private bool IconsLocked() { if (link.IconsLocked) Say(L.Pick("Ikony są zablokowane. Odblokujesz je w ustawieniach Pulpitu: Układ ikon.", "Icons are locked. Unlock them in the desktop settings: Icon layout.")); return link.IconsLocked; }

    /// <summary>Lista dla GridView i ListView z widokami robionymi w kodzie.</summary>
    private sealed class Items : BaseAdapter
    {
        private readonly Func<int> count; private readonly Func<int, View?, ViewGroup?, View> make;
        public Items(Func<int> count, Func<int, View?, ViewGroup?, View> make) { this.count = count; this.make = make; }
        public override int Count => count();
        public override Java.Lang.Object? GetItem(int position) => null;
        public override long GetItemId(int position) => position;
        public override View? GetView(int position, View? convertView, ViewGroup? parent) => make(position, convertView, parent);
    }
}
