using Paker.Security;
using System.Diagnostics;
using System.Globalization;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace PakerMenedzer;

/// <summary>Program z katalogu rodziny Paker (apps.json na stronie jkusa87-art.github.io).</summary>
public sealed class AppEntry
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("nameEn")] public string? NameEn { get; set; }
    /// <summary>Id gry wbudowanej w Menedżera (zakładka „Rozrywka”) – bez instalacji i bez repozytorium.</summary>
    [JsonPropertyName("game")] public string? Game { get; set; }
    /// <summary>Program tylko w przeglądarce (bez instalatora i repozytorium) – w wierszu jest wyłącznie „Otwórz online”.</summary>
    [JsonPropertyName("webOnly")] public bool WebOnly { get; set; }
    /// <summary>Wiersz bez instalowania i aktualizowania (gra wbudowana, program tylko online albo bez instalatora na Windows).</summary>
    /// <summary>Przypięta wersja testowa ze strony (adres i sumy są w kodzie, nie w katalogu). Instalowana tylko po kliknięciu, nigdy zbiorczo.</summary>
    [JsonIgnore] public bool PinnedBeta => !CatalogStore.OldWindows && Id == SecurityWindowsBeta.AppId && WebOnly && !StoreChannel.Active;
    [JsonIgnore] public bool NoInstall => Game != null || (WebOnly && !PinnedBeta) || (Asset.Length == 0 && !Portable && !PinnedBeta);
    /// <summary>Pozycja widoczna na Windows: gra, program w przeglądarce albo instalator na Windows (bez samych aplikacji na Androida).</summary>
    [JsonIgnore] public bool Visible => Game != null || Asset.Length > 0 || Portable || !string.IsNullOrWhiteSpace(Web);
    /// <summary>Nazwa w 14 językach (pl, en, de…); starsze wpisy mają tylko „name” i „nameEn”.</summary>
    [JsonPropertyName("names")] public Dictionary<string, string>? Names { get; set; }
    [JsonIgnore] public string Title => Names is { Count: > 0 } ? Text(Names) : L.Lang == "pl" || NameEn == null ? Name : NameEn;
    [JsonPropertyName("tagline")] public Dictionary<string, string> Tagline { get; set; } = new();
    [JsonPropertyName("description")] public Dictionary<string, string> Description { get; set; } = new();
    [JsonPropertyName("repo")] public string Repo { get; set; } = "";
    /// <summary>Nazwa pliku instalatora w wydaniu; {version} zastępowane numerem wersji (bez „v”).</summary>
    [JsonPropertyName("asset")] public string Asset { get; set; } = "";
    [JsonPropertyName("downloads")] public Dictionary<string, string>? Downloads { get; set; }
    // Portable packages require a code-reviewed identity and executable, not an arbitrary catalogue path.
    [JsonIgnore] public bool Portable => Id == "termo-s0-40"
        && string.Equals(Repo, "jkusa87-art/termo-s0-40", StringComparison.OrdinalIgnoreCase)
        && Asset.Length == 0 && Downloads?.GetValueOrDefault("windows") == "TermoS040-{version}-windows.zip";
    [JsonIgnore] public string DownloadTemplate => Portable ? "TermoS040-{version}-windows.zip" : Asset;
    [JsonIgnore] public string DownloadExtension => Portable ? ".zip" : ".exe";
    [JsonPropertyName("silentArgs")] public string SilentArgs { get; set; } = "/S";
    /// <summary>Nazwa klucza w …\CurrentVersion\Uninstall (HKCU lub HKLM).</summary>
    [JsonPropertyName("uninstallKey")] public string UninstallKey { get; set; } = "";
    [JsonPropertyName("exe")] public string Exe { get; set; } = "";
    /// <summary>„desktopShortcut”: false – program działa w tle (np. Menu Start) i nie dostaje skrótu na pulpicie.</summary>
    [JsonPropertyName("desktopShortcut")] public bool DesktopShortcut { get; set; } = true;
    /// <summary>Dawne nazwy programu – skrót Menedżera pod taką nazwą dostaje nową.</summary>
    [JsonPropertyName("formerNames")] public List<string> FormerNames { get; set; } = new();
    [JsonPropertyName("icon")] public string? Icon { get; set; }
    [JsonPropertyName("animFrames")] public string[]? AnimFrames { get; set; }
    [JsonPropertyName("page")] public string? Page { get; set; }
    /// <summary>Adres wersji w przeglądarce (jeśli program ją ma) – przycisk „Otwórz online”.</summary>
    [JsonPropertyName("web")] public string? Web { get; set; }
    /// <summary>Id kategorii (zakładki) – np. „biuro”, „siec”.</summary>
    [JsonPropertyName("category")] public string? Category { get; set; }
    [JsonPropertyName("section")] public string? Section { get; set; }
    [JsonPropertyName("smartCapabilities")] public string[]? SmartCapabilities { get; set; }
    [JsonPropertyName("smartRequirements")] public Paker.Intelligence.SmartPlatformRequirements? SmartRequirements { get; set; }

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
    /// <summary>Zakładki u góry okna, w tej kolejności. Nowa kategoria = nowa zakładka, bez nowej wersji Menedżera.</summary>
    [JsonPropertyName("categories")] public List<Category> Categories { get; set; } = new();
    [JsonPropertyName("apps")] public List<AppEntry> Apps { get; set; } = new();
    [JsonPropertyName("sections")] public List<Category>? Sections { get; set; }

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

