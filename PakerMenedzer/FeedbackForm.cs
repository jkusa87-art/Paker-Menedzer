using System.Diagnostics;
using System.Drawing.Imaging;
using System.Text;
using System.Text.RegularExpressions;

namespace PakerMenedzer;

/// <summary>
/// „Prześlij uwagi”: opis problemu + dane techniczne + zrzut okna. Wiadomość składa się sama i otwiera w Gmailu albo jako nowe
/// zgłoszenie na GitHubie (bez serwera). Zrzut trafia do schowka – wystarczy wkleić go w treść (Ctrl+V).
/// </summary>
public sealed class FeedbackForm : Form
{
    private const string Mail = "j.kusa87@gmail.com";
    private const string OwnRepo = "jkusa87-art/Paker-Menedzer";
    private const int UrlBudget = 6500;   // bezpieczna długość treści w adresie (po zakodowaniu)

    private static readonly Color Accent = Color.FromArgb(240, 138, 36);
    private static readonly Color Line = Color.FromArgb(230, 226, 220);
    private static readonly Color Ink = Color.FromArgb(29, 29, 31);

    private readonly List<(string Name, string Repo)> targets;
    private readonly string diag, status;
    private readonly Bitmap? shot;
    private readonly ComboBox cmbApp = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly ComboBox cmbKind = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    private readonly TextBox txtDesc = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, Height = 120, AcceptsReturn = true };
    private readonly CheckBox chkShot = new() { AutoSize = true, Checked = true };
    private readonly CheckBox chkInfo = new() { AutoSize = true, Checked = true };
    private readonly TextBox txtPreview = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, Height = 150, BackColor = Color.FromArgb(250, 249, 247) };
    private readonly Button btnGmail = new(), btnGh = new(), btnCancel = new();

    private static string T(string pl, string en) => L.Lang == "pl" ? pl : en;

    public FeedbackForm(List<(string Name, string Repo)> targets, string diag, string status, Bitmap? shot)
    {
        this.targets = targets; this.diag = diag; this.status = status; this.shot = shot;
        Text = T("Prześlij uwagi", "Send feedback");
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Font = new Font("Segoe UI", 10F);
        BackColor = Color.White;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(700, 700);
        if (Owner?.Icon != null) Icon = Owner.Icon;

        foreach (var t in targets) cmbApp.Items.Add(t.Name);
        cmbApp.SelectedIndex = 0;
        foreach (var k in new[] { T("Błąd", "Bug"), T("Uwaga", "Remark"), T("Pomysł", "Idea") }) cmbKind.Items.Add(k);
        cmbKind.SelectedIndex = 0;
        chkShot.Text = T("Dołącz zrzut okna Menedżera (trafi do schowka – wklej go w wiadomości klawiszami Ctrl+V)", "Attach a screenshot of the Manager window (goes to the clipboard – paste it into the message with Ctrl+V)");
        chkShot.Enabled = shot != null; if (shot == null) chkShot.Checked = false;
        chkInfo.Text = T("Dołącz dane techniczne (wersje programów, system) – bez nazwy użytkownika i komputera", "Include technical data (program versions, system) – no user or computer name");

        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(18, 14, 18, 12), AutoSize = false };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        int r = 0;
        void row(string label, Control c, SizeType st = SizeType.AutoSize, float h = 0)
        {
            grid.RowStyles.Add(new RowStyle(st, h));
            grid.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 12, 6) }, 0, r);
            grid.Controls.Add(c, 1, r); r++;
        }
        void full(Control c, SizeType st = SizeType.AutoSize, float h = 0)
        {
            grid.RowStyles.Add(new RowStyle(st, h));
            grid.Controls.Add(c, 0, r); grid.SetColumnSpan(c, 2); r++;
        }
        row(T("Dotyczy:", "About:"), cmbApp);
        row(T("Rodzaj:", "Type:"), cmbKind);
        full(new Label { Text = T("Opisz, co się stało lub co warto poprawić:", "Describe what happened or what to improve:"), AutoSize = true, Margin = new Padding(0, 8, 0, 4) });
        full(txtDesc, SizeType.Percent, 38);
        full(chkShot);
        if (shot != null)
        {
            var pic = new PictureBox { Image = shot, SizeMode = PictureBoxSizeMode.Zoom, Height = 90, Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 4, 0, 4) };
            full(pic, SizeType.Absolute, 100);
        }
        full(chkInfo);
        full(new Label { Text = T("Tak będzie wyglądać wiadomość (możesz ją jeszcze poprawić w Gmailu / na GitHubie):", "This is how the message will look (you can still edit it in Gmail / on GitHub):"), AutoSize = true, Margin = new Padding(0, 8, 0, 4) });
        full(txtPreview, SizeType.Percent, 62);

        var btns = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(18, 8, 18, 14), BackColor = Color.White };
        StyleBtn(btnGmail, true); btnGmail.Text = T("Wyślij przez Gmail", "Send via Gmail");
        StyleBtn(btnGh, false); btnGh.Text = T("Przez GitHub", "Via GitHub");
        StyleBtn(btnCancel, false); btnCancel.Text = T("Anuluj", "Cancel");
        btns.Controls.Add(btnGmail); btns.Controls.Add(btnGh); btns.Controls.Add(btnCancel);
        Controls.Add(grid); Controls.Add(btns);
        CancelButton = btnCancel;

        txtDesc.TextChanged += (_, _) => Refresh2();
        cmbApp.SelectedIndexChanged += (_, _) => Refresh2();
        cmbKind.SelectedIndexChanged += (_, _) => Refresh2();
        chkInfo.CheckedChanged += (_, _) => Refresh2();
        chkShot.CheckedChanged += (_, _) => Refresh2();
        btnCancel.Click += (_, _) => Close();
        btnGmail.Click += (_, _) => Send(gmail: true);
        btnGh.Click += (_, _) => Send(gmail: false);
        FormClosed += (_, _) => shot?.Dispose();
        Shown += (_, _) => txtDesc.Focus();
        Refresh2();
    }

    private static void StyleBtn(Button b, bool primary)
    {
        b.AutoSize = true; b.FlatStyle = FlatStyle.Flat; b.Cursor = Cursors.Hand; b.UseVisualStyleBackColor = false;
        b.Padding = new Padding(10, 4, 10, 4); b.Margin = new Padding(8, 0, 0, 0);
        b.Font = new Font("Segoe UI Semibold", 10F);
        b.BackColor = primary ? Accent : Color.White;
        b.ForeColor = primary ? Color.White : Ink;
        b.FlatAppearance.BorderColor = primary ? Accent : Line;
    }

    private string Repo() => string.IsNullOrWhiteSpace(targets[cmbApp.SelectedIndex].Repo) ? OwnRepo : targets[cmbApp.SelectedIndex].Repo;

    /// <summary>Usuwa z tekstu nazwę użytkownika i komputera oraz ścieżki profilu.</summary>
    private static string Clean(string s)
    {
        foreach (var w in new[] { Environment.UserName, Environment.MachineName })
            if (w.Length > 2) s = Regex.Replace(s, Regex.Escape(w), "***", RegexOptions.IgnoreCase);
        return Regex.Replace(s, @"[A-Za-z]:\\Users\\[^\\\s]+", @"%USERPROFILE%");
    }

    private (string Title, string Body) Compose()
    {
        var app = targets[cmbApp.SelectedIndex].Name;
        var title = $"[{cmbKind.SelectedItem}] {app}";
        var sb = new StringBuilder();
        sb.AppendLine(txtDesc.Text.Trim());
        if (chkInfo.Checked)
        {
            sb.AppendLine().AppendLine("---").AppendLine(diag);
            if (!string.IsNullOrWhiteSpace(status)) sb.AppendLine("- Ostatni komunikat: " + status);
        }
        if (chkShot.Checked) sb.AppendLine().AppendLine(T("(Tu wklej zrzut okna Menedżera: kliknij w tym miejscu i naciśnij Ctrl+V.)", "(Paste the Manager window screenshot here: click here and press Ctrl+V.)"));
        return (title, Clean(sb.ToString().TrimEnd()));
    }

    private void Refresh2()
    {
        var (t, b) = Compose();
        txtPreview.Text = (T("Temat: ", "Subject: ") + t + "\r\n\r\n" + b).Replace("\r\n", "\n").Replace("\n", "\r\n");
        btnGmail.Enabled = btnGh.Enabled = txtDesc.Text.Trim().Length > 0;
        foreach (var b2 in new[] { btnGmail, btnGh })
            if (!b2.Enabled) { b2.BackColor = Color.FromArgb(214, 210, 204); b2.ForeColor = Color.FromArgb(93, 93, 99); }
            else { var p = b2 == btnGmail; b2.BackColor = p ? Accent : Color.White; b2.ForeColor = p ? Color.White : Ink; }
    }

    private void Send(bool gmail)
    {
        var (title, body) = Compose();
        for (var i = 0; i < 20 && Uri.EscapeDataString(body).Length > UrlBudget; i++)
            body = body[..(body.Length * 3 / 4)] + "\n…(skrócono)";
        var url = gmail
            ? $"https://mail.google.com/mail/?view=cm&fs=1&to={Uri.EscapeDataString(Mail)}&su={Uri.EscapeDataString(title)}&body={Uri.EscapeDataString(body)}"
            : $"https://github.com/{Repo()}/issues/new?title={Uri.EscapeDataString(title)}&body={Uri.EscapeDataString(body)}";

        string? file = null;
        if (chkShot.Checked && shot != null)
        {
            try { file = Path.Combine(Path.GetTempPath(), "Paker-Menedzer-zrzut.png"); shot.Save(file, ImageFormat.Png); } catch { file = null; }
            var inClip = false;
            try { Clipboard.SetImage(shot); inClip = true; } catch { }
            if (inClip)
                MessageBox.Show(this, T("Zaraz otworzy się wiadomość. Zrzut okna jest w schowku – kliknij w treść wiadomości i naciśnij Ctrl+V, żeby go wkleić.", "The message will open now. The screenshot is in the clipboard – click into the message body and press Ctrl+V to paste it.") + (file != null ? "\n\n" + T("Zrzut jest też zapisany w pliku:", "The screenshot is also saved as:") + "\n" + file : ""), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            else if (file != null)
                MessageBox.Show(this, T("Nie udało się skopiować zrzutu do schowka. Dołącz go ręcznie z pliku:", "Could not copy the screenshot to the clipboard. Attach it manually from:") + "\n" + file, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        // folder z zapisanym zrzutem (plik zaznaczony) – do przeciągnięcia myszką; przeglądarka otwiera się na końcu, żeby miała fokus
        if (file != null && File.Exists(file)) { try { Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + file + "\"") { UseShellExecute = true }); } catch { } }
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
        Close();
    }
}
