using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Paker.Security;

namespace Paker.Menedzer.Linux;

internal sealed record Section(string Id, Dictionary<string, string> Name);

internal sealed record AppEntry(string Id, string Section, Dictionary<string, string> Names, Dictionary<string, string> Tagline,
    string Search, string Keywords, string Icon, int Hue, string? Repo, string? Asset, string? Web)
{
    public bool Game => Asset == null;
    public CatalogFilter.Card SearchCard => new(Title, Keywords, Search);
    public string Title => Pick(Names);
    public static string Pick(Dictionary<string, string> d) => d.TryGetValue(L.Language, out var s) && s.Length > 0 ? s : d.GetValueOrDefault("en") ?? d.Values.FirstOrDefault() ?? "";
}

/// <summary>Foldery i ustawienia (zwykłe miejsca Linuxa, z poszanowaniem XDG_*).</summary>
internal static class Store
{
    private static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    private static string Xdg(string name, string fallback) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } v && Path.IsPathRooted(v) ? v : Path.Combine(Home, fallback);
    public static string Data => Path.Combine(Xdg("XDG_DATA_HOME", ".local/share"), "paker");
    public static string Programs => Path.Combine(Data, "programy");
    public static string Menu => Path.Combine(Xdg("XDG_DATA_HOME", ".local/share"), "applications");
    public static string Cache => Path.Combine(Xdg("XDG_CACHE_HOME", ".cache"), "paker-menedzer");
    private static string Config => Path.Combine(Xdg("XDG_CONFIG_HOME", ".config"), "paker-menedzer.json");

    private static JsonObject? _settings;
    private static JsonObject Settings => _settings ??= Read(Config);
    private static JsonObject Read(string path) { try { return JsonNode.Parse(File.ReadAllText(path)) as JsonObject ?? new(); } catch { return new(); } }
    public static string Get(string key) => Settings[key]?.GetValue<string>() ?? "";
    public static void Set(string key, string value)
    {
        Settings[key] = value;
        try { Directory.CreateDirectory(Path.GetDirectoryName(Config)!); ReleaseIntegrity.WriteCache(Config, Settings.ToJsonString()); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}

/// <summary>Lista programów (apps.json) i najnowsze wydania (versions.json) z pakersoft.com – to samo źródło, co strona i pozostałe Menedżery.</summary>
internal sealed class Catalog
{
    public List<Section> Sections { get; } = new();
    public List<AppEntry> Apps { get; } = new();
    public Dictionary<string, (string Version, string Url)> Latest { get; } = new();
    public bool Online { get; private set; }

    private static async Task<(string Json, bool Online)> Load(HttpClient http, string name, string url, Func<string, bool> valid)
    {
        var file = Path.Combine(Store.Cache, name);
        try
        {
            using var r = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
            var json = await ReleaseIntegrity.ReadJsonAsync(r, default);
            if (!valid(json)) throw new InvalidDataException(name);
            Directory.CreateDirectory(Store.Cache);
            ReleaseIntegrity.WriteCache(file, json);
            return (json, true);
        }
        catch (Exception) when (File.Exists(file)) { return (await File.ReadAllTextAsync(file), false); }
    }

    public static async Task<Catalog> LoadAsync(HttpClient http)
    {
        var apps = Load(http, "apps.json", DistributionEndpoints.Catalog, ReleaseIntegrity.ValidCatalog);
        var versions = Load(http, "versions.json", "https://pakersoft.com/versions.json", j => j.Contains("\"format\""));
        var c = Parse((await apps).Json, (await versions).Json);
        c.Online = apps.Result.Online && versions.Result.Online;
        return c;
    }

    public static Catalog Parse(string appsJson, string versionsJson)
    {
        static Dictionary<string, string> Words(JsonElement e, string key) => e.TryGetProperty(key, out var o) && o.ValueKind == JsonValueKind.Object
            ? o.EnumerateObject().Where(p => p.Value.ValueKind == JsonValueKind.String).ToDictionary(p => p.Name, p => p.Value.GetString()!) : new();
        static string? Str(JsonElement e, string key) => e.TryGetProperty(key, out var o) && o.ValueKind == JsonValueKind.String ? o.GetString() : null;
        var c = new Catalog();
        using var doc = JsonDocument.Parse(appsJson);
        foreach (var s in doc.RootElement.GetProperty("sections").EnumerateArray()) c.Sections.Add(new(Str(s, "id")!, Words(s, "name")));
        foreach (var a in doc.RootElement.GetProperty("apps").EnumerateArray())
        {
            var id = Str(a, "id"); var game = a.TryGetProperty("game", out _);
            var asset = a.TryGetProperty("downloads", out var d) && d.ValueKind == JsonValueKind.Object ? Str(d, "linux") : null;
            var repo = Str(a, "repo"); var web = Str(a, "web");
            if (!ReleaseIntegrity.IsId(id) || (game ? !IsOurs(web) : asset == null || !ReleaseIntegrity.IsRepo(repo) || !ReleaseIntegrity.IsAssetName(asset, ".AppImage"))) continue;
            var names = Words(a, "names"); var tag = Words(a, "tagline");
            _ = int.TryParse(a.TryGetProperty("hue", out var h) ? h.ToString() : "25", out var hue);
            c.Apps.Add(new(id!, Str(a, "section") ?? "", names, tag, Fold(string.Join(' ', names.Values.Concat(tag.Values).Concat(Words(a, "description").Values))), string.Join(' ', Words(a, "keywords").Values), Str(a, "icon") ?? "", hue, repo, game ? null : asset, web));
        }
        using var ver = JsonDocument.Parse(versionsJson);
        foreach (var v in ver.RootElement.GetProperty("apps").EnumerateObject())
            if (v.Value.ValueKind == JsonValueKind.Object && Str(v.Value, "version") is { } n && v.Value.TryGetProperty("files", out var f) && Str(f, "linux") is { } url) c.Latest[v.Name] = (n, url);
        return c;
    }

    public static bool IsOurs(string? url) => ReleaseIntegrity.IsHttps(url) && new Uri(url!).Host is "pakersoft.com" or "jkusa87-art.github.io";
    public static string Fold(string s) => string.Concat(s.Normalize(System.Text.NormalizationForm.FormD).Where(ch => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) != System.Globalization.UnicodeCategory.NonSpacingMark)).ToLowerInvariant().Replace('ł', 'l');
}