/// <summary>Stan programu na tym komputerze.</summary>
public sealed record Installed(Version? Version, string? ExePath, string? UninstallCmd);

public static class Net
{
    public static readonly HttpClient Http = Create(true);
    private static readonly HttpClient NoRedirect = Create(false);

    private static HttpClient Create(bool redirects)
    {
        var c = new HttpClient(new HttpClientHandler { AllowAutoRedirect = redirects
#if WIN7 // Windows 7 zna TLS 1.2, ale sam go nie wybiera
            , SslProtocols = System.Security.Authentication.SslProtocols.Tls12
#endif
        }) { Timeout = TimeSpan.FromMinutes(10) };
        c.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("PakerMenedzer", App.Version.ToString()));
        return c;
    }

    public static async Task<string> GetCatalogAsync(string url, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true };
        using var response = await NoRedirect.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        return await ReleaseIntegrity.ReadJsonAsync(response, ct);
    }

    public static Version? ParseVersion(string? s) => ReleaseIntegrity.ParseVersion(s);

    /// <summary>Najnowsza wersja z github.com/{repo}/releases/latest (przekierowanie na …/tag/vX.Y.Z) – bez API i bez limitów.</summary>
    public static async Task<(Version? version, string? tag)> LatestAsync(string repo, CancellationToken ct = default)
    {
        try
        {
            if (!ReleaseIntegrity.IsRepo(repo)) return (null, null);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            using var req = new HttpRequestMessage(HttpMethod.Head, $"https://github.com/{repo}/releases/latest");
            req.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true };
            using var resp = await NoRedirect.SendAsync(req, timeout.Token);
            var tag = ReleaseIntegrity.LatestTag(repo, resp.StatusCode, resp.Headers.Location);
            return (ParseVersion(tag), tag);
        }
        catch { return (null, null); }
    }

    public static string AssetUrl(AppEntry a, string tag)
    {
        var name = ReleaseIntegrity.ResolveAsset(a.DownloadTemplate, tag, a.DownloadExtension);
        // zawsze adres konkretnego wydania: …/latest/download/… przekierowuje nawet wtedy, gdy pliku jeszcze nie ma,
        // więc sprawdzenie „czy instalator już jest” dawało fałszywe „tak”, a pobieranie kończyło się błędem 404
        return ReleaseIntegrity.AssetUri(a.Repo, tag, name, a.DownloadExtension).AbsoluteUri;
    }

    /// <summary>Czy plik instalatora jest już dołączony do wydania (wydanie bywa widoczne, zanim build doda plik). Przy błędzie sieci nie uznaje pliku za dostępny.</summary>
    public static async Task<bool> AssetReadyAsync(AppEntry a, string tag, CancellationToken ct = default)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            using var req = new HttpRequestMessage(HttpMethod.Head, AssetUrl(a, tag));
            using var resp = await NoRedirect.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            return ReleaseIntegrity.IsReadyResponse(req.RequestUri!, resp.StatusCode, resp.Headers.Location);
        }
        catch { return false; }
    }

    /// <summary>Pobiera dokładnie wskazany plik i wymaga poprawnego SHA-256 z metadanych wydania.</summary>
    public static async Task<string> DownloadAsync(string repo, string tag, string fileName, IProgress<double>? progress, CancellationToken ct = default, string extension = ".exe")
    {
        if (extension != ".exe" && extension != ".zip") throw new InvalidDataException("Unsupported installer format.");
        ReleaseIntegrity.AssetUri(repo, tag, fileName, extension);
        // Lista sum z wydania to zwykłe pobranie bez limitu. API GitHuba (60 zapytań na godzinę) pytamy tylko wtedy, gdy wydanie jej nie ma.
        var asset = await ReleaseIntegrity.FindBySumsAsync(NoRedirect, repo, tag, fileName, extension, ct) ?? await FromApiAsync(repo, tag, fileName, extension, ct);
        var dir = Path.Combine(App.DataDir, "updates", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, asset.Name);
        try
        {
            await ReleaseIntegrity.DownloadAsync(NoRedirect, asset, path, progress, ct);
            return path;
        }
        catch { TryDeleteDownload(path); throw; }
    }

    private static async Task<ReleaseIntegrity.Asset> FromApiAsync(string repo, string tag, string fileName, string extension, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{repo}/releases/tags/{Uri.EscapeDataString(tag)}");
        req.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var resp = await NoRedirect.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
        if (resp.StatusCode is System.Net.HttpStatusCode.Forbidden or System.Net.HttpStatusCode.TooManyRequests) throw new IOException(L.S("limit"));
        resp.EnsureSuccessStatusCode();
        return ReleaseIntegrity.ReadAsset(await ReleaseIntegrity.ReadJsonAsync(resp, ct), repo, tag, fileName, extension)
            ?? throw new IOException(L.Pick("Brak instalatora w wydaniu.", "Installer missing from release."));
    }

    /// <summary>Pobiera przypiętą wersję testową i zwraca sprawdzony instalator.</summary>
    public static async Task<string> DownloadBetaAsync(IProgress<double>? progress, CancellationToken ct = default)
    {
        var dir = Path.Combine(App.DataDir, "updates", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try { return await SecurityWindowsBeta.DownloadAsync(NoRedirect, dir, progress, ct); }
        catch { try { Directory.Delete(dir, true); } catch { } throw; }
    }

    public static void TryDeleteDownload(string path)
    {
        try { File.Delete(path); Directory.Delete(Path.GetDirectoryName(path)!); } catch { }
    }

}

