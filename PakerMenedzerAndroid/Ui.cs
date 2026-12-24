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
    public static Color Bg = Color.ParseColor("#F8FAFC");
    public static Color Card = Color.White;
    public static Color Ink = Color.ParseColor("#0F172A");
    public static Color Muted = Color.ParseColor("#475569");
    public static Color Accent = Color.ParseColor("#F97316");
    public static Color Line = Color.ParseColor("#E2E8F0");
    public static Color Good = Color.ParseColor("#166534");

    /// <summary>Ustawia paletę jasną albo ciemną (przed zbudowaniem ekranu).</summary>
    public static void Init(bool dark)
    {
        Notice = Color.ParseColor(dark ? "#FDBA74" : "#9A3412");
        Bg = Color.ParseColor(dark ? "#020617" : "#F8FAFC");
        Card = Color.ParseColor(dark ? "#0F172A" : "#FFFFFF");
        Ink = Color.ParseColor(dark ? "#F8FAFC" : "#0F172A");
        Muted = Color.ParseColor(dark ? "#CBD5E1" : "#475569");
        Line = Color.ParseColor(dark ? "#1E293B" : "#E2E8F0");
        Good = Color.ParseColor(dark ? "#86EFAC" : "#166534");
    }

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
