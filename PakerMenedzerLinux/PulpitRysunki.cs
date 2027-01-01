using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using Paker.Desktop;

namespace Paker.Menedzer.Linux;

/// <summary>Ikony i tapety Pulpitu – te same rysunki co na Windows (PulpitArt) i Androidzie (PulpitRys).</summary>
internal static class Rys
{
    public static bool Dark => Application.Current?.ActualThemeVariant == ThemeVariant.Dark;
    /// <summary>Na tapecie „Paker” napisy i płytki mają barwy strony, na pozostałych są białe z cieniem.</summary>
    public static bool Soft = true;
    public static IBrush B(string hex) => new SolidColorBrush(Color.Parse(hex));
    public static IBrush Ink => B(Dark ? "#e8edf6" : "#0f172a");
    public static IBrush Muted => B(Dark ? "#aab6c8" : "#475569");
    public static IBrush Card => B(Dark ? "#141b2a" : "#ffffff");
    public static IBrush Line => B(Dark ? "#2a3448" : "#dbe2ec");
    public static IBrush Fore => Soft ? Ink : Brushes.White;
    public static IBrush Plate => Soft ? B(Dark ? "#cd141b2a" : "#cdffffff") : B("#a00f172a");
    public static IBrush Edge => Soft ? Line : B("#46ffffff");
    public static IBrush Sunday => Soft && !Dark ? B("#9a3412") : B("#fdba74");
    public static IBrush Mark => Soft ? B(Dark ? "#44f97316" : "#33f97316") : B("#55ffffff");
    public static readonly IBrush Accent = B("#f97316"), OnAccent = B("#101828");