public static class CatalogStore
{
    public const string Url = DistributionEndpoints.Catalog;
    private static string CacheFile => Path.Combine(App.DataDir, "apps.json");

    /// <summary>Czy ostatnia lista pochodzi prosto ze strony (false = kopia zapisana lub wbudowana).</summary>
    public static bool FromWeb { get; private set; }

    /// <summary>Katalog ze strony; bez sieci – ostatnio pobrany; w ostateczności wbudowany w program.
    /// Lista ze strony jest jedynym źródłem – to samo widzi strona i Menedżer na Androida.</summary>
    public static async Task<Catalog> LoadAsync()
    {
        FromWeb = false;
        foreach (var source in DistributionEndpoints.CatalogSources)
        {
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(12));
                var json = await Net.GetCatalogAsync(source, cts.Token);
                if (Parse(json) is { } parsed && Filter(parsed) is { Apps.Count: > 0 } w)
                {
                    try { ReleaseIntegrity.WriteCache(CacheFile, json); } catch { }
                    FromWeb = true;
                    return w;
                }
            }
            catch { }
        }
        try { if (File.Exists(CacheFile) && Parse(File.ReadAllText(CacheFile)) is { } parsed && Filter(parsed) is { Apps.Count: > 0 } k) return k; } catch { }
        return Filter(Embedded());
    }

    /// <summary>Windows 7–8.1 albo 32-bitowy: programy mają tam osobny plik (downloads → „windows-old”). Bez niego zostaje najwyżej wersja w przeglądarce.</summary>
    public static bool OldWindows => !Environment.Is64BitOperatingSystem || !OperatingSystem.IsWindowsVersionAtLeast(10);

    public static void ForOldWindows(AppEntry a)
    {
        a.Asset = a.Downloads?.GetValueOrDefault("windows-old") ?? "";
        a.Downloads?.Remove("windows"); // paczka ZIP jest tylko 64-bitowa
    }

    private static Catalog Filter(Catalog c)
    {
        if (OldWindows) foreach (var a in c.Apps) ForOldWindows(a);
        // plik programu przypiętej bety pochodzi z kodu, nie z katalogu
        foreach (var a in c.Apps.Where(a => a.PinnedBeta)) a.Exe = SecurityWindowsBeta.Exe;
        c.Apps = c.Apps.Where(a => ReleaseIntegrity.IsId(a.Id)
            && (a.Game == null || ReleaseIntegrity.IsId(a.Game))
            && (string.IsNullOrEmpty(a.Web) || ReleaseIntegrity.IsHttps(a.Web))
            && (string.IsNullOrEmpty(a.Icon) || ReleaseIntegrity.IsHttps(a.Icon))
            && (!StoreChannel.Active || (a.Id != "oko" && a.Game != "oko"))
            && a.Visible
            && (a.NoInstall || a.Portable || a.PinnedBeta || (ReleaseIntegrity.IsRepo(a.Repo)
                && ReleaseIntegrity.IsAssetName(a.Asset.Replace("{version}", "1.0.0"), ".exe")
                && ReleaseIntegrity.IsId(a.UninstallKey)
                && ReleaseIntegrity.IsExeName(a.Exe)
                && a.SilentArgs == "/S"))).ToList();
        return c;
    }

    private static Catalog Embedded()
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("apps.json")!;
        return Parse(new StreamReader(s).ReadToEnd()) ?? new Catalog();
    }

    private static Catalog? Parse(string json) => ReleaseIntegrity.ValidCatalog(json) ? JsonSerializer.Deserialize<Catalog>(json)?.UseSections() : null;
}

