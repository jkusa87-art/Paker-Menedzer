using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Provider;
using AndroidX.Core.Content;

namespace PakerMenedzer.Droid;

/// <summary>Opt-in Android file association guidance; never changes preferred activities.</summary>
internal static class FileDefaults
{
    private const string SampleDirectory = "default_samples";
    internal sealed record Sample(string Format, string Name, string Mime, Func<byte[]> Bytes);
    private static readonly Sample Pdf = new("PDF", "Paker-example.pdf", "application/pdf", SamplePdf.Bytes);
    private static readonly Sample Zip = new("ZIP", "Paker-example.zip", "application/zip", SampleArchive.Zip);
    private static readonly Sample Rar = new("RAR", "Paker-example.rar", "application/vnd.rar", SampleArchive.Rar);

    // Closed allowlist, independent of remotely supplied catalog MIME fields.
    private static Sample[] ReviewedSamples(AppEntry app) =>
        (app.Id, app.ReleaseRepo, app.Android?.Package) switch
        {
            ("pdf-reader", "jkusa87-art/PDF-Reader-by-Paker", "io.github.jkusa87art.pakerreader") => new[] { Pdf },
            ("pdf-editor", "jkusa87-art/PDF-Editor-by-Paker", "io.github.jkusa87art.pakereditor") => new[] { Pdf },
            ("paker", "jkusa87-art/Paker", "io.github.jkusa87art.paker") => new[] { Zip, Rar },
            _ => Array.Empty<Sample>()
        };

    internal static bool IsReviewed(AppEntry app) => ReviewedSamples(app).Length != 0;

    private static Java.IO.File SampleFile(Context context, Sample sample) =>
        new Java.IO.File(new Java.IO.File(context.CacheDir!, SampleDirectory), sample.Name);

    private static Intent ViewIntent(Context context, Sample sample)
    {
        var uri = FileProvider.GetUriForFile(context, context.PackageName + ".files", SampleFile(context, sample));
        var i = new Intent(Intent.ActionView);
        i.SetDataAndType(uri, sample.Mime);
        i.AddCategory(Intent.CategoryDefault);
        i.AddFlags(ActivityFlags.GrantReadUriPermission);
        return i;
    }

    // Check an exact package, not the current default. A filter match is NOT proof
    // that it is the user's preferred handler or that it can open every file of that format.
    internal static Sample[] AvailableSamples(Context context, AppEntry app) =>
        ReviewedSamples(app).Where(sample => Matches(context, app, sample)).ToArray();

    internal static bool IsAvailable(Context context, AppEntry app) =>
        AvailableSamples(context, app).Length > 0;

    private static bool Matches(Context context, AppEntry app, Sample sample)
    {
        try
        {
            using var probe = ViewIntent(context, sample);
            probe.SetPackage(app.Android!.Package);
#pragma warning disable CA1422
            return context.PackageManager!.QueryIntentActivities(probe, PackageInfoFlags.MatchDefaultOnly)
                .Any(r => r.ActivityInfo?.PackageName == app.Android.Package && r.ActivityInfo.Exported && r.ActivityInfo.Enabled);
#pragma warning restore CA1422
        }
        catch { return false; }
    }

    internal static bool OpenSample(Activity activity, AppEntry app, Sample sample)
    {
        if (!AvailableSamples(activity, app).Contains(sample)) return false;
        try
        {
            var file = SampleFile(activity, sample);
            Directory.CreateDirectory(file.Parent!);
            // Fixed, harmless synthetic fixture, no private document or network read.
            // Keep it in the cache while the receiving activity is reading it.
            var path = file.AbsolutePath!;
            var temp = path + ".tmp";
            try
            {
                File.WriteAllBytes(temp, sample.Bytes());
                File.Move(temp, path, overwrite: true);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
            using var intent = ViewIntent(activity, sample);
            // Do not specify a package, call CreateChooser, or grant write access.
            // Only Android decides whether to use its resolver or an existing default.
            activity.StartActivity(intent);
            return true; // launched, not "default set"
        }
        catch { return false; }
    }

    internal static bool OpenSettings(Activity activity)
    {
        // PDF and archive associations are not RoleManager roles. The default apps screen may not list them.
        // Open the app list instead, where the user can inspect the existing handler.
        try { activity.StartActivity(new Intent(Settings.ActionApplicationSettings)); return true; }
        catch (ActivityNotFoundException) { }
        catch (Java.Lang.SecurityException) { }
        try { activity.StartActivity(new Intent(Settings.ActionSettings)); return true; }
        catch { return false; }
    }
}