    private static readonly ConcurrentDictionary<string, Bitmap> Ready = new();
    private static Pen Pen(string hex, double w) => new(B(hex), w, null, PenLineCap.Round, PenLineJoin.Round);
    private static void Box(DrawingContext c, string hex, double x, double y, double w, double h, double r) => c.DrawRectangle(B(hex), null, new Rect(x, y, w, h), r, r);
    private static void Down(DrawingContext c, string top, string bottom, double x, double y, double w, double h, double r) => c.DrawRectangle(new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative), GradientStops = { new GradientStop(Color.Parse(top), 0), new GradientStop(Color.Parse(bottom), 1) } }, null, new Rect(x, y, w, h), r, r);
    private static StreamGeometry Path(bool close, params double[] xy)
    {
        var g = new StreamGeometry(); using var s = g.Open(); s.BeginFigure(new Point(xy[0], xy[1]), close);
        for (int i = 2; i < xy.Length; i += 2) s.LineTo(new Point(xy[i], xy[i + 1]));
        s.EndFigure(close); return g;
    }
    private static void Poly(DrawingContext c, string hex, params double[] xy) => c.DrawGeometry(B(hex), null, Path(true, xy));
    private static void Ln(DrawingContext c, Pen p, double a, double b, double x, double y) => c.DrawLine(p, new Point(a, b), new Point(x, y));
    private static void Disc(DrawingContext c, string hex, double x, double y, double r) => c.DrawEllipse(B(hex), null, new Point(x, y), r, r);

    /// <summary>Rysunek w układzie 48×48, zapamiętany w trzykrotnej wielkości.</summary>
    private static Bitmap Draw(string key, Action<DrawingContext> draw) => Ready.GetOrAdd(key, _ =>
    {
        var b = new RenderTargetBitmap(new PixelSize(144, 144)); using var c = b.CreateDrawingContext(); using (c.PushTransform(Matrix.CreateScale(3, 3))) draw(c); return b;
    });

    public static Bitmap Folder => Draw("folder", c => { Box(c, "#c2410c", 3, 8, 20, 14, 4); Box(c, "#c2410c", 3, 12, 42, 28, 4); Box(c, "#ffedd5", 8, 14, 32, 16, 2); Down(c, "#fdba74", "#f97316", 3, 18, 42, 23, 4); });

    private static (string Color, string Label) Kind(string ext) => ext switch
    {
        ".docx" or ".doc" or ".odt" or ".rtf" => ("#2563eb", "DOC"), ".xlsx" or ".xls" or ".ods" or ".csv" => ("#15803d", "XLS"), ".pptx" or ".ppt" or ".odp" => ("#c2410c", "PPT"), ".pdf" => ("#b91c1c", "PDF"),
        ".txt" or ".md" or ".log" => ("#475569", "TXT"), ".jpg" or ".jpeg" or ".png" or ".gif" or ".bmp" or ".webp" or ".heic" or ".tif" or ".tiff" => ("#0e7490", "IMG"),
        ".mp3" or ".wav" or ".flac" or ".ogg" or ".m4a" => ("#7e22ce", "AUD"), ".mp4" or ".mkv" or ".avi" or ".mov" or ".webm" => ("#6d28d9", "VID"), ".zip" or ".rar" or ".7z" or ".tar" or ".gz" => ("#a16207", "ZIP"), ".exe" or ".msi" => ("#334155", "EXE"),
        _ => ("#64748b", ext.Length is > 1 and <= 5 ? ext[1..].ToUpperInvariant() : "•••"),
    };

    public static Bitmap FileIcon(string name)
    {
        var (color, label) = Kind(System.IO.Path.GetExtension(name).ToLowerInvariant());
        return Draw("plik" + color + label, c =>
        {
            c.DrawGeometry(Brushes.White, Pen("#94a3b8", 1.2), Path(true, 9, 3, 29, 3, 39, 13, 39, 45, 9, 45)); Poly(c, "#cbd5e1", 29, 3, 29, 13, 39, 13);
            var line = Pen("#cbd5e1", 1.6); Ln(c, line, 14, 18, 33, 18); Ln(c, line, 14, 23, 28, 23); Box(c, color, 5, 28, 34, 13, 3);
            var t = new FormattedText(label, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.Bold), label.Length > 4 ? 8 : 9.5, Brushes.White);
            c.DrawText(t, new Point(22 - t.Width / 2, 34.5 - t.Height / 2));
        });
    }

    public static Bitmap Trash(bool full) => Draw("kosz" + full, c =>
    {
        if (full) { Poly(c, "#ffffff", 13, 13, 18, 3, 26, 13); Poly(c, "#ffffff", 22, 13, 31, 5, 36, 13); }
        var line = Pen("#475569", 1.8); c.DrawGeometry(B("#cbd5e1"), line, Path(true, 10, 15, 38, 15, 35, 45, 13, 45)); Ln(c, line, 19, 21, 20, 39); Ln(c, line, 24, 21, 24, 39); Ln(c, line, 29, 21, 28, 39); Box(c, "#475569", 7, 12, 34, 4.5, 2);
    });

    public static Bitmap Vault(bool open) => Draw("sejf" + open, c =>
    {
        Box(c, "#0f172a", 9, 40, 7, 5, 1.5); Box(c, "#0f172a", 32, 40, 7, 5, 1.5); Down(c, "#94a3b8", "#475569", 4, 4, 40, 38, 5); Down(c, "#64748b", "#334155", 8.5, 8.5, 31, 29, 3); Box(c, "#1e293b", 5, 13, 4, 7, 1.5); Box(c, "#1e293b", 5, 27, 4, 7, 1.5);
        for (int i = 0; i < 3; i++) { double t = Math.PI / 3 * i, dx = Math.Cos(t) * 10, dy = Math.Sin(t) * 10; Ln(c, Pen("#fdba74", 2.6), 25 - dx, 23 - dy, 25 + dx, 23 + dy); }
        Disc(c, "#f97316", 25, 23, 6); Disc(c, "#ffedd5", 25, 23, 2);
        if (open) { Disc(c, "#ffffff", 38, 38, 8); Disc(c, "#16a34a", 38, 38, 6.4); c.DrawGeometry(null, Pen("#ffffff", 2.2), Path(false, 35, 38, 37.4, 40.4, 41.4, 35.6)); }
    });

    public static Bitmap Photos => Draw("zdjecia", c => { Box(c, "#ffffff", 3, 6, 42, 36, 5); Box(c, "#93c5fd", 6, 9, 36, 30, 3); Disc(c, "#fb923c", 33, 17, 4.5); Poly(c, "#15803d", 6, 39, 19, 20, 32, 39); Poly(c, "#16a34a", 22, 39, 32, 27, 42, 39); });

    /// <summary>Chmura ze stanem: kreska = niepołączona, kropka = stan.</summary>
    public static Bitmap Cloud(PulpitChmura.Mood? mood) => Draw("chmura" + mood, c =>
    {
        c.DrawEllipse(B("#0284c7"), null, new Rect(3, 20, 19, 19)); c.DrawEllipse(B("#0284c7"), null, new Rect(12, 9, 23, 23)); c.DrawEllipse(B("#0284c7"), null, new Rect(26, 18, 20, 21)); Box(c, "#0284c7", 12, 25, 24, 14, 0);
        var arrow = Pen("#ffffff", 3.2); Ln(c, arrow, 24, 34, 24, 20); c.DrawGeometry(null, arrow, Path(false, 18, 26, 24, 20, 30, 26));
        if (mood == null) return;
        if (mood == PulpitChmura.Mood.Off) { Ln(c, Pen("#dc2626", 3.4), 8, 42, 40, 6); return; }
        Disc(c, "#ffffff", 38, 38, 9); Disc(c, mood switch { PulpitChmura.Mood.Good => "#16a34a", PulpitChmura.Mood.Problem => "#dc2626", _ => "#eab308" }, 38, 38, 7);
    });

    public static Bitmap Mini(string kind) => Draw("mini" + kind, c =>
    {
        var p = Pen(Dark ? "#e8edf6" : "#0f172a", 4);
        if (kind.StartsWith("szukaj")) { c.DrawEllipse(null, p, new Point(20, 20), 12, 12); Ln(c, p, 29, 29, 42, 42); }
        else foreach (var (x, y, dx, dy) in new[] { (7, 7, 1, 1), (41, 7, -1, 1), (7, 41, 1, -1), (41, 41, -1, -1) }) c.DrawGeometry(null, p, Path(false, x + 11 * dx, y, x, y, x, y + 11 * dy));
    });

    public static readonly string[] Wallpapers = { PulpitTapeta.Name, "noc", "swit", "las", "jasna" };

    /// <summary>Tapeta „Paker” ze strony, niebo i trzy fale albo własny obraz.</summary>
    public sealed class Tapeta : Control
    {
        private WriteableBitmap? soft; private (int, int, bool) made;
        public string Name2 = PulpitTapeta.Name; public Bitmap? Own;

        public override void Render(DrawingContext c)
        {
            double w = Bounds.Width, h = Bounds.Height; if (w < 1 || h < 1) return;
            var all = new Rect(0, 0, w, h);
            if (Own != null)
            {
                double k = Math.Max(w / Own.Size.Width, h / Own.Size.Height), sw = w / k, sh = h / k;
                using (c.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.HighQuality })) c.DrawImage(Own, new Rect((Own.Size.Width - sw) / 2, (Own.Size.Height - sh) / 2, sw, sh), all);
                return;
            }
            if (Name2 == PulpitTapeta.Name)
            {
                int sw = Math.Clamp((int)w / 4, 2, 640), sh = Math.Clamp((int)h / 4, 2, 640);
                if (soft == null || made != (sw, sh, Dark))
                {
                    soft?.Dispose(); made = (sw, sh, Dark); soft = new WriteableBitmap(new PixelSize(sw, sh), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
                    var pixels = PulpitTapeta.Pixels(sw, sh, Dark); using var f = soft.Lock(); for (int y = 0; y < sh; y++) Marshal.Copy(pixels, y * sw, f.Address + y * f.RowBytes, sw);
                }
                using (c.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.HighQuality })) c.DrawImage(soft, all);
                return;
            }
            var (top, bottom, waves) = Name2 switch
            {
                "swit" => ("#312e81", "#fb923c", new[] { "#be185d", "#9d174d", "#4c1d95" }), "las" => ("#0f766e", "#052e16", new[] { "#115e59", "#14532d", "#052e16" }),
                "jasna" => ("#7dd3fc", "#0284c7", new[] { "#38bdf8", "#0ea5e9", "#0369a1" }), _ => ("#0f172a", "#1e293b", new[] { "#7c2d12", "#9a3412", "#0b1120" }),
            };
            Down(c, top, bottom, 0, 0, w, h, 0);
            for (int i = 0; i < 3; i++)
            {
                double y = h * (0.60 + i * 0.13), a = h * 0.10; bool even = i % 2 == 0; var g = new StreamGeometry();
                using (var s = g.Open()) { s.BeginFigure(new Point(0, y + a * (even ? 1 : -0.4)), true); s.CubicBezierTo(new Point(w * .33, y - a * 1.6), new Point(w * .6, y + a * 1.8), new Point(w, y - a * (even ? .8 : -.6))); s.LineTo(new Point(w, h)); s.LineTo(new Point(0, h)); s.EndFigure(true); }
                using (c.PushOpacity(i == 2 ? .92 : .59)) c.DrawGeometry(B(waves[i]), null, g);
            }
        }
    }
}