public static class Registry2
{
    private const string Uninstall = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\";

    public static Installed? Find(string key)
    {
        // program mógł zostać zainstalowany i „dla użytkownika” (HKCU), i „dla wszystkich” (HKLM),
        // np. po zmianie instalatora – liczy się najnowsza wersja, a nie pierwszy znaleziony wpis
        Installed? best = null;
        foreach (var (hive, view) in new[] {
            (RegistryHive.LocalMachine, RegistryView.Registry64),
            (RegistryHive.LocalMachine, RegistryView.Registry32),
            (RegistryHive.CurrentUser, RegistryView.Default) })
        {
            try
            {
                using var root = RegistryKey.OpenBaseKey(hive, view);
                using var k = root.OpenSubKey(Uninstall + key);
                if (k == null) continue;
                var ver = Net.ParseVersion(k.GetValue("DisplayVersion") as string);
                var loc = k.GetValue("InstallLocation") as string;
                var icon = (k.GetValue("DisplayIcon") as string)?.Split(',')[0].Trim('"');
                var exe = icon != null && icon.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? icon : null;
                var found = new Installed(ver, exe ?? loc, k.GetValue("QuietUninstallString") as string ?? k.GetValue("UninstallString") as string);
                if (best == null || (found.Version != null && (best.Version == null || found.Version > best.Version))) best = found;
            }
            catch { }
        }
        return best;
    }

