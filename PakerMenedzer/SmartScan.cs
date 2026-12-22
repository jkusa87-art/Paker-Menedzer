using Microsoft.Win32;
using Paker.Intelligence;

namespace PakerMenedzer;

public sealed partial class MainForm
{
    private static bool SmartPl => L.Lang == "pl";
    private static string SText(string pl, string en) => SmartPl ? pl : en;
    private static string[] ScanNames()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (hive, view) in new[] {
            (RegistryHive.LocalMachine, RegistryView.Registry64), (RegistryHive.LocalMachine, RegistryView.Registry32),
            (RegistryHive.CurrentUser, RegistryView.Registry64), (RegistryHive.CurrentUser, RegistryView.Registry32) })
        {
            try
            {
                using var root = RegistryKey.OpenBaseKey(hive, view);
                using var uninstall = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall");
                if (uninstall == null) continue;
                foreach (var key in uninstall.GetSubKeyNames())
                {
                    try {
                        using var app = uninstall.OpenSubKey(key);
                        if (app?.GetValue("SystemComponent") is int flag && flag == 1) continue;
                        if (app?.GetValue("DisplayName") is string name) names.Add(name);
                    } catch { }
                }
            } catch { }
        }
        return names.ToArray();
    }
    private SmartApp[] SmartApps() => rows.Where(r=>!r.App.NoInstall)
        .Select(r=>new SmartApp(r.App.Id, r.App.Title, r.Inst != null,
            !string.IsNullOrWhiteSpace(r.App.UninstallKey) && r.Tag != null && r.Latest != null && !r.Building && !r.BadRelease, r.NeedsUpdate, r.App.SmartCapabilities)).ToArray();
    private async Task SmartScanAsync()
    {
        if (busy || rows.Count == 0) return;
        var consent = MessageBox.Show(this, SText(
            "Przeanalizować lokalnie listę zainstalowanych programów i parametry sprzętu? Wyniki nie są wysyłane ani zapisywane; profil można zapisać osobno. Nie czytamy plików. Nic nie zostanie zainstalowane bez osobnego potwierdzenia.",
            "Analyze installed programs and hardware locally? Results are not transmitted or saved; profiles may be saved separately. Files are not read. No installation without separate confirmation."),
            "Paker Smart Scan", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (consent != DialogResult.Yes) return;
        var external = IntelligenceEngine.ExternalCapabilities(ScanNames(), false);
        foreach(var r in rows.Where(r=>!r.App.NoInstall && !string.IsNullOrWhiteSpace(r.App.UninstallKey))) r.Inst = Registry2.Find(r.App.UninstallKey);
        var facts=ReadHardwareFacts();
        var byId=rows.ToDictionary(r=>r.App.Id,StringComparer.Ordinal);
        var apps = SmartApps().Select(a=>HardwareFit(byId[a.Id],facts)==SmartFit.Mismatch?a with {Ready=false}:a).ToArray();
        var inferred = IntelligenceEngine.Infer(apps, external).ToHashSet();
        long free = -1;
        try { free = new DriveInfo(Path.GetPathRoot(App.DataDir)!).AvailableFreeSpace; } catch { }
        var hw = new SmartHardware(Environment.ProcessorCount, facts.PhysicalMemoryBytes, free);
        using var profiles = new Form { Text = "Paker Smart Scan", Width = 680, Height = 470, StartPosition = FormStartPosition.CenterParent, BackColor = Bg, ForeColor = Ink, MinimizeBox = false, MaximizeBox = false };
        var intro = new Label { Dock = DockStyle.Top, Height = 95, Padding = new Padding(12), Text = IntelligenceEngine.HardwareSummary(hw, SmartPl)+"\n"+SText("Wybierz wszystkie dziedziny pracy. Podpowiedzi opierają się na wykrytych narzędziach, nie na historii użycia.", "Select all your work areas. Suggestions use detected tools, not usage history.") };
        var choices = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true, BackColor = Surface, ForeColor = Ink };
        foreach(var p in IntelligenceEngine.Profiles) choices.Items.Add(SmartPl?p.Pl:p.En, (smartProfiles.Length>0?smartProfiles.Contains(p.Id):inferred.Contains(p.Id)));
        var next = new Button { Dock = DockStyle.Bottom, Height = 48, Text = SText("Pokaż rekomendacje", "Show recommendations"), DialogResult = DialogResult.OK };
        Style(next, true);
        var persist=new CheckBox{Dock=DockStyle.Bottom,Height=42,Text=SText("Zapamiętaj tylko wybrane profile na tym urządzeniu","Remember only selected profiles on this device"),Checked=ReadSmartProfiles().Length>0};
        profiles.Controls.Add(choices); profiles.Controls.Add(intro); profiles.Controls.Add(persist); profiles.Controls.Add(next);
        if(profiles.ShowDialog(this)!=DialogResult.OK) return;
        var selected=choices.CheckedIndices.Cast<int>().Select(i=>IntelligenceEngine.Profiles[i].Id).ToArray();
        SetSmartProfiles(selected,persist.Checked);
        if(selected.Length==0) return;
        var recs=IntelligenceEngine.Recommend(apps, selected, external);
        var ready=recs.Where(r=>r.Installable).ToArray();
        var missing=IntelligenceEngine.Unfilled(apps, selected, external);
        using var review=new Form { Text=SText("Dopasowane aplikacje", "Recommended apps"), Width=760, Height=500, StartPosition=FormStartPosition.CenterParent, BackColor=Bg, ForeColor=Ink };
        var summary=new TextBox { Dock=DockStyle.Top, Height=160, Multiline=true, ReadOnly=true, ScrollBars=ScrollBars.Vertical, BackColor=Surface, ForeColor=Ink,
            Text=(IntelligenceEngine.LowStorage(hw)?SText("Instalacja wstrzymana: mniej niż 512 MB wolnego miejsca.\r\n","Installation paused: less than 512 MB free.\r\n"):"")+SText("Wykryte funkcje: ", "Detected capabilities: ")+string.Join(", ",IntelligenceEngine.Covered(apps,external).Select(c=>IntelligenceEngine.Label(c,SmartPl)))+
            "\r\n"+SText("Brak dostępnego instalatora lub dopasowania: ", "No available installer or match: ")+string.Join(", ",missing.Select(c=>IntelligenceEngine.Label(c,SmartPl)))+
            "\r\n"+SText("Przykładowe alternatywy do sprawdzenia: ","External alternatives to research: ")+IntelligenceEngine.Alternatives(missing,false,SmartPl)+
            "\r\n"+SText("Zaznacz aplikacje do instalacji. Aktualizacje pozostają w zwykłym katalogu.", "Select apps to install. Updates remain in the regular catalog.") };
        var checks=new CheckedListBox { Dock=DockStyle.Fill, CheckOnClick=true, BackColor=Surface, ForeColor=Ink, HorizontalScrollbar=true };
        foreach(var r in ready) checks.Items.Add(r.App.Title+" — "+IntelligenceEngine.ProfileCapabilityLabels(r.App,selected,SmartPl)+" | "+HardwareLabel(byId[r.App.Id],facts),false);
        var install=new Button { Dock=DockStyle.Bottom, Height=48, Text=SText("Instaluj wybrane", "Install selected"), DialogResult=DialogResult.OK, Enabled=ready.Length>0 && !IntelligenceEngine.LowStorage(hw) };
        Style(install,true); review.Controls.Add(checks); review.Controls.Add(summary); review.Controls.Add(install);
        if(review.ShowDialog(this)!=DialogResult.OK) return;
        var ids=checks.CheckedIndices.Cast<int>().Select(i=>ready[i].App.Id).ToHashSet();
        var checkedFacts=ReadHardwareFacts();
        if(checkedFacts.AppDataFreeBytes>=0 && checkedFacts.AppDataFreeBytes<512L*1024*1024){MessageBox.Show(this,SText("Za mało wolnego miejsca.","Not enough free storage."),"Smart Install");return;}
        var todo=rows.Where(r=>HardwareFit(r,checkedFacts)!=SmartFit.Mismatch && ids.Contains(r.App.Id) && r.Inst==null && Registry2.Find(r.App.UninstallKey)==null && r.Tag!=null && !r.Building && !r.BadRelease).ToList();
        if(todo.Count>0 && MessageBox.Show(this,SText("Zainstalować: ","Install: ")+string.Join(", ",todo.Select(r=>r.App.Title))+"?", "Smart Install",MessageBoxButtons.YesNo)==DialogResult.Yes)
            await RunInstallsAsync(todo);
    }
}
