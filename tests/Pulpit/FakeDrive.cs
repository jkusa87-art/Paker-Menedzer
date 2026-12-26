using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

/// <summary>Udawany Dysk Google w pamięci: te same adresy i odpowiedzi, których używa DriveApi.</summary>
sealed class FakeDrive : HttpMessageHandler
{
    public sealed class F { public string Id = "", Name = "", Parent = "", Type = "application/octet-stream"; private byte[] data = Array.Empty<byte>(); public readonly List<R> Versions = new();
        /// <summary>Każda nowa treść to nowa wersja, jak na prawdziwym Dysku.</summary>
        public byte[] Data { get => data; set { if (Versions.Count > 0 && ReferenceEquals(data, value)) return; data = value; Versions.Add(new R { Id = "w" + (Versions.Count + 1), Data = value, Time = DateTime.UtcNow.AddSeconds(Versions.Count) }); } } public bool Trashed, Prop; public DateTime Time = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc); }
    public sealed class R { public string Id = ""; public byte[] Data = Array.Empty<byte>(); public DateTime Time; public bool Keep; }
    public readonly List<F> Files = new(); public int Writes, Fail, Expire; public string? HideId, BreakMove; public bool Revoked, BreakVersion;
    private int next; private string? pending; private JsonNode? pendingMeta;
    public F Add(string name, string parent, byte[]? data) { var f = new F { Id = "f" + ++next, Name = name, Parent = parent, Data = data ?? Array.Empty<byte>(), Type = data == null ? "application/vnd.google-apps.folder" : "application/octet-stream" }; Files.Add(f); return f; }
    public F Get(string id) => Files.First(f => f.Id == id);
    private bool Gone(F f) => f.Trashed || Files.FirstOrDefault(p => p.Id == f.Parent) is { } up && Gone(up);
    private object View(F f) => new { id = f.Id, name = f.Name, parents = new[] { f.Parent }, mimeType = f.Type, md5Checksum = f.Type.Contains("folder") ? null : Convert.ToHexString(MD5.HashData(f.Data)).ToLower(), size = f.Data.Length.ToString(), modifiedTime = f.Time.ToString("yyyy-MM-ddTHH:mm:ss.fffZ"), trashed = Gone(f) };
    private static HttpResponseMessage Json(object o, int code = 200) => new((HttpStatusCode)code) { Content = new StringContent(JsonSerializer.Serialize(o), Encoding.UTF8, "application/json") };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
    {
        var u = r.RequestUri!; var q = u.Query.TrimStart('?').Split('&').Select(p => p.Split('=', 2)).Where(p => p.Length == 2).ToDictionary(p => p[0], p => Uri.UnescapeDataString(p[1]));
        if (u.Host == "oauth2.googleapis.com")
        {
            var form = (await r.Content!.ReadAsStringAsync(ct)).Split('&').Select(p => p.Split('=', 2)).ToDictionary(p => p[0], p => Uri.UnescapeDataString(p[1]));
            if (Revoked) return Json(new { error = "invalid_grant" }, 400);
            if (form["grant_type"] == "authorization_code" && (form["code"] != "kod/1" || form["code_verifier"].Length < 43 || !form["redirect_uri"].StartsWith("http://127.0.0.1:"))) return Json(new { error = "invalid_grant" }, 400);
            var id = "x." + Convert.ToBase64String(Encoding.UTF8.GetBytes("{\"email\":\"jan@example.com\"}")).TrimEnd('=') + ".y";
            return Json(new { access_token = "a", expires_in = 3600, refresh_token = "r", scope = form.ContainsKey("noscope") ? "openid" : "openid " + Paker.Desktop.GoogleLogin.Scope, id_token = id });
        }
        if (r.Headers.Authorization?.Parameter != "a") return Json(new { }, 401);
        if (Expire > 0) { Expire--; return Json(new { }, 401); }
        if (Fail > 0) { Fail--; return Json(new { error = "rateLimitExceeded" }, 403); }
        var path = u.AbsolutePath; var idPart = path.EndsWith("/files") || path == "/session" ? null : path[(path.LastIndexOf('/') + 1)..];
        if (r.Method != HttpMethod.Get) Writes++;
        if (path.Contains("/revisions"))
        {
            var seg = path.Split('/'); int k = Array.IndexOf(seg, "revisions"); var owner = Files.FirstOrDefault(f => f.Id == seg[k - 1]); if (owner == null) return Json(new { }, 404);
            object Show(R v) => new { id = v.Id, modifiedTime = v.Time.ToString("yyyy-MM-ddTHH:mm:ss.fffZ"), size = v.Data.Length.ToString(), md5Checksum = Convert.ToHexString(MD5.HashData(v.Data)).ToLower(), keepForever = v.Keep };
            if (seg.Length == k + 1) { int at = q.TryGetValue("pageToken", out var t) ? int.Parse(t) : 0; var part = owner.Versions.Skip(at).Take(2).Select(Show); return at + 2 < owner.Versions.Count ? Json(new { nextPageToken = (at + 2).ToString(), revisions = part }) : Json(new { revisions = part }); }
            var one = owner.Versions.FirstOrDefault(v => v.Id == seg[k + 1]); if (one == null) return Json(new { }, 404);
            if (r.Method == HttpMethod.Patch) { one.Keep = (bool)JsonNode.Parse(await r.Content!.ReadAsStringAsync(ct))!["keepForever"]!; return Json(Show(one)); }
            return one.Keep ? new HttpResponseMessage { Content = new ByteArrayContent(BreakVersion ? new byte[] { 0 } : one.Data) } : Json(new { error = "notDownloadable" }, 403); // bez „zachowaj na zawsze” Google nie oddaje starszej wersji
        }
        if (path == "/session") { var data = await r.Content!.ReadAsByteArrayAsync(ct); var f = pending != null ? Get(pending) : Add((string)pendingMeta!["name"]!, (string)pendingMeta["parents"]![0]!, data); f.Data = data; f.Time = DateTime.UtcNow; return Json(View(f)); }
        if (path.StartsWith("/upload"))
        {
            if (q["uploadType"] == "resumable") { pending = idPart; pendingMeta = JsonNode.Parse(await r.Content!.ReadAsStringAsync(ct)); var ok = Json(new { }); ok.Headers.Location = new Uri("https://www.googleapis.com/session"); return ok; }
            var parts = ((MultipartContent)r.Content!).ToList(); var meta = JsonNode.Parse(await parts[0].ReadAsStringAsync(ct))!; var bytes = await parts[1].ReadAsByteArrayAsync(ct);
            var file = idPart != null ? Get(idPart) : Add((string)meta["name"]!, (string)meta["parents"]![0]!, bytes); file.Data = bytes; file.Time = DateTime.UtcNow; return Json(View(file));
        }
        if (r.Method == HttpMethod.Get && idPart == null)
        {
            var list = Files.Where(f => !Gone(f) && f.Id != HideId && (!q["q"].Contains("appProperties") || f.Prop)).ToList(); int at = q.TryGetValue("pageToken", out var t) ? int.Parse(t) : 0; // strony po 3, żeby sprawdzić stronicowanie
            return at + 3 < list.Count ? Json(new { nextPageToken = (at + 3).ToString(), files = list.Skip(at).Take(3).Select(View) }) : Json(new { files = list.Skip(at).Select(View) });
        }
        if (r.Method == HttpMethod.Post) { var m = JsonNode.Parse(await r.Content!.ReadAsStringAsync(ct))!; var f = Add((string)m["name"]!, (string?)m["parents"]?[0] ?? "moj-dysk", null); f.Prop = m["appProperties"] != null; return Json(View(f)); }
        var item = Files.FirstOrDefault(f => f.Id == idPart); if (item == null) return Json(new { }, 404);
        if (r.Method == HttpMethod.Get) return q.ContainsKey("alt") ? new HttpResponseMessage { Content = new ByteArrayContent(item.Data) } : Json(View(item));
        if (q.ContainsKey("addParents") && item.Name == BreakMove) return Json(new { }, 400);
        var change = JsonNode.Parse(await r.Content!.ReadAsStringAsync(ct))!; if (change["name"] is { } name) item.Name = (string)name!; if (change["trashed"] != null) item.Trashed = true;
        if (q.TryGetValue("addParents", out var to)) item.Parent = to; return Json(View(item));
    }
}
