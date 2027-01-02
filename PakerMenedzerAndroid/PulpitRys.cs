using Android.Content;
using Android.Graphics;
using Android.Views;
using Paker.Desktop;
using Path = Android.Graphics.Path;

namespace PakerMenedzer.Droid;

/// <summary>Ikony i tapety Pulpitu – te same rysunki co na Windows (PulpitArt).</summary>
internal static class PulpitRys
{
    public static readonly string[] Wallpapers = { PulpitTapeta.Name, "noc", "swit", "las", "jasna" };
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Bitmap> Ready = new(); // widżet rysuje w innym wątku

    private static Paint P(string hex) => new(PaintFlags.AntiAlias) { Color = Color.ParseColor(hex) };
    private static Paint Pen(string hex, float w) { var p = P(hex); p.SetStyle(Paint.Style.Stroke); p.StrokeWidth = w; p.StrokeCap = Paint.Cap.Round; p.StrokeJoin = Paint.Join.Round; return p; }
    private static void Box(Canvas c, string hex, float x, float y, float w, float h, float r) { using var p = P(hex); c.DrawRoundRect(x, y, x + w, y + h, r, r, p); }
    private static void Poly(Canvas c, string hex, params float[] xy) { using var p = P(hex); using var path = Line(true, xy); c.DrawPath(path, p); }
    private static Path Line(bool close, params float[] xy) { var path = new Path(); path.MoveTo(xy[0], xy[1]); for (int i = 2; i < xy.Length; i += 2) path.LineTo(xy[i], xy[i + 1]); if (close) path.Close(); return path; }
    private static void Down(Canvas c, string top, string bottom, float x, float y, float w, float h, float r) { using var p = P(top); p.SetShader(new LinearGradient(0, y, 0, y + h, Color.ParseColor(top), Color.ParseColor(bottom), Shader.TileMode.Clamp!)); c.DrawRoundRect(x, y, x + w, y + h, r, r, p); }

    /// <summary>Rysunek w układzie 48×48; gotowe obrazki zostają w pamięci.</summary>
    private static Bitmap Draw(string key, int size, Action<Canvas> draw)
    {
        key += "@" + size; if (Ready.TryGetValue(key, out var old)) return old;
        var b = Bitmap.CreateBitmap(size, size, Bitmap.Config.Argb8888!)!; using var c = new Canvas(b); c.Scale(size / 48f, size / 48f); draw(c); return Ready[key] = b;
    }

    public static Bitmap Folder(int size) => Draw("folder", size, c => { Box(c, "#c2410c", 3, 8, 20, 14, 4); Box(c, "#c2410c", 3, 12, 42, 28, 4); Box(c, "#ffedd5", 8, 14, 32, 16, 2); Down(c, "#fdba74", "#f97316", 3, 18, 42, 23, 4); });

    private static (string Color, string Label) Kind(string ext) => ext switch
    {
        ".docx" or ".doc" or ".odt" or ".rtf" => ("#2563eb", "DOC"), ".xlsx" or ".xls" or ".ods" or ".csv" => ("#15803d", "XLS"), ".pptx" or ".ppt" or ".odp" => ("#c2410c", "PPT"), ".pdf" => ("#b91c1c", "PDF"),
        ".txt" or ".md" or ".log" => ("#475569", "TXT"), ".jpg" or ".jpeg" or ".png" or ".gif" or ".bmp" or ".webp" or ".heic" or ".tif" or ".tiff" => ("#0e7490", "IMG"),
        ".mp3" or ".wav" or ".flac" or ".ogg" or ".m4a" => ("#7e22ce", "AUD"), ".mp4" or ".mkv" or ".avi" or ".mov" or ".webm" => ("#6d28d9", "VID"), ".zip" or ".rar" or ".7z" or ".tar" or ".gz" => ("#a16207", "ZIP"), ".exe" or ".msi" => ("#334155", "EXE"),
        _ => ("#64748b", ext.Length is > 1 and <= 5 ? ext[1..].ToUpperInvariant() : "•••"),
    };

