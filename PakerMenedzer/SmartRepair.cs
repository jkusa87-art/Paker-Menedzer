using Paker.Intelligence;
using Paker.Security;

namespace PakerMenedzer;
public sealed partial class MainForm
{
    // Attributes only; never execute or open the registered file. Reject network,
    // device, ADS and reparse-point paths. Access and I/O errors stay unknown.
    private static bool? ProbeRegisteredExe(Row r,Installed? inst)
    {
        try
        {
            string? path=inst?.ExePath;
            if(string.IsNullOrWhiteSpace(path) || !ReleaseIntegrity.IsExeName(r.App.Exe) || path.Length<3 ||
                !StarszeNet.IsAsciiLetter(path[0]) || path[1]!=':' || path[2]!='\\' || path[3..].Contains(':') ||
                path.Contains('/') || !Path.IsPathFullyQualified(path))return null;
            var pieces=path[3..].TrimEnd('\\').Split('\\',StringSplitOptions.RemoveEmptyEntries);
            bool UnsafePart(string p){
                string stem=p.Split('.')[0].ToUpperInvariant();
                return p=="." || p==".." || p.EndsWith('.') || p.EndsWith(' ') ||
                    p.Any(c=>char.IsControl(c) || "<>\"|?*".Contains(c)) ||
                    stem is "CON" or "PRN" or "AUX" or "NUL" ||
                    (stem.Length==4 && (stem.StartsWith("COM") || stem.StartsWith("LPT")) && stem[3]>='1' && stem[3]<='9');
            }
            if(pieces.Length==0 || pieces.Any(UnsafePart))return null;
            string full=Path.GetFullPath(path);
            if(new DriveInfo(full[..3]).DriveType!=DriveType.Fixed)return null;
            if(full.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)){
                if(!string.Equals(Path.GetFileName(full),r.App.Exe,StringComparison.OrdinalIgnoreCase))return null;
            }else full=Path.Combine(full,r.App.Exe);
            string current=full[..3];
            var parts=full[3..].Split('\\',StringSplitOptions.RemoveEmptyEntries);
            for(int i=0;i<parts.Length;i++){
                current=Path.Combine(current,parts[i]);
                var flags=File.GetAttributes(current);
                if((flags & FileAttributes.ReparsePoint)!=0)return null;
                if(i==parts.Length-1)return (flags & FileAttributes.Directory)==0?true:null;
                if((flags & FileAttributes.Directory)==0)return null;
            }
        }
        catch(FileNotFoundException){return false;}
        catch(DirectoryNotFoundException){return false;}
        catch{return null;}
        return null;
    }
    private static SmartRepairDecision RepairDecision(Row r,Installed? inst,SmartHardwareFacts facts)
    {
        bool ready=!r.App.NoInstall && !r.App.Portable && ReleaseIntegrity.IsRepo(r.App.Repo) && ReleaseIntegrity.IsId(r.App.UninstallKey)
            && ReleaseIntegrity.IsTag(r.Tag) && ReleaseIntegrity.IsAssetTemplate(r.App.Asset,".exe") && !r.Building;
        return SmartRepair.Decide(inst?.Version,r.Latest,ProbeRegisteredExe(r,inst),ready,
            r.BadRelease || (r.Tag!=null && Registry2.BadTag(r.App.Id)==r.Tag),HardwareFit(r,facts),facts.AppDataFreeBytes);
    }
    private static string RepairReason(SmartRepairDecision plan)=>plan.Reason switch{
        "update"=>SText("Dostępna aktualizacja","Update available"),
        "missing-exe"=>SText("Brak zarejestrowanego EXE – ponowna instalacja","Registered EXE missing – reinstall"),
        "downgrade"=>SText("Zainstalowana nowsza wersja – bez cofania","Installed version newer – no downgrade"),
        "bad-release"=>SText("Wydanie oznaczone jako nieudane","Release marked as failed"),
        "release-unavailable"=>SText("Brak gotowego wydania","Release unavailable"),
        "hardware-mismatch"=>SText("Znana niezgodność sprzętu","Known hardware mismatch"),
        "storage-low"=>SText("Za mało miejsca","Low storage"),
        "storage-unknown"=>SText("Nieznane wolne miejsce","Storage unknown"),
        "no-obvious-issue"=>SText("Brak oczywistego problemu","No obvious issue"),
        _=>SText("Brak pewnych danych o wersji lub ścieżce","Version or path not confirmed")
    };
    private async Task ShowRepairReviewAsync()
    {
        if(busy || rows.Count==0)return;
        if(MessageBox.Show(this,SText("Sprawdzić lokalnie zarejestrowane wersje i ścieżki EXE? Nic nie zostanie zmienione bez osobnej zgody.","Check registered app versions and EXE paths locally? Nothing changes without separate consent."),"Smart Repair",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        var facts=ReadHardwareFacts();
        var plans=rows.Where(r=>!r.App.NoInstall && !r.App.Portable && ReleaseIntegrity.IsId(r.App.UninstallKey))
            .Select(r=>(Row:r,Inst:Registry2.Find(r.App.UninstallKey))).Where(x=>x.Inst!=null)
            .Select(x=>(x.Row,x.Inst,Plan:RepairDecision(x.Row,x.Inst,facts))).ToArray();
        var eligible=plans.Where(x=>x.Plan.Action!=SmartRepairAction.None).ToArray();
        if(eligible.Length==0){
            ShowSmartReport("Smart Repair",SText("Brak bezpiecznej, potwierdzonej propozycji naprawy.","No eligible repair proposal.")+"\r\n\r\n"+
                string.Join("\r\n",plans.Select(p=>p.Row.App.Title+" — "+RepairReason(p.Plan))));return;
        }
        using var form=new Form{Text="Smart Repair",Width=780,Height=480,StartPosition=FormStartPosition.CenterParent,BackColor=Bg,ForeColor=Ink};
        var note=new Label{Dock=DockStyle.Top,Height=78,Padding=new Padding(8),Text=SText("Wybierz jedną aplikację. Użyjemy normalnego, zweryfikowanego instalatora, bez dezinstalacji i bez automatycznych napraw systemu. Zamknij aplikację i wykonaj kopię danych przed rozpoczęciem.","Select one app. Uses the normal verified installer, without uninstall or system repair. Close the app and back up your data first.")};
        var listBox=new ListBox{Dock=DockStyle.Fill,BackColor=Surface,ForeColor=Ink,HorizontalScrollbar=true};
        foreach(var p in eligible)listBox.Items.Add(p.Row.App.Title+" | "+p.Inst!.Version+" → "+p.Row.Latest+" | "+RepairReason(p.Plan));
        var button=new Button{Dock=DockStyle.Bottom,Height=48,Text=SText("Sprawdź i potwierdź","Review and confirm"),DialogResult=DialogResult.OK,Enabled=false};Style(button,true);
        listBox.SelectedIndexChanged+=(_,_)=>button.Enabled=listBox.SelectedIndex>=0;
        form.Controls.Add(listBox);form.Controls.Add(note);form.Controls.Add(button);
        if(form.ShowDialog(this)!=DialogResult.OK || listBox.SelectedIndex<0)return;
        var selected=eligible[listBox.SelectedIndex];
        var r=selected.Row;
        if(MessageBox.Show(this,SText("Uruchomić instalator: ","Run installer: ")+r.App.Title+" "+r.Latest+"?\n"+SText("Instalator może zmienić pliki i ustawienia aplikacji. Menedżer nie tworzy kopii danych. Potwierdź, że zamknąłeś aplikację i zabezpieczyłeś dane.","The installer may change application files and settings. Manager does not create a backup. Confirm that you closed the app and backed up your data."),"Smart Repair",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        await RunRepairAsync(r,selected.Inst!.Version!,selected.Plan.Action);
    }
    private async Task RunRepairAsync(Row r,Version installedBefore,SmartRepairAction action)
    {
        if(busy || r.Tag==null || r.Latest==null)return;
        var tag=r.Tag; var expected=r.Latest;
        string? installer=null;int? exit=null;string result;
        SetBusy(true);
        try{
            bool StillEligible(){
                var now=Registry2.Find(r.App.UninstallKey);
                return now?.Version==installedBefore && RepairDecision(r,now,ReadHardwareFacts()).Action==action;
            }
            if(!StillEligible())throw new InvalidOperationException(SText("Stan zmienił się. Ponów diagnostykę.","State changed. Run diagnostics again."));
            SetStatus(SText("Sprawdzanie wydania…","Checking release…"));
            var latest=await Net.LatestAsync(r.App.Repo);
            if(latest.tag!=tag || latest.version!=expected || !await Net.AssetReadyAsync(r.App,tag))
                throw new IOException(SText("Wydanie zmieniło się lub jest niedostępne. Odśwież katalog.","Release changed or is unavailable. Refresh catalogue."));
            string name=ReleaseIntegrity.ResolveAsset(r.App.Asset,tag,".exe");
            installer=await Net.DownloadAsync(r.App.Repo,tag,name,new Progress<double>(p=>SetStatus(SText("Pobieranie zweryfikowanego instalatora…","Downloading verified installer…"),p)));
            if(!StillEligible())throw new InvalidOperationException(SText("Stan zmienił się. Instalator nie został uruchomiony.","State changed. Installer was not started."));
            SetStatus(SText("Instalator – wykonaj jego instrukcje…","Installer – follow its instructions…"));
            var oldTarget=ShortcutTarget(r,Registry2.Find(r.App.UninstallKey));
            exit=await Setup.RunAsync(installer,"");
            r.Inst=Registry2.Find(r.App.UninstallKey);
            bool confirmed=SmartRepair.RepairConfirmed(exit,expected,r.Inst?.Version,ProbeRegisteredExe(r,r.Inst));
            result=confirmed?SText("Potwierdzono oczekiwaną wersję i obecność EXE. Nie wykonano testu działania programu.","Expected version and EXE presence confirmed. Application operation was not tested."):
                SText("Nie potwierdzono naprawy. Kod instalatora: ","Repair not confirmed. Installer exit: ")+(exit?.ToString()??"?");
            if(confirmed)
            {
                try
                {
                    var target=ShortcutTarget(r,r.Inst) ?? throw new IOException("Executable path not confirmed.");
                    if(r.App.DesktopShortcut)DesktopShortcuts.Ensure(r.App.Id,r.App.Name,target,oldTarget,create:false); // naprawa nie przywraca usuniętego skrótu
                }
                catch(Exception e){result+="\n"+SText("Nie utworzono skrótu: ","Shortcut could not be created: ")+Friendly(e);}
            }
            if(exit==0 && r.Inst?.Version!=null && r.Inst.Version<expected){r.BadRelease=true;Registry2.SetBadTag(r.App.Id,tag);}
        }catch(Exception e){result=SText("Naprawa przerwana: ","Repair stopped: ")+Friendly(e);}
        finally{
            if(installer!=null)Net.TryDeleteDownload(installer);
            r.Inst=Registry2.Find(r.App.UninstallKey);
            SetBusy(false);
        }
        SetStatus(result);MessageBox.Show(this,result,"Smart Repair");
    }
}
