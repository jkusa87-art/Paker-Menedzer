using Paker.Security;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Android.Content;

namespace PakerMenedzer.Droid;

/// <summary>Wersja programu na Androida (apk w wydaniu na GitHubie).</summary>
public sealed class AndroidInfo
{
    /// <summary>Identyfikator pakietu zainstalowanej aplikacji, np. io.github.jkusa87art.paker.</summary>
    [JsonPropertyName("package")] public string Package { get; set; } = "";
    /// <summary>Repozytorium z wydaniami; gdy puste – bierze „repo” programu.</summary>
    [JsonPropertyName("repo")] public string? Repo { get; set; }
    /// <summary>Nazwa pliku .apk w wydaniu; gdy pusta – pierwszy plik .apk.</summary>
    [JsonPropertyName("asset")] public string? Asset { get; set; }
}

/// <summary>Pozycja katalogu (apps.json na stronie jkusa87-art.github.io) – ta sama lista co w Menedżerze na Windows.</summary>
public sealed class AppEntry
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("nameEn")] public string? NameEn { get; set; }
    [JsonPropertyName("game")] public string? Game { get; set; }
    [JsonPropertyName("webOnly")] public bool WebOnly { get; set; }
    [JsonPropertyName("tagline")] public Dictionary<string, string> Tagline { get; set; } = new();
    [JsonPropertyName("description")] public Dictionary<string, string> Description { get; set; } = new();
    /// <summary>Słowa, po których ludzie szukają programu (co można nim zrobić); nie są nigdzie pokazywane.</summary>
    [JsonPropertyName("keywords")] public Dictionary<string, string>? Keywords { get; set; }
    [JsonIgnore] public Paker.CatalogFilter.Card SearchCard => new(Title, Keywords == null ? "" : string.Join(' ', Keywords.Values), Text(Tagline) + " " + Text(Description));
    [JsonPropertyName("repo")] public string Repo { get; set; } = "";
    [JsonPropertyName("icon")] public string? Icon { get; set; }
    [JsonPropertyName("animFrames")] public string[]? AnimFrames { get; set; }
    [JsonPropertyName("motion")] public Paker.Security.IconMotion? Motion { get; set; }
    [JsonPropertyName("page")] public string? Page { get; set; }
    [JsonPropertyName("web")] public string? Web { get; set; }
    [JsonPropertyName("category")] public string? Category { get; set; }
    [JsonPropertyName("section")] public string? Section { get; set; }
    /// <summary>Barwa kafla (0–359), ta sama co na stronie.</summary>
    [JsonPropertyName("hue")] public int? Hue { get; set; }
    [JsonPropertyName("smartCapabilities")] public string[]? SmartCapabilities { get; set; }
    [JsonPropertyName("smartRequirements")] public Paker.Intelligence.SmartPlatformRequirements? SmartRequirements { get; set; }
    [JsonPropertyName("android")] public AndroidInfo? Android { get; set; }

    /// <summary>Nazwa w 14 językach (pl, en, de…); starsze wpisy mają tylko „name” i „nameEn”.</summary>
    [JsonPropertyName("names")] public Dictionary<string, string>? Names { get; set; }
    [JsonIgnore] public string Title => Names is { Count: > 0 } ? Text(Names) : L.Lang == "pl" || NameEn == null ? Name : NameEn;
    [JsonIgnore] public string ReleaseRepo => Android?.Repo is { Length: > 0 } r ? r : Repo;
    /// <summary>Pozycja widoczna na Androidzie: gra, program w przeglądarce albo aplikacja na Androida.</summary>
    [JsonIgnore] public bool Visible => Game != null || WebOnly || Android != null || !string.IsNullOrEmpty(Web);

    public string Text(Dictionary<string, string> d) =>
        d.TryGetValue(L.Lang, out var s) ? s : d.TryGetValue("en", out s) ? s : d.Values.FirstOrDefault() ?? "";
}

public sealed class Category
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("name")] public Dictionary<string, string> Name { get; set; } = new();
}

public sealed class Catalog
{
    [JsonPropertyName("format")] public int Format { get; set; }
    [JsonPropertyName("categories")] public List<Category> Categories { get; set; } = new();
    [JsonPropertyName("apps")] public List<AppEntry> Apps { get; set; } = new();
    [JsonPropertyName("sections")] public List<Category>? Sections { get; set; }
    /// <summary>Krótkie listy programów w kolejności: "tv" i "car". "notPhone": programy, których na telefonie nie proponujemy.</summary>
    [JsonPropertyName("devices")] public Dictionary<string, string[]>? Devices { get; set; }

