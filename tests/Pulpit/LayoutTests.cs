using System.Text.Json;
using Paker.Desktop;

static class LayoutTests
{
    public static int Run()
    {
        int n = 0; void Check(bool ok, string what) { n++; if (!ok) { Console.Error.WriteLine("BŁĄD: " + what); Environment.Exit(1); } }
        var l = new PulpitLayout(); var keys = new List<string> { "b", "d", "f" };
        Dictionary<string, (int X, int Y)> At(int c, int r) => l.Place(keys, c, r, c, r);
        var big = At(18, 9); Check(big["b"] == (0, 0) && big["f"] == (0, 2), "pierwsze ułożenie"); big["f"] = (15, 7); Check(l.Keep(18, 9, big) && !l.Keep(18, 9, big), "zapis tylko przy zmianie");
        keys.Insert(0, "a"); var next = At(18, 9); Check(next["b"] == (0, 0) && next["d"] == (0, 1) && next["f"] == (15, 7) && next["a"] == (0, 2), "nowy plik nikogo nie przesuwa"); l.Keep(18, 9, next);
        var small = At(6, 2); Check(small.Values.Distinct().Count() == 4 && small.Values.All(c => c.X < 6 && c.Y < 2), "mniejszy ekran mieści wszystko"); small["a"] = (5, 1); small["f"] = (4, 0); l.Keep(6, 2, small);
        Check(At(18, 9)["f"] == (15, 7) && At(18, 9)["a"] == (0, 2) && At(6, 2)["a"] == (5, 1), "zmiany w małym oknie nie ruszają dużego ekranu");
        Check(At(17, 9)["f"] == (15, 7), "podobny ekran zaczyna od najbliższego układu");
        keys.Remove("d"); l.Keep(18, 9, At(18, 9)); keys.Insert(1, "d"); Check(At(18, 9)["d"] == (0, 1), "przywrócony z kosza wraca na miejsce");
        keys.Remove("d"); keys.Add("z"); var z = At(18, 9); z["z"] = (0, 1); l.Keep(18, 9, z); keys.Add("d"); z = At(18, 9); Check(z["z"] == (0, 1) && z["d"] != (0, 1), "powracający nie wypycha nowego");
        l.Rename("f", "umowa"); keys[keys.IndexOf("f")] = "umowa"; Check(At(18, 9)["umowa"] == (15, 7) && At(6, 2)["umowa"] == (4, 0), "zmiana nazwy we wszystkich układach");
        var saved = l.Copy(); z = At(18, 9); z["b"] = (9, 9 - 1); l.Keep(18, 9, z); Check(saved.Place(keys, 18, 9, 18, 9)["b"] == (0, 0), "kopia układu jest niezależna");
        l = JsonSerializer.Deserialize<PulpitLayout>(JsonSerializer.Serialize(l))!.Clean(); Check(At(18, 9)["b"] == (9, 8) && At(18, 9)["UMOWA".ToLower()] == (15, 7), "zapis do pliku");
        for (int i = 0; i < 40; i++) l.Keep(20 + i, 9, At(20 + i, 9)); Check(l.Sizes.Count <= 13, "liczba układów ograniczona");
        l.Reset(18, 9); Check(At(18, 9)["b"].X == 0, "uporządkowanie"); var many = Enumerable.Range(0, 50).Select(i => "p" + i).ToList(); Check(l.Place(many, 4, 2, 4, 13).Values.Distinct().Count() == 50, "więcej ikon niż miejsc");
        l = new PulpitLayout { Sizes = new() { ["*"] = new() { ["B"] = new[] { 3, 1 }, ["zepsuty"] = new[] { 1 } } } }.Clean(); Check(At(18, 9)["b"] == (3, 1), "układ ze starszej wersji");
        l = new PulpitLayout { Sizes = new() { ["*"] = new() { ["b"] = new[] { 15, 7 }, ["d"] = new[] { 0, 0 } } } }.Clean(); l.Keep(6, 2, At(6, 2)); Check(At(18, 9)["b"] == (15, 7), "stary układ przetrwał otwarcie w małym oknie");
        l.Keep(18, 9, At(18, 9)); Check(!l.Sizes.ContainsKey("*") && At(18, 9)["b"] == (15, 7), "stary układ przejęty w całości");

        int S(string name, string q) => PulpitSearch.Score(name, PulpitSearch.Words(q));
        Check(S("Zażółć gęślą.docx", "zazolc GESLA") > 0 && S("Łódź.pdf", "lodz") > 0 && S("umowa najmu 2026.pdf", "2026 umowa") > 0 && S("umowa.pdf", "umowa faktura") == 0 && S("a", "  ") == 0, "bez polskich znaków i kolejności");
        Check(S("umowa.pdf", "umowa") > S("umowa najmu.pdf", "umowa") && S("umowa najmu.pdf", "umowa") > S("stara umowa.pdf", "umowa") && S("stara umowa.pdf", "umowa") > S("przedumowa.pdf", "umowa"), "kolejność wyników");
        var tmp = Directory.CreateTempSubdirectory("szukaj").FullName; var s = new PulpitStore(Path.Combine(tmp, "Pulpit Paker")); s.NewDocument(s.NewFolder(s.Root, "Faktury"), "Styczeń", PulpitStore.DocKind.Text); s.Trash(s.NewDocument(s.Root, "Wyrzucony", PulpitStore.DocKind.Text)); File.WriteAllText(Path.Combine(tmp, "obok.txt"), "");
        var hits = PulpitSearch.Index(new[] { s.Root, tmp, Path.Combine(tmp, "nie ma") }, 1000, default); Check(hits.Count(h => h.Name == "Styczeń.txt") == 1 && hits.Any(h => h.Name == "obok.txt") && hits.Any(h => h.IsFolder && h.Name == "Faktury") && !hits.Any(h => h.Name.StartsWith("Wyrzucony")), "spis plików bez powtórzeń i bez kosza");
        // „Zrób z tym plikiem”
        string Do(bool win, params string[] names) => string.Join("|", PulpitZadania.For(names.Select(x => (x, x.EndsWith('/'))).ToList(), win).Select(z => z.App + ":" + z.Switch(win)));
        Check(Do(true, "a.pdf") == "pdf-editor:|paker:/zip|paker:/send" && Do(true, "a.PDF", "b.pdf") == "print-to-pdf:|paker:/zip|paker:/send" && Do(false, "a.pdf") == "pdf-editor:|paker:--zip", "czynności na PDF");
        Check(Do(true, "a.jpg") == "photo:|print-to-pdf:|paker:/zip|paker:/send" && Do(true, "a.jpg", "b.docx") == "print-to-pdf:|paker:/zip|paker:/send" && Do(true, "a.jpg", "b.mp3") == "paker:/zip|paker:/send", "czynności wspólne dla zaznaczonych");
        Check(Do(true, "a.zip") == "paker:/extract-folder|paker:/send" && Do(true, "Folder/") == "paker:/zip|paker:/send" && Do(true) == "" && Do(true, new string('a', 9000)) == "", "archiwum, folder, nic i za długo");
        Check(PulpitZadania.Wszystkie[^1].Args(true, new[] { "x", "y" }).SequenceEqual(new[] { "/send", "x", "y" }) && PulpitZadania.Wszystkie[0].Args(true, new[] { "x" }).SequenceEqual(new[] { "x" }), "argumenty programu");
        Check(PulpitSearch.Index(new[] { tmp }, 2, default).Count == 2, "limit spisu"); Directory.Delete(tmp, true); return n;
    }
}
