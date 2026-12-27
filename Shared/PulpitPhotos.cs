using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Paker.Desktop;

/// <summary>Usługa Google jest wyłączona w projekcie PakerSoft – użytkownik nic na to nie poradzi.</summary>
public sealed class GoogleOffException : Exception { public GoogleOffException() : base("off") { } }

/// <summary>Wybór rozpoczęty w Zdjęciach Google. Zapisany, żeby dało się go dokończyć także po zamknięciu programu przez Androida.</summary>
public sealed record PhotoSession(string Id, string Uri, DateTime Until, double Wait, bool Ready);

public sealed record PhotoItem(string Id, string Name, string Mime, string Address, bool Video, string Status);

/// <summary>Mały klient Google Photos Picker: program dostaje tylko te zdjęcia, które użytkownik sam zaznaczy na stronie Google.</summary>
public sealed class PhotosApi
{
    public const string Scope = "https://www.googleapis.com/auth/photospicker.mediaitems.readonly";
    /// <summary>Do czasu weryfikacji przez Google funkcję widzi tylko ten, kto wyraził już zgodę w wersji testowej. Po weryfikacji: true.</summary>
    public static readonly bool Ready = false;
    private readonly HttpClient http; private readonly GoogleLogin login; private readonly string host;
    public TimeSpan RetryDelay { get; init; } = TimeSpan.FromSeconds(1);
    /// <summary>Tyle czekamy na kolejny kawałek pliku, zanim uznamy połączenie za zerwane.</summary>
    public TimeSpan Stall { get; init; } = TimeSpan.FromSeconds(60);

    public PhotosApi(HttpClient http, GoogleLogin login, string host = "https://photospicker.googleapis.com") { this.http = http; this.login = login; this.host = host; }

