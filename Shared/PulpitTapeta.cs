namespace Paker.Desktop;

/// <summary>Domyślna tapeta „Paker”: te same barwy co Pulpit na pakersoft.com (body.desk w strona.css), jasna albo ciemna razem z motywem.</summary>
public static class PulpitTapeta
{
    public const string Name = "paker";

    /// <summary>Piksele ARGB; wystarczy mały obrazek, bo to same łagodne przejścia.</summary>
    public static int[] Pixels(int width, int height, bool dark)
    {
        var (peach, blue, back) = dark ? (0x4A2A18, 0x17335C, 0x0B101B) : (0xFFD9B8, 0xB9D4F5, 0xEEF1F7);
        var all = new int[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                double u = (x + 0.5) / width, v = (y + 0.5) / height;
                int c = Mix(back, blue, Glow(u - 1, v - 1, 0.8, 0.9));
                all[y * width + x] = unchecked((int)0xFF000000) | Mix(c, peach, Glow(u - 0.12, v, 0.9, 0.8));
            }
        return all;
    }

    // radial-gradient(rx ry at x y, barwa, transparent 65%)
    private static double Glow(double dx, double dy, double rx, double ry) => Math.Max(0, 1 - Math.Sqrt(dx * dx / (rx * rx) + dy * dy / (ry * ry)) / 0.65);
    private static int Mix(int a, int b, double part)
    {
        int One(int shift) { int from = a >> shift & 255, to = b >> shift & 255; return (int)Math.Round(from + (to - from) * part) << shift; }
        return One(16) | One(8) | One(0);
    }

    /// <summary>Podpis ikony jak na stronie: bez „by Paker”.</summary>
    public static string Short(string title) => title.EndsWith(" by Paker", StringComparison.Ordinal) && title.Length > 9 ? title[..^9] : title;
}
