using System.Security.Cryptography;
using System.Text;
using Paker.Desktop;

static class VaultTests
{
    public static async Task<int> RunAsync()
    {
        int n = 0; void Check(bool ok, string what) { n++; if (!ok) { Console.Error.WriteLine("BŁĄD: " + what); Environment.Exit(1); } }
        void Throws(string message, Action a, string what) { try { a(); } catch (IOException e) { Check(message.Length == 0 || e.Message == message, what + " – " + e.Message); return; } Check(false, what); }
        byte[] B(string s) => Encoding.UTF8.GetBytes(s);

        // scrypt: wektory z RFC 7914, rozdział 12
        string Sc(string p, string s, int N, int r, int k) => Convert.ToHexString(VaultCrypto.Scrypt(B(p), B(s), N, r, k, 64)).ToLower();
        Check(Sc("", "", 16, 1, 1) == "77d6576238657b203b19ca42c18a0497f16b4844e3074ae8dfdffa3fede21442fcd0069ded0948f8326a753a0fc81f17e8d3e0fb2e0d3628cf35e20c38d18906", "scrypt 1");
        Check(Sc("password", "NaCl", 1024, 8, 16) == "fdbabe1c9d3472007856e7190d01e9fe7c6ad7cbc8237830e77376634b3731622eaf30d92e22a3886ff109279d9830dac727afb94a83ee6d8360cbdfa2cc0640", "scrypt 2");
        Check(Sc("pleaseletmein", "SodiumChloride", 16384, 8, 1) == "7023bdcb3afd7348461c06cd81fd38ebfda8fbba904f8e3ea9b543f6545da1f2d5432955613f0fcf62d49705242a9af9e61e85dc0d651e40dfcf017b45575887", "scrypt 3");

        foreach (int stride in new[] { 2, 4, 8, 64 }) Check(VaultCrypto.Scrypt(B("pleaseletmein"), B("SodiumChloride"), 16384, 8, 1, 64, stride).AsSpan().SequenceEqual(VaultCrypto.Scrypt(B("pleaseletmein"), B("SodiumChloride"), 16384, 8, 1, 64, 1)), "scrypt z oszczędzaniem pamięci " + stride);
        { long asked = 0; var was = VaultCrypto.Stride; VaultCrypto.Stride = b => { asked = b; return 8; }; Check(Sc("password", "NaCl", 1024, 8, 16).StartsWith("fdbabe1c9d347200") && asked == 1 << 20, "wybór pamięci"); VaultCrypto.Stride = was; }

        // pliki: granice kawałków, każda ingerencja wykryta
        var key = RandomNumberGenerator.GetBytes(32);
        foreach (int size in new[] { 0, 1, (1 << 20) - 1, 1 << 20, (1 << 20) + 1, 3 << 20 })
        {
            var data = RandomNumberGenerator.GetBytes(size); var box = new MemoryStream(); VaultCrypto.Encrypt(new MemoryStream(data), box, key, default); var sealed_ = box.ToArray(); var back = new MemoryStream(); VaultCrypto.Decrypt(new MemoryStream(sealed_), back, key, default);
            Check(back.ToArray().AsSpan().SequenceEqual(data), "plik " + size);
            void Bad(byte[] x, string what) => Throws("damaged", () => VaultCrypto.Decrypt(new MemoryStream(x), Stream.Null, key, default), what + " " + size);
            var flip = sealed_.ToArray(); flip[^1] ^= 1; Bad(flip, "zmieniony bajt"); Bad(sealed_[..^1], "ucięty"); Bad(sealed_.Concat(new byte[] { 0 }).ToArray(), "dopisany");
            int part = (1 << 20) + 16; if (size > 1 << 20) { Bad(sealed_[..(8 + part)], "ucięty na granicy kawałka"); if (size >= 2 << 20) { var swap = sealed_.ToArray(); sealed_.AsSpan(8, part).CopyTo(swap.AsSpan(8 + part)); sealed_.AsSpan(8 + part, part).CopyTo(swap.AsSpan(8)); Bad(swap, "zamienione kawałki"); } }
        }
        Check(!VaultCrypto.Seal(key, B("a"), "x").AsSpan().SequenceEqual(VaultCrypto.Seal(key, B("a"), "x")) && VaultCrypto.Unseal(key, VaultCrypto.Seal(key, B("a"), "x"), "y") == null, "małe dane");
        for (int i = 0; i < 50; i++) { var raw = RandomNumberGenerator.GetBytes(20); if (i < 3) raw[0] = 0; var t = VaultCrypto.RecoveryText(raw); Check(t.Length == 39 && VaultCrypto.RecoveryBytes(" " + t.ToLower().Replace("-", " ").Replace('0', 'o').Replace('1', 'l'))!.AsSpan().SequenceEqual(raw), "klucz awaryjny " + t); }
        Check(VaultCrypto.RecoveryBytes("ABCD") == null && VaultCrypto.RecoveryBytes(new string('U', 32)) == null, "zły klucz awaryjny");

        // Sejf
        PulpitVault.Cost = 1024;
        var tmp = Directory.CreateTempSubdirectory("sejf").FullName; var s = new PulpitStore(Path.Combine(tmp, "A"));
        Throws("short", () => PulpitVault.Create(s, s.Root, "Sejf", "krótkie"), "krótkie hasło");
        const string Pass = "zażółć gęślą jaźń"; var (v, recovery) = PulpitVault.Create(s, s.Root, "Sejf", Pass); var dir = v.Dir;
        Check(PulpitVault.Title(dir) == "Sejf" && PulpitVault.IsVault(dir) && PulpitVault.Title("Sejf.pakersejf") == "Sejf", "nazwa");
        var src = Path.Combine(s.Root, "Prywatne"); Directory.CreateDirectory(Path.Combine(src, "Pod")); File.WriteAllText(Path.Combine(src, "PESEL tajny.txt"), "TAJNA-TREŚĆ-123"); File.WriteAllText(Path.Combine(src, "Pod", "b.txt"), "b");
        var when = new DateTime(2024, 5, 6, 7, 8, 9, DateTimeKind.Utc); File.SetLastWriteTimeUtc(Path.Combine(src, "PESEL tajny.txt"), when);
        var snap = PulpitVault.Snapshot(src); var folder = v.Add(src, ""); Check(snap == PulpitVault.Snapshot(src), "oryginał bez zmian"); File.WriteAllText(Path.Combine(src, "Pod", "b.txt"), "bb"); Check(snap != PulpitVault.Snapshot(src), "zmiana oryginału zauważona");
        s.Erase(src); Check(!Directory.Exists(src) && s.TrashEmpty, "oryginał usunięty bez kosza"); Throws("", () => s.Erase(tmp), "usuwanie poza pulpitem");
        var secret = v.Children(folder.Id).Single(i => i.Name == "PESEL tajny.txt"); Check(v.Count == 4 && v.Children("").Single().Name == "Prywatne" && secret.Time == when && v.PathOf(secret.Id) == "Prywatne › PESEL tajny.txt", "zawartość");
        foreach (var f in Directory.GetFiles(dir)) { var text = Encoding.UTF8.GetString(File.ReadAllBytes(f)); Check(!text.Contains("TAJNA") && !text.Contains("PESEL") && !Path.GetFileName(f).Contains("PESEL"), "nic jawnego na dysku"); }
        var outDir = Path.Combine(tmp, "wyjete"); Directory.CreateDirectory(outDir); var got = v.Extract(folder.Id, outDir); Check(File.ReadAllText(Path.Combine(got, "PESEL tajny.txt")) == "TAJNA-TREŚĆ-123" && File.ReadAllText(Path.Combine(got, "Pod", "b.txt")) == "b" && File.GetLastWriteTimeUtc(Path.Combine(got, "PESEL tajny.txt")) == when, "wyjęcie folderu");
        Check(!PulpitSearch.Index(new[] { s.Root }, 1000, default).Any(), "wyszukiwarka nie zagląda do Sejfu"); Throws("loop", () => v.Add(s.Root, ""), "folder z Sejfem do Sejfu"); Throws("loop", () => v.Add(dir, ""), "Sejf do siebie");

        // nazwy, przenoszenie, usuwanie
        v.Rename(secret.Id, "umowa.txt"); Throws("", () => v.Rename(secret.Id, "../x"), "zła nazwa"); Throws("exists", () => v.Rename(secret.Id, "POD"), "zajęta nazwa"); var pod = v.Children(folder.Id).Single(i => i.Folder); Throws("loop", () => v.Move(folder.Id, pod.Id), "pętla");
        v.Move(secret.Id, ""); var twin = v.Add(new MemoryStream(B("2")), "umowa.txt", "", when); Check(twin.Name == "umowa (2).txt" && v.Children("").Count == 3, "wolna nazwa"); int blobs = Directory.GetFiles(dir, "*.dane").Length;
        v.Replace(twin.Id, new MemoryStream(B("nowa")), when); Check(Directory.GetFiles(dir, "*.dane").Length == blobs, "stara treść usunięta"); v.Delete(folder.Id); Check(v.Count == 2 && Directory.GetFiles(dir, "*.dane").Length == 2 && Directory.GetFiles(dir, "*.wpis").Length == 2, "usunięcie folderu z zawartością");

        // hasła i klucz awaryjny
        v.Dispose(); Throws("locked", () => v.NewFolder("", "x"), "zamknięty"); Check(v.Children("").Count == 0 && v.Closed, "po zamknięciu nic nie widać");
        Check(PulpitVault.Open(s, dir, "zażółć gęślą jazn") == null && PulpitVault.OpenRecovery(s, dir, VaultCrypto.RecoveryText(new byte[20])) == null, "złe hasło i klucz");
        v = PulpitVault.Open(s, dir, Pass.Normalize(NormalizationForm.FormD))!; Check(v.Children("").Count == 2, "otwarcie hasłem"); v.ChangePassword("nowe hasło 1"); Check(v.CheckPassword("nowe hasło 1") && !v.CheckPassword(Pass), "zmiana hasła"); v.Dispose();
        Check(PulpitVault.Open(s, dir, Pass) == null, "stare hasło nie działa"); v = PulpitVault.OpenRecovery(s, dir, recovery)!; Check(v.Children("").Count == 2, "klucz awaryjny po zmianie hasła"); var recovery2 = v.NewRecovery(); v.Dispose();
        Check(PulpitVault.OpenRecovery(s, dir, recovery) == null, "stary klucz awaryjny nie działa"); File.Delete(Path.Combine(dir, "klucz.json")); PulpitVault.OpenRecovery(s, dir, recovery2)!.Dispose(); n++;
        v = PulpitVault.Open(s, dir, "nowe hasło 1")!; v.ChangePassword(Pass); Check(File.Exists(Path.Combine(dir, "klucz.json")), "klucz odtworzony z kopii");

        // uszkodzenia
        var meta = Directory.GetFiles(dir, "*.wpis")[0]; var good = File.ReadAllBytes(meta); var broken = good.ToArray(); broken[40] ^= 1; File.WriteAllBytes(meta, broken); File.SetLastWriteTimeUtc(meta, when); v.Scan(); Check(v.Damaged == 1, "uszkodzony wpis"); v.Scan(); Check(v.Damaged == 1, "uszkodzony wpis nadal zgłaszany"); File.WriteAllBytes(meta, good); v.Scan(); Check(v.Damaged == 0 && v.Count == 2, "naprawiony wpis");
        var victim = v.Children("").First(); var blob = Path.Combine(dir, victim.Blob + ".dane"); s.Trash(blob); Check(s.TrashEmpty && s.TrashItems().Single().Inner, "kawałek Sejfu niewidoczny w koszu"); Check(File.Exists(v.Extract(victim.Id, outDir)), "treść wraca z kosza"); File.Delete(blob); Throws("notyet", () => v.Extract(victim.Id, outDir), "treść jeszcze nie pobrana"); v.Delete(victim.Id);

        // otwieranie w programach
        var deskDir = Path.Combine(tmp, "biurko"); var desk = new VaultDesk(deskDir); var doc = v.Add(new MemoryStream(B("v1")), "pismo.txt", v.NewFolder("", "Listy").Id, when); int clock = 0;
        void Put(string p, string text) { File.WriteAllText(p, text); File.SetLastWriteTimeUtc(p, DateTime.UtcNow.AddSeconds(++clock)); } string Text(string id) { var p = v.Extract(id, outDir); var t = File.ReadAllText(p); File.Delete(p); return t; }
        var open = desk.Open(v, doc.Id); Check(File.ReadAllText(open) == "v1" && desk.Open(v, doc.Id) == open && desk.Save(v) == (0, 0), "otwarcie"); Put(open, "v2"); Check(desk.Save(v) == (1, 0) && Text(doc.Id) == "v2" && desk.Save(v) == (0, 0), "zapis wraca do Sejfu");
        Put(Path.Combine(Path.GetDirectoryName(open)!, "pismo.pdf"), "pdf"); Put(Path.Combine(Path.GetDirectoryName(open)!, "~$pismo.docx"), "x"); desk.Save(v); Check(v.Children(doc.Parent).Select(c => c.Name).SequenceEqual(new[] { "pismo.pdf", "pismo.txt" }), "„Zapisz jako” obok też trafia do Sejfu");
        using (new FileStream(open, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite)) if (OperatingSystem.IsWindows()) Check(desk.Close(v) == 1 && File.Exists(open), "plik trzymany przez program zostaje"); Check(desk.Close(v) == 0 && !Directory.EnumerateFileSystemEntries(deskDir).Any(), "po zamknięciu nie ma jawnych kopii");
        open = desk.Open(v, doc.Id); v.Replace(doc.Id, new MemoryStream(B("z innego komputera")), when); Put(open, "moje"); desk.Close(v); Check(v.Children(doc.Parent).Count == 3 && Text(doc.Id) == "z innego komputera" && Text(v.Children(doc.Parent).Single(c => c.Name == "pismo (2).txt").Id) == "moje", "zmiana w dwóch miejscach: obie wersje");
        open = desk.Open(v, doc.Id); v.Replace(doc.Id, new MemoryStream(B("nowsza")), when); Check(File.ReadAllText(desk.Open(v, doc.Id)) == "nowsza", "ponowne otwarcie daje nowszą wersję"); open = desk.Open(v, doc.Id); v.Delete(doc.Id); Put(open, "usunięty"); desk.Close(v); Check(v.Children(doc.Parent).Any(c => c.Name == "pismo.txt"), "zmieniony plik wraca mimo usunięcia");
        // awaria: zmieniona kopia czeka na otwarcie Sejfu, niezmieniona znika przy starcie
        var again = v.Children(doc.Parent).Single(c => c.Name == "pismo.txt"); var pdf = v.Children(doc.Parent).Single(c => c.Name == "pismo.pdf"); open = desk.Open(v, again.Id); var idle = desk.Open(v, pdf.Id); Put(open, "przed awarią"); Directory.CreateDirectory(Path.Combine(deskDir, "bezspisu"));
        desk = new VaultDesk(deskDir); Check(File.Exists(open) && !File.Exists(idle) && desk.Count(v.Id) == 1 && Directory.GetDirectories(deskDir).Length == 1, "start po awarii"); desk.Sweep(_ => false); Check(File.Exists(open), "sprzątanie nie rusza zmian"); Check(desk.Save(v).Saved == 1 && Text(again.Id) == "przed awarią" && desk.Close(v) == 0, "zmiany sprzed awarii w Sejfie");

        // dwa komputery przez Dysk Google
        var drive = new FakeDrive(); var http = new HttpClient(drive); var session = new GoogleLogin.Saved { Id = "1-a.apps.googleusercontent.com", Secret = "tajne", Refresh = "r", Email = "jan@example.com" };
        var b = new PulpitStore(Path.Combine(tmp, "B")); var sa = new SyncState(); var sb = new SyncState();
        async Task<SyncReport> Sync(PulpitStore x, SyncState st) => await new PulpitSync(x, new DriveApi(http, new GoogleLogin(http, session)) { RetryDelay = TimeSpan.Zero }, st, "Pulpit Paker", x == s ? "KOMP-A" : "KOMP-B", () => { }).RunAsync(false, default);
        await Sync(s, sa); await Sync(b, sb); Check(drive.Files.Count > 4 && !drive.Files.Any(f => f.Name.Contains("pismo") || Encoding.UTF8.GetString(f.Data).Contains("awarią")), "na Dysku tylko szyfrogram");
        var dirB = Path.Combine(b.Root, Path.GetFileName(dir)); var w = PulpitVault.Open(b, dirB, Pass)!; Check(w.Count == v.Count && w.Damaged == 0, "drugi komputer otwiera tym samym hasłem");
        async Task Both() { await Sync(s, sa); await Sync(b, sb); v.Scan(); w.Scan(); await Sync(b, sb); await Sync(s, sa); v.Scan(); w.Scan(); await Sync(b, sb); await Sync(s, sa); v.Scan(); w.Scan(); }
        string TextIn(PulpitVault x, string id) { var p = x.Extract(id, outDir); var t = File.ReadAllText(p); File.Delete(p); return t; } string List(PulpitVault x, string p) => string.Join(", ", x.Children(p).Select(c => c.Name + (c.Folder ? "" : "=" + TextIn(x, c.Id))).OrderBy(z => z, StringComparer.Ordinal));
        v.Replace(again.Id, new MemoryStream(B("z A")), when); w.Replace(again.Id, new MemoryStream(B("z B")), when); await Both(); var la = List(v, doc.Parent); Check(la == List(w, doc.Parent) && la.Contains("=z A") && la.Contains("=z B") && v.Damaged + w.Damaged == 0 && !Directory.GetFiles(dir).Concat(Directory.GetFiles(dirB)).Any(f => f.Contains("KOMP")), "zmiana na dwóch komputerach: obie wersje, " + la);
        v.Rename(pdf.Id, "A.pdf"); w.Rename(pdf.Id, "B.pdf"); await Both(); la = List(v, doc.Parent); Check(la == List(w, doc.Parent) && la.Split(".pdf").Length == 2, "dwie nazwy tego samego pliku: jedna wygrywa, " + la);
        v.Delete(pdf.Id); w.Rename(pdf.Id, "uratowany.pdf"); await Both(); Check(w.Children(doc.Parent).Any(c => c.Name == "uratowany.pdf" && w.Ready(c)), "zmiana nazwy wygrywa z usunięciem"); await Both(); Check(List(v, doc.Parent) == List(w, doc.Parent) && List(v, doc.Parent).Contains("uratowany.pdf=pdf"), "treść wraca na oba komputery");
        var f1 = v.NewFolder("", "F1"); var f2 = v.NewFolder("", "F2"); await Both(); v.Move(f1.Id, f2.Id); w.Move(f2.Id, f1.Id); await Both(); Check(v.Children("").Count(c => c.Name is "F1" or "F2") >= 1 && w.Children("").Count == v.Children("").Count, "foldery włożone w siebie nawzajem nie znikają");
        v.Delete(doc.Parent); var late = w.Add(new MemoryStream(B("spóźniony")), "spóźniony.txt", doc.Parent, when); await Both(); Check(v.Children("").Any(c => c.Id == late.Id) && w.Children("").Any(c => c.Id == late.Id), "plik z usuniętego folderu trafia na wierzch");
        v.ChangePassword("hasło z komputera A"); w.ChangePassword("hasło z komputera B"); await Both(); v.Dispose(); w.Dispose(); using (var x = PulpitVault.Open(s, dir, "hasło z komputera A")) using (var y = PulpitVault.Open(b, dirB, "hasło z komputera B")) Check(x != null && y != null, "hasło zmienione w dwóch miejscach: działają oba");
        foreach (var f in Directory.GetFiles(dir, "klucz*")) File.Delete(f); Throws("nohead", () => PulpitVault.Open(s, dir, Pass), "brak pliku z kluczem");

        // PIN
        var pin = new PulpitPin(Path.Combine(tmp, "pin.json")); var now = DateTime.UtcNow; Check(!pin.On && !PulpitPin.Valid("12a4") && !PulpitPin.Valid("123"), "PIN wyłączony"); pin.Set("2580"); Check(pin.On && pin.Check("2580", now) && !File.ReadAllText(pin.File).Contains("2580"), "PIN");
        for (int i = 0; i < 5; i++) Check(!pin.Check("0000", now), "zły PIN"); Check(!pin.Check("2580", now) && pin.Wait(now).TotalSeconds > 25 && pin.Check("2580", now.AddSeconds(31)), "przerwa po pięciu pomyłkach"); pin.Clear(); Check(!pin.On && pin.Check("1", now), "usunięcie pliku wyłącza PIN");

        PulpitVault.Cost = 1 << 17; var watch = System.Diagnostics.Stopwatch.StartNew(); VaultCrypto.Scrypt(B("x"), B("y"), 1 << 17, 8, 1, 32); foreach (var k in new[] { 4, 8 }) { var slow = System.Diagnostics.Stopwatch.StartNew(); VaultCrypto.Scrypt(B("x"), B("y"), 1 << 17, 8, 1, 32, k); Console.WriteLine($"  z 1/{k} pamięci: {slow.ElapsedMilliseconds} ms"); } Console.WriteLine($"  hasło liczone {watch.ElapsedMilliseconds} ms");
        Directory.Delete(tmp, true); return n;
    }
}
