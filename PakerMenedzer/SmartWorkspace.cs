using Microsoft.Win32;
using Paker.Intelligence;

namespace PakerMenedzer;

public sealed partial class MainForm
{
    private const string SmartCategory = "#smart-personal";
    private const string SmartSettings = @"Software\Paker\Menedzer";
    private string[] smartProfiles = ReadSmartProfiles();

    private static string[] ReadSmartProfiles()
    {
        try {
            using var key = Registry.CurrentUser.OpenSubKey(SmartSettings);
            return SmartWorkspace.ProfileIds((key?.GetValue("SmartProfiles") as string ?? "").Split(';'));
        } catch { return Array.Empty<string>(); }
    }
    private void SetSmartProfiles(string[] ids, bool persist)
    {
        smartProfiles=SmartWorkspace.ProfileIds(ids);
        try {
            using var key=Registry.CurrentUser.CreateSubKey(SmartSettings);
            if(persist && smartProfiles.Length>0) key.SetValue("SmartProfiles",string.Join(";",smartProfiles));
            else key.DeleteValue("SmartProfiles",false);
        } catch {
            MessageBox.Show(this,SText("Nie udało się zmienić zapisanego profilu. Sprawdź uprawnienia.","Could not change saved profiles. Check permissions."),"Smart Profile");
        }
        if(smartProfiles.Length>0) currentCat=SmartCategory;
        else if(currentCat==SmartCategory) currentCat=catalog.Categories.FirstOrDefault(c=>rows.Any(r=>r.App.Category==c.Id))?.Id;
        if(Searching) search.Clear();
        BuildTabs(); BuildTiles(); UpdateAllButton();
    }

    private IEnumerable<Category> DisplayCategories()
    {
        yield return PulpitTab();
        if(smartProfiles.Length>0)
            yield return new Category { Id=SmartCategory,Name=new(){["pl"]="Dla mnie",["en"]="For me"} };
        foreach(var c in catalog.Categories.Where(c=>rows.Any(r=>r.App.Category==c.Id))) yield return c;
    }
    private IEnumerable<Row> PersonalRows()
    {
        var ordered=SmartWorkspace.PersonalCatalog(SmartFeedback.Filter(SmartApps(),HiddenSuggestions()),smartProfiles).Select(a=>a.Id).ToArray();
        var byId=rows.ToDictionary(r=>r.App.Id,StringComparer.Ordinal);
        return ordered.Where(byId.ContainsKey).Select(id=>byId[id]);
    }

    private void ExportSmartPack()
    {
        if(busy) return;
        var candidates=rows.Where(r=>!r.App.NoInstall && !r.App.Portable && !string.IsNullOrWhiteSpace(r.App.UninstallKey)).OrderBy(r=>r.App.Title).ToArray();
        if(candidates.Length==0) return;
        using var dialog=new Form{Text="Smart Migration – "+SText("eksport zestawu","export pack"),Width=620,Height=510,StartPosition=FormStartPosition.CenterParent,BackColor=Bg,ForeColor=Ink};
        var warning=new Label{Dock=DockStyle.Top,Height=85,Padding=new Padding(12),Text=SText("Wybierz programy do przeniesienia. Plik zawiera tylko jawnie zaznaczone identyfikatory katalogu — bez ustawień, danych osobowych, nazw plików i instalatorów.","Choose apps to migrate. The file contains only explicitly selected catalogue IDs — no settings, personal data, file names or installers.")};
        var checks=new CheckedListBox{Dock=DockStyle.Fill,CheckOnClick=true,BackColor=Surface,ForeColor=Ink};
        foreach(var r in candidates) checks.Items.Add(r.App.Title+(r.Inst!=null?SText(" (zainstalowany)"," (installed)"):""));
        var save=new Button{Dock=DockStyle.Bottom,Height=48,Text=SText("Zapisz zestaw","Save pack"),DialogResult=DialogResult.OK};
        Style(save,true);dialog.Controls.Add(checks);dialog.Controls.Add(warning);dialog.Controls.Add(save);
        if(dialog.ShowDialog(this)!=DialogResult.OK || checks.CheckedIndices.Count==0) return;
        try {
            var data=SmartWorkspace.EncodePack(checks.CheckedIndices.Cast<int>().Select(i=>candidates[i].App.Id));
            using var file=new SaveFileDialog{Filter="Paker pack (*.pakerpack.json)|*.pakerpack.json",FileName="workspace.pakerpack.json",OverwritePrompt=true,AddExtension=true,DefaultExt="pakerpack.json"};
            if(file.ShowDialog(this)==DialogResult.OK) {File.WriteAllBytes(file.FileName,data);MessageBox.Show(this,SText("Zapisano zestaw.","Pack saved."),"Smart Migration");}
        } catch(Exception e) { MessageBox.Show(this,SText("Eksport nie powiódł się: ","Export failed: ")+e.Message,"Smart Migration"); }
    }

