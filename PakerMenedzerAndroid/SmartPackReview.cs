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

// A time limit stops the UI waiting, but an Android provider may still be reading.
// Keep a single slot until the underlying stream has actually closed.
internal sealed class SmartPackReader
{
    private int _reading;
    internal bool IsBusy => Volatile.Read(ref _reading) != 0;

    internal Task<string[]> ReadAsync(Func<Stream> open)
    {
        if (Interlocked.CompareExchange(ref _reading, 1, 0) != 0)
            throw new InvalidDataException("A provider read is already in progress.");
        return Task.Run(() =>
        {
            try
            {
                using var stream = open();
                return SmartPackReview.Read(stream);
            }
            finally { Interlocked.Exchange(ref _reading, 0); }
        });
    }
}
