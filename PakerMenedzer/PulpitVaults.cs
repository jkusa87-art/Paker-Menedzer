using System.Runtime.InteropServices;
using Microsoft.Win32;
using Paker.Desktop;

namespace PakerMenedzer;

/// <summary>Sejfy na Pulpicie: otwieranie hasłem, samoczynne zamykanie, dodawanie plików i pilnowanie kopii otwartych w innych programach.</summary>
internal sealed class PulpitVaults : IDisposable
{
    public static readonly int[] Minutes = { 1, 5, 15, 60 };

    private readonly PulpitView view; private VaultDesk? desk;
    private readonly Dictionary<string, PulpitVault> open = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Zamknięte dla użytkownika, ale jakiś program trzyma jeszcze plik: klucz czeka tylko po to, żeby zapisać zmiany.</summary>
    private readonly List<PulpitVault> leaving = new();
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 2000 };
    private DateTime used = DateTime.UtcNow, swept = DateTime.UtcNow; private int busy, damaged; private bool ticking, disposed;

    public PulpitVaults(PulpitView view)
    {
        this.view = view;
        try { _ = Desk; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        timer.Tick += (_, _) => Tick(); timer.Start();
        SystemEvents.SessionSwitch += Session; SystemEvents.PowerModeChanged += Power;
    }

    // osobny folder w profilu użytkownika, poza Pulpitem, więc nigdy nie trafia na Dysk Google
    private VaultDesk Desk => desk ??= new VaultDesk(Path.Combine(App.DataDir, "sejf-otwarte"));

    public void Dispose()
    {
        if (disposed) return;
        disposed = true; timer.Dispose(); SystemEvents.SessionSwitch -= Session; SystemEvents.PowerModeChanged -= Power;
        foreach (var v in open.Values.Concat(leaving)) { Settle(v); v.Dispose(); }
        open.Clear(); leaving.Clear();
    }

    // ───────── zamykanie ─────────
    private void Session(object sender, SessionSwitchEventArgs e) { if (e.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.ConsoleDisconnect or SessionSwitchReason.RemoteDisconnect) Away(); }
    private void Power(object sender, PowerModeChangedEventArgs e) { if (e.Mode == PowerModes.Suspend) Away(); }
    private void Away() { try { if (view.IsHandleCreated && !view.IsDisposed) view.BeginInvoke(new Action(() => { LockAll(); view.LockPin(); })); } catch (InvalidOperationException) { } }

    [StructLayout(LayoutKind.Sequential)] private struct LastInput { public uint Size, Time; }
    [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref LastInput info);
    private static TimeSpan Idle() { var i = new LastInput { Size = 8 }; return GetLastInputInfo(ref i) ? TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - i.Time)) : TimeSpan.Zero; }

    public void Touch() => used = DateTime.UtcNow;
    public PulpitVault? Get(string dir) => open.GetValueOrDefault(dir);
    public bool AnyOpen => open.Count > 0;
    private int Outside(PulpitVault v) => desk?.Count(v.Id) ?? 0;
    private void Settle(PulpitVault v) { try { if (Outside(v) > 0) desk!.Close(v); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }

    /// <summary>Gdy plik z Sejfu jest otwarty w innym programie, liczy się praca na całym komputerze, a nie tylko w oknie Sejfu – inaczej Sejf zamknąłby się w trakcie pisania.</summary>
    private bool Expired(PulpitVault v)
    {
        var limit = TimeSpan.FromMinutes(view.Settings.VaultMinutes);
        return Idle() >= limit || (DateTime.UtcNow - used >= limit && Outside(v) == 0);
    }

    private async void Tick()
    {
        if (ticking || disposed) return;
        ticking = true;
        try
        {
            foreach (var v in open.Values.ToList())
            {
                if (!Directory.Exists(v.Dir)) { Lock(v.Dir); continue; }
                if (Outside(v) > 0)
                {
                    var (saved, _) = await Task.Run(() => desk!.Save(v)); if (disposed) return;
                    if (saved > 0) { view.RefreshAll(); view.Toast(L.Pick("Zmiany zapisane w Sejfie.", "Changes saved in the vault.")); }
                }
                if (busy == 0 && Get(v.Dir) == v && Expired(v)) { Lock(v.Dir); if (!leaving.Contains(v)) view.Toast(L.Pick("Sejf zamknął się po bezczynności.", "The vault closed after inactivity.")); }
            }
            foreach (var v in leaving.ToList())
            {
                // ten sam Sejf otwarto ponownie: kopiami zajmuje się już nowe okno
                bool again = open.Values.Any(o => o.Id == v.Id), gone = !Directory.Exists(v.Dir);
                if (!again && !gone && Outside(v) > 0 && await Task.Run(() => desk!.Close(v)) > 0) continue;
                if (disposed) return;
                if (busy == 0) { v.Dispose(); leaving.Remove(v); }
            }
            if (desk != null && DateTime.UtcNow - swept > TimeSpan.FromSeconds(30))
            {
                swept = DateTime.UtcNow; var ids = open.Values.Concat(leaving).Select(v => v.Id).ToHashSet(); await Task.Run(() => desk.Sweep(ids.Contains));
            }
            if (!disposed && view.Pin.On && Idle() > TimeSpan.FromMinutes(10)) view.LockPin();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        finally { ticking = false; }
    }

    /// <summary>Zamyka Sejf od razu. Klucz znika z pamięci, gdy skończy się trwające szyfrowanie i inne programy oddadzą pliki.</summary>
    public void Lock(string dir)
    {
        if (!open.Remove(dir, out var v)) return;
        Settle(v); int left = Outside(v);
        if (busy == 0 && left == 0) v.Dispose(); else leaving.Add(v);
        if (view.Windows.FirstOrDefault(w => w.Place == PulpitIcons.Place.Vault && w.Icons.Dir.Equals(dir, StringComparison.OrdinalIgnoreCase)) is { } window) view.Close(window);
        view.InvalidateIcons();
        if (left > 0) view.Toast(L.Pick("Sejf zamknięty. Plik otwarty w innym programie zostanie zaszyfrowany, gdy go tam zamkniesz.", "The vault is closed. A file still open in another program will be encrypted once you close it there."));
    }

    public void LockAll() { foreach (var dir in open.Keys.ToList()) Lock(dir); }
    /// <summary>Przed przeniesieniem, zmianą nazwy albo wyrzuceniem folderu z Sejfem.</summary>
    public void LockUnder(IEnumerable<string> paths) { foreach (var p in paths) foreach (var dir in open.Keys.Where(d => (d + "\\").StartsWith(p + "\\", StringComparison.OrdinalIgnoreCase)).ToList()) Lock(dir); }

    /// <summary>Czy można zamknąć program: false, gdy odszyfrowana kopia jest nadal otwarta gdzie indziej albo trwa szyfrowanie.</summary>
    public bool ReadyToExit() { LockAll(); foreach (var v in leaving) Settle(v); return busy == 0 && leaving.All(v => Outside(v) == 0); }

    /// <summary>Zmiany z Dysku. W trakcie synchronizacji folder jest w połowie drogi, więc czekamy na jej koniec.</summary>
    public void Scan()
    {
        if (view.Cloud?.Now == PulpitCloud.Mood.Working) return;
        int bad = 0;
        foreach (var v in open.Values) try { v.Scan(); bad += v.Damaged; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        if (bad > damaged) view.Toast(L.Pick("Uszkodzone wpisy w Sejfie: {0}. Nie usuwaj ich, wcześniejsza wersja może być na Dysku Google.", "Damaged entries in the vault: {0}. Don’t delete them, an earlier version may be on Google Drive.").Replace("{0}", bad.ToString()));
        damaged = bad;
    }

    // ───────── zakładanie i otwieranie ─────────
    private void Opened(PulpitVault v) { open[v.Dir] = v; Touch(); view.OpenVault(v.Dir); view.InvalidateIcons(); }

    private static string? Problem(TextBox first, TextBox second) => first.TextLength < PulpitVault.MinPassword ? L.Pick("Hasło musi mieć co najmniej 8 znaków. Najlepiej kilka przypadkowych słów.", "The password must have at least 8 characters. A few random words work best.")
        : first.Text != second.Text ? L.Pick("Hasła nie są takie same.", "The passwords don’t match.") : null;

    public void Create(string dir, Action<string> placed)
    {
        using var d = new PulpitDialog(L.Pick("Nowy Sejf", "New vault"));
        d.Note(L.Pick("Pliki w Sejfie są szyfrowane na tym komputerze i na Dysku Google. Otworzysz je tylko hasłem albo kluczem awaryjnym.", "Files in the vault are encrypted on this computer and on Google Drive. They open only with the password or the emergency key."));
        d.Note(L.Pick("Uwaga: zapomnianego hasła nie da się odzyskać. W następnym kroku dostaniesz klucz awaryjny do wydruku. To wersja testowa, więc zachowaj kopię ważnych plików.", "Note: a forgotten password can’t be recovered. The next step gives you an emergency key to print. This is a test version, so keep a copy of important files."), true);
        var one = d.Field(L.Pick("Hasło", "Password"), true); var two = d.Field(L.Pick("Powtórz hasło", "Repeat password"), true); d.ShowSwitch(L.Pick("Pokaż hasło", "Show password"));
        (PulpitVault Vault, string Recovery)? made = null;
        d.Button(L.Pick("Załóż Sejf", "Create vault"), true, async () =>
        {
            if (Problem(one, two) is { } p) { d.Fail(p); return; }
            string name = L.Pick("Sejf", "Vault"), password = one.Text;
            if (await d.Work(() => made = PulpitVault.Create(view.Store, dir, name, password))) d.Done();
        });
        d.AddCancel(); d.Open(view.FindForm());
        if (made is not { } m) return;
        placed(m.Vault.Dir); view.RefreshAll(); PulpitDialog.ShowRecovery(view.FindForm(), view.Store, Path.GetFileNameWithoutExtension(m.Vault.Dir), m.Recovery); Opened(m.Vault);
    }

    /// <summary>Pokazuje Sejf, a gdy jest zamknięty, najpierw pyta o hasło. false = użytkownik zrezygnował.</summary>
    public bool Open(string dir)
    {
        dir = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dir));
        if (Get(dir) != null) { Touch(); view.OpenVault(dir); return true; }
        PulpitVault? v = null; bool forgot = false;
        using (var d = new PulpitDialog(PulpitVault.Title(dir)))
        {
            var box = d.Field(L.Pick("Hasło", "Password"), true); d.ShowSwitch(L.Pick("Pokaż hasło", "Show password"));
            d.Link(L.Pick("Nie pamiętam hasła", "I forgot the password"), () => { forgot = true; d.Close(); });
            d.Button(L.Pick("Otwórz", "Open"), true, async () =>
            {
                var password = box.Text; if (!await d.Work(() => v = PulpitVault.Open(view.Store, dir, password))) return;
                if (v != null) { d.Done(); return; }
                d.Fail(L.Pick("Nieprawidłowe hasło.", "Wrong password.")); box.SelectAll(); box.Focus();
            });
            d.AddCancel(); d.Open(view.FindForm());
        }
        if (forgot) v = Rescue(dir);
        if (v == null) return false;
        Opened(v); return true;
    }

    private PulpitVault? Rescue(string dir)
    {
        using var d = new PulpitDialog(L.Pick("Otwórz kluczem awaryjnym", "Open with the emergency key")); PulpitVault? v = null;
        var key = d.Field(L.Pick("Klucz awaryjny z wydruku", "Emergency key from the printout"), false, 80);
        var one = d.Field(L.Pick("Nowe hasło", "New password"), true); var two = d.Field(L.Pick("Powtórz hasło", "Repeat password"), true); d.ShowSwitch(L.Pick("Pokaż hasło", "Show password"));
        d.Button(L.Pick("Otwórz", "Open"), true, async () =>
        {
            if (Problem(one, two) is { } p) { d.Fail(p); return; }
            string text = key.Text, password = one.Text; PulpitVault? found = null;
            if (!await d.Work(() => { found = PulpitVault.OpenRecovery(view.Store, dir, text); try { found?.ChangePassword(password); } catch { found!.Dispose(); throw; } })) return;
            if (found == null) { d.Fail(L.Pick("Ten klucz nie pasuje. Sprawdź, czy nie ma literówki.", "This key doesn’t fit. Check it for typos.")); return; }
            v = found; d.Done();
        });
        d.AddCancel(); d.Open(view.FindForm()); return v;
    }

    public void ChangePassword(PulpitVault v)
    {
        using var d = new PulpitDialog(L.Pick("Zmień hasło", "Change password"));
        var now = d.Field(L.Pick("Obecne hasło", "Current password"), true); var one = d.Field(L.Pick("Nowe hasło", "New password"), true); var two = d.Field(L.Pick("Powtórz hasło", "Repeat password"), true); d.ShowSwitch(L.Pick("Pokaż hasło", "Show password"));
        d.Button(L.Pick("Zmień hasło", "Change password"), true, async () =>
        {
            if (Problem(one, two) is { } p) { d.Fail(p); return; }
            string old = now.Text, password = one.Text; bool right = false;
            if (!await d.Work(() => { if (right = v.CheckPassword(old)) v.ChangePassword(password); })) return;
            if (!right) { d.Fail(L.Pick("Nieprawidłowe hasło.", "Wrong password.")); return; }
            d.Done(); view.Toast(L.Pick("Hasło zmienione. Klucz awaryjny działa bez zmian.", "Password changed. The emergency key still works."));
        });
        d.AddCancel(); Touch(); d.Open(view.FindForm()); Touch();
    }

    public void NewRecovery(PulpitVault v)
    {
        string? text = null;
        using (var d = new PulpitDialog(L.Pick("Nowy klucz awaryjny", "New emergency key")))
        {
            d.Note(L.Pick("Poprzedni wydruk przestanie działać.", "The previous printout will stop working.")); var now = d.Field(L.Pick("Hasło", "Password"), true);
            d.Button(L.Pick("Dalej", "Next"), true, async () =>
            {
                var password = now.Text; if (!await d.Work(() => { if (v.CheckPassword(password)) text = v.NewRecovery(); })) return;
                if (text == null) d.Fail(L.Pick("Nieprawidłowe hasło.", "Wrong password.")); else d.Done();
            });
            d.AddCancel(); Touch(); d.Open(view.FindForm());
        }
        if (text != null) PulpitDialog.ShowRecovery(view.FindForm(), view.Store, Path.GetFileNameWithoutExtension(v.Dir), text);
        Touch();
    }

    // ───────── pliki ─────────
    /// <summary>Praca w tle; Sejf nie wyczyści klucza przed jej końcem.</summary>
    private async Task<bool> Run(string message, Action work)
    {
        busy++; Touch(); if (message.Length > 0) view.Toast(message);
        try { await Task.Run(work); if (!disposed && message.Length > 0) view.Toast(""); return !disposed; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { if (!disposed) view.Fail(e); return false; }
        finally { busy--; Touch(); }
    }

    public async void OpenItem(PulpitVault v, PulpitVault.Item item)
    {
        string path = "";
        if (await Run(item.Size > 20_000_000 ? L.Pick("Odszyfrowywanie…", "Decrypting…") : "", () => path = Desk.Open(v, item.Id))) view.OpenFile(path, false);
    }

    public async Task AddAsync(PulpitVault v, string parent, string[] paths)
    {
        var good = paths.Where(p => !PulpitVault.IsVault(p) && PulpitStore.AppIdOf(p) == null).ToList();
        if (good.Count == 0) { view.Toast(L.Pick("Skrótów do programów ani innych Sejfów nie da się tu włożyć.", "Program shortcuts and other vaults can’t be placed here.")); return; }
        var done = new List<(string Path, string Look)>(); Exception? error = null;
        if (!await Run(L.Pick("Szyfrowanie…", "Encrypting…"), () =>
        {
            foreach (var p in good) try { var look = PulpitVault.Snapshot(p); v.Add(p, parent); done.Add((p, look)); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { error = e; }
        })) return;
        view.RefreshAll(); if (error != null) view.Fail(error);
        var own = done.Where(d => view.Store.Owns(d.Path)).ToList();
        if (own.Count == 0) { if (error == null) view.Toast(L.Pick("Zaszyfrowane w Sejfie. Oryginały zostały na swoim miejscu, bez szyfrowania.", "Encrypted in the vault. The originals stay where they were, unencrypted.")); return; }
        if (!view.Ask(L.Pick("Pliki są już w Sejfie. Usunąć na zawsze ich niezaszyfrowane oryginały z Pulpitu ({0})? Jeśli były na Dysku Google, trafią tam do kosza, który Google opróżnia po 30 dniach.", "The files are now in the vault. Permanently delete their unencrypted originals from the desktop ({0})? If they were on Google Drive, they go to its trash, which Google empties after 30 days."), own.Count)) return;
        int changed = 0;
        await Run("", () => { foreach (var (path, look) in own) if (PulpitVault.Snapshot(path) == look) view.Store.Erase(path); else changed++; });
        if (disposed) return;
        view.RefreshAll(); if (changed > 0) view.Toast(L.Pick("Oryginał zmienił się w trakcie szyfrowania, więc został na Pulpicie.", "The original changed during encryption, so it was kept on the desktop."));
    }

    /// <summary>Odszyfrowane kopie w zwykłym folderze Pulpitu; w Sejfie wszystko zostaje.</summary>
    public async Task<List<string>> ExtractAsync(PulpitVault v, IEnumerable<string> ids, string dir)
    {
        var done = new List<string>(); await Run(L.Pick("Odszyfrowywanie…", "Decrypting…"), () => { foreach (var id in ids) done.Add(v.Extract(id, dir)); });
        if (!disposed) { view.RefreshAll(); if (done.Count > 0) view.Toast(L.Pick("Na Pulpicie jest teraz niezaszyfrowana kopia.", "There is now an unencrypted copy on the desktop.")); }
        return done;
    }

    public async void Delete(PulpitVault v, string[] ids)
    {
        if (ids.Length == 0 || !view.Ask(L.Pick("Usunąć na zawsze z Sejfu zaznaczone elementy ({0})? Tego nie da się cofnąć.", "Permanently delete the selected items ({0}) from the vault? This can’t be undone."), ids.Length)) return;
        await Run("", () => { foreach (var id in ids) v.Delete(id); }); if (!disposed) view.RefreshAll();
    }

    public void PickFiles(PulpitVault v, string parent)
    {
        using var dialog = new OpenFileDialog { Multiselect = true, InitialDirectory = view.Store.Root };
        if (dialog.ShowDialog(view.FindForm()) == DialogResult.OK) _ = AddAsync(v, parent, dialog.FileNames);
    }
}
