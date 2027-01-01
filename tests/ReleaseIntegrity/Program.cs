using Paker.Security;
using Paker.Intelligence;
using System.Net;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

if (args is ["--windows-beta", var betaFolder])
{
    // Real download of the pinned beta from the website; the workflow then installs it on Windows.
    using var direct = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });
    Console.WriteLine(await SecurityWindowsBeta.DownloadAsync(direct, betaFolder, null, default));
    return;
}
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


{
    string BetaMeta(bool prerelease = true, bool draft = false, string? digest = null, long size = SecurityAndroidBeta.Size,
        string? url = null, string? actualTag = null, bool duplicate = false)
    {
        var item = new { name = SecurityAndroidBeta.Name, state = "uploaded", size,
            digest = digest ?? "sha256:" + SecurityAndroidBeta.Sha256, browser_download_url = url ?? SecurityAndroidBeta.DownloadUrl };
        return JsonSerializer.Serialize(new { tag_name = actualTag ?? SecurityAndroidBeta.Tag, prerelease, draft,
            assets = duplicate ? new[] { item, item } : new[] { item } });
    }
    var beta = SecurityAndroidBeta.ReadAsset(BetaMeta());
    Check(beta.Sha256 == SecurityAndroidBeta.Sha256 && beta.Size == SecurityAndroidBeta.Size && beta.Url.AbsoluteUri == SecurityAndroidBeta.DownloadUrl, "explicit beta exact pinned artifact");
    Reject(() => SecurityAndroidBeta.ReadAsset(BetaMeta(prerelease:false)), "beta refuses stable release");
    Reject(() => SecurityAndroidBeta.ReadAsset(BetaMeta(draft:true)), "beta refuses draft");
    Reject(() => SecurityAndroidBeta.ReadAsset(BetaMeta(digest:"sha256:" + new string('0',64))), "beta refuses changed SHA256");
    Reject(() => SecurityAndroidBeta.ReadAsset(BetaMeta(size:1)), "beta refuses changed size");
    Reject(() => SecurityAndroidBeta.ReadAsset(BetaMeta(url:"https://github.com/other/other/a.apk")), "beta refuses changed URL");
    Reject(() => SecurityAndroidBeta.ReadAsset(BetaMeta(actualTag:"v1.2.26")), "beta refuses unrelated release tag");
    Reject(() => SecurityAndroidBeta.ReadAsset(BetaMeta(duplicate:true)), "beta refuses duplicate assets");
    Check(!ReleaseIntegrity.IsTag(SecurityAndroidBeta.Tag), "beta tag excluded from ordinary stable lookup");
    Reject(() => ReleaseIntegrity.ReadAsset(BetaMeta(),SecurityAndroidBeta.Repo,null,SecurityAndroidBeta.Name,".apk"), "stable reader excludes beta");
    Check(SecurityAndroidBeta.MatchesIdentity(SecurityAndroidBeta.Package,SecurityAndroidBeta.VersionName,25,new[]{SecurityAndroidBeta.Certificate.ToUpperInvariant()}),"beta accepts exact identity");
    Check(!SecurityAndroidBeta.MatchesIdentity(SecurityAndroidBeta.Package,SecurityAndroidBeta.VersionName,24,new[]{SecurityAndroidBeta.Certificate}),"beta rejects downgrade");
    Check(!SecurityAndroidBeta.MatchesIdentity(SecurityAndroidBeta.Package,"0.20.0",25,new[]{SecurityAndroidBeta.Certificate}),"beta requires exact suffix");
    Check(!SecurityAndroidBeta.MatchesIdentity(SecurityAndroidBeta.Package+".pilot",SecurityAndroidBeta.VersionName,25,new[]{SecurityAndroidBeta.Certificate}),"beta rejects pilot");
    Check(!SecurityAndroidBeta.MatchesIdentity(SecurityAndroidBeta.Package,SecurityAndroidBeta.VersionName,25,new[]{new string('0',64)}),"beta rejects wrong signer");
    Check(!SecurityAndroidBeta.MatchesIdentity(SecurityAndroidBeta.Package,SecurityAndroidBeta.VersionName,25,new[]{SecurityAndroidBeta.Certificate,SecurityAndroidBeta.Certificate}),"beta rejects multiple signers");
}