    public static Bitmap FileIcon(string ext, int size)
    {
        var (color, label) = Kind(ext.ToLowerInvariant());
        return Draw("plik" + color + label, size, c =>
        {
            Poly(c, "#ffffff", 9, 3, 29, 3, 39, 13, 39, 45, 9, 45); using (var edge = Pen("#94a3b8", 1.2f)) using (var sheet = Line(true, 9, 3, 29, 3, 39, 13, 39, 45, 9, 45)) c.DrawPath(sheet, edge);
            Poly(c, "#cbd5e1", 29, 3, 29, 13, 39, 13); using (var line = Pen("#cbd5e1", 1.6f)) { c.DrawLine(14, 18, 33, 18, line); c.DrawLine(14, 23, 28, 23, line); }
            Box(c, color, 5, 28, 34, 13, 3); using var text = P("#ffffff"); text.TextSize = label.Length > 4 ? 8 : 9.5f; text.TextAlign = Paint.Align.Center; text.SetTypeface(Typeface.DefaultBold); c.DrawText(label, 22, 38, text);
        });
    }

    public static Bitmap Trash(bool full, int size) => Draw("kosz" + full, size, c =>
    {
        if (full) { Poly(c, "#ffffff", 13, 13, 18, 3, 26, 13); Poly(c, "#ffffff", 22, 13, 31, 5, 36, 13); }
        Poly(c, "#cbd5e1", 10, 15, 38, 15, 35, 45, 13, 45); using (var line = Pen("#475569", 1.8f)) { using var can = Line(true, 10, 15, 38, 15, 35, 45, 13, 45); c.DrawPath(can, line); c.DrawLine(19, 21, 20, 39, line); c.DrawLine(24, 21, 24, 39, line); c.DrawLine(29, 21, 28, 39, line); }
        Box(c, "#475569", 7, 12, 34, 4.5f, 2);
    });

    public static Bitmap Vault(int size) => Draw("sejf", size, c =>
    {
        Box(c, "#0f172a", 9, 40, 7, 5, 1.5f); Box(c, "#0f172a", 32, 40, 7, 5, 1.5f); Down(c, "#94a3b8", "#475569", 4, 4, 40, 38, 5); Down(c, "#64748b", "#334155", 8.5f, 8.5f, 31, 29, 3);
        Box(c, "#1e293b", 5, 13, 4, 7, 1.5f); Box(c, "#1e293b", 5, 27, 4, 7, 1.5f);
        using (var spoke = Pen("#fdba74", 2.6f)) for (int i = 0; i < 3; i++) { double t = Math.PI / 3 * i; float dx = (float)Math.Cos(t) * 10, dy = (float)Math.Sin(t) * 10; c.DrawLine(25 - dx, 23 - dy, 25 + dx, 23 + dy, spoke); }
        using (var dial = P("#f97316")) c.DrawCircle(25, 23, 6, dial); using var hub = P("#ffedd5"); c.DrawCircle(25, 23, 2, hub);
    });

    public static Bitmap Note(int size) => Draw("karteczka", size, c => { Box(c, "#fef08a", 6, 5, 36, 38, 4); Box(c, "#facc15", 6, 5, 36, 9, 4); using var line = Pen("#a16207", 2); c.DrawLine(12, 22, 35, 22, line); c.DrawLine(12, 28, 35, 28, line); c.DrawLine(12, 34, 26, 34, line); });
    public static Bitmap Frame(int size) => Draw("ramka", size, c => { Box(c, "#60a5fa", 3, 6, 42, 36, 5); Box(c, "#0f172a", 6, 16, 36, 23, 3); Box(c, "#fdba74", 10, 21, 8, 8, 2); Box(c, "#86efac", 20, 21, 8, 8, 2); Box(c, "#fca5a5", 30, 21, 8, 8, 2); });
    public static Bitmap ClockIcon(int size) => Draw("zegar", size, c => { using (var rim = P("#f97316")) c.DrawCircle(24, 24, 20, rim); using (var face = P("#ffffff")) c.DrawCircle(24, 24, 16.5f, face); using var hand = Pen("#0f172a", 3); c.DrawLine(24, 24, 24, 13, hand); c.DrawLine(24, 24, 32, 28, hand); });
    public static Bitmap CalendarIcon(int size) => Draw("kalendarz", size, c => { Box(c, "#ffffff", 5, 7, 38, 36, 5); Box(c, "#dc2626", 5, 7, 38, 11, 5); Box(c, "#dc2626", 5, 13, 38, 5, 0); for (int i = 0; i < 9; i++) Box(c, i == 4 ? "#f97316" : "#94a3b8", 10 + i % 3 * 11, 21 + i / 3 * 7, 6, 5, 1); });
    public static Bitmap WidgetIcon(int size) => Draw("widzet", size, c => { Box(c, "#0f172a", 11, 2, 26, 44, 5); Box(c, "#1e293b", 13, 6, 22, 35, 2); for (int i = 0; i < 6; i++) Box(c, i % 3 == 0 ? "#f97316" : i % 3 == 1 ? "#60a5fa" : "#86efac", 15.5f + i % 2 * 9.5f, 10 + i / 2 * 9.5f, 7, 7, 2); });
    public static Bitmap SortIcon(int size) => Draw("uloz", size, c => { Box(c, "#f97316", 5, 6, 16, 16, 4); Box(c, "#60a5fa", 27, 6, 16, 16, 4); Box(c, "#86efac", 5, 27, 16, 16, 4); Box(c, "#facc15", 27, 27, 16, 16, 4); });

