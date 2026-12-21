using Android.App;
using Android.OS;
using Paker.Intelligence;

namespace PakerMenedzer.Droid;
public partial class MainActivity
{
    private SmartHardwareFacts ReadHardwareFacts()
    {
        long memory=-1,free=-1;
        try{var info=new ActivityManager.MemoryInfo();((ActivityManager)GetSystemService(ActivityService)!).GetMemoryInfo(info);memory=info.TotalMem;}catch{}
        try{free=new StatFs(FilesDir!.AbsolutePath).AvailableBytes;}catch{}
        return new(memory,System.Environment.ProcessorCount,System.Runtime.InteropServices.RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant(),free,(int)Build.VERSION.SdkInt,Build.SupportedAbis?.ToArray());
    }
    private SmartReleaseBuild? BuildFor(AppEntry a) => SmartReleaseRequirements.Find(a.ReleaseRepo,_latest.GetValueOrDefault(a.Id).tag,a.Android?.Asset,a.Android?.Package);
    private SmartFit HardwareFit(AppEntry a,SmartHardwareFacts f) => SmartReleaseRequirements.Combine(a.SmartRequirements?.Android,BuildFor(a),f);
    private string HardwareLabel(AppEntry a,SmartHardwareFacts f) => SmartReleaseRequirements.Describe(a.SmartRequirements?.Android,BuildFor(a),f,SmartPl);
    private void ShowSmartDiagnostics()
    {
        if(_loading)return;
        SmartDialog().SetTitle("Smart Hardware / Repair")!.SetMessage(SText("Sprawdzić sprzęt i stan widocznych aplikacji lokalnie? Bez zapisu, przesyłania, instalacji lub usuwania.","Check hardware and visible app status locally? No saving, transmission, installation or removal."))!
            .SetNegativeButton(L.S("cancel"),(_,_)=>{})!.SetPositiveButton(L.S("ok"),(_,_)=>{
                RefreshInstalled();
                var f=ReadHardwareFacts();
                string Size(long bytes)=>bytes<0?SText("nieznane","unknown"):$"{bytes/1073741824d:F1} GiB";
                var lines=new List<string>{
                    SText("Pamięć fizyczna: ","Physical RAM: ")+Size(f.PhysicalMemoryBytes),
                    SText("Procesory logiczne: ","Logical processors: ")+f.LogicalProcessors+" | "+f.Architecture,
                    SText("Wolne miejsce danych aplikacji: ","Free app data storage: ")+Size(f.AppDataFreeBytes),
                    "Android API "+f.AndroidApi+" | "+string.Join(", ",f.AndroidAbis??Array.Empty<string>()),
                    SText("Brak deklarowanych wymagań nie oznacza zgodności.","Missing requirements do not imply compatibility.")};
                foreach(var a in _cat.Apps.Where(a=>a.Android!=null)){
                    string status=_installed.GetValueOrDefault(a.Id)==null?SText("Nie wykryto (widoczność ograniczona)","Not detected (visibility limited)"):
                        IsUpdatable(a)?SText("Dostępna nowsza wersja katalogowa","Newer catalogue version available"):SText("Wykryto aplikację; nie sprawdzano sprawności","Detected; operation not tested");
                    lines.Add(a.Title+" — "+HardwareLabel(a,f)+" | "+status);
                }
                var overlap=SmartDiagnostics.Overlaps(SmartApps());
                lines.Add(SText("Podobne funkcje (nie oznaczają zbędnych aplikacji):","Overlapping capabilities (not evidence of redundancy):"));
                lines.AddRange(overlap.Select(x=>IntelligenceEngine.Label(x.Capability,SmartPl)+": "+string.Join(", ",x.Apps.Select(a=>a.Title))));
                lines.Add(SText("Tryb tylko do odczytu. Nie podejmujemy napraw ani dezinstalacji.","Read-only mode. No repair or removal actions."));
                Info("Smart Hardware / Repair",string.Join("\n\n",lines));
            })!.Show();
    }
}
