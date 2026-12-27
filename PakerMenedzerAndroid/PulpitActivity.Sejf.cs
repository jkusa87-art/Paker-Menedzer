using System.Text;
using Android.App;
using Android.Content;
using Android.Graphics;
using Android.Text;
using Android.Views;
using Android.Widget;
using Paker.Desktop;
using Path = System.IO.Path;
using Uri = Android.Net.Uri;

namespace PakerMenedzer.Droid;

/// <summary>Sejf na Androidzie: zakładanie, otwieranie, pliki w środku i klucz awaryjny.</summary>
public sealed partial class PulpitActivity
{
    private string node = "";           // folder w otwartym Sejfie; „” = wierzch
    private string pickInto = "";       // Id Sejfu, do którego wybierane są pliki; „” = zwykły Pulpit
    private string[]? savingText;       // klucz awaryjny czekający na wybór miejsca zapisu
    private PulpitSejf Sejf => link.Sejf; private PulpitVault? V => link.Sejf.Current;

    // ───────── okna, które muszą zniknąć przy zablokowaniu ─────────
    private readonly List<(Dialog Window, Action? Before)> open = new();
    private void Track(Dialog d, Action? before = null) { open.Add((d, before)); d.DismissEvent += (_, _) => open.RemoveAll(o => o.Window == d); }
    private void CloseWindows() { foreach (var (d, before) in open.ToList()) { before?.Invoke(); d.Dismiss(); } }

    /// <summary>Zawartość nie trafia na zrzuty ekranu ani na podgląd ostatnich aplikacji.</summary>
    private static void Private(Window? w, bool on = true)
    {
#if !PULPIT_TEST
        if (on) w?.AddFlags(WindowManagerFlags.Secure); else w?.ClearFlags(WindowManagerFlags.Secure);
#endif
    }

