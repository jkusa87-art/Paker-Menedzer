using Android.App;
using Android.Widget;
using Paker.Assistant.Catalogue;
using Paker.Core.Assistant;

namespace PakerMenedzer.Droid;
public partial class MainActivity
{
    private void ShowCatalogAssistant()
    {
        SmartDialog().SetTitle("Paker Assistant")!.SetMessage(SText("Udostępnić lokalnemu asystentowi kopię katalogu, wykryte wersje i wybrane profile? Bez wysyłania danych i bez nowego skanowania.", "Share the catalogue snapshot, detected versions and selected profiles with the local assistant? No data transmission or new scan."))!
            .SetNegativeButton(L.S("cancel"), (_,_)=>{})!.SetPositiveButton(L.S("ok"), (_,_)=>CatalogAssistantInput())!.Show();
    }
    private void CatalogAssistantInput()
    {
        bool ready = !_busy && !_loading && _checked && _cat.Apps.Count > 0;
        var entries = ready ? _cat.Apps.Where(a=>a.Android!=null).Select(a=>new CatalogEntry(a.Id,a.Title,_installed.GetValueOrDefault(a.Id)?.ToString(),_latest.GetValueOrDefault(a.Id).v?.ToString(),IsUpdatable(a))).ToArray() : Array.Empty<CatalogEntry>();
        var assistant = new CatalogAssistant(L.Lang,entries,ready,ready?Paker.Intelligence.SmartFeedback.Filter(SmartApps(),HiddenSuggestions()):Array.Empty<Paker.Intelligence.SmartApp>(),_smartProfiles);
        var words = AssistantWords.For(L.Lang);
        var input = new EditText(this) { Hint=words.Command };
        input.SetSingleLine(true);
        input.SetFilters(new Android.Text.IInputFilter[] { new Android.Text.InputFilterLengthFilter(256) });
        PakerKlawiatura.Attach(this, input);
        SmartDialog().SetTitle(words.Title)!.SetMessage(assistant.Help)!.SetView(input)!
            .SetNegativeButton(L.S("cancel"), (_,_)=>{})!.SetPositiveButton(words.Run, (_,_)=>Info(words.Title,assistant.Run(input.Text)))!.Show();
    }
}
