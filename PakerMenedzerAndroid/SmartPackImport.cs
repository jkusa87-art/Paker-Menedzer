using Android.App;
using Android.Content;
using Android.Views;
using Paker.Intelligence;

namespace PakerMenedzer.Droid;

public partial class MainActivity
{
    private const int PackPicker = 7031;
    private const string PackCategory = "#smart-pack";
    private readonly HashSet<string> _packAssets = new(StringComparer.Ordinal);
    private string[] _packSelection = Array.Empty<string>();
    private string[]? _packPending;
    private static readonly SmartPackReader PackReader = new();
    private bool _packPicking, _packReading;
    private string PackTitle => SText("Zestaw Paker", "Paker pack");

    private void PickPakerPack()
    {
        if (_packPicking || _packReading) return;
        if (PackReader.IsBusy)
        {
            Info(PackTitle, SText("System wciąż odczytuje poprzedni plik. Spróbuj później.",
                "The system is still reading the previous file. Try again later."));
            return;
        }
        if (_busy || _loading || !_checked) { Info(PackTitle, L.S("checking")); return; }
        SmartDialog().SetTitle(PackTitle)!.SetMessage(SText(
            "Wybierz plik .pakerpack.json (do 32 KiB). Porównamy identyfikatory z katalogiem, widocznymi aplikacjami i wymaganiami sprzętowymi. Wybór pozostaje w tej sesji. Bez instalacji i wysyłania zestawu.",
            "Choose a .pakerpack.json file (up to 32 KiB). IDs are checked against the catalogue, visible apps and hardware requirements. Your selection stays in this session. No installation or pack upload."))!
            .SetNegativeButton(L.S("cancel"), (_, _) => { })!
            .SetPositiveButton(SText("Wybierz plik", "Choose file"), (_, _) =>
            {
                if (_packPicking || _packReading || _busy || _loading) return;
                try
                {
                    using var intent = new Intent(Intent.ActionOpenDocument);
                    intent.AddCategory(Intent.CategoryOpenable);
                    intent.SetType("*/*");
                    intent.PutExtra(Intent.ExtraMimeTypes, new[] { "application/json", "text/plain", "application/octet-stream" });
                    intent.PutExtra(Intent.ExtraLocalOnly, true);
                    intent.AddFlags(ActivityFlags.GrantReadUriPermission);
                    _packPicking = true;
                    StartActivityForResult(intent, PackPicker);
                }
                catch
                {
                    _packPicking = false;
                    Info(PackTitle, SText("Nie można wybrać pliku.", "File picker unavailable."));
                }
            })!.Show();
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        if (requestCode != PackPicker || !_packPicking) return;
        _packPicking = false;
        if (resultCode != Result.Ok) return;
        if (data?.Data is not { Scheme: "content" } uri || data.ClipData != null)
        {
            _packPending = Array.Empty<string>();
            PresentPakerPack();
            return;
        }
        _ = ReadPakerPackAsync(uri);
    }

    private async Task ReadPakerPackAsync(Android.Net.Uri uri)
    {
        _packReading = true;
        try
        {
            var resolver = ApplicationContext!.ContentResolver!;
            var read = PackReader.ReadAsync(() => resolver.OpenInputStream(uri) ?? throw new IOException());
            _packPending = await read.WaitAsync(TimeSpan.FromSeconds(15));
        }
        catch { _packPending = Array.Empty<string>(); }
        finally { _packReading = false; }
        PresentPakerPack();
    }

    // Activity results can arrive before OnResume. Never display over a paused activity.
    private void PresentPakerPack()
    {
        if (!_foreground || _packPending == null || IsFinishing || IsDestroyed) return;
        var ids = _packPending;
        _packPending = null;
        if (ids.Length == 0)
        {
            Info(PackTitle, SText("Nie udało się odczytać zestawu. Wybierz poprawny zestaw Paker do 32 KiB.",
                "Could not read pack. Choose a valid Paker pack of up to 32 KiB."));
            return;
        }
        ReviewPakerPack(ids, _smartProfiles.Length > 0);
    }

