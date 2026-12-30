using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Util;
using Android.Views;
using Android.Widget;

namespace PakerMenedzer.Droid;

/// <summary>Kolory i drobne pomocniki do budowania interfejsu w kodzie (bez plików układu).</summary>
internal static class Ui
{
    public static readonly Color OnAccent = Color.ParseColor("#110B04");
    public static Color Notice = Color.ParseColor("#9A3412");
    public static Color Bg = Color.ParseColor("#F6F7FA");
    public static Color Card = Color.White;
    public static Color Ink = Color.ParseColor("#101828");
    public static Color Muted = Color.ParseColor("#4B5870");
    public static Color Accent = Color.ParseColor("#F97316");
    public static Color Line = Color.ParseColor("#E1E6EE");
    public static Color Good = Color.ParseColor("#166534");

    /// <summary>Ustawia paletę jasną albo ciemną (przed zbudowaniem ekranu).</summary>
    public static void Init(bool dark)
    {
        Dark = dark;
        Notice = Color.ParseColor(dark ? "#FDBA74" : "#9A3412");
        Bg = Color.ParseColor(dark ? "#0B101B" : "#F6F7FA");
        Card = Color.ParseColor(dark ? "#141B2A" : "#FFFFFF");
        Ink = Color.ParseColor(dark ? "#F3F6FB" : "#101828");
        Muted = Color.ParseColor(dark ? "#B3BFD3" : "#4B5870");
        Line = Color.ParseColor(dark ? "#263147" : "#E1E6EE");
        Good = Color.ParseColor(dark ? "#86EFAC" : "#166534");
    }

    public static bool Dark { get; private set; }

    /// <summary>Tło kafla programu, takie samo jak na pakersoft.com: łagodne przejście w barwie ikony.</summary>
    public static GradientDrawable Tile(Context c, int hue, float radiusDp)
    {
        var g = new GradientDrawable(GradientDrawable.Orientation.TlBr, Dark ? new int[] { Tint(hue, .38f).ToArgb(), Tint(hue, .14f).ToArgb() } : new int[] { Hsl(hue, .62f, .92f).ToArgb(), Hsl(hue, .62f, .84f).ToArgb() });
        g.SetCornerRadius(Dp(c, radiusDp));
        return g;
    }

    /// <summary>Ciemny motyw: granat okna podbarwiony barwą programu (na stronie color-mix).</summary>
    private static Color Tint(int hue, float part)
    {
        var c = Hsl(hue, .75f, .45f);
        int Mix(int a, int b) => (int)Math.Round(a + (b - a) * part);
        return Color.Rgb(Mix(20, c.R), Mix(27, c.G), Mix(42, c.B));
    }

    private static Color Hsl(float h, float s, float l)
    {
        float a = s * Math.Min(l, 1 - l);
        int F(int n) { var k = (n + h / 30f) % 12; return (int)Math.Round(255 * (l - a * Math.Max(-1, Math.Min(Math.Min(k - 3, 9 - k), 1)))); }
        return Color.Rgb(F(0), F(8), F(4));
    }

    /// <summary>Nazwa programu jak na stronie: „by Paker” obok, mniejszą i lżejszą czcionką.</summary>
    public static TextView Title(Context c, string name, float sp)
    {
        var t = Label(c, name, sp, Ink, true);
        t.LetterSpacing = -.02f;
        const string by = " by Paker";
        if (!name.EndsWith(by, StringComparison.Ordinal)) return t;
        var text = new Android.Text.SpannableString(name[..^by.Length] + " by\u00A0Paker"); // „by Paker” nie dzieli się na dwie linie
        int from = name.Length - by.Length;
        text.SetSpan(new Android.Text.Style.RelativeSizeSpan(.74f), from, name.Length, Android.Text.SpanTypes.ExclusiveExclusive);
        text.SetSpan(new Android.Text.Style.TypefaceSpan("sans-serif"), from, name.Length, Android.Text.SpanTypes.ExclusiveExclusive);
        text.SetSpan(new Android.Text.Style.ForegroundColorSpan(Muted), from, name.Length, Android.Text.SpanTypes.ExclusiveExclusive);
        t.Typeface = Typeface.Default;
        text.SetSpan(new Android.Text.Style.StyleSpan(TypefaceStyle.Bold), 0, from, Android.Text.SpanTypes.ExclusiveExclusive);
        t.TextFormatted = text;
        return t;
    }

