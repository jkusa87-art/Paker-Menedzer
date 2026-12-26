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

    private const string Emoji = "😀 😂 🙂 😉 😍 😘 😎 🤔 😢 😭|😡 👍 👎 👏 🙏 💪 👋 🤝 ✌ 👌|🎉 🎂 🎄 🎁 🌹 🔥 ⭐ ✅ ❤";

    /// <summary>Odmiany po przytrzymaniu: znaki narodowe języka oraz interpunkcja pod kropką i przecinkiem.</summary>
    private static string Kinds(string lang, string c)
    {
        if (c == ".") return ",!?:;…";
        if (c == ",") return ";:'\"-";
        static string Base(char x) => x switch { 'ł' => "l", 'ß' => "s", 'æ' => "a", 'œ' => "o", 'ı' => "i", '¿' => "?", '¡' => "!", _ => x.ToString().Normalize(System.Text.NormalizationForm.FormD)[..1] };
        return More.TryGetValue(lang, out var all) ? string.Concat(all.Where(x => x.ToString() != c && Base(x) == c)) : "";
    }

    /// <summary>Proste ikony klawiszy (kreski w kwadracie 24×24), żeby wyglądały tak samo na każdym telewizorze.</summary>
    private static Drawable Icon(Activity a, string name, int size)
    {
        var bmp = Bitmap.CreateBitmap(size, size, Bitmap.Config.Argb8888!)!; var cv = new Canvas(bmp); float k = size / 24f;
        var pen = new Paint(PaintFlags.AntiAlias) { Color = Color.White, StrokeWidth = 1.8f * k, StrokeCap = Paint.Cap.Round, StrokeJoin = Paint.Join.Round }; pen.SetStyle(Paint.Style.Stroke);
        void Lines(params float[] p) { var q = new Android.Graphics.Path(); q.MoveTo(p[0] * k, p[1] * k); for (int i = 2; i < p.Length; i += 2) q.LineTo(p[i] * k, p[i + 1] * k); cv.DrawPath(q, pen); }
        switch (name)
        {
            case "up": Lines(12, 4, 20, 12, 15.5f, 12, 15.5f, 19, 8.5f, 19, 8.5f, 12, 4, 12, 12, 4); break;
            case "del": Lines(9, 5, 21, 5, 21, 19, 9, 19, 3, 12, 9, 5); Lines(12.5f, 9.5f, 17.5f, 14.5f); Lines(17.5f, 9.5f, 12.5f, 14.5f); break;
            case "emo": cv.DrawCircle(12 * k, 12 * k, 9 * k, pen); Lines(8.8f, 9.6f, 8.8f, 10); Lines(15.2f, 9.6f, 15.2f, 10); cv.DrawArc(new RectF(7.5f * k, 8 * k, 16.5f * k, 16.5f * k), 25, 130, false, pen); break;
            case "find": cv.DrawCircle(10.5f * k, 10.5f * k, 6.5f * k, pen); Lines(15.5f, 15.5f, 20.5f, 20.5f); break;
            case "opt": Lines(6, 15, 12, 9, 18, 15); break;
            default: Lines(4.5f, 13, 9.5f, 17.5f, 20, 6.5f); break;
        }
        return new BitmapDrawable(a.Resources, bmp) { Gravity = GravityFlags.Center };
    }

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
        int clear = Math.Clamp(memory.GetInt("przezroczystosc", 50), 0, 80), place = Math.Clamp(memory.GetInt("miejsce", 3), 0, 6); // miejsca: 0–2 góra, 3–5 dół, 6 dowolne
        float freeX = Math.Clamp(memory.GetFloat("miejsce-x", 0), 0, 1), freeY = Math.Clamp(memory.GetFloat("miejsce-y", 1), 0, 1); bool moving = false, moveReady = false; string? held = null, heldBy = null;
        void Keep() { var m = memory.Edit()!; m.PutBoolean("uklad-telefonu", phone); m.PutInt("przezroczystosc", clear); m.PutInt("miejsce", place); m.PutFloat("miejsce-x", freeX); m.PutFloat("miejsce-y", freeY); m.Apply(); }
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
            dlg.Window?.SetLayout(U((phone && !options ? Cyrillic.ContainsKey(lang) ? 624 : 520 : 412) + 28), ViewGroup.LayoutParams.WrapContent); // okno dokładnie na szerokość klawiszy
            panel.Background = Round(Glass("#0F0F0F", 0), U(18), moving ? Color.ParseColor("#FF7A1A") : Color.Argb(72, 255, 255, 255), U(moving ? 3 : 1)); line.Background = Round(Glass("#181818", 12), U(21), Color.Transparent, 0);
            if (place == 6) panel.Post(Move); // wysokość okna mogła się zmienić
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

        void Type(string c) => Put((edit.Text ?? "") + c);
        void Erase() { var t = edit.Text ?? ""; if (t.Length == 0) return; int cut = t.Length > 1 && char.IsLowSurrogate(t[^1]) ? 2 : 1; Put(t[..^cut]); }

        // Pasek i cztery rzędy jak w telefonie: litery z wcięciem, Shift i cofanie po bokach, emoji, długa spacja i Enter; szerokości w połówkach klawisza.
        void PhoneRows(string? focus, Func<string, string> letter)
        {
            if (page == "more") page = pages[0];
            int all = Cyrillic.ContainsKey(lang) ? 24 : 20; bool letters = page is "abc" or "cyr", emo = page == "emo"; string first = pages[0], next = emo ? first : pages[(pages.IndexOf(page) + 1) % pages.Count];
            static string Name(string p) => p switch { "cyr" => "АБВ", "num" => "123", "sym" => "{&=", _ => "abc" };
            var kindOf = kind & InputTypes.MaskVariation; bool text = (kind & InputTypes.MaskClass) == InputTypes.ClassText;
            bool web = text && kindOf is InputTypes.TextVariationUri or InputTypes.TextVariationEmailAddress or InputTypes.TextVariationWebEmailAddress, plain = web || !text || kindOf is InputTypes.TextVariationPassword or InputTypes.TextVariationVisiblePassword or InputTypes.TextVariationWebPassword;
            LinearLayout Row() { var row = new LinearLayout(a) { BaselineAligned = false }; row.SetGravity(GravityFlags.CenterHorizontal); body.AddView(row, new LinearLayout.LayoutParams(U(all * 26), ViewGroup.LayoutParams.WrapContent)); return row; }
            TextView Add(LinearLayout row, string id, string label, float half, float size, Action press, string color = "#2A2A2A", string? icon = null, float height = 45)
            {
                var k = Key(id, icon != null && OperatingSystem.IsAndroidVersionAtLeast(23) ? "" : label, half * 26 - 6, height, color, size, press); var box = (LinearLayout.LayoutParams)k.LayoutParameters!; box.LeftMargin = box.RightMargin = U(3); box.BottomMargin = U(6);
                if (icon != null && OperatingSystem.IsAndroidVersionAtLeast(23)) { var d = Icon(a, icon, U(24)); k.Foreground = d; k.ContentDescription = label; k.FocusChange += (_, e) => d.SetTint(e.HasFocus ? Color.ParseColor("#0F0F0F") : Color.White); }
                var more = id.Length == 2 && id[0] == 'c' ? Kinds(lang, id[1..]) : "";
                if (more.Length > 0) k.LongClick += (_, e) => { e.Handled = true; held = more; heldBy = id; Build("v" + more[0]); };
                row.AddView(k); return k;
            }
            void Turn(string to, string stay) { page = to; Build(stay); }

            var strip = Row(); Add(strip, "opt", words[6], 2, 16, () => { held = null; options = true; Build(null); }, "", "opt", 36);
            var chips = held != null ? held.Select(c => c.ToString()).ToArray() : web ? new[] { "@", ".com", lang switch { "cs" => ".cz", "uk" => ".ua", "en" => ".net", _ => "." + lang }, "www.", "/", "-", "_" } : (More.TryGetValue(lang, out var own) ? own : "-'\"?!:()").Select(c => c.ToString()).ToArray();
            foreach (var c in chips)
            {
                string shown = c.Length == 1 ? letter(c) : c; bool pick = held != null;
                Add(strip, (pick ? "v" : "s") + c, shown, (all - 2f) / chips.Length, c.Length > 1 ? 16 : 21, () => { string? by = heldBy; held = heldBy = null; Type(shown); if (caps == 1) caps = 0; Build(pick ? by : "s" + c); }, pick ? "#464646" : "", null, 36);
            }

            var rows = emo ? Emoji.Split('|').Select(x => x.Split(' ')).ToArray() : (page switch { "cyr" => PhoneCyrillic(lang), "num" => PhoneNum, "sym" => PhoneSym, _ => Phone(lang) }).Split(' ').Select(x => x.Select(c => c.ToString()).ToArray()).ToArray();
            for (int i = 0; i < 3; i++)
            {
                var row = Row(); float side = Math.Min((all - rows[i].Length * 2) / 2f, 3), wide = Math.Min(side, 2.6f); int gap = U((side - wide) * 26);
                if (i == 2 && !emo)
                {
                    var k = letters ? Add(row, "up", caps == 2 ? "⇪" : "⇧", wide, 20, () => { caps = (caps + 1) % 3; Build("up"); }, caps > 0 ? "#5A3412" : "#2A2A2A", "up") : Add(row, "set", Name(next), wide, 15, () => Turn(next, "set"));
                    ((LinearLayout.LayoutParams)k.LayoutParameters!).RightMargin += gap;
                }
                foreach (var c in rows[i]) Add(row, "c" + c, letter(c), 2, 24, () => { Type(letter(c)); if (caps == 1) { caps = 0; Build("c" + c); } else if (held != null) { held = null; Build("c" + c); } });
                if (i == 2) { var k = Add(row, "del", "⌫", emo ? 2 : wide, 18, Erase, "#2A2A2A", "del"); if (!emo) ((LinearLayout.LayoutParams)k.LayoutParameters!).LeftMargin += gap; }
            }
            var last = Row();
            if (letters) Add(last, "set", Name(next), 2, 16, () => Turn(next, "set")); else Add(last, "abc", Name(first), 2, 16, () => Turn(first, "set"));
            if (plain) Add(last, "c@", "@", 2, 22, () => Type("@")); else Add(last, "emo", "☺", 2, 20, () => { caps = 0; Turn(emo ? first : "emo", "emo"); }, emo ? "#5A3412" : "#2A2A2A", "emo");
            Add(last, "c,", ",", 2, 22, () => Type(",")); var space = Add(last, "space", "Paker", all - 11, 12, () => Type(" ")); space.ContentDescription = words[0]; space.Gravity = GravityFlags.CenterHorizontal | GravityFlags.Bottom; space.SetPadding(0, 0, 0, U(6));
            Add(last, "c.", ".", 2, 22, () => Type(".")); Add(last, "go", search ? words[2] : words[3], 3, 15, Go, "#2A2A2A", search ? "find" : "ok");
            var at = string.IsNullOrEmpty(focus) ? null : body.FindViewWithTag(focus);
            (at ?? body.FindViewWithTag("ca") ?? body.FindViewWithTag("cф") ?? (body.GetChildAt(1) as ViewGroup)?.GetChildAt(0))?.RequestFocus();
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
                if (r == 0) row.AddView(Key("mv", "✥", 55, 36, On(place == 6), 16, () => { moving = true; moveReady = false; Build("mv"); })); // strzałki przesuwają całe okno, OK albo Wstecz kończy
            }
            body.AddView(list);
            var bottom = new LinearLayout(a); bottom.SetPadding(0, U(8), 0, 0); bottom.AddView(Key("back", "✓", 45, 43, "#272727", 18, () => { options = false; Build("opt"); })); body.AddView(bottom);
            (focus == null ? null : body.FindViewWithTag(focus))?.RequestFocus(); if (focus == null) body.FindViewWithTag("abc")?.RequestFocus();
        }

        // wolne miejsce wokół okna; położenie zapamiętujemy jako jego część, więc pasuje na każdym ekranie
        PointF Room() { var d = a.Resources!.DisplayMetrics!; return new PointF(Math.Max(1, d.WidthPixels - panel.MeasuredWidth), Math.Max(1, d.HeightPixels - panel.MeasuredHeight)); }
        void Shift(float dx, float dy)
        {
            if (place != 6) { var room = Room(); float edge = U(14); freeX = place % 3 switch { 0 => edge / room.X, 1 => .5f, _ => 1 - edge / room.X }; freeY = place < 3 ? edge / room.Y : 1 - edge / room.Y; place = 6; }
            freeX = Math.Clamp(freeX + dx / Room().X, 0, 1); freeY = Math.Clamp(freeY + dy / Room().Y, 0, 1); Move();
        }
        void Still() { moving = false; Keep(); Build("mv"); }

        void Move()
        {
            if (dlg.Window is not { } win) return;
            if (place == 6)
            {
                panel.Measure(View.MeasureSpec.MakeMeasureSpec(win.Attributes?.Width > 0 ? win.Attributes.Width : U(548), MeasureSpecMode.Exactly), View.MeasureSpec.MakeMeasureSpec(0, MeasureSpecMode.Unspecified));
                win.SetGravity(GravityFlags.Top | GravityFlags.Left);
                if (win.Attributes is { } free) { free.X = (int)(Room().X * freeX); free.Y = (int)(Room().Y * freeY); win.Attributes = free; }
                return;
            }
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
        // palcem albo myszą: przeciągnięcie za pasek z tekstem przenosi okno
        float lastX = 0, lastY = 0;
        line.Touch += (_, e) =>
        {
            if (e.Event is not { } m) return;
            if (m.Action == MotionEventActions.Move) Shift(m.RawX - lastX, m.RawY - lastY); else if (m.Action == MotionEventActions.Up) Keep();
            lastX = m.RawX; lastY = m.RawY; e.Handled = true;
        };
        // Wstecz w opcjach wraca do liter, a przy odmianach litery chowa je
        dlg.KeyPress += (_, e) =>
        {
            if (moving)
            {
                e.Handled = true; bool down = e.Event?.Action == KeyEventActions.Down; float step = U(22);
                if (e.KeyCode is Keycode.Back or Keycode.DpadCenter or Keycode.Enter) { if (!down) { if (moveReady) Still(); } else moveReady = true; }
                else if (down) { if (e.KeyCode == Keycode.DpadLeft) Shift(-step, 0); else if (e.KeyCode == Keycode.DpadRight) Shift(step, 0); else if (e.KeyCode == Keycode.DpadUp) Shift(0, -step); else if (e.KeyCode == Keycode.DpadDown) Shift(0, step); }
                return;
            }
            if (held != null && e.KeyCode == Keycode.Back) { e.Handled = true; if (e.Event?.Action == KeyEventActions.Up) { var by = heldBy; held = heldBy = null; Build(by); } return; }
            e.Handled = options && e.KeyCode == Keycode.Back; if (e.Handled && e.Event?.Action == KeyEventActions.Up) { options = false; Build("opt"); }
        };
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