    private async Task<HttpResponseMessage> SendAsync(Func<HttpRequestMessage> make, CancellationToken ct)
    {
        for (int i = 0, renewed = 0; ; i++)
        {
            using var req = make();
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await login.TokenAsync(renewed == 1, ct));
            if (renewed == 1) renewed = 2;
            var resp = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
            int code = (int)resp.StatusCode;
            if (resp.IsSuccessStatusCode || code is 301 or 302 or 303 or 307 or 308) return resp;
            var text = await resp.Content.ReadAsStringAsync(ct); resp.Dispose();
            if (code == 401 && renewed == 0) { renewed = 1; continue; }
            if (code == 401) throw new DriveSignedOutException("401");
            if (code == 403 && (text.Contains("SERVICE_DISABLED") || text.Contains("accessNotConfigured"))) throw new GoogleOffException();
            if (code == 403 && text.Contains("SCOPE_INSUFFICIENT")) throw new DriveSignedOutException("scope");
            if ((code == 429 || code >= 500) && i < 4) { await Task.Delay(RetryDelay * (1 << i), ct); continue; }
            throw new HttpRequestException("Google Photos: " + code, null, resp.StatusCode);
        }
    }

    private async Task<JsonElement> JsonAsync(Func<HttpRequestMessage> make, CancellationToken ct)
    {
        using var resp = await SendAsync(make, ct);
        if (!resp.IsSuccessStatusCode) throw new HttpRequestException("Google Photos: " + (int)resp.StatusCode, null, resp.StatusCode);
        var text = await resp.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(text.Length == 0 ? "{}" : text);
        return doc.RootElement.Clone();
    }

    private static string Str(JsonElement e, string name) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
    /// <summary>Czas zapisany przez Google jako „3.5s”.</summary>
    private static double Seconds(string s, double other) => s.EndsWith('s') && double.TryParse(s[..^1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : other;

    private static PhotoSession Session(JsonElement e)
    {
        var poll = e.TryGetProperty("pollingConfig", out var p) ? p : default;
        var until = DateTime.UtcNow.AddSeconds(Math.Clamp(Seconds(Str(poll, "timeoutIn"), 1800), 60, 86400));
        if (DateTime.TryParse(Str(e, "expireTime"), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var end) && end < until) until = end;
        return new PhotoSession(Str(e, "id"), Str(e, "pickerUri"), until, Math.Clamp(Seconds(Str(poll, "pollInterval"), 5), 1, 30), e.TryGetProperty("mediaItemsSet", out var set) && set.ValueKind == JsonValueKind.True);
    }

    public async Task<PhotoSession> CreateAsync(CancellationToken ct)
    {
        var s = Session(await JsonAsync(() => new HttpRequestMessage(HttpMethod.Post, host + "/v1/sessions") { Content = JsonContent.Create(new { }) }, ct));
        // ten adres otwiera się w przeglądarce, więc musi prowadzić do Google
        if (s.Id.Length == 0 || !Uri.TryCreate(s.Uri, UriKind.Absolute, out var u) || u.Scheme != "https" || !Under(u.Host, "google.com")) throw new HttpRequestException("Google Photos: wrong address", null, HttpStatusCode.Forbidden);
        return s;
    }

    public async Task<PhotoSession> GetAsync(string id, CancellationToken ct) => Session(await JsonAsync(() => new HttpRequestMessage(HttpMethod.Get, host + "/v1/sessions/" + Uri.EscapeDataString(id)), ct));
    public Task DeleteAsync(string id, CancellationToken ct) => JsonAsync(() => new HttpRequestMessage(HttpMethod.Delete, host + "/v1/sessions/" + Uri.EscapeDataString(id)), ct);

    public async Task<List<PhotoItem>> ListAsync(string session, CancellationToken ct)
    {
        var list = new List<PhotoItem>(); string page = "";
        do
        {
            var url = $"{host}/v1/mediaItems?pageSize=100&sessionId={Uri.EscapeDataString(session)}{(page.Length > 0 ? "&pageToken=" + Uri.EscapeDataString(page) : "")}";
            var json = await JsonAsync(() => new HttpRequestMessage(HttpMethod.Get, url), ct);
            if (json.TryGetProperty("mediaItems", out var all))
                foreach (var e in all.EnumerateArray())
                {
                    if (!e.TryGetProperty("mediaFile", out var f)) continue;
                    var status = f.TryGetProperty("mediaFileMetadata", out var m) && m.TryGetProperty("videoMetadata", out var v) ? Str(v, "processingStatus") : "";
                    list.Add(new PhotoItem(Str(e, "id"), Str(f, "filename"), Str(f, "mimeType"), Str(f, "baseUrl"), Str(e, "type") == "VIDEO" || Str(f, "mimeType").StartsWith("video/", StringComparison.Ordinal), status));
                }
            page = Str(json, "nextPageToken");
        } while (page.Length > 0);
        return list;
    }

    private static bool Under(string host, string domain) => host.Equals(domain, StringComparison.OrdinalIgnoreCase) || host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase);

    /// <summary>Pobiera oryginał zdjęcia albo film (=dv) i podaje jego prawdziwy typ. Token idzie tylko na serwery plików Google.</summary>
    public async Task<string> DownloadAsync(PhotoItem item, Stream to, CancellationToken ct)
    {
        var address = item.Address + (item.Video ? "=dv" : "=d");
        for (int hop = 0; hop < 6; hop++)
        {
            if (!Uri.TryCreate(address, UriKind.Absolute, out var url) || url.Scheme != "https" || !Under(url.Host, "googleusercontent.com")) throw new HttpRequestException("Google Photos: wrong address", null, HttpStatusCode.Forbidden);
            using var resp = await SendAsync(() => new HttpRequestMessage(HttpMethod.Get, url), ct);
            if (!resp.IsSuccessStatusCode) { address = resp.Headers.Location is { } next ? new Uri(url, next).AbsoluteUri : ""; continue; }
            var type = resp.Content.Headers.ContentType?.MediaType?.ToLowerInvariant() ?? "";
            // strona z błędem albo klatka zamiast filmu nie może udawać pliku
            if (item.Video ? !type.StartsWith("video/", StringComparison.Ordinal) : !type.StartsWith("image/", StringComparison.Ordinal)) throw new HttpRequestException("Google Photos: " + (type.Length > 0 ? type : "?"), null, HttpStatusCode.UnsupportedMediaType);
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct); limit.CancelAfter(Stall);
            try
            {
                await using var from = await resp.Content.ReadAsStreamAsync(limit.Token); var buffer = new byte[81920]; long got = 0;
                while (true)
                {
                    int n; try { n = await from.ReadAsync(buffer, limit.Token); } catch (IOException e) { throw new HttpRequestException("Google Photos: cut", e); } // zerwane łącze, a nie kłopot z dyskiem
                    if (n == 0) break;
                    limit.CancelAfter(Stall); await to.WriteAsync(buffer.AsMemory(0, n), ct); got += n;
                }
                if (got == 0 || resp.Content.Headers.ContentLength is { } want && want != got) throw new HttpRequestException("Google Photos: cut");
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new HttpRequestException("Google Photos: stalled"); }
            return type;
        }
        throw new HttpRequestException("Google Photos: too many redirects");
    }

    private static readonly Dictionary<string, string[]> Types = new()
    {
        ["image/jpeg"] = new[] { ".jpg", ".jpeg", ".jpe", ".jfif" }, ["image/png"] = new[] { ".png" }, ["image/gif"] = new[] { ".gif" }, ["image/webp"] = new[] { ".webp" }, ["image/bmp"] = new[] { ".bmp" }, ["image/avif"] = new[] { ".avif" },
        ["image/heic"] = new[] { ".heic", ".heif" }, ["image/heif"] = new[] { ".heif", ".heic" }, ["image/tiff"] = new[] { ".tif", ".tiff", ".dng", ".nef", ".cr2", ".arw" },
        ["video/mp4"] = new[] { ".mp4", ".m4v" }, ["video/quicktime"] = new[] { ".mov" }, ["video/webm"] = new[] { ".webm" }, ["video/3gpp"] = new[] { ".3gp" }, ["video/x-matroska"] = new[] { ".mkv" },
    };
    private static readonly HashSet<string> Known = new(Types.Values.SelectMany(t => t).Concat(new[] { ".orf", ".rw2", ".raf", ".pef", ".srw", ".avi", ".mpg", ".mts", ".m2ts", ".wmv" }), StringComparer.OrdinalIgnoreCase);

    /// <summary>Google zamienia filmy na MP4, a czasem też HEIC na JPEG – rozszerzenie musi pasować do treści. Obce rozszerzenia (np. .exe) nigdy nie przechodzą.</summary>
    public static string NameFor(PhotoItem item, string type)
    {
        var name = item.Name.Trim(); var ext = Path.GetExtension(name); bool known = Known.Contains(ext);
        var stem = known ? name[..^ext.Length] : name; if (stem.Trim('.', ' ').Length == 0) stem = item.Video ? "film" : "foto";
        if (Types.TryGetValue(type, out var good)) return stem + (known && good.Contains(ext, StringComparer.OrdinalIgnoreCase) ? ext : good[0]);
        return known ? name : stem + (item.Video ? ".mp4" : ".jpg");
    }
}