    // ───────── okno z polami, które zostaje otwarte przy błędzie ─────────
    /// <param name="go">dostaje wpisane teksty; null = gotowe, inaczej komunikat błędu</param>
    private void Form(string head, string about, (string Hint, bool Secret, bool Digits)[] fields, string yes, Func<string[], Task<string?>> go, (string Text, Action Run)? extra = null)
    {
        var box = new LinearLayout(this) { Orientation = Orientation.Vertical }; box.SetPadding(D(24), D(8), D(24), 0); if (about.Length > 0) box.AddView(Ui.Label(this, about, 14, Ui.Muted));
        var edits = new List<EditText>(); bool shown = false;
        void Look() { foreach (var (e, f) in edits.Zip(fields)) if (f.Secret) { int at = e.SelectionStart; e.TransformationMethod = shown ? null : Android.Text.Method.PasswordTransformationMethod.Instance; e.SetSelection(Math.Clamp(at, 0, e.Text?.Length ?? 0)); } }
        foreach (var f in fields)
        {
            var e = new EditText(this) { Hint = f.Hint }; e.SetSingleLine(true); e.SetTextColor(Ui.Ink); e.SetHintTextColor(Ui.Muted); e.SetTextSize(Android.Util.ComplexUnitType.Sp, 16);
            e.InputType = f.Digits ? InputTypes.ClassNumber | InputTypes.NumberVariationPassword : f.Secret ? InputTypes.ClassText | InputTypes.TextVariationPassword : InputTypes.ClassText | InputTypes.TextFlagCapCharacters | InputTypes.TextFlagNoSuggestions; e.Typeface = Typeface.Default;
            e.ImeOptions = (edits.Count + 1 < fields.Length ? Android.Views.InputMethods.ImeAction.Next : Android.Views.InputMethods.ImeAction.Done) | (Android.Views.InputMethods.ImeAction)0x1000000; // klawiatura ma się tego nie uczyć
            edits.Add(e); box.AddView(e);
        }
        var error = Ui.Label(this, "", 14, Ui.Notice, true); error.SetPadding(0, D(6), 0, 0); error.Visibility = ViewStates.Gone;
        void Status(string text) { error.Text = text; error.Visibility = text.Length > 0 ? ViewStates.Visible : ViewStates.Gone; }
        if (fields.Any(f => f.Secret)) { var show = new CheckBox(this) { Text = L.Pick("Pokaż hasło", "Show password") }; if (fields.Any(f => f.Digits)) show.Text = L.Pick("Pokaż", "Show"); show.SetTextColor(Ui.Ink); show.CheckedChange += (_, e) => { shown = e.IsChecked; Look(); }; box.AddView(show); }
        box.AddView(error); var scroll = new ScrollView(this); scroll.AddView(box);
        var b = Dialog().SetTitle(head)!.SetView(scroll)!.SetPositiveButton(yes, (_, _) => { })!.SetNegativeButton(L.S("cancel"), (_, _) => { })!; if (extra is { } x) b.SetNeutralButton(x.Text, (_, _) => x.Run());
        var d = b.Create()!; d.SetCanceledOnTouchOutside(false); foreach (var e in edits) PakerKlawiatura.Attach(this, e, d.Window); Private(d.Window); d.Show(); PakerPilot.Attach(d.Window); Track(d);
        var ok = d.GetButton((int)DialogButtonType.Positive)!; bool working = false;
        async void Run()
        {
            if (working) return;
            working = true; ok.Enabled = false; Status(L.Pick("Chwila…", "One moment…"));
            string? problem; try { problem = await go(edits.Select(e => e.Text ?? "").ToArray()); } catch (Exception e) when (e is IOException or UnauthorizedAccessException or OutOfMemoryException) { problem = PulpitLink.Explain(e); }
            working = false; if (!d.IsShowing) return;
            if (problem == null) { d.Dismiss(); return; }
            ok.Enabled = true; Status(problem); edits[0].RequestFocus(); edits[0].SelectAll();
        }
        ok.SetOnClickListener(new Clicked(Run)); // zwykła obsługa przycisku zamknęłaby okno także przy błędzie
        // także Enter z prawdziwej klawiatury (bez numeru akcji): dalej, a z ostatniego pola – zatwierdź
        for (int i = 0; i < edits.Count; i++)
        {
            var next = i + 1 < edits.Count ? edits[i + 1] : null;
            edits[i].EditorAction += (_, e) => { e.Handled = e.ActionId is Android.Views.InputMethods.ImeAction.Next or Android.Views.InputMethods.ImeAction.Done || e.Event is { Action: KeyEventActions.Down, RepeatCount: 0 }; if (!e.Handled) return; if (next != null) next.RequestFocus(); else Run(); };
        }
        edits[0].RequestFocus(); d.Window?.SetSoftInputMode(SoftInput.StateVisible | SoftInput.AdjustResize);
    }
    private sealed class Clicked : Java.Lang.Object, View.IOnClickListener { private readonly Action run; public Clicked(Action run) => this.run = run; public void OnClick(View? v) => run(); }

    private static string? PasswordProblem(string one, string two) => one.Length < PulpitVault.MinPassword ? L.Pick("Hasło musi mieć co najmniej 8 znaków. Najlepiej kilka przypadkowych słów.", "The password must have at least 8 characters. A few random words work best.")
        : one != two ? L.Pick("Hasła nie są takie same.", "The passwords don’t match.") : null;
    private static (string, bool, bool) Secret(string hint) => (hint, true, false);