{
var smart = new[] {
    new SmartApp("office","Office",true,true,false),
    new SmartApp("pdf-editor","PDF editor",false,true,false),
    new SmartApp("disk-tools","Disk",false,true,false),
    new SmartApp("partition-tools","Partition",false,true,false),
    new SmartApp("recorder","Recorder",false,true,false),
    new SmartApp("no-release","Not published",false,false,false,new[]{"photo-edit","unknown"}),
    new SmartApp("future","Future editor",false,true,false,new[]{"video-edit","audio-edit"})
};
var external = IntelligenceEngine.ExternalCapabilities(new[]{"Microsoft Office 2024","DiskGenius"},false);
Check(external.SetEquals(new[]{"documents","partition"}),"local inventory capability mapping");
Check(IntelligenceEngine.ExternalCapabilities(new[]{"com.adobe.reader","com.adobe.reader.fake"},true).SetEquals(new[]{"pdf-read"}),"Android exact package match");
Check(IntelligenceEngine.Infer(smart,external).Contains("office") && IntelligenceEngine.Infer(smart,external).Contains("service"),"multi-profile inference");
Check(IntelligenceEngine.RunningCapabilities(new[]{"WINWORD","vlc","vlc-helper","C:/vlc.exe","unrecognized"}).SetEquals(new[]{"documents","video-play"}),"exact running tool rules ignore paths and lookalikes");
Check(IntelligenceEngine.InferActiveProfiles(new[]{"pdf-read","video-play"}).SequenceEqual(new[]{"office","video"}),"active PDF and video tools suggest distinct profiles");
Check(IntelligenceEngine.InferActiveProfiles(Array.Empty<string>()).Length==0,"no activity profile without signal");
Check(IntelligenceEngine.RunningCapabilities(Array.Empty<string>()).Count==0,"no active tool evidence does not invent activity");
Check(SmartFeedback.Normalize(new[]{"pdf-editor","pdf-editor","../private","https://example.com","office"}).SequenceEqual(new[]{"office","pdf-editor"}),"local feedback only valid distinct IDs");
Check(SmartFeedback.Filter(smart,new[]{"office","pdf-editor"}).Any(a=>a.Id=="office") && !SmartFeedback.Filter(smart,new[]{"office","pdf-editor"}).Any(a=>a.Id=="pdf-editor"),"hidden suggestions exclude new candidates but preserve coverage of installed apps");
Check(IntelligenceEngine.PakerAlternatives(smart,new[]{"service"},external).Select(a=>a.Id).SequenceEqual(new[]{"partition-tools"}),"existing external capability receives separate optional Paker alternative");
Check(IntelligenceEngine.PakerAlternatives(smart,new[]{"office"},external).Length==0,"never offer installed app as alternative");
Check(IntelligenceEngine.PakerAlternatives(smart,new[]{"video"},external).Length==0,"no alternatives unrelated to selected needs");
var officeRecs=IntelligenceEngine.Recommend(smart,new[]{"office"},external);
Check(officeRecs.Select(r=>r.App.Id).SequenceEqual(new[]{"pdf-editor"}),"office recommends missing relevant app only");
var combined = IntelligenceEngine.Recommend(smart,new[]{"office","service","video"},external);
Check(combined.Any(r=>r.App.Id=="disk-tools") && combined.Any(r=>r.App.Id=="future") && !combined.Any(r=>r.App.Id=="partition-tools"),"mixed profile skips existing equivalent");
Check(combined.Count(r=>r.App.Id=="future")==1,"one application fills multiple capabilities");
Check(IntelligenceEngine.Recommend(smart,new[]{"photo"},external).Single().Installable==false,"unavailable release never installable");
Check(IntelligenceEngine.Unfilled(smart,new[]{"photo"},external).Contains("photo-edit"),"unavailable capability shown");
var mixedReadiness = new[]{
    new SmartApp("future-suite","Future suite",false,false,false,new[]{"video-edit","audio-edit"}),
    new SmartApp("ready-audio","Ready audio",false,true,false,new[]{"audio-edit"})
};
var mixedRecs = IntelligenceEngine.Recommend(mixedReadiness,new[]{"video"},Array.Empty<string>());
Check(mixedRecs.Length==2 && mixedRecs[0].App.Id=="ready-audio" && mixedRecs[0].Installable &&
    mixedRecs[1].App.Id=="future-suite" && !mixedRecs[1].Installable,"available recommendation not masked by unavailable suite");
Check(IntelligenceEngine.Unfilled(mixedReadiness,new[]{"video"},Array.Empty<string>()).Contains("video-edit") &&
    !IntelligenceEngine.Unfilled(mixedReadiness,new[]{"video"},Array.Empty<string>()).Contains("audio-edit"),"available and unavailable capabilities remain distinct");
var reversedRecs = IntelligenceEngine.Recommend(mixedReadiness.Reverse(),new[]{"video"},Array.Empty<string>());
Check(reversedRecs.SequenceEqual(mixedRecs),"recommendations independent of catalog ordering");
var suiteCandidates=new[]{
    new SmartApp("a-video","Video",false,true,false,new[]{"video-edit"}),
    new SmartApp("b-audio","Audio",false,true,false,new[]{"audio-edit"}),
    new SmartApp("z-suite","Media suite",false,true,false,new[]{"video-edit","audio-edit"}),
    new SmartApp("unrelated","Unrelated",false,true,false,new[]{"documents","pdf-read","pdf-edit"})
};
var compact=IntelligenceEngine.Recommend(suiteCandidates,new[]{"video"},Array.Empty<string>());
Check(compact.Length==1 && compact[0].App.Id=="z-suite","multi-capability suite avoids redundant installs");
Check(IntelligenceEngine.Recommend(suiteCandidates.Reverse(),new[]{"video"},Array.Empty<string>()).SequenceEqual(compact),"suite selection stable across catalog order");
var existingAudio=IntelligenceEngine.Recommend(suiteCandidates,new[]{"video"},new[]{"audio-edit"});
Check(existingAudio.Length==1 && existingAudio[0].App.Id=="a-video","already covered capability does not increase recommendation score");
var noNeed=IntelligenceEngine.Recommend(suiteCandidates,new[]{"video"},new[]{"video-edit","audio-edit"});
Check(noNeed.Length==0,"irrelevant capabilities never inflate scores");
Check(IntelligenceEngine.ProfileCapabilityLabels(suiteCandidates[2],new[]{"video"},false)=="video editing, audio editing","recommendation lists both matching capabilities in English");
Check(IntelligenceEngine.ProfileCapabilityLabels(suiteCandidates[2],new[]{"video"},true)=="montaż wideo, edycja dźwięku","recommendation lists both matching capabilities in Polish");


Check(IntelligenceEngine.Recommend(smart,Array.Empty<string>(),external).Length==0,"no selected profile no suggestions");
Check(IntelligenceEngine.Capabilities(smart[5]).SequenceEqual(new[]{"photo-edit"}),"unknown catalog capabilities ignored");
Check(!IntelligenceEngine.Infer(Array.Empty<SmartApp>(),Array.Empty<string>()).Any(),"empty inventory no invented profile");

Check(IntelligenceEngine.Capabilities(new SmartApp("paker","Paker",true,true,false)).SequenceEqual(new[]{"archive"}),"archiver is not a file manager");
Check(IntelligenceEngine.LowStorage(new SmartHardware(2,1000000000,100)) && !IntelligenceEngine.LowStorage(new SmartHardware(2,1000000000,-1)),"low storage gate and unknown distinction");
Check(IntelligenceEngine.Alternatives(new[]{"video-edit"},false,false).Contains("Shotcut"),"video editing gap has informational alternative");

Check(SmartWorkspace.ProfileIds(new[]{"video","office","video","unknown"}).SequenceEqual(new[]{"office","video"}),"workspace validates selected profiles");
Check(SmartWorkspace.PersonalCatalog(smart,new[]{"office"}).Select(a=>a.Id).ToHashSet().SetEquals(new[]{"office","pdf-editor"}),"personal catalogue filters profile without changing ordinary catalogue");
Check(SmartWorkspace.PersonalCatalog(smart,new[]{"video"}).First().Id=="future","personal catalogue ranks multiple capabilities first");
Check(SmartWorkspace.PersonalCatalog(smart,new[]{"office"},"PDF").Single().Id=="pdf-editor","personal catalogue query");
Check(SmartWorkspace.PersonalCatalog(smart,Array.Empty<string>()).Length==0,"no profile no personalized catalogue");
var pack=SmartWorkspace.EncodePack(new[]{"office","pdf-editor","unknown"});
Check(SmartWorkspace.DecodePack(pack).SequenceEqual(new[]{"office","pdf-editor","unknown"}),"migration pack roundtrip with IDs only");
Check(SmartWorkspace.ResolvePack(SmartWorkspace.DecodePack(pack),smart).Single().Id=="pdf-editor","migration resolves current catalogue and skips installed and unknown");
Check(SmartWorkspace.ResolvePack(new[]{"no-release"},smart).Length==0,"migration skips unavailable releases");
Reject(()=>SmartWorkspace.EncodePack(new[]{"office","office"}),"migration rejects duplicate export");
Reject(()=>SmartWorkspace.DecodePack(Encoding.UTF8.GetBytes("{\"format\":2,\"apps\":[\"office\"]}")),"migration rejects unknown format");
Reject(()=>SmartWorkspace.DecodePack(Encoding.UTF8.GetBytes("{\"format\":1,\"apps\":[\"office\"],\"url\":\"https://example.com\"}")),"migration rejects URLs and extra fields");
Reject(()=>SmartWorkspace.DecodePack(Encoding.UTF8.GetBytes("{\"format\":1,\"apps\":[\"../office\"]}")),"migration rejects traversal");
Reject(()=>SmartWorkspace.DecodePack(Encoding.UTF8.GetBytes("{\"format\":1,\"apps\":[\"office\",\"office\"]}")),"migration rejects duplicate IDs");
Reject(()=>SmartWorkspace.DecodePack(Encoding.UTF8.GetBytes("{\"format\":1,\"format\":1,\"apps\":[\"office\"]}")),"migration rejects duplicate fields");
Reject(()=>SmartWorkspace.DecodePack(Encoding.UTF8.GetBytes("{\"format\":\"1\",\"apps\":[\"office\"]}")),"migration rejects nonnumeric format");
Reject(()=>SmartWorkspace.DecodePack(new byte[SmartWorkspace.MaxPackBytes+1]),"migration rejects oversized input");
Reject(()=>SmartWorkspace.ReadPack(new MemoryStream(new byte[SmartWorkspace.MaxPackBytes+1])),"migration bounds stream reads");
{
    var migratedIds = SmartWorkspace.DecodePack(SmartWorkspace.EncodePack(new[]{ "office", "recorder", "pdf-editor", "no-release" }));
    var visiblePack = SmartWorkspace.ResolvePack(migratedIds, SmartFeedback.Filter(smart, new[]{ "pdf-editor" }));
    Check(visiblePack.Select(a => a.Id).SequenceEqual(new[]{ "recorder" }),
        "Windows migration respects hidden suggestions, installed and unavailable apps");
    Check(SmartWorkspace.ResolvePack(migratedIds, SmartFeedback.Filter(smart, Array.Empty<string>()))
        .Select(a => a.Id).ToHashSet().SetEquals(new[]{ "recorder", "pdf-editor" }),
        "Resetting hidden suggestions restores eligible pack entries");

    // Same pure adapter called from the Android document picker. Only IDs from
    // an SDK pack and apps checked by the Android host may reach the review.
    var androidPackIds = PakerMenedzer.Droid.SmartPackReview.Read(new MemoryStream(
        Encoding.UTF8.GetBytes("""{"format":1,"apps":["office","pdf-editor","recorder","disk-tools","unknown","partition-tools","no-release"]}""")));
    var checkedAssets = new HashSet<string>(StringComparer.Ordinal)
        { "office", "pdf-editor", "recorder", "disk-tools", "partition-tools" };
    var host = smart.Select(a => a with { Ready = false }).ToArray();
    SmartApp[] Preview(string[] profiles) => PakerMenedzer.Droid.SmartPackReview.Resolve(
        androidPackIds, host, checkedAssets, new[] { "partition-tools" }, profiles,
        app => app.Id == "disk-tools" ? SmartFit.Mismatch : SmartFit.Unknown);
    var reviewed = Preview(Array.Empty<string>());
    Check(reviewed.Select(a => a.Id).ToHashSet().SetEquals(new[]{ "pdf-editor", "recorder" }),
        "Android review skips installed, hidden, mismatched, unavailable and unknown IDs");
    Check(reviewed.All(a => !a.Ready), "Android import never turns recommendations into installable rows");
    Check(Preview(new[]{ "office" }).Single().Id == "pdf-editor", "Android review can filter by saved profiles");
    checkedAssets.Remove("pdf-editor");
    Check(Preview(new[]{ "office" }).Length == 0, "Android review rechecks withdrawn assets");
    Reject(() => PakerMenedzer.Droid.SmartPackReview.Read(new MemoryStream(
        Encoding.UTF8.GetBytes("""{"format":1,"apps":["office"],"command":"run"}"""))),
        "Android document rejects extra instructions");
    Reject(() => PakerMenedzer.Droid.SmartPackReview.Read(new MemoryStream(new byte[SmartWorkspace.MaxPackBytes + 1])),
        "Android document limits bytes before parsing");
    var reader = new PakerMenedzer.Droid.SmartPackReader();
    using var gate = new ManualResetEventSlim(false);
    var delayed = reader.ReadAsync(() =>
    {
        if (!gate.Wait(TimeSpan.FromSeconds(10))) throw new TimeoutException();
        return new MemoryStream(SmartWorkspace.EncodePack(new[]{ "office" }));
    });
    try
    {
        try { await delayed.WaitAsync(TimeSpan.FromMilliseconds(20)); throw new Exception("Stalled provider was not bounded"); }
        catch (TimeoutException) { Check(reader.IsBusy, "Android timeout keeps provider read locked"); }
        Reject(() => reader.ReadAsync(() => new MemoryStream()), "Android denies overlapping provider reads");
    }
    finally { gate.Set(); }
    Check((await delayed).Single() == "office" && !reader.IsBusy, "Android releases slot after provider closes");
    await RejectAsync(() => reader.ReadAsync(() => new MemoryStream()), "Android rejects malformed provider data");
    Check(!reader.IsBusy, "Android reader recovers from malformed data");
}

var hardware=new SmartHardwareFacts(8L*1024*1024*1024,8,"x64",50L*1024*1024*1024);
var winBuild=SmartReleaseRequirements.Find("jkusa87-art/Paker","v1.8.16","Paker-Windows.exe");
Check(winBuild?.Commit=="4dd520d66dd02ef73ee04f1d6aca7b2e46b7b1f5","exact source-bound Windows evidence");
Check(SmartReleaseRequirements.Find("jkusa87-art/Paker","v1.8.17","Paker-Windows.exe")==null,"unknown new version");
Check(SmartReleaseRequirements.Find("jkusa87-art/Paker","v1.8.16","Other.exe")==null,"no asset substitution");
Check(SmartReleaseRequirements.Find("jkusa87-art/Other","v1.8.16","Paker-Windows.exe")==null,"no repo substitution");
Check(SmartReleaseRequirements.AssessBuild(winBuild,hardware)==SmartFit.MeetsDeclared,"x64 release architecture");
Check(SmartReleaseRequirements.AssessBuild(winBuild,hardware with {Architecture="x86"})==SmartFit.Mismatch,"32bit Windows cannot use x64");
Check(SmartReleaseRequirements.AssessBuild(winBuild,hardware with {Architecture="arm64"})==SmartFit.Unknown,"ARM64 emulation unknown");
var androidBuild=SmartReleaseRequirements.Find("jkusa87-art/Paker","v1.8.16","Paker-Android.apk","io.github.jkusa87art.paker");
Check(androidBuild?.MinAndroidApi==26,"Android API source requirement");
Check(SmartReleaseRequirements.Find("jkusa87-art/Paker","v1.8.16","Paker-Android.apk","wrong.package")==null,"wrong package rejected");
Check(SmartReleaseRequirements.AssessBuild(androidBuild,hardware with {AndroidApi=25,AndroidAbis=new[]{"arm64-v8a"}})==SmartFit.Mismatch,"Android API too old");
Check(SmartReleaseRequirements.AssessBuild(androidBuild,hardware with {AndroidApi=34,AndroidAbis=new[]{"x86"}})==SmartFit.Mismatch,"unsupported Android ABI");
Check(SmartReleaseRequirements.AssessBuild(androidBuild,hardware with {AndroidApi=34,AndroidAbis=new[]{"arm64-v8a","armeabi-v7a"}})==SmartFit.MeetsDeclared,"supported ABI/API");
Check(SmartReleaseRequirements.AssessBuild(androidBuild,hardware with {AndroidApi=34})==SmartFit.Unknown,"missing ABI unknown");
Check(SmartReleaseRequirements.AssessBuild(androidBuild,hardware with {AndroidAbis=new[]{"arm64-v8a"}})==SmartFit.Unknown,"missing API unknown");
Check(SmartReleaseRequirements.Combine(new SmartRequirements{MinRamMiB=999999},winBuild,hardware)==SmartFit.Mismatch,"catalogue RAM mismatch preserved");
Check(SmartReleaseRequirements.Combine(null,null,hardware)==SmartFit.Unknown,"unverified requirements unknown");
Check(SmartReleaseRequirements.AssessBuild(SmartReleaseRequirements.Find("jkusa87-art/WiFi-Scanner-by-Paker","v1.1.15","WiFiScanner-Android.apk","io.github.jkusa87art.wifiscanner"),hardware with {AndroidApi=24})==SmartFit.MeetsDeclared,"Gradle min API only");
Check(SmartDiagnostics.Assess(null,hardware)==SmartFit.Unknown,"missing requirements unknown");
Check(SmartDiagnostics.Assess(new SmartRequirements(),hardware)==SmartFit.Unknown,"empty requirements unknown");
Check(SmartDiagnostics.Assess(new SmartRequirements{MinRamMiB=8192,MinLogicalProcessors=8,Architectures=new[]{"x64"}},hardware)==SmartFit.MeetsDeclared,"declared checks satisfied");
Check(SmartDiagnostics.Assess(new SmartRequirements{MinRamMiB=8193},hardware)==SmartFit.Mismatch,"RAM mismatch");
Check(SmartDiagnostics.Assess(new SmartRequirements{Architectures=new[]{"arm64"}},hardware)==SmartFit.Mismatch,"architecture mismatch");
Check(SmartDiagnostics.Assess(new SmartRequirements{MinRamMiB=4096},hardware with {PhysicalMemoryBytes=-1})==SmartFit.Unknown,"unavailable RAM unknown");
Check(SmartDiagnostics.Assess(new SmartRequirements{MinLogicalProcessors=0},hardware)==SmartFit.Unknown,"invalid CPU requirement unknown");
Check(SmartDiagnostics.Assess(new SmartRequirements{Architectures=new[]{"invalid"}},hardware)==SmartFit.Unknown,"invalid architecture unknown");
Check(SmartDiagnostics.Assess(new SmartRequirements{MinLogicalProcessors=16,MinRamMiB=4096},hardware with {PhysicalMemoryBytes=-1})==SmartFit.Mismatch,"known mismatch dominates unknown");
var overlapping=new[]{new SmartApp("office","A",true,true,false),new SmartApp("alt","B",true,true,false,new[]{"documents"}),new SmartApp("other","C",false,true,false,new[]{"documents"})};
Check(SmartDiagnostics.Overlaps(overlapping).Single().Apps.Length==2,"review overlaps only installed distinct apps");
var v1=new Version(1,0);var v2=new Version(2,0);const long space=1024L*1024*1024;
Check(SmartRepair.Decide(v1,v1,false,true,false,SmartFit.Unknown,space).Action==SmartRepairAction.Reinstall,"missing registered EXE reinstall");
Check(SmartRepair.Decide(v1,v2,true,true,false,SmartFit.MeetsDeclared,space).Action==SmartRepairAction.Update,"older version update");
Check(SmartRepair.Decide(v2,v1,false,true,false,SmartFit.Unknown,space).Action==SmartRepairAction.None,"no downgrade");
Check(SmartRepair.Decide(v1,v1,null,true,false,SmartFit.Unknown,space).Action==SmartRepairAction.None,"unknown path not repair");
Check(SmartRepair.Decide(null,v1,false,true,false,SmartFit.Unknown,space).Action==SmartRepairAction.None,"unknown installed version");
Check(SmartRepair.Decide(v1,null,false,true,false,SmartFit.Unknown,space).Action==SmartRepairAction.None,"unknown published version");
Check(SmartRepair.Decide(v1,v1,false,false,false,SmartFit.Unknown,space).Action==SmartRepairAction.None,"release unavailable");
Check(SmartRepair.Decide(v1,v1,false,true,true,SmartFit.Unknown,space).Action==SmartRepairAction.None,"failed release not retried");
Check(SmartRepair.Decide(v1,v1,false,true,false,SmartFit.Mismatch,space).Action==SmartRepairAction.None,"known hardware mismatch");
Check(SmartRepair.Decide(v1,v1,false,true,false,SmartFit.Unknown,-1).Action==SmartRepairAction.None,"unknown storage");
Check(SmartRepair.Decide(v1,v1,false,true,false,SmartFit.Unknown,1).Action==SmartRepairAction.None,"low storage");
Check(SmartRepair.Decide(v1,v1,true,true,false,SmartFit.Unknown,space).Action==SmartRepairAction.None,"no problem, no repair");
Check(!SmartRepair.InstalledVersionConfirmed(0,v1,null),"exit zero without version not a success");
Check(!SmartRepair.InstalledVersionConfirmed(0,v2,v1),"old version not a success");
Check(!SmartRepair.InstalledVersionConfirmed(1,v1,v1),"failed exit not a success");
Check(SmartRepair.InstalledVersionConfirmed(0,v1,v1),"expected version confirmed");
Check(!SmartRepair.RepairConfirmed(0,v1,v1,false),"missing exe not repaired");
Check(!SmartRepair.RepairConfirmed(0,v1,v1,null),"unknown exe not repaired");
Check(!SmartRepair.RepairConfirmed(0,v1,v2,true),"unexpected version not repair confirmation");
Check(SmartRepair.RepairConfirmed(0,v1,v1,true),"version and exe confirmed");
Check(SmartDiagnostics.RepairState(true,false,false,true,false)=="path-not-confirmed","repair plan flags unconfirmed path");
Check(SmartDiagnostics.RepairState(true,null,false,true,false)=="check-manually","repair unknown not confirmed");
Check(SmartDiagnostics.RepairState(true,true,true,true,false)=="update-available","repair plan suggests available update");
Check(SmartDiagnostics.RepairState(true,true,true,true,true)=="previous-update-failed","repair failed update detected");
Check(SmartPortable.Name("jkusa87-art/Paker","v1.8.16")=="Paker-1.8.16-przenosny.zip","known official archive name");
Check(SmartPortable.Name("jkusa87-art/PDF-Reader-by-Paker","v0.11.7")=="PDFReader-0.11.7-przenosny.zip","PDF reader archive");
Check(SmartPortable.Name("jkusa87-art/Paker","v1.8.16-preview")==null,"portable rejects unstable tag");
Check(SmartPortable.Name("another/Paker","v1.8.16")==null && SmartPortable.Name("jkusa87-art/Office-by-Paker","v0.65.7")==null,"no archive guessing");

}

