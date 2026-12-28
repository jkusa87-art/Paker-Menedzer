// Testy plików Pulpitu Paker: na prawdziwym folderze tymczasowym. Argument = folder, do którego zapisać puste dokumenty.
using Paker.Desktop;
using static Paker.Desktop.PulpitStore;

int n = 0;
void Check(bool ok, string what) { n++; if (!ok) { Console.Error.WriteLine("BŁĄD: " + what); Environment.Exit(1); } }
void Throws(Action a, string what) { try { a(); } catch (IOException) { n++; return; } Check(false, what); }

var tmp = Directory.CreateTempSubdirectory("pulpit").FullName;
var outside = Path.Combine(tmp, "obce"); Directory.CreateDirectory(outside);
var s = new PulpitStore(Path.Combine(tmp, "Pulpit"));

var doc = s.NewDocument(s.Root, "Dokument", DocKind.Document);
var doc2 = s.NewDocument(s.Root, "Dokument", DocKind.Document);
Check(Path.GetFileName(doc2) == "Dokument (2).docx", "wolna nazwa");
var a = s.NewFolder(s.Root, "A"); var b = s.NewFolder(a, "B");
var link = s.AddShortcut(s.Root, "office");
Check(AppIdOf(link) == "office", "skrót"); Check(s.AddShortcut(s.Root, "office") == link, "skrót raz");
Throws(() => s.AddShortcut(s.Root, "../zle"), "zły id");
Check(s.List(s.Root).Count == 4 && s.List(s.Root)[0].IsFolder, "lista bez kosza");

// ikony tylko dla zainstalowanych
{
    var d = new PulpitStore(Path.Combine(outside, "ikony")); bool On(string id) => File.Exists(Path.Combine(d.Root, id + ShortcutExt));
    var g = d.GiveIcons(new[] { "office", "radio" }, null); Check(On("office") && On("radio") && g.Count == 2, "zainstalowane dostają ikony");
    d.Trash(Path.Combine(d.Root, "radio" + ShortcutExt)); g = d.GiveIcons(new[] { "office", "radio" }, g); Check(!On("radio"), "usunięta ikona nie wraca sama");
    Check(d.GiveIcons(new[] { "office", "radio" }, null).Count == 2 && !On("radio"), "przejście ze starej wersji szanuje kosz");
    g = d.GiveIcons(new[] { "office" }, g); g = d.GiveIcons(new[] { "office", "radio" }, g); Check(On("radio"), "po ponownej instalacji ikona wraca");
    d.Move(Path.Combine(d.Root, "office" + ShortcutExt), d.NewFolder(d.Root, "Praca")); d.GiveIcons(new[] { "office" }, new[] { "radio" }); Check(!On("office"), "ikona leżąca w folderze nie powstaje drugi raz");
    d.GiveIcons(Array.Empty<string>(), g); Check(On("radio"), "odinstalowanie nie kasuje skrótu z plików");
}

// przenoszenie i kopiowanie
link = s.Move(link, b); Check(File.Exists(link) && s.List(b).Single().AppId == "office", "skrót w folderze");
Throws(() => s.Move(a, b), "folder do własnego podfolderu"); Throws(() => s.Copy(a, a), "kopia folderu do siebie");
Check(s.Move(doc, s.Root) == doc, "przeniesienie w to samo miejsce");
var ext = Path.Combine(outside, "zewnetrzny.txt"); File.WriteAllText(ext, "x");
Throws(() => s.Move(ext, a), "obcy plik tylko kopiowany"); Throws(() => s.Trash(ext), "obcy plik do kosza");
Throws(() => s.Copy(ext, outside), "kopia poza pulpit"); Throws(() => s.List(outside), "lista spoza pulpitu");
Throws(() => s.Trash(s.Root), "pulpit do kosza"); Throws(() => s.Trash(Path.Combine(s.Root, ".kosz")), "kosz do kosza");
s.Copy(ext, a); Check(File.Exists(ext) && File.Exists(Path.Combine(a, "zewnetrzny.txt")), "kopia z zewnątrz");
var ac = s.Copy(a, s.Root); Check(Path.GetFileName(ac) == "A (2)" && File.Exists(Path.Combine(ac, "B", "office.pakerapp")), "kopia folderu");

// nazwy
Throws(() => s.Rename(doc, "a/b"), "ukośnik"); Throws(() => s.Rename(doc, "CON.txt"), "nazwa zastrzeżona"); Throws(() => s.Rename(doc, ".."), "kropki");
Throws(() => s.Rename(doc, "Dokument (2).docx"), "zajęta nazwa"); Throws(() => s.Rename(doc, ".kosz"), "nazwa kosza");
doc = s.Rename(doc, "Umowa.docx"); Check(File.Exists(doc), "zmiana nazwy");
ac = s.Rename(ac, "a KOPIA"); ac = s.Rename(ac, "A kopia"); Check(Directory.Exists(ac), "zmiana wielkości liter");