    // ───────── zakładanie i otwieranie ─────────
    private void NewVault(Action<PulpitVault>? then = null) => Form(L.Pick("Nowy Sejf", "New vault"),
        L.Pick("Pliki w Sejfie są szyfrowane na tym urządzeniu i na Dysku Google. Otworzysz je tylko hasłem albo kluczem awaryjnym, także w Menedżerze na Windows.", "Files in the vault are encrypted on this device and on Google Drive. They open only with the password or the emergency key, also in the manager on Windows.")
        + "\n\n" + L.Pick("Uwaga: zapomnianego hasła nie da się odzyskać. W następnym kroku dostaniesz klucz awaryjny. To wersja testowa, więc zachowaj kopię ważnych plików.", "Note: a forgotten password can’t be recovered. The next step gives you an emergency key. This is a test version, so keep a copy of important files."),
        new[] { Secret(L.Pick("Hasło", "Password")), Secret(L.Pick("Powtórz hasło", "Repeat password")) }, L.Pick("Załóż Sejf", "Create vault"), async t =>
        {
            if (PasswordProblem(t[0], t[1]) is { } p) return p;
            var name = L.Pick("Sejf", "Vault"); var made = await Sejf.Run(() => PulpitVault.Create(Store, Store.Root, name, t[0])); link.Soon();
            ShowRecovery(Path.GetFileNameWithoutExtension(made.Vault.Dir), made.Recovery, () => { Enter(made.Vault); then?.Invoke(made.Vault); }); return null;
        });

    private void OpenVault(string path, Action<PulpitVault>? then = null) => Form(PulpitVault.Title(path), "", new[] { Secret(L.Pick("Hasło", "Password")) }, L.Pick("Otwórz", "Open"), async t =>
    {
        var v = await Sejf.Run(() => PulpitVault.Open(Store, path, t[0])); if (v == null) return L.Pick("Nieprawidłowe hasło.", "Wrong password.");
        if (IsDestroyed || link.Locked) { v.Dispose(); return null; }
        Enter(v); then?.Invoke(v); return null;
    }, (L.Pick("Nie pamiętam hasła", "I forgot the password"), () => Rescue(path)));

    private void Rescue(string path) => Form(L.Pick("Otwórz kluczem awaryjnym", "Open with the emergency key"), "", new[] { (L.Pick("Klucz awaryjny z wydruku", "Emergency key from the printout"), false, false), Secret(L.Pick("Nowe hasło", "New password")), Secret(L.Pick("Powtórz hasło", "Repeat password")) }, L.Pick("Otwórz", "Open"), async t =>
    {
        if (PasswordProblem(t[1], t[2]) is { } p) return p;
        var v = await Sejf.Run(() => { var found = PulpitVault.OpenRecovery(Store, path, t[0]); try { found?.ChangePassword(t[1]); } catch { found!.Dispose(); throw; } return found; });
        if (v == null) return L.Pick("Ten klucz nie pasuje. Sprawdź, czy nie ma literówki.", "This key doesn’t fit. Check it for typos.");
        link.Soon(); if (IsDestroyed || link.Locked) { v.Dispose(); return null; }
        Enter(v); return null;
    });

    private void Enter(PulpitVault v)
    {
        trash = false; dir = Path.GetDirectoryName(v.Dir)!; node = ""; Sejf.Enter(v); Private(Window); Fill(); Reload();
    }

    private void OnVaultClosed(bool alone)
    {
        node = ""; if (IsDestroyed) return;
        CloseWindows(); Private(Window, link.Pin.On); Fill(); Reload(); link.Soon();
        if (alone && front && !link.Locked) Say(L.Pick("Sejf zamknął się po bezczynności.", "The vault closed after inactivity."));
    }
    private void OnVaultChanged() { if (IsDestroyed) return; Reload(); link.Soon(); Say(L.Pick("Zmiany zapisane w Sejfie.", "Changes saved in the vault.")); }