    private const string SettingsKey = @"Software\Paker\Menedzer";
    public static bool AutoUpdate
    {
        get => Registry.CurrentUser.OpenSubKey(SettingsKey)?.GetValue("AutoUpdate") is not int v || v != 0;
        set { using var k = Registry.CurrentUser.CreateSubKey(SettingsKey); k.SetValue("AutoUpdate", value ? 1 : 0, RegistryValueKind.DWord); }
    }
    // Anonimowy licznik: zgoda („yes”/„no”, brak = nie pytano), dzień pierwszego uruchomienia, policzone okresy
    private static string? Text(string name) => Registry.CurrentUser.OpenSubKey(SettingsKey)?.GetValue(name) as string;
    private static void Text(string name, string? value) { using var k = Registry.CurrentUser.CreateSubKey(SettingsKey); k.SetValue(name, value ?? ""); }
    public static string? CounterChoice { get => Text("CounterChoice"); set => Text("CounterChoice", value); }
    public static string? CounterFirst { get => Text("CounterFirst"); set => Text("CounterFirst", value); }
    public static string? CounterSent { get => Text("CounterSent"); set => Text("CounterSent", value); }
    /// <summary>Motyw: „auto” (jak w systemie), „light” albo „dark”.</summary>
    public static string Theme
    {
        get => Registry.CurrentUser.OpenSubKey(SettingsKey)?.GetValue("Theme") as string ?? "auto";
        set { using var k = Registry.CurrentUser.CreateSubKey(SettingsKey); k.SetValue("Theme", value); }
    }
    /// <summary>Czy w systemie włączono ciemny tryb aplikacji.</summary>
    public static bool SystemDark()
    {
        try { return Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")?.GetValue("AppsUseLightTheme") is int v && v == 0; }
        catch { return false; }
    }
    /// <summary>Język interfejsu: kod (pl, en, de…) albo „auto” = język systemu.</summary>
    public static string Language
    {
        get => Registry.CurrentUser.OpenSubKey(SettingsKey)?.GetValue("Language") as string ?? "auto";
        set { using var k = Registry.CurrentUser.CreateSubKey(SettingsKey); k.SetValue("Language", value); }
    }
    /// <summary>Wydanie, którego instalator nie podniósł numeru wersji – nie instalujemy go w kółko. null = brak.</summary>
    public static string? BadTag(string id) => Registry.CurrentUser.OpenSubKey(SettingsKey)?.GetValue("Bad_" + id) as string;
    public static void SetBadTag(string id, string? tag)
    {
        using var k = Registry.CurrentUser.CreateSubKey(SettingsKey);
        if (tag == null) k.DeleteValue("Bad_" + id, false); else k.SetValue("Bad_" + id, tag);
    }
    /// <summary>Programy, które użytkownik już widział – nowe dostają etykietę „Nowość”.</summary>
    public static HashSet<string> Seen
    {
        get => new((Registry.CurrentUser.OpenSubKey(SettingsKey)?.GetValue("Seen") as string ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries));
        set { using var k = Registry.CurrentUser.CreateSubKey(SettingsKey); k.SetValue("Seen", string.Join(";", value)); }
    }
}

public static class Setup
{
    /// <summary>Uruchamia instalator po cichu i czeka. Instalatory wymagające administratora same poproszą o zgodę (UAC).</summary>
    public static async Task<int> RunAsync(string path, string args)
    {
        if (StoreChannel.Active) throw new InvalidOperationException("Microsoft Store");
        var psi = new ProcessStartInfo(path, args) { UseShellExecute = true };
        // poza wątkiem okna: Windows sprawdza plik i pyta o zgodę, a to potrafi trwać kilka sekund
        using var p = await Task.Run(() => Process.Start(psi)) ?? throw new InvalidOperationException("Process.Start");
        await p.WaitForExitAsync();
        return p.ExitCode;
    }

