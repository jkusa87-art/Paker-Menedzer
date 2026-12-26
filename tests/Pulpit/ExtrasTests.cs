using System.Text.Json;
using Paker.Desktop;

static class ExtrasTests
{
    public static int Run()
    {
        int n = 0; void Check(bool ok, string what) { n++; if (!ok) { Console.Error.WriteLine("BŁĄD: " + what); Environment.Exit(1); } }
        var l = new PulpitLayout(); var keys = Enumerable.Range(1, 8).Select(i => "i" + i).ToList(); HashSet<(int, int)>? blocked = null;
        Dictionary<string, (int X, int Y)> At(int c, int r) { int need = Math.Max(r, (keys.Count + c - 1) / c); var p = l.Place(keys, c, r, c, need, blocked); Check(p.Count == keys.Count && p.Values.Distinct().Count() == keys.Count, "każda ikona ma własne pole"); return p; }
        bool In(PulpitLayout.Frame f, int c, int r, string key) => l.Areas(c, r).First(a => a.Frame == f) is var a && a.Has(At(c, r)[key].X, At(c, r)[key].Y);
        void Keep(int c, int r) => l.Keep(c, r, At(c, r));
        Keep(9, 6); Check(At(9, 6)["i7"] == (1, 0), "układ początkowy");

        var f = l.AddFrame("Praca", "", 9, 6, 4, 1, 3, 2, new[] { "i1", "I2" }); Check(In(f, 9, 6, "i1") && In(f, 9, 6, "i2") && !In(f, 9, 6, "i3") && At(9, 6)["i1"] == (4, 1), "ramka z zaznaczonych"); Keep(9, 6);
        Check(l.ChangeFrame(f, 9, 6, 0, 2, 3, 2, At(9, 6)), "przesunięcie"); var p = At(9, 6); Check(p["i1"] == (0, 2) && p["i2"] == (1, 2) && !In(f, 9, 6, "i3") && !In(f, 9, 6, "i4") && p["i5"] == (0, 4), "ikony jadą z ramką, obce ustępują"); Keep(9, 6);
        Check(!l.ChangeFrame(f, 9, 6, 7, 0, 3, 2, p) && !l.ChangeFrame(f, 9, 6, 0, 5, 3, 2, p), "poza ekranem"); var g = l.AddFrame("Dom", "", 9, 6, 0, 2, 2, 2, Array.Empty<string>()); var ga = l.Areas(9, 6).First(a => a.Frame == g); Check(!l.ChangeFrame(g, 9, 6, 2, 2, 2, 2, p) && !ga.Hits(0, 2, 3, 2), "ramki nie nachodzą na siebie"); Keep(9, 6);

        // nowy plik omija ramki, a przeciągnięty do środka zostaje
        keys.Add("nowy"); Check(!l.Areas(9, 6).Any(a => a.Has(At(9, 6)["nowy"].X, At(9, 6)["nowy"].Y)), "nowy plik poza ramkami"); p = At(9, 6); p["i5"] = (2, 3); l.Keep(9, 6, p); l.Settle(9, 6, p, new[] { "i5" }); Check(At(9, 6)["i5"] == (2, 3) && f.Items.Contains("i5"), "włożenie do ramki");
        // inny ekran: ikony dalej razem
        foreach (var (c, r) in new[] { (18, 9), (5, 4), (4, 3), (3, 3) }) { Check(In(f, c, r, "i1") && In(f, c, r, "i2"), $"ramka trzyma ikony na {c}x{r}"); Keep(c, r); } At(2, 1); At(1, 1); Check(At(9, 6)["i5"] == (2, 3) && In(f, 9, 6, "i1"), "powrót na pierwszy ekran");
        l.Rename("i1", "umowa"); keys[0] = "umowa"; Check(In(f, 9, 6, "umowa"), "zmiana nazwy w ramce"); keys.Remove("umowa"); Keep(9, 6); keys.Insert(0, "umowa"); Check(In(f, 9, 6, "umowa"), "ikona z kosza wraca do ramki");
        Check(l.ChangeFrame(f, 9, 6, 0, 2, 1, 1, At(9, 6)) && f.Items.Contains("umowa") && !f.Items.Contains("i5"), "zmniejszenie zostawia to, co w środku"); Keep(9, 6); l.Reset(9, 6); Check(In(f, 9, 6, "umowa"), "porządkowanie nie wyrzuca z ramek");
        l = JsonSerializer.Deserialize<PulpitLayout>(JsonSerializer.Serialize(l))!.Clean(); Check(l.Frames.Count == 2 && l.Copy().Frames[0].Title == "Praca" && !ReferenceEquals(l.Copy().Frames[0], l.Frames[0]), "zapis ramek"); l.Frames.Clear(); At(9, 6);
        l = JsonSerializer.Deserialize<PulpitLayout>("{\"Sizes\":{},\"Used\":[],\"Frames\":null}")!.Clean(); Check(l.Frames.Count == 0, "plik ze starszej wersji");

        // karteczka na ikonach
        Keep(9, 6); var before = At(9, 6); blocked = new() { (0, 0), (0, 1), (1, 0), (1, 1) }; p = At(9, 6); Check(!p.Values.Any(blocked.Contains) && before.Where(b => !blocked.Contains(b.Value)).All(b => p[b.Key] == b.Value), "ikony spod karteczki przechodzą obok, reszta stoi");
        blocked = Enumerable.Range(0, 54).Select(i => (i / 6, i % 6)).ToHashSet(); At(9, 6); blocked = null;

        var e = new PulpitExtra(); e.Put(18, 9, 1700, 20, 208, 180, 1920, 940); Check(e.At(18, 9, 1920, 940) == (1700, 20, 208, 180), "miejsce karteczki"); Check(e.At(9, 6, 1024, 678) == (804, 20, 208, 180), "odległość od prawej krawędzi na innym ekranie");
        Check(e.At(9, 1, 150, 100) is { } small && small.X >= 0 && small.X + small.W <= 150 && small.H <= 100 && e.At(9, 1, 100, 100) == null, "małe okno"); Check(new PulpitExtra { Kind = PulpitExtra.Calendar }.At(9, 2, 900, 200) == null, "kalendarz chowa się, gdy się nie mieści");
        var tmp = Directory.CreateTempSubdirectory("dodatki").FullName; var file = Path.Combine(tmp, "d.json"); var x = new PulpitExtras(file); e.Text = "mleko\r\nchleb „ź”"; x.List.Add(e); x.Save(); e.Text += "!"; x.Save();
        Check(new PulpitExtras(file).List.Single().Text == e.Text, "zapis karteczek"); File.WriteAllText(file, "{zepsute"); x = new PulpitExtras(file); Check(x.List.Single().Text == "mleko\r\nchleb „ź”" && File.ReadAllText(file + ".uszkodzony") == "{zepsute", "uszkodzony plik: poprzednia wersja"); x.Save(); Check(new PulpitExtras(file).List.Count == 1, "naprawiony plik");
        Directory.Delete(tmp, true); return n;
    }
}