    private SmartApp[] PackCandidates(string[] ids, bool useProfiles, SmartHardwareFacts facts)
    {
        if (!_checked) return Array.Empty<SmartApp>();
        var byId = _cat.Apps.ToDictionary(a => a.Id, StringComparer.Ordinal);
        return SmartPackReview.Resolve(ids, SmartApps(), _packAssets, HiddenSuggestions(),
            useProfiles ? _smartProfiles : Array.Empty<string>(), a => HardwareFit(byId[a.Id], facts));
    }

    private void ReviewPakerPack(string[] ids, bool useProfiles)
    {
        if (_busy || _loading || !_checked) { Info(PackTitle, L.S("checking")); return; }
        RefreshInstalled();
        var facts = ReadHardwareFacts();
        var candidates = PackCandidates(ids, useProfiles, facts);
        var byId = _cat.Apps.ToDictionary(a => a.Id, StringComparer.Ordinal);
        var selected = new bool[candidates.Length];
        var title = useProfiles ? SText("Zestaw dla mnie", "Pack for me") : PackTitle;
        var review = SmartDialog().SetTitle(title + " · " + candidates.Length + "/" + ids.Length)!
            .SetNegativeButton(L.S("cancel"), (_, _) => { })!;
        if (_smartProfiles.Length > 0)
            review.SetNeutralButton(useProfiles ? SText("Wszystkie", "All") : SText("Dla mnie", "For me"),
                (_, _) => ReviewPakerPack(ids, !useProfiles));
        if (candidates.Length == 0)
        {
            review.SetMessage(SText("Brak pasujących pozycji. Pomijamy aplikacje wykryte, ukryte, niedostępne i niezgodne ze sprzętem.",
                "No matches. Detected, hidden, unavailable and incompatible apps are skipped."))!.Show();
            return;
        }
        review.SetMultiChoiceItems(candidates.Select(a => a.Title + " · " + HardwareLabel(byId[a.Id], facts)).ToArray(),
                selected, (_, e) => selected[e.Which] = e.IsChecked)!
            .SetPositiveButton(SText("Pokaż wybrane", "Show selected"), (_, _) =>
            {
                if (_busy || _loading) return;
                var chosen = candidates.Where((_, i) => selected[i]).Select(a => a.Id).ToArray();
                if (chosen.Length == 0) return;
                RefreshInstalled();
                var current = PackCandidates(chosen, useProfiles, ReadHardwareFacts());
                if (current.Length == 0)
                {
                    Info(PackTitle, SText("Wybrane pozycje nie są już dostępne.", "Selected apps are no longer available."));
                    return;
                }
                _packSelection = current.Select(a => a.Id).ToArray();
                _tab = PackCategory;
                _search.Text = "";
                BuildTabs();
                Render();
                _scroll.ScrollTo(0, 0);
            })!.Show();
    }

    private void RenderPakerPack()
    {
        _list.AddView(Ui.Label(this, SText("Zestaw na tę sesję. Widoczność aplikacji jest ograniczona. Bez instalacji APK.",
            "Session pack. App visibility is limited. No APK installation."), 15, Ui.Muted));
        _list.AddView(Ui.Btn(this, SText("Wyczyść zestaw", "Clear pack"), false, () =>
        {
            _packSelection = Array.Empty<string>();
            _tab = "";
            BuildTabs();
            Render();
        }));
        if (!_checked) { _list.AddView(Ui.Label(this, L.S("checking"), 15, Ui.Muted)); return; }
        var facts = ReadHardwareFacts();
        var candidates = PackCandidates(_packSelection, false, facts);
        if (candidates.Length == 0)
            _list.AddView(Ui.Label(this, SText("Brak dostępnych pozycji.", "No available items."), 15, Ui.Muted));
        var byId = _cat.Apps.ToDictionary(a => a.Id, StringComparer.Ordinal);
        foreach (var app in candidates)
        {
            var entry = byId[app.Id];
            var title = Ui.Label(this, entry.Title, 16, Ui.Ink, true);
            _list.AddView(title, Ui.Lp(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent,
                0, 0, 12, 0, 4, this));
            _list.AddView(Ui.Label(this, entry.Text(entry.Tagline), 14, Ui.Ink));
            _list.AddView(Ui.Label(this, HardwareLabel(entry, facts), 13, Ui.Muted));
        }
    }
}
