using Android.App;
using Android.Content;
using Android.Content.PM;

namespace PakerMenedzer.Droid;

/// <summary>Read-only package information and explicit launch of installed apps.</summary>
public static class InstalledApps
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

}
