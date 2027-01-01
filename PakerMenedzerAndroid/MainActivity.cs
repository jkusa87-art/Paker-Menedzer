using System.Text;
using Paker.Security;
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
                           ConfigChanges.UiMode | ConfigChanges.Density | ConfigChanges.Navigation)]
// kafelek programu na ekranie głównym telewizora
[IntentFilter(new[] { Intent.ActionMain }, Categories = new[] { "android.intent.category.LEANBACK_LAUNCHER" })]
public partial class MainActivity : Activity
{
    private const string OwnRepo = "jkusa87-art/Paker-Menedzer";
    /// <summary>Kategoria, w której jest podpisana beta Ochrony AI na Androida. Wersje testowe są w swoich kategoriach, bez osobnej zakładki.</summary>
    private const string BetaCategory = "bezpieczenstwo";
    private const string OwnPackage = "io.github.jkusa87art.pakermenedzer";

    private Catalog _cat = new();
    private readonly Dictionary<string, Version?> _installed = new();
    private readonly Dictionary<string, (Version? v, string? tag)> _latest = new();
    /// <summary>Aplikacje, których najnowsze wydanie jest już widoczne, ale plik .apk jeszcze się buduje.</summary>
    private readonly HashSet<string> _building = new();
    private readonly Dictionary<string, Bitmap?> _icons = new();
    private readonly HashSet<string> _expanded = new();
    private bool _checked, _busy, _loading, _foreground;
    private AppEntry? _pendingFileDefaults;
    private string _query = "";
    private EditText _search = null!;
    private bool _dark;
    private string _tab = "";
    private string _note = "";
    /// <summary>Ostatnio wczytana lista programów i nazwa, której ma poszukać Menedżer po powrocie z Pulpitu.</summary>
    internal static Catalog? Loaded; internal static string? Wanted;

