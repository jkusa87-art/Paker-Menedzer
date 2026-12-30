using Android.App;
using Android.Content;
using Android.OS;
using Android.Views;

namespace PakerMenedzer.Droid;

/// <summary>Rodzaj urządzenia: telefon i tablet widzą wszystkie programy, telewizor i radio samochodowe krótką listę z katalogu (pole „devices”).</summary>
internal static class Urzadzenie
{
    public const string Phone = "phone", Tv = "tv", Car = "car";
    public static readonly string[] All = { Phone, Tv, Car };

    private static ISharedPreferences Prefs => Application.Context.GetSharedPreferences("settings", FileCreationMode.Private)!;
    /// <summary>Wybór z ustawień: "auto" albo jeden z <see cref="All"/>.</summary>
    public static string Setting
    {
        get => Prefs.GetString("device", "auto") is { } s && Array.IndexOf(All, s) >= 0 ? s : "auto";
        set => Prefs.Edit()!.PutString("device", value)!.Apply();
    }
    /// <summary>Czy padło już pytanie „Co to za urządzenie?”.</summary>
    public static bool Asked { get => Prefs.GetBoolean("deviceAsked", false); set => Prefs.Edit()!.PutBoolean("deviceAsked", value)!.Apply(); }

    public static string Current(Context c) => Setting is var s && s != "auto" ? s : Detect(c).Kind;

    public static string Name(string kind) => kind switch
    {
        Tv => L.Pick("Telewizor", "TV"),
        Car => L.Pick("Radio samochodowe", "Car radio"),
        _ => L.Pick("Telefon lub tablet", "Phone or tablet"),
    };

    /// <summary>Sure = false: radia i tanie przystawki udają zwykły tablet, więc wtedy pytamy właściciela.</summary>
    public static (string Kind, bool Sure) Detect(Context c)
    {
        var p = c.PackageManager!;
        bool Has(string f) => p.HasSystemFeature(f);
        var mode = (c.GetSystemService(Context.UiModeService) as UiModeManager)?.CurrentModeType;
        if (mode == Android.Content.Res.UiMode.TypeTelevision || Has("android.software.leanback") || Has("android.hardware.type.television") || Has("com.google.android.tv") || Has("amazon.hardware.fire_tv")) return (Tv, true);
        if (Has("android.hardware.type.automotive")) return (Car, true);
        if (Has("org.chromium.arc") || Has("org.chromium.arc.device_management")) return (Phone, true); // Chromebook
        if (!Has("android.hardware.touchscreen")) return (Tv, false);
        // telefon i tablet mają baterię i czujnik ruchu; radio i przystawka do radia zwykle nie
        var battery = true;
        try
        {
            using var filter = new IntentFilter(Intent.ActionBatteryChanged);
            battery = c.RegisterReceiver(null, filter)?.GetBooleanExtra(BatteryManager.ExtraPresent, true) ?? true;
        }
        catch { }
        if (battery && Has("android.hardware.sensor.accelerometer")) return (Phone, true);
        return (Car, false);
    }
}