    /// <summary>Zakładka jak na stronie: wybrana ciemna, reszta bez tła.</summary>
    public static void Tab(Context c, TextView t, bool on)
    {
        t.SetTypeface(Typeface.Create("sans-serif-medium", TypefaceStyle.Normal), TypefaceStyle.Normal);
        t.SetTextColor(on ? Bg : Muted);
        t.Background = Round(c, on ? Ink : Color.Transparent, 9);
    }

    public static string Upper(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];

    public static int Dp(Context c, float v) => (int)TypedValue.ApplyDimension(ComplexUnitType.Dip, v, c.Resources!.DisplayMetrics);

    public static GradientDrawable Round(Context c, Color fill, float radiusDp, Color? stroke = null)
    {
        var g = new GradientDrawable();
        g.SetColor(fill);
        g.SetCornerRadius(Dp(c, radiusDp));
        if (stroke != null) g.SetStroke(Dp(c, 1), stroke.Value);
        return g;
    }

    public static TextView Label(Context c, string text, float sp, Color color, bool bold = false)
    {
        var t = new TextView(c) { Text = text };
        t.SetTextSize(ComplexUnitType.Sp, sp);
        t.SetTextColor(color);
        if (bold) t.SetTypeface(Typeface.DefaultBold, TypefaceStyle.Bold);
        return t;
    }

    public static Button Btn(Context c, string text, bool primary, Action onClick, bool enabled = true)
    {
        var b = new Button(c) { Text = text, Enabled = enabled };
        b.SetAllCaps(false);
        b.SetTextSize(ComplexUnitType.Sp, 13);
        b.SetSingleLine(false);
        b.Gravity = GravityFlags.Center;
        b.SetTypeface(Typeface.DefaultBold, TypefaceStyle.Bold);
        b.StateListAnimator = null;
        b.SetPadding(Dp(c, 8), Dp(c, 7), Dp(c, 8), Dp(c, 7));
        b.SetMinHeight(Dp(c, 44)); b.SetMinimumHeight(Dp(c, 44));
        b.SetMinWidth(0); b.SetMinimumWidth(0);
        if (!enabled)
        {
            b.Background = Round(c, Line, 10);
            b.SetTextColor(Muted);
        }
        else if (primary)
        {
            b.Background = Round(c, Accent, 10);
            b.SetTextColor(OnAccent);
        }
        else
        {
            b.Background = Round(c, Card, 10, Line);
            b.SetTextColor(Ink);
        }
        var ripple = Android.Content.Res.ColorStateList.ValueOf(Color.Argb(42, 127, 127, 127));
        b.Background = new RippleDrawable(ripple, b.Background, Round(c, Color.White, 10));
        b.Click += (_, _) => onClick();
        return b;
    }

    public static LinearLayout.LayoutParams Lp(int w, int h, float weight = 0, int l = 0, int t = 0, int r = 0, int b = 0, Context? c = null)
    {
        var p = new LinearLayout.LayoutParams(w, h, weight);
        if (c != null) p.SetMargins(Dp(c, l), Dp(c, t), Dp(c, r), Dp(c, b));
        return p;
    }
}

/// <summary>Marginesy na paski systemowe (Android 15+ rysuje aplikacje pod nimi).</summary>
internal sealed class InsetsListener : Java.Lang.Object, View.IOnApplyWindowInsetsListener
{
    public WindowInsets OnApplyWindowInsets(View v, WindowInsets insets)
    {
        int l, t, r, b;
        if (OperatingSystem.IsAndroidVersionAtLeast(30))
        {
            var i = insets.GetInsets(WindowInsets.Type.SystemBars() | WindowInsets.Type.DisplayCutout());
            l = i.Left; t = i.Top; r = i.Right; b = i.Bottom;
        }
        else
        {
#pragma warning disable CA1422
            l = insets.SystemWindowInsetLeft; t = insets.SystemWindowInsetTop; r = insets.SystemWindowInsetRight; b = insets.SystemWindowInsetBottom;
#pragma warning restore CA1422
        }
        v.SetPadding(l, t, r, b);
        if (v is ViewGroup g) g.SetClipToPadding(false);
        PakerAds.Edge(v.FindViewWithTag("paker-ads"), l, r);
        PakerAds.Edge(v.FindViewWithTag("paker-top"), l, r, t);
        return insets;
    }
}
