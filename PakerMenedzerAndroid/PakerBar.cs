using Android.Content;
using Android.Graphics;
using Android.Views;
using Android.Widget;

namespace PakerMenedzer.Droid;

/// <summary>Pasek standardu Paker w prawym górnym rogu: od prawej ustawienia, tryb, język.</summary>
internal static class PakerBar
{
    private static readonly Dictionary<string, string[]> Words = new()
    {
        ["pl"] = new[] { "Ustawienia", "jak w systemie", "jasny", "ciemny", "Strona programu" },
        ["en"] = new[] { "Settings", "follow system", "light", "dark", "Program website" },
        ["de"] = new[] { "Einstellungen", "wie System", "hell", "dunkel", "Programm-Website" },
        ["fr"] = new[] { "Paramètres", "comme le système", "clair", "sombre", "Site du programme" },
        ["es"] = new[] { "Ajustes", "como el sistema", "claro", "oscuro", "Sitio del programa" },
        ["it"] = new[] { "Impostazioni", "come il sistema", "chiaro", "scuro", "Sito del programma" },
        ["pt"] = new[] { "Definições", "como o sistema", "claro", "escuro", "Site do programa" },
        ["nl"] = new[] { "Instellingen", "zoals systeem", "licht", "donker", "Website van het programma" },
        ["cs"] = new[] { "Nastavení", "podle systému", "světlý", "tmavý", "Web programu" },
        ["sk"] = new[] { "Nastavenia", "podľa systému", "svetlý", "tmavý", "Web programu" },
        ["uk"] = new[] { "Налаштування", "як у системі", "світла", "темна", "Сайт програми" },
        ["ru"] = new[] { "Настройки", "как в системе", "светлая", "тёмная", "Сайт программы" },
        ["tr"] = new[] { "Ayarlar", "sistem gibi", "açık", "koyu", "Program web sitesi" },
        ["zh"] = new[] { "设置", "跟随系统", "浅色", "深色", "程序网站" },
    };

    private static ISharedPreferences Prefs => Android.App.Application.Context.GetSharedPreferences("settings", FileCreationMode.Private)!;
    public static string Theme { get => Prefs.GetString("theme", "auto") ?? "auto"; set => Prefs.Edit()!.PutString("theme", value)!.Apply(); }
    public static string W(int i) => (Words.TryGetValue(L.Lang, out var w) ? w : Words["en"])[i];

    public static bool IsDark(Context c)
    {
        var t = Theme;
        if (t == "dark") return true;
        if (t == "light") return false;
        return (c.Resources!.Configuration!.UiMode & Android.Content.Res.UiMode.NightMask) == Android.Content.Res.UiMode.NightYes;
    }

    public static string ThemeName() => Theme == "dark" ? W(3) : Theme == "light" ? W(2) : W(1);

    private static ImageButton Round(Context c, Bitmap icon, Color fg)
    {
        var b = new ImageButton(c);
        b.SetImageBitmap(icon);
        b.Background = Ui.Round(c, Color.Transparent, 20, Ui.Muted);
        var g = (Android.Graphics.Drawables.GradientDrawable)b.Background!;
        g.SetShape(Android.Graphics.Drawables.ShapeType.Oval);
        g.SetStroke(Ui.Dp(c, 1.5f), Ui.Muted);
        b.SetPadding(Ui.Dp(c, 7), Ui.Dp(c, 7), Ui.Dp(c, 7), Ui.Dp(c, 7));
        b.SetScaleType(ImageView.ScaleType.FitCenter);
        return b;
    }

    public static LinearLayout Build(Activity a, Action showSettings, Action cycleTheme, Action chooseLanguage)
    {
        var row = new LinearLayout(a) { Orientation = Orientation.Horizontal };
        row.SetGravity(GravityFlags.End | GravityFlags.CenterVertical);
        int px = Ui.Dp(a, 36);
        var fg = Ui.Ink;
        var shown = L.Lang;
        var lang = Round(a, PakerIcons.Circle(shown, 96, fg), fg); lang.Click += (_, _) => chooseLanguage();
        lang.ContentDescription = L.S("language");
        var theme = Round(a, PakerIcons.Theme(Theme, 96, fg), fg); theme.Click += (_, _) => cycleTheme();
        theme.ContentDescription = ThemeName();
        var gear = Round(a, PakerIcons.Gear(96, fg), fg); gear.Click += (_, _) => showSettings();
        gear.ContentDescription = W(0);
        foreach (var v in new View[] { lang, theme, gear })
            row.AddView(v, new LinearLayout.LayoutParams(px, px) { LeftMargin = Ui.Dp(a, 8) });
        return row;
    }
}