    // New detail groups are optional; fall back atomically to the legacy categories.
    public Catalog UseSections()
    {
        if (Sections is not { Count: > 0 and <= 100 } sections || sections.Any(c => c == null || !ReleaseIntegrity.IsId(c.Id) || c.Name == null || !c.Name.TryGetValue("en", out var en) || string.IsNullOrWhiteSpace(en))) return this;
        var ids = sections.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
        if (ids.Count != sections.Count || Apps.Any(a => a.Section == null || !ids.Contains(a.Section))) return this;
        Categories = sections;
        foreach (var a in Apps) a.Category = a.Section;
        return this;
    }
}

public static class CatalogStore
{
    public const string Url = DistributionEndpoints.Catalog;

    /// <summary>Czy lista pochodzi prosto ze strony (false = zapisana kopia albo wbudowana).</summary>
    public static bool FromWeb { get; private set; }

    /// <summary>Lista ze strony; bez sieci – ostatnio pobrana; w ostateczności wbudowana. Lista ze strony jest jedynym
    /// źródłem – to samo widzi strona i Menedżer na Windows.</summary>
    public static async Task<Catalog> LoadAsync(Context ctx)
    {
        var cache = Path.Combine(ctx.FilesDir!.AbsolutePath, "apps.json");
        FromWeb = false;
        foreach (var source in DistributionEndpoints.CatalogSources)
        {
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(12));
                var json = await Net.GetCatalogAsync(source, cts.Token);
                if (Parse(json) is { } parsed && Filter(Known(parsed)) is { Apps.Count: > 0 } w)
                {
                    FromWeb = true;
                    try { ReleaseIntegrity.WriteCache(cache, json); } catch { }
                    return w;
                }
            }
            catch { }
        }
        try { if (File.Exists(cache) && Parse(File.ReadAllText(cache)) is { } parsed && Filter(Known(parsed)) is { Apps.Count: > 0 } k) return k; } catch { }
        return Filter(Known(Embedded(ctx)));
    }

    /// <summary>Ostatnio pobrana lista bez łączenia się z siecią – dla widżetu.</summary>
    public static Catalog Saved(Context ctx)
    {
        try { var cache = Path.Combine(ctx.FilesDir!.AbsolutePath, "apps.json"); if (File.Exists(cache) && Parse(File.ReadAllText(cache)) is { } c && Filter(Known(c)) is { Apps.Count: > 0 } k) return k; } catch { }
        return Filter(Known(Embedded(ctx)));
    }

    /// <summary>Pakiety aplikacji na Androida – zapasowo w kodzie, żeby lista (apps.json) po edycji nie zgubiła przycisku „Zainstaluj”.</summary>
    private static readonly Dictionary<string, string> KnownPackages = new()
    {
        ["paker"] = "io.github.jkusa87art.paker",
        ["pdf-reader"] = "io.github.jkusa87art.pakerreader",
        ["pdf-editor"] = "io.github.jkusa87art.pakereditor",
        ["office"] = "io.github.jkusa87art.office",
        ["hardcheck"] = "io.github.jkusa87art.hardcheck",
        ["wifi-scanner"] = "io.github.jkusa87art.wifiscanner",
        ["qr"] = "io.github.jkusa87art.qr",
        ["battery-info"] = "pl.paker.batteryinfo",
    };

    private static Catalog Known(Catalog c)
    {
        foreach (var a in c.Apps)
            if (a.Android == null && KnownPackages.TryGetValue(a.Id, out var p)) a.Android = new AndroidInfo { Package = p };
        return c;
    }

    private static Catalog Filter(Catalog c)
    {
        c.Apps = c.Apps.Where(a => ReleaseIntegrity.IsId(a.Id)
            && (a.Game == null || ReleaseIntegrity.IsId(a.Game))
            && (string.IsNullOrEmpty(a.Web) || ReleaseIntegrity.IsHttps(a.Web))
            && (string.IsNullOrEmpty(a.Icon) || ReleaseIntegrity.IsHttps(a.Icon))
            && a.Visible
            && (a.Android == null || (ReleaseIntegrity.IsRepo(a.ReleaseRepo)
                && ReleaseIntegrity.IsAndroidPackage(a.ReleaseRepo, a.Android.Package)
                && (string.IsNullOrEmpty(a.Android.Asset) || ReleaseIntegrity.IsAssetTemplate(a.Android.Asset, ".apk"))))).ToList();
        return c;
    }

    private static Catalog Embedded(Context ctx)
    {
        try
        {
            using var s = ctx.Assets!.Open("apps.json");
            using var r = new StreamReader(s);
            return Parse(r.ReadToEnd()) ?? new Catalog();
        }
        catch { return new Catalog(); }
    }

    private static Catalog? Parse(string json) => ReleaseIntegrity.ValidCatalog(json) ? JsonSerializer.Deserialize<Catalog>(json)?.UseSections() : null;
}

