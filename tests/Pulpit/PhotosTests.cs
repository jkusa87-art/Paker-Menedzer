using System.Net;
using Paker.Desktop;

static class PhotosTests
{
    public static async Task<int> RunAsync()
    {
        int n = 0; void Check(bool ok, string what) { n++; if (!ok) { Console.Error.WriteLine("BŁĄD: " + what); Environment.Exit(1); } }
        var tmp = Directory.CreateTempSubdirectory("pulpit-zdjecia").FullName; var fake = new FakePhotos(new FakeDrive()); var http = new HttpClient(fake); var store = new PulpitStore(Path.Combine(tmp, "P"));
        var ct = new CancellationTokenSource(60000).Token; var keys = new GoogleLogin.Keys("1", "s"); GoogleLogin.Saved? kept = null; string opened = "", landed = "", page = ""; int code = 0;
        string Dir() { var d = Path.Combine(store.Root, "Zdjęcia Google"); return Directory.Exists(d) ? d : store.NewFolder(store.Root, "Zdjęcia Google"); }
        PulpitPhotos Make(GoogleLogin.Saved? saved) { var login = new GoogleLogin(http, saved, scope: PhotosApi.Scope); return new PulpitPhotos(store, login, new PhotosApi(http, login) { RetryDelay = TimeSpan.Zero, Stall = TimeSpan.FromSeconds(5) }); }
        // przeglądarkę udaje zapytanie na adres zwrotny, bez podążania za przekierowaniem
        Task browse = Task.CompletedTask;
        void Browser(string url)
        {
            opened = url; if (!url.StartsWith("https://accounts.google.com/")) return;
            var q = url.Split('?')[1].Split('&').Select(p => p.Split('=')).ToDictionary(p => p[0], p => Uri.UnescapeDataString(p[1])); Check(q["scope"].StartsWith(PhotosApi.Scope + " ") && !q["scope"].Contains("drive") && !q.ContainsKey("include_granted_scopes") && q["login_hint"] == "jan@example.com", "osobna zgoda tylko na Zdjęcia");
            browse = Task.Run(async () => { using var web = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }); var resp = await web.GetAsync(q["redirect_uri"] + "?state=" + Uri.EscapeDataString(q["state"]) + "&code=x"); code = (int)resp.StatusCode; landed = resp.Headers.Location?.AbsoluteUri ?? ""; page = await resp.Content.ReadAsStringAsync(); });
        }
        Task<PhotoSession> Start(PulpitPhotos p) => p.StartAsync(() => Task.FromResult(keys), Browser, new("Gotowe", "Nieudane"), "jan@example.com", s => kept = s, null, ct);
        void Pick(string id, string name, string mime, int size, string status = "") => fake.Picked.Add(new() { Id = id, Name = name, Mime = mime, Data = Enumerable.Range(0, size).Select(i => (byte)(i + id.GetHashCode())).ToArray(), Status = status });
        string[] Names() => Directory.GetFiles(Dir()).Select(f => Path.GetFileName(f)!).Order(StringComparer.Ordinal).ToArray();
        int Temp() => Directory.GetFiles(Path.Combine(store.Root, ".kosz")).Length;

        // usługa wyłączona w projekcie Google: zgoda zostaje, a przeglądarka pokazuje, że się nie udało
        fake.Off = true; try { await Start(Make(null)); Check(false, "usługa wyłączona"); } catch (GoogleOffException) { n++; } await browse; Check(kept?.Refresh == "rz" && code == 200 && page.Contains("Nieudane") && landed == "", "zgoda zapisana mimo wyłączonej usługi"); fake.Off = false; kept = null;
        fake.NoScope = true; try { await Start(Make(null)); Check(false, "odznaczona zgoda"); } catch (DriveSignedOutException e) { Check(e.Message == "scope" && kept == null, "odznaczona zgoda"); } await browse; fake.NoScope = false;

        // pierwszy raz: po zgodzie ta sama karta przechodzi do wyboru zdjęć
        var photos = Make(null); var s = await Start(photos); await browse; Check(code == 302 && landed == "https://photos.google.com/picker/s1" && kept!.Email == "jan@example.com" && s.Id == "s1" && !s.Ready, "przejście prosto do Zdjęć");
        Pick("a", "IMG_1.JPG", "image/jpeg", 100_000); Pick("b", "wakacje.HEIC", "image/heic", 2000); Pick("c", "MOV_1.mov", "video/mp4", 200_000, "READY"); Pick("d", "świeży.mp4", "video/mp4", 10, "PROCESSING"); Pick("e", "zly.exe", "image/jpeg", 50); Pick("f", "IMG_1.JPG", "image/jpeg", 77); Pick("g", "../../wyjscie.jpg", "image/jpeg", 60); Pick("h", "", "image/png", 61);
        fake.Offline = 3; fake.Fail = 2; fake.Picked[0].Cut = 1; var steps = new List<PulpitPhotos.Progress>();
        var r = await photos.FinishAsync(s, Dir, new Say(steps.Add), ct);
        Check(r is { Copied: 7, Already: 0, Failed: 0, Processing: 1 }, "kopiowanie: " + r); var want = new[] { "IMG_1 (2).JPG", "IMG_1.JPG", "MOV_1.mp4", "foto.png", "wakacje.HEIC", "zly.exe.jpg", ".._.._wyjscie.jpg" };
        Check(Names().Select(x => x.TrimStart('_')).Order().SequenceEqual(want.Select(x => x.TrimStart('_')).Order()), "nazwy: " + string.Join(", ", Names()));
        Check(new FileInfo(Path.Combine(Dir(), "IMG_1.JPG")).Length == 100_000 && new FileInfo(Path.Combine(Dir(), "MOV_1.mp4")).Length == 200_000 && Temp() == 0 && fake.Deleted == 1, "całe pliki mimo zerwanego połączenia, porządek po sobie");
        Check(steps[0].Step == PulpitPhotos.Step.Choosing && steps[^1] is { Done: 8, Total: 8 }, "postęp");

        // drugi raz: bez pytania o zgodę i bez powtórzonych plików
        int before = fake.SignIns; photos = Make(kept); s = await Start(photos); Check(opened == "https://photos.google.com/picker/s1" && fake.SignIns == before, "kolejny raz bez logowania");
        r = await photos.FinishAsync(s, Dir, null, ct); Check(r is { Copied: 0, Already: 7 } && Names().Length == 7, "te same zdjęcia nie kopiują się drugi raz: " + r);

        // błąd jednego pliku nie zatrzymuje reszty, a trzy z rzędu tak; wybór zostaje do ponowienia
        fake.Picked.Clear(); int gone = fake.Deleted; for (int i = 0; i < 6; i++) Pick("k" + i, $"k{i}.jpg", "image/jpeg", 10 + i); fake.Picked[1].Code = 404;
        s = await Start(photos); r = await photos.FinishAsync(s, Dir, null, ct); Check(r is { Copied: 5, Failed: 1, Problem: HttpRequestException } && fake.Deleted == gone, "jeden nieudany: " + r);
        fake.Picked[1].Code = 0; r = await photos.FinishAsync(s with { Ready = true }, Dir, null, ct); Check(r is { Copied: 1, Already: 5, Failed: 0 } && fake.Deleted == gone + 1, "ponowienie: " + r);
        foreach (var p in fake.Picked) { p.Code = 404; p.Name = "x" + p.Name; } int down = fake.Downloads; r = await photos.FinishAsync(s with { Ready = true }, Dir, null, ct); Check(r is { Copied: 0, Failed: 6 } && fake.Downloads == down + 3, "trzy błędy z rzędu kończą próbę: " + r);
        fake.Picked.RemoveRange(1, 5); fake.Picked[0].Code = 0; fake.Picked[0].Mime = "text/html"; r = await photos.FinishAsync(s with { Ready = true }, Dir, null, ct); Check(r is { Copied: 0, Failed: 1 }, "strona z błędem zamiast zdjęcia"); fake.Picked[0].Mime = "image/jpeg";
        r = await photos.FinishAsync(s with { Ready = true }, () => throw new IOException("brak miejsca"), null, ct); Check(r is { Failed: 1, Problem: IOException }, "kłopot z dyskiem");
        fake.Picked.Clear(); r = await photos.FinishAsync(s with { Ready = true }, Dir, null, ct); Check(r is { Copied: 0, Failed: 0, Already: 0 }, "nic nie wybrano");

        // koniec czasu, przerwanie, cofnięta zgoda i obcy adres
        fake.Gone = true; try { await photos.FinishAsync(s with { Ready = false }, Dir, null, ct); Check(false, "wybór wygasł"); } catch (TimeoutException) { n++; } fake.Gone = false;
        try { await photos.FinishAsync(s with { Ready = false, Until = DateTime.UtcNow.AddSeconds(-1) }, Dir, null, ct); Check(false, "termin"); } catch (TimeoutException) { n++; }
        fake.After = 1000; using (var stop = new CancellationTokenSource(300)) try { await photos.FinishAsync(s, Dir, null, stop.Token); Check(false, "przerwanie"); } catch (OperationCanceledException) { n++; } fake.After = 0;
        fake.Drive.Revoked = true; before = fake.SignIns; s = await Start(Make(kept)); Check(fake.SignIns == before + 1 && s.Id == "s1", "cofnięta zgoda: prosi jeszcze raz");
        fake.Evil = "https://photos.google.com.zly.pl/x"; opened = ""; try { await Start(Make(kept)); Check(false, "obcy adres"); } catch (HttpRequestException) { Check(opened == "", "obcy adres nie otwiera się w przeglądarce"); } fake.Evil = null;
        var api = new PhotosApi(http, new GoogleLogin(http, kept, scope: PhotosApi.Scope)) { RetryDelay = TimeSpan.Zero }; down = fake.Downloads;
        foreach (var bad in new[] { "http://lh3.googleusercontent.com/a", "https://zly.pl/a", "https://xgoogleusercontent.com/a" }) try { await api.DownloadAsync(new("a", "a.jpg", "image/jpeg", bad, false, ""), Stream.Null, ct); Check(false, bad); } catch (HttpRequestException) { n++; }
        Check(fake.Downloads == down, "token nie trafia na obce serwery"); await browse;
        Directory.Delete(tmp, true); return n;
    }

    private sealed record Say(Action<PulpitPhotos.Progress> Run) : IProgress<PulpitPhotos.Progress> { public void Report(PulpitPhotos.Progress p) => Run(p); }
}
