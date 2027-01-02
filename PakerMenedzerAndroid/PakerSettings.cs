using Android.App;
using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Views;
using Android.Widget;

namespace PakerMenedzer.Droid;

/// <summary>Standardowe okno ustawień Paker na Androidzie: tryb, język i odnośniki programu. Otwiera je jedyna ikona w prawym górnym rogu.</summary>
internal static class PakerSettings
{
    private static readonly string[] Codes = { "pl", "en", "de", "fr", "es", "it", "pt", "nl", "cs", "sk", "uk", "ru", "tr", "zh" };
    private static readonly string[] Look = { "Wygląd", "Appearance", "Design", "Apparence", "Apariencia", "Aspetto", "Aspeto", "Weergave", "Vzhled", "Vzhľad", "Вигляд", "Оформление", "Görünüm", "外观" };
    private static readonly string[] Auto = { "Automatyczny", "Automatic", "Automatisch", "Automatique", "Automática", "Automatico", "Automático", "Automatisch", "Automatický", "Automatický", "Автоматичний", "Автоматическое", "Otomatik", "自动" };
    private static readonly string[] Sys = { "Systemu", "System", "System", "Système", "Del sistema", "Di sistema", "Do sistema", "Systeem", "Systému", "Systému", "Системи", "Системы", "Sistem", "跟随系统" };
    private static readonly string[] How = { "Jak to działa", "How it works", "So funktioniert es", "Comment ça marche", "Cómo funciona", "Come funziona", "Como funciona", "Zo werkt het", "Jak to funguje", "Ako to funguje", "Як це працює", "Как это работает", "Nasıl çalışır", "使用方法" };