    private LinearLayout _tabs = null!, _list = null!;
    private ScrollView _scroll = null!;
    private HorizontalScrollView _tabScroll = null!;
    private static readonly SemaphoreSlim IconRequests = new(6);
    private TextView _noteView = null!;
    private LinearLayout _noteRow = null!;
    private ProgressBar _noteBar = null!;
    private CancellationTokenSource? _noteRun;
    private LinearLayout _actions = null!;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        var dark = PakerBar.IsDark(this);
        SetTheme(dark ? Resource.Style.PakerThemeDark : Resource.Style.PakerTheme);
        base.OnCreate(savedInstanceState);
        _smartProfiles=ReadSmartProfiles();
        _dark = dark;
        Ui.Init(dark);
        if (OperatingSystem.IsAndroidVersionAtLeast(30)) Window!.SetDecorFitsSystemWindows(false);
        BuildShell();
        if (OperatingSystem.IsAndroidVersionAtLeast(30))
        {
            // APPEARANCE_LIGHT_STATUS_BARS (8) | APPEARANCE_LIGHT_NAVIGATION_BARS (16)
            Window!.InsetsController?.SetSystemBarsAppearance(dark ? 0 : 24, 24);
        }
        _ = LoadAsync(autoSelfCheck: true);
    }

    // ───────── pilot telewizora ─────────
    /// <summary>Wybrana grupa na pasku: stąd zaczyna pilot.</summary>
    private View? SelectedTab()
    {
        for (int i = 0; i < _tabs.ChildCount; i++) if (_tabs.GetChildAt(i) is { Selected: true } t) return t;
        return _tabs.GetChildAt(0);
    }

    public override bool DispatchKeyEvent(KeyEvent? e)
    {
        if (e == null || _tabs == null) return base.DispatchKeyEvent(e);
        if (e.Action == KeyEventActions.Down && e.KeyCode is Keycode.ChannelUp or Keycode.ChannelDown or Keycode.PageUp or Keycode.PageDown)
        {   // przycisk kanałów: następna albo poprzednia grupa
            var tabs = Tabs();
            if (tabs.Count == 0 || _busy) return true;
            int step = e.KeyCode is Keycode.ChannelUp or Keycode.PageDown ? 1 : -1;
            _tab = tabs[(tabs.FindIndex(c => c.Id == _tab) + step + tabs.Count) % tabs.Count].Id;
            if (_search.Text?.Length > 0) _search.Text = "";
            RenderFromTop();
            return true;
        }
        if (e.Action == KeyEventActions.Down && e.KeyCode is Keycode.Menu or Keycode.Settings) { if (e.RepeatCount == 0) ShowSettings(); return true; }
        return PakerPilot.Key(this, e, SelectedTab()) || base.DispatchKeyEvent(e);
    }

    public override void OnConfigurationChanged(Android.Content.Res.Configuration newConfig)
    {
        base.OnConfigurationChanged(newConfig);
        if (!_busy && _dark != PakerBar.IsDark(this)) { Recreate(); return; }
        if (_list == null) return;
        if (!_busy && _side != PakerAds.Sideways(this))
        {   // obrót telefonu: inny układ, ta sama treść
            var asked = _query;
            BuildShell();
            BuildTabs();
            if (asked.Length > 0) { _search.Text = asked; return; }
        }
        Render();
    }

    private bool _side;
    private ScrollView? _leftScroll;

    protected override void OnResume()
    {
        base.OnResume();
        _foreground = true;
        PresentPakerPack();
        if (Wanted is { } wanted) { Wanted = null; _search.Text = wanted; }
        if (_cat.Apps.Count > 0 && !_busy) { RefreshInstalled(); Render(); }
        PresentFileDefaults();
    }

    protected override void OnPause()
    {
        _foreground = false;
        base.OnPause();
    }

    // ───────── szkielet ekranu ─────────
    private void BuildShell()
    {
        var root = new LinearLayout(this) { Orientation = Orientation.Vertical };
        root.SetBackgroundColor(Ui.Bg);
        if (OperatingSystem.IsAndroidVersionAtLeast(30)) root.SetOnApplyWindowInsetsListener(new InsetsListener());

        // pasek standardu Paker w prawym górnym rogu: tylko ustawienia (tryb i język w środku)
        var tools = PakerBar.Build(this, ShowSettings);
        _search = new EditText(this) { Hint = Paker.CatalogFilter.Label(L.Lang), Background = Ui.Round(this, Ui.Card, 12, Ui.Line) };
        _search.SetSingleLine(true);
        _search.SetTextColor(Ui.Ink);
        _search.SetHintTextColor(Ui.Muted);
        _search.SetTextSize(Android.Util.ComplexUnitType.Sp, 14);
        _search.SetPadding(Ui.Dp(this, 12), 0, Ui.Dp(this, 8), 0);
        _search.ImeOptions = Android.Views.InputMethods.ImeAction.Search;
        PakerKlawiatura.Attach(this, _search);
        root.FocusableInTouchMode = true;
        root.RequestFocus();
        _side = PakerAds.Sideways(this);
        // standardowa belka Paker: logo, nazwa, wersja i ustawienia
        tools.Tag = "paker-top";
        tools.SetBackgroundColor(Ui.Card);
        tools.SetGravity(GravityFlags.CenterVertical);
        tools.SetPadding(Ui.Dp(this, 12), Ui.Dp(this, 2), Ui.Dp(this, 12), Ui.Dp(this, 2));
        tools.SetMinimumHeight(Ui.Dp(this, _side ? 44 : 52));
        var logo = new ImageView(this);
        logo.SetImageResource(Resource.Mipmap.appicon);
        tools.AddView(logo, 0, Ui.Lp(Ui.Dp(this, 32), Ui.Dp(this, 32), 0, 0, 0, 10, 0, this));
        var names = new LinearLayout(this) { Orientation = Orientation.Vertical };
        names.AddView(Ui.Label(this, L.S("title"), 16, Ui.Ink, true));
        names.AddView(Ui.Label(this, L.S("about", Installer.OwnVersionString), 12, Ui.Muted));
        tools.AddView(names, 1, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
        root.AddView(tools, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

        // pod belką: szukanie i aktualizacja samego Menedżera
        var find = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        find.SetGravity(GravityFlags.CenterVertical);
        find.AddView(_search, Ui.Lp(0, Ui.Dp(this, _side ? 36 : 42), 1f));
        var check = Ui.Btn(this, L.S("checkSelfShort"), true, () => _ = CheckSelfAsync(manual: true));
        check.SetMinHeight(0); check.SetMinimumHeight(0);
        check.SetPadding(Ui.Dp(this, 14), 0, Ui.Dp(this, 14), 0);
        find.AddView(check, Ui.Lp(ViewGroup.LayoutParams.WrapContent, Ui.Dp(this, _side ? 36 : 42), 0, 8, 0, 0, 0, this));
        var findPlace = Ui.Lp(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, 0, 12, _side ? 2 : 10, 12, 6, this);
        if (!_side) root.AddView(find, findPlace);

        _actions = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        _actions.SetPadding(Ui.Dp(this, 14), Ui.Dp(this, 4), Ui.Dp(this, 14), Ui.Dp(this, 6));
        if (!_side) root.AddView(_actions, new ViewGroup.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

        // Przewijane zakładki: nazwa nie jest ściskana wraz ze wzrostem liczby sekcji.
        _tabs = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        _tabs.SetPadding(Ui.Dp(this, 12), Ui.Dp(this, 2), Ui.Dp(this, 12), Ui.Dp(this, 6));
        _tabScroll = new HorizontalScrollView(this) { FillViewport = true, HorizontalScrollBarEnabled = true };
        _tabScroll.AddView(_tabs, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent));
        if (!_side) root.AddView(_tabScroll, new ViewGroup.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        var content = root;
        if (_side)
        {   // telefon trzymany bokiem: po lewej aktualizacje i grupy, po prawej programy
            var body = new LinearLayout(this) { Orientation = Orientation.Horizontal };
            var left = new LinearLayout(this) { Orientation = Orientation.Vertical };
            _actions.Orientation = _tabs.Orientation = Orientation.Vertical;
            _actions.SetPadding(Ui.Dp(this, 10), Ui.Dp(this, 6), Ui.Dp(this, 4), 0);
            _tabs.SetPadding(Ui.Dp(this, 10), Ui.Dp(this, 4), Ui.Dp(this, 4), Ui.Dp(this, 8));
            _tabScroll.RemoveView(_tabs);
            left.AddView(_tabs, new ViewGroup.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
            _leftScroll = new ScrollView(this) { VerticalScrollBarEnabled = false };
            _leftScroll.AddView(left);
            // „Aktualizuj wszystko” i „Odśwież” stoją w miejscu, przewijają się tylko grupy
            var column = new LinearLayout(this) { Orientation = Orientation.Vertical };
            column.AddView(_actions, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
            column.AddView(_leftScroll, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, 0, 1f));
            body.AddView(column, new LinearLayout.LayoutParams(Ui.Dp(this, 220), ViewGroup.LayoutParams.MatchParent));
            content = new LinearLayout(this) { Orientation = Orientation.Vertical };
            content.SetPadding(0, Ui.Dp(this, 6), 0, 0);
            content.AddView(find, findPlace);
            body.AddView(content, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.MatchParent, 1f));
            root.AddView(body, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, 0, 1f));
        }

        _noteView = Ui.Label(this, "", 12, Ui.Muted);
        _noteView.SetPadding(Ui.Dp(this, 18), 0, Ui.Dp(this, 18), Ui.Dp(this, 4));
        // Obok drobnego napisu ruchomy pasek: widać, że instalacja trwa, a program się nie zawiesił.
        _noteRow = new LinearLayout(this) { Orientation = Orientation.Horizontal, Visibility = ViewStates.Gone };
        _noteRow.SetGravity(GravityFlags.CenterVertical);
        _noteRow.AddView(_noteView, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent));
        _noteBar = new ProgressBar(this, null, Android.Resource.Attribute.ProgressBarStyleHorizontal) { Max = 1000, Visibility = ViewStates.Gone };
        _noteBar.ProgressTintList = Android.Content.Res.ColorStateList.ValueOf(Ui.Accent);
        _noteRow.AddView(_noteBar, Ui.Lp(0, Ui.Dp(this, 14), 1f, 0, 0, 18, 4, this));
        content.AddView(_noteRow, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));

        _scroll = new ScrollView(this) { VerticalScrollBarEnabled = false };
        _scroll.SetClipChildren(true);
        _scroll.SetClipToPadding(true);
        _list = new LinearLayout(this) { Orientation = Orientation.Vertical };
        _list.SetPadding(Ui.Dp(this, 12), Ui.Dp(this, 2), Ui.Dp(this, 12), Ui.Dp(this, 16));
        _scroll.AddView(_list, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        content.AddView(_scroll, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, 0, 1f));

        root.AddView(PakerAds.Create(this, "menedzer"), new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)); // baner z programami Paker, na samym dole
        _search.TextChanged += (_, _) =>
        {
            _query = _search.Text?.Trim() ?? "";
            _actions.Visibility = _search.HasFocus && _query.Length > 0 ? ViewStates.Gone : ViewStates.Visible;
            BuildTabs();
            Render();
            _scroll.ScrollTo(0, 0);
        };
        _search.FocusChange += (_, e) =>
        {
            _actions.Visibility = e.HasFocus && _query.Length > 0 ? ViewStates.Gone : ViewStates.Visible;
        };
        _search.EditorAction += (_, e) =>
        {
            if (e.ActionId == Android.Views.InputMethods.ImeAction.Search) root.RequestFocus();
        };
        SetContentView(root);
        PakerPilot.Attach(Window);
        root.RequestApplyInsets();
        BuildActions();
    }

    private void BuildActions() => PakerPilot.Keep(_actions, FillActions);

    private void FillActions()
    {
        _actions.RemoveAllViews();
        var n = UpdatableApps().Count;
        var all = Ui.Btn(this, n > 0 ? L.S("updateAllN", n) : L.S("updateAll"), n > 0, () => _ = UpdateAllAsync(), enabled: n > 0 && !_busy && !_loading);
        _actions.AddView(all, _side ? Ui.Lp(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, 0, 0, 0, 0, 6, this) : Ui.Lp(0, ViewGroup.LayoutParams.WrapContent, 1f, 2, 0, 4, 0, this));
        var refresh = Ui.Btn(this, L.S("refresh"), false, () => { if (!_busy && !_loading) _ = LoadAsync(false); });
        _actions.AddView(refresh, _side ? Ui.Lp(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, 0, 0, 0, 0, 4, this) : Ui.Lp(0, ViewGroup.LayoutParams.WrapContent, 0.7f, 2, 0, 4, 0, this));
    }

    private void ShowSettings()
    {
        void Idle(Action run) { if (!_busy && !_loading) run(); }
        var links = new List<(string, Action)>
        {
            (L.S("feedback"), Feedback), (L.S("website"), () => OpenUrl("https://pakersoft.com/")),
            ("Smart Scan", () => Idle(() => ShowSmartScan())), (SText("Usuń zapisany profil", "Reset saved profile"), () => Idle(() => ApplySmartProfiles(Array.Empty<string>(), false))),
            (SText("Resetuj ukryte rekomendacje", "Reset hidden recommendations"), () => Idle(() => SaveHiddenSuggestions(Array.Empty<string>()))),
            ("Smart Hardware / Repair", () => Idle(() => ShowSmartDiagnostics())), ("Paker Assistant", () => Idle(() => ShowCatalogAssistant())),
            (SText("Wczytaj zestaw Paker", "Import Paker pack"), () => PickPakerPack()), (L.S("about", Installer.OwnVersionString), () => { }),
        };
        PakerSettings.Show(this, PakerBar.IsDark(this), PakerBar.W(0), L.S("cancel"), new[] { PakerBar.W(1), PakerBar.W(2), PakerBar.W(3) }, PakerBar.Theme,
            L.S("language"), L.S("langAuto"), L.Codes.Select(c => (c, L.Names[c])), L.Setting, links,
            t => { PakerBar.Theme = t; Recreate(); },
            code => { var old = L.Lang; L.Setting = code; if (L.Lang != old) Recreate(); }, DeviceChoice());
    }

    // ───────── dane ─────────
    private async Task LoadAsync(bool autoSelfCheck)
    {
        if (_loading || _busy) return;
        _loading = true;
        try {
        _checked = false;
        _latest.Clear();
        _packAssets.Clear();
        _building.Clear();
        _icons.Clear();
        SetNote(L.S("checking"));
        _cat = await CatalogStore.LoadAsync(this); Loaded = _cat;
        RefreshInstalled();
        BuildTabs();
        Render();
        AskDevice();

        var apps = _cat.Apps.Where(a => a.Android != null && a.ReleaseRepo.Length > 0).ToList();
        await Task.WhenAll(apps.Select(async a => { _latest[a.Id] = await Net.LatestAsync(a.ReleaseRepo); }));
        _building.Clear();
        await Task.WhenAll(apps.Select(async a =>
        {
            if (!_latest.TryGetValue(a.Id, out var l) || l.v == null || l.tag == null) return;
            _installed.TryGetValue(a.Id, out var inst);
            if (inst != null && l.v <= inst) return;
            if (!await Net.AssetReadyAsync(a.ReleaseRepo, l.tag, a.Android!.Asset)) lock (_building) _building.Add(a.Id);
            else lock (_packAssets) _packAssets.Add(a.Id);
        }));
        _checked = true;
        var anyOk = apps.Any(a => _latest.TryGetValue(a.Id, out var l) && l.v != null);
        SetNote(!CatalogStore.FromWeb ? L.S("offlineList") : apps.Count > 0 && !anyOk ? L.S("noNet") : "");
        BuildActions();
        Render();
        }
        finally { _loading = false; BuildActions(); }
        // telewizor: ramka od razu na wybranej grupie
        if (Window?.DecorView is { IsInTouchMode: false } && _search.Text?.Length is null or 0) SelectedTab()?.RequestFocus();
        if (autoSelfCheck) await CheckSelfAsync(manual: false);
    }

    private void RefreshInstalled()
    {
        _installed.Clear();
        foreach (var a in _cat.Apps.Where(a => a.Android != null))
            _installed[a.Id] = Installer.InstalledVersion(this, a.Android!.Package);
    }

    private List<AppEntry> UpdatableApps() =>
        _cat.Apps.Where(a => a.Android != null && IsUpdatable(a)).ToList();

    private bool IsUpdatable(AppEntry a) =>
        !_building.Contains(a.Id) &&
        _installed.TryGetValue(a.Id, out var inst) && inst != null &&
        _latest.TryGetValue(a.Id, out var l) && l.v != null && l.v > inst;

    private void SetNote(string text)
    {
        _note = text;
        RunOnUiThread(() =>
        {
            _noteView.Text = text;
            _noteRow.Visibility = text.Length > 0 ? ViewStates.Visible : ViewStates.Gone;
        });
    }

    /// <summary>Instalowanie trwa: pasek idzie do przodu coraz wolniej i licznik sekund rośnie, bo system nie podaje postępu.
    /// Pasek rysujemy sami: na telewizorach z wyłączonymi animacjami zwykły ruchomy pasek stoi w miejscu.</summary>
    private async Task RunNoteAsync(string text, CancellationToken stop)
    {
        var from = DateTime.UtcNow;
        SetNote(text);
        RunOnUiThread(() => { _noteView.SetMaxWidth((int)(_scroll.Width * .6f)); _noteBar.Progress = 0; _noteBar.Visibility = ViewStates.Visible; }); // długa nazwa nie wypycha paska
        try
        {
            while (true)
            {
                await Task.Delay(200, stop);
                var s = (DateTime.UtcNow - from).TotalSeconds;
                RunOnUiThread(() =>
                {
                    if (stop.IsCancellationRequested || IsDestroyed) return;
                    _noteBar.Progress = (int)(960 * (1 - Math.Exp(-s / 12)));
                    _noteView.Text = $"{text}  {(int)s} s";
                });
            }
        }
        catch (System.OperationCanceledException) { }
    }

    private void StopNote()
    {
        try { _noteRun?.Cancel(); } catch (ObjectDisposedException) { }
        _noteRun = null;
        RunOnUiThread(() => { _noteBar.Visibility = ViewStates.Gone; _noteView.SetMaxWidth(int.MaxValue); });
        SetNote("");
    }

    // ───────── zakładki i lista ─────────
    private List<Category> Tabs() => DisplayCategories();

    // ───────── przesuwanie palcem między grupami ─────────
    private float _downX, _downY;
    private bool _swipeArea, _swiping;
    private VelocityTracker? _speed;

    public override bool DispatchTouchEvent(MotionEvent? e)
    {
        if (e == null || _scroll == null || _list == null) return base.DispatchTouchEvent(e);
        switch (e.ActionMasked)
        {
            case MotionEventActions.Down:
                var at = new int[2];
                _scroll.GetLocationOnScreen(at);
                _swiping = false;
                _swipeArea = _query.Length == 0 && !_busy && e.RawY >= at[1] && e.RawY < at[1] + _scroll.Height;
                (_downX, _downY) = (e.RawX, e.RawY);
                _speed?.Recycle();
                _speed = VelocityTracker.Obtain();
                break;
            case MotionEventActions.PointerDown:
                if (!_swiping) _swipeArea = false;
                break;
            case MotionEventActions.Move when _swipeArea && !_swiping:
                float dx = Math.Abs(e.RawX - _downX), dy = Math.Abs(e.RawY - _downY);
                if (dy > Ui.Dp(this, 14) && dy > dx) _swipeArea = false; // zwykłe przewijanie listy
                else if (dx > Ui.Dp(this, 18) && dx > dy * 1.6f)
                {
                    _swiping = true;
                    var cancel = MotionEvent.Obtain(e)!;   // przycisk pod palcem ma się nie uruchomić
                    cancel.Action = MotionEventActions.Cancel;
                    base.DispatchTouchEvent(cancel);
                    cancel.Recycle();
                }
                break;
        }
        _speed?.AddMovement(e);
        if (!_swiping) return base.DispatchTouchEvent(e);

        float move = e.RawX - _downX;
        int step = move < 0 ? 1 : -1;
        var tabs = Tabs();
        int next = tabs.FindIndex(c => c.Id == _tab) + step;
        bool can = next >= 0 && next < tabs.Count;
        switch (e.ActionMasked)
        {
            case MotionEventActions.Move:
                _list.TranslationX = can ? move : move / 4; // na końcu lista stawia opór
                break;
            case MotionEventActions.Up:
                _swiping = _swipeArea = false;
                _speed?.ComputeCurrentVelocity(1000);
                float v = _speed?.XVelocity ?? 0;
                bool go = can && (Math.Abs(move) > _scroll.Width / 4f || (Math.Abs(v) > Ui.Dp(this, 450) && Math.Sign(v) == Math.Sign(move)));
                if (!go) { _list.Animate()!.TranslationX(0).SetDuration(150); break; }
                int width = _scroll.Width;
                _list.Animate()!.TranslationX(-step * width).SetDuration(120).WithEndAction(new Java.Lang.Runnable(() =>
                {
                    _tab = tabs[next].Id;
                    BuildTabs();
                    Render();
                    _scroll.ScrollTo(0, 0);
                    _list.TranslationX = step * width;
                    _list.Animate()!.TranslationX(0).SetDuration(170).WithEndAction(null);
                }));
                break;
            case MotionEventActions.Cancel:
                _swiping = _swipeArea = false;
                _list.Animate()!.TranslationX(0).SetDuration(150);
                break;
        }
        return true;
    }

    private void BuildTabs()
    {
        var tabs = Tabs();
        if (tabs.Count > 0 && !tabs.Any(c => c.Id == _tab)) _tab = tabs[0].Id;
        RunOnUiThread(() => PakerPilot.Keep(_tabs, () =>
        {
            _tabs.RemoveAllViews();
            View? selected = null;
            // Pulpit ma własny ekran, więc nie jest jedną z grup przesuwanych palcem
            var desk = Ui.Label(this, L.Pick("Pulpit Paker (wersja testowa)", "Paker Desktop (test version)"), 14, Ui.Ink);
            desk.Gravity = GravityFlags.Center; desk.SetSingleLine(!_side); desk.Focusable = true;
            desk.SetPadding(Ui.Dp(this, 12), Ui.Dp(this, 10), Ui.Dp(this, 12), Ui.Dp(this, 10));
            desk.Background = Ui.Round(this, Ui.Card, 9, Ui.Accent);
            desk.Click += (_, _) => StartActivity(new Intent(this, typeof(PulpitActivity)));
            _tabs.AddView(desk, _side ? Ui.Lp(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, 0, 0, 2, 0, 2, this) : Ui.Lp(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent, 0, 2, 0, 2, 0, this));
            foreach (var c in tabs)
            {
                var id = c.Id;
                var on = _query.Length == 0 && _tab == id;
                var name = c.Name.TryGetValue(L.Lang, out var n) ? n : c.Name.TryGetValue("en", out n) ? n : c.Name.Values.FirstOrDefault() ?? c.Id;
                var t = Ui.Label(this, name, 14, Ui.Ink);
                t.Gravity = GravityFlags.Center;
                t.SetSingleLine(true);
                t.SetPadding(Ui.Dp(this, 12), Ui.Dp(this, 10), Ui.Dp(this, 12), Ui.Dp(this, 10));
                t.Focusable = true;
                t.ContentDescription = name;
                t.Selected = on;
                if (on) selected = t;
                Ui.Tab(this, t, on);
                t.Click += (_, _) => { _search.ClearFocus(); if (_tab == id && _query.Length == 0) return; _tab = id; _search.Text = ""; BuildTabs(); Render(); _scroll.ScrollTo(0, 0); };
                _tabs.AddView(t, _side ? Ui.Lp(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, 0, 0, 2, 0, 2, this) : Ui.Lp(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent, 0, 2, 0, 2, 0, this));
            }
            if (_side && selected is View chosen) _leftScroll?.Post(() => _leftScroll?.SmoothScrollTo(0, Math.Max(0, _tabs.Top + chosen.Top - Ui.Dp(this, 60))));
            else if (selected is View item) _tabScroll.Post(() => _tabScroll.SmoothScrollTo(_tab == tabs[0].Id ? 0 : Math.Max(0, item.Left - (_tabScroll.Width - item.Width) / 2), 0));
        }));
    }

    private void Render()
    {
        RunOnUiThread(() => PakerPilot.Keep(_list, () =>
        {
            _list.RemoveAllViews();
            if (_query.Length == 0 && _tab == BetaCategory)
            {
                RenderSecurityBeta(); // podpisana beta na Androida; wpis „security” w katalogu dotyczy Windows
                AddRows(_cat.Apps.Where(a => a.Category == BetaCategory && a.Id != "security" && Offered(a)).ToList());
                AddListSwitch();
                return;
            }
            if (_query.Length == 0 && _tab == PackCategory)
            {
                RenderPakerPack();
                return;
            }
            // The new Smart tab is informational only; existing ordinary catalogue paths are unchanged.
            if(_query.Length==0 && _tab==SmartCategory)
            {
                _list.AddView(Ui.Label(this,SText("Rekomendacje lokalne — Smart Scan nie instaluje APK.","Local recommendations — Smart Scan does not install APKs."),15,Ui.Muted));
                _list.AddView(Ui.Btn(this,"Smart Scan",false,()=>{if(!_busy && !_loading)ShowSmartScan();}));
                foreach(var item in PersonalApps())
                {
                    var card=new LinearLayout(this){Orientation=Orientation.Vertical};
                    card.Background=Ui.Round(this,Ui.Card,16,Ui.Line);
                    card.SetPadding(Ui.Dp(this,14),Ui.Dp(this,10),Ui.Dp(this,14),Ui.Dp(this,10));
                    card.AddView(Ui.Label(this,item.Title,16,Ui.Ink,true));
                    card.AddView(Ui.Label(this,item.Text(item.Tagline),13,Ui.Muted));
                    _list.AddView(card,Ui.Lp(ViewGroup.LayoutParams.MatchParent,ViewGroup.LayoutParams.WrapContent,0,0,4,0,4,this));
                }
                return;
            }
            if (_query.Length == 0 && _tab == ShortCategory)
            {
                var chosen = ShortApps();
                if (chosen.RemoveAll(a => a.Id == "security") > 0) RenderSecurityBeta();
                AddRows(chosen);
                AddListSwitch();
                return;
            }
            var apps = _query.Length == 0 ? _cat.Apps.Where(a => a.Category == _tab && Offered(a)).ToList() :
                Paker.CatalogFilter.Find(_query, _cat.Apps, a => a.SearchCard);
            var betaMatch = _query.Length > 0 && Paker.CatalogFilter.Matches(_query,
                SecurityBetaTitle(), "beta Android", "Ochrona AI Security by Paker");
            if (betaMatch) { RenderSecurityBeta(); apps.RemoveAll(a => a.Id == "security"); }
            if (!betaMatch && apps.Count == 0 && _query.Length > 0) _list.AddView(Ui.Label(this, Paker.CatalogFilter.Empty(L.Lang), 15, Ui.Muted));
            if (apps.Count > 0 && apps.All(a => a.Game != null)) { BuildGameGrid(apps); return; }
            AddRows(apps);
            AddListSwitch();
        }));
    }

    /// <summary>Gry: siatka kafelków (ikona, nazwa, „Graj”) – bez długiej listy do przewijania.</summary>
    private void BuildGameGrid(List<AppEntry> games)
    {
        var cols = Math.Clamp(ListWidth / 128, 2, 7);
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
        tile.Background = Ui.Tile(this, a.Hue ?? 25, 16);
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
            new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        tile.Click += (_, _) => PlayGame(a.Game!);
        tile.LongClick += (_, _) => _ = Pin(a);
        return tile;
    }

    /// <summary>Szerokość listy w dp (w układzie bokiem po lewej stoi kolumna grup).</summary>
    private int ListWidth => Resources!.Configuration!.ScreenWidthDp - (_side ? 220 : 0) - 24;
    private int Columns => ListWidth >= 1020 ? 3 : ListWidth >= 620 ? 2 : 1;

    /// <summary>Kafle jak na stronie: na telefonie jeden pod drugim, na szerszym ekranie dwa albo trzy obok siebie.</summary>
    private void AddRows(List<AppEntry> apps)
    {
        int cols = Columns;
        for (int i = 0; i < apps.Count; i += cols)
        {
            if (cols == 1) { _list.AddView(Row(apps[i])); continue; }
            var line = new LinearLayout(this) { Orientation = Orientation.Horizontal };
            for (int k = 0; k < cols; k++)
            {
                var v = i + k < apps.Count ? Row(apps[i + k]) : new View(this);
                line.AddView(v, Ui.Lp(0, ViewGroup.LayoutParams.MatchParent, 1f, k == 0 ? 0 : 5, 5, k == cols - 1 ? 0 : 5, 5, this));
            }
            _list.AddView(line, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent));
        }
    }

    private View Row(AppEntry a)
    {
        var card = new LinearLayout(this) { Orientation = Orientation.Vertical };
        card.SetPadding(Ui.Dp(this, 14), Ui.Dp(this, 14), Ui.Dp(this, 14), Ui.Dp(this, 14));
        card.Background = Ui.Tile(this, a.Hue ?? 25, 16);

        var top = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        top.SetGravity(GravityFlags.CenterVertical);
        var icon = new ImageView(this);
        icon.SetScaleType(ImageView.ScaleType.FitCenter);
        top.AddView(icon, new LinearLayout.LayoutParams(Ui.Dp(this, 76), Ui.Dp(this, 76)));
        _ = LoadIcon(icon, a);
        AndroidPngMotion.Bind(this, icon, a.Id, a.AnimFrames, a.Motion, () => _foreground);

        var col = new LinearLayout(this) { Orientation = Orientation.Vertical };
        col.SetPadding(Ui.Dp(this, 14), 0, 0, 0);
        col.AddView(Ui.Title(this, a.Title, 18));
        col.AddView(Ui.Label(this, Ui.Upper(a.Text(a.Tagline)), 14, Ui.Muted));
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

        var btns = new LinearLayout(this) { Orientation = Orientation.Vertical };
        btns.SetPadding(0, Ui.Dp(this, 10), 0, 0);
        AddButtons(btns, a);
        card.AddView(btns);

        card.Click += (_, _) =>
        {
            if (!_expanded.Add(a.Id)) _expanded.Remove(a.Id);
            Render();
        };

        var wrap = new FrameLayout(this);
        wrap.AddView(card, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent));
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
            if (l.v > inst && _building.Contains(a.Id)) return (L.S("building", l.v.ToString(3)), Ui.Muted);
            if (l.v > inst && inst == new Version(0, 0, 0)) return (L.S("updateOld", l.v.ToString(3)), Ui.Notice);
            return l.v > inst ? (L.S("updateAvail", inst.ToString(3), l.v.ToString(3)), Ui.Notice) : (L.S("upToDate", inst.ToString(3)), Ui.Good);
        }
        if (!_checked) return (L.S("checking"), Ui.Muted);
        if (l.v != null && _building.Contains(a.Id)) return (L.S("building", l.v.ToString(3)), Ui.Muted);
        return l.v != null ? (L.S("notInstalled", l.v.ToString(3)), Ui.Muted) : (L.S("notInstalledNoNet"), Ui.Muted);
    }

    private void AddButtons(LinearLayout row, AppEntry a)
    {
        LinearLayout? line = null;
        var cfg = Resources!.Configuration!;
        int columns = Columns == 1 && cfg.ScreenWidthDp >= 650 && cfg.FontScale <= 1.15f ? 4 : cfg.FontScale > 1.35f ? 1 : 2;
        void Add(Button b)
        {
            if (line == null || line.ChildCount >= columns)
            {
                line = new LinearLayout(this) { Orientation = Orientation.Horizontal };
                row.AddView(line, Ui.Lp(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, 0, 0, row.ChildCount == 0 ? 0 : 6, 0, 0, this));
            }
            line.AddView(b, Ui.Lp(0, ViewGroup.LayoutParams.WrapContent, 1f, line.ChildCount == 0 ? 0 : 6, 0, 0, 0, this));
        }

        if (a.Game != null)
        {
            Add(Ui.Btn(this, L.S("play"), true, () => PlayGame(a.Game!)));
            Add(Ui.Btn(this, L.S("pin"), false, () => _ = Pin(a)));
            return;
        }
        if (a.Android != null)
        {
            _installed.TryGetValue(a.Id, out var inst);
            if (inst == null) Add(Ui.Btn(this, L.S("install"), true, () => _ = InstallOneAsync(a), !_busy));
            else if (IsUpdatable(a))
            {
                Add(Ui.Btn(this, L.S("update"), true, () => _ = InstallOneAsync(a), !_busy));
                Add(Ui.Btn(this, L.S("open"), false, () => Installer.Launch(this, a.Android!.Package)));
            }
            else Add(Ui.Btn(this, L.S("open"), true, () => Installer.Launch(this, a.Android!.Package)));
            if (!string.IsNullOrEmpty(a.Web)) Add(Ui.Btn(this, L.S("online"), false, () => OpenUrl(a.Web!)));
            if (inst != null && FileDefaults.IsAvailable(this, a))
                Add(Ui.Btn(this, FileDefaultText.SetDefault, false, () => ShowFileDefaults(a), !_busy));
            if (inst != null) Add(Ui.Btn(this, L.S("uninstall"), false, () => ConfirmUninstall(a)));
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
        var bmp = await FetchWebIcon(this, a);
        if (bmp != null)
        {
            _icons[a.Id] = bmp;
            if (!IsDestroyed) iv.SetImageBitmap(bmp);
        }
        // A failed remote request is not cached as null; a later refresh can retry.
    }

    private async Task<Bitmap?> FetchIcon(AppEntry a) =>
        await FetchWebIcon(this, a) ?? BuiltinIcon(a);

    internal static async Task<Bitmap?> FetchWebIcon(Context c, AppEntry a)
    {
        var icon = a.Icon;
        if (!Paker.Security.ReleaseIntegrity.IsHttps(icon)) return null;
        await IconRequests.WaitAsync();
        try
        {
            var dir = new Java.IO.File(c.CacheDir, "icons-v2"); dir.Mkdirs();
            var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(icon!)));
            var f = System.IO.Path.Combine(dir.AbsolutePath!, hash + ".png");
            if (File.Exists(f))
            {
                var old = BitmapFactory.DecodeFile(f);
                if (old != null && File.GetLastWriteTimeUtc(f) > DateTime.UtcNow.AddDays(-1)) return old;
                try { File.Delete(f); } catch { }
            }
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var bytes = await Net.Http.GetByteArrayAsync(icon!, cts.Token);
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
        try { if (Paker.Security.ReleaseIntegrity.IsHttps(url)) StartActivity(new Intent(Intent.ActionView, Uri.Parse(url))); }
        catch { Toast.MakeText(this, L.Pick("Na tym urządzeniu nie ma przeglądarki internetowej.", "There is no web browser on this device."), ToastLength.Long)?.Show(); }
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
        else i = new Intent(Intent.ActionView, Uri.Parse(a.Web!));
        if (!_icons.TryGetValue(a.Id, out var bmp) || bmp == null) { bmp = await FetchIcon(a); if (bmp != null) _icons[a.Id] = bmp; }
        var b = new ShortcutInfo.Builder(this, "pin-" + a.Id).SetShortLabel(a.Title)!.SetIntent(i)!;
        if (bmp != null) b.SetIcon(Icon.CreateWithBitmap(bmp));
        sm.RequestPinShortcut(b.Build()!, null);
        Toast.MakeText(this, L.S("pinned"), ToastLength.Short)?.Show();
    }

    private void ConfirmUninstall(AppEntry a) =>
        new AlertDialog.Builder(this, PakerBar.IsDark(this) ? Resource.Style.PakerDialogDark : Resource.Style.PakerDialogLight)!
            .SetMessage(L.S("confirmUninstall", a.Title))!
            .SetPositiveButton(L.S("uninstall"), (_, _) => Installer.Uninstall(this, a.Android!.Package))!
            .SetNegativeButton(L.S("cancel"), (_, _) => { })!
            .Show();

    private void Info(string title, string text) =>
        RunOnUiThread(() => new AlertDialog.Builder(this, PakerBar.IsDark(this) ? Resource.Style.PakerDialogDark : Resource.Style.PakerDialogLight)!.SetTitle(title)!.SetMessage(text)!.SetPositiveButton(L.S("ok"), (_, _) => { })!.Show());

    /// <summary>Pobiera .apk z wydania i otwiera instalator systemu; czeka, aż instalacja naprawdę się zakończy
    /// (a nie tylko na powrót do Menedżera), żeby przy „Aktualizuj wszystko” kolejna aplikacja ruszała dopiero po poprzedniej.
    /// false = nie udało się albo użytkownik anulował.</summary>
    private async Task<bool> InstallFromAsync(string repo, string? asset, string title, string expectedPackage, string? progressNote = null, string? expectedTag = null, bool securityBeta = false)
    {
        if (!Installer.CanInstall(this))
        {
            new AlertDialog.Builder(this, PakerBar.IsDark(this) ? Resource.Style.PakerDialogDark : Resource.Style.PakerDialogLight)!
                .SetTitle(L.S("permTitle"))!.SetMessage(L.S("permText"))!
                .SetPositiveButton(L.S("ok"), (_, _) => Installer.OpenInstallPermission(this))!
                .SetNegativeButton(L.S("cancel"), (_, _) => { })!.Show();
            return false;
        }
        using var cts = new CancellationTokenSource();
        var bar = new ProgressBar(this, null, Android.Resource.Attribute.ProgressBarStyleHorizontal) { Max = 100, Indeterminate = true };
        var pad = Ui.Dp(this, 20);
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
        box.SetPadding(pad, pad, pad, pad);
        box.AddView(bar);
        var dlg = new AlertDialog.Builder(this, PakerBar.IsDark(this) ? Resource.Style.PakerDialogDark : Resource.Style.PakerDialogLight)!
            .SetTitle(L.S("downloading", title))!
            .SetView(box)!
            .SetCancelable(false)!
            .SetNegativeButton(L.S("cancel"), (_, _) => { try { _ = cts.CancelAsync(); } catch (ObjectDisposedException) { } })!
            .Create()!;
        dlg.Show();
        try
        {
            void Progress(int p, string _) => RunOnUiThread(() => { bar.Indeterminate = false; bar.Progress = p; });
            var done = securityBeta
                ? await Installer.DownloadSecurityBetaAsync(this, title, Progress, cts.Token)
                : await Installer.DownloadAndInstallAsync(this, repo, asset, title, expectedPackage, Progress, cts.Token, expectedTag);
            dlg.Dismiss();
            if (done == null)
            {
                new AlertDialog.Builder(this, PakerBar.IsDark(this) ? Resource.Style.PakerDialogDark : Resource.Style.PakerDialogLight)!.SetTitle(title)!.SetMessage(L.S("noApkYet"))!
                    .SetPositiveButton(L.S("ok"), (_, _) => { })!
                    .SetNeutralButton("GitHub", (_, _) => OpenUrl($"https://github.com/{repo}/releases/latest"))!.Show();
                return false;
            }
            _noteRun = new CancellationTokenSource();
            _ = RunNoteAsync(progressNote ?? L.S("installing", title), _noteRun.Token);
            if (done.IsCompleted) return await done;
            // instalator sesyjny: czekamy na wynik (sukces / anulowanie / błąd), najdłużej 15 minut
            var finished = await Task.WhenAny(done, Task.Delay(TimeSpan.FromMinutes(15)));
            return finished == done && done.Result;
        }
        catch (System.OperationCanceledException) { dlg.Dismiss(); return false; }
        catch (Paker.Security.ReleaseLimitException limit) { dlg.Dismiss(); ShowLimit(title, limit); return false; }
        catch (Exception e) { dlg.Dismiss(); Info(title, L.S("failed", e is Java.Lang.Throwable t ? t.ToString().Split('\n')[0] : e.Message)); return false; }
        finally { if (_noteRun != null) StopNote(); }
    }

    private void ShowLimit(string title, Paker.Security.ReleaseLimitException limit)
    {
        var time = limit.RetryAt.ToLocalTime().AddMinutes(1).ToString("HH:mm");
        Info(title, L.Pick($"GitHub ograniczył liczbę zapytań. Spróbuj ponownie po {time}.",
            $"GitHub request limit reached. Try again after {time}."));
    }

    private static string SecurityBetaTitle() => L.Pick("Ochrona AI by Paker", "AI Security by Paker");

    /// <summary>Ochrona AI na Androida ma osobne, przypięte wydanie, ale kartę taką samą jak inne programy: ikona, opis, stan i przyciski.</summary>
    private void RenderSecurityBeta()
    {
        var a = _cat.Apps.FirstOrDefault(x => x.Id == "security");
        var code = Installer.InstalledVersionCode(this, SecurityAndroidBeta.Package);
        var current = code.HasValue && code.Value >= SecurityAndroidBeta.VersionCode;
        var card = new LinearLayout(this) { Orientation = Orientation.Vertical };
        card.Background = Ui.Tile(this, a?.Hue ?? 195, 16);
        card.SetPadding(Ui.Dp(this, 14), Ui.Dp(this, 14), Ui.Dp(this, 14), Ui.Dp(this, 14));

        var top = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        top.SetGravity(GravityFlags.CenterVertical);
        var icon = new ImageView(this);
        icon.SetScaleType(ImageView.ScaleType.FitCenter);
        top.AddView(icon, new LinearLayout.LayoutParams(Ui.Dp(this, 76), Ui.Dp(this, 76)));
        if (a != null) { _ = LoadIcon(icon, a); AndroidPngMotion.Bind(this, icon, a.Id, a.AnimFrames, a.Motion, () => _foreground); }
        var col = new LinearLayout(this) { Orientation = Orientation.Vertical };
        col.SetPadding(Ui.Dp(this, 12), 0, 0, 0);
        col.AddView(Ui.Title(this, a?.Title ?? SecurityBetaTitle(), 18));
        if (a != null) col.AddView(Ui.Label(this, Ui.Upper(a.Text(a.Tagline)), 14, Ui.Muted));
        col.AddView(current ? Ui.Label(this, L.S("upToDate", SecurityAndroidBeta.VersionName), 12, Ui.Good)
            : Ui.Label(this, code.HasValue ? L.Pick("Jest nowsza wersja: ", "Newer version: ") + SecurityAndroidBeta.VersionName : L.S("notInstalled", SecurityAndroidBeta.VersionName), 12, code.HasValue ? Ui.Notice : Ui.Muted));
        top.AddView(col, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
        card.AddView(top);

        if (_expanded.Contains("security"))
        {
            var d = Ui.Label(this, L.Pick(
                "Sprawdza pliki i podejrzane wiadomości na telefonie. To dodatkowy skaner: nie chroni w czasie rzeczywistym, więc zostaw włączone Play Protect.",
                "Checks files and suspicious messages on your phone. It is an additional scanner without real-time protection, so keep Play Protect enabled."), 13, Ui.Ink);
            d.SetPadding(0, Ui.Dp(this, 10), 0, 0);
            card.AddView(d);
        }

        var line = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        line.SetPadding(0, Ui.Dp(this, 10), 0, 0);
        void Add(Button b) => line.AddView(b, Ui.Lp(0, ViewGroup.LayoutParams.WrapContent, 1f, line.ChildCount == 0 ? 0 : 6, 0, 0, 0, this));
        if (!current) Add(Ui.Btn(this, L.S(code.HasValue ? "update" : "install"), true, ConfirmSecurityBeta, !_busy && !_loading));
        if (code.HasValue) Add(Ui.Btn(this, L.S("open"), current, () => Installer.Launch(this, SecurityAndroidBeta.Package)));
        if (!string.IsNullOrEmpty(a?.Web) && line.ChildCount < 2) Add(Ui.Btn(this, L.S("online"), false, () => OpenUrl(a!.Web!)));
        card.AddView(line);
        card.Click += (_, _) => { if (!_expanded.Add("security")) _expanded.Remove("security"); Render(); };
        _list.AddView(card, Ui.Lp(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, 0, 0, 5, 0, 5, this));
    }

    private void ConfirmSecurityBeta()
    {
        if (_busy || _loading) return;
        new AlertDialog.Builder(this, PakerBar.IsDark(this) ? Resource.Style.PakerDialogDark : Resource.Style.PakerDialogLight)!
            .SetTitle(SecurityBetaTitle())!
            .SetMessage(L.Pick("Czy chcesz zainstalować podpisaną wersję beta? To skaner pomocniczy, nie pełny antywirus. Nie wyłączaj Play Protect. Android poprosi o osobną zgodę na instalację.",
                "Install the signed beta? This is a supplementary scanner, not a full antivirus. Keep Play Protect enabled. Android will request separate installation approval."))!
            .SetPositiveButton(L.S("ok"), (_, _) => _ = InstallSecurityBetaAsync())!
            .SetNegativeButton(L.S("cancel"), (_, _) => { })!.Show();
    }

    private async Task InstallSecurityBetaAsync()
    {
        if (_busy || _loading) return;
        var installed = Installer.InstalledVersionCode(this, SecurityAndroidBeta.Package);
        if (installed.HasValue && installed.Value >= SecurityAndroidBeta.VersionCode) return;
        _busy = true; BuildActions(); Render();
        try { await InstallFromAsync(SecurityAndroidBeta.Repo, SecurityAndroidBeta.Name, SecurityBetaTitle(), SecurityAndroidBeta.Package, securityBeta: true); }
        finally { _busy = false; RefreshInstalled(); BuildActions(); Render(); }
    }

    private async Task InstallOneAsync(AppEntry a)
    {
        if (_busy || _loading || !_latest.TryGetValue(a.Id, out var selected) || selected.tag == null || _building.Contains(a.Id)) return;
        var freshAssociation = FileDefaults.IsReviewed(a) && Installer.InstalledVersionCode(this, a.Android!.Package) == null;
        _busy = true; BuildActions(); Render();
        try
        {
            var installed = await InstallFromAsync(a.ReleaseRepo, a.Android!.Asset, a.Title, a.Android.Package, expectedTag: selected.tag);
            if (installed && freshAssociation && FileDefaults.IsAvailable(this, a)) _pendingFileDefaults = a;
        }
        finally { _busy = false; RefreshInstalled(); BuildActions(); Render(); }
        PresentFileDefaults();
    }

    private void PresentFileDefaults()
    {
        if (!_foreground || _busy || IsFinishing || IsDestroyed || _pendingFileDefaults is not { } a) return;
        _pendingFileDefaults = null;
        ShowFileDefaults(a);
    }

    private void ShowFileDefaults(AppEntry a)
    {
        if (_busy || IsFinishing || IsDestroyed) return;
        var samples = FileDefaults.AvailableSamples(this, a);
        if (samples.Length == 0) return;
        if (samples.Length == 1) { ShowFileSample(a, samples[0]); return; }
        // Separate MIME choices. Android may remember different handlers for each format.
        new AlertDialog.Builder(this, PakerBar.IsDark(this) ? Resource.Style.PakerDialogDark : Resource.Style.PakerDialogLight)!
            .SetTitle(FileDefaultText.SetDefault + " · " + a.Title)!
            .SetItems(samples.Select(FileDefaultText.TestFile).ToArray(), (_, e) => ShowFileSample(a, samples[e.Which]))!
            .SetNegativeButton(L.S("later"), (_, _) => { })!.Show();
    }

    private void ShowFileSample(AppEntry a, FileDefaults.Sample sample)
    {
        if (_busy || IsFinishing || IsDestroyed || !FileDefaults.AvailableSamples(this, a).Contains(sample)) return;
        new AlertDialog.Builder(this, PakerBar.IsDark(this) ? Resource.Style.PakerDialogDark : Resource.Style.PakerDialogLight)!
            .SetTitle(FileDefaultText.SetDefault + " · " + a.Title)!
            .SetMessage(FileDefaultText.HelpFor(sample))!
            .SetPositiveButton(FileDefaultText.TestFile(sample), (_, _) =>
            {
                if (!FileDefaults.OpenSample(this, a, sample)) Info(FileDefaultText.SetDefault, FileDefaultText.Unavailable);
            })!
            .SetNeutralButton(FileDefaultText.Settings, (_, _) =>
            {
                if (!FileDefaults.OpenSettings(this)) Info(FileDefaultText.SetDefault, FileDefaultText.Unavailable);
            })!
            .SetNegativeButton(L.S("later"), (_, _) => { })!.Show();
    }

    /// <summary>Aktualizuje po kolei: następna aplikacja zaczyna się pobierać dopiero, gdy poprzednia skończy się instalować.</summary>
    private async Task UpdateAllAsync()
    {
        if (_busy || _loading) return;
        var todo = UpdatableApps();
        if (todo.Count == 0) { Toast.MakeText(this, L.S("allUpToDate"), ToastLength.Short)?.Show(); return; }
        _busy = true; BuildActions(); Render();
        try
        {
            for (int i = 0; i < todo.Count; i++)
            {
                var a = todo[i];
                if (!await InstallFromAsync(a.ReleaseRepo, a.Android!.Asset, a.Title, a.Android.Package, L.S("installingN", a.Title, i + 1, todo.Count), expectedTag: _latest[a.Id].tag)) break;
                RefreshInstalled(); Render();
                await Task.Delay(600); // chwila na zamknięcie okien systemowych przed następną aplikacją
            }
        }
        finally { _busy = false; RefreshInstalled(); BuildActions(); Render(); }
    }

    // ───────── aktualizacja samego Menedżera ─────────
    private async Task CheckSelfAsync(bool manual)
    {
        try
        {
            var prefs = GetSharedPreferences("update", FileCreationMode.Private)!;
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (!manual && now - prefs.GetLong("last", 0) < 20 * 3600) return;
            var (v, tag) = await Net.LatestAsync(OwnRepo);
            var cur = Net.ParseVersion(Installer.OwnVersionString) ?? new Version(0, 0, 0);
            if (v == null || tag == null) { if (manual) Info(L.S("checkSelf"), L.S("noNet")); return; }
            prefs.Edit()!.PutLong("last", now)!.Apply();
            if (v <= cur) { if (manual) Info(L.S("checkSelf"), L.S("selfLatest", cur.ToString(3))); return; }
            // wydanie bywa widoczne, zanim budowanie doda plik .apk – wtedy cicho czekamy na następny raz
            var apk = await Net.FindApkAsync(OwnRepo, "Paker-Menedzer-Android.apk", expectedTag: tag);
            if (apk == null) { if (manual) Info(L.S("checkSelf"), L.S("noApk")); return; }
            RunOnUiThread(() => new AlertDialog.Builder(this, PakerBar.IsDark(this) ? Resource.Style.PakerDialogDark : Resource.Style.PakerDialogLight)!
                .SetTitle(L.S("selfTitle", v.ToString(3)))!
                .SetMessage(L.S("selfText", cur.ToString(3)))!
                .SetPositiveButton(L.S("update"), (_, _) => _ = SelfUpdate(tag))!
                .SetNegativeButton(L.S("later"), (_, _) => { })!
                .Show());
        }
        catch (Paker.Security.ReleaseLimitException limit) { if (manual) ShowLimit(L.S("checkSelf"), limit); }
        catch { if (manual) Info(L.S("checkSelf"), L.S("noNet")); }
    }

    private async Task SelfUpdate(string tag)
    {
        if (_busy) return;
        _busy = true;
        try { await InstallFromAsync(OwnRepo, "Paker-Menedzer-Android.apk", L.S("title"), PackageName!, expectedTag: tag); }
        finally { _busy = false; }
    }

    // ───────── uwagi ─────────
    private void Feedback()
    {
        var targets = new List<(string Name, string Id)> { (L.S("title"), "paker-menedzer") };
        foreach (var app in _cat.Apps) targets.Add((app.Title, app.Id));
        new AlertDialog.Builder(this, PakerBar.IsDark(this) ? Resource.Style.PakerDialogDark : Resource.Style.PakerDialogLight)!
            .SetTitle(L.S("fbTitle"))!
            .SetItems(targets.Select(t => t.Name).ToArray(), (_, e) =>
            {
                try
                {
                    var own = e.Which == 0;
                    var url = Paker.Security.FeedbackLink.Build(targets[e.Which].Id,
                        own ? Installer.OwnVersionString : null, own ? "Android" : null, L.Lang);
                    StartActivity(new Intent(Intent.ActionView, Uri.Parse(url)));
                }
                catch { Info(L.S("fbTitle"), L.S("fbNoApp")); }
            })!
            .SetNegativeButton(L.S("cancel"), (_, _) => { })!
            .Show();
    }
}

