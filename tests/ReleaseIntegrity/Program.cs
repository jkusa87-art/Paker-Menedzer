using Paker.Security;
using System.Net;
using System.IO.Compression;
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

Check(DistributionEndpoints.CatalogSources.SequenceEqual(new[] {
    "https://pakersoft.com/apps.json",
    "https://raw.githubusercontent.com/jkusa87-art/jkusa87-art.github.io/main/apps.json",
    "https://jkusa87-art.github.io/apps.json"
}), "direct canonical catalog with independent GitHub mirror and legacy fallback");
Check(DistributionEndpoints.CatalogSources.All(ReleaseIntegrity.IsHttps), "all fixed catalog endpoints use HTTPS");

var approvedFrames = Enumerable.Range(1, 5).Select(i => $"https://pakersoft.com/img/backup-original-f0{i}.png").ToArray();
Check(ApprovedPngMotion.Sources("backup", approvedFrames)?.Length == 5, "owner-approved five-frame animation");
foreach (var approvedId in new[] { "notepad", "books", "termo-s0-40" })
{
    var supplied = Enumerable.Range(1, 5).Select(i => $"https://pakersoft.com/img/{approvedId}-original-f0{i}.png").ToArray();
    Check(ApprovedPngMotion.Sources(approvedId, supplied)?.Length == 5, "owner-approved animation: " + approvedId);
}
Check(ApprovedPngMotion.Sources("pdf-reader", approvedFrames) == null, "other apps never animated by this feature");
Check(ApprovedPngMotion.Sources("backup", approvedFrames[..4]) == null, "incomplete frame list rejected");
var wrongFrames = approvedFrames.ToArray();
wrongFrames[2] = "https://evil.example/img/backup-original-f03.png";
Check(ApprovedPngMotion.Sources("backup", wrongFrames) == null, "external PNG frame rejected");
wrongFrames[2] = approvedFrames[3];
Check(ApprovedPngMotion.Sources("backup", wrongFrames) == null, "incorrect frame order rejected");
var png = new byte[33];
new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }.CopyTo(png, 0);
png[11] = 13;
"IHDR"u8.CopyTo(png.AsSpan(12));
System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(16), 384);
System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(20), 384);
png[24] = 8; png[25] = 6;
Check(ApprovedPngMotion.ValidFrame(png), "approved RGBA PNG header");
png[25] = 2;
Check(!ApprovedPngMotion.ValidFrame(png), "flattened RGB PNG rejected");
png[25] = 6; png[16] = 1;
Check(!ApprovedPngMotion.ValidFrame(png), "oversized PNG dimensions rejected");
Check(!ApprovedPngMotion.ValidFrame(new byte[ApprovedPngMotion.MaxFrameBytes + 1]), "oversized payload rejected");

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
Check(ReleaseIntegrity.LatestTag(repo, HttpStatusCode.Redirect, new Uri($"https://github.com/{repo}/releases/tag/{tag}")) == tag, "latest redirect belongs to requested repository");
Check(ReleaseIntegrity.LatestTag(repo, HttpStatusCode.Redirect, new Uri($"https://example.com/{repo}/releases/tag/{tag}")) == null, "reject external latest redirect");
Check(ReleaseIntegrity.LatestTag(repo, HttpStatusCode.Redirect, new Uri("https://github.com/jkusa87-art/Other/releases/tag/v9.0.0")) == null, "reject different repository");
Check(ReleaseIntegrity.LatestTag(repo, HttpStatusCode.NotFound, new Uri($"https://github.com/{repo}/releases/tag/{tag}")) == null, "reject non-redirect status");
var requested = ReleaseIntegrity.AssetUri(repo, tag, name, ".exe");
Check(ReleaseIntegrity.IsReadyResponse(requested, HttpStatusCode.Redirect, new Uri("https://release-assets.githubusercontent.com/asset")), "asset ready only on GitHub CDN redirect");
Check(!ReleaseIntegrity.IsReadyResponse(requested, HttpStatusCode.Redirect, new Uri("https://github.com/login")), "login redirect is not an asset");
Check(!ReleaseIntegrity.IsReadyResponse(requested, HttpStatusCode.NotFound, null), "missing asset is not ready");
Check(ReleaseIntegrity.ParseVersion("v1.2.3.4")! > ReleaseIntegrity.ParseVersion("v1.2.3.3"), "fourth version component preserved");
Check(ReleaseIntegrity.ParseVersion("1.2.3.0") == ReleaseIntegrity.ParseVersion("1.2.3"), "zero revision normalized");
Check(ReleaseIntegrity.ResolveAsset("TermoS040-{version}.apk", "v0.5", ".apk") == "TermoS040-0.5.apk", "versioned Android asset");
Check(ReleaseIntegrity.IsAndroidPackage("jkusa87-art/termo-s0-40", "pl.termo.s040"), "Termo package bound to its public repository");
Check(!ReleaseIntegrity.IsAndroidPackage("jkusa87-art/Paker", "pl.termo.s040"), "Termo package rejected from another repo");
Reject(() => ReleaseIntegrity.ResolveAsset("../Termo-{version}.apk", tag, ".apk"), "unsafe asset template");
Reject(() => ReleaseIntegrity.ResolveAsset("Termo-{version}.apk", "v0.5-alpha", ".apk"), "unstable asset tag");
const string sampleCatalog = "{\"format\":1,\"categories\":[{\"id\":\"tools\"}],\"apps\":[{\"id\":\"one\",\"category\":\"tools\"}]}";
Check(ReleaseIntegrity.ValidCatalog(sampleCatalog), "valid catalog");
Check(!ReleaseIntegrity.ValidCatalog(sampleCatalog.Replace("\"format\":1", "\"format\":2")), "unsupported catalog format");
Check(!ReleaseIntegrity.ValidCatalog(sampleCatalog.Replace("\"category\":\"tools\"", "\"category\":\"other\"")), "unknown category");
Check(!ReleaseIntegrity.ValidCatalog(sampleCatalog.Replace("{\"id\":\"one\",\"category\":\"tools\"}", "{\"id\":\"one\",\"category\":\"tools\"},{\"id\":\"ONE\",\"category\":\"tools\"}")), "duplicate app ID");
using (var oversized = new ByteArrayContent(new byte[64]))
    await RejectAsync(() => ReleaseIntegrity.ReadBoundedAsync(oversized, 32, default), "reject oversized response");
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
    var catalogText = File.ReadAllText(args[0]);
    Check(ReleaseIntegrity.ValidCatalog(catalogText), "catalog schema and unique IDs");
    using var catalog = JsonDocument.Parse(catalogText);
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
        if (item.TryGetProperty("android", out var android) && android.ValueKind == JsonValueKind.Object)
        {
            var package = android.GetProperty("package").GetString()!;
            var apkName = android.TryGetProperty("asset", out var ap) ? ap.GetString() : null;
            var releaseRepo = android.TryGetProperty("repo", out var ar) ? ar.GetString() : Prop("repo");
            Check(ReleaseIntegrity.IsRepo(releaseRepo) &&
                ReleaseIntegrity.IsAndroidPackage(releaseRepo, package) &&
                (string.IsNullOrEmpty(apkName) || ReleaseIntegrity.IsAssetTemplate(apkName, ".apk")), "catalog Android: " + Prop("id"));
        }
        if (Prop("icon") is string icon) Check(ReleaseIntegrity.IsHttps(icon), "catalog icon: " + Prop("id"));
        if (Prop("web") is string web) Check(ReleaseIntegrity.IsHttps(web), "catalog web: " + Prop("id"));
    }
}

