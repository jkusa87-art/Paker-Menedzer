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
    private static HashSet<string> CurrentToolCapabilities()
    {
        var names=new List<string>();
        try
        {
            using var current=System.Diagnostics.Process.GetCurrentProcess();
            var session=current.SessionId;
            foreach(var process in System.Diagnostics.Process.GetProcesses())
                using(process)
                {
                    try { if(process.SessionId==session && process.MainWindowHandle!=IntPtr.Zero) names.Add(process.ProcessName); } catch { }
                }
        } catch { }
        return IntelligenceEngine.RunningCapabilities(names);
    }
    private static string[] HiddenSuggestions()
    {
        try { using var key=Registry.CurrentUser.OpenSubKey(SmartSettings); return SmartFeedback.Normalize((key?.GetValue("SmartHiddenApps") as string ?? "").Split(';')); }
        catch { return Array.Empty<string>(); }
    }
    private void SaveHiddenSuggestions(IEnumerable<string> ids)
    {
        try { using var key=Registry.CurrentUser.CreateSubKey(SmartSettings); var valid=SmartFeedback.Normalize(ids);
            if(valid.Length==0) key.DeleteValue("SmartHiddenApps",false); else key.SetValue("SmartHiddenApps",string.Join(";",valid)); }
        catch { MessageBox.Show(this,SText("Nie można zapisać preferencji.","Could not save preferences."),"Smart Scan"); }
    }
    private SmartApp[] SmartApps() => rows.Where(r=>!r.App.NoInstall)
        .Select(r=>new SmartApp(r.App.Id, r.App.Title, r.Inst != null,
            !r.App.Portable && !string.IsNullOrWhiteSpace(r.App.UninstallKey) && r.Tag != null && r.Latest != null && !r.Building && !r.BadRelease, r.NeedsUpdate, r.App.SmartCapabilities)).ToArray();
    private async Task SmartScanAsync()
    {
        if (busy || rows.Count == 0) return;
        var consent = MessageBox.Show(this, SText(
            "Przeanalizować lokalnie listę zainstalowanych programów, otwarte rozpoznawane narzędzia i parametry sprzętu? Wyniki nie są wysyłane ani zapisywane; profil można zapisać osobno. Nie czytamy plików. Nic nie zostanie zainstalowane bez osobnego potwierdzenia.",
            "Analyze installed programs, open recognized tools and hardware locally? Results are not transmitted or saved; profiles may be saved separately. Files are not read. No installation without separate confirmation."),
            "Paker Smart Scan", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
        if (consent != DialogResult.Yes) return;
        var external = IntelligenceEngine.ExternalCapabilities(ScanNames(), false);
        var active=CurrentToolCapabilities();
        external.UnionWith(active);
        foreach(var r in rows.Where(r=>!r.App.NoInstall)) r.Inst=FindInstalled(r.App);
        var facts=ReadHardwareFacts();
        var byId=rows.ToDictionary(r=>r.App.Id,StringComparer.Ordinal);
        var apps = SmartApps().Select(a=>HardwareFit(byId[a.Id],facts)==SmartFit.Mismatch?a with {Ready=false}:a).ToArray();
        var usageProfiles=AskUsageProfiles();
        var inferred = IntelligenceEngine.Infer(apps, external).Concat(IntelligenceEngine.InferActiveProfiles(active)).Concat(usageProfiles).ToHashSet();
        long free = -1;
        try { free = new DriveInfo(Path.GetPathRoot(App.DataDir)!).AvailableFreeSpace; } catch { }
        var hw = new SmartHardware(Environment.ProcessorCount, facts.PhysicalMemoryBytes, free);
        using var profiles = new Form { Text = "Paker Smart Scan", Width = 680, Height = 470, StartPosition = FormStartPosition.CenterParent, BackColor = Bg, ForeColor = Ink, MinimizeBox = false, MaximizeBox = false };
        var intro = new Label { Dock = DockStyle.Top, Height = 95, Padding = new Padding(12), Text = IntelligenceEngine.HardwareSummary(hw, SmartPl)+"\n"+SText("Wybierz dziedziny pracy. Podpowiedzi uwzględniają wykryte narzędzia i, tylko za zgodą, lokalne statystyki.", "Select work areas. Suggestions use detected tools and, only with consent, local usage totals.") };
        var choices = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true, BackColor = Surface, ForeColor = Ink };
        foreach(var p in IntelligenceEngine.Profiles) choices.Items.Add(SmartPl?p.Pl:p.En, (smartProfiles.Length>0?smartProfiles.Contains(p.Id)||usageProfiles.Contains(p.Id):inferred.Contains(p.Id)));
        var next = new Button { Dock = DockStyle.Bottom, Height = 48, Text = SText("Pokaż rekomendacje", "Show recommendations"), DialogResult = DialogResult.OK };
        Style(next, true);
        var persist=new CheckBox{Dock=DockStyle.Bottom,Height=42,Text=SText("Zapamiętaj tylko wybrane profile na tym urządzeniu","Remember only selected profiles on this device"),Checked=ReadSmartProfiles().Length>0};
        profiles.Controls.Add(choices); profiles.Controls.Add(intro); profiles.Controls.Add(persist); profiles.Controls.Add(next);
        if(profiles.ShowDialog(this)!=DialogResult.OK) return;
        var selected=choices.CheckedIndices.Cast<int>().Select(i=>IntelligenceEngine.Profiles[i].Id).ToArray();
        SetSmartProfiles(selected,persist.Checked);
        if(selected.Length==0) return;
        var candidates=SmartFeedback.Filter(apps,HiddenSuggestions());
        var recs=IntelligenceEngine.Recommend(candidates, selected, external);
        var ready=recs.Where(r=>r.Installable).Select(r=>r.App).ToArray();
        var alternatives=IntelligenceEngine.PakerAlternatives(candidates,selected,external).Where(a=>a.Ready && !ready.Any(r=>r.Id==a.Id)).ToArray();
        var presented=ready.Concat(alternatives).ToArray();
        var missing=IntelligenceEngine.Unfilled(candidates, selected, external);
        using var review=new Form { Text=SText("Dopasowane aplikacje", "Recommended apps"), Width=760, Height=620, StartPosition=FormStartPosition.CenterParent, BackColor=Bg, ForeColor=Ink };
        var summary=new TextBox { Dock=DockStyle.Top, Height=160, Multiline=true, ReadOnly=true, ScrollBars=ScrollBars.Vertical, BackColor=Surface, ForeColor=Ink,
            Text=SText("Otwarte rozpoznane narzędzia: ","Recognized open tools: ")+string.Join(", ",active.Select(c=>IntelligenceEngine.Label(c,SmartPl)))+"\r\n"+(IntelligenceEngine.LowStorage(hw)?SText("Instalacja wstrzymana: mniej niż 512 MB wolnego miejsca.\r\n","Installation paused: less than 512 MB free.\r\n"):"")+SText("Wykryte funkcje: ", "Detected capabilities: ")+string.Join(", ",IntelligenceEngine.Covered(apps,external).Select(c=>IntelligenceEngine.Label(c,SmartPl)))+
            "\r\n"+SText("Brak dostępnego lub nieukrytego dopasowania: ", "No available or non-hidden match: ")+string.Join(", ",missing.Select(c=>IntelligenceEngine.Label(c,SmartPl)))+
            "\r\n"+SText("Przykładowe alternatywy do sprawdzenia: ","External alternatives to research: ")+IntelligenceEngine.Alternatives(missing,false,SmartPl)+
            "\r\n"+SText("Alternatywy są opcjonalne, niczego nie zastępują. Zaznacz aplikacje do instalacji lub ukrycia.", "Alternatives are optional and replace nothing. Select apps to install or hide.") };
        var checks=new CheckedListBox { Dock=DockStyle.Fill, CheckOnClick=true, BackColor=Surface, ForeColor=Ink, HorizontalScrollbar=true };
        foreach(var a in presented) checks.Items.Add((alternatives.Contains(a)?SText("Alternatywa: ","Alternative: "):"")+a.Title+" — "+IntelligenceEngine.ProfileCapabilityLabels(a,selected,SmartPl)+" | "+HardwareLabel(byId[a.Id],facts),false);
        var install=new Button { Dock=DockStyle.Bottom, Height=48, Text=SText("Instaluj wybrane", "Install selected"), DialogResult=DialogResult.OK, Enabled=presented.Length>0 && !IntelligenceEngine.LowStorage(hw) };
        Style(install,true);
        var hide=new Button{Dock=DockStyle.Bottom,Height=42,Text=SText("Ukryj zaznaczone rekomendacje (lokalnie)","Hide selected recommendations (local)"),DialogResult=DialogResult.Ignore,Enabled=presented.Length>0};
        var reset=new Button{Dock=DockStyle.Bottom,Height=42,Text=SText("Resetuj ukryte rekomendacje","Reset hidden recommendations"),DialogResult=DialogResult.Retry};
        Style(hide,false); Style(reset,false);
        review.Controls.Add(checks); review.Controls.Add(summary); review.Controls.Add(hide); review.Controls.Add(reset); review.Controls.Add(install);
        var result=review.ShowDialog(this);
        var ids=checks.CheckedIndices.Cast<int>().Select(i=>presented[i].Id).ToHashSet();
        if(result==DialogResult.Retry){SaveHiddenSuggestions(Array.Empty<string>());BuildTiles();return;}
        if(result==DialogResult.Ignore){if(ids.Count>0 && MessageBox.Show(this,SText("Zapisać wyłącznie identyfikatory zaznaczonych aplikacji, aby ukrywać je w przyszłych rekomendacjach?","Save only the selected app IDs to hide them in future recommendations?"),"Smart Scan",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes){SaveHiddenSuggestions(HiddenSuggestions().Concat(ids));BuildTiles();}return;}
        if(result!=DialogResult.OK) return;
        var checkedFacts=ReadHardwareFacts();
        if(checkedFacts.AppDataFreeBytes>=0 && checkedFacts.AppDataFreeBytes<512L*1024*1024){MessageBox.Show(this,SText("Za mało wolnego miejsca.","Not enough free storage."),"Smart Install");return;}
        var todo=rows.Where(r=>HardwareFit(r,checkedFacts)!=SmartFit.Mismatch && ids.Contains(r.App.Id) && !r.App.Portable && !string.IsNullOrWhiteSpace(r.App.UninstallKey) && FindInstalled(r.App)==null && r.Tag!=null && r.Latest!=null && !r.Building && !r.BadRelease).ToList();
        if(todo.Count>0 && MessageBox.Show(this,SText("Zainstalować: ","Install: ")+string.Join(", ",todo.Select(r=>r.App.Title))+"?", "Smart Install",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes)
            await RunInstallsAsync(todo);
    }
}
