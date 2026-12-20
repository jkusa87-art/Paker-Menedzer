namespace PakerMenedzer;

/// <summary>Choose the application only; all report content is prepared locally in the browser.</summary>
public sealed class FeedbackForm : Form
{
    private readonly ComboBox targets = new() { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList };
    public int SelectedIndex => targets.SelectedIndex;

    public FeedbackForm(IEnumerable<string> names, bool pl, Color surface, Color ink)
    {
        Text = pl ? "Prześlij uwagi" : "Feedback";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(420, 160);
        BackColor = surface;
        ForeColor = ink;
        var panel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12) };
        var label = new Label
        {
            Text = pl ? "Wybierz aplikację. Zgłoszenie przygotujesz w przeglądarce." : "Choose the app. Prepare your report in the browser.",
            Dock = DockStyle.Top, Height = 50
        };
        targets.Items.AddRange(names.Cast<object>().ToArray());
        targets.SelectedIndex = 0;
        targets.BackColor = surface;
        targets.ForeColor = ink;
        var open = new Button { AutoSize = true, Text = pl ? "Otwórz formularz" : "Open form", DialogResult = DialogResult.OK };
        var cancel = new Button { AutoSize = true, Text = pl ? "Anuluj" : "Cancel", DialogResult = DialogResult.Cancel };
        var actions = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 40 };
        actions.Controls.Add(cancel);
        actions.Controls.Add(open);
        panel.Controls.Add(targets);
        panel.Controls.Add(label);
        panel.Controls.Add(actions);
        Controls.Add(panel);
        AcceptButton = open;
        CancelButton = cancel;
    }
}