{
    var today=new DateOnly(2026,12,21);
    Check(SmartUsage.MapTool("WINWORD")=="documents" && SmartUsage.MapTool("PakerReader")=="pdf-read","known allowlisted tool signals");
    Check(SmartUsage.MapTool("C:/winword.exe")==null && SmartUsage.MapTool("winword-copy")==null && SmartUsage.MapTool("private")==null,"unknown names and paths not collected");
    Check(SmartUsage.ObservedSeconds("documents","documents",today,today,5)==5,"consecutive active observations count estimated seconds");
    Check(SmartUsage.ObservedSeconds("documents","pdf-read",today,today,5)==0 && SmartUsage.ObservedSeconds("documents",null,today,today,5)==0,"switch/idle observation counts no time");
    Check(SmartUsage.ObservedSeconds("documents","documents",today,today,61)==0 && SmartUsage.ObservedSeconds("documents","documents",today,today,1)==0 && SmartUsage.ObservedSeconds("documents","documents",today,today,double.NaN)==0,"long gaps, rapid samples and invalid durations rejected");
    Check(SmartUsage.ObservedSeconds("documents","documents",today.AddDays(-1),today,5)==0,"cross-day interval not assigned");
    var rows=new[]{
        new UsageDay(today.AddDays(-6),"documents",60,12),
        new UsageDay(today.AddDays(-29),"documents",120,24),
        new UsageDay(today.AddDays(-89),"pdf-read",60,12),
        new UsageDay(today.AddDays(-90),"documents",600,120),
        new UsageDay(today.AddDays(1),"documents",600,120),
        new UsageDay(today,"C:/private.txt",60,12),
        new UsageDay(today,"documents",999999,10)
    };
    var normalized=SmartUsage.Normalize(rows,today);
    Check(normalized.Length==3,"retention excludes expired, future, unknown and invalid values");
    Check(SmartUsage.Summarize(rows,today,7).Single().Seconds==60,"7-day boundary");
    Check(SmartUsage.Summarize(rows,today,30).Single().Days==2 && SmartUsage.Summarize(rows,today,30).Single().Seconds==180,"30-day duration and active-day frequency");
    Check(SmartUsage.Summarize(rows,today,90).Length==2,"90-day boundary");
    Check(SmartUsage.SuggestProfiles(rows,today).SequenceEqual(new[]{"office"}),"optional history suggests office profile without installation claim");
    Check(SmartUsage.SuggestProfiles(new[]{new UsageDay(today,"documents",5,1)},today).Length==0,"avoid inference from one sample");
    Check(SmartUsage.Preferences(rows,today).Single() == new UsagePreference("office",2,60,180),"explainable recurring preference");
    Check(SmartUsage.Preferences(new[]{new UsageDay(today,"documents",60,12)},today).Length==0,"one short session is not a recurring preference");
    Check(SmartUsage.Preferences(new[]{new UsageDay(today,"documents",300,60)},today).Single().RecentSeconds==300,"five recent minutes trigger a hint");
    Check(SmartUsage.Preferences(new[]{new UsageDay(today.AddDays(-8),"documents",600,120),new UsageDay(today.AddDays(-9),"documents",600,120)},today).Length==0,"stale history does not generate hints");
    Check(SmartUsage.Preferences(new[]{new UsageDay(today,"documents",30,6),new UsageDay(today,"pdf-read",30,6)},today).Length==0,"multiple categories on same day not treated as repeated days");
    Check(SmartUsage.Normalize(new[]{new UsageDay(today,"documents",86400,17280),new UsageDay(today,"pdf-read",5,1)},today).Length==0,"impossible daily totals discarded");
    Check(SmartUsage.Normalize(new[]{new UsageDay(today,"documents",60,1)},today).Length==0,"impossible per-sample duration discarded");
    Check(typeof(SmartUsage).Assembly.GetName().Name=="Paker.Sdk" && typeof(ReleaseIntegrity).Assembly==typeof(SmartUsage).Assembly,"shared SDK library used by consumers");
    var recorded=SmartUsage.Record(SmartUsage.Record(normalized,today,"pdf-read",5),today,"pdf-read",5);
    Check(recorded.Single(r=>r.Day==today).Seconds==10 && recorded.Single(r=>r.Day==today).Samples==2,"aggregate only counts same category day");
    Check(SmartUsage.Record(recorded,today,"private-name",5).SequenceEqual(recorded),"unknown category ignored");
    var capped=new[]{new UsageDay(today,"documents",86400,17280)};
    Check(SmartUsage.Record(capped,today,"pdf-read",5).SequenceEqual(capped),"cap daily elapsed time");
    var encoded=SmartUsage.Encode(recorded,today);
    Check(SmartUsage.Decode(encoded,today).SequenceEqual(recorded),"bounded aggregate serialization roundtrip");
    Check(!Encoding.UTF8.GetString(SmartUsage.Encode(rows,today)).Contains("private"),"serialized data excludes raw paths");
    Reject(()=>SmartUsage.Decode(new byte[SmartUsage.MaxFileBytes+1],today),"oversized usage file rejected");
    Reject(()=>SmartUsage.Decode(Encoding.UTF8.GetBytes("invalid"),today),"invalid stats file rejected");
}

