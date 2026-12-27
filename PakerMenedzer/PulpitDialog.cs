using System.Drawing.Printing;
using Paker.Desktop;

namespace PakerMenedzer;

/// <summary>Małe okno z polami w kolorach Menedżera: hasła Sejfu, klucz awaryjny i PIN.</summary>
internal sealed class PulpitDialog : Form
{
    private readonly TableLayoutPanel body; private readonly FlowLayoutPanel buttons; private readonly Label error;
    private readonly List<TextBox> secrets = new(); private bool busy;
    private int S(int v) => LogicalToDeviceUnits(v);

    public PulpitDialog(string title)
    {
        Text = title; Font = new Font("Segoe UI", 10F); AutoScaleMode = AutoScaleMode.None; BackColor = MainForm.Surface; ForeColor = MainForm.Ink;
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent;
        AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink; Padding = new Padding(S(18));
        body = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Location = new Point(S(18), S(14)), BackColor = MainForm.Surface };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(460)));
        error = new Label { AutoSize = true, MaximumSize = new Size(S(450), 0), ForeColor = MainForm.Notice, Margin = new Padding(0, S(8), 0, 0), Visible = false, AccessibleRole = AccessibleRole.Alert };
        buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Anchor = AnchorStyles.Right, Margin = new Padding(0, S(16), 0, 0) };
        Controls.Add(body);
        Shown += (_, _) => { if (secrets.Count > 0) secrets[0].Focus(); };
        FormClosing += (_, e) => { if (busy) e.Cancel = true; };
    }

    public Label Note(string text, bool warning = false)
    {
        var label = new Label { Text = text, AutoSize = true, UseMnemonic = false, MaximumSize = new Size(S(450), 0), ForeColor = warning ? MainForm.Notice : MainForm.Ink, Margin = new Padding(0, 0, 0, S(8)) };
        body.Controls.Add(label); return label;
    }

    public TextBox Field(string label, bool secret, int max = 200)
    {
        body.Controls.Add(new Label { Text = label, AutoSize = true, UseMnemonic = false, ForeColor = MainForm.Muted, Margin = new Padding(0, S(8), 0, S(2)) });
        var box = new TextBox { Width = S(450), BackColor = MainForm.Surface, ForeColor = MainForm.Ink, BorderStyle = BorderStyle.FixedSingle, UseSystemPasswordChar = secret, MaxLength = max, AccessibleName = label, Margin = Padding.Empty };
        box.TextChanged += (_, _) => error.Visible = false;
        body.Controls.Add(box); secrets.Add(box); return box;
    }

    public CheckBox Check(string text)
    {
        var box = new CheckBox { Text = text, AutoSize = true, UseMnemonic = false, MaximumSize = new Size(S(450), 0), Margin = new Padding(0, S(10), 0, 0) };
        body.Controls.Add(box); return box;
    }

    /// <summary>Pokazuje wpisane znaki we wszystkich polach.</summary>
    public void ShowSwitch(string text) { var hidden = secrets.Where(s => s.UseSystemPasswordChar).ToList(); Check(text).CheckedChanged += (o, _) => { foreach (var s in hidden) s.UseSystemPasswordChar = !((CheckBox)o!).Checked; }; }

    public ProgressBar Progress() { var bar = new ProgressBar { Width = S(450), Height = S(14), Style = ProgressBarStyle.Continuous, Margin = new Padding(0, S(4), 0, S(4)) }; body.Controls.Add(bar); return bar; }

    public LinkLabel Link(string text, Action click)
    {
        var link = new LinkLabel { Text = text, AutoSize = true, UseMnemonic = false, LinkColor = MainForm.Notice, ActiveLinkColor = MainForm.Accent, Margin = new Padding(0, S(10), 0, 0) };
        link.LinkClicked += (_, _) => click(); body.Controls.Add(link); return link;
    }

    public Button Button(string text, bool primary, Action click)
    {
        var b = new Button { Text = text, UseMnemonic = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlatStyle = FlatStyle.Flat, Padding = new Padding(S(10), S(4), S(10), S(4)), Margin = new Padding(S(8), 0, 0, 0),
            BackColor = primary ? MainForm.Accent : MainForm.Surface, ForeColor = primary ? MainForm.OnAccent : MainForm.Ink };
        b.FlatAppearance.BorderColor = primary ? MainForm.Accent : MainForm.Line; b.Click += (_, _) => click();
        buttons.Controls.Add(b); if (primary) AcceptButton = b; return b;
    }

    public Button AddCancel() { var b = Button(L.Pick("Anuluj", "Cancel"), false, Close); b.DialogResult = DialogResult.Cancel; CancelButton = b; return b; }

    public void Fail(string text) { error.Text = text; error.Visible = true; }

    /// <summary>Kończy układanie i pokazuje okno.</summary>
    public DialogResult Open(IWin32Window? owner) { body.Controls.Add(error); body.Controls.Add(buttons); return ShowDialog(owner); }

    /// <summary>Liczenie hasła trwa około sekundy, więc idzie w tle. false = wystąpił błąd (już pokazany).</summary>
    public async Task<bool> Work(Action work)
    {
        if (busy) return false;
        busy = true; body.Enabled = false; UseWaitCursor = true;
        try { await Task.Run(work); return true; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Fail(PulpitView.Explain(e)); return false; }
        finally { busy = false; UseWaitCursor = false; body.Enabled = true; }
    }

    public void Done() { DialogResult = DialogResult.OK; Close(); }

    // ───────── klucz awaryjny ─────────
    /// <summary>Okna nie da się zamknąć, dopóki użytkownik nie potwierdzi, że ma klucz.</summary>
    public static void ShowRecovery(IWin32Window? owner, PulpitStore store, string vault, string key)
    {
        var title = L.Pick("Klucz awaryjny do Sejfu", "Emergency key for the vault");
        using var d = new PulpitDialog(title); bool kept = false;
        d.Note(L.Pick("To jedyny ratunek, gdy zapomnisz hasła. Wydrukuj go i schowaj poza komputerem. Nikt inny, także PakerSoft, nie otworzy Sejfu za Ciebie.",
            "This is the only way in if you forget the password. Print it and keep it away from the computer. No one else, including PakerSoft, can open the vault for you."));
        var box = new TextBox { Text = key, ReadOnly = true, Width = d.S(450), TextAlign = HorizontalAlignment.Center, Font = new Font("Consolas", 14F, FontStyle.Bold), BackColor = MainForm.Line, ForeColor = MainForm.Ink, BorderStyle = BorderStyle.FixedSingle, AccessibleName = title, Margin = new Padding(0, d.S(6), 0, d.S(6)) };
        d.body.Controls.Add(box);
        var sure = d.Check(L.Pick("Mam ten klucz zapisany poza tym komputerem", "I have this key saved away from this computer"));
        var ok = d.Button(L.Pick("Gotowe", "Done"), true, () => { kept = true; d.Done(); }); ok.Enabled = false; sure.CheckedChanged += (_, _) => ok.Enabled = sure.Checked;
        string[] text = { title, vault + "  ·  " + DateTime.Now.ToString("d"), key, L.Pick("Aby otworzyć Sejf bez hasła: Pulpit Paker → Sejf → „Nie pamiętam hasła”.", "To open the vault without the password: Paker Desktop → vault → “I forgot the password”."), L.Pick("Kto ma ten klucz i pliki Sejfu, otworzy go bez hasła.", "Anyone who has this key and the vault files can open it without the password.") };
        d.Button(L.Pick("Zapisz do pliku…", "Save to a file…"), false, () =>
        {
            using var save = new SaveFileDialog { FileName = title + ".txt", Filter = "TXT|*.txt", InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) };
            if (save.ShowDialog(d) != DialogResult.OK) return;
            // z Pulpitu Paker klucz trafiłby na Dysk Google razem z Sejfem
            if (store.Owns(save.FileName)) { d.Fail(L.Pick("Nie zapisuj klucza na Pulpicie Paker, obok Sejfu. Wybierz inne miejsce, najlepiej pendrive.", "Don’t save the key on Paker Desktop next to the vault. Choose another place, ideally a USB stick.")); return; }
            try { File.WriteAllLines(save.FileName, text); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { d.Fail(PulpitView.Explain(e)); }
        });
        d.Button(L.Pick("Drukuj…", "Print…"), false, () => { try { Print(d, title, text); } catch (Exception e) when (e is InvalidPrinterException or System.ComponentModel.Win32Exception or IOException) { d.Fail(L.Pick("Nie udało się wydrukować. Przepisz klucz ręcznie albo zapisz go do pliku.", "Printing failed. Copy the key by hand or save it to a file.")); } });
        d.FormClosing += (_, e) => { if (!kept && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; d.Fail(L.Pick("Najpierw zapisz klucz i zaznacz potwierdzenie.", "First save the key and tick the confirmation.")); } };
        d.Open(owner);
    }

    private static void Print(IWin32Window owner, string title, string[] text)
    {
        using var page = new PrintDocument { DocumentName = title };
        page.PrintPage += (_, e) =>
        {
            var g = e.Graphics!; var area = e.MarginBounds; float y = area.Top;
            using var big = new Font("Segoe UI", 20F, FontStyle.Bold); using var normal = new Font("Segoe UI", 11F); using var mono = new Font("Consolas", 17F, FontStyle.Bold);
            for (int i = 0; i < text.Length; i++)
            {
                var font = i == 0 ? big : i == 2 ? mono : normal; var line = i == 2 ? text[i][..20] + "\n" + text[i][20..] : text[i];
                var size = g.MeasureString(line, font, area.Width); g.DrawString(line, font, Brushes.Black, new RectangleF(area.Left, y, area.Width, size.Height + 4)); y += size.Height + 18;
            }
        };
        using var dialog = new PrintDialog { Document = page, UseEXDialog = true };
        if (dialog.ShowDialog(owner) == DialogResult.OK) page.Print();
    }
}

