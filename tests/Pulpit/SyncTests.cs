using System.Text;
using Paker.Desktop;

static class SyncTests
{
    public static async Task<int> RunAsync()
    {
        int n = 0; void Check(bool ok, string what) { n++; if (!ok) { Console.Error.WriteLine("BŁĄD: " + what); Environment.Exit(1); } }
        var tmp = Directory.CreateTempSubdirectory("pulpit-sync").FullName; var drive = new FakeDrive(); var http = new HttpClient(drive); var ct = CancellationToken.None;

        // logowanie: przeglądarkę udaje zwykłe zapytanie na adres zwrotny
        var keys = GoogleLogin.ReadKeys("window.X = { DRIVE_CLIENT_ID: '1-a.apps.googleusercontent.com', DRIVE_CLIENT_SECRET: 'tajne' };")!;
        Check(keys.Id.StartsWith("1-a") && GoogleLogin.ReadKeys("DRIVE_CLIENT_ID: 'zly.example.com', DRIVE_CLIENT_SECRET: 'x'") == null, "dane programu");
        async Task<GoogleLogin.Saved> SignIn(string answer) => await new GoogleLogin(http, null).SignInAsync(keys, url =>
        {
            var q = url.Split('?')[1].Split('&').Select(p => p.Split('=')).ToDictionary(p => p[0], p => Uri.UnescapeDataString(p[1]));
            if (q["code_challenge_method"] != "S256" || !q["scope"].StartsWith(GoogleLogin.Scope)) throw new Exception("adres");
            _ = Task.Run(async () => { using var web = new HttpClient(); await web.GetAsync(q["redirect_uri"] + "favicon.ico"); await web.GetAsync(q["redirect_uri"] + "?state=obcy&code=zly"); await web.GetAsync(q["redirect_uri"] + "?state=" + Uri.EscapeDataString(q["state"]) + "&" + answer); });
        }, "Gotowe", new CancellationTokenSource(20000).Token);
        var session = await SignIn("code=kod%2F1"); Check(session.Email == "jan@example.com" && session.Refresh == "r", "logowanie");
        try { await SignIn("error=access_denied"); Check(false, "odmowa"); } catch (DriveSignedOutException e) { Check(e.Message == "access_denied", "odmowa zgody"); }

        PulpitStore Store(string name) => new(Path.Combine(tmp, name));
        var a = Store("A"); var b = Store("B"); var sa = new SyncState(); var sb = new SyncState();
        async Task<SyncReport> Sync(PulpitStore s, SyncState st, bool allow = false) => await new PulpitSync(s, new DriveApi(http, new GoogleLogin(http, session)) { RetryDelay = TimeSpan.Zero }, st, "Pulpit Paker", s == a ? "KOMP-A" : "KOMP-B", () => { }).RunAsync(allow, ct);
        string P(PulpitStore s, string rel) => Path.Combine(s.Root, rel.Replace('/', Path.DirectorySeparatorChar));
        int clock = 0; void Write(PulpitStore s, string rel, string text) { Directory.CreateDirectory(Path.GetDirectoryName(P(s, rel))!); File.WriteAllText(P(s, rel), text); File.SetLastWriteTimeUtc(P(s, rel), DateTime.UtcNow.AddSeconds(++clock)); }
        string Read(PulpitStore s, string rel) => File.Exists(P(s, rel)) ? File.ReadAllText(P(s, rel)) : "(brak)";
        async Task Quiet(string what) { int w = drive.Writes; var r1 = await Sync(a, sa); var r2 = await Sync(b, sb); Check(r1.Changes + r2.Changes == 0 && drive.Writes == w && r1.Errors.Count + r2.Errors.Count == 0, "spokój po: " + what); }

        // obce pliki tego samego projektu Google nie mogą trafić na pulpit
        drive.Add("obcy.txt", "moj-dysk", Encoding.UTF8.GetBytes("nie ruszać")); drive.Add("Inny folder", "moj-dysk", null);
        Write(a, "umowa.txt", "v1"); Write(a, "Faktury/styczeń & 1.txt", "100 zł"); Write(a, "Faktury/2026/puste.txt", ""); a.AddShortcut(a.Root, "office"); a.AddPhone(a.Root, "com.example/a.B", "Telefon"); a.NewFolder(a.Root, "Pusty"); Write(a, "~$umowa.docx", "x"); Write(a, "duzy.bin", new string('d', 6_000_000));
        drive.Fail = 2; drive.Expire = 1; var r = await Sync(a, sa); Check(r.Uploaded == 5 && r.Errors.Count == 0, "pierwsze wysłanie mimo limitu i wygasłego dostępu");
        r = await Sync(b, sb); Check(r.Downloaded == 5 && Read(b, "Faktury/styczeń & 1.txt") == "100 zł" && Read(b, "Faktury/2026/puste.txt") == "" && Directory.Exists(P(b, "Pusty")) && new FileInfo(P(b, "duzy.bin")).Length == 6_000_000, "drugi komputer");
        Check(!File.Exists(P(b, "obcy.txt")) && !File.Exists(P(b, "~$umowa.docx")) && !drive.Files.Any(f => f.Name.EndsWith(PulpitStore.PhoneExt)) && File.Exists(P(a, "Telefon.telefon")) && PulpitStore.AppIdOf(P(b, "office.pakerapp")) == "office", "tylko swoje pliki");
        await Quiet("pierwszej synchronizacji");

        // zmiana, zmiana nazwy i przeniesienie
        Write(b, "umowa.txt", "v2"); await Sync(b, sb); await Sync(a, sa); Check(Read(a, "umowa.txt") == "v2", "zmiana treści");
        int count = drive.Files.Count; b.Rename(P(b, "umowa.txt"), "Umowa najmu.txt"); b.Move(P(b, "duzy.bin"), P(b, "Pusty")); r = await Sync(b, sb); Check(r.Moved == 2 && r.Uploaded == 0 && drive.Files.Count == count, "przeniesienie bez ponownego wysyłania");
        r = await Sync(a, sa); Check(r.Moved == 2 && r.Downloaded == 0 && File.Exists(P(a, "Pusty/duzy.bin")) && Read(a, "Umowa najmu.txt") == "v2" && a.TrashEmpty, "przeniesienie na drugim komputerze");
        a.Rename(P(a, "Faktury"), "Rachunki"); r = await Sync(a, sa); await Sync(b, sb); Check(Read(b, "Rachunki/styczeń & 1.txt") == "100 zł" && File.Exists(P(b, "Rachunki/2026/puste.txt")) && !Directory.Exists(P(b, "Faktury")), "zmiana nazwy folderu");
        drive.Files.First(f => f.Name == "Rachunki" && !f.Trashed).Name = "rachunki"; await Sync(a, sa); await Sync(b, sb); Check(Directory.GetDirectories(a.Root).Any(d => Path.GetFileName(d) == "rachunki"), "wielkość liter z Dysku"); await Quiet("przenosinach");

        // zmiana w obu miejscach: zostają obie wersje
        Write(a, "Umowa najmu.txt", "z A"); Write(b, "Umowa najmu.txt", "z B"); await Sync(a, sa); r = await Sync(b, sb); await Sync(a, sa);
        Check(r.Conflicts == 1 && Read(a, "Umowa najmu.txt") == "z A" && Read(a, "Umowa najmu (KOMP-B).txt") == "z B" && Read(b, "Umowa najmu (KOMP-B).txt") == "z B", "konflikt"); await Quiet("konflikcie");
        Write(a, "nowy.txt", "1"); Write(b, "nowy.txt", "2"); await Sync(a, sa); await Sync(b, sb); await Sync(a, sa); Check(Read(a, "nowy.txt") == "1" && Read(a, "nowy (KOMP-B).txt") == "2", "dwa nowe pliki o tej samej nazwie");

        // usuwanie: zawsze do kosza, a edycja wygrywa z usunięciem
        a.Trash(P(a, "nowy.txt")); await Sync(a, sa); Check(drive.Files.Single(f => f.Name == "nowy.txt").Trashed, "kosz na Dysku"); await Sync(b, sb); Check(!File.Exists(P(b, "nowy.txt")) && b.TrashItems().Any(t => t.Name == "nowy.txt"), "kosz na drugim komputerze");
        b.Restore(b.TrashItems().First(t => t.Name == "nowy.txt")); await Sync(b, sb); await Sync(a, sa); Check(Read(a, "nowy.txt") == "1", "przywrócenie wraca wszędzie");
        a.Trash(P(a, "nowy.txt")); Write(b, "nowy.txt", "poprawiony"); await Sync(a, sa); await Sync(b, sb); await Sync(a, sa); Check(Read(a, "nowy.txt") == "poprawiony" && Read(b, "nowy.txt") == "poprawiony", "edycja wygrywa z usunięciem");
        a.Trash(P(a, "rachunki")); Write(b, "rachunki/nowa.txt", "ważna"); await Sync(a, sa); await Sync(b, sb); await Sync(a, sa); Check(Read(a, "rachunki/nowa.txt") == "ważna", "nowy plik ratuje usunięty folder"); await Quiet("usuwaniu");

        // zabezpieczenia
        drive.HideId = drive.Files.First(f => f.Name == "Umowa najmu.txt" && !f.Trashed).Id; r = await Sync(a, sa); Check(File.Exists(P(a, "Umowa najmu.txt")) && r.Deleted == 0, "spóźniona lista z Dysku niczego nie usuwa"); drive.HideId = null;
        a.NewFolder(a.Root, "Cel"); a.NewFolder(a.Root, "Skad"); Write(a, "Skad/cenny.txt", "cenny"); await Sync(a, sa); a.Move(P(a, "Skad/cenny.txt"), P(a, "Cel")); a.Trash(P(a, "Skad")); drive.BreakMove = "cenny.txt"; r = await Sync(a, sa);
        Check(r.Errors.Count == 1 && !drive.Files.First(f => f.Name == "Skad").Trashed, "nieudane przeniesienie nie pociąga usunięcia folderu"); drive.BreakMove = null; await Sync(a, sa); await Sync(b, sb); Check(Read(b, "Cel/cenny.txt") == "cenny" && !Directory.Exists(P(b, "Skad")), "ponowienie");
        foreach (var bad in new[] { "../wyjscie.txt", "..", "CON", "a\\b.txt", ".kosz" }) drive.Add(bad, sa.RootId, new byte[] { 1 }); var before = Directory.GetFileSystemEntries(tmp).Length; await Sync(a, sa); Check(Directory.GetFileSystemEntries(tmp).Length == before && !File.Exists(Path.Combine(tmp, "wyjscie.txt")), "złośliwe nazwy z Dysku");
        drive.Add("dwa.txt", sa.RootId, Encoding.UTF8.GetBytes("1")); drive.Add("dwa.txt", sa.RootId, Encoding.UTF8.GetBytes("2")); await Sync(a, sa); Check(Read(a, "dwa.txt") == "1" && Read(a, "dwa (2).txt") == "2", "dwie takie same nazwy na Dysku"); await Sync(b, sb); await Quiet("powtórzonych nazwach");
        for (int i = 0; i < 20; i++) Write(a, $"masa/{i}.txt", "m" + i); await Sync(a, sa); await Sync(b, sb);
        foreach (var e in a.List(a.Root)) a.Trash(e.Path); int alive = drive.Files.Count(f => !f.Trashed); r = await Sync(a, sa); Check(r.ConfirmDeletes >= 10 && r.FromDrive && drive.Files.Count(f => !f.Trashed) == alive, "duże usunięcie czeka na zgodę");
        r = await Sync(a, sa, true); Check(r.Deleted > 0 && r.ConfirmDeletes == 0, "usunięcie po zgodzie"); r = await Sync(b, sb); Check(r.ConfirmDeletes >= 10 && !r.FromDrive && File.Exists(P(b, "masa/3.txt")), "drugi komputer też pyta");
        drive.Get(sb.RootId).Trashed = true; r = await Sync(b, sb); Check(r.Uploaded >= 20 && File.Exists(P(b, "masa/3.txt")), "wyrzucony folder na Dysku nie czyści komputera");
        drive.Revoked = true; try { await Sync(b, sb); Check(false, "cofnięta zgoda"); } catch (DriveSignedOutException) { n++; }
        Check(drive.Files.Single(f => f.Name == "obcy.txt") is { Trashed: false } o && Encoding.UTF8.GetString(o.Data) == "nie ruszać", "obcy plik nietknięty");
        Directory.Delete(tmp, true); return n;
    }
}