/// <summary>Instalacja programów AppImage: plik w ~/.local/share/paker, pozycja w menu, ikona. Bez hasła administratora.</summary>
internal static class Installer
{
    private const string Repo = "jkusa87-art/Paker-Menedzer", Self = "Paker-Menedzer-Linux.AppImage";
    private static string Dir(string id) => Path.Combine(Store.Programs, id);
    private static string DesktopFile(string id) => Path.Combine(Store.Menu, $"paker-{id}.desktop");

    public static (string Version, string File, bool Electron)? Installed(string id)
    {
        try
        {
            var o = JsonNode.Parse(File.ReadAllText(Path.Combine(Dir(id), "program.json")))!;
            var file = Path.Combine(Dir(id), o["file"]!.GetValue<string>());
            return File.Exists(file) ? (o["version"]!.GetValue<string>(), file, o["electron"]?.GetValue<bool>() ?? false) : null;
        }
        catch { return null; }
    }

    public static bool HasUpdate(Catalog c, string id) => Installed(id) is { } i && c.Latest.TryGetValue(id, out var n) &&
        ReleaseIntegrity.ParseVersion(n.Version) is { } a && ReleaseIntegrity.ParseVersion(i.Version) is { } b && a > b;

    /// <summary>Plik wydania z rozmiarem i sumą: najpierw SHA256SUMS.txt z wydania, a gdy go nie ma – dane GitHuba.</summary>
    private static async Task<ReleaseIntegrity.Asset> Find(HttpClient http, string repo, string tag, string name, CancellationToken ct)
    {
        if (await ReleaseIntegrity.FindBySumsAsync(http, repo, tag, name, ".AppImage", ct) is { } listed) return listed;
        using var r = await http.GetAsync($"https://api.github.com/repos/{repo}/releases/tags/{Uri.EscapeDataString(tag)}", HttpCompletionOption.ResponseHeadersRead, ct);
        return ReleaseIntegrity.ReadAsset(await ReleaseIntegrity.ReadJsonAsync(r, ct), repo, tag, name, ".AppImage") ?? throw new InvalidDataException(name);
    }

