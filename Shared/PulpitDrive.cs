using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Paker.Desktop;

/// <summary>Zgoda wygasła albo została cofnięta – trzeba zalogować się ponownie.</summary>
public sealed class DriveSignedOutException : Exception { public DriveSignedOutException(string m) : base(m) { } }
/// <summary>Brak miejsca na Dysku Google.</summary>
public sealed class DriveFullException : IOException { public DriveFullException() : base("quota") { } }

/// <summary>Logowanie do Google dla programu na komputer: przeglądarka użytkownika, adres zwrotny 127.0.0.1 i PKCE. Hasła program nie widzi.</summary>
public sealed class GoogleLogin
{
    // tylko pliki utworzone przez programy Paker – bez wglądu w resztę Dysku
    public const string Scope = "https://www.googleapis.com/auth/drive.file";
    public sealed record Keys(string Id, string Secret);
    public sealed class Saved { public string Id { get; set; } = ""; public string Secret { get; set; } = ""; public string Refresh { get; set; } = ""; public string Email { get; set; } = ""; }

    private readonly HttpClient http; private readonly string auth, token, wanted;
    private string access = ""; private DateTime expires;
    public Saved? Session { get; private set; }

    public GoogleLogin(HttpClient http, Saved? session, string auth = "https://accounts.google.com/o/oauth2/v2/auth", string token = "https://oauth2.googleapis.com/token", string scope = Scope)
    { this.http = http; Session = session; this.auth = auth; this.token = token; wanted = scope; }

    /// <summary>Dane programu z pakersoft.com/clouds/config.js, wspólne dla programów Paker. Plik jest czytany jako tekst, nic się z niego nie uruchamia.</summary>
    public static Keys? ReadKeys(string text)
    {
        string? One(string name) => Regex.Match(text, "\\b" + name + ":\\s*'([\\w.-]+)'") is { Success: true } m ? m.Groups[1].Value : null;
        return One("DRIVE_CLIENT_ID") is { } id && id.EndsWith(".apps.googleusercontent.com", StringComparison.Ordinal) && One("DRIVE_CLIENT_SECRET") is { } secret ? new Keys(id, secret) : null;
    }

    private static string Url64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    private static string Random() => Url64(RandomNumberGenerator.GetBytes(48));

