using Android.Graphics;
using Path = Android.Graphics.Path;

namespace PakerMenedzer.Droid;

/// <summary>Okrągłe flagi i ikony (motyw, ustawienia) rysowane kodem – ten sam wygląd co w programach Paker na Windows i w sieci.</summary>
internal static class PakerIcons
{
    public static readonly string[] Codes = { "pl", "en", "de", "fr", "es", "it", "pt", "nl", "cs", "sk", "uk", "ru", "tr", "zh" };

    private static Paint P(string hex) { var p = new Paint(PaintFlags.AntiAlias); p.SetStyle(Paint.Style.Fill); p.Color = Color.ParseColor(hex); return p; }
    private static void R(Canvas c, string hex, float x, float y, float w, float h) { using var p = P(hex); c.DrawRect(x, y, x + w, y + h, p); }
    private static void Disc(Canvas c, string hex, float cx, float cy, float r) { using var p = P(hex); c.DrawCircle(cx, cy, r, p); }
    private static void Ln(Canvas c, string hex, float w, float x1, float y1, float x2, float y2) { using var p = P(hex); p.StrokeWidth = w; p.SetStyle(Paint.Style.Stroke); c.DrawLine(x1, y1, x2, y2, p); }
    private static void H(Canvas c, string a, string b, string d) { R(c, a, 0, 0, 60, 14); R(c, b, 0, 13, 60, 14); R(c, d, 0, 26, 60, 14); }
    private static void V(Canvas c, string a, string b, string d) { R(c, a, 0, 0, 21, 40); R(c, b, 20, 0, 21, 40); R(c, d, 39, 0, 21, 40); }
    private static void Poly(Canvas c, string hex, params float[] xy)
    {
        using var p = P(hex); using var path = new Path(); path.MoveTo(xy[0], xy[1]);
        for (var i = 2; i < xy.Length; i += 2) path.LineTo(xy[i], xy[i + 1]);
        path.Close(); c.DrawPath(path, p);
    }
    private static void Star(Canvas c, string hex, float cx, float cy, float r)
    {
        var pts = new float[20];
        for (var i = 0; i < 10; i++) { var a = -Math.PI / 2 + i * Math.PI / 5; var rr = i % 2 == 1 ? r * 0.4 : r; pts[2 * i] = (float)(cx + rr * Math.Cos(a)); pts[2 * i + 1] = (float)(cy + rr * Math.Sin(a)); }
        Poly(c, hex, pts);
    }

