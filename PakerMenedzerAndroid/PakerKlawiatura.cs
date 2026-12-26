using Android.App;
using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Text;
using Android.Views;
using Android.Views.InputMethods;
using Android.Widget;

namespace PakerMenedzer.Droid;

/// <summary>Klawiatura telewizora: litery pod strzałkami pilota zamiast systemowej (odpowiednik wspolne/paker-klawiatura.js).
/// OK na polu tekstowym ją otwiera, Wstecz zamyka. Na telefonie i po chińsku zostaje klawiatura systemowa.</summary>
internal static class PakerKlawiatura
{
    private const string Abc = "abcdefghijklmnopqrstuvwxyz-'", Num = "1234567890@.,:/_-?!&=+#%()\"'", Sym = ";*$~^[]{}<>\\|`€£§°";

    // spacja, wyczyść, szukaj, gotowe
    private static readonly Dictionary<string, string[]> Words = new()
    {
        ["pl"] = new[] { "Spacja", "Wyczyść", "Szukaj", "Gotowe" }, ["en"] = new[] { "Space", "Clear", "Search", "Done" }, ["de"] = new[] { "Leerzeichen", "Leeren", "Suchen", "Fertig" },
        ["fr"] = new[] { "Espace", "Effacer", "Rechercher", "OK" }, ["es"] = new[] { "Espacio", "Borrar", "Buscar", "Listo" }, ["it"] = new[] { "Spazio", "Cancella", "Cerca", "Fine" },
        ["pt"] = new[] { "Espaço", "Limpar", "Pesquisar", "Concluir" }, ["nl"] = new[] { "Spatie", "Wissen", "Zoeken", "Klaar" }, ["cs"] = new[] { "Mezera", "Vymazat", "Hledat", "Hotovo" },
        ["sk"] = new[] { "Medzera", "Vymazať", "Hľadať", "Hotovo" }, ["uk"] = new[] { "Пробіл", "Очистити", "Шукати", "Готово" }, ["ru"] = new[] { "Пробел", "Очистить", "Найти", "Готово" },
        ["tr"] = new[] { "Boşluk", "Temizle", "Ara", "Bitti" },
    };
    private static readonly Dictionary<string, string> More = new()
    {
        ["pl"] = "ąćęłńóśźż", ["de"] = "äöüß", ["fr"] = "àâæçéèêëîïôœùûüÿ", ["es"] = "áéíñóúü¿¡", ["it"] = "àèéìòù", ["pt"] = "áâãàçéêíóôõú", ["nl"] = "áéëïóöü",
        ["cs"] = "áčďéěíňóřšťúůýž", ["sk"] = "áäčďéíĺľňóôŕšťúýž", ["tr"] = "çğıöşü",
    };
    private static readonly Dictionary<string, string> Cyrillic = new() { ["ru"] = "абвгдеёжзийклмнопрстуфхцчшщъыьэюя", ["uk"] = "абвгґдеєжзиіїйклмнопрстуфхцчшщьюя" };

    private static Dialog? _open;

    /// <summary>Telewizor albo przystawka, która zgłasza ekran dotykowy, choć ktoś chodzi po programie strzałkami w poziomie.</summary>
    private static bool Tv(Activity a) => a.PackageManager is { } p && (p.HasSystemFeature("android.software.leanback") || !p.HasSystemFeature("android.hardware.touchscreen")
        || (a.Resources!.Configuration!.Orientation == Android.Content.Res.Orientation.Landscape && a.Window?.DecorView.IsInTouchMode == false));

    /// <summary>Wywołać raz dla pola; <paramref name="window"/> to okno dialogu, które inaczej samo wysunęłoby klawiaturę systemową.</summary>
    public static void Attach(Activity a, EditText edit, Window? window = null)
    {
        if (L.Lang == "zh") return;
        if (Tv(a)) { edit.ShowSoftInputOnFocus = false; window?.SetSoftInputMode(SoftInput.StateAlwaysHidden); }
        edit.KeyPress += (_, e) =>
        {
            // OK z pilota otwiera zawsze; Enter z prawdziwej klawiatury tylko na telewizorze
            e.Handled = e.KeyCode == Keycode.DpadCenter || (e.KeyCode is Keycode.Enter or Keycode.NumpadEnter && Tv(a));
            if (e.Handled && e.Event?.Action == KeyEventActions.Up) Open(a, edit);
        };
        edit.Click += (_, _) => { if (Tv(a)) Open(a, edit); };
        edit.Touch += (_, e) => { if (e.Event?.Action == MotionEventActions.Down && !Tv(a)) edit.ShowSoftInputOnFocus = true; e.Handled = false; };
    }

