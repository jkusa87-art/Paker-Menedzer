using Paker.Assistant.Catalogue;
using Paker.Core.Assistant;

namespace PakerMenedzer;

internal sealed class AssistantForm : Form
{
    public AssistantForm(CatalogAssistant assistant, string locale, Color bg, Color surface, Color ink, Color line)
    {
        var words = AssistantWords.For(locale);
        Text = words.Title;
        AccessibleName = words.Title;
        BackColor = bg; ForeColor = ink;
        Font = new Font("Segoe UI", 10F);
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(640, 480); MinimumSize = new Size(480, 340);
        ShowInTaskbar = false; MinimizeBox = false;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 1, RowCount = 5 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 4; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var note = new Label { Text = words.Offline + "\n" + (locale == "pl" ? "Tylko odczyt, bez modelu generatywnego." : "Read-only, no generative model."), AutoSize = true, Margin = new Padding(3, 3, 3, 10) };
        var mode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Top, BackColor = surface, ForeColor = ink, AccessibleName = words.Title };
        mode.Items.AddRange(new object[] { words.Advisor, words.Guide, words.Executor });
        mode.SelectedIndex = 0;
        var input = new TextBox { Dock = DockStyle.Top, BackColor = surface, ForeColor = ink, AccessibleName = words.Command, MaxLength = 256 };
        var run = new Button { Text = words.Run, AutoSize = true, FlatStyle = FlatStyle.Flat, BackColor = surface, ForeColor = ink, Anchor = AnchorStyles.Left };
        run.FlatAppearance.BorderColor = line;
        var output = new TextBox { Multiline = true, ReadOnly = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical,
            BackColor = surface, ForeColor = ink, AccessibleName = words.Title, Text = assistant.Help.Replace("\n", Environment.NewLine) };
        mode.SelectedIndexChanged += (_, _) => assistant.SetMode((AssistantMode)mode.SelectedIndex);
        run.Click += (_, _) => output.Text = assistant.Run(input.Text).Replace("\n", Environment.NewLine);
        var connect = new Button { Text = Paker.Assistant.Connect.ConnectWords.For(locale).Title, AutoSize = true, FlatStyle = FlatStyle.Flat, BackColor = surface, ForeColor = ink };
        connect.FlatAppearance.BorderColor = line;
        connect.Click += (_, _) => output.Text = assistant.ConnectState.Replace("\n", Environment.NewLine);
        var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Dock = DockStyle.Top };
        actions.Controls.Add(run); actions.Controls.Add(connect);
        AcceptButton = run;
        layout.Controls.Add(note, 0, 0); layout.Controls.Add(mode, 0, 1); layout.Controls.Add(input, 0, 2);
        layout.Controls.Add(actions, 0, 3); layout.Controls.Add(output, 0, 4);
        Controls.Add(layout);
        Shown += (_, _) => input.Focus();
    }
}