    public static async Task Install(HttpClient http, Catalog c, AppEntry app, byte[]? icon, IProgress<double> progress, CancellationToken ct = default)
    {
        if (!c.Latest.TryGetValue(app.Id, out var latest)) throw new IOException("versions.json: " + app.Id);
        var parts = new Uri(latest.Url).AbsolutePath.Split('/');   // /konto/repo/releases/download/<tag>/<plik>
        if (parts.Length != 7) throw new InvalidDataException(latest.Url);
        var tag = Uri.UnescapeDataString(parts[5]);
        if (ReleaseIntegrity.AssetUri(app.Repo!, tag, app.Asset!, ".AppImage").AbsoluteUri != latest.Url) throw new InvalidDataException(latest.Url);
        var dir = Dir(app.Id); var temp = Path.Combine(dir, ".pobieranie-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            await ReleaseIntegrity.DownloadAsync(http, await Find(http, app.Repo!, tag, app.Asset!, ct), temp, progress, ct);
            MakeExecutable(temp);
            var electron = await Contains(temp, "chrome-sandbox");
            var file = Path.Combine(dir, app.Asset!);
            File.Move(temp, file, overwrite: true);   // działający program dalej korzysta ze starego pliku
            ReleaseIntegrity.WriteCache(Path.Combine(dir, "program.json"), new JsonObject { ["version"] = latest.Version, ["file"] = app.Asset, ["electron"] = electron }.ToJsonString());
            var png = Path.Combine(dir, "ikona.png");
            if (icon != null) await File.WriteAllBytesAsync(png, icon, ct);
            var (exe, args, env) = Command(file, electron);
            WriteMenu(app.Id, app.Names, app.Tagline, env.Concat(new[] { exe }).Concat(args), png);
        }
        finally { try { File.Delete(temp); } catch (IOException) { } }
    }

    public static void Remove(string id)
    {
        if (!ReleaseIntegrity.IsId(id)) return;
        File.Delete(DesktopFile(id));
        if (Directory.Exists(Dir(id))) Directory.Delete(Dir(id), recursive: true);
    }

