using System.Diagnostics;
using Paker.Security;

namespace PakerMenedzer;

/// <summary>Zakładka „Pulpit Paker”: łączy Pulpit z katalogiem, instalowaniem i uruchamianiem programów.</summary>
public sealed partial class MainForm : IPulpitHost
{
    internal const string PulpitCategory = "#pulpit";
    private PulpitView? pulpit;
    private Control[] chrome = Array.Empty<Control>(); // części okna chowane na pełnym ekranie
    private bool fullScreen;
    private FormWindowState beforeFull;
    private List<PulpitApp>? pulpitApps;

    private bool OnPulpit => !Searching && currentCat == PulpitCategory;

    private static Category PulpitTab()
    {
        var name = L.Pick("Pulpit Paker (wersja testowa)", "Paker Desktop (test version)");
        return new Category { Id = PulpitCategory, Name = new() { ["en"] = name, [L.Lang] = name } };
    }

    /// <summary>Pokazuje Pulpit albo listę programów. Pulpit (i jego folder na dysku) powstaje dopiero przy pierwszym otwarciu.</summary>
    private void ShowPulpit()
    {
        bool on = OnPulpit;
        if (on && pulpit == null)
        {
            try { pulpit = new PulpitView(this); Controls.Add(pulpit); pulpit.BringToFront(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { SetStatus(L.S("failed", L.Pick("Pulpit Paker", "Paker Desktop"), e.Message)); on = false; }
        }
        else if (on) PulpitAppsChanged();
        if (!on && fullScreen) ((IPulpitHost)this).ToggleFullScreen();
        if (pulpit != null) pulpit.Visible = on;
        list.Visible = !on;
    }

    private void PulpitAppsChanged() { pulpitApps = null; if (pulpit is { IsDisposed: false }) pulpit.AppsChanged(); }

    private async Task LoadIconsAsync(IEnumerable<Row> which) { await Task.WhenAll(which.Select(LoadIconAsync)); if (!IsDisposed) PulpitAppsChanged(); }

    IReadOnlyList<PulpitApp> IPulpitHost.Apps => pulpitApps ??= rows
        .Select(r => new PulpitApp(r.App.Id, r.App.Title, r.IconImage, r.Inst != null || r.App.NoInstall, r.Inst != null,
            catalog.Categories.FirstOrDefault(c => c.Id == r.App.Category) is { } c ? TextOf(c.Name) : L.S("catAll")))
        .OrderBy(a => catalog.Categories.FindIndex(c => TextOf(c.Name) == a.Category)).ToList();

    string? IPulpitHost.OpenerFor(string extension)
    {
        var id = extension.ToLowerInvariant() switch
        {
            ".docx" or ".odt" or ".xlsx" or ".ods" or ".pptx" or ".odp" or ".csv" => "office",
            ".pdf" => "pdf-reader",
            ".jpg" or ".jpeg" or ".png" or ".bmp" or ".gif" or ".webp" => "photo",
            _ => null,
        };
        return id != null && rows.Any(r => r.App.Id == id && r.Inst != null) ? id : null;
    }

    void IPulpitHost.Say(string text) => pulpit?.Toast(text);

    async void IPulpitHost.OpenApp(string id, params string[] args)
    {
        var r = rows.FirstOrDefault(r => r.App.Id == id);
        if (r == null) { pulpit?.Toast(L.Pick("Tego programu nie ma już na liście.", "This program is no longer on the list.")); return; }
        try
        {
            if (r.App.Game is { } game) { await Games.StartAsync(game); return; }
            if (r.App.NoInstall) { OpenUrl(r.App.Web!); return; }
            if (r.Inst == null)
            {
                if (StoreChannel.Active) { StoreChannel.Open(r.App.Id); return; }
                if (busy) { pulpit?.Toast(L.S("busy")); return; }
                if (r.Tag == null || r.Building) { pulpit?.Toast(r.Building ? L.S("building", r.Latest!) : L.S("offline")); return; }
                if (MessageBox.Show(this, L.Pick("Program {0} nie jest jeszcze zainstalowany. Zainstalować go teraz?", "{0} is not installed yet. Install it now?").Replace("{0}", r.App.Title), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                await RunInstallsAsync(new[] { r });
                if (r.Inst == null) return;
            }
            Launch(r, args);
        }
        catch (Exception e) { pulpit?.Toast(L.S("failed", r.App.Title, Friendly(e))); }
    }

    void IPulpitHost.ToggleFullScreen()
    {
        SuspendLayout();
        fullScreen = !fullScreen;
        foreach (var c in chrome) c.Visible = !fullScreen;
        if (fullScreen) { beforeFull = WindowState; WindowState = FormWindowState.Normal; FormBorderStyle = FormBorderStyle.None; WindowState = FormWindowState.Maximized; }
        else { WindowState = FormWindowState.Normal; FormBorderStyle = FormBorderStyle.Sizable; WindowState = beforeFull; }
        ResumeLayout();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (!e.Cancel && e.CloseReason == CloseReason.UserClosing && pulpit != null && !pulpit.Vaults.ReadyToExit()
            && !pulpit.Ask(L.Pick("Plik z Sejfu jest jeszcze otwarty w innym programie. Zamknij go najpierw, bo inaczej jego niezaszyfrowana kopia zostanie na dysku do następnego otwarcia Sejfu. Zamknąć Menedżera mimo to?", "A file from the vault is still open in another program. Close it first, otherwise its unencrypted copy stays on the disk until the vault is next opened. Close the manager anyway?"))) e.Cancel = true;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (pulpit is { Visible: true, Searching: true } && keyData == Keys.Escape) { pulpit.CloseSearch(); return true; }
        if (pulpit is { Visible: true, Renaming: false } && keyData == (Keys.Control | Keys.F)) { pulpit.OpenSearch(""); return true; }
        if (pulpit is { Visible: true, Renaming: false } && (keyData == Keys.F11 || (keyData == Keys.Escape && fullScreen && !pulpit.Writing))) { ((IPulpitHost)this).ToggleFullScreen(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