/// <summary>Wynik kopiowania. Problem = powód ostatniego błędu.</summary>
public sealed record PhotoReport(int Copied, int Already, int Failed, int Processing, Exception? Problem);

/// <summary>Kopiowanie ze Zdjęć Google na Pulpit: osobna zgoda, wybór na stronie Google, pobieranie. Połączenia z Dyskiem nie dotyka.</summary>
public sealed class PulpitPhotos
{
    public enum Step { SignIn, Choosing, Copying }
    public sealed record Progress(Step Step, int Done, int Total);
    /// <summary>Teksty stron, które przeglądarka pokazuje po zgodzie; zwykle od razu otwiera się wybór zdjęć.</summary>
    public sealed record Pages(string Done, string Failed);

    private readonly PulpitStore store; private readonly GoogleLogin login; private readonly PhotosApi api;
    public PulpitPhotos(PulpitStore store, GoogleLogin login, PhotosApi api) { this.store = store; this.login = login; this.api = api; }

    /// <summary>Zaczyna wybór: przy pierwszym razie prosi o zgodę i ta sama karta przeglądarki przechodzi od razu do zdjęć.</summary>
    /// <param name="keep">zapisuje nową zgodę</param>
    public async Task<PhotoSession> StartAsync(Func<Task<GoogleLogin.Keys>> keys, Action<string> browser, Pages pages, string hint, Action<GoogleLogin.Saved> keep, IProgress<Progress>? say, CancellationToken ct)
    {
        if (login.Session != null)
            try { var old = await api.CreateAsync(ct); browser(old.Uri); return old; }
            catch (DriveSignedOutException) { } // zgoda wygasła albo została cofnięta: prosimy o nią jeszcze raz
        say?.Report(new Progress(Step.SignIn, 0, 0)); PhotoSession? fresh = null;
        await login.SignInAsync(await keys(), browser, pages.Done, ct, hint, pages.Failed, async () => { keep(login.Session!); return (fresh = await api.CreateAsync(ct)).Uri; });
        return fresh!;
    }