/// <summary>Teksty interfejsu (PL/EN wg języka systemu).</summary>
/// <summary>Teksty interfejsu w 14 językach: wybrany w programie, inaczej systemowy, a gdy go nie ma – angielski.</summary>
public static class L
{
    public static readonly string[] Codes = { "pl", "en", "de", "fr", "es", "it", "pt", "nl", "cs", "sk", "uk", "ru", "tr", "zh" };
    public static readonly Dictionary<string, string> Names = new()
    {
        ["pl"] = "Polski", ["en"] = "English", ["de"] = "Deutsch", ["fr"] = "Français", ["es"] = "Español", ["it"] = "Italiano", ["pt"] = "Português",
        ["nl"] = "Nederlands", ["cs"] = "Čeština", ["sk"] = "Slovenčina", ["uk"] = "Українська", ["ru"] = "Русский", ["tr"] = "Türkçe", ["zh"] = "中文",
    };
    private static ISharedPreferences Prefs => Android.App.Application.Context.GetSharedPreferences("settings", FileCreationMode.Private)!;
    /// <summary>Język wybrany ręcznie (kod) albo „auto”.</summary>
    public static string Setting
    {
        get => Prefs.GetString("lang", "auto") ?? "auto";
        set { Prefs.Edit()!.PutString("lang", value)!.Apply(); Lang = Detect(value); }
    }
    public static string Lang { get; private set; } = Detect(Setting);

    public static string Detect(string setting)
    {
        if (Array.IndexOf(Codes, setting) >= 0) return setting;
        var sys = Java.Util.Locale.Default.Language ?? "";
        return Array.IndexOf(Codes, sys) >= 0 ? sys : "en";
    }

    /// <summary>Tekst w bieżącym języku: polski, angielski albo tłumaczenie z <see cref="Teksty"/> (gdy brak – angielski).</summary>
    public static string Pick(string pl, string en)
    {
        if (Lang == "pl") return pl;
        if (Lang == "en") return en;
        int i = Array.IndexOf(Teksty.Codes, Lang);
        return i >= 0 && (Teksty.More.TryGetValue(pl, out var t) || global::PakerMenedzer.Teksty.More.TryGetValue(pl, out t)) ? t[i] : en;
    }