    /// <summary>Klucz pokazuje się tylko raz, więc okno znika dopiero po potwierdzeniu.</summary>
    private void ShowRecovery(string vault, string key, Action? then = null)
    {
        var title = L.Pick("Klucz awaryjny do Sejfu", "Emergency key for the vault"); var box = new LinearLayout(this) { Orientation = Orientation.Vertical }; box.SetPadding(D(24), D(8), D(24), 0);
        box.AddView(Ui.Label(this, L.Pick("To jedyny ratunek, gdy zapomnisz hasła. Przepisz go na kartkę albo zapisz poza tym urządzeniem. Nikt inny, także PakerSoft, nie otworzy Sejfu za Ciebie.", "This is the only way in if you forget the password. Write it down on paper or save it away from this device. No one else, including PakerSoft, can open the vault for you."), 14, Ui.Ink));
        var text = Ui.Label(this, key[..19] + "\n" + key[20..], 19, Ui.Ink, true); text.Typeface = Typeface.Monospace; text.Gravity = GravityFlags.Center; text.SetTextIsSelectable(true); text.Background = Ui.Round(this, Ui.Bg, 10, Ui.Line); text.SetPadding(D(8), D(12), D(8), D(12));
        box.AddView(text, Ui.Lp(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent, 0, 0, 12, 0, 8, this));
        var sure = new CheckBox(this) { Text = L.Pick("Mam ten klucz zapisany poza tym urządzeniem", "I have this key saved away from this device") }; sure.SetTextColor(Ui.Ink); box.AddView(sure); var scroll = new ScrollView(this); scroll.AddView(box);
        var d = Dialog().SetTitle(title)!.SetView(scroll)!.SetCancelable(false)!.SetPositiveButton(L.Pick("Gotowe", "Done"), (_, _) => { if (!IsDestroyed) then?.Invoke(); })!.SetNeutralButton(L.Pick("Zapisz do pliku…", "Save to a file…"), (_, _) => { })!.Create()!;
        Private(d.Window); d.Show(); PakerPilot.Attach(d.Window); var ok = d.GetButton((int)DialogButtonType.Positive)!; ok.Enabled = false; sure.CheckedChange += (_, e) => ok.Enabled = e.IsChecked;
        d.GetButton((int)DialogButtonType.Neutral)!.SetOnClickListener(new Clicked(() =>
        {
            savingText = new[] { title, vault + "  ·  " + DateTime.Now.ToString("d"), key, L.Pick("Aby otworzyć Sejf bez hasła: Pulpit Paker → Sejf → „Nie pamiętam hasła”.", "To open the vault without the password: Paker Desktop → vault → “I forgot the password”."), L.Pick("Kto ma ten klucz i pliki Sejfu, otworzy go bez hasła.", "Anyone who has this key and the vault files can open it without the password.") };
            var i = new Intent(Intent.ActionCreateDocument); i.AddCategory(Intent.CategoryOpenable); i.SetType("text/plain"); i.PutExtra(Intent.ExtraTitle, title + ".txt"); Picker(i, SaveKey);
        }));
    }

    // ───────── menu ─────────
    private void VaultMenu()
    {
        if (V is not { } v) return;
        Menu(PulpitVault.Title(v.Dir), (L.Pick("Zamykaj po bezczynności", "Close after inactivity") + ": " + Sejf.Minutes + " min", () => Menu(L.Pick("Zamykaj po bezczynności", "Close after inactivity"), PulpitSejf.Choices.Select(m => ((string, Action)?)((m == Sejf.Minutes ? "☑ " : "☐ ") + m + " min", () => { Sejf.Minutes = m; Fill(); })).ToArray())),
            (L.Pick("Zmień hasło", "Change password") + "…", () => Form(L.Pick("Zmień hasło", "Change password"), "", new[] { Secret(L.Pick("Obecne hasło", "Current password")), Secret(L.Pick("Nowe hasło", "New password")), Secret(L.Pick("Powtórz hasło", "Repeat password")) }, L.Pick("Zmień hasło", "Change password"), async t =>
            {
                if (PasswordProblem(t[1], t[2]) is { } p) return p;
                if (!await Sejf.Run(() => { bool right = v.CheckPassword(t[0]); if (right) v.ChangePassword(t[1]); return right; })) return L.Pick("Nieprawidłowe hasło.", "Wrong password.");
                link.Soon(); Say(L.Pick("Hasło zmienione. Klucz awaryjny działa bez zmian.", "Password changed. The emergency key still works.")); return null;
            })),
            (L.Pick("Nowy klucz awaryjny", "New emergency key") + "…", () => Form(L.Pick("Nowy klucz awaryjny", "New emergency key"), L.Pick("Poprzedni wydruk przestanie działać.", "The previous printout will stop working."), new[] { Secret(L.Pick("Hasło", "Password")) }, L.Pick("Dalej", "Next"), async t =>
            {
                var key = await Sejf.Run(() => v.CheckPassword(t[0]) ? v.NewRecovery() : null); if (key == null) return L.Pick("Nieprawidłowe hasło.", "Wrong password.");
                link.Soon(); ShowRecovery(Path.GetFileNameWithoutExtension(v.Dir), key); return null;
            })));
    }

