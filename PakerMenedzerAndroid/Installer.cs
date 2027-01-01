using Android.App;
using Paker.Security;
using Android.Content;
using Android.Content.PM;
using Android.Provider;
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
    /// <summary>Program Paker zainstalowany na tym urządzeniu (gry i strony internetowe się nie liczą).</summary>
    public static bool IsHere(Context c, AppEntry a) => a.Android != null && InstalledVersion(c, a.Android.Package) != null;

    public static Version? InstalledVersion(Context c, string package)
    {
        try
        {
#pragma warning disable CA1422, CS0618
            var info = c.PackageManager!.GetPackageInfo(package, 0);
            if (info == null) return new Version(0, 0, 0);
            return Net.InstalledAppVersion(info.VersionName, OperatingSystem.IsAndroidVersionAtLeast(28) ? info.LongVersionCode : info.VersionCode);
#pragma warning restore CA1422, CS0618
        }
        catch { return null; }
    }

    public static long? InstalledVersionCode(Context c, string package)
    {
        try
        {
#pragma warning disable CA1422, CS0618
            var info = c.PackageManager!.GetPackageInfo(package, 0);
            return info == null ? null : OperatingSystem.IsAndroidVersionAtLeast(28) ? info.LongVersionCode : info.VersionCode;
#pragma warning restore CA1422, CS0618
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

    /// <summary>Telewizory często nie mają ekranu zgody dla jednego programu, wtedy otwieramy najbliższy istniejący.</summary>
    public static void OpenInstallPermission(Activity a)
    {
        foreach (var i in new[] { new Intent(Settings.ActionManageUnknownAppSources, Uri.Parse("package:" + a.PackageName)), new Intent(Settings.ActionManageUnknownAppSources), new Intent(Settings.ActionSecuritySettings), new Intent(Settings.ActionSettings) })
            try { a.StartActivity(i); return; } catch (Exception) { /* następny ekran */ }
    }

    /// <summary>Pobiera plik .apk z wydania i otwiera systemowy instalator. Zwraca null, gdy wydanie nie ma pliku .apk;
    /// w przeciwnym razie zadanie, które kończy się dopiero po zakończeniu instalacji (true = zainstalowano),
    /// albo false, gdy system odrzuci instalację lub użytkownik ją anuluje.</summary>
    public static async Task<Task<bool>?> DownloadAndInstallAsync(Activity a, string repo, string? asset, string title, string expectedPackage, Action<int, string> progress, CancellationToken ct, string? expectedTag = null)
    {
        var apk = await Net.FindApkAsync(repo, asset, ct, expectedTag);
        if (apk == null) return null;

        return await InstallVerifiedAssetAsync(a, apk, title, expectedPackage, progress, ct, false);
    }

    public static async Task<Task<bool>?> DownloadSecurityBetaAsync(Activity a, string title, Action<int, string> progress, CancellationToken ct)
    {
        var apk = await Net.SecurityBetaAsync(ct);
        return await InstallVerifiedAssetAsync(a, apk, title, SecurityAndroidBeta.Package, progress, ct, true);
    }

    private static async Task<Task<bool>?> InstallVerifiedAssetAsync(Activity a, ReleaseIntegrity.Asset apk, string title, string expectedPackage, Action<int, string> progress, CancellationToken ct, bool beta)
    {
        var dir = new Java.IO.File(a.CacheDir, "update/" + Guid.NewGuid().ToString("N"));
        dir.Mkdirs();
        var file = new Java.IO.File(dir, apk.Name);
        var rep = new Progress<int>(p => progress(p, title));
        try
        {
            await Net.DownloadAsync(apk, file.AbsolutePath, rep, ct);
            VerifyPackage(a, file.AbsolutePath!, expectedPackage, apk.Tag, beta);
            ct.ThrowIfCancellationRequested();
            // Always use Android's installer with required user interaction. Never retry
            // via a different installation route after a security restriction or failure.
            return (await Task.Run(() => (Result: StartSessionInstall(a, file, expectedPackage, apk.Url.AbsoluteUri, ct), Started: true), ct)).Result;
        }
        finally { file.Delete(); dir.Delete(); }
    }

    private static void VerifyPackage(Context c, string path, string expectedPackage, string tag, bool beta)
    {
        var pm = c.PackageManager!;
        var flags = OperatingSystem.IsAndroidVersionAtLeast(28)
            ? PackageInfoFlags.SigningCertificates : PackageInfoFlags.Signatures;
#pragma warning disable CA1422, CS0618
        var info = pm.GetPackageArchiveInfo(path, flags);
        if (info?.PackageName != expectedPackage)
            throw new IOException(L.Pick("Pobrano APK innej aplikacji.", "Downloaded APK belongs to another application."));
        var releaseVersion = Net.ParseVersion(tag);
        if (!beta && (releaseVersion == null || Net.ParseVersion(info.VersionName) != releaseVersion))
            throw new IOException(L.Pick("Wersja APK nie zgadza się z wydaniem.", "APK version does not match the release."));
        PackageInfo? installed = null;
        try { installed = pm.GetPackageInfo(expectedPackage, flags); }
        catch (PackageManager.NameNotFoundException) { }
        static string[] Signers(PackageInfo p)
        {
            var signatures = OperatingSystem.IsAndroidVersionAtLeast(28)
                ? p.SigningInfo?.GetApkContentsSigners() : p.Signatures;
            return signatures?.Select(sig => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(sig.ToByteArray()!)))
                .OrderBy(x => x, StringComparer.Ordinal).ToArray() ?? Array.Empty<string>();
        }
        var incoming = Signers(info);
        long incomingCode = OperatingSystem.IsAndroidVersionAtLeast(28) ? info.LongVersionCode : info.VersionCode;
        if (beta && !SecurityAndroidBeta.MatchesIdentity(info.PackageName, info.VersionName, incomingCode, incoming))
            throw new IOException(L.Pick("Niezgodna tożsamość podpisanej wersji beta.", "Signed beta identity mismatch."));
        if (incoming.Length == 0)
            throw new IOException(L.Pick("APK nie ma poprawnego podpisu.", "APK has no valid signing certificate."));
        if (installed != null)
        {
            if (!incoming.SequenceEqual(Signers(installed)))
                throw new IOException(L.Pick("Niezgodny podpis aktualizacji. Aplikacja i jej dane pozostają bez zmian.", "Update signing certificate mismatch. The installed app and its data remain unchanged."));
            long currentCode = OperatingSystem.IsAndroidVersionAtLeast(28) ? installed.LongVersionCode : installed.VersionCode;
            long nextCode = OperatingSystem.IsAndroidVersionAtLeast(28) ? info.LongVersionCode : info.VersionCode;
            if (nextCode <= currentCode)
                throw new IOException(L.Pick("APK nie jest nowszą wersją zainstalowanej aplikacji.", "APK is not a newer version of the installed app."));
        }
#pragma warning restore CA1422, CS0618
    }

    /// <summary>Instalacje sesyjne w toku: id sesji → wynik (true = zainstalowano, false = anulowano lub błąd).</summary>
    internal static readonly System.Collections.Concurrent.ConcurrentDictionary<int, TaskCompletionSource<bool>> Pending = new();

    private static Task<bool> StartSessionInstall(Activity a, Java.IO.File file, string expectedPackage, string sourceUrl, CancellationToken ct)
    {
        int id = -1;
        try
        {
            var pi = a.PackageManager!.PackageInstaller;
            var prm = new PackageInstaller.SessionParams(PackageInstallMode.FullInstall);
            prm.SetAppPackageName(expectedPackage);
            prm.SetOriginatingUri(Uri.Parse(sourceUrl));
            // PACKAGE_SOURCE_DOWNLOADED_FILE, API 33+. Report the actual origin to Android.
            if (OperatingSystem.IsAndroidVersionAtLeast(33)) prm.SetPackageSource(4);
            // Program zainstalowany wcześniej przez Menedżera aktualizuje się bez pytania (Android 12+). Podpis i wersja są już sprawdzone,
            // a gdy system mimo to chce zgody (np. pierwsza instalacja), przychodzi PendingUserAction i pokazujemy jego okno.
            if (OperatingSystem.IsAndroidVersionAtLeast(31))
                prm.SetRequireUserAction((int)PackageInstallUserAction.NotRequired);
            ct.ThrowIfCancellationRequested();
            id = pi.CreateSession(prm);
            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            Pending[id] = tcs;
            using (var session = pi.OpenSession(id))
            {
                using (var input = File.OpenRead(file.AbsolutePath))
                using (var output = session.OpenWrite("paker", 0, file.Length()))
                {
                    var buffer = new byte[81920];
                    int n;
                    while ((n = input.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        ct.ThrowIfCancellationRequested();
                        output.Write(buffer, 0, n);
                    }
                    session.Fsync(output);
                }
                var cb = new Intent(a, typeof(InstallResultReceiver)).SetAction("io.github.jkusa87art.pakermenedzer.INSTALL_RESULT");
                var flags = PendingIntentFlags.UpdateCurrent;
                if (OperatingSystem.IsAndroidVersionAtLeast(31)) flags |= PendingIntentFlags.Mutable;
                var pending = PendingIntent.GetBroadcast(a, id, cb, flags)!;
                ct.ThrowIfCancellationRequested();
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
            throw;
        }
    }


}

/// <summary>Odbiera wynik instalacji sesyjnej: pokazuje systemowe potwierdzenie albo komunikat o bledzie.</summary>
[BroadcastReceiver(Exported = false)]
public class InstallResultReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context == null || intent?.Action != "io.github.jkusa87art.pakermenedzer.INSTALL_RESULT") return;
        var status = (PackageInstallStatus)intent.GetIntExtra(PackageInstaller.ExtraStatus, -1);
        var session = intent.GetIntExtra(PackageInstaller.ExtraSessionId, -1);
        if (status != PackageInstallStatus.PendingUserAction && Installer.Pending.TryRemove(session, out var tcs))
            tcs.TrySetResult(status == PackageInstallStatus.Success);
        if (status == PackageInstallStatus.PendingUserAction)
        {
#pragma warning disable CA1422
            var confirm = intent.GetParcelableExtra(Intent.ExtraIntent) as Intent;
#pragma warning restore CA1422
            try
            {
                if (confirm == null) throw new InvalidOperationException("Missing system confirmation.");
                confirm.AddFlags(ActivityFlags.NewTask);
                context.StartActivity(confirm);
            }
            catch
            {
                if (Installer.Pending.TryRemove(session, out var failed)) failed.TrySetResult(false);
                try { context.PackageManager!.PackageInstaller.AbandonSession(session); } catch { }
            }
        }
        else if (status != PackageInstallStatus.Success && status != PackageInstallStatus.FailureAborted)
        {
            var msg = intent.GetStringExtra(PackageInstaller.ExtraStatusMessage) ?? status.ToString();
            if (status == PackageInstallStatus.FailureBlocked)
            {
                Android.Widget.Toast.MakeText(context, L.Pick("Android zablokował instalację. Nie zmieniaj ustawień ochrony; zgłoś problem deweloperowi.", "Android blocked installation. Do not change security settings; report the issue to the developer."), Android.Widget.ToastLength.Long)?.Show();
                return;
            }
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