    /// <summary>Menu wisi pod kołem zębatym w prawym górnym rogu.</summary>
    /// <param name="shown">Język, w którym program jest teraz pokazany (kod, np. "pl").</param>
    /// <param name="themes">Nazwy: jak w systemie, jasny, ciemny.</param>
    /// <param name="theme">"auto", "light" albo "dark".</param>
    /// <param name="language">"auto" albo kod języka.</param>
    public static void Show(Activity a, bool dark, string shown, string title, string[] themes, string theme, string languageTitle, string systemLanguage,
        IEnumerable<(string Code, string Name)> languages, string language, IEnumerable<(string Name, Action Run)> links, Action<string> onTheme, Action<string> onLanguage,
        (string Title, (string Code, string Name)[] Items, string Chosen, Action<string> Run)? device = null)
    {
        var d = a.Resources!.DisplayMetrics!.Density; int Dp(float v) => (int)(v * d + 0.5f);
        string T(string[] w) { var k = Array.IndexOf(Codes, shown.Length >= 2 ? shown[..2] : "en"); return w[k < 0 ? 1 : k]; }
        Color bg = Color.ParseColor(dark ? "#141B2A" : "#FFFFFF"), ink = Color.ParseColor(dark ? "#F3F6FB" : "#101828"), soft = Color.ParseColor(dark ? "#B3BFD3" : "#4B5870"),
              edge = Color.ParseColor(dark ? "#263147" : "#E1E6EE"), on = Color.ParseColor(dark ? "#3A2A20" : "#FFF1E6"), acc = Color.ParseColor("#F97316"), acct = Color.ParseColor(dark ? "#FDBA74" : "#9A3412");
        var dialog = new Dialog(a);
        GradientDrawable Box(Color fill, Color line, int r) { var g = new GradientDrawable(); g.SetCornerRadius(Dp(r)); g.SetColor(fill); g.SetStroke(Dp(1), line); return g; }
        TextView Label(string s, float size, Color c, bool bold = false) { var t = new TextView(a) { Text = s }; t.SetTextSize(Android.Util.ComplexUnitType.Sp, size); t.SetTextColor(c); if (bold) t.Typeface = Typeface.DefaultBold; return t; }
        View Option(Bitmap? icon, string name, bool chosen, Action run)
        {
            var o = new LinearLayout(a) { Clickable = true, Focusable = true, Selected = chosen };
            o.SetGravity(GravityFlags.CenterVertical);
            o.Background = Box(chosen ? on : Color.Transparent, chosen ? acc : edge, 8);
            o.FocusChange += (_, e) => o.Background = Box(chosen ? on : Color.Transparent, chosen || e.HasFocus ? acc : edge, 8);
            o.SetPadding(Dp(8), Dp(4), Dp(6), Dp(4));
            if (icon != null) { var i = new ImageView(a); i.SetImageBitmap(icon); o.AddView(i, new LinearLayout.LayoutParams(Dp(22), Dp(22))); }
            var t = Label(name, 14, ink, chosen); if (icon != null) { t.SetSingleLine(true); t.Ellipsize = Android.Text.TextUtils.TruncateAt.End; } else t.SetMaxLines(2);
            t.SetPadding(Dp(8), 0, 0, 0); o.AddView(t);
            o.Click += (_, _) => { dialog.Dismiss(); run(); };
            return o;
        }
        Bitmap Sign(string kind)
        {
            var n = Dp(20); var b = Bitmap.CreateBitmap(n, n, Bitmap.Config.Argb8888!)!; var c = new Canvas(b); var k = n / 24f;
            var p = new Paint(PaintFlags.AntiAlias) { Color = soft, StrokeWidth = 1.8f * k, StrokeCap = Paint.Cap.Round }; p.SetStyle(Paint.Style.Stroke);
            void Line(float x, float y, float u, float v) => c.DrawLine(x * k, y * k, u * k, v * k, p);
            if (kind == "help") { c.DrawCircle(12 * k, 12 * k, 9 * k, p); var q = new Paint(PaintFlags.AntiAlias) { Color = soft, TextSize = 13 * k, TextAlign = Paint.Align.Center }; q.SetTypeface(Typeface.DefaultBold); c.DrawText("?", 12 * k, 16.4f * k, q); }
            else if (kind == "web") { Line(14, 4, 20, 4); Line(20, 4, 20, 10); Line(20, 4, 11, 13); Line(10, 6, 4, 6); Line(4, 6, 4, 20); Line(4, 20, 18, 20); Line(18, 20, 18, 14); }
            else { Line(4, 7, 13, 7); Line(17, 7, 20, 7); Line(4, 17, 7, 17); Line(11, 17, 20, 17); c.DrawCircle(15 * k, 7 * k, 2 * k, p); c.DrawCircle(9 * k, 17 * k, 2 * k, p); }
            return b;
        }
        var col = new LinearLayout(a) { Orientation = Orientation.Vertical, ContentDescription = title };
        void Add(View v) { if (col.ChildCount > 0) { var l = new View(a); l.SetBackgroundColor(edge); col.AddView(l, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, Dp(1))); } col.AddView(v, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent)); }
        View Row(Bitmap icon, string name, string value, Action<ImageView, TextView> run)
        {
            var r = new LinearLayout(a) { Clickable = true, Focusable = true }; r.SetGravity(GravityFlags.CenterVertical); r.SetMinimumHeight(Dp(48)); r.SetPadding(Dp(14), Dp(6), Dp(14), Dp(6));
            Drawable Back(bool f) { var s = new StateListDrawable(); s.AddState(new[] { Android.Resource.Attribute.StatePressed }, new ColorDrawable(edge)); s.AddState(Array.Empty<int>(), new ColorDrawable(f ? on : Color.Transparent)); return s; }
            r.Background = Back(false); r.FocusChange += (_, e) => r.Background = Back(e.HasFocus);
            var i = new ImageView(a); i.SetImageBitmap(icon); r.AddView(i, new LinearLayout.LayoutParams(Dp(20), Dp(20)));
            var n = Label(name, 15, ink); n.SetPadding(Dp(12), 0, 0, 0); r.AddView(n, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
            var t = Label(value, 15, acct, true); t.SetSingleLine(true); t.SetPadding(Dp(10), 0, 0, 0); r.AddView(t);
            r.Click += (_, _) => run(i, t); return r;
        }
        // Lista rozwijana pod wierszem: po dwa przyciski, pierwszy na cały wiersz.
        LinearLayout Grid(IReadOnlyList<View> cells, int height)
        {
            var grid = new LinearLayout(a) { Orientation = Orientation.Vertical, Visibility = ViewStates.Gone }; grid.SetPadding(Dp(10), Dp(2), Dp(10), Dp(6));
            for (var r = 0; r < cells.Count; r += r == 0 ? 1 : 2)
            {
                var line = new LinearLayout(a); line.AddView(cells[r], new LinearLayout.LayoutParams(0, Dp(height), 1f));
                if (r > 0) line.AddView(r + 1 < cells.Count ? cells[r + 1] : new View(a), new LinearLayout.LayoutParams(0, Dp(height), 1f) { LeftMargin = Dp(6) });
                grid.AddView(line, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { BottomMargin = Dp(6) });
            }
            return grid;
        }
        var modes = new[] { "auto", "light", "dark" }; var first = Math.Max(0, Array.IndexOf(modes, theme)); var now = first;
        string Name(int i) => i == 0 ? T(Auto) : themes[i];
        // Wybór trybu czeka, aż ktoś skończy przełączać: program po zmianie tworzy ekran od nowa.
        var later = new Handler(Looper.MainLooper!);
        Add(Row(PakerIcons.Theme(modes[now], Dp(20), soft), T(Look), Name(now), (i, t) =>
        {
            now = (now + 1) % 3; i.SetImageBitmap(PakerIcons.Theme(modes[now], Dp(20), soft)); t.Text = Name(now);
            later.RemoveCallbacksAndMessages(null); later.PostDelayed(() => { if (now != first) dialog.Dismiss(); }, 1200);
        }));
        void Fold(string icon, string name, string value, LinearLayout grid)
        {
            Add(Row(icon == "globe" ? PakerIcons.Circle("auto", Dp(20), soft) : Sign(icon), name, value + "  ▾", (_, t) =>
            {
                var open = grid.Visibility != ViewStates.Visible; later.RemoveCallbacksAndMessages(null); grid.Visibility = open ? ViewStates.Visible : ViewStates.Gone; t.Text = value + (open ? "  ▴" : "  ▾");
            }));
            col.AddView(grid);
        }
        var all = languages.ToList(); var chosenName = all.Where(x => x.Code == language).Select(x => x.Name).FirstOrDefault() ?? T(Sys);
        var cells = new List<View> { Option(PakerIcons.Circle("auto", 72, ink), systemLanguage, language == "auto", () => onLanguage("auto")) };
        cells.AddRange(all.Select(x => Option(PakerIcons.Circle(x.Code, 72, ink), x.Name, x.Code == language, () => onLanguage(x.Code))));
        Fold("globe", languageTitle, chosenName, Grid(cells, 40));
        if (device is { } dev) Fold("own", dev.Title, "", Grid(dev.Items.Select(x => Option(null, x.Name, x.Code == dev.Chosen, () => dev.Run(x.Code))).ToList(), 44));
        foreach (var (name, run) in links) Add(Row(Sign(How.Contains(name) ? "help" : "own"), name, "", (_, _) => { dialog.Dismiss(); run(); }));
        dialog.DismissEvent += (_, _) => { later.RemoveCallbacksAndMessages(null); if (now != first) onTheme(modes[now]); };
        dialog.RequestWindowFeature((int)WindowFeatures.NoTitle); dialog.SetCanceledOnTouchOutside(true);
        var scroll = new ScrollView(a) { Background = Box(bg, edge, 12), ClipToOutline = true }; scroll.AddView(col); dialog.SetContentView(scroll);
        if (dialog.Window is { } w)
        {
            w.SetBackgroundDrawable(new ColorDrawable(Color.Transparent)); w.AddFlags(WindowManagerFlags.DimBehind); w.SetDimAmount(0.25f);
            w.SetGravity(GravityFlags.Top | GravityFlags.End); var at = w.Attributes!; at.X = Dp(8); at.Y = Dp(56); w.Attributes = at;
            w.SetLayout(Math.Min(a.Resources.DisplayMetrics.WidthPixels - Dp(16), Dp(320)), ViewGroup.LayoutParams.WrapContent);
        }
        dialog.Show(); PakerPilot.Attach(dialog.Window);
    }
}
