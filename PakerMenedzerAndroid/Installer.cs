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

    /// <summary>Pobiera plik .apk z wydania i otwiera systemowy instalator. Zwraca null, gdy wydanie nie ma pliku .apk;
    /// w przeciwnym razie zadanie, które kończy się dopiero po zakończeniu instalacji (true = zainstalowano),
    /// albo – przy zwykłym otwarciu pliku, gdy instalator sesyjny zawiódł – zadanie już zakończone (false: wynik nieznany).</summary>
    public static async Task<Task<bool>?> DownloadAndInstallAsync(Activity a, string repo, string? asset, string title, string expectedPackage, Action<int, string> progress, CancellationToken ct)
    {
        var apk = await Net.FindApkAsync(repo, asset, ct);
        if (apk == null) return null;

        var dir = new Java.IO.File(a.CacheDir, "update/" + Guid.NewGuid().ToString("N"));
        dir.Mkdirs();
        var file = new Java.IO.File(dir, apk.Name);
        var rep = new Progress<int>(p => progress(p, title));
        try
        {
            await Net.DownloadAsync(apk, file.AbsolutePath, rep, ct);
#pragma warning disable CA1422
            var info = a.PackageManager!.GetPackageArchiveInfo(file.AbsolutePath, 0);
#pragma warning restore CA1422
            if (info?.PackageName != expectedPackage)
                throw new IOException(L.Pick("Pobrano APK innej aplikacji.", "Downloaded APK belongs to another application."));
            ct.ThrowIfCancellationRequested();
        }
        catch { file.Delete(); dir.Delete(); throw; }

        // Instalator sesyjny: Android nie traktuje takiej aplikacji jak pobranej z internetu, wiec nie blokuje jej SMS-ow i polaczen
        // ("ustawienia z ograniczeniami"). Gdy sie nie uda, wracamy do zwyklego otwarcia pliku.
        var done = TrySessionInstall(a, file);
        if (done != null) { file.Delete(); dir.Delete(); return done; }

        var uri = FileProvider.GetUriForFile(a, a.PackageName + ".files", file);
        var install = new Intent(Intent.ActionView);
        install.SetDataAndType(uri, "application/vnd.android.package-archive");
        install.AddFlags(ActivityFlags.GrantReadUriPermission | ActivityFlags.NewTask);
        a.StartActivity(install);
        return Task.FromResult(false);
    }

    /// <summary>Instalacje sesyjne w toku: id sesji → wynik (true = zainstalowano, false = anulowano lub błąd).</summary>
    internal static readonly System.Collections.Concurrent.ConcurrentDictionary<int, TaskCompletionSource<bool>> Pending = new();

    private static Task<bool>? TrySessionInstall(Activity a, Java.IO.File file)
    {
        int id = -1;
        try
        {
            var pi = a.PackageManager!.PackageInstaller;
            var prm = new PackageInstaller.SessionParams(PackageInstallMode.FullInstall);
            id = pi.CreateSession(prm);
            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            Pending[id] = tcs;
            using (var session = pi.OpenSession(id))
            {
                using (var input = File.OpenRead(file.AbsolutePath))
                using (var output = session.OpenWrite("paker", 0, file.Length()))
                {
                    input.CopyTo(output);
                    session.Fsync(output);
                }
                var cb = new Intent(a, typeof(InstallResultReceiver)).SetAction("io.github.jkusa87art.pakermenedzer.INSTALL_RESULT");
                var flags = PendingIntentFlags.UpdateCurrent;
                if (OperatingSystem.IsAndroidVersionAtLeast(31)) flags |= PendingIntentFlags.Mutable;
                var pending = PendingIntent.GetBroadcast(a, id, cb, flags)!;
                session.Commit(pending.IntentSender!);
            }
            return tcs.Task;
        }
        catch
        {
            if (id >= 0)
            {
                Pending.TryRemove(id, out _);
                try { a.PackageManager!.PackageInstaller.AbandonSession(id); } catch { }
            }
            return null;
        }
    }


}

/// <summary>Odbiera wynik instalacji sesyjnej: pokazuje systemowe potwierdzenie albo komunikat o bledzie.</summary>
[BroadcastReceiver(Exported = false)]
public class InstallResultReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context == null || intent == null) return;
        var status = (PackageInstallStatus)intent.GetIntExtra(PackageInstaller.ExtraStatus, -1);
        var session = intent.GetIntExtra(PackageInstaller.ExtraSessionId, -1);
        if (status != PackageInstallStatus.PendingUserAction && Installer.Pending.TryRemove(session, out var tcs))
            tcs.TrySetResult(status == PackageInstallStatus.Success);
        if (status == PackageInstallStatus.PendingUserAction)
        {
#pragma warning disable CA1422
            var confirm = intent.GetParcelableExtra(Intent.ExtraIntent) as Intent;
#pragma warning restore CA1422
            if (confirm != null) { confirm.AddFlags(ActivityFlags.NewTask); context.StartActivity(confirm); }
        }
        else if (status != PackageInstallStatus.Success && status != PackageInstallStatus.FailureAborted)
        {
            var msg = intent.GetStringExtra(PackageInstaller.ExtraStatusMessage) ?? status.ToString();
            var pkg = intent.GetStringExtra(PackageInstaller.ExtraPackageName);
            if ((status == PackageInstallStatus.FailureConflict || status == PackageInstallStatus.FailureIncompatible) && !string.IsNullOrEmpty(pkg))
            {
                // W przypadku konfliktu podpisu/wersji pozostawiamy zainstalowaną aplikację.
                Android.Widget.Toast.MakeText(context, L.Pick("Nie można zaktualizować aplikacji: niezgodna wersja lub podpis. Zainstalowana aplikacja i jej dane pozostają bez zmian.", "Cannot update app: incompatible version or signature. The installed app and its data remain unchanged."), Android.Widget.ToastLength.Long)?.Show();
                // Nie proponujemy automatycznej dezinstalacji przy niezgodnym podpisie: chronimy dane użytkownika.
                return;
            }
            Android.Widget.Toast.MakeText(context, L.Pick("Instalacja nie powiodła się: ", "Installation failed: ") + msg, Android.Widget.ToastLength.Long)?.Show();
        }
    }
}
