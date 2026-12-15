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
    [JsonPropertyName("repo")] public string Repo { get; set; } = "";
    [JsonPropertyName("icon")] public string? Icon { get; set; }
    [JsonPropertyName("page")] public string? Page { get; set; }
    [JsonPropertyName("web")] public string? Web { get; set; }
    [JsonPropertyName("category")] public string? Category { get; set; }
    [JsonPropertyName("android")] public AndroidInfo? Android { get; set; }

    [JsonIgnore] public string Title => L.Lang == "pl" || NameEn == null ? Name : NameEn;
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
}

public static class CatalogStore
{
    public const string Url = "https://jkusa87-art.github.io/apps.json";

    /// <summary>Czy lista pochodzi prosto ze strony (false = zapisana kopia albo wbudowana).</summary>
    public static bool FromWeb { get; private set; }

    /// <summary>Lista ze strony; bez sieci – ostatnio pobrana; w ostateczności wbudowana. Dane o wersjach na Androida
    /// („android”) oraz gry brakujące na stronie są dopełniane z listy wbudowanej, więc działają bez zmiany strony.</summary>
    public static async Task<Catalog> LoadAsync(Context ctx)
    {
        var embedded = Embedded(ctx);
        Catalog? c = null;
        var cache = Path.Combine(ctx.FilesDir!.AbsolutePath, "apps.json");
        FromWeb = false;
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(12));
            var json = await Net.Http.GetStringAsync(Url + "?t=" + DateTime.UtcNow.Ticks, cts.Token);
            c = Parse(json);
            if (c is { Apps.Count: > 0 })
            {
                FromWeb = true;
                try { File.WriteAllText(cache, json); } catch { }
            }
            else c = null;
        }
        catch { }
        if (c == null)
        {
            try { if (File.Exists(cache) && Parse(File.ReadAllText(cache)) is { Apps.Count: > 0 } k) c = k; } catch { }
        }
        if (c == null) return Filter(Known(embedded));

        foreach (var cat in embedded.Categories)
            if (!c.Categories.Any(x => x.Id == cat.Id)) c.Categories.Add(cat);
        foreach (var e in embedded.Apps)
        {
            var have = c.Apps.FirstOrDefault(x => x.Id == e.Id);
            if (have == null) { c.Apps.Add(e); continue; }
            have.Android ??= e.Android;
            if (string.IsNullOrEmpty(have.Web)) have.Web = e.Web;
        }
        return Filter(Known(c));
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
        c.Apps = c.Apps.Where(a => a.Visible).ToList();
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

    private static Catalog? Parse(string json) => JsonSerializer.Deserialize<Catalog>(json);
}

/// <summary>Teksty interfejsu (PL/EN wg języka systemu).</summary>
public static class L
{
    public static string Lang { get; } = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pl" ? "pl" : "en";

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
        ["upToDate"] = ("Zainstalowano {0} · aktualna", "Installed {0} · up to date"),
        ["updateAvail"] = ("Zainstalowano {0} · dostępna {1}", "Installed {0} · {1} available"),
        ["installedOnly"] = ("Zainstalowano {0}", "Installed {0}"),
        ["webOnly"] = ("Działa w przeglądarce · bez instalacji", "Runs in the browser · no installation"),
        ["game"] = ("Gra · działa bez internetu", "Game · works offline"),
        ["androidAndWeb"] = ("Także w przeglądarce", "Also in the browser"),
        ["downloading"] = ("Pobieranie {0}", "Downloading {0}"),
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
    };

    public static string S(string key, params object[] a)
    {
        var (pl, en) = T.TryGetValue(key, out var v) ? v : (key, key);
        var s = Lang == "pl" ? pl : en;
        return a.Length == 0 ? s : string.Format(s, a);
    }
}