// kosz
Check(s.TrashEmpty, "kosz pusty na początku");
var inB = s.NewDocument(b, "Notatka", DocKind.Text); s.Trash(inB); s.Trash(a);
Check(s.TrashItems().Count == 2 && !Directory.Exists(a), "w koszu");
var note = s.TrashItems().Single(t => t.Name == "Notatka.txt");
Check(s.Restore(note) == inB && File.Exists(inB), "przywrócenie odtwarza folder");
var back = s.Restore(s.TrashItems().Single()); Check(Path.GetFileName(back) == "A (2)" && s.TrashEmpty, "przywrócenie przy zajętej nazwie");
var evil = s.Trash(doc);
File.WriteAllText(Path.Combine(s.Root, ".kosz", evil, "info.json"), "{\"From\":\"../obce/wyrwal.docx\",\"Deleted\":\"2026-01-01T00:00:00Z\"}");
Check(Path.GetDirectoryName(s.Restore(s.TrashItems().Single())) == s.Root, "przywrócenie nie wychodzi poza pulpit");
var gone = s.Trash(doc2); s.Purge(gone); Check(s.TrashEmpty && !File.Exists(doc2), "usunięcie trwałe");
Throws(() => s.Purge("../obce"), "zły id kosza"); Check(File.Exists(ext), "obcy plik nietknięty");
File.WriteAllText(Path.Combine(s.Root, "zly.pakerapp"), "{{{"); Check(s.List(s.Root).Single(e => e.Name == "zly.pakerapp").AppId == null, "uszkodzony skrót");

var tel = s.AddPhone(s.Root, "com.example.app/com.example.app.Main$1", "Moja: apka/2"); Check(Path.GetFileName(tel) == "Moja_ apka_2.telefon" && PhoneOf(tel) == "com.example.app/com.example.app.Main$1" && AppIdOf(tel) == null, "skrót do aplikacji z telefonu");
Check(Path.GetFileName(s.AddPhone(s.Root, "a.b/c", "Moja: apka/2")) == "Moja_ apka_2 (2).telefon", "druga aplikacja o tej samej nazwie"); Throws(() => s.AddPhone(s.Root, "a.b/c;rm", "x"), "zła nazwa okna"); Throws(() => s.AddPhone(s.Root, "a.b", "x"), "brak okna");
File.WriteAllText(tel, "{\"android\":\"../x y\"}"); Check(PhoneOf(tel) == null, "uszkodzony skrót do aplikacji"); foreach (var x in s.List(s.Root).Where(e => e.Name.EndsWith(PhoneExt)).ToList()) File.Delete(x.Path);

Check(SafeName("a/b:c?.txt") == "a_b_c_.txt" && SafeName(" .ukryty ") == "_.ukryty" && SafeName("CON") == "_CON" && SafeName("x. ") == "x" && SafeName(null) == "_" && SafeName(new string('z', 400) + ".docx") is { Length: 180 } long1 && long1.EndsWith(".docx"), "nazwa z telefonu");
var got = s.Import(new MemoryStream(new byte[] { 1, 2 }), s.Root, "zdjęcie.jpg"); Check(new FileInfo(got).Length == 2 && Path.GetFileName(s.Import(new MemoryStream(new byte[] { 3 }), s.Root, "ZDJĘCIE.jpg")) == "ZDJĘCIE (2).jpg", "dodanie z telefonu i ta sama nazwa wielkimi literami");
Throws(() => s.Import(new MemoryStream(), outside, "x"), "dodanie poza pulpit");

if (args.Length > 0) foreach (var k in Enum.GetValues<DocKind>()) File.WriteAllBytes(Path.Combine(args[0], k + (k == DocKind.Document ? ".docx" : k == DocKind.Sheet ? ".xlsx" : k == DocKind.Slides ? ".pptx" : ".txt")), PulpitDocs.Empty(k));
Directory.Delete(tmp, true);
Console.WriteLine($"Pulpit: {n} sprawdzeń OK, układ i wyszukiwanie: {LayoutTests.Run()} OK, ramki i dodatki: {ExtrasTests.Run()} OK, synchronizacja: {await SyncTests.RunAsync()} OK, historia i wersje: {await HistoryTests.RunAsync()} OK, Zdjęcia Google: {await PhotosTests.RunAsync()} OK, Sejf i PIN: {await VaultTests.RunAsync()} OK");