    private void VaultNew()
    {
        if (V is not { } v) return;
        var folder = L.Pick("Nowy folder", "New folder"); var text = L.Pick("Plik tekstowy", "Text file");
        (string, Action)? Doc(string name, PulpitStore.DocKind kind) => (name, () => AskName(name, name, n => Inside(v, () => v.Add(new MemoryStream(PulpitDocs.Empty(kind)), n.EndsWith(PulpitStore.ExtOf(kind), StringComparison.OrdinalIgnoreCase) ? n : n + PulpitStore.ExtOf(kind), node, DateTime.UtcNow))));
        Menu(L.Pick("Nowy", "New"), (L.Pick("Dodaj pliki…", "Add files…"), Pick), (L.Pick("Folder", "Folder"), () => AskName(folder, folder, n => Inside(v, () => v.NewFolder(node, n)))),
            Doc(text, PulpitStore.DocKind.Text), Doc(L.Pick("Dokument", "Document"), PulpitStore.DocKind.Document), Doc(L.Pick("Arkusz", "Spreadsheet"), PulpitStore.DocKind.Sheet), Doc(L.Pick("Prezentacja", "Presentation"), PulpitStore.DocKind.Slides));
    }

    /// <summary>Zmiana w Sejfie w tle, z odświeżeniem i komunikatem o błędzie.</summary>
    private async void Inside(PulpitVault v, Action work, string done = "", string during = "")
    {
        if (during.Length > 0) Say(during);
        try { await Sejf.Run(work); if (done.Length > 0) Say(done); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Fail(e); }
        if (IsDestroyed) return;
        Reload(); link.Soon();
    }

    private void InnerMenu(PulpitVault v, PulpitVault.Item i) => Menu(i.Name, (L.Pick("Otwórz", "Open"), () => OpenInner(v, i)),
        i.Folder ? null : (L.Pick("Otwórz w innej aplikacji", "Open in another app"), () => Outside(v, i, OpenWith)),
        i.Folder ? null : (L.Pick("Udostępnij", "Share"), () => Outside(v, i, Share)),
        (L.Pick("Kopiuj na Pulpit bez szyfrowania", "Copy to the desktop unencrypted"), () => Inside(v, () => v.Extract(i.Id, Store.Root), L.Pick("Na Pulpicie jest teraz niezaszyfrowana kopia.", "There is now an unencrypted copy on the desktop."), i.Size > 20_000_000 ? L.Pick("Odszyfrowywanie…", "Decrypting…") : "")),
        (L.Pick("Zmień nazwę", "Rename"), () => AskName(L.Pick("Zmień nazwę", "Rename"), i.Name, n => Inside(v, () => v.Rename(i.Id, n)))),
        (L.Pick("Przenieś do folderu…", "Move to a folder…"), () => MoveInner(v, i)),
        (L.Pick("Usuń na zawsze", "Delete permanently"), () => Confirm(L.Pick("Usunąć na zawsze „{0}”? Tego nie da się cofnąć.", "Permanently delete “{0}”? This can’t be undone.").Replace("{0}", i.Name), L.Pick("Usuń na zawsze", "Delete permanently"), () => Inside(v, () => v.Delete(i.Id)))));