    private async Task ImportSmartPackAsync()
    {
        if(busy || rows.Count==0) return;
        using var file=new OpenFileDialog{Filter="Paker pack (*.pakerpack.json)|*.pakerpack.json|JSON (*.json)|*.json",CheckFileExists=true,Multiselect=false};
        if(file.ShowDialog(this)!=DialogResult.OK) return;
        try {
            string[] ids;
            using(var stream=File.OpenRead(file.FileName)) ids=SmartWorkspace.DecodePack(SmartWorkspace.ReadPack(stream));
            foreach(var r in rows.Where(r=>!r.App.NoInstall && !r.App.Portable && !string.IsNullOrWhiteSpace(r.App.UninstallKey))) r.Inst=Registry2.Find(r.App.UninstallKey);
            var facts=ReadHardwareFacts();
            var byId=rows.ToDictionary(r=>r.App.Id,StringComparer.Ordinal);
            var candidates=SmartWorkspace.ResolvePack(ids,SmartFeedback.Filter(SmartApps(),HiddenSuggestions()).Select(a=>HardwareFit(byId[a.Id],facts)==SmartFit.Mismatch?a with {Ready=false}:a));
            var skipped=ids.Except(candidates.Select(a=>a.Id),StringComparer.Ordinal).Count();
            using var dialog=new Form{Text="Smart Migration – "+SText("sprawdź zestaw","review pack"),Width=650,Height=470,StartPosition=FormStartPosition.CenterParent,BackColor=Bg,ForeColor=Ink};
            var warning=new Label{Dock=DockStyle.Top,Height=95,Padding=new Padding(12),Text=SText("Pominięto zainstalowane, ukryte, niedostępne lub niezgodne pozycje: ","Skipped installed, hidden, unavailable or incompatible entries: ")+skipped+"\n"+SText("Zaznacz programy do pobrania wyłącznie z bieżącego katalogu. Zestaw nie może wskazywać adresów ani poleceń.","Select apps to download only from the current catalogue. A pack cannot specify URLs or commands.")};
            var checks=new CheckedListBox{Dock=DockStyle.Fill,CheckOnClick=true,BackColor=Surface,ForeColor=Ink};
            foreach(var app in candidates) checks.Items.Add(app.Title+" | "+HardwareLabel(byId[app.Id],facts),false);
            var go=new Button{Dock=DockStyle.Bottom,Height=48,Text=SText("Sprawdź i instaluj wybrane","Review and install selected"),DialogResult=DialogResult.OK,Enabled=false};
            checks.ItemCheck+=(_,e)=>go.Enabled=e.NewValue==CheckState.Checked || checks.CheckedIndices.Cast<int>().Any(i=>i!=e.Index);
            Style(go,true);dialog.Controls.Add(checks);dialog.Controls.Add(warning);dialog.Controls.Add(go);
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            var selected=checks.CheckedIndices.Cast<int>().Select(i=>candidates[i].Id).ToHashSet();
            // Revalidate after review; never execute anything in an imported file.
            var checkedFacts=ReadHardwareFacts();
            var hidden=HiddenSuggestions().ToHashSet(StringComparer.Ordinal);
            var todo=rows.Where(r=>selected.Contains(r.App.Id) && !hidden.Contains(r.App.Id) && HardwareFit(r,checkedFacts)!=SmartFit.Mismatch && !r.App.NoInstall && !r.App.Portable && !string.IsNullOrWhiteSpace(r.App.UninstallKey) && Registry2.Find(r.App.UninstallKey)==null && r.Tag!=null && r.Latest!=null && !r.Building && !r.BadRelease).ToArray();
            if(todo.Length==0) return;
            long free=-1;
            try{free=new DriveInfo(Path.GetPathRoot(App.DataDir)!).AvailableFreeSpace;}catch{}
            if(IntelligenceEngine.LowStorage(new SmartHardware(Environment.ProcessorCount,-1,free))) {MessageBox.Show(this,SText("Za mało wolnego miejsca.","Not enough free storage."),"Smart Migration");return;}
            if(MessageBox.Show(this,SText("Zainstalować: ","Install: ")+string.Join(", ",todo.Select(r=>r.App.Title))+"?","Smart Migration",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes)
                await RunInstallsAsync(todo);
        } catch(Exception e) {MessageBox.Show(this,SText("Zestaw odrzucony: ","Pack rejected: ")+e.Message,"Smart Migration");}
    }
}
