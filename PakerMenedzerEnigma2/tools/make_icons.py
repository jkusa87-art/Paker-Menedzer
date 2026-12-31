"""Ikony do przeglądarki wtyczek w tym samym stylu co PAKER REMOTE: pomarańczowa ramka, ikona programu (ta sama co w menedżerze) i nazwa.
Użycie: python3 tools/make_icons.py <folder strony>  ->  art/wtyczka-<program>.png (300x120) i art/wtyczka-<program>-maly.png (100x40)"""
import pathlib, sys
from PIL import Image, ImageDraw, ImageFont
ART = pathlib.Path(__file__).resolve().parents[1] / "art"
S, W, H = 8, 300, 120
ORANGE, WHITE, PALE, CYAN, DARK, SAND = (240, 138, 36), (255, 255, 255), (214, 228, 242), (40, 178, 232), (10, 26, 50), (255, 178, 92)
FONT = "/usr/share/fonts/opentype/inter/Inter-ExtraBold.otf"


IMG = pathlib.Path(sys.argv[1]).expanduser() / "img"


def draw(name, word, picture, small):
    im = Image.new("RGB", (W * S, H * S), ORANGE); d = ImageDraw.Draw(im)
    back = Image.new("RGB", im.size); g = ImageDraw.Draw(back)
    for y in range(H * S):
        k = y / (H * S); g.line((0, y, W * S, y), tuple(int(a + (b - a) * k) for a, b in zip((24, 68, 116), (9, 28, 56))))
    edge = 7 if small else 5
    m = Image.new("L", im.size, 0); ImageDraw.Draw(m).rounded_rectangle((edge * S, edge * S, (W - edge) * S, (H - edge) * S), 15 * S, 255)
    im.paste(back, (0, 0), m); pic = Image.open(IMG / picture).convert("RGBA"); pic = pic.crop(pic.getbbox()); q = min(100 * S / pic.width, 96 * S / pic.height)
    pic = pic.resize((int(pic.width * q), int(pic.height * q)), Image.LANCZOS); im.paste(pic, (64 * S - pic.width // 2, 60 * S - pic.height // 2), pic)
    for text, y, top, color in (("PAKER", 20, 46, WHITE), (word, 66, 38, SAND)):
        n = top * S
        while d.textlength(text, ImageFont.truetype(FONT, n)) > 164 * S: n -= 4
        f = ImageFont.truetype(FONT, n); d.text((122 * S, (y + top / 2) * S), text, color, f, "lm")
    size = (100, 40) if small else (W, H)
    out = im.resize(size, Image.LANCZOS).convert("RGBA")   # wszystko poza rogami w pelni kryjace
    a = Image.new("L", im.size, 0); ImageDraw.Draw(a).rounded_rectangle((0, 0, W * S - 1, H * S - 1), 20 * S, 255)
    out.putalpha(a.resize(size, Image.LANCZOS).point(lambda v: 255 if v >= 128 else 0))
    out.save(ART / ("wtyczka-%s%s.png" % (name, "-maly" if small else "")), optimize=True)


for name, word, picture in (("iptv", "IPTV", "iptv.png"), ("radio", "RADIO", "radio.png"), ("video", "VIDEO", "video.png"), ("ipscanner", "IP SCAN", "ip-scanner.png"),
                            ("wifiscanner", "WI-FI", "wifi-scanner.png"), ("manager", "MANAGER", "menedzer.png"), ("remote", "REMOTE", "remote.png")):
    draw(name, word, picture, False); draw(name, word, picture, True)
