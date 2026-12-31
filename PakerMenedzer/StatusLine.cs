using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PakerMenedzer;

/// <summary>Napis o bieżącej czynności i zaraz za nim pasek postępu, w jednym wierszu (jak na Androidzie). Za długi napis kończy się wielokropkiem, całość jest w dymku.</summary>
internal sealed class StatusLine : Control
{
    private readonly Color track, fill;
    private readonly ToolTip tips;
    private double? value;

    public StatusLine(Color ink, Color track, Color fill, ToolTip tips)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        ForeColor = ink; BackColor = Color.Transparent; TabStop = false; AccessibleRole = AccessibleRole.StatusBar;
        (this.track, this.fill, this.tips) = (track, fill, tips);
    }

    public void Show(string text, double? progress)
    {
        value = progress is { } p ? Math.Clamp(p, 0, 1) : null;
        if (Text != text) Text = text;
        Invalidate(); Update(); // rysuj od razu: gdyby zaraz potem okno na chwilę zajęło się czymś innym, zostałby stary napis
    }

    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Tip(); }
    protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); Tip(); }

    private int Px(int v) => v * DeviceDpi / 96;
    private int BarSpace => value == null ? 0 : Px(192);
    private int TextWidth => Text.Length == 0 ? 0 : TextRenderer.MeasureText(Text, Font, new Size(int.MaxValue, Height), TextFormatFlags.NoPrefix).Width;
    private void Tip() { var full = TextWidth > Width - BarSpace ? Text : ""; if (tips.GetToolTip(this) != full) tips.SetToolTip(this, full); }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        int width = Math.Max(0, Math.Min(TextWidth, Width - BarSpace));
        TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(0, 0, width, Height), ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        if (value is not { } v) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        int h = Px(8), left = width + Px(12), full = Px(180);
        Pill(e.Graphics, track, new Rectangle(left, (Height - h) / 2, full, h));
        if (v > 0) Pill(e.Graphics, fill, new Rectangle(left, (Height - h) / 2, Math.Max(h, (int)(full * v)), h));
    }

    private static void Pill(Graphics g, Color color, Rectangle r)
    {
        using var path = new GraphicsPath(); using var brush = new SolidBrush(color);
        path.AddArc(r.X, r.Y, r.Height, r.Height, 90, 180); path.AddArc(r.Right - r.Height, r.Y, r.Height, r.Height, 270, 180); path.CloseFigure();
        g.FillPath(brush, path);
    }
}
