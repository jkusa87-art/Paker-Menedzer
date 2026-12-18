using Paker.Security;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

const string repo = "jkusa87-art/Paker";
const string tag = "v1.2.3";
const string name = "Paker-Windows.exe";
var bytes = Encoding.UTF8.GetBytes("synthetic installer bytes, never executed");
var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
string Metadata(string? digest, string? url = null, string release = tag, bool draft = false, long? size = null, string? filename = null) =>
    JsonSerializer.Serialize(new { tag_name = release, draft, prerelease = false, assets = new[] { new {
        name = filename ?? name, size = size ?? bytes.Length, digest, state = "uploaded",
        browser_download_url = url ?? $"https://github.com/{repo}/releases/download/{release}/{filename ?? name}" } } });
int passed = 0;
void Check(bool ok, string description)
{
    if (!ok) throw new Exception("FAIL: " + description);
    passed++;
    Console.WriteLine("OK: " + description);
}
void Reject(Action act, string description)
{
    try { act(); } catch (InvalidDataException) { Check(true, description); return; }
    throw new Exception("FAIL: " + description);
}
async Task RejectAsync(Func<Task> act, string description)
{
    try { await act(); } catch (InvalidDataException) { Check(true, description); return; }
    throw new Exception("FAIL: " + description);
}

var asset = ReleaseIntegrity.ReadAsset(Metadata("sha256:" + hash), repo, tag, name, ".exe")!;
Check(asset.Size == bytes.Length && asset.Sha256 == hash, "valid exact asset");
Reject(() => ReleaseIntegrity.ReadAsset(Metadata(null), repo, tag, name, ".exe"), "missing digest");
Reject(() => ReleaseIntegrity.ReadAsset(Metadata("sha256:not-a-hash"), repo, tag, name, ".exe"), "malformed digest");
Reject(() => ReleaseIntegrity.ReadAsset(Metadata("sha256:" + hash, url: "https://example.com/file.exe"), repo, tag, name, ".exe"), "wrong download origin");
Reject(() => ReleaseIntegrity.ReadAsset(Metadata("sha256:" + hash, draft: true), repo, tag, name, ".exe"), "draft");
Reject(() => ReleaseIntegrity.ReadAsset(Metadata("sha256:" + hash, release: "v1.2.4"), repo, tag, name, ".exe"), "wrong tag");
Reject(() => ReleaseIntegrity.ReadAsset(Metadata("sha256:" + hash, size: 0), repo, tag, name, ".exe"), "invalid size");
Check(ReleaseIntegrity.ReadAsset(Metadata("sha256:" + hash, filename: "Different.exe"), repo, tag, name, ".exe") is null, "never substitutes another named file");
Reject(() => ReleaseIntegrity.AssetUri("other/Paker", tag, name, ".exe"), "foreign owner");
Reject(() => ReleaseIntegrity.AssetUri(repo, tag, "../evil.exe", ".exe"), "path traversal");
Reject(() => ReleaseIntegrity.AssetUri(repo, tag, name + "\n", ".exe"), "trailing newline");
Reject(() => ReleaseIntegrity.AssetUri(repo, "../latest", name, ".exe"), "unsafe tag");
Check(!ReleaseIntegrity.IsHttps("file:///C:/test.exe") && !ReleaseIntegrity.IsHttps("https://user@example.com"), "unsafe links");
Check(ReleaseIntegrity.IsExeName("Prosty Skaner Dokumentów by Paker.exe"), "existing localized executable name");
Reject(() => ReleaseIntegrity.AssetUri(repo, tag, "CON.exe", ".exe"), "reserved Windows device name");
var temp = Path.Combine(Path.GetTempPath(), "PakerIntegrityTest-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(temp);
try
{
    var dest = Path.Combine(temp, name);
    using var good = new HttpClient(new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) }));
    await ReleaseIntegrity.DownloadAsync(good, asset, dest, null, default);
    Check(File.ReadAllBytes(dest).SequenceEqual(bytes), "verified bytes");
    File.Delete(dest);
    using var corrupt = new HttpClient(new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[bytes.Length]) }));
    await RejectAsync(() => ReleaseIntegrity.DownloadAsync(corrupt, asset, dest, null, default), "reject corrupted download");
    Check(!File.Exists(dest), "corrupted file cleaned");
    using var truncated = new HttpClient(new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes[..^1]) }));
    await RejectAsync(() => ReleaseIntegrity.DownloadAsync(truncated, asset, dest, null, default), "reject incorrect length");
    using var redirect = new HttpClient(new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.Redirect) { Headers = { Location = new Uri("https://example.com/asset") } }));
    await RejectAsync(() => ReleaseIntegrity.DownloadAsync(redirect, asset, dest, null, default), "reject unexpected redirect");
    using var allowed = new HttpClient(new FakeHandler(r => r.RequestUri!.Host == "github.com"
        ? new HttpResponseMessage(HttpStatusCode.Redirect) { Headers = { Location = new Uri("https://release-assets.githubusercontent.com/example") } }
        : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) }));
    await ReleaseIntegrity.DownloadAsync(allowed, asset, dest, null, default);
    Check(File.ReadAllBytes(dest).SequenceEqual(bytes), "approved GitHub redirect");
    try { await ReleaseIntegrity.DownloadAsync(good, asset, dest, null, default); throw new Exception("FAIL: preexisting file"); }
    catch (IOException) { Check(File.ReadAllBytes(dest).SequenceEqual(bytes), "preexisting file not overwritten/deleted"); }
}
finally { Directory.Delete(temp, true); }
if (args.Length > 0)
{
    using var catalog = JsonDocument.Parse(File.ReadAllText(args[0]));
    foreach (var item in catalog.RootElement.GetProperty("apps").EnumerateArray())
    {
        string? Prop(string key) => item.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        Check(ReleaseIntegrity.IsId(Prop("id")), "catalog id: " + Prop("id"));
        if (Prop("asset") is string filename)
            Check(ReleaseIntegrity.IsRepo(Prop("repo"))
                && ReleaseIntegrity.IsAssetName(filename.Replace("{version}", "1.0.0"), ".exe")
                && ReleaseIntegrity.IsExeName(Prop("exe"))
                && ReleaseIntegrity.IsId(Prop("uninstallKey"))
                && Prop("silentArgs") == "/S", "catalog Windows: " + Prop("id"));
        if (Prop("icon") is string icon) Check(ReleaseIntegrity.IsHttps(icon), "catalog icon: " + Prop("id"));
        if (Prop("web") is string web) Check(ReleaseIntegrity.IsHttps(web), "catalog web: " + Prop("id"));
    }
}
Console.WriteLine($"Passed: {passed}");

sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        => Task.FromResult(respond(request));
}
