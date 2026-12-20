using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Paker.Intelligence;

namespace PakerMenedzer.Droid;

public partial class MainActivity
{
    private static bool SmartPl => L.Lang == "pl";
    private static string SText(string pl,string en) => SmartPl?pl:en;
    private AlertDialog.Builder SmartDialog() => new(this,PakerBar.IsDark(this)?Resource.Style.PakerDialogDark:Resource.Style.PakerDialogLight);
    private void ShowSmartScan()
    {
        if (_loading || _cat.Apps.Count==0) return;
        SmartDialog().SetTitle("Paker Smart Scan")!.SetMessage(SText(
            "Czy zezwalasz na lokalną analizę widocznych aplikacji i sprzętu? Android nie udostępnia pełnej listy. Nie odczytujemy plików ani historii użycia; wyniki nie są zapisywane ani wysyłane; profile można zapisać osobno.",
            "Allow local analysis of visible apps and hardware? Android does not expose a complete inventory. Files and usage history are not read; results are not saved or sent; profiles may be saved separately."))!
            .SetNegativeButton(L.S("cancel"),(_,_)=>{})!.SetPositiveButton(L.S("ok"),(_,_)=>SmartProfiles())!.Show();
    }
    private SmartApp[] SmartApps() => _cat.Apps.Where(a=>a.Android!=null).Select(a=>
        new SmartApp(a.Id,a.Title,_installed.GetValueOrDefault(a.Id)!=null,
        false,IsUpdatable(a),a.SmartCapabilities)).ToArray();
    private void SmartProfiles()
    {
        if(_loading) return;
        RefreshInstalled();
        var names=new List<string>();
        try
        {
            using var intent=new Intent(Intent.ActionMain);
            intent.AddCategory(Intent.CategoryLauncher);
            foreach(var info in PackageManager!.QueryIntentActivities(intent,PackageInfoFlags.MatchAll)!)
                if(info.ActivityInfo?.PackageName is string name) names.Add(name);
        } catch { }
        var external=IntelligenceEngine.ExternalCapabilities(names,true);
        var inferred=IntelligenceEngine.Infer(SmartApps(),external).ToHashSet();
        var profiles=IntelligenceEngine.Profiles;
        var selected=profiles.Select(p=>_smartProfiles.Length>0?_smartProfiles.Contains(p.Id):inferred.Contains(p.Id)).ToArray();
        long memory=-1,free=-1;
        try { var info=new ActivityManager.MemoryInfo(); ((ActivityManager)GetSystemService(ActivityService)!).GetMemoryInfo(info); memory=info.TotalMem; } catch { }
        try { free=new StatFs(FilesDir!.AbsolutePath).AvailableBytes; } catch { }
        var hw=new SmartHardware(System.Environment.ProcessorCount,memory,free);
        SmartDialog().SetTitle(IntelligenceEngine.HardwareSummary(hw,SmartPl))!
            .SetMultiChoiceItems(profiles.Select(p=>SmartPl?p.Pl:p.En).ToArray(),selected,(_,e)=>selected[e.Which]=e.IsChecked)!
            .SetNegativeButton(L.S("cancel"),(_,_)=>{})!
            .SetPositiveButton(SText("Rekomendacje","Recommendations"),(_,_)=>ChooseProfileStorage(profiles.Where((p,i)=>selected[i]).Select(p=>p.Id).ToArray(),external))!.Show();
    }
    private void SmartReview(string[] profiles,HashSet<string> external)
    {
        if(_loading || profiles.Length==0) return;
        RefreshInstalled();
        var facts=ReadHardwareFacts();
        var byId=_cat.Apps.ToDictionary(a=>a.Id,StringComparer.Ordinal);
        // Keep installed capabilities, but do not recommend a known incompatible new app.
        var apps=SmartApps().Where(a=>a.Installed || HardwareFit(byId[a.Id],facts)!=SmartFit.Mismatch).ToArray();
        var recs=IntelligenceEngine.Recommend(apps,profiles,external);
        var covered=IntelligenceEngine.Covered(apps,external);
        covered.UnionWith(recs.SelectMany(r=>IntelligenceEngine.Capabilities(r.App)));
        var missing=IntelligenceEngine.Needs(profiles).Where(n=>!covered.Contains(n));
        var recommended=string.Join("\n",recs.Select(r=>r.App.Title+" — "+IntelligenceEngine.ProfileCapabilityLabels(r.App,profiles,SmartPl)+" | "+HardwareLabel(byId[r.App.Id],facts)));
        Info(SText("Dopasowane aplikacje","Recommended apps"),
            (recommended.Length>0?recommended:SText("Brak nowych rekomendacji.","No new recommendations."))+
            "\n\n"+SText("Brak dopasowania: ","No catalog match: ")+string.Join(", ",missing.Select(c=>IntelligenceEngine.Label(c,SmartPl)))+
            "\n"+SText("Przykładowe alternatywy do sprawdzenia: ","External alternatives to research: ")+IntelligenceEngine.Alternatives(missing,true,SmartPl)+
            "\n\n"+SText("Tryb tylko do odczytu. Instalacja APK nie jest dostępna.","Read-only mode. APK installation is unavailable."));
    }
}