    /// <summary>Czeka, aż użytkownik skończy wybierać, i kopiuje zdjęcia do folderu. Chwilowy brak internetu nie przerywa czekania.</summary>
    public async Task<PhotoReport> FinishAsync(PhotoSession s, Func<string> folder, IProgress<Progress>? say, CancellationToken ct)
    {
        say?.Report(new Progress(Step.Choosing, 0, 0));
        while (!s.Ready)
        {
            if (DateTime.UtcNow > s.Until) throw new TimeoutException();
            try { var now = await api.GetAsync(s.Id, ct); if (now.Ready) break; }
            catch (HttpRequestException e) when (e.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone) { throw new TimeoutException(); }
            catch (Exception e) when (Passing(e, ct)) { }
            await Task.Delay(TimeSpan.FromSeconds(s.Wait), ct);
        }
        var list = await Again(() => api.ListAsync(s.Id, ct), ct); var fetched = DateTime.UtcNow; string? dir = null;
        int copied = 0, already = 0, failed = 0, processing = 0, row = 0; Exception? problem = null;
        for (int i = 0; i < list.Count; i++)
        {
            say?.Report(new Progress(Step.Copying, i, list.Count));
            if (list[i].Video && list[i].Status is "PROCESSING" or "FAILED") { processing++; continue; }
            // adresy plików działają godzinę
            if (DateTime.UtcNow - fetched > TimeSpan.FromMinutes(45)) { var again = (await Again(() => api.ListAsync(s.Id, ct), ct)).GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First()); list = list.Select(p => again.GetValueOrDefault(p.Id, p)).ToList(); fetched = DateTime.UtcNow; }
            var item = list[i];
            try
            {
                dir ??= folder(); string type = "";
                var (_, same) = await Again(() => store.ImportAsync(async to => type = await api.DownloadAsync(item, to, ct), dir, () => PhotosApi.NameFor(item, type)), ct);
                if (same) already++; else copied++; row = 0;
            }
            catch (Exception e) when (e is HttpRequestException or IOException or UnauthorizedAccessException)
            {
                failed++; problem = e;
                // brak miejsca albo internetu: następne pliki też by się nie udały
                if (++row == 3 || e is not HttpRequestException) { failed += list.Count - i - 1; break; }
            }
        }
        say?.Report(new Progress(Step.Copying, list.Count, list.Count));
        // przy błędach wybór zostaje, żeby dało się ponowić bez zaznaczania od nowa
        if (failed == 0) await ForgetAsync(s);
        return new PhotoReport(copied, already, failed, processing, problem);
    }

    /// <summary>Kasuje wybór u Google. Gdyby się nie udało, Google i tak usunie go po terminie.</summary>
    public async Task ForgetAsync(PhotoSession s)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        try { await api.DeleteAsync(s.Id, limit.Token); } catch (Exception e) when (e is HttpRequestException or IOException or OperationCanceledException or DriveSignedOutException or JsonException or GoogleOffException) { }
    }

    private static bool Passing(Exception e, CancellationToken ct) => !ct.IsCancellationRequested && (e is HttpRequestException { StatusCode: null } or HttpIOException or OperationCanceledException || e is HttpRequestException { StatusCode: { } c } && ((int)c >= 500 || (int)c == 429));

    private async Task<T> Again<T>(Func<Task<T>> run, CancellationToken ct)
    {
        for (int i = 0; ; i++)
            try { return await run(); }
            catch (Exception e) when (i < 3 && Passing(e, ct)) { await Task.Delay(api.RetryDelay * (2 << i), ct); }
    }
}

/// <summary>Komunikaty kopiowania ze Zdjęć, wspólne dla Windows i Androida; t = L.Pick.</summary>
public static class PhotoTexts
{
    public static string Explain(Exception e, Func<string, string, string> t) => e switch
    {
        GoogleOffException => t("Google nie włączył jeszcze programom Paker dostępu do Zdjęć. Spróbuj za kilka dni.", "Google has not enabled Photos access for Paker programs yet. Try again in a few days."),
        TimeoutException => t("Czas na wybór zdjęć minął. Zacznij jeszcze raz.", "The time to choose photos has run out. Start again."),
        DriveSignedOutException { Message: "scope" } => t("Na stronie Google zaznacz zgodę na Zdjęcia i spróbuj ponownie.", "On the Google page, tick the permission for Photos and try again."),
        DriveSignedOutException { Message: "access_denied" } => t("Nie wyrażono zgody na stronie Google.", "Permission was not granted on the Google page."),
        DriveSignedOutException => t("Zgoda na Zdjęcia Google wygasła. Spróbuj ponownie, a Google zapyta o nią jeszcze raz.", "The Google Photos permission has expired. Try again and Google will ask for it once more."),
        HttpRequestException { StatusCode: null } or OperationCanceledException => t("Brak połączenia ze Zdjęciami Google. Sprawdź internet i spróbuj ponownie.", "No connection to Google Photos. Check the internet and try again."),
        _ => t("Nie udało się: {0}", "Failed: {0}").Replace("{0}", e.Message),
    };

    public static string Summary(PhotoReport r, Func<string, string, string> t)
    {
        var parts = new List<string>(); void Add(int n, string pl, string en) { if (n > 0) parts.Add(t(pl, en).Replace("{0}", n.ToString())); }
        Add(r.Copied, "Skopiowano: {0}.", "Copied: {0}."); Add(r.Already, "Już były w folderze: {0}.", "Already in the folder: {0}."); Add(r.Failed, "Nie skopiowano: {0}.", "Not copied: {0}.");
        Add(r.Processing, "Filmy, których Google jeszcze nie przygotował: {0}. Spróbuj później.", "Videos Google has not finished preparing: {0}. Try again later.");
        if (parts.Count == 0) return t("Nie wybrano żadnych zdjęć.", "No photos were chosen.");
        if (r.Problem != null) parts.Add(Explain(r.Problem, t));
        return string.Join(" ", parts);
    }
}
