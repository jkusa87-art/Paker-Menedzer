using Android.App;
using Android.Content;
using Paker;

namespace PakerMenedzer.Droid;

public partial class MainActivity
{
    private static bool _counting, _counterAsked;
    private ISharedPreferences CounterPrefs => GetSharedPreferences("counter", FileCreationMode.Private)!;
    private string? CounterChoice
    {
        get => CounterPrefs.GetString("choice", null);
        set => CounterPrefs.Edit()!.PutString("choice", value)!.Apply();
    }

    private async Task CountUserAsync()
    {
        try
        {
            var now = DateTime.UtcNow;
            var first = CounterPrefs.GetString("first", null);
            if (string.IsNullOrEmpty(first)) CounterPrefs.Edit()!.PutString("first", first = UserCounter.Day(now))!.Apply();
            if (UserCounter.ShouldAsk(CounterChoice, first, now)) { AskCounter(); return; }
            await SendCounterAsync();
        }
        catch { } // licznik nigdy nie przeszkadza w pracy programu
    }

    private void AskCounter()
    {
        if (_counterAsked || !_foreground || _busy || IsFinishing || IsDestroyed) return;
        _counterAsked = true;
        // Wstecz albo dotknięcie obok = bez odpowiedzi: nic nie wysyłamy, pytanie wróci przy następnym uruchomieniu
        SmartDialog().SetTitle(L.Pick(UserCounter.LabelPl, UserCounter.LabelEn))!.SetMessage(L.Pick(UserCounter.QuestionPl, UserCounter.QuestionEn))!
            .SetPositiveButton(L.Pick("Tak", "Yes"), (_, _) => SetCounter(true))!
            .SetNegativeButton(L.Pick("Nie", "No"), (_, _) => SetCounter(false))!.Show();
    }

    private void SetCounter(bool on)
    {
        CounterChoice = on ? UserCounter.Yes : UserCounter.No;
        _ = SendCounterAsync();
    }

    private (string, Action) CounterSetting()
    {
        var on = CounterChoice == UserCounter.Yes;
        return ((on ? "☑ " : "☐ ") + L.Pick(UserCounter.LabelPl, UserCounter.LabelEn), () => SetCounter(!on));
    }

    private async Task SendCounterAsync()
    {
        if (_counting || CounterChoice != UserCounter.Yes) return;
        _counting = true;
        try
        {
            var choice = CounterChoice; var before = CounterPrefs.GetString("sent", null);
            // poza wątkiem okna, jak pozostałe połączenia
            var sent = await Task.Run(() => UserCounter.SendAsync(Net.Http, choice, "android", before, DateTime.UtcNow));
            CounterPrefs.Edit()!.PutString("sent", sent)!.Apply();
        }
        catch { }
        finally { _counting = false; }
    }
}
