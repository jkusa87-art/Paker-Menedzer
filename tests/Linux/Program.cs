// Testy Menedżera na Linuxa. dotnet run --project tests/Linux -- <folder strony> [--siec id…]
// Z --siec instaluje i usuwa prawdziwe programy we własnym folderze tymczasowym.
using System.Net;
using System.Runtime.Versioning;
using Paker.Menedzer.Linux;
using Paker.Security;
[assembly: SupportedOSPlatform("linux")]

void Check(bool ok, string what) { if (!ok) throw new Exception("BŁĄD: " + what); Console.WriteLine("ok  " + what); }
var home = Directory.CreateTempSubdirectory("paker-test-").FullName;
foreach (var (k, d) in new[] { ("XDG_DATA_HOME", "dane z odstępem"), ("XDG_CONFIG_HOME", "ustawienia"), ("XDG_CACHE_HOME", "pamiec") }) Environment.SetEnvironmentVariable(k, Path.Combine(home, d));
try
{
    foreach (var (k, v) in L.Text)
    {
        Check(v.Length == 14 && v.All(x => x.Trim().Length > 0), "14 języków: " + k);
        Check(v.Select(x => (x.Contains("{0}"), x.Contains("{1}"))).Distinct().Count() == 1, "te same pola: " + k);
    }
    L.Init("xx"); Environment.SetEnvironmentVariable("LC_ALL", "sv_SE.UTF-8"); L.Init(""); Check(L.Language == "en", "nieznany język = angielski");
    L.Init("pl"); Check(L.T("open") == "Otwórz", "wybrany język");
    var apps = File.ReadAllText(Path.Combine(args[0], "apps.json")); var versions = File.ReadAllText(Path.Combine(args[0], "versions.json"));
    Check(ReleaseIntegrity.ValidCatalog(apps), "apps.json");
    var c = Catalog.Parse(apps, versions);
    Check(c.Apps.Count(a => !a.Game) >= 25 && c.Apps.Count(a => a.Game) >= 30, $"programy: {c.Apps.Count(a => !a.Game)}, gry: {c.Apps.Count(a => a.Game)}");
    Check(c.Apps.All(a => c.Sections.Any(s => s.Id == a.Section)), "każdy ma grupę");
    Check(c.Apps.Where(a => !a.Game).All(a => c.Latest.ContainsKey(a.Id)), "każdy program ma wydanie");
    Check(Catalog.Parse(apps.Replace("Radio-Linux.AppImage", "../Radio-Linux.AppImage"), versions).Apps.All(a => a.Id != "radio"), "podejrzana nazwa pliku odrzucona");
    Check(Installer.Quote("/a/b-1.AppImage") == "/a/b-1.AppImage" && Installer.Quote("/a b/$x`") == "\"/a b/\\\\$x\\\\`\"", "cudzysłowy w pliku .desktop");
    var i = Array.IndexOf(args, "--siec");
    if (i > 0)
    {
        using var http = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, AutomaticDecompression = DecompressionMethods.All }) { Timeout = TimeSpan.FromMinutes(10) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Paker-Test");
        foreach (var id in args[(i + 1)..])
        {
            var app = c.Apps.Single(a => a.Id == id);
            await Installer.Install(http, c, app, new byte[] { 1 }, new Progress<double>());
            var have = Installer.Installed(id) ?? throw new Exception("brak " + id);
            Check(have.Version == c.Latest[id].Version && !Installer.HasUpdate(c, id), $"{id} {have.Version} zainstalowany, Electron: {have.Electron}");
            var desktop = Path.Combine(Store.Menu, $"paker-{id}.desktop");
            Console.WriteLine(string.Join('\n', File.ReadLines(desktop).Where(x => x.StartsWith("Exec") || x.StartsWith("Name=") || x.StartsWith("Name[pl]"))));
            using var p = System.Diagnostics.Process.Start("desktop-file-validate", new[] { desktop }); p!.WaitForExit(); Check(p.ExitCode == 0, "plik .desktop poprawny");
            var old = new Catalog(); old.Apps.Add(app); old.Latest[id] = ("999.0.0", c.Latest[id].Url); Check(Installer.HasUpdate(old, id), "widać nowszą wersję");
            Check(Directory.GetFiles(Path.Combine(Store.Programs, id), ".pobieranie*").Length == 0, "bez resztek pobierania");
            if (Environment.GetEnvironmentVariable("ZOSTAW") == null) { Installer.Remove(id); Check(Installer.Installed(id) == null && !File.Exists(desktop), id + " usunięty"); }
            else { Installer.Start(id); await Task.Delay(9000); var n = System.Diagnostics.Process.GetProcesses().Count(x => { try { return File.ReadAllText($"/proc/{x.Id}/cmdline").Contains("appimage_extracted") || File.ReadAllText($"/proc/{x.Id}/cmdline").Contains(".mount_"); } catch { return false; } }); Check(n > 0, $"{id} działa, procesów: {n}"); }
        }
    }
    Console.WriteLine("Wszystko dobrze.");
}
finally { try { Directory.Delete(home, true); } catch { } }