    /// <summary>Chmura ze stanem: kreska = niepołączona, kropka = stan.</summary>
    public static Bitmap Cloud(PulpitLink.Mood mood, int size) => Draw("chmura" + mood, size, c =>
    {
        using (var blue = P("#0284c7")) { c.DrawOval(3, 20, 22, 39, blue); c.DrawOval(12, 9, 35, 32, blue); c.DrawOval(26, 18, 46, 39, blue); c.DrawRect(12, 25, 36, 39, blue); }
        using (var arrow = Pen("#ffffff", 3.2f)) { c.DrawLine(24, 34, 24, 20, arrow); using var head = Line(false, 18, 26, 24, 20, 30, 26); c.DrawPath(head, arrow); }
        if (mood == PulpitLink.Mood.Off) { using var off = Pen("#dc2626", 3.4f); c.DrawLine(8, 42, 40, 6, off); return; }
        using (var ring = P("#ffffff")) c.DrawCircle(38, 38, 9, ring);
        using var dot = P(mood switch { PulpitLink.Mood.Good => "#16a34a", PulpitLink.Mood.Problem => "#dc2626", _ => "#eab308" }); c.DrawCircle(38, 38, 7, dot);
    });

    public static Bitmap Mark(SyncEvent.What kind, int size) => Draw("znak" + kind, size, c =>
    {
        using (var fill = P(kind switch
        {
            SyncEvent.What.Sent or SyncEvent.What.SentChange => "#15803d", SyncEvent.What.Got or SyncEvent.What.GotChange => "#1d4ed8", SyncEvent.What.Problem => "#b91c1c",
            SyncEvent.What.Conflict => "#b45309", SyncEvent.What.Restored => "#6d28d9", _ => "#475569",
        })) c.DrawCircle(24, 24, 23, fill);
        using var pen = Pen("#ffffff", 4); void L(params float[] xy) { using var path = Line(false, xy); c.DrawPath(path, pen); }
        switch (kind)
        {
            case SyncEvent.What.Sent or SyncEvent.What.SentChange: L(24, 35, 24, 14); L(15, 23, 24, 14, 33, 23); break;
            case SyncEvent.What.Got or SyncEvent.What.GotChange: L(24, 13, 24, 34); L(15, 25, 24, 34, 33, 25); break;
            case SyncEvent.What.Moved: L(13, 24, 34, 24); L(25, 15, 34, 24, 25, 33); break;
            case SyncEvent.What.Restored: L(35, 24, 14, 24); L(23, 15, 14, 24, 23, 33); break;
            case SyncEvent.What.TrashedOnDrive or SyncEvent.What.TrashedHere: L(17, 17, 31, 31); L(31, 17, 17, 31); break;
            default: L(24, 13, 24, 26); using (var dot = P("#ffffff")) c.DrawCircle(24, 34, 3, dot); break;
        }
    });