    private static void Open(Activity a, EditText edit)
    {
        if (_open != null || a.IsFinishing || !edit.Enabled) return;
        edit.ShowSoftInputOnFocus = false;
        (a.GetSystemService(Context.InputMethodService) as InputMethodManager)?.HideSoftInputFromWindow(edit.WindowToken, HideSoftInputFlags.None);
        string lang = L.Lang;
        var words = Words.TryGetValue(lang, out var w) ? w : Words["en"];
        float unit = a.Resources!.DisplayMetrics!.Density * Math.Max(0.7f, Math.Min(a.Resources.Configuration!.ScreenHeightDp / 520f, a.Resources.Configuration.ScreenWidthDp / 760f));
        int U(float v) => (int)(v * unit);
        var pages = new List<string>();
        if (Cyrillic.ContainsKey(lang)) pages.Add("cyr");
        pages.AddRange(new[] { "abc", "num", "sym" });
        bool search = (edit.ImeOptions & (ImeAction)0xff) == ImeAction.Search;
        string page = (edit.InputType & InputTypes.MaskClass) is InputTypes.ClassNumber or InputTypes.ClassPhone ? "num" : pages[0];
        int caps = 0; // 1 = jedna wielka litera, 2 = same wielkie

        var dlg = new Dialog(a, Android.Resource.Style.ThemeTranslucentNoTitleBar);
        var panel = new LinearLayout(a) { Orientation = Orientation.Vertical };
        panel.SetPadding(U(14), U(14), U(14), U(14));
        panel.Background = Round(Color.ParseColor("#0F0F0F"), U(18), Color.ParseColor("#3A3A3A"), U(1));
        var line = new TextView(a) { Gravity = GravityFlags.CenterVertical, Ellipsize = TextUtils.TruncateAt.Start };
        line.SetSingleLine(true); line.SetPadding(U(18), 0, U(18), 0); line.SetTextSize(Android.Util.ComplexUnitType.Px, U(18));
        line.Background = Round(Color.ParseColor("#272727"), U(21), Color.Transparent, 0);
        panel.AddView(line, new LinearLayout.LayoutParams(U(412), U(42)) { BottomMargin = U(10) });
        var body = new LinearLayout(a) { Orientation = Orientation.Vertical };
        panel.AddView(body);

        void Show()
        {
            var t = edit.Text ?? "";
            bool hidden = (edit.InputType & InputTypes.MaskClass) == InputTypes.ClassText && (edit.InputType & InputTypes.MaskVariation) == InputTypes.TextVariationPassword;
            line.Text = t.Length == 0 ? edit.Hint ?? "" : (hidden ? new string('•', t.Length) : t) + "|";
            line.SetTextColor(t.Length == 0 ? Color.ParseColor("#A5A5A5") : Color.White);
        }
        void Put(string t) { edit.Text = t; edit.SetSelection(edit.Text?.Length ?? 0); if (_open == dlg) Show(); }

        TextView Key(string id, string label, float width, float height, string color, float size, Action press)
        {
            var normal = color.Length == 0 ? Color.Transparent : Color.ParseColor(color);
            var ink = color == "#FF7A1A" ? Color.ParseColor("#1B1206") : Color.ParseColor("#F1F1F1");
            var k = new TextView(a) { Text = label, Gravity = GravityFlags.Center, Focusable = true, FocusableInTouchMode = true, Clickable = true, Tag = id };
            k.SetSingleLine(true); k.SetTextSize(Android.Util.ComplexUnitType.Px, U(size)); k.SetTextColor(ink); k.Background = Round(normal, U(9), Color.Transparent, 0);
            if (OperatingSystem.IsAndroidVersionAtLeast(26)) k.DefaultFocusHighlightEnabled = false;
            k.LayoutParameters = new LinearLayout.LayoutParams(U(width), U(height)) { RightMargin = U(3), BottomMargin = U(3) };
            k.FocusChange += (_, e) => { k.Background = Round(e.HasFocus ? Color.ParseColor("#F1F1F1") : normal, U(9), Color.Transparent, 0); k.SetTextColor(e.HasFocus ? Color.ParseColor("#0F0F0F") : ink); };
            k.Click += (_, _) => press();
            return k;
        }

        void Build(string? focus)
        {
            body.RemoveAllViews();
            string set = page switch { "cyr" => Cyrillic[lang], "num" => Num, "sym" => Sym, "more" => More[lang], _ => Abc };
            string Case(string c) => caps == 0 || c == "ß" ? c : lang == "tr" && c == "i" ? "İ" : c.ToUpperInvariant();
            var top = new LinearLayout(a);
            var letters = new LinearLayout(a) { Orientation = Orientation.Vertical };
            letters.SetMinimumHeight(U(4 * 45)); letters.SetMinimumWidth(U(7 * 48));
            for (int i = 0; i < set.Length; i += 7)
            {
                var row = new LinearLayout(a);
                foreach (var ch in set.Substring(i, Math.Min(7, set.Length - i)))
                {
                    var c = ch.ToString();
                    row.AddView(Key("c" + c, Case(c), 45, 42, "", 20, () => { Put((edit.Text ?? "") + Case(c)); if (caps == 1) { caps = 0; Build("c" + c); } }));
                }
                letters.AddView(row);
            }
            var side = new LinearLayout(a) { Orientation = Orientation.Vertical };
            side.SetPadding(U(8), 0, 0, 0);
            side.AddView(Key("del", "⌫", 65, 42, "#272727", 18, () => { var t = edit.Text ?? ""; if (t.Length > 0) Put(t[..^1]); }));
            string next = page == "more" ? "abc" : pages[(pages.IndexOf(page) + 1) % pages.Count];
            side.AddView(Key("set", next switch { "cyr" => "АБВ", "num" => "&123", "sym" => "#+=", _ => "ABC" }, 65, 42, "#272727", 15, () => { page = next; Build("set"); }));
            if (page != "more" && More.TryGetValue(lang, out var extra)) side.AddView(Key("more", extra[..2], 65, 42, "#272727", 15, () => { page = "more"; Build(null); }));
            if (page is not ("num" or "sym")) side.AddView(Key("up", caps == 2 ? "⇪" : "⇧", 65, 42, caps > 0 ? "#5A3412" : "#272727", 18, () => { caps = (caps + 1) % 3; Build("up"); }));
            top.AddView(letters); top.AddView(side);
            var bottom = new LinearLayout(a);
            bottom.SetPadding(0, U(8), 0, 0);
            bottom.AddView(Key("space", words[0], 134, 43, "#272727", 15, () => Put((edit.Text ?? "") + " ")));
            bottom.AddView(Key("clear", words[1], 134, 43, "#272727", 15, () => Put("")));
            bottom.AddView(Key("go", search ? words[2] : words[3], 134, 43, "#FF7A1A", 15, () =>
            {
                dlg.Dismiss();
                if (search) edit.OnEditorAction(ImeAction.Search); else edit.FocusSearch(FocusSearchDirection.Down)?.RequestFocus();
            }));
            body.AddView(top); body.AddView(bottom);
            var at = focus == null ? null : body.FindViewWithTag(focus);
            (at ?? ((letters.GetChildAt(0) as ViewGroup)?.GetChildAt(0)))?.RequestFocus();
        }

        dlg.SetContentView(panel);
        if (dlg.Window is { } win)
        {
            win.ClearFlags(WindowManagerFlags.DimBehind);
            win.SetBackgroundDrawable(new ColorDrawable(Color.Transparent));
            win.SetLayout(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent);
            win.SetGravity(GravityFlags.Bottom | GravityFlags.Left);
            if (win.Attributes is { } at) { at.X = U(14); at.Y = U(14); win.Attributes = at; }
        }
        // program sam zamyka okno z polem (np. po trzeciej cyfrze kodu), więc klawiatura znika razem z nim
        EventHandler<View.ViewDetachedFromWindowEventArgs> gone = (_, _) => { if (_open == dlg) dlg.Dismiss(); };
        edit.ViewDetachedFromWindow += gone;
        dlg.DismissEvent += (_, _) => { if (_open == dlg) _open = null; edit.ViewDetachedFromWindow -= gone; };
        _open = dlg;
        Show(); Build(null);
        dlg.Show();
        body.FindViewWithTag("c" + (page == "num" ? "1" : page == "cyr" ? "а" : "a"))?.RequestFocus();
    }

    private static GradientDrawable Round(Color fill, int radius, Color border, int stroke)
    {
        var g = new GradientDrawable(); g.SetColor(fill); g.SetCornerRadius(radius); if (stroke > 0) g.SetStroke(stroke, border); return g;
    }
}
