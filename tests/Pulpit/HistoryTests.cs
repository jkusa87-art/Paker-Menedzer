using System.Text;
using Paker.Desktop;
using What = Paker.Desktop.SyncEvent.What;

static class HistoryTests
{
    public static async Task<int> RunAsync()
    {
        int n = 0; void Check(bool ok, string what) { n++; if (!ok) { Console.Error.WriteLine("BŁĄD: " + what); Environment.Exit(1); } }
        var tmp = Directory.CreateTempSubdirectory("pulpit-historia").FullName; var drive = new FakeDrive(); var http = new HttpClient(drive); var ct = CancellationToken.None;
        var session = new GoogleLogin.Saved { Id = "1", Secret = "s", Refresh = "r" }; var api = new DriveApi(http, new GoogleLogin(http, session)) { RetryDelay = TimeSpan.Zero };
        var a = new PulpitStore(Path.Combine(tmp, "A")); var b = new PulpitStore(Path.Combine(tmp, "B")); var sa = new SyncState(); var sb = new SyncState();
        async Task<List<SyncEvent>> Sync(PulpitStore s, SyncState st) => (await new PulpitSync(s, api, st, "P", s == a ? "KA" : "KB", () => { }).RunAsync(false, ct)).Events;
        string P(PulpitStore s, string rel) => Path.Combine(s.Root, rel.Replace('/', Path.DirectorySeparatorChar));
        int clock = 0; void Write(PulpitStore s, string rel, string text) { Directory.CreateDirectory(Path.GetDirectoryName(P(s, rel))!); File.WriteAllText(P(s, rel), text); File.SetLastWriteTimeUtc(P(s, rel), DateTime.UtcNow.AddSeconds(++clock - 1000)); }
        void Same(List<SyncEvent> got, string what, params (What Kind, string Path, string Detail)[] want) => Check(got.Select(e => (e.Kind, e.Path, e.Detail)).OrderBy(e => e).SequenceEqual(want.OrderBy(e => e)), what + ": " + string.Join(", ", got));

        // co trafia do historii
        Write(a, "F/raport.txt", "v1"); Same(await Sync(a, sa), "nowe", (What.Sent, "F", ""), (What.Sent, "F/raport.txt", "")); Same(await Sync(b, sb), "pobrane", (What.Got, "F", ""), (What.Got, "F/raport.txt", ""));
        Same(await Sync(a, sa), "bez zmian");
        Write(b, "F/raport.txt", "v2 dłuższa"); Same(await Sync(b, sb), "zmiana", (What.SentChange, "F/raport.txt", "")); Same(await Sync(a, sa), "zmiana z Dysku", (What.GotChange, "F/raport.txt", ""));
        a.Move(P(a, "F/raport.txt"), a.Root); Same(await Sync(a, sa), "przeniesienie", (What.Moved, "raport.txt", "F/raport.txt")); Same(await Sync(b, sb), "przeniesienie z Dysku", (What.Moved, "raport.txt", "F/raport.txt"));
        Write(a, "raport.txt", "v3 A"); Write(b, "raport.txt", "v3 B"); await Sync(a, sa); var both = await Sync(b, sb); Check(both.Count(e => e.Kind == What.Conflict && e.Detail == "raport (KB).txt") == 1, "konflikt"); await Sync(a, sa);
        a.Trash(P(a, "raport (KB).txt")); Same(await Sync(a, sa), "kosz", (What.TrashedOnDrive, "raport (KB).txt", "")); Same(await Sync(b, sb), "kosz z Dysku", (What.TrashedHere, "raport (KB).txt", ""));
        Write(a, "Sejf A1B2C3.pakersejf/1.wpis", "x"); Write(a, "Sejf A1B2C3.pakersejf/1.dane", "y"); Same(await Sync(a, sa), "nowy Sejf jako jeden wpis", (What.Sent, "Sejf A1B2C3.pakersejf", "")); await Sync(b, sb);
        Write(a, "Sejf A1B2C3.pakersejf/1.wpis", "xx"); Write(a, "Sejf A1B2C3.pakersejf/2.dane", "z"); File.Delete(P(a, "Sejf A1B2C3.pakersejf/1.dane")); Same(await Sync(a, sa), "zmiany w Sejfie jako jeden wpis", (What.SentChange, "Sejf A1B2C3.pakersejf", "")); Same(await Sync(b, sb), "zmiany w Sejfie z Dysku", (What.GotChange, "Sejf A1B2C3.pakersejf", ""));

        // wersje: Drive pamięta v1, v2 i v3 A
        var v = new PulpitVersions(a, api, sa.Items["raport.txt"].Id, P(a, "raport.txt")); var (list, local) = await v.ReadAsync(ct); var file = drive.Get(sa.Items["raport.txt"].Id);
        Check(list.Count == 3 && list[0].Latest && list.Count(x => x.Latest) == 1 && list[0].Md5 == local && list[2].Size == 2, "lista wersji, najnowsza pierwsza");
        var copy = await v.CopyAsync(list[1], ct); Check(File.ReadAllText(copy) == "v2 dłuższa" && Path.GetFileName(copy).StartsWith("raport (20") && File.ReadAllText(v.Path) == "v3 A" && !file.Versions.Any(r => r.Keep), "wersja jako osobny plik, bez śladu na Dysku"); File.Delete(copy);
        await v.RestoreAsync(list[2], ct); Check(File.ReadAllText(v.Path) == "v1" && a.TrashItems()[0] is { Name: "raport.txt" } t && File.ReadAllText(t.DataPath) == "v3 A", "przywrócenie, obecny plik w koszu");
        Same(await Sync(a, sa), "przywrócona wersja idzie na Dysk", (What.SentChange, "raport.txt", "")); await Sync(b, sb); Check(File.ReadAllText(P(b, "raport.txt")) == "v1" && file.Versions.Count == 4, "i na drugi komputer");
        (list, local) = await v.ReadAsync(ct); Check(list.Count == 4 && list[0].Md5 == local && list[3].Md5 == local, "cofnięcie też jest wersją");
        await v.RestoreAsync(list[1], ct); Check(File.ReadAllText(v.Path) == "v3 A", "da się wrócić do nowszej");

        // awarie nie psują pliku
        int trash = a.TrashItems().Count; drive.BreakVersion = true; try { await v.RestoreAsync(list[2], ct); Check(false, "uszkodzone pobranie"); } catch (IOException e) { Check(e.Message == "md5" && File.ReadAllText(v.Path) == "v3 A" && a.TrashItems().Count == trash, "uszkodzone pobranie niczego nie zmienia"); } drive.BreakVersion = false;
        file.Versions[1].Keep = true; list = (await v.ReadAsync(ct)).List; File.Delete(await v.CopyAsync(list.Single(x => x.Pinned), ct)); Check(file.Versions[1].Keep, "wersja zachowana przez użytkownika zostaje zachowana");
        File.Delete(v.Path); try { await v.RestoreAsync(list[2], ct); Check(false, "brak pliku"); } catch (IOException e) { Check(e.Message == "missing", "brak pliku na pulpicie"); }
        Check((await new PulpitVersions(a, api, "nie-ma", v.Path).ReadAsync(ct)).List.Count == 0, "pliku nie ma na Dysku");
        Check(!Directory.EnumerateFiles(Path.Combine(a.Root, ".kosz"), "pobierane-*").Any(), "bez resztek po pobieraniu");
        try { a.Replace(Path.Combine(tmp, "obcy.txt"), v.Path); Check(false, "obcy"); } catch (IOException) { n++; }

        // plik historii
        var hf = Path.Combine(tmp, "h.json"); var h = new PulpitHistory(hf); var now = DateTime.UtcNow; SyncEvent Ev(What k, string p, string d = "", double hours = 0) => new(now.AddHours(hours), k, p, false, d);
        h.Add(new[] { Ev(What.Sent, "ą.txt") }); h.Add(new[] { Ev(What.Problem, "x", "zajęty"), Ev(What.Problem, "x", "zajęty", 1), Ev(What.Problem, "x", "inny", 1), Ev(What.Problem, "x", "zajęty", 13) });
        h = new PulpitHistory(hf); Check(h.Items.Count == 4 && h.Items[0].Path == "ą.txt" && h.Items[3].Time == now.AddHours(13), "zapis i powtarzający się kłopot");
        h.Add(Enumerable.Range(0, 1500).Select(i => Ev(What.Got, "p" + i))); Check(new PulpitHistory(hf).Items is { Count: PulpitHistory.Max } l && l[^1].Path == "p1499", "tylko ostatnie wpisy"); h.Clear(); Check(new PulpitHistory(hf).Items.Count == 0, "czyszczenie");
        File.WriteAllText(hf, "[null,{\"Kind\":77,\"Path\":\"a\"},{\"Kind\":0,\"Path\":\"dobry\"}]"); Check(new PulpitHistory(hf).Items.Count <= 1, "dziwne wpisy pominięte"); File.WriteAllText(hf, "{{{"); Check(new PulpitHistory(hf).Items.Count == 0, "uszkodzony plik");
        Directory.Delete(tmp, true); return n;
    }
}
