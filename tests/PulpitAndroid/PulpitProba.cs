using System.Text;
using Paker.Desktop;

namespace PakerMenedzer.Droid;

/// <summary>Tylko w wersji do próby na emulatorze: przykładowe pliki z kilkoma wersjami oraz sprawdzenie szyfrowania zgody i prawdziwego połączenia HTTPS.</summary>
internal static class PulpitProba
{
    private static bool done;
    /// <summary>Udawany Dysk i Zdjęcia: dwa obrazy, film i film jeszcze nieprzygotowany.</summary>
    public static HttpMessageHandler Google()
    {
        var google = new FakePhotos(new FakeDrive()) { After = 3 };
        byte[] Picture(Android.Graphics.Color color) { using var b = Android.Graphics.Bitmap.CreateBitmap(320, 240, Android.Graphics.Bitmap.Config.Argb8888!)!; b.EraseColor(color); using var m = new MemoryStream(); b.Compress(Android.Graphics.Bitmap.CompressFormat.Jpeg!, 90, m); return m.ToArray(); }
        google.Picked.Add(new() { Id = "a", Name = "Morze.jpg", Data = Picture(Android.Graphics.Color.Teal) }); google.Picked.Add(new() { Id = "b", Name = "Plaża.HEIC", Data = Picture(Android.Graphics.Color.Orange) });
        google.Picked.Add(new() { Id = "c", Name = "Fale.mov", Mime = "video/mp4", Status = "READY", Data = new byte[300_000] }); google.Picked.Add(new() { Id = "d", Name = "Nowy.mp4", Mime = "video/mp4", Status = "PROCESSING", Data = new byte[10] });
        return google;
    }
    private static void Log(string text) => Android.Util.Log.Info("PAKERPROBA", text);

    public static async Task RunAsync(PulpitLink link)
    {
        if (done) return;
        done = true;
        try
        {
            var root = link.Store.Root; string P(string n) => Path.Combine(root, n);
            Directory.CreateDirectory(P("Faktury/2026")); File.WriteAllText(P("Faktury/styczeń.pdf"), "x"); File.WriteAllText(P("nowy.txt"), "zakupy\r\n");
            using (var b = Android.Graphics.Bitmap.CreateBitmap(300, 200, Android.Graphics.Bitmap.Config.Argb8888!)!) { b.EraseColor(Android.Graphics.Color.SteelBlue); using var f = File.Create(P("zdjęcie.png")); b.Compress(Android.Graphics.Bitmap.CompressFormat.Png!, 90, f); }
            if (!Directory.GetDirectories(root, "Sejf*").Any()) await Task.Run(() =>
            {
                var (v, _) = PulpitVault.Create(link.Store, root, "Sejf", "tajne haslo"); v.Add(new MemoryStream(Encoding.UTF8.GetBytes("sekret")), "tajne.txt", "", DateTime.UtcNow); v.Add(P("zdjęcie.png"), ""); v.Add(P("Faktury"), ""); v.Dispose();
                foreach (int k in new[] { 1, 4, 8 }) { var w = System.Diagnostics.Stopwatch.StartNew(); var key = VaultCrypto.Scrypt(new byte[] { 1 }, new byte[] { 2 }, 1 << 17, 8, 1, 32, k); Log($"scrypt 1/{k}: {w.ElapsedMilliseconds} ms {Convert.ToHexString(key)[..8]}"); }
                Log("stride " + VaultCrypto.Stride(1L << 27));
            });
            for (int i = 1; i <= 3; i++) { File.WriteAllText(P("Umowa.docx"), new string('a', i * 1500)); File.SetLastWriteTimeUtc(P("Umowa.docx"), DateTime.UtcNow.AddMinutes(i - 60)); while (link.Now == PulpitLink.Mood.Working) await Task.Delay(50); await link.SyncAsync(false, true); }
            Log("versions " + (await Task.Run(() => link.Versions(P("Umowa.docx"))!.ReadAsync(default))).List.Count);
            var data = Encoding.UTF8.GetBytes("zgoda ąę"); var shut = PulpitLink.Lock(data); Log("keystore " + (PulpitLink.Unlock(shut).AsSpan().SequenceEqual(data) && !shut.AsSpan().EndsWith(data)));
            // prawdziwe adresy Google bez zgody: 401 i 400 dowodzą, że TLS, PATCH i wysyłka działają na Androidzie
            using var web = new HttpClient(PulpitLink.Handler()) { Timeout = TimeSpan.FromSeconds(30) };
            var codes = await Task.Run(async () =>
            {
                var patch = await web.PatchAsync("https://www.googleapis.com/drive/v3/files/x", new StringContent("{}", Encoding.UTF8, "application/json"));
                var token = await web.PostAsync("https://oauth2.googleapis.com/token", new StringContent("grant_type=refresh_token", Encoding.ASCII, "application/x-www-form-urlencoded"));
                var keys = GoogleLogin.ReadKeys(await web.GetStringAsync("https://pakersoft.com/clouds/config.js"));
                return (int)patch.StatusCode + " " + (int)token.StatusCode + " " + (keys != null);
            });
            Log("https " + codes);
        }
        catch (Exception e) { Log("error " + e.ToString().Replace('\n', ' ')); }
        Log("done");
    }
}
