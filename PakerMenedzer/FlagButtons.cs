using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PakerMenedzer;

/// <summary>Flagi (okrągłe) i ikony motywu rysowane kodem – wspólne dla programów Paker na Windows.
/// Układ jak na stronie i w programach webowych: okrągły przycisk z flagą języka obok okrągłego przycisku motywu.</summary>
public static class PakerFlags
{
    public static readonly string[] Codes = { "pl", "en", "de", "fr", "es", "it", "pt", "nl", "cs", "sk", "uk", "ru", "tr", "zh" };

    private static Color C(string hex) => ColorTranslator.FromHtml(hex);

    private static void H(Graphics g, string a, string b, string c)
    {
        using var ba = new SolidBrush(C(a)); using var bb = new SolidBrush(C(b)); using var bc = new SolidBrush(C(c));
        g.FillRectangle(ba, 0, 0, 60, 14); g.FillRectangle(bb, 0, 13, 60, 14); g.FillRectangle(bc, 0, 26, 60, 14);
    }

    private static void V(Graphics g, string a, string b, string c)
    {
        using var ba = new SolidBrush(C(a)); using var bb = new SolidBrush(C(b)); using var bc = new SolidBrush(C(c));
        g.FillRectangle(ba, 0, 0, 21, 40); g.FillRectangle(bb, 20, 0, 21, 40); g.FillRectangle(bc, 39, 0, 21, 40);
    }

    private static void Star(Graphics g, float cx, float cy, float r, Color col)
    {
        var p = new PointF[10];
        for (var i = 0; i < 10; i++)
        {
            var a = -Math.PI / 2 + i * Math.PI / 5; var rr = i % 2 == 1 ? r * 0.4 : r;
            p[i] = new PointF((float)(cx + rr * Math.Cos(a)), (float)(cy + rr * Math.Sin(a)));
        }
        using var b = new SolidBrush(col); g.FillPolygon(b, p);
    }

    private static void Rect(Graphics g, string col, float x, float y, float w, float h) { using var b = new SolidBrush(C(col)); g.FillRectangle(b, x, y, w, h); }
    private static void Disc(Graphics g, string col, float cx, float cy, float r) { using var b = new SolidBrush(C(col)); g.FillEllipse(b, cx - r, cy - r, 2 * r, 2 * r); }
    private static void Line(Graphics g, string col, float w, float x1, float y1, float x2, float y2) { using var p = new Pen(C(col), w) { StartCap = LineCap.Flat, EndCap = LineCap.Flat }; g.DrawLine(p, x1, y1, x2, y2); }

    /// <summary>Rysuje flagę w układzie 60×40 (widoczny środek 10…50, bo flaga trafia do koła).</summary>
    private static void Draw(Graphics g, string code)
    {
        switch (code)
        {
            case "pl": Rect(g, "#ffffff", 0, 0, 60, 20); Rect(g, "#dc143c", 0, 20, 60, 20); break;
            case "en":
                Rect(g, "#012169", 0, 0, 60, 40);
                Line(g, "#ffffff", 8, 0, 0, 60, 40); Line(g, "#ffffff", 8, 60, 0, 0, 40);
                Line(g, "#c8102e", 3, 0, 0, 60, 40); Line(g, "#c8102e", 3, 60, 0, 0, 40);
                Line(g, "#ffffff", 13, 30, 0, 30, 40); Line(g, "#ffffff", 13, 0, 20, 60, 20);
                Line(g, "#c8102e", 7, 30, 0, 30, 40); Line(g, "#c8102e", 7, 0, 20, 60, 20);
                break;
            case "de": H(g, "#000000", "#dd0000", "#ffce00"); break;
            case "fr": V(g, "#0055a4", "#ffffff", "#ef4135"); break;
            case "es": Rect(g, "#c60b1e", 0, 0, 60, 40); Rect(g, "#ffc400", 0, 10, 60, 20); break;
            case "it": V(g, "#009246", "#ffffff", "#ce2b37"); break;
            case "pt": Rect(g, "#ff0000", 0, 0, 60, 40); Rect(g, "#006600", 0, 0, 24, 40); Disc(g, "#ffd400", 24, 20, 7); Disc(g, "#ffffff", 24, 20, 4); break;
            case "nl": H(g, "#ae1c28", "#ffffff", "#21468b"); break;
            case "cs":
                Rect(g, "#ffffff", 0, 0, 60, 20); Rect(g, "#d7141a", 0, 20, 60, 20);
                using (var b = new SolidBrush(C("#11457e"))) g.FillPolygon(b, new[] { new PointF(0, 0), new PointF(34, 20), new PointF(0, 40) });
                break;
            case "sk":
                H(g, "#ffffff", "#0b4ea2", "#ee1c25");
                using (var b = new SolidBrush(C("#ee1c25"))) using (var p = new Pen(Color.White, 1.2f))
                {
                    var sh = new[] { new PointF(20, 9), new PointF(32, 9), new PointF(32, 22), new PointF(26, 30), new PointF(20, 22) };
                    g.FillPolygon(b, sh); g.DrawPolygon(p, sh);
                }
                Line(g, "#ffffff", 2.2f, 26, 12, 26, 25); Line(g, "#ffffff", 2.2f, 22, 17, 30, 17);
                break;
            case "uk": Rect(g, "#0057b7", 0, 0, 60, 20); Rect(g, "#ffd700", 0, 20, 60, 20); break;
            case "ru": H(g, "#ffffff", "#0039a6", "#d52b1e"); break;
            case "tr": Rect(g, "#e30a17", 0, 0, 60, 40); Disc(g, "#ffffff", 27, 20, 10); Disc(g, "#e30a17", 30, 20, 8); Star(g, 38, 20, 5, Color.White); break;
            case "zh":
                Rect(g, "#de2910", 0, 0, 60, 40); var y = C("#ffde00");
                Star(g, 22, 13, 7, y); Star(g, 33, 5, 2.2f, y); Star(g, 37, 11, 2.2f, y); Star(g, 37, 18, 2.2f, y); Star(g, 33, 24, 2.2f, y);
                break;
            default: Rect(g, "#888888", 0, 0, 60, 40); break;
        }
    }