    /// <param name="open">pliki i przełączniki dla programu</param>
    public static void Start(string id, params string[] open)
    {
        var i = Installed(id) ?? throw new FileNotFoundException(id);
        var (exe, args, env) = Command(i.File, i.Electron);
        var p = new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) };
        foreach (var a in args) p.ArgumentList.Add(a);
        foreach (var a in open) p.ArgumentList.Add(a);
        // zmienne naszego AppImage nie mogą przejść do uruchamianego programu
        foreach (var k in new[] { "APPIMAGE", "APPDIR", "ARGV0", "OWD" }) p.Environment.Remove(k);
        if (env.Length > 0) p.Environment["APPIMAGE_EXTRACT_AND_RUN"] = "1";
        Process.Start(p)?.Dispose();
    }

    /// <summary>Plik, folder albo adres w domyślnym programie systemu.</summary>
    public static void Open(string what)
    {
        var p = new ProcessStartInfo("xdg-open") { UseShellExecute = false }; p.ArgumentList.Add(what);
        foreach (var k in new[] { "APPIMAGE", "APPDIR", "ARGV0", "OWD", "LD_LIBRARY_PATH" }) p.Environment.Remove(k);
        Process.Start(p)?.Dispose();
    }

    /// <summary>
    /// Dwie różnice między dystrybucjami: brak starej biblioteki libfuse2 (program rozpakowuje się wtedy sam przy starcie)
    /// oraz blokada przestrzeni nazw użytkownika w nowym Ubuntu, przez którą programy Electron bez --no-sandbox się nie włączają
    /// (tę samą opcję mają wpisaną w swoim pliku .desktop).
    /// </summary>
    private static (string Exe, string[] Args, string[] Env) Command(string file, bool electron) =>
        (file, electron && NamespacesBlocked() ? new[] { "--no-sandbox" } : Array.Empty<string>(), HasFuse2() ? Array.Empty<string>() : new[] { "env", "APPIMAGE_EXTRACT_AND_RUN=1" });

    private static bool HasFuse2() => new[] { "/lib", "/lib64", "/usr/lib", "/usr/lib64", "/lib/x86_64-linux-gnu", "/usr/lib/x86_64-linux-gnu" }.Any(d => File.Exists(d + "/libfuse.so.2"));

    private static bool NamespacesBlocked()
    {
        static string Read(string f) { try { return File.ReadAllText(f).Trim(); } catch { return ""; } }
        return Read("/proc/sys/kernel/apparmor_restrict_unprivileged_userns") == "1" || Read("/proc/sys/kernel/unprivileged_userns_clone") == "0" || Read("/proc/sys/user/max_user_namespaces") == "0";
    }

    private static void MakeExecutable(string file) =>
        File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);

    /// <summary>Czy w AppImage jest dany plik (wypakowuje tylko jego; nie uruchamia programu).</summary>
    private static async Task<bool> Contains(string appImage, string name)
    {
        var dir = Directory.CreateTempSubdirectory("paker-");
        try
        {
            using var p = Process.Start(new ProcessStartInfo(appImage) { ArgumentList = { "--appimage-extract", name }, WorkingDirectory = dir.FullName, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false })!;
            var read = Task.WhenAll(p.StandardOutput.ReadToEndAsync(), p.StandardError.ReadToEndAsync());
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            try { await p.WaitForExitAsync(timeout.Token); await read; } catch (OperationCanceledException) { p.Kill(true); }
            return File.Exists(Path.Combine(dir.FullName, "squashfs-root", name));
        }
        finally { try { dir.Delete(true); } catch (IOException) { } }
    }

    // pozycja w menu programów -------------------------------------------------
    internal static string Quote(string s) => Regex.IsMatch(s, @"^[\w@+=:,./-]+$") ? s.Replace("%", "%%")
        : "\"" + Regex.Replace(s, @"([""`$\\])", @"\$1").Replace(@"\", @"\\").Replace("%", "%%") + "\"";

    private static void WriteMenu(string id, Dictionary<string, string> names, Dictionary<string, string> comments, IEnumerable<string> exec, string icon)
    {
        static string Line(string s) => s.Replace("\\", "\\\\").Replace('\n', ' ').Replace('\r', ' ');
        static IEnumerable<string> All(string key, Dictionary<string, string> d) =>
            new[] { $"{key}={Line(d.GetValueOrDefault("en") ?? "Paker")}" }.Concat(d.Where(x => L.Codes.Contains(x.Key)).Select(x => $"{key}[{(x.Key == "zh" ? "zh_CN" : x.Key)}]={Line(x.Value)}"));
        Directory.CreateDirectory(Store.Menu);
        var text = string.Join('\n', new[] { "[Desktop Entry]", "Type=Application" }.Concat(All("Name", names)).Concat(All("Comment", comments))
            .Concat(new[] { "Exec=" + string.Join(' ', exec.Select(Quote)), "Icon=" + Line(icon), "Terminal=false", "Categories=Utility;", "X-Paker-Id=" + id })) + "\n";
        ReleaseIntegrity.WriteCache(DesktopFile(id), text);
    }

    // sam menedżer ---------------------------------------------------------------
    /// <summary>Uruchomiony z pobranego pliku kopiuje się na stałe miejsce i dodaje do menu.</summary>
    public static void Settle(byte[] icon)
    {
        if (Environment.GetEnvironmentVariable("APPIMAGE") is not { Length: > 0 } me || !File.Exists(me)) return;
        var target = Path.Combine(Store.Data, Self);
        Directory.CreateDirectory(Store.Data);
        if (Path.GetFullPath(me) != target)
        {
            var temp = target + ".nowy";
            File.Copy(me, temp, true); MakeExecutable(temp); File.Move(temp, target, true);
        }
        var png = Path.Combine(Store.Data, "menedzer.png");
        File.WriteAllBytes(png, icon);
        Dictionary<string, string> Words(string k) => L.Codes.Select((code, i) => (code, L.Text[k][i])).ToDictionary(x => x.code, x => x.Item2);
        WriteMenu("menedzer", Words("name"), Words("tag"), new[] { target }, png);
    }

    /// <summary>Nowa wersja menedżera: pobiera i podmienia plik; działa od następnego uruchomienia.</summary>
    public static async Task<bool> UpdateSelf(HttpClient http, Version current)
    {
        var target = Path.Combine(Store.Data, Self);
        if (!File.Exists(target)) return false;
        using var r = await http.GetAsync($"https://github.com/{Repo}/releases/latest", HttpCompletionOption.ResponseHeadersRead);
        if (ReleaseIntegrity.LatestTag(Repo, r.StatusCode, r.Headers.Location) is not { } tag || ReleaseIntegrity.ParseVersion(tag) is not { } v || v <= current || Store.Get("self") == tag) return false;
        var temp = target + ".nowy";
        File.Delete(temp);
        await ReleaseIntegrity.DownloadAsync(http, await Find(http, Repo, tag, Self, default), temp, null, default);
        MakeExecutable(temp); File.Move(temp, target, true);
        Store.Set("self", tag);
        return true;
    }
}