    /// <summary>Czy program z tej ścieżki działa. Instalator zamyka go po cichu, więc po aktualizacji trzeba go uruchomić z powrotem.</summary>
    public static bool IsRunning(string? exe)
    {
        if (exe == null) return false;
        var all = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe));
        try
        {
            return all.Any(p =>
            {
                try { return string.Equals(p.MainModule?.FileName, exe, StringComparison.OrdinalIgnoreCase); }
                catch { return false; }
            });
        }
        finally { foreach (var p in all) p.Dispose(); }
    }

    /// <summary>Uruchamia program ponownie tak, jak startuje z Windows (zwykle w tle), a gdy tam go nie ma – zwyczajnie.</summary>
    public static void Restart(string exe)
    {
        var args = "";
        foreach (var root in new[] { Microsoft.Win32.RegistryHive.CurrentUser, Microsoft.Win32.RegistryHive.LocalMachine })
        {
            using var hive = Microsoft.Win32.RegistryKey.OpenBaseKey(root, Microsoft.Win32.RegistryView.Registry64);
            using var run = hive.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            foreach (var name in run?.GetValueNames() ?? Array.Empty<string>())
                if (run!.GetValue(name) is string cmd && StartupArgs(cmd, exe) is { } found) { args = found; break; }
            if (args.Length > 0) break;
        }
        Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe)! })?.Dispose();
    }

    /// <summary>Argumenty z polecenia autostartu, gdy dotyczy ono dokładnie tego programu; w innym razie null.</summary>
    public static string? StartupArgs(string command, string exe)
    {
        command = command.Trim();
        foreach (var head in new[] { "\"" + exe + "\"", exe })
            if (command.StartsWith(head, StringComparison.OrdinalIgnoreCase) && (command.Length == head.Length || command[head.Length] == ' '))
                return command[head.Length..].Trim();
        return null;
    }
}

public static class App
{
    public static Version Version { get; } = Net.ParseVersion(
        Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion) ?? new Version(1, 0, 0);
    public const string Repo = "jkusa87-art/Paker-Menedzer";
#if WIN7
    public const string SelfAsset = "Paker-Menedzer-Windows7.exe";
#else
    public const string SelfAsset = "Paker-Menedzer-Windows.exe";
#endif
    public static string DataDir
    {
        get
        {
            var d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Paker", "Menedzer");
            Directory.CreateDirectory(d);
            return d;
        }
    }
}

/// <summary>Gry otwierane w przeglądarce ze strony; gdy strona jest niedostępna – z kopii wbudowanej w program.</summary>
public static class Games
{
    private const string Site = "https://jkusa87-art.github.io/gry/";

    public static async Task StartAsync(string id)
    {
        if (StoreChannel.Active)
        {
            if (ReleaseIntegrity.IsId(id) && id != "oko") StartLocal(id);
            return;
        }
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(4));
            using var req = new HttpRequestMessage(HttpMethod.Head, Site);
            using var resp = await Net.Http.SendAsync(req, cts.Token);
            if (resp.IsSuccessStatusCode)
            {
                Process.Start(new ProcessStartInfo(Site + "#" + id) { UseShellExecute = true });
                return;
            }
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException) { }
        StartLocal(id);
    }

    private static void StartLocal(string id)
    {
        var dir = Path.Combine(App.DataDir, "gry");
        Directory.CreateDirectory(dir);
        var asm = Assembly.GetExecutingAssembly();
        foreach (var res in asm.GetManifestResourceNames().Where(n => n.StartsWith("gry/")))
        {
            using var src = asm.GetManifestResourceStream(res)!;
            using var dst = File.Create(Path.Combine(dir, res[4..]));
            src.CopyTo(dst);
        }
        // przeglądarka otwierana z pliku gubi „#gra” w adresie, stąd mała strona przekierowująca
        var start = Path.Combine(dir, "start-" + id + ".html");
        File.WriteAllText(start, $"<!DOCTYPE html><meta charset=\"utf-8\"><meta http-equiv=\"refresh\" content=\"0;url=index.html#{id}\">");
        Process.Start(new ProcessStartInfo(start) { UseShellExecute = true });
    }

    public static Image? Icon(string id)
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("ikona-gry/" + id);
        if (s == null) return null;
        using var img = Image.FromStream(s);
        return new Bitmap(img);
    }
}

