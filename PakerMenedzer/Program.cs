using System.Diagnostics;
using System.Globalization;
using Paker.Security;

namespace PakerMenedzer;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        // jedna kopia programu naraz
        // po zmianie języka nowa kopia czeka, aż poprzednia się zamknie
        using var mutex = new Mutex(false, @"Local\PakerMenedzer");
        bool first;
        try { first = mutex.WaitOne(args.Contains("--restart") ? 15000 : 0); }
        catch (AbandonedMutexException) { first = true; }
        if (!first) return;
        try
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            ApplicationConfiguration.Initialize();
            DarkWindow.Start(MainForm.Dark);
            Application.Run(new MainForm(afterSelfUpdate: args.Contains("--updated"), startOnPulpit: args.Contains("--pulpit")));
        }
        catch (Exception error)
        {
            // Do not continue a corrupted UI session, or persist/send exception contents.
            Environment.ExitCode = 1;
            try { OfferCrashReport(error); } catch { /* Best effort only; exit regardless. */ }
        }

    }
    private static void OfferCrashReport(Exception error)
    {
        string lang = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        try { lang = L.Lang; } catch { }
        bool pl = lang == "pl";
        var version = typeof(Program).Assembly.GetName().Version;
        string summary = CrashSummary.Build(version, error);
        string title = pl ? "Menedżer Paker — błąd" : "Paker Manager — error";
        string text = pl
            ? "Aplikacja zostanie zamknięta. Czy skopiować poniższy raport do schowka i otworzyć centrum zgłoszeń? Samodzielnie wkleisz raport i zdecydujesz o wysłaniu."
            : "The application will close. Copy the summary below to the clipboard and open the feedback center? You can paste it and decide whether to send it.";
        if (MessageBox.Show(text + "\n\n" + summary, title, MessageBoxButtons.YesNo,
            MessageBoxIcon.Error, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        try { Clipboard.SetText(summary); }
        catch { MessageBox.Show(pl ? "Nie udało się skopiować raportu." : "Could not copy the report.", title); return; }
        try
        {
            Process.Start(new ProcessStartInfo(FeedbackLink.Build("paker-menedzer", version?.ToString(), "Windows", lang)) { UseShellExecute = true });
        }
        catch { MessageBox.Show(pl ? "Raport jest w schowku. Nie można otworzyć przeglądarki." : "Report copied. Could not open the browser.", title); }
    }
}