/// <summary>Zasłona z PIN-em na całym Pulpicie.</summary>
internal sealed class PulpitPinScreen : Panel
{
    private readonly PulpitView view; private readonly TextBox box; private readonly Label note; private readonly TableLayoutPanel card; private Bitmap? back;

    public PulpitPinScreen(PulpitView view)
    {
        this.view = view; int S(int v) => view.LogicalToDeviceUnits(v);
        DoubleBuffered = true; Visible = false; Font = view.Font; BackColor = MainForm.Surface;
        card = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = MainForm.Surface, Padding = new Padding(S(24)) };
        var title = new Label { Text = L.Pick("Pulpit jest zablokowany", "The desktop is locked"), AutoSize = true, Font = new Font("Segoe UI Semibold", 14F), ForeColor = MainForm.Ink, Margin = new Padding(0, 0, 0, S(12)) };
        box = new TextBox { Width = S(280), Font = new Font("Segoe UI", 16F), TextAlign = HorizontalAlignment.Center, UseSystemPasswordChar = true, MaxLength = 12, BackColor = MainForm.Surface, ForeColor = MainForm.Ink, BorderStyle = BorderStyle.FixedSingle, AccessibleName = "PIN", PlaceholderText = "PIN" };
        note = new Label { AutoSize = true, MaximumSize = new Size(S(280), 0), ForeColor = MainForm.Notice, Margin = new Padding(0, S(8), 0, 0), UseMnemonic = false };
        var go = new Button { Text = L.Pick("Odblokuj", "Unlock"), AutoSize = true, FlatStyle = FlatStyle.Flat, BackColor = MainForm.Accent, ForeColor = MainForm.OnAccent, Padding = new Padding(S(10), S(4), S(10), S(4)), Margin = new Padding(0, S(12), 0, 0) };
        go.FlatAppearance.BorderColor = MainForm.Accent; go.Click += (_, _) => Try();
        var help = new LinkLabel { Text = L.Pick("Nie pamiętam PIN-u", "I forgot the PIN"), AutoSize = true, LinkColor = MainForm.Muted, Margin = new Padding(0, S(12), 0, 0) };
        help.LinkClicked += (_, _) => note.Text = L.Pick("Usuń plik {0} i uruchom Menedżera ponownie. Sejf dalej będzie wymagał hasła.", "Delete the file {0} and restart the manager. The vault will still require its password.").Replace("{0}", view.Pin.File);
        box.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Try(); } };
        foreach (var c in new Control[] { title, box, note, go, help }) card.Controls.Add(c);
        Controls.Add(card); card.SizeChanged += (_, _) => Center();
    }

    protected override void Dispose(bool disposing) { if (disposing) back?.Dispose(); base.Dispose(disposing); }
    private void Center() => card.Location = new Point(Math.Max(0, (Width - card.Width) / 2), Math.Max(0, (Height - card.Height) / 2));
    protected override void OnResize(EventArgs e) { base.OnResize(e); back?.Dispose(); back = null; if (card != null) Center(); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e) { back ??= PulpitArt.Wallpaper(view.Settings.Wallpaper, view.OwnWallpaper, ClientSize); e.Graphics.DrawImageUnscaled(back, 0, 0); }

    public void FocusBox() => box.Focus();
    public void Open() { back?.Dispose(); back = null; box.Clear(); note.Text = ""; Bounds = view.ClientRectangle; Show(); BringToFront(); Center(); box.Focus(); }

    private void Try()
    {
        if (view.Pin.Check(box.Text, DateTime.UtcNow)) { view.UnlockPin(); return; }
        box.Clear(); box.Focus(); var wait = view.Pin.Wait(DateTime.UtcNow);
        note.Text = wait > TimeSpan.Zero ? L.Pick("Za dużo prób. Poczekaj {0} s.", "Too many attempts. Wait {0} s.").Replace("{0}", Math.Ceiling(wait.TotalSeconds).ToString("0")) : L.Pick("Nieprawidłowy PIN.", "Wrong PIN.");
    }
}