/// <summary>Teksty interfejsu w 14 językach: wybrany w programie, inaczej systemowy, a gdy go nie ma – angielski.</summary>
public static class L
{
    /// <summary>Kody języków w kolejności listy w programie.</summary>
    public static readonly string[] Codes = { "pl", "en", "de", "fr", "es", "it", "pt", "nl", "cs", "sk", "uk", "ru", "tr", "zh" };
    public static readonly Dictionary<string, string> Names = new()
    {
        ["pl"] = "Polski", ["en"] = "English", ["de"] = "Deutsch", ["fr"] = "Français", ["es"] = "Español", ["it"] = "Italiano", ["pt"] = "Português",
        ["nl"] = "Nederlands", ["cs"] = "Čeština", ["sk"] = "Slovenčina", ["uk"] = "Українська", ["ru"] = "Русский", ["tr"] = "Türkçe", ["zh"] = "中文",
    };
    /// <summary>Język wybrany ręcznie (kod) albo „auto”.</summary>
    public static string Setting => Registry2.Language;
    public static string Lang { get; } = Detect(Registry2.Language);

    public static string Detect(string setting)
    {
        if (Array.IndexOf(Codes, setting) >= 0) return setting;
        var sys = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return Array.IndexOf(Codes, sys) >= 0 ? sys : "en";
    }

