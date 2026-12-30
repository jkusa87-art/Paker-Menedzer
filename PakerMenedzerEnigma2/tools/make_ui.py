"""Grafiki wyglądu z Androida (kafelki, ikony menu, kolorowe pola) dla ekranów HD i Full HD.
Użycie: python3 tools/make_ui.py  ->  art/ui/<program>/*-hd.png i *-fhd.png. Wymaga playwright (rysuje SVG)."""
import pathlib, shutil, colorsys, io
from PIL import Image, ImageDraw
from playwright.sync_api import sync_playwright
OUT = pathlib.Path(__file__).resolve().parents[1] / "art/ui"
BG, BAR, CARD, CARD2, WHITE, DARK = (13, 21, 38), (19, 32, 58), (24, 38, 63), (31, 48, 80), "#e8eef8", "#0d1526"
ACC = {"radio": (240, 138, 36), "iptv": (59, 158, 255), "video": (255, 122, 26)}
# te same rysunki co w programach IPTV i Radio na Androida
SVG = {
    "search": '<circle cx="11" cy="11" r="7"/><path d="M21 21l-4.3-4.3"/>', "tv": '<rect x="2" y="5" width="20" height="13" rx="2"/><path d="M8 21h8"/>',
    "now": '<circle cx="12" cy="12" r="9"/><path d="M12 7v5l3.5 2"/>', "film": '<rect x="3" y="4" width="18" height="16" rx="2"/><path d="M3 9h18M8 4l2 5M14 4l2 5"/>',
    "series": '<rect x="6" y="3" width="15" height="13" rx="2"/><path d="M3 7v12a2 2 0 0 0 2 2h12M11 7l5 2.5L11 12z"/>', "rec": '<rect x="2" y="6" width="20" height="12" rx="2"/><circle cx="8" cy="12" r="2.5"/><path d="M13 10h5M13 14h5"/>',
    "mark": '<path d="M6 3h12v18l-6-4-6 4z"/>', "hist": '<path d="M3 12a9 9 0 1 0 3-6.7L3 8"/><path d="M3 3v5h5M12 7v5l3 2"/>', "plus": '<path d="M12 5v14M5 12h14"/>',
    "star": '<path d="M12 3l2.8 5.7 6.2.9-4.5 4.4 1.1 6.2L12 17.3 6.4 20.2l1.1-6.2L3 9.6l6.2-.9z"/>', "play": '<path d="M7 4l13 8-13 8z"/>', "list": '<path d="M9 6h12M9 12h12M9 18h12M4 6h.1M4 12h.1M4 18h.1"/>',
    "ext": '<path d="M14 4h6v6M20 4l-9 9M18 14v4a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h4"/>', "globe": '<circle cx="12" cy="12" r="9"/><path d="M3 12h18M12 3c3 3.2 3 14.8 0 18M12 3c-3 3.2-3 14.8 0 18"/>',
    "pin": '<path d="M12 21s-7-6.2-7-11.5a7 7 0 0 1 14 0C19 14.8 12 21 12 21z"/><circle cx="12" cy="9.5" r="2.5"/>', "map": '<path d="M9 4 3 6v14l6-2 6 2 6-2V4l-6 2z"/><path d="M9 4v14M15 6v14"/>',
    "tag": '<path d="M9 18V6l11-2v12"/><circle cx="6.5" cy="18" r="2.5"/><circle cx="17.5" cy="16" r="2.5"/>', "dir": '<path d="M3 7a2 2 0 0 1 2-2h4l2 2.5h8a2 2 0 0 1 2 2V17a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z"/>',
    "youtube": '<rect x="2" y="5" width="20" height="14" rx="4"/><path d="M10 9l5 3-5 3z"/>',
    "gear": '<circle cx="12" cy="12" r="3"/><path d="M19.4 15a1.7 1.7 0 0 0 .3 1.8l.1.1a2 2 0 1 1-2.8 2.8l-.1-.1a1.7 1.7 0 0 0-1.8-.3 1.7 1.7 0 0 0-1 1.5V21a2 2 0 0 1-4 0v-.1a1.7 1.7 0 0 0-1.1-1.5 1.7 1.7 0 0 0-1.8.3l-.1.1a2 2 0 1 1-2.8-2.8l.1-.1a1.7 1.7 0 0 0 .3-1.8 1.7 1.7 0 0 0-1.5-1H3a2 2 0 0 1 0-4h.1a1.7 1.7 0 0 0 1.5-1.1 1.7 1.7 0 0 0-.3-1.8l-.1-.1a2 2 0 1 1 2.8-2.8l.1.1a1.7 1.7 0 0 0 1.8.3H9a1.7 1.7 0 0 0 1-1.5V3a2 2 0 0 1 4 0v.1a1.7 1.7 0 0 0 1 1.5 1.7 1.7 0 0 0 1.8-.3l.1-.1a2 2 0 1 1 2.8 2.8l-.1.1a1.7 1.7 0 0 0-.3 1.8V9a1.7 1.7 0 0 0 1.5 1H21a2 2 0 0 1 0 4h-.1a1.7 1.7 0 0 0-1.5 1z"/>',
}
USED = {"radio": ("mark", "pin", "globe", "tag", "map", "list", "hist", "star", "rec", "plus", "ext", "gear", "dir", "now"),
        "iptv": ("tv", "film", "series", "mark", "hist", "play", "rec", "list", "ext", "gear", "dir", "now", "tag"), "video": ("dir", "play", "mark", "hist", "rec", "youtube", "search", "ext", "gear", "film", "list", "now")}
