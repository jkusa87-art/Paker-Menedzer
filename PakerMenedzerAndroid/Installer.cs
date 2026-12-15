using System.Security.Cryptography;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Provider;
using AndroidX.Core.Content;
using Uri = Android.Net.Uri;

namespace PakerMenedzer.Droid;

/// <summary>Instalowanie, uruchamianie i usuwanie aplikacji na Androida (systemowy instalator pakietów).</summary>
public static class Installer
{
    public static string OwnVersionString
    {
        get
        {
            try
            {
                var c = Application.Context;
#pragma warning disable CA1422
                return c.PackageManager!.GetPackageInfo(c.PackageName!, 0)!.VersionName ?? "1.0.0";
#pragma warning restore CA1422
            }
            catch { return "1.0.0"; }
        }
    }

    /// <summary>Zainstalowana wersja pakietu albo null, gdy aplikacji nie ma.</summary>
    public static Version? InstalledVersion(Context c, string package)
    {
        try
        {
#pragma warning disable CA1422
            var name = c.PackageManager!.GetPackageInfo(package, 0)?.VersionName;
#pragma warning restore CA1422
            return Net.ParseVersion(name) ?? new Version(0, 0, 0);
        }
        catch { return null; }
    }

    public static bool Launch(Context c, string package)
    {
        var i = c.PackageManager!.GetLaunchIntentForPackage(package);
        if (i == null) return false;
        i.AddFlags(ActivityFlags.NewTask);
        c.StartActivity(i);
        return true;
    }

    public static void Uninstall(Context c, string package)
    {
        var i = new Intent(Intent.ActionDelete, Uri.Parse("package:" + package));
        i.AddFlags(ActivityFlags.NewTask);
        c.StartActivity(i);
    }

    /// <summary>Czy Menedżer może uruchamiać instalator pobranych plików (Android 8+: pozwolenie dla źródła).</summary>
    public static bool CanInstall(Context c) => c.PackageManager!.CanRequestPackageInstalls();

    public static void OpenInstallPermission(Activity a) =>
        a.StartActivity(new Intent(Settings.ActionManageUnknownAppSources, Uri.Parse("package:" + a.PackageName)));

    /// <summary>Pobiera plik .apk z wydania i otwiera systemowy instalator. Zwraca false, gdy wydanie nie ma pliku .apk.</summary>
    public static async Task<bool> DownloadAndInstallAsync(Activity a, string repo, string? asset, string title, Action<int, string> progress, CancellationToken ct)
    {
        var apk = await Net.FindApkAsync(repo, asset, ct);
        if (apk == null) return false;

        var dir = new Java.IO.File(a.CacheDir, "update");
        dir.Mkdirs();
        foreach (var old in dir.ListFiles() ?? Array.Empty<Java.IO.File>()) old.Delete();
        var file = new Java.IO.File(dir, Sanitize(title) + ".apk");

        var rep = new Progress<int>(p => progress(p, title));
        await Task.Run(() => Net.DownloadAsync(apk.Url, file.AbsolutePath, apk.Size, rep, ct), ct);

        if (apk.Sha256 != null)
        {
            await using var fs = File.OpenRead(file.AbsolutePath);
            if (!Convert.ToHexString(await SHA256.HashDataAsync(fs, ct)).Equals(apk.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                file.Delete();
                throw new IOException("Suma kontrolna się nie zgadza – plik jest uszkodzony.");
            }
        }

        var uri = FileProvider.GetUriForFile(a, a.PackageName + ".files", file);
        var install = new Intent(Intent.ActionView);
        install.SetDataAndType(uri, "application/vnd.android.package-archive");
        install.AddFlags(ActivityFlags.GrantReadUriPermission | ActivityFlags.NewTask);
        a.StartActivity(install);
        return true;
    }

    private static string Sanitize(string s)
    {
        var chars = s.Where(char.IsLetterOrDigit).ToArray();
        return chars.Length == 0 ? "app" : new string(chars);
    }
}
