using System.Collections.Concurrent;
using System.Text.Json;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Paker.Desktop;

namespace PakerMenedzer.Droid;

/// <summary>Aplikacje zainstalowane w telefonie: lista z kategoriami, ikony i uruchamianie.</summary>
internal static class PulpitTelefon
{
    public sealed record App(string Component, string Label, string Category);
    private static readonly ConcurrentDictionary<string, Bitmap> Icons = new();

    public static bool Tv(Context c) => c.PackageManager!.HasSystemFeature("android.software.leanback");

#pragma warning disable CA1422, CS0618
    private static IList<ResolveInfo> Query(Context c, string category) { using var i = new Intent(Intent.ActionMain); i.AddCategory(category); return c.PackageManager!.QueryIntentActivities(i, 0) ?? new List<ResolveInfo>(); }

    /// <summary>Wszystko, co ma ikonę w menu telefonu, bez programów Paker (skip) – te są na liście osobno.</summary>
    public static List<App> All(Context c, ISet<string> skip)
    {
        var roles = new Dictionary<string, string>();
        foreach (var (role, to) in new[] { ("MESSAGING", "rozmowy"), ("EMAIL", "rozmowy"), ("CONTACTS", "rozmowy"), ("MAPS", "mapy"), ("MUSIC", "multimedia"), ("GALLERY", "multimedia"), ("BROWSER", "siec"), ("CALCULATOR", "narzedzia"), ("FILES", "pliki"), ("CALENDAR", "biuro") })
            foreach (var r in Query(c, "android.intent.category.APP_" + role)) if (r.ActivityInfo?.PackageName is { } p) roles.TryAdd(p, to);
        var result = new List<App>(); var seen = new HashSet<string>(); bool tv = Tv(c);
        foreach (var category in tv ? new[] { "android.intent.category.LEANBACK_LAUNCHER", Intent.CategoryLauncher } : new[] { Intent.CategoryLauncher })
            foreach (var r in Query(c, category))
            {
                if (r.ActivityInfo is not { PackageName: { } package, Name: { } name } a || package == c.PackageName || skip.Contains(package) || !seen.Add(tv ? package : package + "/" + name)) continue;
                var label = r.LoadLabel(c.PackageManager!)?.ToString()?.Trim(); if (string.IsNullOrEmpty(label)) label = package;
                int kind = a.ApplicationInfo is { } info ? (int)info.Category : -1; bool system = a.ApplicationInfo is { } own && (own.Flags & ApplicationInfoFlags.System) != 0;
                result.Add(new App(package + "/" + name, label, roles.GetValueOrDefault(package) ?? kind switch { 0 => "rozrywka", 1 or 2 or 3 => "multimedia", 4 => "rozmowy", 5 => "wiadomosci", 6 => "mapy", 7 => "biuro", 8 => "narzedzia", _ => system ? "narzedzia" : "inne" }));
            }
        return result.OrderBy(a => a.Label, StringComparer.CurrentCultureIgnoreCase).ToList();
    }
#pragma warning restore CA1422, CS0618

    /// <summary>Null = tej aplikacji już tu nie ma.</summary>
    public static Bitmap? Icon(Context c, string component, int size)
    {
        var key = component + "@" + size; if (Icons.TryGetValue(key, out var old)) return old;
        try
        {
            if (ComponentName.UnflattenFromString(component) is not { } name || c.PackageManager!.GetActivityIcon(name) is not { } d) return null;
            var b = Bitmap.CreateBitmap(size, size, Bitmap.Config.Argb8888!)!; using var canvas = new Canvas(b); d.SetBounds(0, 0, size, size); d.Draw(canvas); return Icons[key] = b;
        }
        catch (Java.Lang.Exception) { return null; }
    }

    public static bool Launch(Context c, string component)
    {
        try
        {
            if (ComponentName.UnflattenFromString(component) is not { } name) return false;
            var i = new Intent(Intent.ActionMain); i.AddCategory(Intent.CategoryLauncher); i.SetComponent(name); i.AddFlags(ActivityFlags.NewTask | ActivityFlags.ResetTaskIfNeeded); c.StartActivity(i); return true;
        }
        catch (Java.Lang.Exception e) when (e is ActivityNotFoundException or Java.Lang.SecurityException) { return false; }
    }
}

/// <summary>Własna kolejność ikon, osobno w każdym folderze. Bez niej: najpierw foldery, potem alfabetycznie.</summary>
internal static class PulpitKolejnosc
{
    private static ISharedPreferences Prefs => Android.App.Application.Context.GetSharedPreferences("pulpit", FileCreationMode.Private)!;
    private static readonly object Prefs0 = new(); private static Dictionary<string, List<string>>? all;
    private static Dictionary<string, List<string>> All { get { if (all != null) return all; try { all = JsonSerializer.Deserialize<Dictionary<string, List<string>>>(Prefs.GetString("kolejnosc", "{}") ?? "{}"); } catch (JsonException) { } return all ??= new(); } }
    private static void Save() => Prefs.Edit()!.PutString("kolejnosc", JsonSerializer.Serialize(All))!.Apply();

    public static List<T> Sort<T>(string folder, IEnumerable<T> items, Func<T, string> name)
    {
        List<string>? order; lock (Prefs0) order = All.GetValueOrDefault(folder)?.ToList(); // widżet czyta w innym wątku
        if (order is not { Count: > 0 }) return items.ToList();
        var at = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase); foreach (var n in order) at.TryAdd(n, at.Count);
        return items.OrderBy(i => at.GetValueOrDefault(name(i), int.MaxValue)).ToList(); // nowe ikony na końcu
    }
    public static void Set(string folder, List<string>? names) { lock (Prefs0) { if (names == null) All.Remove(folder); else All[folder] = names; Save(); } }
    /// <summary>Cały układ jako tekst, do zapisania i przywrócenia.</summary>
    public static string Export() { lock (Prefs0) return JsonSerializer.Serialize(All); }
    public static void Import(string text) { lock (Prefs0) { try { all = JsonSerializer.Deserialize<Dictionary<string, List<string>>>(text) ?? new(); Save(); } catch (JsonException) { } } }

    public static void Rename(string folder, string from, string to)
    {
        lock (Prefs0) if (All.TryGetValue(folder, out var order) && order.FindIndex(n => n.Equals(from, StringComparison.OrdinalIgnoreCase)) is >= 0 and var i) { order[i] = to; Save(); }
    }
}