hexa = lambda c: "#%02x%02x%02x" % c


def rounded(w, h, r, fill, back, edge=None, line=0):
    S = 8; m = Image.new("RGB", (w * S, h * S), back); d = ImageDraw.Draw(m)
    if edge: d.rounded_rectangle((0, 0, w * S - 1, h * S - 1), r * S, edge); d.rounded_rectangle((line * S, line * S, (w - line) * S - 1, (h - line) * S - 1), (r - line) * S, fill)
    else: d.rounded_rectangle((0, 0, w * S - 1, h * S - 1), r * S, fill)
    return m.resize((w, h), Image.LANCZOS)


def gradient(w, h, r, a, b, back):
    g = Image.new("RGB", (w, h)); px = g.load()
    for y in range(h):
        for x in range(w): t = (x + y) / (w + h - 2); px[x, y] = tuple(int(p + (q - p) * t) for p, q in zip(a, b))
    mask = rounded(w, h, r, (255,) * 3, (0,) * 3).convert("L"); out = Image.new("RGB", (w, h), back); out.paste(g, (0, 0), mask); return out


with sync_playwright() as pw:
    page = pw.chromium.launch().new_page(viewport={"width": 200, "height": 200})
    def icon(name, n, color, back, fill="none"):
        page.set_content('<body style="margin:0;background:%s"><svg viewBox="0 0 24 24" width="%d" height="%d" fill="%s" stroke="%s" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" style="display:block">%s</svg>' % (hexa(back), n, n, fill, color, SVG[name]))
        return Image.open(io.BytesIO(page.screenshot(clip={"x": 0, "y": 0, "width": n, "height": n}))).convert("RGB")
    shutil.rmtree(OUT, ignore_errors=True)
    for app, names in USED.items():
        d = OUT / app; d.mkdir(parents=True); acc = ACC[app]
        for size, k in (("hd", 1), ("fhd", 1.5)):
            n = lambda v: int(round(v * k)); save = lambda im, name: im.convert("RGBA").save(d / ("%s-%s.png" % (name, size)), optimize=True)
            (w, h), (lw, lh), pill, glyph = ((293, 100), (72, 72), (152, 44), 36) if app == "radio" else ((586, 60), (64, 44), (208, 44), 28)
            save(rounded(n(w), n(h), n(14), CARD, BG, (36, 53, 84), max(1, n(1))), "card"); save(rounded(n(w), n(h), n(14), CARD, BG, acc, n(3)), "card-on"); save(rounded(n(pill[0]), n(pill[1]), n(10), acc, BAR), "pill")
            save(icon("star", n(24), hexa(acc), CARD, hexa(acc)), "star")
            for i, hue in enumerate((.97, .04, .10, .15, .28, .40, .48, .56, .70, .80)):
                a, b = [tuple(int(255 * c) for c in colorsys.hsv_to_rgb((hue + e) % 1, sat, val)) for e, sat, val in ((0, .72, .82), (.05, .85, .50))]; save(gradient(n(lw), n(lh), n(12), a, b, CARD), "tile-%d" % i)
            for name in names:
                save(icon(name, n(24), WHITE, BAR), "nav-" + name); save(icon(name, n(24), DARK, acc), "nav-%s-on" % name)
                t = rounded(n(lw), n(lh), n(12), CARD2, CARD); g = icon(name, n(glyph), hexa(acc), CARD2); t.paste(g, ((n(lw) - n(glyph)) // 2, (n(lh) - n(glyph)) // 2)); save(t, "icon-" + name)
