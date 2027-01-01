using Android.App;
using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Views;
using Android.Widget;

namespace PakerMenedzer.Droid;

/// <summary>Standardowe okno ustawień Paker na Androidzie: tryb, język i odnośniki programu. Otwiera je jedyna ikona w prawym górnym rogu.</summary>
internal static class PakerSettings
{
    /// <param name="themes">Nazwy: jak w systemie, jasny, ciemny.</param>
    /// <param name="theme">"auto", "light" albo "dark".</param>
    /// <param name="language">"auto" albo kod języka.</param>
    public static void Show(Activity a, bool dark, string title, string close, string[] themes, string theme, string languageTitle, string systemLanguage,
        IEnumerable<(string Code, string Name)> languages, string language, IEnumerable<(string Name, Action Run)> links, Action<string> onTheme, Action<string> onLanguage,
        (string Title, (string Code, string Name)[] Items, string Chosen, Action<string> Run)? device = null)
    {
        var d = a.Resources!.DisplayMetrics!.Density; int Dp(float v) => (int)(v * d + 0.5f);
        Color bg = Color.ParseColor(dark ? "#141B2A" : "#FFFFFF"), ink = Color.ParseColor(dark ? "#F3F6FB" : "#101828"), soft = Color.ParseColor(dark ? "#B3BFD3" : "#4B5870"),
              edge = Color.ParseColor(dark ? "#263147" : "#E1E6EE"), on = Color.ParseColor(dark ? "#3A2A20" : "#FFF1E6"), acc = Color.ParseColor("#F97316");
        var dialog = new Dialog(a);
        GradientDrawable Box(Color fill, Color line, int r) { var g = new GradientDrawable(); g.SetCornerRadius(Dp(r)); g.SetColor(fill); g.SetStroke(Dp(1), line); return g; }
        TextView Label(string s, float size, Color c, bool bold = false) { var t = new TextView(a) { Text = s }; t.SetTextSize(Android.Util.ComplexUnitType.Sp, size); t.SetTextColor(c); if (bold) t.Typeface = Typeface.DefaultBold; return t; }
        View Option(Bitmap? icon, string name, bool chosen, bool center, Action run)
        {
            var o = new LinearLayout(a) { Clickable = true, Focusable = true, Selected = chosen };
            o.SetGravity(center ? GravityFlags.Center : GravityFlags.CenterVertical);
            o.Background = Box(chosen ? on : Color.Transparent, chosen ? acc : edge, 8);
            o.FocusChange += (_, e) => o.Background = Box(chosen ? on : Color.Transparent, chosen || e.HasFocus ? acc : edge, 8);
            o.SetPadding(Dp(9), Dp(4), Dp(7), Dp(4));
            if (icon != null) { var i = new ImageView(a); i.SetImageBitmap(icon); o.AddView(i, new LinearLayout.LayoutParams(Dp(22), Dp(22))); }
            var t = Label(name, 14, ink, chosen); t.SetMaxLines(2); t.SetPadding(Dp(8), 0, 0, 0); o.AddView(t);
            o.Click += (_, _) => { dialog.Dismiss(); run(); };
            return o;
        }
        var col = new LinearLayout(a) { Orientation = Orientation.Vertical }; col.SetPadding(Dp(16), Dp(10), Dp(16), Dp(14));
        var head = new LinearLayout(a); head.SetGravity(GravityFlags.CenterVertical);
        head.AddView(Label(title, 19, ink, true), new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
        var x = Label("✕", 20, ink); x.Gravity = GravityFlags.Center; x.ContentDescription = close; x.Focusable = true; x.Click += (_, _) => dialog.Dismiss();
        head.AddView(x, new LinearLayout.LayoutParams(Dp(44), Dp(44))); col.AddView(head);
        var seg = new LinearLayout(a); var modes = new[] { "auto", "light", "dark" };
        for (var k = 0; k < 3; k++) { var m = modes[k]; seg.AddView(Option(PakerIcons.Theme(m, 72, ink), themes[k], m == theme, true, () => onTheme(m)), new LinearLayout.LayoutParams(0, Dp(54), 1f) { LeftMargin = k > 0 ? Dp(6) : 0 }); }
        col.AddView(seg);
        if (device is { } dev)
        {
            var dt = Label(dev.Title, 15, soft, true); dt.SetPadding(0, Dp(14), 0, Dp(8)); col.AddView(dt);
            // pierwszy wybór („Wykryj sam”) ma długi napis, więc dostaje cały wiersz
            for (var r = 0; r < dev.Items.Length; r += r == 0 ? 1 : 2)
            {
                var row = new LinearLayout(a);
                for (var k = 0; k < (r == 0 ? 1 : 2); k++)
                {
                    View v = new View(a);
                    if (r + k < dev.Items.Length) { var (code, name) = dev.Items[r + k]; v = Option(null, name, code == dev.Chosen, false, () => dev.Run(code)); }
                    row.AddView(v, new LinearLayout.LayoutParams(0, Dp(44), 1f) { LeftMargin = k > 0 ? Dp(6) : 0 });
                }
                col.AddView(row, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { BottomMargin = Dp(6) });
            }
        }
        var lt = Label(languageTitle, 15, soft, true); lt.SetPadding(0, Dp(14), 0, Dp(8)); col.AddView(lt);
        var all = new List<(string Code, string Name)> { ("auto", systemLanguage) }; all.AddRange(languages);
        var per = a.Resources.Configuration!.ScreenWidthDp >= 600 ? 3 : 2;
        for (var r = 0; r < all.Count; r += per)
        {
            var row = new LinearLayout(a);
            for (var k = 0; k < per; k++)
            {
                View v = new View(a);
                if (r + k < all.Count) { var (code, name) = all[r + k]; v = Option(PakerIcons.Circle(code, 72, ink), name, code == language, false, () => onLanguage(code)); }
                row.AddView(v, new LinearLayout.LayoutParams(0, Dp(40), 1f) { LeftMargin = k > 0 ? Dp(6) : 0 });
            }
            col.AddView(row, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { BottomMargin = Dp(6) });
        }
        foreach (var (name, run) in links)
        {
            var t = Label(name, 15, Color.ParseColor(dark ? "#FDBA74" : "#9A3412")); t.Gravity = GravityFlags.CenterVertical; t.SetMinimumHeight(Dp(40)); t.SetMinHeight(Dp(40)); t.Focusable = true;
            t.Click += (_, _) => { dialog.Dismiss(); run(); }; col.AddView(t);
        }
        dialog.RequestWindowFeature((int)WindowFeatures.NoTitle);
        var scroll = new ScrollView(a) { Background = Box(bg, edge, 16) }; scroll.AddView(col); dialog.SetContentView(scroll);
        if (dialog.Window is { } w)
        {
            w.SetBackgroundDrawable(new ColorDrawable(Color.Transparent)); w.AddFlags(WindowManagerFlags.DimBehind); w.SetDimAmount(0.55f);
            w.SetLayout(Math.Min(a.Resources.DisplayMetrics.WidthPixels - Dp(24), Dp(560)), ViewGroup.LayoutParams.WrapContent);
        }
        dialog.Show();
        PakerPilot.Attach(dialog.Window);
    }
}
