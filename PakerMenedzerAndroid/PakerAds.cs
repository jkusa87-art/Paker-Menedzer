// Paker – wspólny baner na dole aplikacji. GPL-3.0, (C) 2026 jkusa87-art
// Lista wbudowana w program; jedna pozycja na uruchomienie, bez śledzenia.
using Android.App;
using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Util;
using Android.Views;
using Android.Widget;

namespace PakerMenedzer.Droid;

internal static class PakerAds
{
    private const string Site = "https://jkusa87-art.github.io/";

    private static readonly (string Title, string Pl, string En)[] Items =
    {
        ("Paker by Paker", "spakuje wszystko", "packs everything"),
        ("PDF Reader by Paker", "czyta każdy PDF", "reads any PDF"),
        ("Office by Paker", "napisze, policzy i pokaże", "writes, calculates and presents"),
        ("PDF Editor by Paker", "przerobi każdy PDF", "reworks every PDF"),
        ("QR by Paker", "zeskanuje i zrobi każdy kod", "scans and makes every code"),
        ("WiFi Scanner by Paker", "znajdzie każdą sieć", "finds every network"),
        ("Battery Info by Paker", "zbada każdą baterię", "checks every battery"),
        ("HardCheck by Paker", "sprawdzi sprzęt przed zakupem", "checks hardware before you buy"),
    };

    /// <summary>Pasek na dół ekranu.</summary>
    public static View Create(Activity a)
    {
        var prefs = a.GetSharedPreferences("paker-ads", FileCreationMode.Private)!;
        int turn = prefs.GetInt("turn", 0);
        prefs.Edit()!.PutInt("turn", (turn + 1) % 1000)!.Apply();
        var item = Items[turn % Items.Length];
        bool pl = Java.Util.Locale.Default.Language == "pl";
        int Dp(int v) => (int)(v * a.Resources!.DisplayMetrics!.Density);
        var ink = Color.ParseColor("#1d1d1f");

        TextView Label(string text)
        {
            var t = new TextView(a) { Text = text };
            t.SetTextColor(ink);
            t.SetTextSize(ComplexUnitType.Sp, 13);
            t.SetMaxLines(1);
            t.Ellipsize = Android.Text.TextUtils.TruncateAt.End;
            return t;
        }

        var bar = new LinearLayout(a) { Orientation = Orientation.Horizontal };
        bar.SetGravity(GravityFlags.CenterVertical);
        bar.SetMinimumHeight(Dp(48));
        bar.SetPadding(Dp(12), Dp(4), Dp(12), Dp(4));
        bar.SetBackgroundColor(Color.White);
        var title = Label(item.Title);
        title.SetTypeface(Typeface.DefaultBold, TypefaceStyle.Bold);
        bar.AddView(title);
        var text = Label(pl ? item.Pl : item.En);
        text.Alpha = 0.7f;
        text.SetPadding(Dp(8), 0, Dp(8), 0);
        bar.AddView(text, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
        var open = Label(pl ? "Zobacz" : "Open");
        open.SetTypeface(Typeface.DefaultBold, TypefaceStyle.Bold);
        open.SetPadding(Dp(12), Dp(4), Dp(12), Dp(4));
        var round = new GradientDrawable();
        round.SetCornerRadius(Dp(20));
        round.SetStroke(Dp(2), Color.ParseColor("#f08a24"));
        open.Background = round;
        bar.AddView(open);
        bar.Click += (_, _) =>
        {
            try { a.StartActivity(new Intent(Intent.ActionView, Android.Net.Uri.Parse(Site))); } catch { }
        };
        return bar;
    }
}
