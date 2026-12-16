// Paker – wspólny baner na dole programu. GPL-3.0, (C) 2026 jkusa87-art
// Lista wbudowana w program; jedna pozycja na uruchomienie, bez animacji i śledzenia.
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace PakerMenedzer;

internal static class PakerAds
{
    private const string Site = "https://jkusa87-art.github.io/";

    private static readonly (string Id, string Title, string Pl, string En)[] Items =
    {
        ("paker", "Paker by Paker", "spakuje wszystko", "packs everything"),
        ("pdf-reader", "PDF Reader by Paker", "czyta każdy PDF", "reads any PDF"),
        ("office", "Office by Paker", "napisze, policzy i pokaże", "writes, calculates and presents"),
        ("pdf-editor", "PDF Editor by Paker", "przerobi każdy PDF", "reworks every PDF"),
        ("print-to-pdf", "Print to PDF by Paker", "drukuje do PDF z każdego programu", "prints to PDF from any program"),
        ("qr", "QR by Paker", "zeskanuje i zrobi każdy kod", "scans and makes every code"),
        ("hardcheck", "HardCheck by Paker", "sprawdzi sprzęt przed zakupem", "checks hardware before you buy"),
    };

    /// <summary>Wysokość paska w pikselach logicznych (przy 100%).</summary>
    public const int Height = 44;

    /// <summary>Dokłada pasek na samym dole okna (poniżej pozostałych dokowanych elementów).</summary>
    public static void Attach(Form form, string me)
    {
        var list = Items.Where(i => i.Id != me).ToArray();
        var item = list[NextTurn() % list.Length];
        bool pl = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pl";
        var bar = new Banner(item.Title, pl ? item.Pl : item.En, pl ? "Zobacz" : "Open")
        {
            Dock = DockStyle.Bottom,
            Height = form.LogicalToDeviceUnits(Height),
        };
        bar.Click += (_, _) => { try { Process.Start(new ProcessStartInfo(Site) { UseShellExecute = true }); } catch { } };
        form.Controls.Add(bar);
        bar.SendToBack(); // dokowany jako pierwszy = na samym dole
    }

    /// <summary>Jak baner na stronach: nazwa, hasło i przycisk w obwódce, wyśrodkowane na białym pasku.</summary>
    private sealed class Banner : Control
    {
        private const TextFormatFlags Flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine
            | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
        private static readonly Color Ink = Color.FromArgb(29, 29, 31);
        private static readonly Color Muted = Color.FromArgb(105, 105, 110);
        private static readonly Color Line = Color.FromArgb(215, 215, 220);
        private static readonly Color Accent = Color.FromArgb(240, 138, 36);

        private readonly string _title, _text, _open;
        private readonly Font _bold = new("Segoe UI", 9.5f, FontStyle.Bold);
        private readonly Font _plain = new("Segoe UI", 9.5f);
        private bool _hover;

        public Banner(string title, string text, string open)
        {
            (_title, _text, _open) = (title, text, open);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            BackColor = Color.White;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.Link;
            AccessibleName = $"{title} – {text}";
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            using (var line = new Pen(Line)) g.DrawLine(line, 0, 0, Width, 0);

            int S(int v) => LogicalToDeviceUnits(v);
            int Measure(string s, Font f) => TextRenderer.MeasureText(g, s, f, Size.Empty, Flags & ~TextFormatFlags.EndEllipsis).Width;
            int gap = S(10), pad = S(14), edge = S(12);
            int title = Measure(_title, _bold), text = Measure(_text, _plain);
            int pill = Measure(_open, _bold) + 2 * pad;
            int room = Width - 2 * edge - pill - gap;
            title = Math.Min(title, Math.Max(0, room));
            text = Math.Max(0, Math.Min(text, room - title - gap));
            if (text < S(30)) text = 0;   // w wąskim oknie zostaje nazwa i przycisk

            int total = title + (text > 0 ? gap + text : 0) + gap + pill;
            int x = Math.Max(edge, (Width - total) / 2);
            TextRenderer.DrawText(g, _title, _bold, new Rectangle(x, 1, title, Height - 1), Ink, Flags);
            x += title + gap;
            if (text > 0)
            {
                TextRenderer.DrawText(g, _text, _plain, new Rectangle(x, 1, text, Height - 1), Muted, Flags);
                x += text + gap;
            }

            int h = S(28);
            var box = new Rectangle(x, (Height - h) / 2 + 1, pill, h);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = new GraphicsPath())
            {
                path.AddArc(box.Left, box.Top, h, h, 90, 180);
                path.AddArc(box.Right - h, box.Top, h, h, 270, 180);
                path.CloseFigure();
                using var fill = new SolidBrush(_hover ? Accent : BackColor);
                using var pen = new Pen(Accent, Math.Max(1.5f, S(2) * 0.85f));
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }
            TextRenderer.DrawText(g, _open, _bold, box, _hover ? Color.White : Ink, Flags | TextFormatFlags.HorizontalCenter);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _bold.Dispose(); _plain.Dispose(); }
            base.Dispose(disposing);
        }
    }

    private static int NextTurn()
    {
        try
        {
            var file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "paker-ads-turn.txt");
            int turn = File.Exists(file) && int.TryParse(File.ReadAllText(file), out var n) && n >= 0 ? n : 0;
            File.WriteAllText(file, ((turn + 1) % 1000).ToString());
            return turn;
        }
        catch { return 0; }
    }
}
