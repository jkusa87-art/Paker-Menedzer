using System.Text;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Widget;
using Android.OS;
using Android.Views;
using Uri = Android.Net.Uri;

namespace PakerMenedzer.Droid;

[Activity(Label = "@string/app_name", MainLauncher = true, Exported = true, LaunchMode = LaunchMode.SingleTask, Theme = "@style/PakerTheme",
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.ScreenLayout |
                           ConfigChanges.SmallestScreenSize | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden |
                           ConfigChanges.UiMode | ConfigChanges.Density)]
public partial class MainActivity : Activity
{
    private const string OwnRepo = "jkusa87-art/Paker-Menedzer";
    private const string OwnPackage = "io.github.jkusa87art.pakermenedzer";

    private Catalog _cat = new();
    private readonly Dictionary<string, Version?> _installed = new();
    private readonly Dictionary<string, (Version? v, string? tag)> _latest = new();
    private readonly Dictionary<string, Bitmap?> _icons = new();
    private readonly HashSet<string> _expanded = new();
    private bool _checked, _loading;
    private string _tab = "";
    private string _note = "";

    private LinearLayout _tabs = null!, _list = null!;
    private ScrollView _scroll = null!;
    private HorizontalScrollView _tabScroll = null!;
    private static readonly SemaphoreSlim IconRequests = new(6);
    private TextView _noteView = null!;
    private LinearLayout _actions = null!;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        var dark = PakerBar.IsDark(this);
        SetTheme(dark ? Resource.Style.PakerThemeDark : Resource.Style.PakerTheme);
        base.OnCreate(savedInstanceState);
        Ui.Init(dark);
        _smartProfiles=ReadSmartProfiles();
        if(_smartProfiles.Length>0) _tab=SmartCategory;
        if (OperatingSystem.IsAndroidVersionAtLeast(30)) Window!.SetDecorFitsSystemWindows(false);
        BuildShell();
        if (OperatingSystem.IsAndroidVersionAtLeast(30))
        {
            // APPEARANCE_LIGHT_STATUS_BARS (8) | APPEARANCE_LIGHT_NAVIGATION_BARS (16)
            Window!.InsetsController?.SetSystemBarsAppearance(dark ? 0 : 24, 24);
        }
        _ = LoadAsync(autoSelfCheck: true);
    }

    protected override void OnResume()
    {
        base.OnResume();
        if (_cat.Apps.Count > 0) { RefreshInstalled(); BuildActions(); Render(); }
    }

    // ───────── szkielet ekranu ─────────
    private void BuildShell()
    {
        var root = new LinearLayout(this) { Orientation = Orientation.Vertical };
        root.SetBackgroundColor(Ui.Bg);
        if (OperatingSystem.IsAndroidVersionAtLeast(30)) root.SetOnApplyWindowInsetsListener(new InsetsListener());

        // pasek standardu Paker w prawym górnym rogu: ustawienia, tryb, język (od prawej)
        root.AddView(PakerBar.Build(this, ShowSettings, CycleTheme, ChooseLanguage),
            Ui.Lp(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, 0, 12, 8, 12, 0, this));

        // zawsze na górze: sam Menedżer Paker (wersja + sprawdzanie aktualizacji)
        var header = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        header.SetGravity(GravityFlags.CenterVertical);
        header.SetPadding(Ui.Dp(this, 14), Ui.Dp(this, 12), Ui.Dp(this, 14), Ui.Dp(this, 12));
        header.Background = Ui.Round(this, Ui.Card, 16, Ui.Accent);
        var htxt = new LinearLayout(this) { Orientation = Orientation.Vertical };
        htxt.AddView(Ui.Label(this, L.S("title"), 20, Ui.Ink, true));
        htxt.AddView(Ui.Label(this, L.S("about", InstalledApps.OwnVersionString), 13, Ui.Muted));
        header.AddView(htxt, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
        header.AddView(Ui.Btn(this, L.S("checkSelf"), true, () => _ = CheckSelfAsync(manual: true)),
            Ui.Lp(ViewGroup.LayoutParams.WrapContent, Ui.Dp(this, 40), 0, 8, 0, 0, 0, this));
        root.AddView(header, Ui.Lp(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, 0, 12, 10, 12, 4, this));

        _actions = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        _actions.SetPadding(Ui.Dp(this, 14), Ui.Dp(this, 4), Ui.Dp(this, 14), Ui.Dp(this, 6));
        root.AddView(_actions, new ViewGroup.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

        // zakładki obok siebie: Biurowe | Narzędzia | Multimedia | Rozrywka
        // Przewijane zakładki: nazwa nie jest ściskana wraz ze wzrostem liczby sekcji.
        _tabs = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        _tabs.SetPadding(Ui.Dp(this, 12), Ui.Dp(this, 2), Ui.Dp(this, 12), Ui.Dp(this, 6));
        _tabScroll = new HorizontalScrollView(this) { FillViewport = true, HorizontalScrollBarEnabled = true };
        _tabScroll.AddView(_tabs, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent));
        root.AddView(_tabScroll, new ViewGroup.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        _smartSearch=new EditText(this){Hint=SText("Szukaj dla mnie","Search for me"),Visibility=ViewStates.Gone};
        _smartSearch.SetSingleLine(true);_smartSearch.SetTextColor(Ui.Ink);_smartSearch.SetHintTextColor(Ui.Muted);
        _smartSearch.TextChanged += (_,_)=>{_smartQuery=_smartSearch.Text??"";if(_tab==SmartCategory) Render();};
        root.AddView(_smartSearch,Ui.Lp(ViewGroup.LayoutParams.MatchParent,Ui.Dp(this,44),0,12,0,12,4,this));

        _noteView = Ui.Label(this, "", 12, Ui.Muted);
        _noteView.SetPadding(Ui.Dp(this, 18), 0, Ui.Dp(this, 18), Ui.Dp(this, 4));
        _noteView.Visibility = ViewStates.Gone;
        root.AddView(_noteView);

        _scroll = new ScrollView(this) { VerticalScrollBarEnabled = false };
        _scroll.SetClipChildren(true);
        _scroll.SetClipToPadding(true);
        _list = new LinearLayout(this) { Orientation = Orientation.Vertical };
        _list.SetPadding(Ui.Dp(this, 12), Ui.Dp(this, 2), Ui.Dp(this, 12), Ui.Dp(this, 16));
        _scroll.AddView(_list, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        root.AddView(_scroll, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, 0, 1f));

        root.AddView(PakerAds.Create(this, "menedzer"), new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)); // baner z programami Paker, na samym dole
        SetContentView(root);
        root.RequestApplyInsets();
        BuildActions();
    }

    private void BuildActions()
    {
        _actions.RemoveAllViews();
        var count = _cat.Apps.Count(IsUpdatable);
        _actions.AddView(Ui.Label(this, L.S("catalogUpdates", count), 13, Ui.Muted),
            Ui.Lp(0, ViewGroup.LayoutParams.WrapContent, 1f, 4, 8, 4, 0, this));
        _actions.AddView(Ui.Btn(this, L.S("refresh"), false, () => { if (!_loading) _ = LoadAsync(false); }, !_loading),
            Ui.Lp(0, Ui.Dp(this, 40), 0.7f, 2, 0, 4, 0, this));
        _actions.AddView(Ui.Btn(this, "Smart Scan", false, ShowSmartScan, !_loading), Ui.Lp(0, Ui.Dp(this, 40), 0.9f, 2, 0, 0, 0, this));
    }

    private void CycleTheme()
    {
        PakerBar.Theme = PakerBar.Theme switch { "auto" => "light", "light" => "dark", _ => "auto" };
        Recreate();
    }

    private void ShowSettings()
    {
        var items = new[] { L.S("feedback"), L.S("website"), PakerBar.W(1) + " / " + PakerBar.W(2) + " / " + PakerBar.W(3) + ": " + PakerBar.ThemeName(), L.S("about", InstalledApps.OwnVersionString), SText("Usuń zapisany profil","Reset saved profile"), "Smart Hardware / Repair", SText("Asystent Paker","Paker Assistant"), SText("Resetuj ukryte rekomendacje","Reset hidden recommendations") };
        new AlertDialog.Builder(this, PakerBar.IsDark(this) ? Resource.Style.PakerDialogDark : Resource.Style.PakerDialogLight)!.SetTitle(PakerBar.W(0))!.SetItems(items, (_, e) =>
        {
            switch (e.Which)
            {
                case 0: Feedback(); break;
                case 1: OpenUrl("https://jkusa87-art.github.io/"); break;
                case 2: CycleTheme(); break;
                case 4: ApplySmartProfiles(Array.Empty<string>(),false); break;
                case 5: ShowSmartDiagnostics(); break;
                case 6: ShowCatalogAssistant(); break;
                case 7: SaveHiddenSuggestions(Array.Empty<string>()); break;
            }
        })!.Show();
    }

    /// <summary>Wybór języka: „Język systemu” albo jeden z 14; po zmianie ekran buduje się od nowa.</summary>
    private void ChooseLanguage()
    {
        var codes = new List<string> { "auto" };
        codes.AddRange(L.Codes);
        var labels = codes.Select(c => c == "auto" ? L.S("langAuto") : L.Names[c]).ToArray();
        new AlertDialog.Builder(this, PakerBar.IsDark(this) ? Resource.Style.PakerDialogDark : Resource.Style.PakerDialogLight)!
            .SetTitle(L.S("language"))!
            .SetSingleChoiceItems(labels, Math.Max(0, codes.IndexOf(L.Setting)), (d, e) =>
            {
                var old = L.Lang;
                L.Setting = codes[e.Which];
                (d as IDialogInterface)?.Dismiss();
                if (L.Lang != old) Recreate();
            })!
            .SetNegativeButton(L.S("cancel"), (_, _) => { })!
            .Show();
    }

    // ───────── dane ─────────
    private async Task LoadAsync(bool autoSelfCheck)
    {
        if (_loading) return;
        _loading = true;
        try {
        _checked = false;
        _latest.Clear();
        _icons.Clear();
        SetNote(L.S("checking"));
        _cat = await CatalogStore.LoadAsync(this);
        RefreshInstalled();
        BuildTabs();
        Render();

        var apps = _cat.Apps.Where(a => a.Android != null && a.ReleaseRepo.Length > 0).ToList();
        await Task.WhenAll(apps.Select(async a => { _latest[a.Id] = await Net.LatestAsync(a.ReleaseRepo); }));
        _checked = true;
        var anyOk = apps.Any(a => _latest.TryGetValue(a.Id, out var l) && l.v != null);
        SetNote(!CatalogStore.FromWeb ? L.S("offlineList") : apps.Count > 0 && !anyOk ? L.S("noNet") : "");
        BuildActions();
        Render();
        }
        finally { _loading = false; BuildActions(); }
        if (autoSelfCheck) await CheckSelfAsync(manual: false);
    }

    private void RefreshInstalled()
    {
        _installed.Clear();
        foreach (var a in _cat.Apps.Where(a => a.Android != null))
            _installed[a.Id] = InstalledApps.InstalledVersion(this, a.Android!.Package);
    }

    private bool IsUpdatable(AppEntry a) =>
        a.Android != null && _installed.TryGetValue(a.Id, out var inst) && inst != null &&
        _latest.TryGetValue(a.Id, out var l) && l.v != null && l.v > inst;

    private void SetNote(string text)
    {
        _note = text;
        RunOnUiThread(() =>
        {
            _noteView.Text = text;
            _noteView.Visibility = text.Length > 0 ? ViewStates.Visible : ViewStates.Gone;
        });
    }

    // ───────── zakładki i lista ─────────
    private List<Category> Tabs() => DisplayCategories();

    private void BuildTabs()
    {
        var tabs = Tabs();
        if (tabs.Count > 0 && !tabs.Any(c => c.Id == _tab)) _tab = tabs[0].Id;
        RunOnUiThread(() =>
        {
            _tabs.RemoveAllViews();
            _smartSearch.Visibility=_tab==SmartCategory?ViewStates.Visible:ViewStates.Gone;
            View? selected = null;
            foreach (var c in tabs)
            {
                var id = c.Id;
                var on = _tab == id;
                var name = c.Name.TryGetValue(L.Lang, out var n) ? n : c.Name.TryGetValue("en", out n) ? n : c.Name.Values.FirstOrDefault() ?? c.Id;
                var t = Ui.Label(this, name, 15, on ? Color.White : Ui.Ink, on);
                t.Gravity = GravityFlags.Center;
                t.SetSingleLine(true);
                t.SetPadding(Ui.Dp(this, 12), Ui.Dp(this, 10), Ui.Dp(this, 12), Ui.Dp(this, 10));
                t.Focusable = true;
                t.ContentDescription = name;
                t.Selected = on;
                if (on) selected = t;
                t.Background = Ui.Round(this, on ? Ui.Accent : Ui.Card, 18, on ? null : Ui.Line);
                t.Click += (_, _) => { if (_tab == id) return; _tab = id; BuildTabs(); Render(); _scroll.ScrollTo(0, 0); };
                _tabs.AddView(t, Ui.Lp(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent, 0, 2, 0, 2, 0, this));
            }
            if (selected is View item) _tabScroll.Post(() => _tabScroll.SmoothScrollTo(Math.Max(0, item.Left - Ui.Dp(this, 12)), 0));
        });
    }

    private void Render()
    {
        RunOnUiThread(() =>
        {
            _list.RemoveAllViews();
            var apps = _tab==SmartCategory?PersonalApps():_cat.Apps.Where(a => a.Category == _tab).ToList();
            if(_tab==SmartCategory && apps.Count==0)_list.AddView(Ui.Label(this,SText("Brak pasujących aplikacji","No matching apps"),14,Ui.Muted));
            if (apps.Count > 0 && apps.All(a => a.Game != null)) { BuildGameGrid(apps); return; }
            foreach (var a in apps) _list.AddView(Row(a));
        });
    }

    /// <summary>Gry: siatka kafelków (ikona, nazwa, „Graj”) – bez długiej listy do przewijania.</summary>
    private void BuildGameGrid(List<AppEntry> games)
    {
        var cols = Resources!.DisplayMetrics!.WidthPixels / Resources.DisplayMetrics.Density >= 600 ? 4 : 3;
        for (int i = 0; i < games.Count; i += cols)
        {
            var row = new LinearLayout(this) { Orientation = Orientation.Horizontal };
            for (int k = 0; k < cols; k++)
            {
                if (i + k < games.Count) row.AddView(GameTile(games[i + k]), Ui.Lp(0, ViewGroup.LayoutParams.WrapContent, 1f, 4, 4, 4, 4, this));
                else row.AddView(new View(this), Ui.Lp(0, 1, 1f, 4, 4, 4, 4, this));
            }
            _list.AddView(row, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        }
    }

    private View GameTile(AppEntry a)
    {
        var tile = new LinearLayout(this) { Orientation = Orientation.Vertical };
        tile.SetGravity(GravityFlags.CenterHorizontal);
        tile.SetPadding(Ui.Dp(this, 6), Ui.Dp(this, 10), Ui.Dp(this, 6), Ui.Dp(this, 8));
        tile.Background = Ui.Round(this, Ui.Card, 16, Ui.Line);
        var icon = new ImageView(this);
        icon.SetScaleType(ImageView.ScaleType.FitCenter);
        tile.AddView(icon, new LinearLayout.LayoutParams(Ui.Dp(this, 56), Ui.Dp(this, 56)));
        _ = LoadIcon(icon, a);
        var name = Ui.Label(this, a.Title, 13, Ui.Ink, true);
        name.Gravity = GravityFlags.Center;
        name.SetLines(2);
        name.SetPadding(0, Ui.Dp(this, 6), 0, Ui.Dp(this, 6));
        tile.AddView(name, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        tile.AddView(Ui.Btn(this, L.S("play"), true, () => PlayGame(a.Game!)),
            new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, Ui.Dp(this, 36)));
        tile.Click += (_, _) => PlayGame(a.Game!);
        tile.LongClick += (_, _) => _ = Pin(a);
        return tile;
    }

    private View Row(AppEntry a)
    {
        var card = new LinearLayout(this) { Orientation = Orientation.Vertical };
        card.SetPadding(Ui.Dp(this, 14), Ui.Dp(this, 12), Ui.Dp(this, 14), Ui.Dp(this, 12));
        card.Background = Ui.Round(this, Ui.Card, 16, Ui.Line);

        var top = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        top.SetGravity(GravityFlags.CenterVertical);
        var icon = new ImageView(this);
        icon.SetScaleType(ImageView.ScaleType.FitCenter);
        top.AddView(icon, new LinearLayout.LayoutParams(Ui.Dp(this, 52), Ui.Dp(this, 52)));
        _ = LoadIcon(icon, a);

        var col = new LinearLayout(this) { Orientation = Orientation.Vertical };
        col.SetPadding(Ui.Dp(this, 12), 0, 0, 0);
        col.AddView(Ui.Label(this, a.Title, 16, Ui.Ink, true));
        col.AddView(Ui.Label(this, a.Text(a.Tagline), 13, Ui.Muted));
        var (status, color) = Status(a);
        col.AddView(Ui.Label(this, status, 12, color));
        top.AddView(col, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
        card.AddView(top);

        if (_expanded.Contains(a.Id))
        {
            var d = Ui.Label(this, a.Text(a.Description), 13, Ui.Ink);
            d.SetPadding(0, Ui.Dp(this, 10), 0, 0);
            card.AddView(d);
        }

        var btns = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        btns.SetPadding(0, Ui.Dp(this, 10), 0, 0);
        AddButtons(btns, a);
        card.AddView(btns);

        card.Click += (_, _) =>
        {
            if (!_expanded.Add(a.Id)) _expanded.Remove(a.Id);
            Render();
        };

        var wrap = new FrameLayout(this);
        wrap.AddView(card, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        wrap.LayoutParameters = Ui.Lp(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, 0, 0, 5, 0, 5, this);
        return wrap;
    }

    private (string text, Color color) Status(AppEntry a)
    {
        if (a.Game != null) return (L.S("game"), Ui.Muted);
        if (a.Android == null) return (L.S("webOnly"), Ui.Muted);
        _installed.TryGetValue(a.Id, out var inst);
        _latest.TryGetValue(a.Id, out var l);
        if (inst != null)
        {
            if (l.v == null) return (L.S("installedOnly", inst.ToString(3)), Ui.Muted);
            return l.v > inst ? (L.S("updateAvail", inst.ToString(3), l.v.ToString(3)), Ui.Accent) : (L.S("upToDate", inst.ToString(3)), Ui.Good);
        }
        if (!_checked) return (L.S("checking"), Ui.Muted);
        return l.v != null ? (L.S("notInstalled", l.v.ToString(3)), Ui.Muted) : (L.S("notInstalledNoNet"), Ui.Muted);
    }

    private void AddButtons(LinearLayout row, AppEntry a)
    {
        void Add(Button b) => row.AddView(b, Ui.Lp(0, Ui.Dp(this, 38), 1f, 0, 0, 6, 0, this));

        if (a.Game != null)
        {
            Add(Ui.Btn(this, L.S("play"), true, () => PlayGame(a.Game!)));
            Add(Ui.Btn(this, L.S("pin"), false, () => _ = Pin(a)));
            return;
        }
        if (a.Android != null)
        {
            _installed.TryGetValue(a.Id, out var inst);
            if (inst != null) Add(Ui.Btn(this, L.S("open"), true, () => InstalledApps.Launch(this, a.Android!.Package)));
            if (!string.IsNullOrEmpty(a.Web)) Add(Ui.Btn(this, L.S("online"), inst == null, () => OpenUrl(a.Web!)));
            return;
        }
        if (!string.IsNullOrEmpty(a.Web))
        {
            Add(Ui.Btn(this, L.S("online"), true, () => OpenUrl(a.Web!)));
            Add(Ui.Btn(this, L.S("pin"), false, () => _ = Pin(a)));
        }
    }

    // ───────── ikony ─────────
    private Bitmap? BuiltinIcon(AppEntry a)
    {
        if (a.Game == null || !Paker.Security.ReleaseIntegrity.IsId(a.Game)) return null;
        try { using var stream = Assets!.Open($"gry/img/{a.Game}.png"); return BitmapFactory.DecodeStream(stream); }
        catch { return null; }
    }

    private async Task LoadIcon(ImageView iv, AppEntry a)
    {
        if (_icons.TryGetValue(a.Id, out var cached) && cached != null)
        {
            iv.SetImageBitmap(cached);
            return;
        }
        // Display the packaged thumbnail immediately, even when the network is down.
        var builtin = BuiltinIcon(a);
        if (builtin != null) iv.SetImageBitmap(builtin);
        else iv.SetImageResource(Resource.Mipmap.appicon);
        var bmp = await FetchWebIcon(a);
        if (bmp != null)
        {
            _icons[a.Id] = bmp;
            if (!IsDestroyed) iv.SetImageBitmap(bmp);
        }
        // A failed remote request is not cached as null; a later refresh can retry.
    }

    private async Task<Bitmap?> FetchIcon(AppEntry a) =>
        await FetchWebIcon(a) ?? BuiltinIcon(a);

    private async Task<Bitmap?> FetchWebIcon(AppEntry a)
    {
        var icon = a.Icon;
        if (!SafeLinks.IsPublisherImage(icon)) return null;
        await IconRequests.WaitAsync();
        try
        {
            var dir = new Java.IO.File(CacheDir, "icons-v2"); dir.Mkdirs();
            var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(icon!)));
            var f = System.IO.Path.Combine(dir.AbsolutePath!, hash + ".png");
            if (File.Exists(f))
            {
                var old = BitmapFactory.DecodeFile(f);
                if (old != null && File.GetLastWriteTimeUtc(f) > DateTime.UtcNow.AddDays(-1)) return old;
                try { File.Delete(f); } catch { }
            }
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            using var response = await Net.Http.GetAsync(icon!, HttpCompletionOption.ResponseHeadersRead, cts.Token);
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentType?.MediaType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) != true) return null;
            var bytes = await Paker.Security.ReleaseIntegrity.ReadBoundedAsync(response.Content, 2 * 1024 * 1024, cts.Token);
            if (!SafeLinks.IsImagePayload(response.Content.Headers.ContentType?.MediaType, bytes)) return null;
            var bmp = BitmapFactory.DecodeByteArray(bytes, 0, bytes.Length);
            if (bmp != null) try { File.WriteAllBytes(f, bytes); } catch { }
            return bmp;
        }
        catch { return null; }
        finally { IconRequests.Release(); }
    }

    // ───────── działania ─────────
    private void OpenUrl(string url)
    {
        try { if (SafeLinks.IsPublisherPage(url) || SafeLinks.IsFeedback(url)) StartActivity(new Intent(Intent.ActionView, Uri.Parse(url))); } catch { }
    }

    private void PlayGame(string game)
    {
        var i = new Intent(this, typeof(GameActivity));
        i.PutExtra("game", game);
        StartActivity(i);
    }

    private async Task Pin(AppEntry a)
    {
        var sm = (ShortcutManager?)GetSystemService(ShortcutService);
        if (sm == null || !sm.IsRequestPinShortcutSupported) { Toast.MakeText(this, L.S("pinUnsupported"), ToastLength.Long)?.Show(); return; }
        Intent i;
        if (a.Game != null)
        {
            i = new Intent(this, typeof(GameActivity));
            i.SetAction(Intent.ActionView);
            i.PutExtra("game", a.Game);
        }
        else { if (!SafeLinks.IsPublisherPage(a.Web)) return; i = new Intent(Intent.ActionView, Uri.Parse(a.Web!)); }
        if (!_icons.TryGetValue(a.Id, out var bmp) || bmp == null) { bmp = await FetchIcon(a); if (bmp != null) _icons[a.Id] = bmp; }
        var b = new ShortcutInfo.Builder(this, "pin-" + a.Id).SetShortLabel(a.Title)!.SetIntent(i)!;
        if (bmp != null) b.SetIcon(Icon.CreateWithBitmap(bmp));
        sm.RequestPinShortcut(b.Build()!, null);
        Toast.MakeText(this, L.S("pinned"), ToastLength.Short)?.Show();
    }

    private void Info(string title, string text) =>
        RunOnUiThread(() => new AlertDialog.Builder(this, PakerBar.IsDark(this) ? Resource.Style.PakerDialogDark : Resource.Style.PakerDialogLight)!.SetTitle(title)!.SetMessage(text)!.SetPositiveButton(L.S("ok"), (_, _) => { })!.Show());

    // ───────── aktualizacja samego Menedżera ─────────
    private async Task CheckSelfAsync(bool manual)
    {
        try
        {
            var prefs = GetSharedPreferences("update", FileCreationMode.Private)!;
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (!manual && now - prefs.GetLong("last", 0) < 20 * 3600) return;
            var (v, tag) = await Net.LatestAsync(OwnRepo);
            var cur = Net.ParseVersion(InstalledApps.OwnVersionString) ?? new Version(0, 0, 0);
            if (v == null || tag == null) { if (manual) Info(L.S("checkSelf"), L.S("noNet")); return; }
            prefs.Edit()!.PutLong("last", now)!.Apply();
            if (v <= cur) { if (manual) Info(L.S("checkSelf"), L.S("selfLatest", cur.ToString(3))); return; }
            Info(L.S("selfTitle", v.ToString(3)), L.S("catalogOnly", cur.ToString(3)));
        }
        catch { if (manual) Info(L.S("checkSelf"), L.S("noNet")); }
    }

    // ───────── uwagi ─────────
    private void Feedback()
    {
        var diag = new StringBuilder()
            .AppendLine("---")
            .AppendLine($"- Menedżer Paker (Android) {InstalledApps.OwnVersionString}")
            .AppendLine($"- Android {Build.VERSION.Release} (API {(int)Build.VERSION.SdkInt}), {Build.Manufacturer} {Build.Model}")
            .AppendLine($"- Język: {L.Lang}")
            .ToString();
        var body = L.S("fbBody") + "\n\n\n" + diag;
        var subject = L.S("fbKind");
        new AlertDialog.Builder(this, PakerBar.IsDark(this) ? Resource.Style.PakerDialogDark : Resource.Style.PakerDialogLight)!
            .SetTitle(L.S("fbTitle"))!
            .SetItems(new[] { L.S("fbMail"), L.S("fbGitHub") }, (_, e) =>
            {
                try
                {
                    if (e.Which == 0)
                    {
                        var i = new Intent(Intent.ActionSendto, Uri.Parse("mailto:"));
                        i.PutExtra(Intent.ExtraEmail, new[] { "j.kusa87@gmail.com" });
                        i.PutExtra(Intent.ExtraSubject, subject);
                        i.PutExtra(Intent.ExtraText, body);
                        StartActivity(i);
                    }
                    else OpenUrl($"https://github.com/{OwnRepo}/issues/new?title={Uri.Encode(subject)}&body={Uri.Encode(body)}");
                }
                catch { Info(L.S("fbTitle"), L.S("fbNoApp")); }
            })!
            .SetNegativeButton(L.S("cancel"), (_, _) => { })!
            .Show();
    }
}
