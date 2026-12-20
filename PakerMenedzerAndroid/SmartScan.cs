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
        if (_busy || _loading || _cat.Apps.Count==0) return;
        SmartDialog().SetTitle("Paker Smart Scan")!.SetMessage(SText(
            "Czy zezwalasz na lokalną analizę widocznych aplikacji i sprzętu? Android nie udostępnia pełnej listy. Nie odczytujemy plików ani historii użycia; wyniki nie są zapisywane ani wysyłane.",
            "Allow local analysis of visible apps and hardware? Android does not expose a complete inventory. Files and usage history are not read; results are not saved or sent."))!
            .SetNegativeButton(L.S("cancel"),(_,_)=>{})!.SetPositiveButton(L.S("ok"),(_,_)=>SmartProfiles())!.Show();
    }
    private SmartApp[] SmartApps() => _cat.Apps.Where(a=>a.Android!=null).Select(a=>
        new SmartApp(a.Id,a.Title,_installed.GetValueOrDefault(a.Id)!=null,
        _latest.TryGetValue(a.Id,out var v) && v.tag!=null && v.v!=null && !_building.Contains(a.Id),IsUpdatable(a),a.SmartCapabilities)).ToArray();
    private void SmartProfiles()
    {
        if(_busy || _loading) return;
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
        var selected=profiles.Select(p=>inferred.Contains(p.Id)).ToArray();
        long memory=-1,free=-1;
        try { var info=new ActivityManager.MemoryInfo(); ((ActivityManager)GetSystemService(ActivityService)!).GetMemoryInfo(info); memory=info.TotalMem; } catch { }
        try { free=new StatFs(FilesDir!.AbsolutePath).AvailableBytes; } catch { }
        var hw=new SmartHardware(System.Environment.ProcessorCount,memory,free);
        SmartDialog().SetTitle(IntelligenceEngine.HardwareSummary(hw,SmartPl))!
            .SetMultiChoiceItems(profiles.Select(p=>SmartPl?p.Pl:p.En).ToArray(),selected,(_,e)=>selected[e.Which]=e.IsChecked)!
            .SetNegativeButton(L.S("cancel"),(_,_)=>{})!
            .SetPositiveButton(SText("Rekomendacje","Recommendations"),(_,_)=>SmartReview(profiles.Where((p,i)=>selected[i]).Select(p=>p.Id).ToArray(),external))!.Show();
    }
    private void SmartReview(string[] profiles,HashSet<string> external)
    {
        if(_busy || _loading || profiles.Length==0) return;
        RefreshInstalled();
        var apps=SmartApps();
        var ready=IntelligenceEngine.Recommend(apps,profiles,external).Where(r=>r.Installable).ToArray();
        var missing=IntelligenceEngine.Unfilled(apps,profiles,external);
        var selected=new bool[ready.Length];
        // Scrollable native multi-choice list; missing capabilities are a separate explanatory dialog.
        var subtitle=SText("Brak dostępnego instalatora lub dopasowania: ","No available installer or match: ")+string.Join(", ",missing.Select(c=>IntelligenceEngine.Label(c,SmartPl)));
        var title=SText("Wybierz aplikacje do instalacji","Select apps to install");
        if(ready.Length==0){ Info(title,subtitle+"\n"+SText("Brak nowych aplikacji do zainstalowania.","No new apps to install."));return; }
        SmartDialog().SetTitle(title)!
            .SetMultiChoiceItems(ready.Select(r=>r.App.Title+" — "+IntelligenceEngine.Label(r.Capability,SmartPl)).ToArray(),selected,(_,e)=>selected[e.Which]=e.IsChecked)!
            .SetNegativeButton(L.S("cancel"),(_,_)=>{})!
            .SetPositiveButton(SText("Dalej","Continue"),(_,_)=>{
                var ids=ready.Where((r,i)=>selected[i]).Select(r=>r.App.Id).ToHashSet();
                if(ids.Count==0)return;
                SmartDialog().SetTitle("Smart Install")!.SetMessage(subtitle+"\n\n"+SText("Zainstalować: ","Install: ")+string.Join(", ",ready.Where(r=>ids.Contains(r.App.Id)).Select(r=>r.App.Title)))!
                    .SetNegativeButton(L.S("cancel"),(_,_)=>{})!.SetPositiveButton(L.S("install"),(_,_)=>_ = SmartInstallAsync(ids))!.Show();
            })!.Show();
    }
    private async Task SmartInstallAsync(HashSet<string> ids)
    {
        if(_busy || _loading)return;
        RefreshInstalled();
        var todo=_cat.Apps.Where(a=>ids.Contains(a.Id) && a.Android!=null && _installed.GetValueOrDefault(a.Id)==null && !_building.Contains(a.Id) && _latest.TryGetValue(a.Id,out var v) && v.tag!=null).ToList();
        _busy=true;BuildActions();Render();
        try {
            for(int i=0;i<todo.Count;i++) {
                var a=todo[i];
                if(Installer.InstalledVersion(this,a.Android!.Package)!=null)continue;
                if(!await InstallFromAsync(a.ReleaseRepo,a.Android!.Asset,a.Title,a.Android.Package,L.S("installingN",a.Title,i+1,todo.Count),expectedTag:_latest[a.Id].tag))break;
                RefreshInstalled();Render();
                await Task.Delay(600);
            }
        } finally { _busy=false;RefreshInstalled();BuildActions();Render(); }
    }
}
