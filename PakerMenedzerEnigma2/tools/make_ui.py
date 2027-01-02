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
        "iptv": ("tv", "film", "series", "mark", "hist", "play", "rec", "list", "ext", "gear", "dir", "now", "tag"), "video": ("dir", "play", "mark", "hist", "rec", "youtube", "search", "ext", "gear", "film", "list", "now", "tag", "star")}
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
    shutil.rmtree(OUT, ignore_errors=True); OUT.mkdir(parents=True)

    # menedżer i skanery (shared/board.py): rogi przezroczyste, reszta w pełni kryjąca
    BLUE, ORANGE, GOOD, WARN, BAD, LINE = (59, 158, 255), (240, 138, 36), (52, 201, 139), (245, 181, 61), (240, 88, 107), (42, 58, 87)
    KINDS = {"tv": SVG["tv"], "camera": '<path d="M4 7h3l2-3h6l2 3h3a1 1 0 0 1 1 1v11a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V8a1 1 0 0 1 1-1z"/><circle cx="12" cy="13" r="4"/>', "printer": '<path d="M7 9V3h10v6M7 17H4v-7h16v7h-3M7 14h10v7H7z"/>',
             "nas": '<rect x="4" y="3" width="16" height="8" rx="1.5"/><rect x="4" y="13" width="16" height="8" rx="1.5"/><path d="M8 7h.1M8 17h.1"/>', "router": '<rect x="2" y="14" width="20" height="7" rx="2"/><path d="M6 17.5h.1M10 17.5h.1M12 14v-3M8 8a5.5 5.5 0 0 1 8 0M5 5a10 10 0 0 1 14 0"/>',
             "iot": '<path d="M9 18h6M10 21h4M8.5 15a6 6 0 1 1 7 0c-.5.4-.5 1-.5 1.5H9c0-.5 0-1.1-.5-1.5z"/>', "pc": '<rect x="2" y="4" width="20" height="13" rx="2"/><path d="M9 21h6M12 17v4"/>', "phone": '<rect x="6" y="2" width="12" height="20" rx="2.5"/><path d="M11 18h2"/>', "unknown": '<circle cx="12" cy="12" r="9"/><path d="M9.2 9.2a2.9 2.9 0 1 1 4 2.7c-.8.4-1.2.9-1.2 1.9M12 17.2v.1"/>'}
    SVG.update({"kind-" + k: v for k, v in KINDS.items()})

    def soft(w, h, r, fill, edge=None, line=0, shade=None):
        """Zaokrąglone pole; shade: przejście barw po skosie."""
        body = gradient(w, h, 0, shade[0], shade[1], BG) if shade else Image.new("RGB", (w, h), fill)
        S = 8; m = Image.new("L", (w * S, h * S)); ImageDraw.Draw(m).rounded_rectangle((0, 0, w * S - 1, h * S - 1), r * S, 255); m = m.resize((w, h), Image.LANCZOS)
        if edge:
            i = Image.new("L", (w * S, h * S)); ImageDraw.Draw(i).rounded_rectangle((line * S, line * S, (w - line) * S - 1, (h - line) * S - 1), max(0, r - line) * S, 255)
            body = Image.composite(body, Image.new("RGB", (w, h), edge), i.resize((w, h), Image.LANCZOS))
        out = body.convert("RGBA"); out.putalpha(m.point(lambda v: 255 if v >= 128 else 0)); return out

    def hsl(h, s, l): return tuple(int(round(255 * c)) for c in colorsys.hls_to_rgb(h / 360, l, s))
    def tint(hue, part): return tuple(int(round(a + (b - a) * part)) for a, b in zip((20, 27, 42), hsl(hue, .75, .45)))   # Ui.cs menedżera na Androida
    for size, k in (("hd", 1), ("fhd", 1.5)): soft(int(300 * k), int(36 * k), int(18 * k), ORANGE).save(OUT / ("ad-pill-%s.png" % size), optimize=True)   # pasek na dole
    for app in ("manager", "ipscanner", "wifiscanner"):
        d = OUT / app; d.mkdir(parents=True); acc = ORANGE if app == "manager" else BLUE
        for size, k in (("sd", .5625), ("hd", 1), ("fhd", 1.5)):
            n = lambda v: max(1, int(round(v * k))); save = lambda im, name: im.convert("RGBA").save(d / ("%s-%s.png" % (name, size)), optimize=True)
            if app != "ipscanner":
                w = 232 if app == "manager" else 180
                save(soft(n(w), n(40), n(20), CARD, LINE, n(1)), "tab"); save(soft(n(w), n(40), n(20), acc), "tab-on"); save(soft(n(w), n(40), n(20), acc, (255, 255, 255), n(3)), "tab-focus")
            if app == "manager":
                for hue in range(0, 360, 45):
                    c = (tint(hue, .38), tint(hue, .14)); save(soft(n(598), n(92), n(16), None, None, 0, c), "app-%d" % hue); save(soft(n(598), n(92), n(16), None, acc, n(4), c), "app-%d-on" % hue)
                save(soft(n(112), n(40), n(10), acc), "btn"); save(soft(n(112), n(40), n(10), (38, 49, 71)), "btn2"); continue
            save(soft(n(1208), n(44), n(10), CARD, (32, 48, 78), n(1)), "row"); save(soft(n(1208), n(44), n(10), CARD, acc, n(3)), "row-on")
            if app == "ipscanner":
                save(soft(n(300), n(40), n(10), CARD, LINE, n(1)), "range"); save(soft(n(62), n(24), n(4), ORANGE), "new")
                for i, c in enumerate((GOOD, WARN, BAD)): save(soft(n(12), n(12), n(6), c), "ping-%d" % i)
                for name in KINDS: save(icon("kind-" + name, n(24), hexa(acc), CARD), "kind-" + name)
            else:
                save(soft(n(598), n(96), n(14), CARD, LINE, n(1)), "rec"); save(soft(n(800), n(380), n(20), CARD, acc, n(3)), "finder")
                for i in range(10): save(soft(n(14), n(14), n(7), hsl(i * 36 + 10, .8, .62)), "dot-%d" % i)
                for b in range(1, 5):
                    im = Image.new("RGB", (28 * 8, 24 * 8), CARD); g = ImageDraw.Draw(im); c = BAD if b == 1 else WARN if b == 2 else GOOD
                    for x in range(4): g.rounded_rectangle((x * 56 + 4, (18 - x * 5.5) * 8, x * 56 + 44, 24 * 8 - 1), 12, c if x < b else (58, 74, 106))
                    save(im.resize((n(28), n(24)), Image.LANCZOS), "bars-%d" % b)
    # okno z polami i klawiatura Paker (shared/form.py), jak paker-pilot.js na Android TV
    SVG.update({"left": '<path d="M15 5l-7 7 7 7"/>', "right": '<path d="M9 5l7 7-7 7"/>', "up": '<path d="M12 4l8 8h-4.5v7h-7v-7H4z"/>', "del": '<path d="M9 5h12v14H9l-6-7zM12.5 9.5l5 5M17.5 9.5l-5 5"/>'})
    d = OUT / "form"; d.mkdir(); KEY, LIT = (35, 49, 79), (255, 255, 255)
    for size, k in (("sd", .5625), ("hd", 1), ("fhd", 1.5)):
        n = lambda v: max(1, int(round(v * k))); save = lambda im, name: im.save(d / ("%s-%s.png" % (name, size)), optimize=True)
        for name, w in (("field", 680), ("one", 920)):
            save(soft(n(w), n(50), n(12), CARD, LINE, n(1)), name); save(soft(n(w), n(50), n(12), CARD, ORANGE, n(3)), name + "-on")
        for kit, unit, space in (("kl", 46, 4), ("kc", 38, 8)):
            for w in (2, 3, space): save(soft(n(w * unit - 6), n(52), n(9), KEY), "%s%d" % (kit, w)); save(soft(n(w * unit - 6), n(52), n(9), LIT), "%s%d-on" % (kit, w))
            save(soft(n(4 * unit - 6), n(52), n(9), ORANGE), kit + "4-go"); save(soft(n(4 * unit - 6), n(52), n(9), LIT), kit + "4-go-on")
            for name in ("up", "del", "left", "right"):
                for w in (2, 3):
                    for part, back, color in (("", KEY, WHITE), ("-on", LIT, DARK), ("-lit", ORANGE, DARK)):
                        if part == "-lit" and name != "up" or w == 3 and name in ("left", "right"): continue
                        t = soft(n(w * unit - 6), n(52), n(9), back); g = icon(name, n(28), color, back); t.paste(g, ((t.width - g.width) // 2, (t.height - g.height) // 2)); save(t, "%s%d-%s%s" % (kit, w, name, part))
    for app, names in USED.items():
        d = OUT / app; d.mkdir(parents=True); acc = ACC[app]
        for size, k in (("hd", 1), ("fhd", 1.5)):
            n = lambda v: int(round(v * k)); save = lambda im, name: im.convert("RGBA").save(d / ("%s-%s.png" % (name, size)), optimize=True)
            (w, h), (lw, lh), pill, glyph = ((293, 92), (72, 72), (152, 44), 36) if app == "radio" else ((586, 56), (64, 44), (208, 42), 28)
            save(rounded(n(w), n(h), n(14), CARD, BG, (36, 53, 84), max(1, n(1))), "card"); save(rounded(n(w), n(h), n(14), CARD, BG, acc, n(3)), "card-on"); save(rounded(n(pill[0]), n(pill[1]), n(10), acc, BAR), "pill")
            save(icon("star", n(24), hexa(acc), CARD, hexa(acc)), "star")
            for i, hue in enumerate((.97, .04, .10, .15, .28, .40, .48, .56, .70, .80)):
                a, b = [tuple(int(255 * c) for c in colorsys.hsv_to_rgb((hue + e) % 1, sat, val)) for e, sat, val in ((0, .72, .82), (.05, .85, .50))]; save(gradient(n(lw), n(lh), n(12), a, b, CARD), "tile-%d" % i)
            for name in names:
                save(icon(name, n(24), WHITE, BAR), "nav-" + name); save(icon(name, n(24), DARK, acc), "nav-%s-on" % name)
                t = rounded(n(lw), n(lh), n(12), CARD2, CARD); g = icon(name, n(glyph), hexa(acc), CARD2); t.paste(g, ((n(lw) - n(glyph)) // 2, (n(lh) - n(glyph)) // 2)); save(t, "icon-" + name)