    private static void Draw(Canvas c, string code)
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
            case "cs": R(c, "#ffffff", 0, 0, 60, 20); R(c, "#d7141a", 0, 20, 60, 20); Poly(c, "#11457e", 0, 0, 34, 20, 0, 40); break;
            case "sk":
                H(c, "#ffffff", "#0b4ea2", "#ee1c25");
                Poly(c, "#ffffff", 19, 8, 33, 8, 33, 22.5f, 26, 31, 19, 22.5f); Poly(c, "#ee1c25", 20, 9, 32, 9, 32, 22, 26, 30, 20, 22);
                Ln(c, "#ffffff", 2.2f, 26, 12, 26, 25); Ln(c, "#ffffff", 2.2f, 22, 17, 30, 17);
                break;
            case "uk": R(c, "#0057b7", 0, 0, 60, 20); R(c, "#ffd700", 0, 20, 60, 20); break;
            case "ru": H(c, "#ffffff", "#0039a6", "#d52b1e"); break;
            case "tr": R(c, "#e30a17", 0, 0, 60, 40); Disc(c, "#ffffff", 27, 20, 10); Disc(c, "#e30a17", 30, 20, 8); Star(c, "#ffffff", 38, 20, 5); break;
            case "zh": R(c, "#de2910", 0, 0, 60, 40); Star(c, "#ffde00", 22, 13, 7); Star(c, "#ffde00", 33, 5, 2.2f); Star(c, "#ffde00", 37, 11, 2.2f); Star(c, "#ffde00", 37, 18, 2.2f); Star(c, "#ffde00", 33, 24, 2.2f); break;
            default: R(c, "#888888", 0, 0, 60, 40); break;
        }
    }

    /// <summary>Okrągła flaga albo globus dla „języka systemu” (code = "auto").</summary>
    public static Bitmap Circle(string code, int size, Color fg)
    {
        var bmp = Bitmap.CreateBitmap(size, size, Bitmap.Config.Argb8888!)!;
        var c = new Canvas(bmp);
        float inner = size - 2;
        if (code == "auto")
        {
            using var pen = new Paint(PaintFlags.AntiAlias) { Color = fg, StrokeWidth = Math.Max(1.6f, size / 12f) };
            pen.SetStyle(Paint.Style.Stroke);
            c.DrawCircle(size / 2f, size / 2f, inner / 2f, pen);
            c.DrawLine(1, size / 2f, size - 1, size / 2f, pen);
            c.DrawOval(new RectF(size * 0.32f, 1, size * 0.68f, size - 1), pen);
            return bmp;
        }
        using var clip = new Path(); clip.AddCircle(size / 2f, size / 2f, inner / 2f, Path.Direction.Cw!);
        c.Save(); c.ClipPath(clip);
        var s = inner / 40f; c.Translate(1, 1); c.Scale(s, s); c.Translate(-10, 0);
        Draw(c, code);
        c.Restore();
        using var ring = new Paint(PaintFlags.AntiAlias) { Color = Color.Argb(150, 127, 127, 127), StrokeWidth = Math.Max(1f, size / 18f) };
        ring.SetStyle(Paint.Style.Stroke); c.DrawCircle(size / 2f, size / 2f, inner / 2f, ring);
        return bmp;
    }

    /// <summary>Ikona motywu: "auto" (pół koła), "light" (słońce), "dark" (księżyc).</summary>
    public static Bitmap Theme(string mode, int size, Color fg)
    {
        var bmp = Bitmap.CreateBitmap(size, size, Bitmap.Config.Argb8888!)!;
        var c = new Canvas(bmp); var s = size / 24f;
        using var fill = new Paint(PaintFlags.AntiAlias) { Color = fg };
        using var pen = new Paint(PaintFlags.AntiAlias) { Color = fg, StrokeWidth = Math.Max(1.6f, 1.8f * s), StrokeCap = Paint.Cap.Round };
        pen.SetStyle(Paint.Style.Stroke);
        switch (mode)
        {
            case "light":
                c.DrawCircle(12 * s, 12 * s, 4 * s, fill);
                for (var i = 0; i < 8; i++) { var a = i * Math.PI / 4; c.DrawLine((float)(12 * s + Math.Cos(a) * 7 * s), (float)(12 * s + Math.Sin(a) * 7 * s), (float)(12 * s + Math.Cos(a) * 10 * s), (float)(12 * s + Math.Sin(a) * 10 * s), pen); }
                break;
            case "dark":
                {
                    var lay = c.SaveLayer(0f, 0f, (float)size, (float)size, (Paint?)null);
                    c.DrawCircle(12 * s, 12 * s, 8 * s, fill);
                    using var clr = new Paint(PaintFlags.AntiAlias); clr.SetXfermode(new PorterDuffXfermode(PorterDuff.Mode.Clear!));
                    c.DrawCircle(16.5f * s, 9 * s, 7.5f * s, clr);
                    c.RestoreToCount(lay);
                }
                break;
            default:
                c.DrawCircle(12 * s, 12 * s, 9 * s, pen);
                c.DrawArc(new RectF(3 * s, 3 * s, 21 * s, 21 * s), 90, 180, true, fill);
                break;
        }
        return bmp;
    }

    public static Bitmap Gear(int size, Color fg)
    {
        var bmp = Bitmap.CreateBitmap(size, size, Bitmap.Config.Argb8888!)!;
        var c = new Canvas(bmp); float m = size / 2f, ro = size * 0.45f, ri = size * 0.335f;
        using var path = new Path(); path.SetFillType(Path.FillType.EvenOdd!);
        for (var i = 0; i < 8; i++)
        {
            double t = i * 2 * Math.PI / 8;
            float[] a = { (float)(-0.30), (float)(-0.19), 0.19f, 0.30f }; var r = new[] { ri, ro, ro, ri };
            for (var k = 0; k < 4; k++)
            {
                var x = (float)(m + r[k] * Math.Cos(t + a[k])); var y = (float)(m + r[k] * Math.Sin(t + a[k]));
                if (i == 0 && k == 0) path.MoveTo(x, y); else path.LineTo(x, y);
            }
        }
        path.Close();
        // cienki obrys, taki sam jak w wersjach webowych
        using var pen = new Paint(PaintFlags.AntiAlias) { Color = fg, StrokeWidth = size * 0.075f, StrokeJoin = Paint.Join.Round };
        pen.SetStyle(Paint.Style.Stroke); pen.SetPathEffect(new CornerPathEffect(size * 0.11f));
        c.DrawPath(path, pen); c.DrawCircle(m, m, size * 0.125f, pen);
        return bmp;
    }
}
