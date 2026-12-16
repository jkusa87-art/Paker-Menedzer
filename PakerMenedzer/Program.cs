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
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm(afterSelfUpdate: args.Contains("--updated")));
    }
}
