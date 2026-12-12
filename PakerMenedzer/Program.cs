namespace PakerMenedzer;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        // jedna kopia programu naraz
        using var mutex = new Mutex(true, @"Local\PakerMenedzer", out var first);
        if (!first) return;
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm(afterSelfUpdate: args.Contains("--updated")));
    }
}
