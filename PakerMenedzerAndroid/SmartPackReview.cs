using Paker.Intelligence;

namespace PakerMenedzer.Droid;

// The file is untrusted. Only the SDK may turn it into IDs. Titles, capabilities,
// release availability and hardware fit are supplied by the Android host.
internal static class SmartPackReview
{
    internal static string[] Read(Stream source) =>
        SmartWorkspace.DecodePack(SmartWorkspace.ReadPack(source));

    internal static SmartApp[] Resolve(IEnumerable<string> ids, IEnumerable<SmartApp> catalog,
        IReadOnlySet<string> checkedAssets, IEnumerable<string> hidden, IEnumerable<string> profiles,
        Func<SmartApp, SmartFit> hardware)
    {
        // Android SmartApps are deliberately not installable. A positive asset check
        // is used only for review here. Do not treat an untested release as ready.
        var candidates = SmartFeedback.Filter(catalog, hidden)
            .Where(a => !a.Installed && checkedAssets.Contains(a.Id));
        var selected = SmartWorkspace.ProfileIds(profiles);
        if (selected.Length > 0) candidates = SmartWorkspace.PersonalCatalog(candidates, selected);
        return SmartWorkspace.ResolvePack(ids, candidates.Select(a => a with { Ready = true }))
            .Where(a => hardware(a) != SmartFit.Mismatch)
            .Select(a => a with { Ready = false }).ToArray();
    }
}