    private void MoveInner(PulpitVault v, PulpitVault.Item item)
    {
        var places = new List<(string Id, string Title)> { ("", PulpitVault.Title(v.Dir)) };
        void Walk(string at) { foreach (var c in v.Children(at)) if (c.Folder && c.Id != item.Id && places.Count < 500) { places.Add((c.Id, v.PathOf(c.Id))); Walk(c.Id); } }
        Walk(""); places.RemoveAll(p => p.Id == item.Parent); if (places.Count == 0) { Say(L.Pick("Nie ma jeszcze innego folderu. Najpierw go utwórz.", "There is no other folder yet. Create one first.")); return; }
        Menu(L.Pick("Przenieś do folderu…", "Move to a folder…"), places.Select(p => ((string, Action)?)(p.Title, () => Inside(v, () => v.Move(item.Id, p.Id)))).ToArray());
    }

    // ───────── otwieranie plików z Sejfu ─────────
    private async void OpenInner(PulpitVault v, PulpitVault.Item i)
    {
        if (i.Folder) { node = i.Id; Reload(); view.SetSelection(0); return; }
        var ext = Path.GetExtension(i.Name).ToLowerInvariant(); bool text = ext is ".txt" or ".md" or ".csv" or ".log" && i.Size <= 300_000, image = ext is ".jpg" or ".jpeg" or ".png" or ".webp" or ".gif" or ".bmp" or ".heic" && i.Size <= 40_000_000;
        // tekst i zdjęcia pokazujemy sami, bez odszyfrowanej kopii na dysku
        if (text || image)
            try
            {
                var data = await Sejf.Run(() => v.Read(i.Id)); if (IsDestroyed || V != v) return;
                if (text && EditData(i.Name, data, bytes => Inside(v, () => v.Replace(i.Id, new MemoryStream(bytes), DateTime.UtcNow)), i.Id)) return;
                if (image && await Task.Run(() => Picture(data)) is { } picture) { if (!IsDestroyed && V == v) ShowPicture(picture, i.Name); return; }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Fail(e); return; }
        Outside(v, i, OpenWith);
    }

    private async void Outside(PulpitVault v, PulpitVault.Item i, Action<string> then)
    {
        if (i.Size > 20_000_000) Say(L.Pick("Odszyfrowywanie…", "Decrypting…"));
        try { var path = await Sejf.OpenOutside(v, i.Id); if (!IsDestroyed && V == v) then(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Fail(e); }
    }

    private Bitmap? Picture(byte[] data)
    {
        try
        {
            var o = new BitmapFactory.Options { InJustDecodeBounds = true }; BitmapFactory.DecodeByteArray(data, 0, data.Length, o); if (o.OutWidth < 1) return null;
            int most = Math.Max(Resources!.DisplayMetrics!.WidthPixels, Resources.DisplayMetrics.HeightPixels), k = 1; while (Math.Max(o.OutWidth, o.OutHeight) / (k * 2) >= most) k *= 2;
            var b = BitmapFactory.DecodeByteArray(data, 0, data.Length, new BitmapFactory.Options { InSampleSize = k }); if (b == null) return null;
            using var stream = new MemoryStream(data); int turn = 0;
            try { turn = new Android.Media.ExifInterface(stream).GetAttributeInt("Orientation", 1) switch { 3 => 180, 6 => 90, 8 => 270, _ => 0 }; } catch (Java.Lang.Exception) { }
            if (turn == 0) return b;
            using var m = new Matrix(); m.PostRotate(turn); return Bitmap.CreateBitmap(b, 0, 0, b.Width, b.Height, m, true);
        }
        catch (Java.Lang.Throwable) { return null; }
    }

    private void ShowPicture(Bitmap picture, string name)
    {
        var d = new Dialog(this, Android.Resource.Style.ThemeBlackNoTitleBarFullScreen); var image = new ImageView(this) { ContentDescription = name, Clickable = true }; image.SetScaleType(ImageView.ScaleType.FitCenter); image.SetImageBitmap(picture); image.Click += (_, _) => d.Dismiss();
        d.SetContentView(image, new ViewGroup.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.MatchParent)); Private(d.Window); d.Show(); Track(d);
    }