    /// <param name="hint">adres konta, które Google ma podpowiedzieć</param>
    /// <param name="next">po udanym logowaniu: adres, do którego przechodzi ta sama karta przeglądarki</param>
    public async Task<Saved> SignInAsync(Keys keys, Action<string> openBrowser, string donePage, CancellationToken ct, string hint = "", string failPage = "", Func<Task<string>>? next = null)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0); listener.Start();
        try
        {
            string back = $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/", state = Random(), verifier = Random();
            openBrowser(auth + "?" + Form(("client_id", keys.Id), ("redirect_uri", back), ("response_type", "code"), ("scope", wanted + " openid email"), ("state", state),
                ("code_challenge", Url64(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)))), ("code_challenge_method", "S256"), ("access_type", "offline"), ("prompt", "consent select_account")) + (hint.Length > 0 ? "&login_hint=" + Uri.EscapeDataString(hint) : ""));
            Saved? made = null;
            async Task ExchangeAsync(string code)
            {
                var json = await PostAsync(ct, ("client_id", keys.Id), ("client_secret", keys.Secret), ("code", code), ("code_verifier", verifier), ("grant_type", "authorization_code"), ("redirect_uri", back));
                // na stronie zgody można odznaczyć dostęp do plików
                if (!Str(json, "scope").Split(' ').Contains(wanted)) throw new DriveSignedOutException("scope");
                var refresh = Str(json, "refresh_token");
                if (refresh.Length == 0) throw new DriveSignedOutException("refresh");
                Keep(json);
                Session = made = new Saved { Id = keys.Id, Secret = keys.Secret, Refresh = refresh, Email = EmailOf(Str(json, "id_token")) };
            }
            if (next == null) await ExchangeAsync(await WaitAsync(listener, state, donePage, failPage, null, ct));
            else await WaitAsync(listener, state, donePage, failPage, async code => { await ExchangeAsync(code); return await next(); }, ct);
            return made!;
        }
        finally { listener.Stop(); }
    }

    private static async Task<string> WaitAsync(TcpListener listener, string state, string donePage, string failPage, Func<string, Task<string>>? next, CancellationToken ct)
    {
        while (true)
        {
            using var client = await listener.AcceptTcpClientAsync(ct); ExceptionDispatchInfo? answer = null;
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct); limit.CancelAfter(TimeSpan.FromSeconds(10));
            try
            {
                using var stream = client.GetStream(); using var reader = new StreamReader(stream, Encoding.ASCII, false, 1024, true);
                var line = await reader.ReadLineAsync(limit.Token) ?? "";
                while (await reader.ReadLineAsync(limit.Token) is { Length: > 0 }) { }
                var query = Regex.Match(line, "^GET /\\?(\\S+) HTTP/") is { Success: true } m ? m.Groups[1].Value : "";
                var args = query.Split('&').Select(p => p.Split('=', 2)).Where(p => p.Length == 2).GroupBy(p => p[0]).ToDictionary(g => g.Key, g => Uri.UnescapeDataString(g.First()[1].Replace('+', ' ')));
                bool ours = args.GetValueOrDefault("state") is { } s && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(s), Encoding.ASCII.GetBytes(state));
                args.TryGetValue("code", out var code); string? go = null; ExceptionDispatchInfo? failed = null;
                if (ours && code != null && next != null) { limit.CancelAfter(Timeout.Infinite); try { go = await next(code); } catch (Exception e) { failed = ExceptionDispatchInfo.Capture(e); } limit.CancelAfter(TimeSpan.FromSeconds(10)); }
                if (failed != null || code == null && failPage.Length > 0) donePage = failPage;
                var body = Encoding.UTF8.GetBytes(ours ? "<!DOCTYPE html><meta charset=\"utf-8\"><title>PakerSoft</title><body style=\"font:20px Segoe UI,sans-serif;text-align:center;padding:15vh 8vw\">" + WebUtility.HtmlEncode(donePage) : "");
                // karta przeglądarki mogła już zniknąć, ale zgoda jest – logowanie i tak się udało
                try { await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {(go != null ? "302 Found\r\nLocation: " + new Uri(go).AbsoluteUri : ours ? "200 OK" : "404 Not Found")}\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n"), limit.Token); await stream.WriteAsync(body, limit.Token); }
                catch (Exception e) when (code != null && ours && !ct.IsCancellationRequested && e is IOException or OperationCanceledException) { if (ct.IsCancellationRequested) throw; }
                if (!ours) continue; // np. zapytanie przeglądarki o ikonę
                answer = failed; if (failed == null && code != null) return code;
                answer ??= ExceptionDispatchInfo.Capture(new DriveSignedOutException(args.GetValueOrDefault("error", "denied")));
            }
            catch (Exception e) when (!ct.IsCancellationRequested && e is IOException or OperationCanceledException) { if (ct.IsCancellationRequested) throw; }
            answer?.Throw(); // poza blokiem wyżej, żeby błąd logowania nie wyglądał jak zerwane połączenie
        }
    }

    /// <summary>Zapomina zgodę, także w trwającym oknie: następnym razem Google zapyta od nowa.</summary>
    public void Forget() { Session = null; access = ""; }

    public async Task<string> TokenAsync(bool renew, CancellationToken ct)
    {
        if (!renew && access.Length > 0 && DateTime.UtcNow < expires) return access;
        var s = Session ?? throw new DriveSignedOutException("none");
        Keep(await PostAsync(ct, ("client_id", s.Id), ("client_secret", s.Secret), ("refresh_token", s.Refresh), ("grant_type", "refresh_token")));
        return access;
    }

    private void Keep(JsonElement json) { access = Str(json, "access_token"); expires = DateTime.UtcNow.AddSeconds((json.TryGetProperty("expires_in", out var e) ? e.GetInt32() : 3600) - 120); }

    private async Task<JsonElement> PostAsync(CancellationToken ct, params (string, string)[] form)
    {
        using var body = new StringContent(Form(form), Encoding.ASCII, "application/x-www-form-urlencoded");
        using var resp = await http.PostAsync(token, body, ct);
        var text = await resp.Content.ReadAsStringAsync(ct);
        if ((int)resp.StatusCode is 400 or 401) throw new DriveSignedOutException(Regex.Match(text, "\"error\"\\s*:\\s*\"(\\w+)\"").Groups[1].Value);
        resp.EnsureSuccessStatusCode();
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private static string Form(params (string Key, string Value)[] list) => string.Join("&", list.Select(p => p.Key + "=" + Uri.EscapeDataString(p.Value)));
    private static string Str(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";

    /// <summary>Adres konta tylko do pokazania w programie. Token przyszedł wprost od Google po HTTPS.</summary>
    private static string EmailOf(string idToken)
    {
        try
        {
            var part = idToken.Split('.')[1].Replace('-', '+').Replace('_', '/');
            using var json = JsonDocument.Parse(Convert.FromBase64String(part.PadRight((part.Length + 3) / 4 * 4, '=')));
            return Str(json.RootElement, "email");
        }
        catch { return ""; }
    }
}

public sealed record DriveItem(string Id, string Name, string Parent, bool IsFolder, string Md5, long Size, DateTime Modified, bool Trashed, bool Native);

/// <summary>Wersja pliku przechowywana przez Dysk. Latest = obecna treść pliku na Dysku, Pinned = zachowana na zawsze przez użytkownika.</summary>
public sealed record DriveVersion(string Id, DateTime Time, long Size, string Md5, bool Pinned, bool Latest);

/// <summary>Mały klient Google Drive v3 – tylko to, czego potrzebuje Pulpit.</summary>
public sealed class DriveApi
{
    private const string FolderType = "application/vnd.google-apps.folder";
    private const string Fields = "id,name,parents,mimeType,md5Checksum,size,modifiedTime,trashed";
    private readonly HttpClient http; private readonly GoogleLogin login; private readonly string host;
    public TimeSpan RetryDelay { get; init; } = TimeSpan.FromSeconds(1);

    public DriveApi(HttpClient http, GoogleLogin login, string host = "https://www.googleapis.com") { this.http = http; this.login = login; this.host = host; }

    private async Task<HttpResponseMessage> SendAsync(Func<HttpRequestMessage> make, CancellationToken ct)
    {
        for (int i = 0, renewed = 0; ; i++)
        {
            using var req = make();
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await login.TokenAsync(renewed == 1, ct));
            if (renewed == 1) renewed = 2;
            var resp = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
            if (resp.IsSuccessStatusCode) return resp;
            int code = (int)resp.StatusCode;
            var text = await resp.Content.ReadAsStringAsync(ct); resp.Dispose();
            if (code == 401 && renewed == 0) { renewed = 1; continue; }
            if (code == 401) throw new DriveSignedOutException("401");
            if (code == 403 && text.Contains("storageQuotaExceeded")) throw new DriveFullException();
            bool later = code == 429 || code >= 500 || (code == 403 && text.Contains("ateLimitExceeded"));
            if (later && i < 4) { await Task.Delay(RetryDelay * (1 << i), ct); continue; }
            throw new HttpRequestException("Google Drive: " + code, null, resp.StatusCode);
        }
    }

    private async Task<JsonElement> JsonAsync(Func<HttpRequestMessage> make, CancellationToken ct)
    {
        using var resp = await SendAsync(make, ct);
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
        return doc.RootElement.Clone();
    }

    private static DriveItem Item(JsonElement e)
    {
        string S(string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
        var type = S("mimeType");
        return new DriveItem(S("id"), S("name"), e.TryGetProperty("parents", out var p) && p.GetArrayLength() > 0 ? p[0].GetString()! : "", type == FolderType, S("md5Checksum"),
            long.TryParse(S("size"), out var size) ? size : 0, DateTime.TryParse(S("modifiedTime"), null, System.Globalization.DateTimeStyles.AdjustToUniversal, out var t) ? t : DateTime.UtcNow,
            e.TryGetProperty("trashed", out var tr) && tr.ValueKind == JsonValueKind.True, type != FolderType && type.StartsWith("application/vnd.google-apps.", StringComparison.Ordinal));
    }

    public async Task<List<DriveItem>> ListAsync(string query, CancellationToken ct)
    {
        var list = new List<DriveItem>(); string page = "";
        do
        {
            var url = $"{host}/drive/v3/files?spaces=drive&pageSize=1000&orderBy=createdTime&q={Uri.EscapeDataString(query)}&fields={Uri.EscapeDataString("nextPageToken,incompleteSearch,files(" + Fields + ")")}" + (page.Length > 0 ? "&pageToken=" + Uri.EscapeDataString(page) : "");
            var json = await JsonAsync(() => new HttpRequestMessage(HttpMethod.Get, url), ct);
            if (json.TryGetProperty("incompleteSearch", out var part) && part.ValueKind == JsonValueKind.True) throw new HttpRequestException("Google Drive: incomplete list");
            foreach (var f in json.GetProperty("files").EnumerateArray()) list.Add(Item(f));
            page = json.TryGetProperty("nextPageToken", out var n) ? n.GetString() ?? "" : "";
        } while (page.Length > 0);
        return list;
    }

    /// <summary>null, gdy pliku już nie ma.</summary>
    public async Task<DriveItem?> GetAsync(string id, CancellationToken ct)
    {
        try { return Item(await JsonAsync(() => new HttpRequestMessage(HttpMethod.Get, $"{host}/drive/v3/files/{Uri.EscapeDataString(id)}?fields={Fields}"), ct)); }
        catch (HttpRequestException e) when (e.StatusCode == HttpStatusCode.NotFound) { return null; }
    }

    public async Task<DriveItem> CreateFolderAsync(string name, string? parent, bool root, CancellationToken ct)
    {
        var meta = new Dictionary<string, object> { ["name"] = name, ["mimeType"] = FolderType };
        if (parent != null) meta["parents"] = new[] { parent };
        if (root) meta["appProperties"] = new Dictionary<string, string> { ["paker"] = "pulpit" };
        return Item(await JsonAsync(() => new HttpRequestMessage(HttpMethod.Post, $"{host}/drive/v3/files?fields={Fields}") { Content = JsonContent.Create(meta) }, ct));
    }

    public async Task<DriveItem> ChangeAsync(string id, string? name, string? from, string? to, bool trash, CancellationToken ct)
    {
        var meta = new Dictionary<string, object>();
        if (name != null) meta["name"] = name;
        if (trash) meta["trashed"] = true;
        var move = from != to && to != null ? $"&addParents={Uri.EscapeDataString(to)}&removeParents={Uri.EscapeDataString(from!)}" : "";
        return Item(await JsonAsync(() => new HttpRequestMessage(HttpMethod.Patch, $"{host}/drive/v3/files/{Uri.EscapeDataString(id)}?fields={Fields}{move}") { Content = JsonContent.Create(meta) }, ct));
    }

    /// <summary>Wysyła plik: nowy (id = null) albo nową treść istniejącego.</summary>
    public async Task<DriveItem> UploadAsync(string? id, string name, string parent, Stream data, CancellationToken ct)
    {
        long size = data.Length; var method = id == null ? HttpMethod.Post : HttpMethod.Patch;
        object meta = id == null ? new { name, parents = new[] { parent } } : new { };
        var url = $"{host}/upload/drive/v3/files{(id == null ? "" : "/" + Uri.EscapeDataString(id))}?fields={Fields}&uploadType=";
        if (size <= 5_000_000)
        {
            var bytes = new byte[size]; await data.ReadExactlyAsync(bytes, ct);
            return Item(await JsonAsync(() => new HttpRequestMessage(method, url + "multipart")
            {
                Content = new MultipartContent("related") { JsonContent.Create(meta), new ByteArrayContent(bytes) { Headers = { ContentType = new("application/octet-stream") } } }
            }, ct));
        }
        Uri session;
        using (var start = await SendAsync(() => { var r = new HttpRequestMessage(method, url + "resumable") { Content = JsonContent.Create(meta) }; r.Headers.Add("X-Upload-Content-Length", size.ToString()); return r; }, ct))
            session = start.Headers.Location ?? throw new HttpRequestException("Google Drive: no upload address");
        if (session.Host != new Uri(host).Host && !session.Host.EndsWith(".googleapis.com", StringComparison.Ordinal)) throw new HttpRequestException("Google Drive: wrong upload address");
        return Item(await JsonAsync(() => { data.Position = 0; return new HttpRequestMessage(HttpMethod.Put, session) { Content = new Unclosed(data, size) }; }, ct));
    }

    // zwykłe StreamContent zamyka plik po pierwszej próbie
    private sealed class Unclosed : HttpContent
    {
        private readonly Stream data; private readonly long size;
        public Unclosed(Stream data, long size) { this.data = data; this.size = size; Headers.ContentType = new("application/octet-stream"); }
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => data.CopyToAsync(stream);
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken ct) => data.CopyToAsync(stream, ct);
        protected override bool TryComputeLength(out long length) { length = size; return true; }
    }

    public Task DownloadAsync(string id, string to, CancellationToken ct) => FetchAsync($"{host}/drive/v3/files/{Uri.EscapeDataString(id)}?alt=media", to, ct);

    private string Version(string id, string version) => $"{host}/drive/v3/files/{Uri.EscapeDataString(id)}/revisions/{Uri.EscapeDataString(version)}";

    /// <summary>Wersje pliku, najnowsza na początku. Pusta lista, gdy pliku na Dysku już nie ma.</summary>
    public async Task<List<DriveVersion>> VersionsAsync(string id, CancellationToken ct)
    {
        var list = new List<DriveVersion>(); string page = "";
        try
        {
            do
            {
                var url = $"{host}/drive/v3/files/{Uri.EscapeDataString(id)}/revisions?pageSize=200&fields=nextPageToken,revisions(id,modifiedTime,size,md5Checksum,keepForever){(page.Length > 0 ? "&pageToken=" + Uri.EscapeDataString(page) : "")}";
                var json = await JsonAsync(() => new HttpRequestMessage(HttpMethod.Get, url), ct);
                string S(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
                if (json.TryGetProperty("revisions", out var all))
                    foreach (var e in all.EnumerateArray())
                        list.Add(new DriveVersion(S(e, "id"), DateTime.TryParse(S(e, "modifiedTime"), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var t) ? t : DateTime.UnixEpoch,
                            long.TryParse(S(e, "size"), out var size) ? size : 0, S(e, "md5Checksum"), e.TryGetProperty("keepForever", out var k) && k.ValueKind == JsonValueKind.True, false));
                page = S(json, "nextPageToken");
            } while (page.Length > 0);
        }
        catch (HttpRequestException e) when (e.StatusCode == HttpStatusCode.NotFound) { return list; }
        // Google nie obiecuje kolejności, a OrderByDescending zachowuje ją przy równych czasach – stąd Reverse
        list.Reverse(); list = list.OrderByDescending(v => v.Time).ToList();
        if (list.Count > 0) list[0] = list[0] with { Latest = true };
        return list;
    }

    /// <summary>Starszą wersję Google pozwala pobrać dopiero po oznaczeniu „zachowaj na zawsze”. Oznaczenie zdejmujemy od razu, bo takie wersje zajmują miejsce na Dysku.</summary>
    public async Task DownloadVersionAsync(string id, DriveVersion v, string to, CancellationToken ct)
    {
        if (v.Latest) { await DownloadAsync(id, to, ct); return; }
        Task Pin(bool on, CancellationToken c) => JsonAsync(() => new HttpRequestMessage(HttpMethod.Patch, Version(id, v.Id) + "?fields=id") { Content = JsonContent.Create(new { keepForever = on }) }, c);
        if (!v.Pinned) await Pin(true, ct);
        try { await FetchAsync(Version(id, v.Id) + "?alt=media", to, ct); }
        finally { if (!v.Pinned) try { await Pin(false, CancellationToken.None); } catch (Exception e) when (e is HttpRequestException or IOException or DriveSignedOutException or OperationCanceledException) { } }
    }

    private async Task FetchAsync(string url, string to, CancellationToken ct)
    {
        using var resp = await SendAsync(() => new HttpRequestMessage(HttpMethod.Get, url), ct);
        await using var file = new FileStream(to, FileMode.Create, FileAccess.Write);
        await resp.Content.CopyToAsync(file, ct);
    }
}
