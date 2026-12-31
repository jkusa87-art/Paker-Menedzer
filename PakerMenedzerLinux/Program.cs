using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

[assembly: System.Runtime.Versioning.SupportedOSPlatform("linux")]
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("testy")]

namespace Paker.Menedzer.Linux;

internal static class Program
{
    public static readonly Version Version = typeof(Program).Assembly.GetName().Version is { } v ? new Version(v.Major, v.Minor, v.Build) : new Version(0, 0, 0);

    [STAThread]
    public static int Main(string[] args)
    {
        L.Init(Store.Get("lang"));
        if (args.Contains("--version")) { Console.WriteLine(Version); return 0; }
        Czuwanie.Formats("CLIPBOARD", "TARGETS", "MULTIPLE", "UTF8_STRING", "text/uri-list", "x-special/gnome-copied-files", "application/x-kde4-urilist", "application/x-kde-cutselection");
        return AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().With(new X11PlatformOptions { WmClass = "paker-menedzer" }).StartWithClassicDesktopLifetime(args);
    }
}

internal sealed class App : Application
{
    public override void Initialize() { Name = "Paker"; 
        // pola, listy i zaznaczenia w pomarańczu Paker zamiast niebieskiego
        var accent = Avalonia.Media.Color.Parse("#f97316"); Styles.Add(new FluentTheme { Palettes = { [ThemeVariant.Light] = new ColorPaletteResources { Accent = accent }, [ThemeVariant.Dark] = new ColorPaletteResources { Accent = accent } } }); ApplyTheme(); }

    public static void ApplyTheme()
    {
        if (Current != null) Current.RequestedThemeVariant = Store.Get("theme") switch { "light" => ThemeVariant.Light, "dark" => ThemeVariant.Dark, _ => ThemeVariant.Default };
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime d) d.MainWindow = new MainWindow();
        base.OnFrameworkInitializationCompleted();
    }
}
