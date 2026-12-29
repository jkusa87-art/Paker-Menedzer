// Testy anonimowego licznika na udawanej sieci: nic nie wychodzi do internetu.
using System.Net;
using Paker;
using PakerMenedzer;

int n = 0;
void Check(bool ok, string what) { n++; if (!ok) { Console.Error.WriteLine("BŁĄD: " + what); Environment.Exit(1); } }

var day = new DateTime(2026, 12, 29, 18, 0, 0, DateTimeKind.Utc);
Check(UserCounter.Periods(day).SequenceEqual(new[] { "2026-T53", "2026-M12" }), "tydzień i miesiąc");
Check(UserCounter.Periods(new DateTime(2027, 1, 2)).SequenceEqual(new[] { "2026-T53", "2027-M01" }), "przełom roku: ten sam tydzień, nowy miesiąc");
Check(UserCounter.Periods(new DateTime(2027, 1, 4))[0] == "2027-T01", "pierwszy tydzień 2027");

Check(!UserCounter.ShouldAsk(null, null, day) && !UserCounter.ShouldAsk(null, "2026-12-29", day), "pierwszego dnia bez pytania");
Check(UserCounter.ShouldAsk(null, "2026-12-28", day) && UserCounter.ShouldAsk("", "2026-12-28", day), "pytanie następnego dnia");
Check(!UserCounter.ShouldAsk("yes", "2026-12-28", day) && !UserCounter.ShouldAsk("no", "2026-12-28", day), "pytanie tylko raz");

var net = new Fake(); var http = new HttpClient(net);
http.DefaultRequestHeaders.UserAgent.ParseAdd("PakerMenedzer/1.2.66");
foreach (var c in new[] { null, "", "no" }) await UserCounter.SendAsync(http, c, "windows", null, day);
Check(net.Seen.Count == 0, "bez zgody żadnego połączenia");

var sent = await UserCounter.SendAsync(http, "yes", "windows", null, day);
Check(net.Seen.Count == 2 && sent == "2026-T53;2026-M12", "po zgodzie dwa pliki");
Check(net.Seen[0].Url == "https://github.com/jkusa87-art/Paker-Menedzer/releases/download/licznik/2026-T53-windows.txt", "adres pliku");
Check(net.Seen.All(s => s.Headers == "User-Agent: PakerMenedzer" && !s.Body), "w żądaniu nie ma wersji ani niczego więcej");
await UserCounter.SendAsync(http, "yes", "windows", sent, day); Check(net.Seen.Count == 2, "drugi raz w tym samym tygodniu nic");
sent = await UserCounter.SendAsync(http, "yes", "windows", sent, new DateTime(2027, 1, 2)); Check(net.Seen.Count == 3 && sent == "2026-T53;2027-M01", "nowy miesiąc liczony raz");

net.Fail = true; Check(await UserCounter.SendAsync(http, "yes", "android", null, day) == "", "bez sieci spróbuje ponownie");
net.Fail = false; net.Code = HttpStatusCode.NotFound; Check(await UserCounter.SendAsync(http, "yes", "android", null, day) == "", "brak pliku nie jest liczony");

foreach (var key in new[] { UserCounter.LabelPl, UserCounter.QuestionPl, "Tak", "Nie" })
    Check(Teksty.More.TryGetValue(key, out var t) && t.Length == Teksty.Codes.Length && t.All(x => x.Length > 0), "tłumaczenia: " + key[..Math.Min(20, key.Length)]);
Console.WriteLine($"OK: {n}");

sealed class Fake : HttpMessageHandler
{
    public readonly List<(string Url, string Headers, bool Body)> Seen = new();
    public bool Fail; public HttpStatusCode Code = HttpStatusCode.OK;
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
    {
        if (Fail) throw new HttpRequestException("brak sieci");
        Seen.Add((r.RequestUri!.ToString(), string.Join("|", r.Headers.Select(h => h.Key + ": " + string.Join(" ", h.Value))), r.Content != null));
        return Task.FromResult(new HttpResponseMessage(Code) { Content = new StringContent("ok") });
    }
}
