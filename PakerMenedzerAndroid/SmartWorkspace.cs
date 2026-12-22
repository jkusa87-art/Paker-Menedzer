using Android.Content;
using Android.Views;
using Android.Widget;
using Paker.Intelligence;

namespace PakerMenedzer.Droid;

public partial class MainActivity
{
    private const string SmartCategory = "#smart-personal";
    private string[] _smartProfiles=Array.Empty<string>();

    private string SmartProfileFile => Path.Combine(NoBackupFilesDir!.AbsolutePath,"smart-profile.txt");
    private void StoreProfiles(string[] ids)
    {
        if(ids.Length==0) { File.Delete(SmartProfileFile); File.Delete(SmartProfileFile+".tmp"); }
        else { File.WriteAllText(SmartProfileFile+".tmp",string.Join(";",ids)); File.Move(SmartProfileFile+".tmp",SmartProfileFile,true); }
    }
    private void RemoveLegacyProfile()
    {
        using var prefs=GetSharedPreferences("smart-profile",FileCreationMode.Private);
        using var edit=prefs?.Edit();
        if(edit!=null && !edit.Remove("profiles")!.Commit()) throw new IOException("Local profile settings could not be cleared.");
    }
    private string[] ReadSmartProfiles()
    {
        try {
            // Migrate only the user's previously saved profile IDs; no scan is run.
            if(File.Exists(SmartProfileFile))
            {
                var info=new FileInfo(SmartProfileFile);
                var ids=info.Length<=4096 ? SmartWorkspace.ProfileIds(File.ReadAllText(SmartProfileFile).Split(';')) : Array.Empty<string>();
                RemoveLegacyProfile();
                return ids;
            }
            using var prefs=GetSharedPreferences("smart-profile",FileCreationMode.Private);
            var previous=SmartWorkspace.ProfileIds((prefs?.GetString("profiles","") ?? "").Split(';'));
            if(previous.Length>0) { StoreProfiles(previous); RemoveLegacyProfile(); }
            return previous;
        } catch { return Array.Empty<string>(); }
    }
    private void ApplySmartProfiles(string[] ids,bool persist)
    {
        _smartProfiles=SmartWorkspace.ProfileIds(ids);
        try {
            // Clear legacy backup-eligible storage before applying the new choice.
            RemoveLegacyProfile();
            StoreProfiles(persist ? _smartProfiles : Array.Empty<string>());
        } catch { Info("Smart Profile",SText("Nie można zmienić zapisanego profilu.","Could not change saved profiles.")); }
        if(_smartProfiles.Length>0) _tab=SmartCategory;
        else if(_tab==SmartCategory) _tab="";
        if(_query.Length>0) _search.Text="";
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
        var cats=_cat.Categories.Where(c=>c.Id!=BetaCategory && _cat.Apps.Any(a=>a.Category==c.Id)).ToList();
        if(_smartProfiles.Length>0) cats.Insert(0,new Category{Id=SmartCategory,Name=new(){["pl"]="Dla mnie",["en"]="For me"}});
        if(_packSelection.Length>0) cats.Insert(0,new Category{Id=PackCategory,Name=new(){["pl"]="Zestaw",["en"]="Pack"}});
        cats.Add(_cat.Categories.FirstOrDefault(c => c.Id == BetaCategory) ?? new Category { Id = BetaCategory, Name = new() { ["pl"] = "Wersje testowe", ["en"] = "Test versions" } });
        return cats;
    }
    private List<AppEntry> PersonalApps()
    {
        // Read-only sorting/filtering of native catalogue entries; no installation pathway.
        var ids=SmartWorkspace.PersonalCatalog(SmartFeedback.Filter(SmartApps(),HiddenSuggestions()),_smartProfiles).Select(a=>a.Id);
        var map=_cat.Apps.ToDictionary(a=>a.Id,StringComparer.Ordinal);
        return ids.Where(map.ContainsKey).Select(id=>map[id]).ToList();
    }
}