    private static readonly Dictionary<string, (string pl, string en)> T = new()
    {
        ["title"] = ("Menedżer aplikacji Paker", "Paker App Manager"),
        ["subtitle"] = ("aplikacje na Androida, programy w przeglądarce i gry", "Android apps, browser programs and games"),
        ["install"] = ("Zainstaluj", "Install"),
        ["update"] = ("Aktualizuj", "Update"),
        ["open"] = ("Uruchom", "Open"),
        ["online"] = ("Otwórz online", "Open online"),
        ["uninstall"] = ("Usuń", "Remove"),
        ["play"] = ("Graj", "Play"),
        ["pin"] = ("Na ekran główny", "Add to home"),
        ["updateAll"] = ("Aktualizuj wszystko", "Update all"),
        ["updateAllN"] = ("Aktualizuj wszystko ({0})", "Update all ({0})"),
        ["refresh"] = ("Odśwież", "Refresh"),
        ["feedback"] = ("Prześlij uwagi", "Send feedback"),
        ["website"] = ("Strona programów", "Programs website"),
        ["checkSelf"] = ("Sprawdź aktualizację Menedżera", "Check for Manager update"),
        ["about"] = ("Wersja {0}", "Version {0}"),
        ["checkSelfShort"] = ("Aktualizacja", "Update"),
        ["checking"] = ("Sprawdzanie…", "Checking…"),
        ["notInstalled"] = ("Nie zainstalowano · najnowsza {0}", "Not installed · latest {0}"),
        ["notInstalledNoNet"] = ("Nie zainstalowano", "Not installed"),
        ["noApk"] = ("Brak pliku .apk w najnowszym wydaniu", "No .apk in the latest release"),
        ["noApkYet"] = ("Nowa wersja jest jeszcze budowana – plik .apk pojawi się za kilka minut. Spróbuj ponownie później.", "The new version is still being built – the .apk will appear in a few minutes. Please try again later."),
        ["building"] = ("Wydanie {0} jest w trakcie budowania – spróbuj za kilka minut", "Release {0} is still being built – try again in a few minutes"),
        ["upToDate"] = ("Zainstalowano {0} · aktualna", "Installed {0} · up to date"),
        ["updateOld"] = ("Zainstalowano starą wersję · dostępna {0}", "Old version installed · {0} available"),
        ["updateAvail"] = ("Zainstalowano {0} · dostępna {1}", "Installed {0} · {1} available"),
        ["installedOnly"] = ("Zainstalowano {0}", "Installed {0}"),
        ["webOnly"] = ("Działa w przeglądarce · bez instalacji", "Runs in the browser · no installation"),
        ["game"] = ("Gra · działa bez internetu", "Game · works offline"),
        ["androidAndWeb"] = ("Także w przeglądarce", "Also in the browser"),
        ["downloading"] = ("Pobieranie {0}", "Downloading {0}"),
        ["installing"] = ("Instalowanie {0}…", "Installing {0}…"),
        ["installingN"] = ("Instalowanie {0}… ({1}/{2})", "Installing {0}… ({1}/{2})"),
        ["cancel"] = ("Anuluj", "Cancel"),
        ["later"] = ("Później", "Later"),
        ["ok"] = ("OK", "OK"),
        ["permTitle"] = ("Jedno pozwolenie", "One permission"),
        ["permText"] = ("Za chwilę otworzą się ustawienia. Włącz „Zezwalaj z tego źródła” dla Menedżera Paker, wróć i kliknij ponownie.", "Settings will open now. Turn on “Allow from this source” for Paker Manager, come back and tap again."),
        ["failed"] = ("Nie udało się: {0}", "Failed: {0}"),
        ["noNet"] = ("Brak połączenia z GitHubem – nie można sprawdzić nowych wersji.", "No connection to GitHub – cannot check for new versions."),
        ["offlineList"] = ("Lista programów pochodzi z zapisanej kopii (brak połączenia ze stroną).", "The program list comes from a saved copy (no connection to the website)."),
        ["allUpToDate"] = ("Wszystkie aplikacje są aktualne.", "All apps are up to date."),
        ["confirmUninstall"] = ("Odinstalować {0}?", "Uninstall {0}?"),
        ["selfTitle"] = ("Nowa wersja Menedżera: {0}", "New Manager version: {0}"),
        ["selfText"] = ("Masz wersję {0}. Zaktualizować teraz?", "You have version {0}. Update now?"),
        ["selfLatest"] = ("Masz najnowszą wersję Menedżera ({0}).", "You have the latest Manager version ({0})."),
        ["pinned"] = ("Dodaję skrót na ekran główny…", "Adding a home screen shortcut…"),
        ["pinUnsupported"] = ("Ten ekran główny nie obsługuje skrótów.", "This launcher does not support shortcuts."),
        ["fbTitle"] = ("Prześlij uwagi", "Send feedback"),
        ["fbKind"] = ("[Uwagi] Menedżer Paker (Android)", "[Feedback] Paker Manager (Android)"),
        ["fbBody"] = ("Napisz tutaj, co się dzieje lub co poprawić:", "Describe here what happens or what to improve:"),
        ["fbMail"] = ("Wyślij e-mailem (Gmail)", "Send by e-mail (Gmail)"),
        ["fbGitHub"] = ("Zgłoś na GitHubie", "Report on GitHub"),
        ["fbNoApp"] = ("Brak aplikacji do wysłania wiadomości.", "No app to send the message."),
        ["noGame"] = ("Nie znaleziono gry.", "Game not found."),
        ["language"] = ("Język", "Language"),
        ["langAuto"] = ("Język systemu", "System language"),
        ["device"] = ("Typ urządzenia", "Device type"),
        ["deviceAuto"] = ("Wykryj sam ({0})", "Detect automatically ({0})"),
        ["deviceAsk"] = ("Co to za urządzenie?", "What device is this?"),
        ["deviceHint"] = ("Na telewizorze i w radiu samochodowym pokazujemy krótszą listę programów. Zmienisz to w każdej chwili w ustawieniach.", "On a TV and a car radio we show a shorter list of apps. You can change this in the settings at any time."),
        ["showAll"] = ("Pokaż wszystkie programy", "Show all apps"),
        ["showShort"] = ("Pokaż krótką listę", "Show the short list"),
    };

    public static string S(string key, params object[] a)
    {
        var (pl, en) = T.TryGetValue(key, out var v) ? v : (key, key);
        var s = Pick(pl, en);
        return a.Length == 0 ? s : string.Format(s, a);
    }
}