Check(DistributionEndpoints.CatalogSources.SequenceEqual(new[] {
    "https://pakersoft.com/apps.json",
    "https://raw.githubusercontent.com/jkusa87-art/jkusa87-art.github.io/main/apps.json",
    "https://jkusa87-art.github.io/apps.json"
}), "direct canonical catalog with independent GitHub mirror and legacy fallback");
Check(DistributionEndpoints.CatalogSources.All(ReleaseIntegrity.IsHttps), "all fixed catalog endpoints use HTTPS");

var approvedFrames = Enumerable.Range(1, 5).Select(i => $"https://pakersoft.com/img/backup-original-f0{i}.png").ToArray();
Check(ApprovedPngMotion.Sources("backup", approvedFrames)?.Length == 5, "owner-approved five-frame animation");
foreach (var approvedId in new[] { "notepad", "books", "termo-s0-40", "audio-discs", "music", "video", "iptv", "tv-samsung-lg", "radio", "photo", "recorder", "security", "phone-backup", "imei", "mail", "web-browser", "messengers", "phone-link" })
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
IconMotion Motion(string url, params int[] ms) => new() { Url = url, Ms = ms };
Check(ApprovedPngMotion.Strip("pdf-reader", Motion("https://pakersoft.com/img/ruch/pdf-reader.png", 120, 120)) != null, "strip animation from the site");
Check(ApprovedPngMotion.Strip("pdf-reader", Motion("https://example.com/img/ruch/pdf-reader.png", 120, 120)) == null, "external strip rejected");
Check(ApprovedPngMotion.Strip("pdf-reader", Motion("https://pakersoft.com/img/ruch/office.png", 120, 120)) == null, "strip of another app rejected");
Check(ApprovedPngMotion.Strip("pdf-reader", Motion("https://pakersoft.com/img/ruch/pdf-reader.png", 120, 0)) == null, "zero frame time rejected");
Check(ApprovedPngMotion.Strip("pdf-reader", Motion("https://pakersoft.com/img/ruch/pdf-reader.png", 120)) == null, "single frame rejected");
Check(ApprovedPngMotion.Strip("pdf-reader", null) == null, "missing strip ignored");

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
// Office do 0.65 na Androidzie miał numer „1.0” i kod 1, więc Menedżer uznawał go za nowszy niż 0.65.66.
Check(ReleaseIntegrity.InstalledAppVersion("1.0", 1) < ReleaseIntegrity.ParseVersion("v0.65.66"), "default Android version 1.0 is older than any release");
Check(ReleaseIntegrity.InstalledAppVersion("0.65.66", 6566) == ReleaseIntegrity.ParseVersion("v0.65.66"), "real installed version kept");
Check(ReleaseIntegrity.InstalledAppVersion("1.0", 10000) == new Version(1, 0, 0) && ReleaseIntegrity.InstalledAppVersion("1.0.0", 1) == new Version(1, 0, 0), "real 1.0 release kept");
Check(ReleaseIntegrity.InstalledAppVersion(null, 5) == new Version(0, 0, 0), "missing installed version is unknown");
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
    // lista sum z wydania zamiast API z limitem
    var sums = $"{new string('a', 64)}  Other.exe\n{hash.ToLowerInvariant()}  {name}\n";
    Check(ReleaseIntegrity.ReadSum(sums, name)!.Equals(hash, StringComparison.OrdinalIgnoreCase), "checksum list: exact name");
    Check(ReleaseIntegrity.ReadSum(sums.Replace("  ", " *").Replace("\n", "\r\n"), name) != null, "checksum list: binary marker and CRLF");
    Check(ReleaseIntegrity.ReadSum(sums, name + "x") == null && ReleaseIntegrity.ReadSum("xyz  " + name, name) == null, "checksum list: missing or malformed");
    Check(ReleaseIntegrity.ReadSum(sums + new string('b', 64) + "  " + name, name) == null, "checksum list: contradictory sums");
    var asked = new List<string>();
    HttpResponseMessage Serve(HttpRequestMessage r, string? list)
    {
        asked.Add(r.RequestUri!.Host);
        if (r.RequestUri.Host != "github.com") throw new Exception("FAIL: only release downloads expected");
        if (r.RequestUri.AbsolutePath.EndsWith("/SHA256SUMS.txt")) return list == null ? new HttpResponseMessage(HttpStatusCode.NotFound) : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(list) };
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) };
    }
    using (var listed = new HttpClient(new FakeHandler(r => Serve(r, sums))))
    {
        var found = await ReleaseIntegrity.FindBySumsAsync(listed, repo, tag, name, ".exe", default);
        Check(found is { } f && f.Size == bytes.Length && f.Url == asset.Url && !asked.Contains("api.github.com"), "asset found without the API");
        await ReleaseIntegrity.DownloadAsync(listed, found!, dest, null, default);
        Check(File.ReadAllBytes(dest).SequenceEqual(bytes), "download verified against the checksum list");
        File.Delete(dest);
    }
    using (var wrong = new HttpClient(new FakeHandler(r => Serve(r, new string('c', 64) + "  " + name))))
    {
        var found = await ReleaseIntegrity.FindBySumsAsync(wrong, repo, tag, name, ".exe", default);
        await RejectAsync(() => ReleaseIntegrity.DownloadAsync(wrong, found!, dest, null, default), "wrong checksum in the list is refused");
    }
    using (var none = new HttpClient(new FakeHandler(r => Serve(r, null))))
        Check(await ReleaseIntegrity.FindBySumsAsync(none, repo, tag, name, ".exe", default) == null, "no list: caller falls back to the API");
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
    // pytania zadawane własnymi słowami: właściwy program ma być wśród trzech pierwszych
    if (JsonDocument.Parse(catalogText).RootElement.GetProperty("apps").EnumerateArray().Any(a => a.TryGetProperty("keywords", out _)))
    {
        var cards = JsonDocument.Parse(catalogText).RootElement.GetProperty("apps").EnumerateArray().Select(a =>
        {
            string T(string k) => a.TryGetProperty(k, out var o) && o.ValueKind == JsonValueKind.Object ? o.GetProperty("pl").GetString()! : "";
            return (Id: a.GetProperty("id").GetString()!, Card: new Paker.CatalogFilter.Card(T("names"), a.TryGetProperty("keywords", out var k) ? string.Join(' ', k.EnumerateObject().Select(p => p.Value.GetString())) : "", T("tagline") + " " + T("description")));
        }).ToList();
        foreach (var (question, id) in new[] { ("połącz pdf", "pdf-editor"), ("scal pdfy", "pdf-editor"), ("zdjęcia na pdf", "print-to-pdf"), ("nagrać ekran", "recorder"), ("nagraj płytę", "audio-discs"),
            ("wolny komputer", "cleaner-pro"), ("antywirus", "security"), ("odzyskaj zdjęcia", "file-recovery"), ("usuń tło", "photo"), ("wyślij plik na telefon", "paker"), ("excel", "office"), ("scaner dokumentów", "scan"),
            ("faktura", "invoices"), ("nie drukuje", "printer-service"), ("niebieski ekran", "system-repair"), ("kopia telefonu", "phone-backup"), ("wypal cd", "audio-discs"), ("merge pdf", "pdf-editor"), ("teamviewer", "remote") })
        {
            var found = Paker.CatalogFilter.Find(question, cards, c => c.Card).Select(c => c.Id).ToList();
            Check(found.Take(3).Contains(id), $"search: {question} -> {id} ({string.Join(", ", found.Take(5))})");
        }
    }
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
        if (req.RequestUri.Host == "github.com") return new HttpResponseMessage(HttpStatusCode.NotFound); // wydanie bez listy sum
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
var shelf = new[] { ("skan", "Skaner", "skanuj dokument"), ("pdf", "Edytor PDF", "połącz scal pdf"), ("radio", "Radio", "stacje muzyka") };
string Ask(string q) => string.Join(",", Paker.CatalogFilter.Find(q, shelf, x => new Paker.CatalogFilter.Card(x.Item2, x.Item3, "Program Paker")).Select(x => x.Item1));
Check(Ask("jak połączyć PDF?") == "pdf" && Ask("scaner") == "skan" && Ask("skanujemy") == "skan" && Ask("polacz pdf") == "pdf", "Search understands tasks, word endings and typos");
Check(Ask("") == "" && Ask("lodówka") == "" && Ask("radio pdf") == "" && Ask("paker") == "skan,pdf,radio", "Search returns nothing for unrelated words and keeps catalogue order");
Check(!Paker.CatalogFilter.Near("serwis", "serwer") && !Paker.CatalogFilter.Near("druk", "drut") && Paker.CatalogFilter.Near("nagrac", "nagraj"), "Short or different words are not treated as typos");
Check(Paker.CatalogFilter.Label("xx") == Paker.CatalogFilter.Label("en"), "Search uses English fallback");
Check(Paker.CatalogFilter.Matches("測試", "中文測試"), "Search preserves Chinese");
var crash = Paker.Security.CrashSummary.Build(new Version(1,2,25),new IOException("PRIVATE path C:/secret.txt"));
Check(crash.Contains("\"category\":\"io\"") && !crash.Contains("PRIVATE") && !crash.Contains("secret.txt"),"minimal crash report excludes exception contents");
{
    var folder = Directory.CreateTempSubdirectory("paker-beta-").FullName;
    string Pack(string entry, byte[] data, bool extra = false)
    {
        var file = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".zip");
        using var zip = ZipFile.Open(file, ZipArchiveMode.Create);
        using (var s = zip.CreateEntry(entry).Open()) s.Write(data);
        if (extra) using (var s = zip.CreateEntry("extra.exe").Open()) s.Write(data);
        return file;
    }
    var setup = SecurityWindowsBeta.Extract(Pack(SecurityWindowsBeta.SetupName, bytes), folder, bytes.Length, hash);
    Check(Path.GetFileName(setup) == SecurityWindowsBeta.SetupName && File.ReadAllBytes(setup).SequenceEqual(bytes), "Windows beta extracts the exact pinned installer");
    File.Delete(setup);
    Reject(() => SecurityWindowsBeta.Extract(Pack(SecurityWindowsBeta.SetupName, bytes), folder, bytes.Length, new string('0', 64)), "Windows beta rejects a changed installer");
    Check(!File.Exists(setup), "rejected Windows beta installer is removed");
    Reject(() => SecurityWindowsBeta.Extract(Pack(SecurityWindowsBeta.SetupName, bytes), folder, bytes.Length + 1, hash), "Windows beta rejects a wrong size");
    Reject(() => SecurityWindowsBeta.Extract(Pack("../" + SecurityWindowsBeta.SetupName, bytes), folder, bytes.Length, hash), "Windows beta rejects path traversal");
    Reject(() => SecurityWindowsBeta.Extract(Pack(SecurityWindowsBeta.SetupName, bytes, true), folder, bytes.Length, hash), "Windows beta rejects extra files");
    using var moved = new HttpClient(new FakeHandler(_ => { var r = new HttpResponseMessage(HttpStatusCode.Redirect); r.Headers.Location = new Uri("https://evil.example/a.zip"); return r; }));
    await RejectAsync(async () => { await SecurityWindowsBeta.DownloadAsync(moved, folder, null, default); }, "Windows beta refuses redirects");
    using var swapped = new HttpClient(new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) }));
    await RejectAsync(async () => { await SecurityWindowsBeta.DownloadAsync(swapped, folder, null, default); }, "Windows beta refuses a replaced archive");
    Check(Directory.GetFiles(folder, "*.exe").Length == 0, "no unverified beta installer remains");
    Check(!ReleaseIntegrity.IsTag(SecurityWindowsBeta.Tag) && ReleaseIntegrity.IsExeName(SecurityWindowsBeta.Exe) && ReleaseIntegrity.IsId(SecurityWindowsBeta.UninstallKey), "Windows beta identity is valid and outside stable lookup");
    Directory.Delete(folder, true);
}
Console.WriteLine($"Passed: {passed}");

sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        => Task.FromResult(respond(request));
}