    // ───────── z Pulpitu do Sejfu ─────────
    private void IntoVault(Cell c)
    {
        var vaults = new List<string>(); void Walk(string at) { foreach (var e in Store.List(at)) if (e.IsFolder && vaults.Count < 50) { if (PulpitVault.IsVault(e.Name)) vaults.Add(e.Path); else Walk(e.Path); } }
        try { Walk(Store.Root); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Fail(e); return; }
        void Put(PulpitVault v) => PutInto(v, c.Path);
        if (vaults.Count == 0) Confirm(L.Pick("Nie ma jeszcze żadnego Sejfu. Założyć nowy?", "There is no vault yet. Create one?"), L.Pick("Załóż Sejf", "Create vault"), () => NewVault(Put));
        else if (vaults.Count == 1) OpenVault(vaults[0], Put);
        else Menu(L.Pick("Włóż do Sejfu…", "Put in the vault…"), vaults.Select(p => ((string, Action)?)(Path.GetFileNameWithoutExtension(p), () => OpenVault(p, Put))).ToArray());
    }

    private async void PutInto(PulpitVault v, string path)
    {
        string look = "";
        try { Say(L.Pick("Szyfrowanie…", "Encrypting…")); await Sejf.Run(() => { look = PulpitVault.Snapshot(path); v.Add(path, ""); }); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Fail(e); return; }
        if (IsDestroyed) return;
        Reload(); link.Soon();
        Confirm(L.Pick("Pliki są już w Sejfie. Usunąć na zawsze ich niezaszyfrowane oryginały z Pulpitu ({0})? Jeśli były na Dysku Google, trafią tam do kosza, który Google opróżnia po 30 dniach.", "The files are now in the vault. Permanently delete their unencrypted originals from the desktop ({0})? If they were on Google Drive, they go to its trash, which Google empties after 30 days.").Replace("{0}", "1"), L.Pick("Usuń na zawsze", "Delete permanently"), () => Try(() =>
        {
            if (PulpitVault.Snapshot(path) == look) Store.Erase(path); else Say(L.Pick("Oryginał zmienił się w trakcie szyfrowania, więc został na Pulpicie.", "The original changed during encryption, so it was kept on the desktop."));
        }));
    }

    /// <summary>Pliki wybrane w telefonie trafiają prosto do Sejfu, bez kopii na Pulpicie.</summary>
    private async Task PickedIntoVault(List<Uri> uris)
    {
        // Sejf mógł się w tym czasie zamknąć; wtedy nic nie może trafić na zwykły Pulpit
        if (V is not { } v || v.Id != pickInto) { pickInto = ""; Say(L.Pick("Sejf zamknął się w trakcie wyboru plików. Otwórz go i dodaj je jeszcze raz.", "The vault closed while you were choosing files. Open it and add them again.")); return; }
        pickInto = ""; var resolver = ContentResolver!; var into = node; Say(L.Pick("Szyfrowanie…", "Encrypting…"));
        await Sejf.Run(() => { foreach (var uri in uris) { using var from = resolver.OpenInputStream(uri) ?? throw new IOException("missing"); v.Add(from, PulpitStore.SafeName(NameOf(uri)), v.Find(into) is { Folder: true } ? into : "", DateTime.UtcNow); } });
        Say(L.Pick("Zaszyfrowane w Sejfie. Oryginały zostały na swoim miejscu, bez szyfrowania.", "Encrypted in the vault. The originals stay where they were, unencrypted."));
    }
}
