using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Provider;
using AndroidX.Core.Content;

namespace PakerMenedzer.Droid;

/// <summary>Opt-in Android PDF association guidance; never changes preferred activities.</summary>
internal static class PdfDefaults
{
    private const string SampleName = "Paker-example.pdf";
    private const string SampleDirectory = "default_samples";
    internal const string Mime = "application/pdf";

    // Closed allowlist, independent of remotely supplied catalog MIME fields.
    internal static bool IsReviewed(AppEntry app) =>
        (app.Id, app.ReleaseRepo, app.Android?.Package) is
        ("pdf-reader", "jkusa87-art/PDF-Reader-by-Paker", "io.github.jkusa87art.pakerreader") or
        ("pdf-editor", "jkusa87-art/PDF-Editor-by-Paker", "io.github.jkusa87art.pakereditor");

    private static Java.IO.File SampleFile(Context context) =>
        new Java.IO.File(new Java.IO.File(context.CacheDir!, SampleDirectory), SampleName);

    private static Intent ViewIntent(Context context)
    {
        var uri = FileProvider.GetUriForFile(context, context.PackageName + ".files", SampleFile(context));
        var i = new Intent(Intent.ActionView);
        i.SetDataAndType(uri, Mime);
        i.AddCategory(Intent.CategoryDefault);
        i.AddFlags(ActivityFlags.GrantReadUriPermission);
        return i;
    }

    // Check an exact package, not the current default. A filter match is NOT proof
    // that it is the user's preferred handler or that it can render every PDF.
    internal static bool IsAvailable(Context context, AppEntry app)
    {
        if (!IsReviewed(app)) return false;
        try
        {
            using var probe = ViewIntent(context);
            probe.SetPackage(app.Android!.Package);
#pragma warning disable CA1422
            return context.PackageManager!.QueryIntentActivities(probe, PackageInfoFlags.MatchDefaultOnly)
                .Any(r => r.ActivityInfo?.PackageName == app.Android.Package && r.ActivityInfo.Exported && r.ActivityInfo.Enabled);
#pragma warning restore CA1422
        }
        catch { return false; }
    }

    internal static bool OpenSample(Activity activity, AppEntry app)
    {
        if (!IsAvailable(activity, app)) return false;
        try
        {
            var file = SampleFile(activity);
            Directory.CreateDirectory(file.Parent!);
            // Fixed, harmless synthetic fixture, no private document or network read.
            // Keep it in the cache while the receiving activity is reading it.
            var path = file.AbsolutePath!;
            var temp = path + ".tmp";
            try
            {
                File.WriteAllBytes(temp, SamplePdf.Bytes());
                File.Move(temp, path, overwrite: true);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
            using var intent = ViewIntent(activity);
            // Do not specify a package, call CreateChooser, or grant write access.
            // Only Android decides whether to use its resolver or an existing default.
            activity.StartActivity(intent);
            return true; // launched, not "default set"
        }
        catch { return false; }
    }

    internal static bool OpenSettings(Activity activity)
    {
        // PDF is not a RoleManager role. The default apps screen might not list PDFs.
        // Open the app list instead, where the user can inspect the existing handler.
        try { activity.StartActivity(new Intent(Settings.ActionApplicationSettings)); return true; }
        catch (ActivityNotFoundException) { }
        catch (Java.Lang.SecurityException) { }
        try { activity.StartActivity(new Intent(Settings.ActionSettings)); return true; }
        catch { return false; }
    }
}
