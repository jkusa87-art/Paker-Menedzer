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
Console.WriteLine($"PASS: {count} catalog assistant checks");
