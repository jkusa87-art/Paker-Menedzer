using System.Globalization;
using System.Net.Http.Headers;

namespace Paker;

/// <summary>Dobrowolny, anonimowy licznik użytkowników. Po zgodzie Menedżer pobiera raz na tydzień i raz na miesiąc
/// mały plik z wydania „licznik” na GitHubie; liczbą użytkowników jest liczba pobrań tego pliku.
/// W żądaniu nie ma identyfikatora, wersji, nazwy komputera ani listy programów.</summary>
public static class UserCounter
{
    public const string Yes = "yes", No = "no";
    public const string LabelPl = "Anonimowy licznik użytkowników", LabelEn = "Anonymous user counter";
    public const string QuestionPl = "Pomożesz sprawdzić, ile osób używa Menedżera Paker?\n\nZa Twoją zgodą program raz w tygodniu i raz w miesiącu pobierze z GitHuba mały plik licznika. Zobaczymy tylko łączną liczbę pobrań oraz to, czy to Windows, czy Android. Nie wysyłamy nazwy, konta, identyfikatora ani listy programów. GitHub widzi adres IP, tak jak przy sprawdzaniu aktualizacji.\n\nZgodę możesz zmienić w ustawieniach.";
    public const string QuestionEn = "Would you help us see how many people use Paker Manager?\n\nIf you agree, the program will download a small counter file from GitHub once a week and once a month. We will see only the total number of downloads and whether it was Windows or Android. We do not send your name, account, any identifier or your list of programs. GitHub sees the IP address, just as it does when checking for updates.\n\nYou can change this in the settings.";
    private const string Base = "https://github.com/jkusa87-art/Paker-Menedzer/releases/download/licznik/";

    /// <summary>Bieżący tydzień (ISO) i miesiąc, np. 2026-T53 i 2026-M12.</summary>
    public static string[] Periods(DateTime utc) => new[]
    {
        FormattableString.Invariant($"{ISOWeek.GetYear(utc):0000}-T{ISOWeek.GetWeekOfYear(utc):00}"),
        FormattableString.Invariant($"{utc.Year:0000}-M{utc.Month:00}"),
    };

    public static string Url(string period, string platform) => Base + period + "-" + platform + ".txt";

    public static string Day(DateTime utc) => utc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Pytamy raz, najwcześniej dzień po pierwszym uruchomieniu. Bez odpowiedzi nic nie jest wysyłane.</summary>
    public static bool ShouldAsk(string? choice, string? firstDay, DateTime utc) =>
        choice is not (Yes or No) && !string.IsNullOrEmpty(firstDay) && firstDay != Day(utc);

    /// <summary>Pobiera pliki okresów, których jeszcze nie policzono. Zwraca nowy zapis „co już policzono”.</summary>
    public static async Task<string> SendAsync(HttpClient http, string? choice, string platform, string? sent, DateTime utc, CancellationToken ct = default)
    {
        var done = (sent ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries);
        if (choice != Yes) return string.Join(";", done);
        var now = Periods(utc);
        var kept = now.Where(p => done.Contains(p)).ToList();
        foreach (var period in now.Except(kept).ToArray())
        {
            try
            {
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
                limit.CancelAfter(TimeSpan.FromSeconds(20));
                using var request = new HttpRequestMessage(HttpMethod.Get, Url(period, platform));
                request.Headers.UserAgent.Add(new ProductInfoHeaderValue("PakerMenedzer", null)); // zamiast domyślnego, bez numeru wersji
                using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, limit.Token);
                if (response.IsSuccessStatusCode) kept.Add(period);
            }
            catch (Exception e) when (e is HttpRequestException or OperationCanceledException or IOException) { } // spróbuje przy następnym uruchomieniu
        }
        return string.Join(";", kept);
    }
}
