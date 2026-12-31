using System.Drawing.Drawing2D;
using Paker.Desktop;

namespace PakerMenedzer;

/// <summary>Ikony i tapety Pulpitu Paker rysowane w kodzie – ostre w każdej skali ekranu.</summary>
internal static class PulpitArt
{
    public static readonly string[] Wallpapers = { PulpitTapeta.Name, "noc", "swit", "las", "jasna" };

    private static Color C(string hex) => ColorTranslator.FromHtml(hex);

    public static GraphicsPath Box(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Max(1, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
        path.AddArc(r.Left, r.Top, d, d, 180, 90); path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static void Fill(Graphics g, string color, RectangleF r, float radius)
    {
        using var brush = new SolidBrush(C(color)); using var path = Box(r, radius); g.FillPath(brush, path);
    }

    private static void Text(Graphics g, string text, Color color, RectangleF r, float size)
    {
        using var font = new Font("Segoe UI", size, FontStyle.Bold, GraphicsUnit.Pixel);
        using var brush = new SolidBrush(color);
        using var format = new StringFormat(StringFormatFlags.NoWrap) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(text, font, brush, r, format);
    }

    /// <summary>Rysuje w układzie 48×48 wewnątrz podanego kwadratu.</summary>
    private static void Scaled(Graphics g, Rectangle at, Action draw)
    {
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(at.X, at.Y); g.ScaleTransform(at.Width / 48f, at.Height / 48f);
        draw();
        g.Restore(state);
    }

    public static void Folder(Graphics g, Rectangle at) => Scaled(g, at, () =>
    {
        Fill(g, "#c2410c", new RectangleF(3, 8, 20, 14), 4);
        Fill(g, "#c2410c", new RectangleF(3, 12, 42, 28), 4);
        Fill(g, "#ffedd5", new RectangleF(8, 14, 32, 16), 2);
        using var front = new LinearGradientBrush(new RectangleF(3, 18, 42, 23), C("#fdba74"), C("#f97316"), 90f);
        using var path = Box(new RectangleF(3, 18, 42, 23), 4);
        g.FillPath(front, path);
    });

    private static (string Color, string Label) Kind(string ext) => ext switch
    {
        ".docx" or ".doc" or ".odt" or ".rtf" => ("#2563eb", "DOC"),
        ".xlsx" or ".xls" or ".ods" or ".csv" => ("#15803d", "XLS"),
        ".pptx" or ".ppt" or ".odp" => ("#c2410c", "PPT"),
        ".pdf" => ("#b91c1c", "PDF"),
        ".txt" or ".md" or ".log" => ("#475569", "TXT"),
        ".jpg" or ".jpeg" or ".png" or ".gif" or ".bmp" or ".webp" or ".heic" or ".tif" or ".tiff" => ("#0e7490", "IMG"),
        ".mp3" or ".wav" or ".flac" or ".ogg" or ".m4a" => ("#7e22ce", "AUD"),
        ".mp4" or ".mkv" or ".avi" or ".mov" or ".webm" => ("#6d28d9", "VID"),
        ".zip" or ".rar" or ".7z" or ".tar" or ".gz" => ("#a16207", "ZIP"),
        ".exe" or ".msi" => ("#334155", "EXE"),
        _ => ("#64748b", ext.Length is > 1 and <= 5 ? ext[1..].ToUpperInvariant() : "•••"),
    };

    public static void FileIcon(Graphics g, Rectangle at, string ext) => Scaled(g, at, () =>
    {
        var (color, label) = Kind(ext.ToLowerInvariant());
        using var sheet = new GraphicsPath();
        sheet.AddLines(new PointF[] { new(9, 3), new(29, 3), new(39, 13), new(39, 45), new(9, 45) }); sheet.CloseFigure();
        using (var white = new SolidBrush(Color.White)) g.FillPath(white, sheet);
        using (var edge = new Pen(C("#94a3b8"), 1.2f)) g.DrawPath(edge, sheet);
        using (var fold = new SolidBrush(C("#cbd5e1"))) g.FillPolygon(fold, new PointF[] { new(29, 3), new(29, 13), new(39, 13) });
        using (var line = new Pen(C("#cbd5e1"), 1.6f)) { g.DrawLine(line, 14, 18, 33, 18); g.DrawLine(line, 14, 23, 28, 23); }
        Fill(g, color, new RectangleF(5, 28, 34, 13), 3);
        Text(g, label, Color.White, new RectangleF(3, 28, 38, 13.5f), 9.5f);
    });

    public static void Trash(Graphics g, Rectangle at, bool full) => Scaled(g, at, () =>
    {
        if (full)
        {
            using var paper = new SolidBrush(Color.White); using var edge = new Pen(C("#94a3b8"), 1);
            foreach (var p in new[] { new PointF[] { new(13, 13), new(18, 3), new(26, 13) }, new PointF[] { new(22, 13), new(31, 5), new(36, 13) } }) { g.FillPolygon(paper, p); g.DrawPolygon(edge, p); }
        }
        using var can = new GraphicsPath();
        can.AddLines(new PointF[] { new(10, 15), new(38, 15), new(35, 45), new(13, 45) }); can.CloseFigure();
        using (var body = new LinearGradientBrush(new RectangleF(9, 14, 30, 32), C("#e2e8f0"), C("#94a3b8"), 0f)) g.FillPath(body, can);
        using (var line = new Pen(C("#475569"), 1.8f)) { g.DrawPath(line, can); g.DrawLine(line, 19, 21, 20, 39); g.DrawLine(line, 24, 21, 24, 39); g.DrawLine(line, 29, 21, 28, 39); }
        Fill(g, "#475569", new RectangleF(7, 12, 34, 4.5f), 2);
    });

    /// <summary>Sejf z pokrętłem; otwarty ma zieloną kłódkę-kropkę w rogu.</summary>
    public static void Vault(Graphics g, Rectangle at, bool open) => Scaled(g, at, () =>
    {
        Fill(g, "#0f172a", new RectangleF(9, 40, 7, 5), 1.5f); Fill(g, "#0f172a", new RectangleF(32, 40, 7, 5), 1.5f);
        using (var body = new LinearGradientBrush(new RectangleF(3, 3, 42, 40), C("#94a3b8"), C("#475569"), 90f)) using (var path = Box(new RectangleF(4, 4, 40, 38), 5)) g.FillPath(body, path);
        using (var door = new LinearGradientBrush(new RectangleF(8, 8, 32, 30), C("#64748b"), C("#334155"), 90f)) using (var path = Box(new RectangleF(8.5f, 8.5f, 31, 29), 3)) { g.FillPath(door, path); using var edge = new Pen(C("#1e293b"), 1.2f); g.DrawPath(edge, path); }
        Fill(g, "#1e293b", new RectangleF(5, 13, 4, 7), 1.5f); Fill(g, "#1e293b", new RectangleF(5, 27, 4, 7), 1.5f);
        using (var spoke = new Pen(C("#fdba74"), 2.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            for (int i = 0; i < 3; i++) { double t = Math.PI / 3 * i + (open ? 0.5 : 0); float dx = (float)Math.Cos(t) * 10, dy = (float)Math.Sin(t) * 10; g.DrawLine(spoke, 25 - dx, 23 - dy, 25 + dx, 23 + dy); }
        using (var dial = new SolidBrush(C("#f97316"))) g.FillEllipse(dial, 19, 17, 12, 12);
        using (var hub = new SolidBrush(C("#ffedd5"))) g.FillEllipse(hub, 23, 21, 4, 4);
        if (!open) return;
        using (var good = new SolidBrush(C("#22c55e"))) g.FillEllipse(good, 32, 32, 14, 14);
        using var tick = new Pen(Color.White, 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round }; g.DrawLines(tick, new PointF[] { new(35.5f, 39), new(38, 41.5f), new(42.5f, 36.5f) });
    });

    public static void SystemIcon(Graphics g, Rectangle at, string id, bool trashFull)
    {
        if (id == ":kosz") { Trash(g, at, trashFull); return; }
        Scaled(g, at, () =>
        {
            if (id == ":dokumenty")
            {
                Fill(g, "#1d4ed8", new RectangleF(3, 9, 42, 32), 5); Fill(g, "#ffffff", new RectangleF(12, 5, 24, 30), 2);
                using var line = new Pen(C("#94a3b8"), 1.8f);
                for (int y = 11; y <= 21; y += 5) g.DrawLine(line, 16, y, 32, y);
                Fill(g, "#3b82f6", new RectangleF(3, 24, 42, 18), 5);
            }
            else if (id == ":dysk")
            {
                using var cloud = new GraphicsPath { FillMode = FillMode.Winding };
                cloud.AddEllipse(3, 20, 19, 19); cloud.AddEllipse(12, 9, 23, 23); cloud.AddEllipse(26, 18, 20, 21); cloud.AddRectangle(new RectangleF(12, 25, 24, 14));
                using (var blue = new LinearGradientBrush(new RectangleF(2, 8, 46, 32), C("#38bdf8"), C("#0369a1"), 90f)) g.FillPath(blue, cloud);
                using var arrow = new Pen(Color.White, 3.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
                g.DrawLine(arrow, 24, 34, 24, 20); g.DrawLines(arrow, new PointF[] { new(18, 26), new(24, 20), new(30, 26) });
            }
            else
            {
                Fill(g, "#ffffff", new RectangleF(3, 7, 42, 34), 4); Fill(g, "#7dd3fc", new RectangleF(6, 10, 36, 28), 2);
                using (var sun = new SolidBrush(C("#f59e0b"))) g.FillEllipse(sun, 31, 13, 8, 8);
                using (var back = new SolidBrush(C("#22c55e"))) g.FillPolygon(back, new PointF[] { new(18, 38), new(31, 23), new(42, 35), new(42, 38) });
                using (var front = new SolidBrush(C("#15803d"))) g.FillPolygon(front, new PointF[] { new(6, 38), new(6, 33), new(17, 19), new(31, 38) });
            }
        });
    }

    /// <summary>Program, który nie jest jeszcze zainstalowany: strzałka pobierania w rogu ikony.</summary>
    public static void DownloadMark(Graphics g, Rectangle at) => Scaled(g, at, () =>
    {
        using (var disc = new SolidBrush(MainForm.Accent)) g.FillEllipse(disc, 30, 30, 18, 18);
        using var pen = new Pen(MainForm.OnAccent, 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLine(pen, 39, 34, 39, 43); g.DrawLines(pen, new PointF[] { new(35, 39.5f), new(39, 43.5f), new(43, 39.5f) });
    });

    public static void Picture(Graphics g, Rectangle at, Image image)
    {
        float k = Math.Min(at.Width / (float)image.Width, at.Height / (float)image.Height);
        float w = image.Width * k, h = image.Height * k;
        var state = g.Save();
        g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.DrawImage(image, at.X + (at.Width - w) / 2, at.Y + (at.Height - h) / 2, w, h);
        g.Restore(state);
    }

    // ───────── tapety ─────────
    /// <summary>Tapeta „Paker” ma barwy strony i programów, więc napisy i płytki też są w ich kolorach; na pozostałych zostają białe z cieniem.</summary>
    public static bool Soft(string wallpaper) => wallpaper == PulpitTapeta.Name;
    public static Color Text(string wallpaper) => Soft(wallpaper) ? MainForm.Ink : Color.White;
    public static Color Pale(string wallpaper) => Soft(wallpaper) ? MainForm.Muted : C("#cbd5e1");
    public static Color Sunday(string wallpaper) => Soft(wallpaper) ? MainForm.Notice : C("#fdba74");
    public static Color Plate(string wallpaper, int dark) => Soft(wallpaper) ? Color.FromArgb(205, MainForm.Surface) : Color.FromArgb(dark, 15, 23, 42);
    public static Color Edge(string wallpaper) => Soft(wallpaper) ? MainForm.Line : Color.FromArgb(70, 255, 255, 255);
    public static Bitmap Wallpaper(string name, Image? own, Size size)
    {
        var bitmap = new Bitmap(Math.Max(1, size.Width), Math.Max(1, size.Height));
        using var g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float w = bitmap.Width, h = bitmap.Height;
        if (own != null)
        {
            float k = Math.Max(w / own.Width, h / own.Height);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(own, (w - own.Width * k) / 2, (h - own.Height * k) / 2, own.Width * k, own.Height * k);
            return bitmap;
        }
        if (Soft(name))
        {
            int sw = Math.Clamp((int)(w / 6), 2, 480), sh = Math.Clamp((int)(h / 6), 2, 480);
            using var small = new Bitmap(sw, sh, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            var data = small.LockBits(new Rectangle(0, 0, sw, sh), System.Drawing.Imaging.ImageLockMode.WriteOnly, small.PixelFormat);
            System.Runtime.InteropServices.Marshal.Copy(PulpitTapeta.Pixels(sw, sh, MainForm.Dark), 0, data.Scan0, sw * sh); small.UnlockBits(data);
            using var edges = new System.Drawing.Imaging.ImageAttributes(); edges.SetWrapMode(WrapMode.TileFlipXY);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(small, new Rectangle(0, 0, bitmap.Width, bitmap.Height), 0, 0, sw, sh, GraphicsUnit.Pixel, edges);
            return bitmap;
        }
        var (top, bottom, waves) = name switch
        {
            "swit" => ("#312e81", "#fb923c", new[] { "#be185d", "#9d174d", "#4c1d95" }),
            "las" => ("#0f766e", "#052e16", new[] { "#115e59", "#14532d", "#052e16" }),
            "jasna" => ("#7dd3fc", "#0284c7", new[] { "#38bdf8", "#0ea5e9", "#0369a1" }),
            _ => ("#0f172a", "#1e293b", new[] { "#7c2d12", "#9a3412", "#0b1120" }),
        };
        using (var sky = new LinearGradientBrush(new RectangleF(-1, -1, w + 2, h + 2), C(top), C(bottom), 90f)) g.FillRectangle(sky, 0, 0, w, h);
        for (int i = 0; i < waves.Length; i++)
        {
            float y = h * (0.60f + i * 0.13f), a = h * 0.10f;
            using var wave = new GraphicsPath();
            wave.AddBezier(-1, y + a * (i % 2 == 0 ? 1 : -0.4f), w * 0.33f, y - a * 1.6f, w * 0.6f, y + a * 1.8f, w + 1, y - a * (i % 2 == 0 ? 0.8f : -0.6f));
            wave.AddLine(w + 1, h + 1, -1, h + 1); wave.CloseFigure();
            using var fill = new SolidBrush(Color.FromArgb(i == 2 ? 235 : 150, C(waves[i])));
            g.FillPath(fill, wave);
        }
        return bitmap;
    }
}

/// <summary>Menu Pulpitu w kolorach Menedżera, także w ciemnym motywie.</summary>
internal sealed class PulpitMenu : ContextMenuStrip
{
    private sealed class Colors : ProfessionalColorTable
    {
        public Colors() { UseSystemColors = false; }
        public override Color ToolStripDropDownBackground => MainForm.Surface;
        public override Color ImageMarginGradientBegin => MainForm.Surface;
        public override Color ImageMarginGradientMiddle => MainForm.Surface;
        public override Color ImageMarginGradientEnd => MainForm.Surface;
        public override Color MenuItemSelected => MainForm.Line;
        public override Color MenuItemSelectedGradientBegin => MainForm.Line;
        public override Color MenuItemSelectedGradientEnd => MainForm.Line;
        public override Color MenuItemBorder => MainForm.Line;
        public override Color MenuBorder => MainForm.Line;
        public override Color SeparatorDark => MainForm.Line;
        public override Color SeparatorLight => MainForm.Line;
        public override Color CheckBackground => MainForm.Accent;
        public override Color CheckSelectedBackground => MainForm.Accent;
        public override Color CheckPressedBackground => MainForm.Accent;
    }
    private sealed class Painter : ToolStripProfessionalRenderer
    {
        public Painter() : base(new Colors()) { RoundedEdges = false; }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { e.ArrowColor = MainForm.Ink; base.OnRenderArrow(e); }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = e.Item.Enabled ? MainForm.Ink : MainForm.Muted; base.OnRenderItemText(e); }
    }

    private static readonly Painter Shared = new();

    public PulpitMenu(Control owner)
    {
        Renderer = Shared; BackColor = MainForm.Surface; ForeColor = MainForm.Ink; Font = new Font("Segoe UI", 10F);
        ImageScalingSize = new Size(owner.LogicalToDeviceUnits(22), owner.LogicalToDeviceUnits(22));
        // zwolnienie dopiero po obsłudze kliknięcia
        Closed += (_, _) => { if (owner.IsHandleCreated) owner.BeginInvoke(new Action(Dispose)); };
    }

    public ToolStripMenuItem Add(string text, Action? click, bool enabled = true, Image? image = null) => Add(Items, text, click, enabled, image);

    public ToolStripMenuItem Add(ToolStripItemCollection to, string text, Action? click, bool enabled = true, Image? image = null)
    {
        var item = new ToolStripMenuItem(text.Replace("&", "&&"), image) { Enabled = enabled };
        if (click != null) item.Click += (_, _) => click();
        to.Add(item);
        return item;
    }

    /// <summary>Podmenu; lista rozwijana dostaje te same kolory.</summary>
    public ToolStripItemCollection Sub(string text, ToolStripItemCollection? to = null)
    {
        var item = Add(to ?? Items, text, null);
        item.DropDown.Renderer = Shared; item.DropDown.BackColor = MainForm.Surface; item.DropDown.ForeColor = MainForm.Ink;
        if (item.DropDown is ToolStripDropDownMenu menu) menu.ImageScalingSize = ImageScalingSize;
        return item.DropDownItems;
    }

    public void Line() => Items.Add(new ToolStripSeparator());
}
