using Paker.Intelligence;
using Paker.Assistant.Connect;
using Paker.Assistant.Catalogue;
using Paker.Core.Assistant;
int count = 0;
void Check(bool ok, string name) { if (!ok) throw new Exception(name); count++; }
var data = new[] { new CatalogEntry("office", "Office Paker", "1.0", "2.0", true),
    new CatalogEntry("audio", "Audio Paker", "1.0", null, false),
    new CatalogEntry("game", "Game", null, null, false),
    new CatalogEntry("blocked", "Blocked", "1.0", "2.0", false) };
Check(CatalogWords.Languages.Count() == 14, "locales");
foreach (var code in CatalogWords.Languages)
{
    var w = CatalogWords.For(code); var common = AssistantWords.For(code);
    var a = new CatalogAssistant(code, data, true);
    Check(a.Run(common.Help).Contains(w.Find), code + " help");
    foreach (var m in Enum.GetValues<AssistantMode>())
    {
        a.SetMode(m);
        Check(a.Run(w.Find + ": OFFICE").Contains("Office Paker"), code + " find");
        Check(a.Run(w.Updates).Contains("Office Paker"), code + " updates");
        Check(!a.Run(w.Updates).Contains("Blocked"), code + " blocked release");
        Check(!a.Run(w.Updates).Contains("Audio Paker"), code + " missing metadata");
        Check(a.Run("install APK") == common.Unknown, code + " refuses unsupported action");
    }
    Check(a.Run(w.Find + ": ") == common.Unknown, code + " empty query");
    Check(a.Run(w.Find + ": " + new string('x', 129)) == common.Unknown, code + " oversized query");
    Check(a.Run(w.Updates + ": APK") == common.Unknown, code + " unexpected parameter");
    Check(a.Run(w.Find + ": nope") == w.NoMatch, code + " no match");
    Check(new CatalogAssistant(code, data, false).Run(w.Updates) == w.NoData, code + " unavailable snapshot");
    Check(new CatalogAssistant(code, Array.Empty<CatalogEntry>(), true).Run(w.Updates) == w.NoUpdates, code + " no known updates");
    Check(a.Run(w.Find + ": Paker").Contains("2.0"), code + " versions");
    Check(a.Run(w.Find + ": Paker").Contains("—"), code + " unknown version");
    Check(a.Run(w.Find + ": Office\nupdates") == common.Unknown, code + " multi-line rejected");
}
var limited = new CatalogAssistant("en", Enumerable.Range(1, 25).Select(n => new CatalogEntry(n.ToString(), "Program " + n, null, null, false)), true);
Check(limited.Run("find: Program").Contains("20 / 25"), "bounded result count");
Check(!limited.Run("find: Program").Contains("Program 25"), "bounded output");
Check(new CatalogAssistant("invalid", data, true).Run("find: office").Contains("Office Paker"), "locale fallback");
Check(ConnectWords.Languages.Count() == 14, "Connect locales");
foreach (var code in ConnectWords.Languages)
{
    var w = ConnectWords.For(code);
    var snapshot = new[] { new CatalogEntry("cleaner-pro","Cleaner","1.2.3","1.3.0",true), new CatalogEntry("system-repair","Repair",null,null,false) };
    var desc = ConnectStatus.Describe(code,snapshot,true);
    Check(desc.Contains(w.Unverified) && desc.Contains("1.2.3") && desc.Contains(w.NoVersion) && desc.Contains(w.NotListed), code + " Connect snapshot");
    var missing = ConnectStatus.Describe(code,snapshot,false);
    Check(missing.Contains(w.NoData) && !missing.Contains("1.2.3"), code + " Connect missing snapshot");
    Check(!ConnectStatus.Describe(code,snapshot.Concat(snapshot),true).Contains("1.2.3"),code + " Connect duplicate ID");
    Check(new CatalogAssistant(code,snapshot,true).ConnectState == desc,code + " Connect assistant status");
}
var advisor = new CatalogAssistant("pl", data, true, new[] { new SmartApp("pdf-reader","PDF Paker",false,true,false), new SmartApp("office","Office Paker",true,true,false) }, new[]{"office"});
Check(advisor.Run("rekomendacje").Contains("PDF Paker"), "recommendation uses selected profile");
Check(!advisor.Run("rekomendacje").Contains("Office Paker"), "installed capability excluded");
Check(advisor.Run("rekomendacje: install") == AssistantWords.For("pl").Unknown, "reject extra parameter");
Check(new CatalogAssistant("en", data, true).Run("recommendations").Contains("Smart Scan"), "no profile fallback");
Check(new CatalogAssistant("en", data, false, new[]{new SmartApp("pdf-reader","PDF Paker",false,true,false)}, new[]{"office"}).Run("recommendations") == CatalogWords.For("en").NoData, "no stale recommendations");
Check(CatalogAssistant.ContractVersion == 1, "versioned local contract");
var time = DateTimeOffset.UtcNow;
long revision = 0;
var controller = new AssistantController(new[] { new AssistantCapability("catalog.read", AssistantRisk.Read, new HashSet<AssistantMode>{AssistantMode.Advisor}, new Dictionary<string,IReadOnlyList<string>>{{"en",new[]{"read"}}}) }, ()=>revision, _=>true, ()=>time);
var plan = controller.Prepare("read","en").Plan!;
Check(controller.Consume(plan.Id).Status == AssistantStatus.Accepted, "read plan accepted");
Check(controller.Consume(plan.Id).Status == AssistantStatus.Expired, "replay denied");
plan = controller.Prepare("read","en").Plan!;
revision++;
Check(controller.Consume(plan.Id).Status == AssistantStatus.Expired, "revision change invalidates");
plan = controller.Prepare("read","en").Plan!;
time = time.AddSeconds(61);
Check(controller.Consume(plan.Id).Status == AssistantStatus.Expired, "expired plan rejected");
plan = controller.Prepare("read","en").Plan!;
controller.Cancel();
Check(controller.Consume(plan.Id).Status == AssistantStatus.Expired, "cancelled plan rejected");
Check(controller.Prepare("install","en").Status == AssistantStatus.Unknown, "unregistered action denied");
Console.WriteLine($"PASS: {count} catalog assistant checks");
