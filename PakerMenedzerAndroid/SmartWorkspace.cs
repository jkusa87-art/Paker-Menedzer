using Android.Content;
using Android.Views;
using Android.Widget;
using Paker.Intelligence;

namespace PakerMenedzer.Droid;

public partial class MainActivity
{
    private const string SmartCategory = "#smart-personal";
    private string[] _smartProfiles=Array.Empty<string>();
    private string _smartQuery="";
    private EditText _smartSearch=null!;

    private string[] ReadSmartProfiles()
    {
        try {
            using var prefs=GetSharedPreferences("smart-profile",FileCreationMode.Private);
            return SmartWorkspace.ProfileIds((prefs?.GetString("profiles","") ?? "").Split(';'));
        } catch { return Array.Empty<string>(); }
    }
    private void ApplySmartProfiles(string[] ids,bool persist)
    {
        _smartProfiles=SmartWorkspace.ProfileIds(ids);
        try {
            using var prefs=GetSharedPreferences("smart-profile",FileCreationMode.Private);
            using var edit=prefs?.Edit();
            if(persist && _smartProfiles.Length>0) edit?.PutString("profiles",string.Join(";",_smartProfiles));
            else edit?.Remove("profiles");
            edit?.Apply();
        } catch { Info("Smart Profile",SText("Nie można zmienić zapisanego profilu.","Could not change saved profiles.")); }
        _smartQuery="";
        if(_smartSearch!=null) _smartSearch.Text="";
        if(_smartProfiles.Length>0) _tab=SmartCategory;
        else if(_tab==SmartCategory) _tab="";
        BuildTabs();Render();
    }
    private void ChooseProfileStorage(string[] ids,HashSet<string> external)
    {
        if(ids.Length==0){ApplySmartProfiles(ids,false);return;}
        SmartDialog().SetTitle("Smart Profile")!.SetMessage(SText("Zapamiętać tylko wybrane profile na tym urządzeniu? Nie zapisujemy listy aplikacji ani danych ze skanu.","Remember only selected profiles on this device? Inventory and scan results are not saved."))!
            .SetPositiveButton(SText("Zapamiętaj","Remember"),(_,_)=>{ApplySmartProfiles(ids,true);SmartReview(ids,external);})!
            .SetNegativeButton(SText("Tylko na teraz","This session only"),(_,_)=>{ApplySmartProfiles(ids,false);SmartReview(ids,external);})!
            .Show();
    }
    private List<Category> DisplayCategories()
    {
        var cats=_cat.Categories.Where(c=>_cat.Apps.Any(a=>a.Category==c.Id)).ToList();
        if(_smartProfiles.Length>0) cats.Insert(0,new Category{Id=SmartCategory,Name=new(){["pl"]="Dla mnie",["en"]="For me"}});
        return cats;
    }
    private List<AppEntry> PersonalApps()
    {
        // Read-only sorting/filtering of native catalogue entries; no installation pathway.
        var ids=SmartWorkspace.PersonalCatalog(SmartFeedback.Filter(SmartApps(),HiddenSuggestions()),_smartProfiles,_smartQuery).Select(a=>a.Id);
        var map=_cat.Apps.ToDictionary(a=>a.Id,StringComparer.Ordinal);
        return ids.Where(map.ContainsKey).Select(id=>map[id]).ToList();
    }
}