var portableTestRoot = Path.Combine(Path.GetTempPath(), "PakerPortableTest-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(portableTestRoot);
try
{
    var archive = Path.Combine(portableTestRoot, "test.zip");
    var installedRoot = Path.Combine(portableTestRoot, "installed");
    void MakeZip(params (string Path, int Attributes)[] entries)
    {
        if (File.Exists(archive)) File.Delete(archive);
        using var zip = ZipFile.Open(archive, ZipArchiveMode.Create);
        foreach (var item in entries)
        {
            var entry = zip.CreateEntry(item.Path);
            entry.ExternalAttributes = item.Attributes;
            using var writer = new StreamWriter(entry.Open());
            writer.Write("synthetic bytes, not executed");
        }
    }
    MakeZip(("TermoS040/TermoS040.exe", 0), ("TermoS040/_internal/test.dat", 0));
    PortableZip.Install(archive, installedRoot, "v0.5");
    var installed = PortableZip.Find(installedRoot)!;
    Check(installed.Tag == "v0.5" && File.Exists(installed.Executable), "portable ZIP installs exact executable");
    if (OperatingSystem.IsWindows())
        Check(File.ReadAllText(installed.Executable + ":Zone.Identifier").Contains("ZoneId=3"), "portable executable retains Internet zone");
    MakeZip(("TermoS040/TermoS040.exe", 0), ("TermoS040/../../escape.exe", 0));
    Reject(() => PortableZip.Install(archive, installedRoot, "v0.6"), "portable path traversal rejected");
    Check(PortableZip.Find(installedRoot)?.Executable == installed.Executable && !File.Exists(Path.Combine(portableTestRoot, "escape.exe")), "failed update retains previous install");
    MakeZip(("TermoS040/TermoS040.exe", 0), ("TermoS040/link", unchecked((int)0xA0000000)));
    Reject(() => PortableZip.Install(archive, installedRoot, "v0.6"), "portable symlink rejected");
    MakeZip(("TermoS040/TermoS040.exe", 0), ("TermoS040/TERMOS040.exe", 0));
    Reject(() => PortableZip.Install(archive, installedRoot, "v0.6"), "case-insensitive duplicate rejected");
    MakeZip(("TermoS040/TermoS040.exe", 0), ("TermoS040/CON.txt", 0));
    Reject(() => PortableZip.Install(archive, installedRoot, "v0.6"), "Windows device path rejected");
    MakeZip(("TermoS040/other.exe", 0));
    Reject(() => PortableZip.Install(archive, installedRoot, "v0.6"), "wrong executable rejected");
    MakeZip(("TermoS040/TermoS040.exe", 0));
    PortableZip.Install(archive, installedRoot, "v0.6");
    Check(PortableZip.Find(installedRoot)?.Tag == "v0.6" && File.Exists(installed.Executable), "successful update switches pointer and retains old version");
    PortableZip.Remove(installedRoot);
    Check(PortableZip.Find(installedRoot) == null && !Directory.Exists(installedRoot), "portable uninstall removes only managed directory");
    if (args.Length > 1)
    {
        PortableZip.Install(args[1], installedRoot, "v0.5");
        var real = PortableZip.Find(installedRoot);
        Check(real != null && File.Exists(real.Executable), "real published Termo 0.5 archive extracted (not executed)");
        if (OperatingSystem.IsWindows()) Check(File.ReadAllText(real!.Executable + ":Zone.Identifier").Contains("ZoneId=3"), "real executable retains Internet zone");
        PortableZip.Remove(installedRoot);
    }
}
finally { Directory.Delete(portableTestRoot, recursive: true); }

var feedback = FeedbackLink.Build("paker-menedzer", "1.2.19", "Android", "pl");
Check(feedback == "https://jkusa87-art.github.io/feedback/index.html#lang=pl&app=paker-menedzer&version=1.2.19&platform=Android", "feedback fixed origin and allowlisted context");
Check(FeedbackLink.Build("x&body=secret", "1.2\n", "device serial", "de") == "https://jkusa87-art.github.io/feedback/index.html#lang=en", "feedback rejects injection and unknown platform");
Check(FeedbackLink.Build("pdf-reader", null, null, "en") == "https://jkusa87-art.github.io/feedback/index.html#lang=en&app=pdf-reader", "feedback for other apps does not guess version or platform");
{
    const string apkName = "Sample.apk";
    var valid = Metadata("sha256:" + hash, filename: apkName);
    var indexJson = "{\"" + repo + "\":" + valid + "}";
    int reads = 0, calls = 0;
    using var limited = new HttpClient(new FakeHandler(req =>
    {
        if (req.RequestUri!.Host == "raw.githubusercontent.com")
        {
            reads++;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(indexJson) };
        }
        calls++;
        var result = new HttpResponseMessage(HttpStatusCode.Forbidden);
        result.Headers.Add("X-RateLimit-Remaining", "0");
        result.Headers.Add("X-RateLimit-Reset", DateTimeOffset.UtcNow.AddMinutes(10).ToUnixTimeSeconds().ToString());
        return result;
    }));
    var android = new AndroidReleases(limited);
    for (int attempt = 0; attempt < 2; attempt++)
    {
        try { await android.FindAsync(repo, apkName, default, "v9.9.9"); throw new Exception("Stale tag accepted"); }
        catch (ReleaseLimitException e) { Check(e.RetryAt > DateTimeOffset.UtcNow.AddMinutes(8), "403 respects reset"); }
    }
    for (int i = 0; i < 8; i++)
        Check((await android.FindAsync(repo, apkName, default, tag))?.Sha256 == hash, "verified APK during API cooldown");
    Check(reads == 1 && calls == 1, "one snapshot and no repeated rate-limited calls");
    using var fallback = new HttpClient(new FakeHandler(req => new HttpResponseMessage(HttpStatusCode.OK) {
        Content = new StringContent(req.RequestUri!.Host == "raw.githubusercontent.com" ? indexJson.Replace(hash, "bad") : valid)
    }));
    Check((await new AndroidReleases(fallback).FindAsync(repo, apkName, default, tag))?.Sha256 == hash, "bad index falls back to validated API");
    using var broken = new HttpClient(new FakeHandler(req => new HttpResponseMessage(HttpStatusCode.OK) {
        Content = new StringContent((req.RequestUri!.Host == "raw.githubusercontent.com" ? indexJson : valid).Replace(hash, "bad"))
    }));
    await RejectAsync(async () => { await new AndroidReleases(broken).FindAsync(repo, apkName, default, tag); }, "reject bad digests from both sources");
}
Check(Paker.CatalogFilter.Matches("lacze pdf", "Łącze", "PDF"), "Catalog search across fields and Polish accents");
Check(!Paker.CatalogFilter.Matches("PDF CAD", "PDF Reader"), "All search terms must match");
Check(Paker.CatalogFilter.Label("xx") == Paker.CatalogFilter.Label("en"), "Search uses English fallback");
Check(Paker.CatalogFilter.Matches("測試", "中文測試"), "Search preserves Chinese");
Console.WriteLine($"Passed: {passed}");

sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        => Task.FromResult(respond(request));
}