    /// <summary>Tekst w bieżącym języku: polski, angielski albo tłumaczenie z <see cref="Teksty"/> (gdy brak – angielski).</summary>
    public static string Pick(string pl, string en)
    {
        if (Lang == "pl") return pl;
        if (Lang == "en") return en;
        int i = Array.IndexOf(Teksty.Codes, Lang);
        return i >= 0 && Teksty.More.TryGetValue(pl, out var t) ? t[i] : en;
    }
    private static readonly Dictionary<string, (string pl, string en)> T = new()
    {
        ["title"] = ("Menedżer aplikacji Paker", "Paker App Manager"),
        ["subtitle"] = ("instaluje i aktualizuje programy z rodziny Paker", "installs and updates the Paker family of programs"),
        ["soon"] = ("Wkrótce – tu pojawią się kolejne programy (czyszczenie systemu, skaner Wi‑Fi, skaner IP…).", "Coming soon – more programs will appear here (system cleaner, Wi‑Fi scanner, IP scanner…)."),
        ["install"] = ("Zainstaluj", "Install"),
        ["update"] = ("Aktualizuj", "Update"),
        ["open"] = ("Uruchom", "Open"),
        ["openOnline"] = ("Otwórz online", "Open online"),
        ["uninstall"] = ("Odinstaluj", "Uninstall"),
        ["installAll"] = ("Zainstaluj brakujące", "Install missing"),
        ["updateAll"] = ("Aktualizuj wszystko", "Update all"),
        ["refresh"] = ("Odśwież", "Refresh"),
        ["feedback"] = ("Prześlij uwagi", "Send feedback"),
        ["auto"] = ("Przy uruchomieniu aktualizuj programy automatycznie", "Update programs automatically at start"),
        ["checking"] = ("Sprawdzanie…", "Checking…"),
        ["notInstalled"] = ("Nie zainstalowano · najnowsza {0}", "Not installed · latest {0}"),
        ["notInstalledNoNet"] = ("Nie zainstalowano", "Not installed"),
        ["building"] = ("Wydanie {0} jest w trakcie budowania – spróbuj za kilka minut", "Release {0} is still being built – try again in a few minutes"),
        ["upToDate"] = ("Zainstalowano {0} · aktualna", "Installed {0} · up to date"),
        ["updateAvail"] = ("Zainstalowano {0} · dostępna {1}", "Installed {0} · {1} available"),
        ["installedOnly"] = ("Zainstalowano {0}", "Installed {0}"),
        ["new"] = ("Nowość", "New"),
        ["badVersion"] = ("Zainstalowano {0} · instalator {1} nie zmienił wersji", "Installed {0} · the {1} installer did not change the version"),
        ["badRelease"] = ("{0}: po instalacji wydania {1} nadal jest wersja {2}. Nie będę go pobierać ponownie (Odśwież = spróbuj jeszcze raz).", "{0}: still version {2} after installing release {1}. It will not be downloaded again (Refresh = try again)."),
        ["downloading"] = ("Pobieranie {0}… {1}%", "Downloading {0}… {1}%"),
        ["installing"] = ("Instalowanie {0}…", "Installing {0}…"),
        ["done"] = ("Gotowe.", "Done."),
        ["catalogOffline"] = ("Nie udało się pobrać listy programów ze strony – pokazuję zapisaną kopię. Sprawdź połączenie z jkusa87-art.github.io.", "Could not download the program list – showing a saved copy. Check your connection to jkusa87-art.github.io."),
        ["allUpToDate"] = ("Wszystkie programy są aktualne.", "All programs are up to date."),
        ["failed"] = ("Nie udało się: {0} – {1}", "Failed: {0} – {1}"),
        ["cancelledUac"] = ("anulowano zgodę administratora", "administrator permission was cancelled"),
        ["offline"] = ("Brak połączenia z GitHubem – nie można sprawdzić nowych wersji.", "No connection to GitHub – cannot check for new versions."),
        ["limit"] = ("GitHub chwilowo ogranicza pobieranie – spróbuj ponownie za godzinę", "GitHub is limiting downloads for now – try again in an hour"),
        ["selfUpdate"] = ("Aktualizowanie Menedżera do wersji {0}…", "Updating the Manager to version {0}…"),
        ["confirmUninstall"] = ("Odinstalować {0}?", "Uninstall {0}?"),
        ["website"] = ("Strona programów", "Programs website"),
        ["version"] = ("wersja {0}", "version {0}"),
        ["busy"] = ("Poczekaj, aż skończy się bieżąca instalacja.", "Please wait until the current installation finishes."),
        ["catAll"] = ("Wszystkie", "All"),
        ["play"] = ("Graj", "Play"),
        ["webOnlyStatus"] = ("Działa w przeglądarce · bez instalacji", "Runs in the browser · no installation"),
        ["betaReady"] = ("Wersja testowa {0} · nie zainstalowano", "Test version {0} · not installed"),
        ["betaInstalled"] = ("Zainstalowano wersję testową {0}", "Test version {0} installed"),
        ["betaConfirm"] = ("To wersja testowa bez podpisu cyfrowego. Zostaw włączony swój antywirus. Zainstalować {0}?", "This is a test version without a digital signature. Keep your antivirus on. Install {0}?"),
        ["gameStatus"] = ("Gra w przeglądarce · bez instalacji", "Plays in the browser · no installation"),
        ["cannotOpen"] = ("Nie znaleziono programu {0} na dysku.", "Could not find {0} on disk."),
        ["language"] = ("Język", "Language"),
        ["langAuto"] = ("Język systemu", "System language"),
    };
    public static string S(string key, params object[] a)
    {
        var (pl, en) = T.TryGetValue(key, out var v) ? v : (key, key);
        var s = Pick(pl, en);
        return a.Length == 0 ? s : string.Format(s, a);
    }
}
