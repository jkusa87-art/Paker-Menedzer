using System.Drawing.Drawing2D;

namespace PakerMenedzer;

/// <summary>Tło kafla takie samo jak na pakersoft.com: łagodne przejście w barwie „hue”, gładko zaokrąglone rogi.</summary>
internal sealed class TileCard : TableLayoutPanel
{
    private readonly Color from, to;
    private readonly int radius;

    public TileCard(int hue, bool dark, int radius)
    {
        this.radius = radius;
        from = dark ? Tint(hue, .38f) : Hsl(hue, .62f, .92f);
        to = dark ? Tint(hue, .14f) : Hsl(hue, .62f, .84f);
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
    }

    /// <summary>Ciemny motyw: granat okna podbarwiony barwą programu (na stronie color-mix).</summary>
    private static Color Tint(int hue, float part)
    {
        var c = Hsl(hue, .75f, .45f);
        int Mix(int a, int b) => (int)Math.Round(a + (b - a) * part);
        return Color.FromArgb(Mix(20, c.R), Mix(27, c.G), Mix(42, c.B));
    }

    private static Color Hsl(float h, float s, float l)
    {
        float m = s * Math.Min(l, 1 - l);
        int F(int n) { var k = (n + h / 30f) % 12; return (int)Math.Round(255 * (l - m * Math.Max(-1, Math.Min(Math.Min(k - 3, 9 - k), 1)))); }
        return Color.FromArgb(F(0), F(8), F(4));
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        base.OnPaintBackground(e); // BackColor = tło okna, widoczne w rogach
        if (Width < 4 || Height < 4) return;
        var g = e.Graphics;
        var smoothing = g.SmoothingMode; var offset = g.PixelOffsetMode;
        g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        int d = Math.Min(radius * 2, Math.Min(Width, Height));
        using var shape = new GraphicsPath();
        shape.AddArc(0, 0, d, d, 180, 90);
        shape.AddArc(Width - d, 0, d, d, 270, 90);
        shape.AddArc(Width - d, Height - d, d, d, 0, 90);
        shape.AddArc(0, Height - d, d, d, 90, 90);
        shape.CloseFigure();
        using var fill = new LinearGradientBrush(new Rectangle(0, 0, Width, Height), from, to, 35f);
        g.FillPath(fill, shape);
        g.SmoothingMode = smoothing; g.PixelOffsetMode = offset;
    }
}

/// <summary>Napisy kafla jak na stronie: pogrubiona nazwa, „by Paker” obok mniejszą czcionką, pod spodem krótki opis; razem na środku wysokości.</summary>
internal sealed class TileTitle : Control
{
    private const TextFormatFlags Flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
    private readonly string name, by, tag;
    private readonly Color muted;
    private readonly Font big = new("Segoe UI", 13.5F, FontStyle.Bold), small = new("Segoe UI", 10F), line = new("Segoe UI", 10.5F);

    public TileTitle(string title, string tagline, Color ink, Color muted)
    {
        const string suffix = " by Paker";
        by = title.EndsWith(suffix, StringComparison.Ordinal) && title != "Paker by Paker" ? "by Paker" : "";
        name = title.EndsWith(suffix, StringComparison.Ordinal) ? title.Substring(0, title.Length - suffix.Length) : title;
        tag = tagline; this.muted = muted;
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        BackColor = Color.Transparent; ForeColor = ink; Text = title;
        AccessibleRole = AccessibleRole.StaticText; AccessibleName = title; AccessibleDescription = tagline;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        int width = Width, bigH = TextRenderer.MeasureText(g, "Ag", big, Size.Empty, Flags).Height, gap = Math.Max(2, bigH / 5);
        int Measure(string s, Font f) => TextRenderer.MeasureText(g, s, f, Size.Empty, Flags).Width;

        // nazwa: słowa w wierszach, „by Paker” w ostatnim albo w osobnym
        var rows = new List<string>();
        foreach (var word in name.Split(' '))
            if (rows.Count > 0 && Measure(rows[^1] + " " + word, big) <= width) rows[^1] += " " + word;
            else rows.Add(word);
        int space = Measure("a a", big) - Measure("aa", big);
        bool own = by.Length > 0 && Measure(rows[^1], big) + space + Measure(by, small) > width;
        int smallH = TextRenderer.MeasureText(g, "Ag", small, Size.Empty, Flags).Height;
        const TextFormatFlags wrap = TextFormatFlags.NoPadding | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl | TextFormatFlags.EndEllipsis;
        int titleH = rows.Count * bigH + (own ? smallH : 0);
        int lineH = TextRenderer.MeasureText(g, "Ag", line, Size.Empty, Flags).Height;
        int room = Math.Max(lineH, (Height - titleH - gap) / lineH * lineH); // tylko całe wiersze
        int tagH = tag.Length == 0 ? 0 : Math.Min(room, TextRenderer.MeasureText(g, tag, line, new Size(width, 0), wrap).Height);
        int y = Math.Max(0, (Height - titleH - gap - tagH) / 2);

        for (int i = 0; i < rows.Count; i++, y += bigH)
        {
            TextRenderer.DrawText(g, rows[i], big, new Rectangle(0, y, width, bigH), ForeColor, Flags | TextFormatFlags.EndEllipsis);
            if (i == rows.Count - 1 && by.Length > 0 && !own)
                TextRenderer.DrawText(g, by, small, new Point(Measure(rows[i], big) + space, y + (bigH - smallH) * 3 / 4), muted, Flags);
        }
        if (own) { TextRenderer.DrawText(g, by, small, new Point(0, y), muted, Flags); y += smallH; }
        if (tagH > 0) TextRenderer.DrawText(g, tag, line, new Rectangle(0, y + gap, width, tagH), muted, wrap);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { big.Dispose(); small.Dispose(); line.Dispose(); }
        base.Dispose(disposing);
    }
}
