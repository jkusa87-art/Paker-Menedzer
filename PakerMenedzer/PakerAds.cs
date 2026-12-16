// Paker – wspólny baner na dole programu. GPL-3.0, (C) 2026 jkusa87-art
// Lista wbudowana w program; jedna pozycja na uruchomienie, bez animacji i śledzenia.
using System.Diagnostics;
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

    /// <summary>Dokłada pasek na samym dole okna (poniżej pozostałych dokowanych elementów).</summary>
    public static void Attach(Form form, string me)
    {
        var list = Items.Where(i => i.Id != me).ToArray();
        var item = list[NextTurn() % list.Length];
        bool pl = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pl";
        var bar = new Panel { Dock = DockStyle.Bottom, Height = form.LogicalToDeviceUnits(32), Padding = new Padding(10, 0, 10, 0) };
        var link = new LinkLabel
        {
            Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, AutoEllipsis = true,
            Text = $"{item.Title} – {(pl ? item.Pl : item.En)}   {(pl ? "Zobacz" : "Open")} ›",
            LinkBehavior = LinkBehavior.HoverUnderline,
        };
        link.LinkColor = link.ActiveLinkColor = link.VisitedLinkColor = Color.FromArgb(214, 110, 20);
        link.LinkClicked += (_, _) => { try { Process.Start(new ProcessStartInfo(Site) { UseShellExecute = true }); } catch { } };
        bar.Controls.Add(link);
        bar.Paint += (_, e) => e.Graphics.DrawLine(Pens.Gray, 0, 0, bar.Width, 0);
        form.Controls.Add(bar);
        bar.SendToBack(); // dokowany jako pierwszy = na samym dole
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
