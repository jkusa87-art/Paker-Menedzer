using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Paker.Menedzer.Linux;

/// <summary>Okrągłe ikony paska Paker (ustawienia, tryb, język) rysowane kodem – jak w programach na Windows i w sieci.</summary>
internal sealed class PakerGlyph : Control
{
    public static readonly string[] Codes = { "pl", "en", "de", "fr", "es", "it", "pt", "nl", "cs", "sk", "uk", "ru", "tr", "zh" };
    private readonly string _kind;
    public PakerGlyph(string kind, double size) { _kind = kind; Width = Height = size; IsHitTestVisible = false; }

    private static IBrush B(string hex) => new SolidColorBrush(Color.Parse(hex));
    private static void R(DrawingContext c, string hex, double x, double y, double w, double h) => c.DrawRectangle(B(hex), null, new Rect(x, y, w, h));
    private static void Ln(DrawingContext c, string hex, double w, double x1, double y1, double x2, double y2) => c.DrawLine(new Pen(B(hex), w), new Point(x1, y1), new Point(x2, y2));
    private static void Disc(DrawingContext c, string hex, double cx, double cy, double r) => c.DrawEllipse(B(hex), null, new Point(cx, cy), r, r);
    private static void H(DrawingContext c, string a, string b, string d) { R(c, a, 0, 0, 60, 14); R(c, b, 0, 13, 60, 14); R(c, d, 0, 26, 60, 14); }
    private static void V(DrawingContext c, string a, string b, string d) { R(c, a, 0, 0, 21, 40); R(c, b, 20, 0, 21, 40); R(c, d, 39, 0, 21, 40); }
    private static void Poly(DrawingContext c, IBrush fill, params double[] xy)
    {
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(new Point(xy[0], xy[1]), true);
            for (var i = 2; i < xy.Length; i += 2) ctx.LineTo(new Point(xy[i], xy[i + 1]));
            ctx.EndFigure(true);
        }
        c.DrawGeometry(fill, null, g);
    }
    private static void Star(DrawingContext c, string hex, double cx, double cy, double r)
    {
        var p = new double[20];
        for (var i = 0; i < 10; i++) { var a = -Math.PI / 2 + i * Math.PI / 5; var rr = i % 2 == 1 ? r * 0.4 : r; p[2 * i] = cx + rr * Math.Cos(a); p[2 * i + 1] = cy + rr * Math.Sin(a); }
        Poly(c, B(hex), p);
    }

    private static void Flag(DrawingContext c, string code)
    {
        switch (code)
        {
            case "pl": R(c, "#ffffff", 0, 0, 60, 20); R(c, "#dc143c", 0, 20, 60, 20); break;
            case "en":
                R(c, "#012169", 0, 0, 60, 40);
                Ln(c, "#ffffff", 8, 0, 0, 60, 40); Ln(c, "#ffffff", 8, 60, 0, 0, 40);
                Ln(c, "#c8102e", 3, 0, 0, 60, 40); Ln(c, "#c8102e", 3, 60, 0, 0, 40);
                Ln(c, "#ffffff", 13, 30, 0, 30, 40); Ln(c, "#ffffff", 13, 0, 20, 60, 20);
                Ln(c, "#c8102e", 7, 30, 0, 30, 40); Ln(c, "#c8102e", 7, 0, 20, 60, 20);
                break;
            case "de": H(c, "#000000", "#dd0000", "#ffce00"); break;
            case "fr": V(c, "#0055a4", "#ffffff", "#ef4135"); break;
            case "es": R(c, "#c60b1e", 0, 0, 60, 40); R(c, "#ffc400", 0, 10, 60, 20); break;
            case "it": V(c, "#009246", "#ffffff", "#ce2b37"); break;
            case "pt": R(c, "#ff0000", 0, 0, 60, 40); R(c, "#006600", 0, 0, 24, 40); Disc(c, "#ffd400", 24, 20, 7); Disc(c, "#ffffff", 24, 20, 4); break;
            case "nl": H(c, "#ae1c28", "#ffffff", "#21468b"); break;
            case "cs": R(c, "#ffffff", 0, 0, 60, 20); R(c, "#d7141a", 0, 20, 60, 20); Poly(c, B("#11457e"), 0, 0, 34, 20, 0, 40); break;
            case "sk":
                H(c, "#ffffff", "#0b4ea2", "#ee1c25");
                Poly(c, B("#ffffff"), 19, 8, 33, 8, 33, 22.5, 26, 31, 19, 22.5); Poly(c, B("#ee1c25"), 20, 9, 32, 9, 32, 22, 26, 30, 20, 22);
                Ln(c, "#ffffff", 2.2, 26, 12, 26, 25); Ln(c, "#ffffff", 2.2, 22, 17, 30, 17);
                break;
            case "uk": R(c, "#0057b7", 0, 0, 60, 20); R(c, "#ffd700", 0, 20, 60, 20); break;
            case "ru": H(c, "#ffffff", "#0039a6", "#d52b1e"); break;
            case "tr": R(c, "#e30a17", 0, 0, 60, 40); Disc(c, "#ffffff", 27, 20, 10); Disc(c, "#e30a17", 30, 20, 8); Star(c, "#ffffff", 38, 20, 5); break;
            case "zh": R(c, "#de2910", 0, 0, 60, 40); Star(c, "#ffde00", 22, 13, 7); Star(c, "#ffde00", 33, 5, 2.2); Star(c, "#ffde00", 37, 11, 2.2); Star(c, "#ffde00", 37, 18, 2.2); Star(c, "#ffde00", 33, 24, 2.2); break;
            default: R(c, "#888888", 0, 0, 60, 40); break;
        }
    }

    public override void Render(DrawingContext c)
    {
        var s = Width; var fg = (ActualThemeVariant == Avalonia.Styling.ThemeVariant.Dark ? Brushes.White : Brushes.Black);
        var pen = new Pen(fg, Math.Max(1.4, s / 13));
        if (_kind == "auto" || _kind.StartsWith("flag:"))
        {
            var code = _kind == "auto" ? "auto" : _kind[5..];
            if (code == "auto")
            {
                c.DrawEllipse(null, pen, new Point(s / 2, s / 2), s / 2 - 1, s / 2 - 1);
                c.DrawLine(pen, new Point(1, s / 2), new Point(s - 1, s / 2));
                c.DrawEllipse(null, pen, new Point(s / 2, s / 2), s * 0.18, s / 2 - 1);
                return;
            }
            using (c.PushClip(new Rect(0, 0, s, s)))
            using (c.PushGeometryClip(new EllipseGeometry(new Rect(1, 1, s - 2, s - 2))))
            using (c.PushTransform(Matrix.CreateTranslation(-10, 0) * Matrix.CreateScale((s - 2) / 40, (s - 2) / 40) * Matrix.CreateTranslation(1, 1)))
                Flag(c, code);
            c.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(150, 127, 127, 127)), 1), new Point(s / 2, s / 2), s / 2 - 1, s / 2 - 1);
            return;
        }
        var k = s / 24.0; var p2 = new Pen(fg, Math.Max(1.4, 1.8 * k), lineCap: PenLineCap.Round);
        switch (_kind)
        {
            case "theme-light":
                c.DrawEllipse(fg, null, new Point(12 * k, 12 * k), 4 * k, 4 * k);
                for (var i = 0; i < 8; i++) { var a = i * Math.PI / 4; c.DrawLine(p2, new Point(12 * k + Math.Cos(a) * 7 * k, 12 * k + Math.Sin(a) * 7 * k), new Point(12 * k + Math.Cos(a) * 10 * k, 12 * k + Math.Sin(a) * 10 * k)); }
                break;
            case "theme-dark":
                var moon = new CombinedGeometry(GeometryCombineMode.Exclude, new EllipseGeometry(new Rect(4 * k, 4 * k, 16 * k, 16 * k)), new EllipseGeometry(new Rect(9 * k, 1.5 * k, 15 * k, 15 * k)));
                c.DrawGeometry(fg, null, moon);
                break;
            case "theme-auto":
                c.DrawEllipse(null, p2, new Point(12 * k, 12 * k), 9 * k, 9 * k);
                var half = new StreamGeometry();
                using (var g = half.Open()) { g.BeginFigure(new Point(12 * k, 3 * k), true); g.ArcTo(new Point(12 * k, 21 * k), new Size(9 * k, 9 * k), 0, false, SweepDirection.CounterClockwise); g.EndFigure(true); }
                c.DrawGeometry(fg, null, half);
                break;
            default: // gear
                var m = s / 2; double ro = s * 0.44, ri = s * 0.33;
                var gear = new StreamGeometry();
                using (var g = gear.Open())
                {
                    var first = true;
                    for (var i = 0; i < 8; i++)
                    {
                        var t = i * 2 * Math.PI / 8; double[] a = { -0.30, -0.19, 0.19, 0.30 }; double[] r = { ri, ro, ro, ri };
                        for (var q = 0; q < 4; q++)
                        {
                            var pt = new Point(m + r[q] * Math.Cos(t + a[q]), m + r[q] * Math.Sin(t + a[q]));
                            if (first) { g.BeginFigure(pt, true); first = false; } else g.LineTo(pt);
                        }
                    }
                    g.EndFigure(true);
                }
                var hole = new EllipseGeometry(new Rect(m - s * 0.15, m - s * 0.15, s * 0.3, s * 0.3));
                c.DrawGeometry(fg, null, new CombinedGeometry(GeometryCombineMode.Exclude, gear, hole));
                break;
        }
    }
}
