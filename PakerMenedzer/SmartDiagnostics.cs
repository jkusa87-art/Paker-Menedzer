using Paker.Intelligence;
using System.Runtime.InteropServices;
using System.Text;

namespace PakerMenedzer;
public sealed partial class MainForm
{
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus { public uint Length,Load; public ulong TotalPhys,AvailPhys,TotalPage,AvailPage,TotalVirtual,AvailVirtual,AvailExtended; }
    [DllImport("kernel32.dll",SetLastError=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
    private static SmartHardwareFacts ReadHardwareFacts()
    {
        long ram=-1,free=-1;
        try{var s=new MemoryStatus{Length=(uint)Marshal.SizeOf<MemoryStatus>()};if(GlobalMemoryStatusEx(ref s) && s.TotalPhys<=long.MaxValue)ram=(long)s.TotalPhys;}catch{}
        try{free=new DriveInfo(Path.GetPathRoot(App.DataDir)!).AvailableFreeSpace;}catch{}
        return new(ram,Environment.ProcessorCount,RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant(),free);
    }
    private static SmartReleaseBuild? BuildFor(Row r) => SmartReleaseRequirements.Find(r.App.Repo,r.Tag,r.App.Asset);
    private static SmartFit HardwareFit(Row r,SmartHardwareFacts facts) => SmartReleaseRequirements.Combine(r.App.SmartRequirements?.Windows,BuildFor(r),facts);
    private static string HardwareLabel(Row r,SmartHardwareFacts facts) => SmartReleaseRequirements.Describe(r.App.SmartRequirements?.Windows,BuildFor(r),facts,SmartPl);
    private void ShowSmartReport(string title,string report)
    {
        using var form=new Form{Text=title,Width=850,Height=600,StartPosition=FormStartPosition.CenterParent,BackColor=Bg,ForeColor=Ink};
        var text=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,WordWrap=true,Text=report,BackColor=Surface,ForeColor=Ink,Font=new Font("Segoe UI",10F)};
        var close=new Button{Dock=DockStyle.Bottom,Height=43,Text=SText("Zamknij","Close"),DialogResult=DialogResult.OK};Style(close,true);
        form.Controls.Add(text);form.Controls.Add(close);form.ShowDialog(this);
    }
    private void ShowHardwareAndRepair()
    {
        if(busy || rows.Count==0)return;
        if(MessageBox.Show(this,SText("Sprawdzić lokalnie parametry komputera, wpisy programów i istnienie wskazanych lokalnych plików? Raport nie jest zapisywany ani wysyłany. Nie zmieniamy systemu.","Check hardware, app registry entries and referenced local files? The report is not stored or sent. No system changes."),"Smart Hardware / Repair",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
        var facts=ReadHardwareFacts();
        var b=new StringBuilder();
        string Size(long bytes)=>bytes<0?SText("nieznane","unknown"):$"{bytes/1073741824d:F1} GiB";
        b.AppendLine(SText("Pamięć fizyczna: ","Physical RAM: ")+Size(facts.PhysicalMemoryBytes));
        b.AppendLine(SText("Procesory logiczne: ","Logical processors: ")+facts.LogicalProcessors+" | "+facts.Architecture);
        b.AppendLine(SText("Wolne miejsce na dysku danych aplikacji: ","Free space on app data drive: ")+Size(facts.AppDataFreeBytes));
        b.AppendLine(SText("Brak deklarowanych wymagań nie oznacza zgodności.","Missing requirements do not imply compatibility.")).AppendLine();
        foreach(var r in rows.Where(r=>!r.App.NoInstall)){
            var inst=Registry2.Find(r.App.UninstallKey);
            bool? found=null;
            try{
                var path=inst?.ExePath;
                // Do not touch network paths, relative paths, devices or files other than the registered local executable.
                if(!string.IsNullOrWhiteSpace(path) && Path.IsPathFullyQualified(path) && path.Length>=3 && char.IsAsciiLetter(path[0]) && path[1]==':' && path[2]=='\\' && new DriveInfo(path[..3]).DriveType==DriveType.Fixed){
                    if(Directory.Exists(path)) path=Path.Combine(path,r.App.Exe);
                    if(path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))found=File.Exists(path);
                }
            }catch{}
            
            var state=SmartDiagnostics.RepairState(inst!=null,found,inst?.Version!=null && r.Latest!=null && r.Latest>inst.Version,r.Tag!=null && !r.Building,r.BadRelease);
            string plan=state switch{
                "path-not-confirmed"=>SText("Nie potwierdzono ścieżki EXE. Sprawdź ją lub rozważ ręczną reinstalację po kopii danych.","EXE path not confirmed. Inspect it or consider manual reinstall after backup."),
                "previous-update-failed"=>SText("Poprzednia aktualizacja nie potwierdziła wersji. Sprawdź dziennik i wydanie.","Previous update did not confirm version. Review log and release."),
                "update-available"=>SText("Dostępna aktualizacja; można ją wybrać w katalogu.","Update available; select it in catalogue."),
                "check-manually"=>SText("Niepełne dane; sprawdź ręcznie.","Incomplete information; check manually."),
                "not-installed"=>SText("Nie wykryto instalacji.","No installation detected."),
                _=>SText("Brak oczywistego problemu, nie jest to pełny test programu.","No obvious issue; not a full app test.")};
            b.AppendLine(r.App.Title+" — "+HardwareLabel(r,facts)).AppendLine("  "+plan);
        }
        b.AppendLine().AppendLine(SText("Plan jest tylko informacyjny. Nic nie naprawiono ani nie usunięto.","Read-only plan. Nothing was repaired or removed."));
        ShowSmartReport("Smart Hardware / Repair",b.ToString());
    }
    private void ShowCleanupReview()
    {
        if(busy)return;
        if(MessageBox.Show(this,SText("Porównać lokalnie funkcje zainstalowanych programów Paker? Bez pomiaru historii użycia i bez odinstalowywania.","Compare capabilities of installed Paker apps locally? No usage monitoring or uninstallation."),"Smart Cleanup",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
        foreach(var r in rows.Where(r=>!r.App.NoInstall))r.Inst=Registry2.Find(r.App.UninstallKey);
        var overlaps=SmartDiagnostics.Overlaps(SmartApps());
        ShowSmartReport("Smart Cleanup",SText("Programy o podobnych funkcjach mogą współistnieć. Nie oznacza to, że są zbędne lub nieużywane.\r\n\r\n","Apps with overlapping features may coexist. This does not mean they are redundant or unused.\r\n\r\n")+
            (overlaps.Length==0?SText("Brak znanych nakładających się funkcji.","No known capability overlaps."):string.Join("\r\n",overlaps.Select(x=>IntelligenceEngine.Label(x.Capability,SmartPl)+": "+string.Join(", ",x.Apps.Select(a=>a.Title))))));
    }
    private async Task ShowPortableAsync()
    {
        if(busy)return;
        var candidates=rows.Where(r=>SmartPortable.Name(r.App.Repo,r.Tag)!=null).OrderBy(r=>r.App.Title).ToArray();
        if(candidates.Length==0){MessageBox.Show(this,SText("Brak rozpoznanych wydań przenośnych. Odśwież katalog.","No recognized portable releases. Refresh catalogue."),"Smart Portable");return;}
        using var choose=new Form{Text="Smart Portable",Width=680,Height=420,StartPosition=FormStartPosition.CenterParent,BackColor=Bg,ForeColor=Ink};
        var intro=new Label{Dock=DockStyle.Top,Height=75,Padding=new Padding(9),Text=SText("Wybierz oficjalny ZIP. Pobranie wymaga SHA-256 z metadanych GitHub. Nie rozpakowujemy ani nie uruchamiamy pliku.","Choose an official ZIP. Download requires GitHub asset SHA-256. No extraction or execution.")};
        var listBox=new ListBox{Dock=DockStyle.Fill,BackColor=Surface,ForeColor=Ink};
        foreach(var r in candidates) listBox.Items.Add(r.App.Title+" — "+SmartPortable.Name(r.App.Repo,r.Tag));
        var button=new Button{Text=SText("Wybierz miejsce zapisu","Choose destination"),Dock=DockStyle.Bottom,Height=48,DialogResult=DialogResult.OK};Style(button,true);
        choose.Controls.Add(listBox);choose.Controls.Add(intro);choose.Controls.Add(button);
        if(choose.ShowDialog(this)!=DialogResult.OK || listBox.SelectedIndex<0)return;
        var selected=candidates[listBox.SelectedIndex];
        using var file=new SaveFileDialog{Filter="ZIP (*.zip)|*.zip",FileName=SmartPortable.Name(selected.App.Repo,selected.Tag),OverwritePrompt=true,AddExtension=true,DefaultExt="zip"};
        if(file.ShowDialog(this)!=DialogResult.OK)return;
        if(File.Exists(file.FileName)){MessageBox.Show(this,SText("Wybierz nową nazwę pliku; nie nadpisujemy istniejących plików.","Choose a new filename; existing files are not overwritten."),"Smart Portable");return;}
        SetBusy(true);
        try{
            await Net.DownloadPortableAsync(selected.App.Repo,selected.Tag!,file.FileName,new Progress<double>(p=>SetStatus(SText("Pobieranie ZIP…","Downloading ZIP…"),p)));
            SetStatus(SText("Zweryfikowany ZIP zapisany.","Verified ZIP saved."));
        }catch(Exception e){SetStatus(SText("Pobranie odrzucone: ","Download rejected: ")+Friendly(e));}
        finally{SetBusy(false);}
    }
}
