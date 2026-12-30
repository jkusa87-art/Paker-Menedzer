"""Ikony do przeglądarki wtyczek w tym samym stylu co PAKER REMOTE: pomarańczowa ramka, prosty rysunek i nazwa.
Użycie: python3 tools/make_icons.py  ->  art/wtyczka-<program>.png (300x120) i art/wtyczka-<program>-maly.png (100x40)"""
import pathlib
from PIL import Image, ImageDraw, ImageFont
ART = pathlib.Path(__file__).resolve().parents[1] / "art"
S, W, H = 8, 300, 120
ORANGE, WHITE, PALE, CYAN, DARK, SAND = (240, 138, 36), (255, 255, 255), (214, 228, 242), (40, 178, 232), (10, 26, 50), (255, 178, 92)
FONT = "/usr/share/fonts/opentype/inter/Inter-ExtraBold.otf"


class Pen(object):
    def __init__(self, im): self.d = ImageDraw.Draw(im)
    def s(self, *a): return [v * S for v in a]
    def box(self, x, y, w, h, r, fill, line=None, width=0): self.d.rounded_rectangle(self.s(x, y, x + w, y + h), r * S, fill, line, width * S)
    def dot(self, x, y, r, fill, line=None, width=0): self.d.ellipse(self.s(x - r, y - r, x + r, y + r), fill, line, width * S)
    def poly(self, pts, fill): self.d.polygon([(x * S, y * S) for x, y in pts], fill)
    def line(self, pts, fill, w):
        self.d.line([(x * S, y * S) for x, y in pts], fill, w * S, "curve")
        for x, y in (pts[0], pts[-1]): self.dot(x, y, w / 2, fill)
    def arc(self, x, y, r, a, b, fill, w): self.d.arc(self.s(x - r, y - r, x + r, y + r), a, b, fill, w * S)


def iptv(p):
    p.arc(63, 32, 21, 215, 325, ORANGE, 6); p.arc(63, 32, 10, 215, 325, ORANGE, 6)
    p.box(18, 34, 90, 58, 9, CYAN, WHITE, 6); p.poly([(53, 48), (53, 78), (79, 63)], WHITE); p.box(43, 97, 40, 7, 3, PALE)
def radio(p):
    p.line([(36, 44), (84, 17)], WHITE, 5); p.dot(86, 17, 5, ORANGE)
    p.box(18, 42, 90, 60, 10, CYAN, WHITE, 6); p.dot(47, 72, 18, WHITE); p.dot(47, 72, 11, ORANGE); p.dot(47, 72, 4, WHITE)
    p.box(72, 55, 26, 9, 4, DARK); p.dot(79, 82, 6, WHITE); p.dot(95, 82, 6, WHITE)
def video(p):
    p.box(18, 44, 90, 58, 8, CYAN, WHITE, 6); p.poly([(53, 57), (53, 89), (81, 73)], WHITE)
    p.poly([(17, 38), (15, 24), (103, 10), (106, 24)], WHITE)
    for x in (30, 56, 82): p.poly([(x, 35.8 - (x - 17) * .157), (x + 13, 33.8 - (x - 17) * .157), (x + 5, 21.2 - (x - 17) * .157), (x - 8, 23.2 - (x - 17) * .157)], ORANGE)
def ipscanner(p):
    for x, y in ((28, 28), (28, 92), (98, 24)): p.line([(58, 56), (x, y)], PALE, 5)
    for x, y in ((28, 28), (28, 92), (98, 24)): p.dot(x, y, 11, ORANGE, WHITE, 3)
    p.line([(80, 78), (103, 101)], WHITE, 13); p.dot(60, 58, 30, CYAN, WHITE, 7); p.box(47, 49, 26, 18, 3, WHITE); p.box(52, 53, 16, 10, 1, DARK)
def wifiscanner(p):
    for r, c in ((50, CYAN), (34, WHITE), (18, CYAN)): p.arc(63, 84, r, 222, 318, c, 9)
    p.dot(63, 82, 9, ORANGE)
def manager(p):
    p.poly([(63, 14), (108, 34), (63, 54), (18, 34)], SAND); p.poly([(18, 34), (63, 54), (63, 106), (18, 84)], ORANGE); p.poly([(108, 34), (63, 54), (63, 106), (108, 84)], (201, 104, 18))
    p.poly([(38, 24.9), (50, 19.6), (95, 39.8), (83, 45.1)], WHITE); p.poly([(83, 45.1), (95, 39.8), (95, 56), (83, 61)], PALE)


def draw(name, word, small):
    im = Image.new("RGB", (W * S, H * S), ORANGE); d = ImageDraw.Draw(im); p = Pen(im)
    back = Image.new("RGB", im.size); g = ImageDraw.Draw(back)
    for y in range(H * S):
        k = y / (H * S); g.line((0, y, W * S, y), tuple(int(a + (b - a) * k) for a, b in zip((24, 68, 116), (9, 28, 56))))
    edge = 7 if small else 5
    m = Image.new("L", im.size, 0); ImageDraw.Draw(m).rounded_rectangle((edge * S, edge * S, (W - edge) * S, (H - edge) * S), 15 * S, 255)
    im.paste(back, (0, 0), m); globals()[name](p)
    for text, y, top, color in (("PAKER", 20, 46, WHITE), (word, 66, 38, SAND)):
        n = top * S
        while d.textlength(text, ImageFont.truetype(FONT, n)) > 164 * S: n -= 4
        f = ImageFont.truetype(FONT, n); d.text((122 * S, (y + top / 2) * S), text, color, f, "lm")
    size = (100, 40) if small else (W, H)
    out = im.resize(size, Image.LANCZOS).convert("RGBA")   # wszystko poza rogami w pelni kryjace
    a = Image.new("L", im.size, 0); ImageDraw.Draw(a).rounded_rectangle((0, 0, W * S - 1, H * S - 1), 20 * S, 255)
    out.putalpha(a.resize(size, Image.LANCZOS).point(lambda v: 255 if v >= 128 else 0))
    out.save(ART / ("wtyczka-%s%s.png" % (name, "-maly" if small else "")), optimize=True)


for name, word in (("iptv", "IPTV"), ("radio", "RADIO"), ("video", "VIDEO"), ("ipscanner", "IP SCAN"), ("wifiscanner", "WI-FI"), ("manager", "MANAGER")):
    draw(name, word, False); draw(name, word, True)