    /// <summary>Okrągła flaga (code = "pl", "en", …) albo globus dla „języka systemu” (code = "auto").</summary>
    public static Bitmap Circle(string code, int size, Color border, Color fg)
    {
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        var inner = new RectangleF(1, 1, size - 2, size - 2);
        if (code == "auto")
        {
            using var pen = new Pen(fg, Math.Max(1.4f, size / 12f));
            g.DrawEllipse(pen, inner);
            g.DrawLine(pen, inner.Left, size / 2f, inner.Right, size / 2f);
            g.DrawEllipse(pen, size * 0.32f, inner.Top, size * 0.36f, inner.Height);
            return bmp;
        }
        using (var clip = new GraphicsPath())
        {
            clip.AddEllipse(inner);
            var st = g.Save();
            g.SetClip(clip);
            g.TranslateTransform(0, 0);
            g.ScaleTransform((size - 2) / 40f, (size - 2) / 40f);
            g.TranslateTransform(-10 + 1 / ((size - 2) / 40f), 1 / ((size - 2) / 40f));
            Draw(g, code);
            g.Restore(st);
        }
        using (var pen = new Pen(Color.FromArgb(150, border), Math.Max(1f, size / 18f))) g.DrawEllipse(pen, inner);
        return bmp;
    }

    /// <summary>Ikona motywu: "auto" (pół koła), "light" (słońce), "dark" (księżyc).</summary>
    public static Bitmap GearIcon(int size, Color fg)
    {
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float c = size / 2f, ro = size * 0.44f, ri = size * 0.33f;
        using var path = new GraphicsPath(FillMode.Alternate);
        var pts = new List<PointF>();
        const int teeth = 8;
        for (int i = 0; i < teeth; i++)
        {
            double t = i * 2 * Math.PI / teeth;
            pts.Add(new PointF(c + (float)(ri * Math.Cos(t - 0.30)), c + (float)(ri * Math.Sin(t - 0.30))));
            pts.Add(new PointF(c + (float)(ro * Math.Cos(t - 0.19)), c + (float)(ro * Math.Sin(t - 0.19))));
            pts.Add(new PointF(c + (float)(ro * Math.Cos(t + 0.19)), c + (float)(ro * Math.Sin(t + 0.19))));
            pts.Add(new PointF(c + (float)(ri * Math.Cos(t + 0.30)), c + (float)(ri * Math.Sin(t + 0.30))));
        }
        path.AddPolygon(pts.ToArray());
        float rh = size * 0.15f;
        path.AddEllipse(c - rh, c - rh, rh * 2, rh * 2);
        using var br = new SolidBrush(fg);
        g.FillPath(br, path);
        return bmp;
    }

    public static Bitmap ThemeIcon(string mode, int size, Color fg)
    {
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var s = size / 24f; var w = Math.Max(1.4f, 1.8f * s);
        using var pen = new Pen(fg, w) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var br = new SolidBrush(fg);
        switch (mode)
        {
            case "light":
                g.FillEllipse(br, 8 * s, 8 * s, 8 * s, 8 * s);
                for (var i = 0; i < 8; i++)
                {
                    var a = i * Math.PI / 4; float c = 12 * s;
                    g.DrawLine(pen, c + (float)Math.Cos(a) * 7 * s, c + (float)Math.Sin(a) * 7 * s, c + (float)Math.Cos(a) * 10 * s, c + (float)Math.Sin(a) * 10 * s);
                }
                break;
            case "dark":
                using (var path = new GraphicsPath())
                {
                    path.AddEllipse(4 * s, 4 * s, 16 * s, 16 * s);
                    using var cut = new GraphicsPath(); cut.AddEllipse(9 * s, 1.5f * s, 15 * s, 15 * s);
                    using var r1 = new Region(path); r1.Exclude(cut); g.FillRegion(br, r1);
                }
                break;
            default:
                g.DrawEllipse(pen, 3 * s, 3 * s, 18 * s, 18 * s);
                g.FillPie(br, 3 * s, 3 * s, 18 * s, 18 * s, 90, 180);
                break;
        }
        return bmp;
    }
}

/// <summary>Okrągły przycisk z obrazkiem (flaga języka albo ikona motywu).</summary>
public sealed class PakerRoundButton : Control
{
    private bool _hover;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Image? Picture { get; set; }
    public PakerRoundButton(int size = 34)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Size = new Size(size, size); Cursor = Cursors.Hand; TabStop = true;
    }
    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode is Keys.Enter or Keys.Space) { OnClick(EventArgs.Empty); e.Handled = true; } base.OnKeyDown(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        if (_hover || Focused) { using var b = new SolidBrush(Color.FromArgb(46, 127, 127, 127)); g.FillEllipse(b, 0, 0, Width - 1, Height - 1); }
        if (Picture != null)
        {
            var pad = Math.Max(2, Width / 8);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(Picture, pad, pad, Width - 2 * pad, Height - 2 * pad);
        }
    }
}
