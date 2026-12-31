using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Paker.Desktop;

namespace Paker.Menedzer.Linux;

/// <summary>Sejfy na Pulpicie: otwieranie hasłem, samoczynne zamykanie, dodawanie plików i pilnowanie kopii otwartych w innych programach. To samo co PulpitVaults na Windows.</summary>
internal sealed class PulpitSejfy : IDisposable
{
    public static readonly int[] Minutes = { 1, 5, 15, 60 };
    private readonly Pulpit view; private VaultDesk? desk;
    private readonly Dictionary<string, PulpitVault> open = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Zamknięte dla użytkownika, ale jakiś program trzyma jeszcze plik: klucz czeka tylko po to, żeby zapisać zmiany.</summary>
    private readonly List<PulpitVault> leaving = new();
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(2) };
    private DateTime used = DateTime.UtcNow, swept = DateTime.UtcNow, last = DateTime.UtcNow, asked = DateTime.UtcNow; private int busy, damaged; private bool ticking, disposed;

    public PulpitSejfy(Pulpit view)
    {
        this.view = view; try { _ = Desk; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        timer.Tick += (_, _) => Tick(); timer.Start();
    }

    // poza Pulpitem, więc nigdy nie trafia na Dysk Google; prawa 700, więc inni użytkownicy komputera go nie odczytają
    private VaultDesk Desk { get { if (desk != null) return desk; var dir = Path.Combine(Store.Data, "sejf-otwarte"); Directory.CreateDirectory(Store.Data); Directory.CreateDirectory(dir, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute); return desk = new VaultDesk(dir); } }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true; timer.Stop(); foreach (var v in open.Values.Concat(leaving)) { Settle(v); v.Dispose(); } open.Clear(); leaving.Clear();
    }

    public void Touch() => used = DateTime.UtcNow;
    public PulpitVault? Get(string dir) => open.GetValueOrDefault(dir);
    private int Outside(PulpitVault v) => desk?.Count(v.Id) ?? 0;
    private void Settle(PulpitVault v) { try { if (Outside(v) > 0) desk!.Close(v); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }

    /// <summary>Gdy plik z Sejfu jest otwarty w innym programie, liczy się praca na całym komputerze, a nie tylko w oknie Sejfu – inaczej Sejf zamknąłby się w trakcie pisania.</summary>
    private bool Expired(PulpitVault v)
    {
        var limit = TimeSpan.FromMinutes(view.Set.VaultMinutes); var quiet = DateTime.UtcNow - used;
        if (Outside(v) == 0) return quiet >= limit;
        return Czuwanie.Idle() is { } idle ? idle >= limit : quiet >= (limit > TimeSpan.FromHours(1) ? limit : TimeSpan.FromHours(1)); // Wayland: nie wiemy, czy ktoś pisze
    }

    private async void Tick()
    {
        if (ticking || disposed) return;
        ticking = true; var now = DateTime.UtcNow; bool slept = now - last > TimeSpan.FromSeconds(60); last = now;
        try
        {
            if (slept) view.Away(); // komputer był uśpiony
            if ((open.Count > 0 || view.Pin.On) && now - asked > TimeSpan.FromSeconds(10)) { asked = now; if (await Czuwanie.Locked()) view.Away(); if (disposed) return; }
            foreach (var v in open.Values.ToList())
            {
                if (!Directory.Exists(v.Dir)) { Lock(v.Dir); continue; }
                if (Outside(v) > 0)
                {
                    var (saved, _) = await Task.Run(() => desk!.Save(v)); if (disposed) return;
                    if (saved > 0) { Touch(); view.RefreshAll(); view.Toast(L.Pick("Zmiany zapisane w Sejfie.", "Changes saved in the vault.")); }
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
            if (desk != null && now - swept > TimeSpan.FromSeconds(30)) { swept = now; var ids = open.Values.Concat(leaving).Select(v => v.Id).ToHashSet(); await Task.Run(() => desk.Sweep(ids.Contains)); }
            if (!disposed && view.Pin.On && (Czuwanie.Idle() ?? now - view.Used) > TimeSpan.FromMinutes(10)) view.LockPin();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        finally { ticking = false; }
    }

    /// <summary>Zamyka Sejf od razu. Klucz znika z pamięci, gdy skończy się trwające szyfrowanie i inne programy oddadzą pliki.</summary>
    public void Lock(string dir)
    {
        if (!open.Remove(dir, out var v)) return;
        Settle(v); int left = Outside(v); if (busy == 0 && left == 0) v.Dispose(); else leaving.Add(v);
        view.VaultClosed(dir);
        if (left > 0) view.Toast(L.Pick("Sejf zamknięty. Plik otwarty w innym programie zostanie zaszyfrowany, gdy go tam zamkniesz.", "The vault is closed. A file still open in another program will be encrypted once you close it there."));
    }

    public void LockAll() { foreach (var dir in open.Keys.ToList()) Lock(dir); }
    /// <summary>Przed przeniesieniem, zmianą nazwy albo wyrzuceniem folderu z Sejfem.</summary>
    public void LockUnder(IEnumerable<string> paths) { foreach (var p in paths) foreach (var dir in open.Keys.Where(d => (d + "/").StartsWith(p + "/", StringComparison.OrdinalIgnoreCase)).ToList()) Lock(dir); }
    /// <summary>Czy można zamknąć program: false, gdy odszyfrowana kopia jest nadal otwarta gdzie indziej albo trwa szyfrowanie.</summary>
    public bool ReadyToExit() { LockAll(); foreach (var v in leaving) Settle(v); return busy == 0 && leaving.All(v => Outside(v) == 0); }

    /// <summary>Zmiany z Dysku. W trakcie synchronizacji folder jest w połowie drogi, więc czekamy na jej koniec.</summary>
    public void Scan()
    {
        if (view.Cloud?.Now == PulpitChmura.Mood.Working) return;
        int bad = 0; foreach (var v in open.Values) try { v.Scan(); bad += v.Damaged; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        if (bad > damaged) view.Toast(L.Pick("Uszkodzone wpisy w Sejfie: {0}. Nie usuwaj ich, wcześniejsza wersja może być na Dysku Google.", "Damaged entries in the vault: {0}. Don’t delete them, an earlier version may be on Google Drive.").Replace("{0}", bad.ToString()));
        damaged = bad;
    }

    // ───────── zakładanie i otwieranie ─────────
    private void Opened(PulpitVault v) { open[v.Dir] = v; Touch(); view.OpenVaultWindow(v.Dir); view.RefreshAll(); }
    private static string? Problem(TextBox one, TextBox two) => (one.Text ?? "").Length < PulpitVault.MinPassword ? L.Pick("Hasło musi mieć co najmniej 8 znaków. Najlepiej kilka przypadkowych słów.", "The password must have at least 8 characters. A few random words work best.")
        : one.Text != two.Text ? L.Pick("Hasła nie są takie same.", "The passwords don’t match.") : null;
    private static string Show => L.Pick("Pokaż hasło", "Show password");

    public async Task Create(string dir, Action<string> placed)
    {
        if (view.Owner is not { } owner) return;
        var d = view.Track(new Okienko(L.Pick("Nowy Sejf", "New vault"))); (PulpitVault Vault, string Recovery)? made = null;
        d.Note(L.Pick("Pliki w Sejfie są szyfrowane na tym komputerze i na Dysku Google. Otworzysz je tylko hasłem albo kluczem awaryjnym.", "Files in the vault are encrypted on this computer and on Google Drive. They open only with the password or the emergency key."));
        d.Note(L.Pick("Uwaga: zapomnianego hasła nie da się odzyskać. W następnym kroku dostaniesz klucz awaryjny do wydruku. To wersja testowa, więc zachowaj kopię ważnych plików.", "Note: a forgotten password can’t be recovered. The next step gives you an emergency key to print. This is a test version, so keep a copy of important files."), true);
        var one = d.Field(L.Pick("Hasło", "Password"), true); var two = d.Field(L.Pick("Powtórz hasło", "Repeat password"), true); d.ShowSwitch(Show); d.AddCancel();
        d.Button(L.Pick("Załóż Sejf", "Create vault"), true, async () =>
        {
            if (Problem(one, two) is { } p) { d.Fail(p); return; }
            string name = L.Pick("Sejf", "Vault"), password = one.Text!; if (await d.Work(() => made = PulpitVault.Create(view.Files, dir, name, password))) d.Done();
        });
        await d.Open(owner); if (made is not { } m) return;
        placed(m.Vault.Dir); view.RefreshAll(); await Recovery(Path.GetFileNameWithoutExtension(m.Vault.Dir), m.Recovery); if (disposed || view.PinLocked) m.Vault.Dispose(); else Opened(m.Vault);
    }

    /// <summary>Pokazuje Sejf, a gdy jest zamknięty, najpierw pyta o hasło. false = użytkownik zrezygnował.</summary>
    public async Task<bool> Open(string dir)
    {
        if (Get(dir) != null) { Touch(); view.OpenVaultWindow(dir); return true; }
        if (view.Owner is not { } owner) return false;
        PulpitVault? v = null; bool forgot = false; var d = view.Track(new Okienko(PulpitVault.Title(dir))); var box = d.Field(L.Pick("Hasło", "Password"), true); d.ShowSwitch(Show);
        d.Link(L.Pick("Nie pamiętam hasła", "I forgot the password"), () => { forgot = true; d.Close(); }); d.AddCancel();
        d.Button(L.Pick("Otwórz", "Open"), true, async () =>
        {
            var password = box.Text ?? ""; if (!await d.Work(() => v = PulpitVault.Open(view.Files, dir, password))) return;
            if (v != null) { d.Done(); return; }
            d.Fail(L.Pick("Nieprawidłowe hasło.", "Wrong password.")); box.SelectAll(); box.Focus();
        });
        await d.Open(owner); if (forgot) v = await Rescue(dir, owner);
        if (v == null) return false;
        if (disposed || view.PinLocked) { v.Dispose(); return false; }
        Opened(v); return true;
    }

    private async Task<PulpitVault?> Rescue(string dir, Window owner)
    {
        var d = view.Track(new Okienko(L.Pick("Otwórz kluczem awaryjnym", "Open with the emergency key"))); PulpitVault? v = null; var key = d.Field(L.Pick("Klucz awaryjny z wydruku", "Emergency key from the printout"), false, 80);
        var one = d.Field(L.Pick("Nowe hasło", "New password"), true); var two = d.Field(L.Pick("Powtórz hasło", "Repeat password"), true); d.ShowSwitch(Show); d.AddCancel();
        d.Button(L.Pick("Otwórz", "Open"), true, async () =>
        {
            if (Problem(one, two) is { } p) { d.Fail(p); return; }
            string text = key.Text ?? "", password = one.Text!; PulpitVault? found = null;
            if (!await d.Work(() => { found = PulpitVault.OpenRecovery(view.Files, dir, text); try { found?.ChangePassword(password); } catch { found!.Dispose(); throw; } })) return;
            if (found == null) { d.Fail(L.Pick("Ten klucz nie pasuje. Sprawdź, czy nie ma literówki.", "This key doesn’t fit. Check it for typos.")); return; }
            v = found; d.Done();
        });
        await d.Open(owner); return v;
    }

    public async Task ChangePassword(PulpitVault v)
    {
        if (view.Owner is not { } owner) return; var d = view.Track(new Okienko(L.Pick("Zmień hasło", "Change password")));
        var now = d.Field(L.Pick("Obecne hasło", "Current password"), true); var one = d.Field(L.Pick("Nowe hasło", "New password"), true); var two = d.Field(L.Pick("Powtórz hasło", "Repeat password"), true); d.ShowSwitch(Show); d.AddCancel();
        d.Button(L.Pick("Zmień hasło", "Change password"), true, async () =>
        {
            if (Problem(one, two) is { } p) { d.Fail(p); return; }
            string old = now.Text ?? "", password = one.Text!; bool right = false; if (!await d.Work(() => { if (right = v.CheckPassword(old)) v.ChangePassword(password); })) return;
            if (!right) { d.Fail(L.Pick("Nieprawidłowe hasło.", "Wrong password.")); return; }
            d.Done(); view.Toast(L.Pick("Hasło zmienione. Klucz awaryjny działa bez zmian.", "Password changed. The emergency key still works."));
        });
        Touch(); await d.Open(owner); Touch();
    }

    public async Task NewRecovery(PulpitVault v)
    {
        if (view.Owner is not { } owner) return; string? text = null; var d = view.Track(new Okienko(L.Pick("Nowy klucz awaryjny", "New emergency key")));
        d.Note(L.Pick("Poprzedni wydruk przestanie działać.", "The previous printout will stop working.")); var now = d.Field(L.Pick("Hasło", "Password"), true); d.AddCancel();
        d.Button(L.Pick("Dalej", "Next"), true, async () =>
        {
            var password = now.Text ?? ""; if (!await d.Work(() => { if (v.CheckPassword(password)) text = v.NewRecovery(); })) return;
            if (text == null) d.Fail(L.Pick("Nieprawidłowe hasło.", "Wrong password.")); else d.Done();
        });
        Touch(); await d.Open(owner); if (text != null) await Recovery(Path.GetFileNameWithoutExtension(v.Dir), text); Touch();
    }

    /// <summary>Klucz pokazuje się tylko raz, więc okna nie da się zamknąć, dopóki użytkownik nie potwierdzi, że go ma.</summary>
    private async Task Recovery(string vault, string key)
    {
        if (view.Owner is not { } owner) return; var title = L.Pick("Klucz awaryjny do Sejfu", "Emergency key for the vault"); var d = new Okienko(title); // celowo bez Track: blokada ekranu nie może zabrać jedynego klucza
        d.Note(L.Pick("To jedyny ratunek, gdy zapomnisz hasła. Wydrukuj go i schowaj poza komputerem. Nikt inny, także PakerSoft, nie otworzy Sejfu za Ciebie.", "This is the only way in if you forget the password. Print it and keep it away from the computer. No one else, including PakerSoft, can open the vault for you."));
        d.Put(new SelectableTextBlock { Text = key[..19] + "\n" + key[20..], FontFamily = new FontFamily("monospace"), FontSize = 18, FontWeight = FontWeight.Bold, TextAlignment = TextAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8) });
        var sure = d.Check(L.Pick("Mam ten klucz zapisany poza tym komputerem", "I have this key saved away from this computer")); d.Hold = () => L.Pick("Najpierw zapisz klucz i zaznacz potwierdzenie.", "First save the key and tick the confirmation.");
        var text = string.Join("\n\n", title, vault + "  ·  " + L.Date(DateTime.Now), key, L.Pick("Aby otworzyć Sejf bez hasła: Pulpit Paker → Sejf → „Nie pamiętam hasła”.", "To open the vault without the password: Paker Desktop → vault → “I forgot the password”."), L.Pick("Kto ma ten klucz i pliki Sejfu, otworzy go bez hasła.", "Anyone who has this key and the vault files can open it without the password.")) + "\n";
        d.Button(L.Pick("Drukuj…", "Print…"), false, async () =>
        {
            try
            {
                using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("lp") { ArgumentList = { "-t", title, "-" }, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false })!;
                await p.StandardInput.WriteAsync(text); p.StandardInput.Close(); await p.WaitForExitAsync(); if (p.ExitCode != 0) throw new IOException("lp");
            }
            catch (Exception e) when (e is IOException or System.ComponentModel.Win32Exception) { d.Fail(L.Pick("Nie udało się wydrukować. Przepisz klucz ręcznie albo zapisz go do pliku.", "Printing failed. Copy the key by hand or save it to a file.")); }
        });
        d.Button(L.Pick("Zapisz do pliku…", "Save to a file…"), false, async () =>
        {
            var file = await d.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions { SuggestedFileName = title + ".txt", DefaultExtension = "txt" }); if (file?.TryGetLocalPath() is not { } path) return;
            // z Pulpitu Paker klucz trafiłby na Dysk Google razem z Sejfem
            if (view.Files.Owns(path)) { d.Fail(L.Pick("Nie zapisuj klucza na Pulpicie Paker, obok Sejfu. Wybierz inne miejsce, najlepiej pendrive.", "Don’t save the key on Paker Desktop next to the vault. Choose another place, ideally a USB stick.")); return; }
            try { await File.WriteAllTextAsync(path, text); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { d.Fail(Pulpit.Explain(e)); }
        });
        var ok = d.Button(L.Pick("Gotowe", "Done"), true, d.Done); ok.IsEnabled = false; sure.IsCheckedChanged += (_, _) => ok.IsEnabled = sure.IsChecked == true; await d.Open(owner);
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
        string path = ""; if (!await Run(item.Size > 20_000_000 ? L.Pick("Odszyfrowywanie…", "Decrypting…") : "", () => path = Desk.Open(v, item.Id))) return;
        try { view.OpenFile(path); } catch (Exception e) { view.Fail(e); }
    }

    public async Task AddAsync(PulpitVault v, string parent, IReadOnlyList<string> paths)
    {
        var good = paths.Where(p => !PulpitVault.IsVault(p) && PulpitStore.AppIdOf(p) == null).ToList();
        if (good.Count == 0) { view.Toast(L.Pick("Skrótów do programów ani innych Sejfów nie da się tu włożyć.", "Program shortcuts and other vaults can’t be placed here.")); return; }
        var done = new List<(string Path, string Look)>(); Exception? error = null;
        if (!await Run(L.Pick("Szyfrowanie…", "Encrypting…"), () => { foreach (var p in good) try { var look = PulpitVault.Snapshot(p); v.Add(p, parent); done.Add((p, look)); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { error = e; } })) return;
        view.RefreshAll(); if (error != null) view.Fail(error);
        var own = done.Where(d => view.Files.Owns(d.Path)).ToList();
        if (own.Count == 0) { if (error == null) view.Toast(L.Pick("Zaszyfrowane w Sejfie. Oryginały zostały na swoim miejscu, bez szyfrowania.", "Encrypted in the vault. The originals stay where they were, unencrypted.")); return; }
        if (!await view.Ask(L.Pick("Pliki są już w Sejfie. Usunąć na zawsze ich niezaszyfrowane oryginały z Pulpitu ({0})? Jeśli były na Dysku Google, trafią tam do kosza, który Google opróżnia po 30 dniach.", "The files are now in the vault. Permanently delete their unencrypted originals from the desktop ({0})? If they were on Google Drive, they go to its trash, which Google empties after 30 days.").Replace("{0}", own.Count.ToString()), L.Pick("Usuń na zawsze", "Delete permanently"))) return;
        int changed = 0; await Run("", () => { foreach (var (path, look) in own) if (PulpitVault.Snapshot(path) == look) view.Files.Erase(path); else changed++; });
        if (disposed) return;
        view.RefreshAll(); if (changed > 0) view.Toast(L.Pick("Oryginał zmienił się w trakcie szyfrowania, więc został na Pulpicie.", "The original changed during encryption, so it was kept on the desktop."));
    }

    /// <summary>Odszyfrowane kopie w zwykłym folderze Pulpitu; w Sejfie wszystko zostaje.</summary>
    public async Task ExtractAsync(PulpitVault v, IReadOnlyList<string> ids, string dir)
    {
        int done = 0; await Run(L.Pick("Odszyfrowywanie…", "Decrypting…"), () => { foreach (var id in ids) { v.Extract(id, dir); done++; } }); if (disposed) return;
        view.RefreshAll(); if (done > 0) view.Toast(L.Pick("Na Pulpicie jest teraz niezaszyfrowana kopia.", "There is now an unencrypted copy on the desktop."));
    }

    public async Task Delete(PulpitVault v, IReadOnlyList<string> ids)
    {
        if (ids.Count == 0 || !await view.Ask(L.Pick("Usunąć na zawsze z Sejfu zaznaczone elementy ({0})? Tego nie da się cofnąć.", "Permanently delete the selected items ({0}) from the vault? This can’t be undone.").Replace("{0}", ids.Count.ToString()), L.Pick("Usuń na zawsze", "Delete permanently"))) return;
        await Run("", () => { foreach (var id in ids) v.Delete(id); }); if (!disposed) view.RefreshAll();
    }
}
