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

    // spacja, wyczyść, szukaj, gotowe, układ, przezroczystość, miejsce
    private static readonly Dictionary<string, string[]> Words = new()
    {
        ["pl"] = new[] { "Spacja", "Wyczyść", "Szukaj", "Gotowe", "Układ", "Przezroczystość", "Miejsce" }, ["en"] = new[] { "Space", "Clear", "Search", "Done", "Layout", "Transparency", "Position" }, ["de"] = new[] { "Leerzeichen", "Leeren", "Suchen", "Fertig", "Layout", "Transparenz", "Position" },
        ["fr"] = new[] { "Espace", "Effacer", "Rechercher", "OK", "Disposition", "Transparence", "Position" }, ["es"] = new[] { "Espacio", "Borrar", "Buscar", "Listo", "Distribución", "Transparencia", "Posición" }, ["it"] = new[] { "Spazio", "Cancella", "Cerca", "Fine", "Disposizione", "Trasparenza", "Posizione" },
        ["pt"] = new[] { "Espaço", "Limpar", "Pesquisar", "Concluir", "Disposição", "Transparência", "Posição" }, ["nl"] = new[] { "Spatie", "Wissen", "Zoeken", "Klaar", "Indeling", "Doorzichtigheid", "Plaats" }, ["cs"] = new[] { "Mezera", "Vymazat", "Hledat", "Hotovo", "Rozložení", "Průhlednost", "Umístění" },
        ["sk"] = new[] { "Medzera", "Vymazať", "Hľadať", "Hotovo", "Rozloženie", "Priehľadnosť", "Umiestnenie" }, ["uk"] = new[] { "Пробіл", "Очистити", "Шукати", "Готово", "Розкладка", "Прозорість", "Розташування" }, ["ru"] = new[] { "Пробел", "Очистить", "Найти", "Готово", "Раскладка", "Прозрачность", "Расположение" },
        ["tr"] = new[] { "Boşluk", "Temizle", "Ara", "Bitti", "Düzen", "Saydamlık", "Konum" },
    };
    private static readonly Dictionary<string, string> More = new()
    {
        ["pl"] = "ąćęłńóśźż", ["de"] = "äöüß", ["fr"] = "àâæçéèêëîïôœùûüÿ", ["es"] = "áéíñóúü¿¡", ["it"] = "àèéìòù", ["pt"] = "áâãàçéêíóôõú", ["nl"] = "áéëïóöü",
        ["cs"] = "áčďéěíňóřšťúůýž", ["sk"] = "áäčďéíĺľňóôŕšťúýž", ["tr"] = "çğıöşü",
    };
    private static readonly Dictionary<string, string> Cyrillic = new() { ["ru"] = "абвгдеёжзийклмнопрстуфхцчшщъыьэюя", ["uk"] = "абвгґдеєжзиіїйклмнопрстуфхцчшщьюя" };

    // układ jak w telefonie: litery tam, gdzie zawsze, cyfry i znaki na osobnych stronach
    private static string Phone(string lang) => lang switch { "de" or "cs" or "sk" => "qwertzuiop asdfghjkl yxcvbnm", "fr" => "azertyuiop qsdfghjklm wxcvbn", _ => "qwertyuiop asdfghjkl zxcvbnm" };
    private static string PhoneCyrillic(string lang) => lang == "uk" ? "йцукенгшщзхї фівапролджєґ ячсмитьбю" : "йцукенгшщзхъ фывапролджэё ячсмитьбю";
    private const string PhoneNum = "1234567890 @#$&_-()=% \"*':/!?+", PhoneSym = "~`|^[]{}<> €£§°;\\„”«» –…¿¡•×÷";

    private static Dialog? _open;

    /// <summary>Telewizor albo przystawka, która zgłasza ekran dotykowy, choć ktoś chodzi po programie strzałkami w poziomie.</summary>
    private static bool Tv(Activity a) => a.PackageManager is { } p && (p.HasSystemFeature("android.software.leanback") || !p.HasSystemFeature("android.hardware.touchscreen")
        || (a.Resources!.Configuration!.Orientation == Android.Content.Res.Orientation.Landscape && a.Window?.DecorView.IsInTouchMode == false));

    /// <summary>Wywołać raz dla pola; <paramref name="window"/> to okno dialogu, które inaczej samo wysunęłoby klawiaturę systemową.</summary>
    public static void Attach(Activity a, EditText edit, Window? window = null)
    {
        if (L.Lang == "zh") return;
        // Bez „surowego” typu pola telewizor myśli, że ktoś pisze, i jego klawiatura zabiera OK z pilota. Kropki w haśle zostają.
        var kind = edit.InputType;
        if (Tv(a)) { edit.ShowSoftInputOnFocus = false; edit.SetRawInputType(InputTypes.Null); window?.SetSoftInputMode(SoftInput.StateAlwaysHidden); }
        edit.KeyPress += (_, e) =>
        {
            // OK z pilota otwiera zawsze; Enter z prawdziwej klawiatury tylko na telewizorze
            e.Handled = e.KeyCode == Keycode.DpadCenter || (e.KeyCode is Keycode.Enter or Keycode.NumpadEnter && Tv(a));
            if (e.Handled && e.Event?.Action == KeyEventActions.Up) Open(a, edit, kind);
        };
        // „Pokaż hasło” ustawia typ pola od nowa
        edit.FocusChange += (_, e) => { if (e.HasFocus && Tv(a) && edit.InputType != InputTypes.Null) { kind = edit.InputType; edit.SetRawInputType(InputTypes.Null); } };
        edit.Click += (_, _) => { if (Tv(a)) Open(a, edit, kind); };
        edit.Touch += (_, e) => { if (e.Event?.Action == MotionEventActions.Down && !Tv(a)) { edit.ShowSoftInputOnFocus = true; if (edit.InputType == InputTypes.Null) edit.SetRawInputType(kind); } e.Handled = false; };
    }

    private static void Open(Activity a, EditText edit, InputTypes kind)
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
        string page = (kind & InputTypes.MaskClass) is InputTypes.ClassNumber or InputTypes.ClassPhone ? "num" : pages[0];
        var memory = a.GetSharedPreferences("paker-klawiatura", FileCreationMode.Private)!;
        bool phone = memory.GetBoolean("uklad-telefonu", true), options = false;
        int clear = Math.Clamp(memory.GetInt("przezroczystosc", 50), 0, 80), place = Math.Clamp(memory.GetInt("miejsce", 3), 0, 5); // miejsca: 0–2 góra, 3–5 dół
        void Keep() { var m = memory.Edit()!; m.PutBoolean("uklad-telefonu", phone); m.PutInt("przezroczystosc", clear); m.PutInt("miejsce", place); m.Apply(); }
        Color Glass(string c, int more) { var x = Color.ParseColor(c); return Color.Argb(Math.Min(255, (100 - clear + more) * 255 / 100), x.R, x.G, x.B); }
        int caps = 0; // 1 = jedna wielka litera, 2 = same wielkie

        var dlg = new Dialog(a, Android.Resource.Style.ThemeTranslucentNoTitleBar);
        var panel = new LinearLayout(a) { Orientation = Orientation.Vertical };
        panel.SetPadding(U(14), U(14), U(14), U(14));
        var line = new TextView(a) { Gravity = GravityFlags.CenterVertical, Ellipsize = TextUtils.TruncateAt.Start };
        line.SetSingleLine(true); line.SetPadding(U(18), 0, U(18), 0); line.SetTextSize(Android.Util.ComplexUnitType.Px, U(18));
        line.SetShadowLayer(U(3), 0, 0, Color.Black);
        panel.AddView(line, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, U(42)) { BottomMargin = U(10) });
        var body = new LinearLayout(a) { Orientation = Orientation.Vertical };
        panel.AddView(body);

        void Show()
        {
            var t = edit.Text ?? "";
            bool hidden = (kind & InputTypes.MaskClass) == InputTypes.ClassText && (kind & InputTypes.MaskVariation) == InputTypes.TextVariationPassword;
            line.Text = t.Length == 0 ? edit.Hint ?? "" : (hidden ? new string('•', t.Length) : t) + "|";
            line.SetTextColor(t.Length == 0 ? Color.ParseColor("#D2D2D2") : Color.White);
        }
        void Put(string t) { edit.Text = t; edit.SetSelection(edit.Text?.Length ?? 0); if (_open == dlg) Show(); }

        TextView Key(string id, string label, float width, float height, string color, float size, Action press)
        {
            var normal = color.Length == 0 ? Color.Transparent : color is "#FF7A1A" or "#5A3412" ? Color.ParseColor(color) : Glass(color, 12);
            var ink = color == "#FF7A1A" ? Color.ParseColor("#1B1206") : Color.White; bool glow = color != "#FF7A1A";
            var k = new TextView(a) { Text = label, Gravity = GravityFlags.Center, Focusable = true, FocusableInTouchMode = true, Clickable = true, Tag = id };
            k.SetSingleLine(true); k.SetTextSize(Android.Util.ComplexUnitType.Px, U(size)); k.SetTextColor(ink); k.Background = Round(normal, U(9), Color.Transparent, 0);
            if (OperatingSystem.IsAndroidVersionAtLeast(26)) k.DefaultFocusHighlightEnabled = false;
            k.LayoutParameters = new LinearLayout.LayoutParams(U(width), U(height)) { RightMargin = U(3), BottomMargin = U(3) };
            if (glow) k.SetShadowLayer(U(3), 0, 0, Color.Black);
            k.FocusChange += (_, e) => { if (glow) k.SetShadowLayer(e.HasFocus ? 0 : U(3), 0, 0, Color.Black); k.Background = Round(e.HasFocus ? Color.ParseColor("#F1F1F1") : normal, U(9), Color.Transparent, 0); k.SetTextColor(e.HasFocus ? Color.ParseColor("#0F0F0F") : ink); };
            k.Click += (_, _) => press();
            return k;
        }

        void Build(string? focus)
        {
            body.RemoveAllViews();
            dlg.Window?.SetLayout(U((phone ? Cyrillic.ContainsKey(lang) ? 624 : 520 : 412) + 28), ViewGroup.LayoutParams.WrapContent); // okno dokładnie na szerokość klawiszy
            panel.Background = Round(Glass("#0F0F0F", 0), U(18), Color.Argb(72, 255, 255, 255), U(1)); line.Background = Round(Glass("#181818", 12), U(21), Color.Transparent, 0);
            if (options) { Options(focus); return; }
            string set = page switch { "cyr" => Cyrillic[lang], "num" => Num, "sym" => Sym, "more" => More[lang], _ => Abc };
            string Case(string c) => caps == 0 || c == "ß" ? c : lang == "tr" && c == "i" ? "İ" : c.ToUpperInvariant();
            if (phone) { PhoneRows(focus, Case); return; }
            const int cols = 7;
            var top = new LinearLayout(a);
            var letters = new LinearLayout(a) { Orientation = Orientation.Vertical };
            letters.SetMinimumHeight(U(4 * 45)); letters.SetMinimumWidth(U(cols * 48));
            for (int i = 0; i < set.Length; i += cols)
            {
                var row = new LinearLayout(a);
                foreach (var ch in set.Substring(i, Math.Min(cols, set.Length - i)))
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
            float wide = (cols * 48 + 8 + 68 - 48) / 3f - 3;
            bottom.AddView(Key("opt", "⚙\uFE0E", 45, 43, "#272727", 20, () => { options = true; Build(null); }));
            bottom.AddView(Key("space", words[0], wide, 43, "#272727", 15, () => Put((edit.Text ?? "") + " ")));
            bottom.AddView(Key("clear", words[1], wide, 43, "#272727", 15, () => Put("")));
            bottom.AddView(Key("go", search ? words[2] : words[3], wide, 43, "#FF7A1A", 15, Go));
            body.AddView(top); body.AddView(bottom);
            var at = focus == null ? null : body.FindViewWithTag(focus);
            (at ?? ((letters.GetChildAt(0) as ViewGroup)?.GetChildAt(0)))?.RequestFocus();
        }

        void Go()
        {
            dlg.Dismiss();
            if (search) edit.OnEditorAction(ImeAction.Search); else edit.FocusSearch(FocusSearchDirection.Down)?.RequestFocus();
        }

        // Cztery rzędy jak w telefonie: litery z wcięciem, Shift i cofanie po bokach, spacja w środku; szerokości w połówkach klawisza.
        void PhoneRows(string? focus, Func<string, string> letter)
        {
            int all = Cyrillic.ContainsKey(lang) ? 24 : 20; bool letters = page is "abc" or "cyr", more = page == "more", extra = More.ContainsKey(lang);
            string next = more ? pages[0] : pages[(pages.IndexOf(page) + 1) % pages.Count], first = pages[0];
            static string Name(string p) => p switch { "cyr" => "АБВ", "num" => "123", "sym" => "{&=", _ => "abc" };
            var rows = (page switch { "cyr" => PhoneCyrillic(lang), "num" => PhoneNum, "sym" => PhoneSym, "more" => More[lang].Length > 10 ? More[lang].Insert(10, " ") + " " : More[lang] + "  ", _ => Phone(lang) }).Split(' ');
            LinearLayout Row() { var row = new LinearLayout(a) { BaselineAligned = false }; row.SetGravity(GravityFlags.CenterHorizontal); body.AddView(row, new LinearLayout.LayoutParams(U(all * 26), ViewGroup.LayoutParams.WrapContent)); return row; }
            void Add(LinearLayout row, string id, string label, float half, float size, Action press, string color = "#3A3A3A")
            {
                var k = Key(id, label, half * 26 - 4, 43, color, size, press); var box = (LinearLayout.LayoutParams)k.LayoutParameters!; box.LeftMargin = box.RightMargin = U(2); box.BottomMargin = U(5); row.AddView(k);
            }
            void Turn(string to, string stay) { page = to; Build(stay); }
            for (int i = 0; i < 3; i++)
            {
                var row = Row(); float side = Math.Min((all - rows[i].Length * 2) / 2f, 4);
                if (i == 2) { if (letters || more) Add(row, "up", caps == 2 ? "⇪" : "⇧", side, 20, () => { caps = (caps + 1) % 3; Build("up"); }, caps > 0 ? "#5A3412" : "#3A3A3A"); else Add(row, "set", Name(next), side, 14, () => Turn(next, "set")); }
                foreach (var ch in rows[i]) { var c = ch.ToString(); Add(row, "c" + c, letter(c), 2, 21, () => { Put((edit.Text ?? "") + letter(c)); if (caps == 1) { caps = 0; Build("c" + c); } }); }
                if (i == 2) Add(row, "del", "⌫", side, 18, () => { var t = edit.Text ?? ""; if (t.Length > 0) Put(t[..^1]); });
            }
            var last = Row(); int space = all - 12 - (extra ? 2 : 0);
            if (letters || more) Add(last, "set", Name(more ? "num" : next), 2, 14, () => Turn(more ? "num" : next, "set")); else Add(last, "abc", Name(first), 2, 14, () => Turn(first, "set"));
            if (extra) Add(last, "more", more ? Name(first) : More[lang][..2], 2, 14, () => Turn(more ? first : "more", more ? "more" : ""));
            Add(last, "opt", "⚙\uFE0E", 2, 19, () => { options = true; Build(null); });
            Add(last, "c,", ",", 2, 21, () => Put((edit.Text ?? "") + ",")); Add(last, "space", words[0], space, 14, () => Put((edit.Text ?? "") + " ")); Add(last, "c.", ".", 2, 21, () => Put((edit.Text ?? "") + "."));
            Add(last, "go", search ? words[2] : words[3], 4, 14, Go, "#FF7A1A");
            var at = string.IsNullOrEmpty(focus) ? null : body.FindViewWithTag(focus);
            (at ?? body.FindViewWithTag("ca") ?? body.FindViewWithTag("cф") ?? (body.GetChildAt(0) as ViewGroup)?.GetChildAt(0))?.RequestFocus();
        }

        void Options(string? focus)
        {
            var list = new LinearLayout(a) { Orientation = Orientation.Vertical }; list.SetMinimumHeight(U(4 * 45));
            LinearLayout Row(string name)
            {
                var row = new LinearLayout(a); row.SetGravity(GravityFlags.CenterVertical);
                var t = new TextView(a) { Text = name }; t.SetTextColor(Color.White); t.SetShadowLayer(U(3), 0, 0, Color.Black); t.SetTextSize(Android.Util.ComplexUnitType.Px, U(16)); t.SetPadding(U(6), 0, U(14), 0);
                row.AddView(t, new LinearLayout.LayoutParams(U(170), ViewGroup.LayoutParams.WrapContent)); list.AddView(row); return row;
            }
            string On(bool on) => on ? "#5A3412" : "#272727";
            var one = Row(words[4]);
            one.AddView(Key("abc", "A–Z", 72, 42, On(!phone), 15, () => { phone = false; Keep(); Build("abc"); }));
            one.AddView(Key("phone", Cyrillic.ContainsKey(lang) ? PhoneCyrillic(lang)[..6].ToUpperInvariant() : Phone(lang)[..6].ToUpperInvariant(), 100, 42, On(phone), 15, () => { phone = true; Keep(); Build("phone"); }));
            var two = Row(words[5]);
            two.AddView(Key("less", "−", 50, 42, "#272727", 18, () => { clear = Math.Max(0, clear - 10); Keep(); Build("less"); }));
            var now = new TextView(a) { Text = clear + "%", Gravity = GravityFlags.Center }; now.SetTextColor(Color.White); now.SetShadowLayer(U(3), 0, 0, Color.Black); now.SetTextSize(Android.Util.ComplexUnitType.Px, U(16)); two.AddView(now, new LinearLayout.LayoutParams(U(66), U(42)));
            two.AddView(Key("plus", "+", 50, 42, "#272727", 18, () => { clear = Math.Min(80, clear + 10); Keep(); Build("plus"); }));
            var three = Row(words[6]); var spots = new LinearLayout(a) { Orientation = Orientation.Vertical }; three.AddView(spots);
            for (int r = 0; r < 2; r++)
            {
                var row = new LinearLayout(a); spots.AddView(row);
                for (int c = 0; c < 3; c++) { int spot = r * 3 + c; row.AddView(Key("p" + spot, "↖↑↗↙↓↘".Substring(spot, 1), 55, 36, On(place == spot), 16, () => { place = spot; Keep(); Move(); Build("p" + spot); })); }
            }
            body.AddView(list);
            var bottom = new LinearLayout(a); bottom.SetPadding(0, U(8), 0, 0); bottom.AddView(Key("back", "✓", 45, 43, "#272727", 18, () => { options = false; Build("opt"); })); body.AddView(bottom);
            (focus == null ? null : body.FindViewWithTag(focus))?.RequestFocus(); if (focus == null) body.FindViewWithTag("abc")?.RequestFocus();
        }

        void Move()
        {
            if (dlg.Window is not { } win) return;
            win.SetGravity((place < 3 ? GravityFlags.Top : GravityFlags.Bottom) | (place % 3) switch { 0 => GravityFlags.Left, 1 => GravityFlags.CenterHorizontal, _ => GravityFlags.Right });
            if (win.Attributes is { } at) { at.X = place % 3 == 1 ? 0 : U(14); at.Y = U(14); win.Attributes = at; }
        }

        dlg.SetContentView(panel);
        if (dlg.Window is { } win)
        {
            win.ClearFlags(WindowManagerFlags.DimBehind);
            win.SetBackgroundDrawable(new ColorDrawable(Color.Transparent));
            win.SetLayout(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent);
            Move();
        }
        // program sam zamyka okno z polem (np. po trzeciej cyfrze kodu), więc klawiatura znika razem z nim
        EventHandler<View.ViewDetachedFromWindowEventArgs> gone = (_, _) => { if (_open == dlg) dlg.Dismiss(); };
        edit.ViewDetachedFromWindow += gone;
        dlg.DismissEvent += (_, _) => { if (_open == dlg) _open = null; edit.ViewDetachedFromWindow -= gone; };
        // Wstecz w opcjach wraca do liter
        dlg.KeyPress += (_, e) => { e.Handled = options && e.KeyCode == Keycode.Back; if (e.Handled && e.Event?.Action == KeyEventActions.Up) { options = false; Build("opt"); } };
        _open = dlg;
        Show(); Build(null);
        dlg.Show();
        body.FindViewWithTag("c" + (page == "num" ? "1" : page == "cyr" ? phone ? "ф" : "а" : "a"))?.RequestFocus();
    }

    private static GradientDrawable Round(Color fill, int radius, Color border, int stroke)
    {
        var g = new GradientDrawable(); g.SetColor(fill); g.SetCornerRadius(radius); if (stroke > 0) g.SetStroke(stroke, border); return g;
    }
}
