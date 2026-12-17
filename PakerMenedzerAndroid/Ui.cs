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
    public static Color Bg = Color.ParseColor("#F6F1E7");
    public static Color Card = Color.White;
    public static Color Ink = Color.ParseColor("#2B2B30");
    public static Color Muted = Color.ParseColor("#6B6B73");
    public static Color Accent = Color.ParseColor("#E8751A");
    public static Color Line = Color.ParseColor("#E3DCCD");
    public static Color Good = Color.ParseColor("#2E7D32");

    /// <summary>Ustawia paletę jasną albo ciemną (przed zbudowaniem ekranu).</summary>
    public static void Init(bool dark)
    {
        Bg = Color.ParseColor(dark ? "#17171A" : "#F6F1E7");
        Card = Color.ParseColor(dark ? "#242428" : "#FFFFFF");
        Ink = Color.ParseColor(dark ? "#ECECEF" : "#2B2B30");
        Muted = Color.ParseColor(dark ? "#A5A5AD" : "#6B6B73");
        Line = Color.ParseColor(dark ? "#3A3A40" : "#E3DCCD");
        Good = Color.ParseColor(dark ? "#66BB6A" : "#2E7D32");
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
        b.SetSingleLine(true);
        b.Ellipsize = Android.Text.TextUtils.TruncateAt.End;
        b.StateListAnimator = null;
        b.SetPadding(Dp(c, 10), 0, Dp(c, 10), 0);
        b.SetMinHeight(0); b.SetMinimumHeight(0);
        b.SetMinWidth(0); b.SetMinimumWidth(0);
        if (!enabled)
        {
            b.Background = Round(c, Color.ParseColor("#D6D2CC"), 10);
            b.SetTextColor(Color.ParseColor("#5D5D63"));
        }
        else if (primary)
        {
            b.Background = Round(c, Accent, 10);
            b.SetTextColor(Color.White);
        }
        else
        {
            b.Background = Round(c, Color.White, 10, Line);
            b.SetTextColor(Ink);
        }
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
        return insets;
    }
}
