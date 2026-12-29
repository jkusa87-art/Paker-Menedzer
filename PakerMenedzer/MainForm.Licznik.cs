using Paker;

namespace PakerMenedzer;

public sealed partial class MainForm
{
    // W wydaniu ze Sklepu Microsoft licznika nie ma.
    private async Task CountUserAsync()
    {
        if (StoreChannel.Active || IsDisposed) return;
        try
        {
            var now = DateTime.UtcNow;
            if (string.IsNullOrEmpty(Registry2.CounterFirst)) Registry2.CounterFirst = UserCounter.Day(now);
            if (UserCounter.ShouldAsk(Registry2.CounterChoice, Registry2.CounterFirst, now))
                Registry2.CounterChoice = MessageBox.Show(this, L.Pick(UserCounter.QuestionPl, UserCounter.QuestionEn), L.Pick(UserCounter.LabelPl, UserCounter.LabelEn),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes ? UserCounter.Yes : UserCounter.No;
            await SendCounterAsync();
        }
        catch { } // licznik nigdy nie przeszkadza w pracy programu
    }

    private bool counting;
    private async Task SendCounterAsync()
    {
        if (counting || Registry2.CounterChoice != UserCounter.Yes) return;
        counting = true;
        try
        {
            var sent = await UserCounter.SendAsync(Net.Http, Registry2.CounterChoice, "windows", Registry2.CounterSent, DateTime.UtcNow);
            Registry2.CounterSent = sent;
        }
        catch { }
        finally { counting = false; }
    }

    private ToolStripMenuItem CounterMenuItem()
    {
        var item = new ToolStripMenuItem(L.Pick(UserCounter.LabelPl, UserCounter.LabelEn)) { Checked = Registry2.CounterChoice == UserCounter.Yes, CheckOnClick = true, BackColor = Surface, ForeColor = Ink };
        item.CheckedChanged += async (_, _) => { try { Registry2.CounterChoice = item.Checked ? UserCounter.Yes : UserCounter.No; await SendCounterAsync(); } catch { } };
        return item;
    }
}