    /// <summary>Tapeta „Paker” ma barwy strony i programów, więc napisy i płytki też są w ich kolorach; na pozostałych zostają białe z cieniem.</summary>
    public static bool Soft { get; set; } = true;
    public static Color Fore => Soft ? Ui.Ink : Color.White;
    public static Color Pale => Soft ? Ui.Muted : Color.ParseColor("#CBD5E1");
    public static Color Sunday => Soft ? Ui.Notice : Color.ParseColor("#FDBA74");
    public static Color Edge => Soft ? Ui.Line : Color.Argb(70, 255, 255, 255);
    public static Color Plate(int dark) => Soft ? Clear(Ui.Card, 205) : Color.Argb(dark, 15, 23, 42);
    /// <summary>Szkło jak w Launcherze by Paker: belka u góry, dok na dole i kafelek pod ikoną.</summary>
    public static Color Glass => Clear(Ui.Card, 214);
    public static Color Tile => Soft ? Clear(Ui.Card, Ui.Dark ? 120 : 140) : Color.Argb(96, 15, 23, 42);
    public static Color Clear(Color c, int alpha) => Color.Argb(alpha, c.R, c.G, c.B);
    /// <summary>Podpis na tapecie.</summary>
    public static void Caption(Context c, Android.Widget.TextView text)
    {
        text.SetTextColor(Fore);
        if (Soft) { text.SetShadowLayer(0, 0, 0, Color.Transparent); text.SetTypeface(Typeface.Create("sans-serif-medium", TypefaceStyle.Normal), TypefaceStyle.Normal); }
        else text.SetShadowLayer(Ui.Dp(c, 2), 0, Ui.Dp(c, 1), Color.Black);
    }

    /// <summary>Tapeta „Paker” ze strony albo niebo i trzy fale.</summary>
    public sealed class Wall : View
    {
        public string Name = PulpitTapeta.Name; private Bitmap? soft, own; private bool dark;
        public Wall(Context c) : base(c) { }
        protected override void OnDraw(Canvas canvas)
        {
            base.OnDraw(canvas); float w = Width, h = Height; if (w < 1 || h < 1) return;
            if (Name == PulpitLink.OwnWall && (own ??= BitmapFactory.DecodeFile(PulpitLink.OwnFile)) is { } picture)
            {
                float k = Math.Max(w / picture.Width, h / picture.Height), pw = picture.Width * k, ph = picture.Height * k; using var fine = new Paint(PaintFlags.FilterBitmap); using var to = new RectF((w - pw) / 2, (h - ph) / 2, (w + pw) / 2, (h + ph) / 2); canvas.DrawBitmap(picture, null, to, fine); return;
            }
            if (Name == PulpitTapeta.Name)
            {
                int sw = Math.Clamp(Width / 6, 2, 400), sh = Math.Clamp(Height / 6, 2, 400);
                if (soft == null || soft.Width != sw || soft.Height != sh || dark != Ui.Dark) { soft?.Dispose(); dark = Ui.Dark; soft = Bitmap.CreateBitmap(PulpitTapeta.Pixels(sw, sh, dark), sw, sh, Bitmap.Config.Argb8888!)!; }
                using var smooth = new Paint(PaintFlags.FilterBitmap | PaintFlags.Dither); using var all = new RectF(0, 0, w, h); canvas.DrawBitmap(soft, null, all, smooth); return;
            }
            var (top, bottom, waves) = Name switch
            {
                "swit" => ("#312e81", "#fb923c", new[] { "#be185d", "#9d174d", "#4c1d95" }), "las" => ("#0f766e", "#052e16", new[] { "#115e59", "#14532d", "#052e16" }),
                "jasna" => ("#7dd3fc", "#0284c7", new[] { "#38bdf8", "#0ea5e9", "#0369a1" }), _ => ("#0f172a", "#1e293b", new[] { "#7c2d12", "#9a3412", "#0b1120" }),
            };
            Down(canvas, top, bottom, 0, 0, w, h, 0);
            for (int i = 0; i < 3; i++)
            {
                float y = h * (0.60f + i * 0.13f), a = h * 0.10f; bool even = i % 2 == 0; using var p = P(waves[i]); p.Alpha = i == 2 ? 235 : 150;
                using var wave = new Path(); wave.MoveTo(0, y + a * (even ? 1 : -0.4f)); wave.CubicTo(w * 0.33f, y - a * 1.6f, w * 0.6f, y + a * 1.8f, w, y - a * (even ? 0.8f : -0.6f)); wave.LineTo(w, h); wave.LineTo(0, h); wave.Close(); canvas.DrawPath(wave, p);
            }
        }
    }
}
