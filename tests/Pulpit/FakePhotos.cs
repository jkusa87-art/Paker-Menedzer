using System.Net;
using System.Text;
using System.Text.Json;
using Paker.Desktop;

/// <summary>Udawane Zdjęcia Google (Picker API) przed udawanym Dyskiem: te same adresy, stronicowanie, przekierowanie filmów i błędy.</summary>
sealed class FakePhotos : DelegatingHandler
{
    public sealed class P { public string Id = "", Name = "", Mime = "image/jpeg", Status = ""; public byte[] Data = Array.Empty<byte>(); public int Cut, Code; }
    public readonly List<P> Picked = new(); public readonly FakeDrive Drive;
    /// <summary>Po tylu zapytaniach wybór jest gotowy; Offline = tyle kolejnych zapytań kończy się brakiem sieci.</summary>
    public int After = 2, Offline, Created, Deleted, Lists, Downloads, Fail, SignIns; public bool Off, Gone, NoScope, Redirect = true; public string? Evil;
    private int asked;
    public FakePhotos(FakeDrive drive) : base(drive) { Drive = drive; }
    private static HttpResponseMessage Json(object o, int code = 200) => new((HttpStatusCode)code) { Content = new StringContent(JsonSerializer.Serialize(o), Encoding.UTF8, "application/json") };
    private object Session(bool ready) => ready ? new { id = "s1", pickerUri = "https://photos.google.com/picker/s1", mediaItemsSet = true } : new { id = "s1", pickerUri = Evil ?? "https://photos.google.com/picker/s1", pollingConfig = new { pollInterval = "0.1s", timeoutIn = "1800s" }, expireTime = DateTime.UtcNow.AddHours(2).ToString("o"), mediaItemsSet = false };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
    {
        var u = r.RequestUri!;
        if (u.Host == "oauth2.googleapis.com" && (await r.Content!.ReadAsStringAsync(ct)).Contains("grant_type=authorization_code"))
        {
            SignIns++; Drive.Revoked = false;
            return Json(new { access_token = "a", expires_in = 3600, refresh_token = "rz", scope = NoScope ? "openid" : "openid " + PhotosApi.Scope, id_token = "x." + Convert.ToBase64String(Encoding.UTF8.GetBytes("{\"email\":\"jan@example.com\"}")).TrimEnd('=') + ".y" });
        }
        bool api = u.Host == "photospicker.googleapis.com", file = u.Host.EndsWith("googleusercontent.com");
        if (!api && !file) return await base.SendAsync(r, ct);
        if (r.Headers.Authorization?.Parameter != "a") return Json(new { }, 401);
        if (Offline > 0) { Offline--; throw new HttpRequestException("brak sieci"); }
        if (Fail > 0) { Fail--; return Json(new { }, 503); }
        if (file)
        {
            Downloads++; var name = u.AbsolutePath.Trim('/'); bool video = name.EndsWith("=dv"); var p = Picked.First(p => p.Id == name.Split('=')[0]);
            if (p.Code > 0) return Json(new { }, p.Code);
            if (video && Redirect && u.Host.StartsWith("lh3.")) { var go = new HttpResponseMessage(HttpStatusCode.Found); go.Headers.Location = new Uri("https://video-downloads.googleusercontent.com/" + name); return go; }
            HttpContent body = p.Cut-- > 0 ? new Broken(p.Data) : new ByteArrayContent(p.Data); body.Headers.ContentType = new(p.Mime); return new HttpResponseMessage { Content = body };
        }
        if (Off) return Json(new { error = new { code = 403, status = "PERMISSION_DENIED", details = new[] { new { reason = "SERVICE_DISABLED" } } } }, 403);
        if (u.AbsolutePath == "/v1/sessions") { Created++; asked = 0; return Json(Session(false)); }
        if (r.Method == HttpMethod.Delete) { Deleted++; return Json(new { }); }
        if (Gone) return Json(new { }, 404);
        if (u.AbsolutePath == "/v1/sessions/s1") return Json(Session(++asked > After));
        Lists++; int at = u.Query.Contains("pageToken=") ? int.Parse(u.Query.Split("pageToken=")[1]) : 0; // strony po 3
        var part = Picked.Skip(at).Take(3).Select(p => new { id = p.Id, type = p.Mime.StartsWith("video") ? "VIDEO" : "PHOTO", mediaFile = new { baseUrl = "https://lh3.googleusercontent.com/" + p.Id, mimeType = p.Mime, filename = p.Name, mediaFileMetadata = new { videoMetadata = p.Status.Length > 0 ? new { processingStatus = p.Status } : null } } });
        return at + 3 < Picked.Count ? Json(new { mediaItems = part, nextPageToken = (at + 3).ToString() }) : Json(new { mediaItems = part });
    }

    /// <summary>Połączenie zrywa się w połowie pliku.</summary>
    private sealed class Broken : HttpContent
    {
        private readonly byte[] data; public Broken(byte[] data) => this.data = data;
        protected override Task<Stream> CreateContentReadStreamAsync() => Task.FromResult<Stream>(new Half(data));
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => throw new IOException("zerwane");
        protected override bool TryComputeLength(out long length) { length = data.Length; return true; }
        private sealed class Half : MemoryStream
        {
            public Half(byte[] d) : base(d, 0, d.Length / 2) { }
            public override ValueTask<int> ReadAsync(Memory<byte> b, CancellationToken ct = default) => Position == Length ? throw new IOException("zerwane") : base.ReadAsync(b, ct);
        }
    }
}
