"""Podgląd ekranów bez dekodera (przybliżony): rysuje skórkę wtyczki do PNG. Prawdziwy konwerter z podanego źródła Enigmy2 sprawdza szablon listy."""
import os, sys, types, xml.etree.ElementTree as ET
sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "tests"))
import fake
from PIL import Image, ImageDraw, ImageFont
FONT = "/usr/share/fonts/truetype/liberation/LiberationSans-Regular.ttf"   # taka sama jak w skorkach dekoderow
font = lambda n: ImageFont.truetype(FONT, int(int(n) * 0.9))
col = lambda c: tuple(bytes.fromhex(c[-6:]))
def text(d, box, s, f, c, h="left", v="top"):
    x, y, w, hh = box; lines = []
    for para in str(s).split("\n"):
        cur = ""
        for word in para.split(" "):
            t = (cur + " " + word).strip()
            if cur and d.textlength(t, font=f) > w: lines.append(cur); cur = word
            else: cur = t
        lines.append(cur)
    lh = f.size * 1.36
    if len(lines) * lh > hh + 4 and hh > 8: print("NIE MIEŚCI SIĘ:", s[:60], len(lines), "linie w", hh)
    y += (hh - lh * len(lines)) / 2 if v == "center" else 0
    for l in lines:
        tw = d.textlength(l, font=f); d.text((x + {"left": 0, "center": (w - tw) / 2, "right": w - tw}[h], y), l, font=f, fill=c); y += lh
def draw(screen, out):
    r = ET.fromstring(screen.skin); W, H = map(int, r.get("size").split(","))
    im = Image.new("RGB", (W, H), col(r.get("backgroundColor"))); d = ImageDraw.Draw(im)
    for e in sorted(r, key=lambda e: int(e.get("zPosition", 0))):
        x, y = map(int, e.get("position").split(",")); w, h = map(int, e.get("size").split(","))
        assert x + w <= W and y + h <= H, e.attrib
        if e.tag == "eLabel": d.rectangle((x, y, x + w - 1, y + h - 1), fill=col(e.get("backgroundColor"))); continue
        if e.get("source"):
            ns = {"gFont": lambda n, s: s, "RT_HALIGN_LEFT": 1, "RT_HALIGN_RIGHT": 2, "RT_VALIGN_CENTER": 4,
                  "MultiContentEntryText": lambda **k: ("t", k), "MultiContentEntryPixmapAlphaTest": lambda **k: ("p", k)}
            t = eval(e.find("convert").text, ns); ih = t["itemHeight"]
            for i, row in enumerate(screen["list"].list[: h // ih]):
                if i == screen["list"].i: d.rectangle((x, y + i * ih, x + w - 1, y + (i + 1) * ih - 1), fill=col(e.get("backgroundColorSelected")))
                for kind, k in t["template"]:
                    px, py = x + k["pos"][0], y + i * ih + k["pos"][1]
                    if kind == "p":
                        p = Image.open(row[k["png"]]).convert("RGBA"); im.paste(p, (px, py), p)
                    else: text(d, (px, py) + k["size"], row[k["text"]], font(t["fonts"][k["font"]]), col("%06x" % k["color"]), "right" if k["flags"] & 2 else "left", "center")
            continue
        w_ = screen[e.get("name")] if e.tag == "widget" and e.get("name") in screen else None
        if w_ is not None and not getattr(w_, "shown", True): continue
        if isinstance(w_, fake.Widget) and not hasattr(w_, "text"):   # obrazek: z wygladu albo wstawiony przez program
            pic = w_.instance.pixmap or e.get("pixmap")
            if not pic: continue
            x, y = w_.instance.at or (x, y); w, h = w_.instance.box or (w, h)
            p = Image.open(getattr(pic, "path", pic)).convert("RGBA")
            if hasattr(pic, "path"): p.thumbnail((pic.s.w, pic.s.h))
            im.paste(p.crop((0, 0, w, h)), (x, y), p.crop((0, 0, w, h))); continue
        if w_ is not None and getattr(w_, "instance", None) is not None and w_.instance.box: w, h = w_.instance.box; x, y = w_.instance.at or (x, y)
        if e.get("pixmap"):
            p = Image.open(e.get("pixmap")).convert("RGBA"); im.paste(p, (x, y), p); continue
        if e.get("itemHeight"):
            m, ih = screen[e.get("name")], int(e.get("itemHeight")); d.rectangle((x, y, x + w - 1, y + h - 1), fill=col(e.get("backgroundColor")))
            for i, row in enumerate(m.rows[: h // ih]):
                if i == m.index: d.rectangle((x, y + i * ih, x + w - 1, y + (i + 1) * ih - 1), fill=col(e.get("backgroundColorSelected")))
                text(d, (x + 8, y + i * ih, w - 16, ih), row, font(e.get("font").split(";")[1]), col(e.get("foregroundColor")), "left", "center")
            continue
        if e.get("transparent") != "1" and e.get("backgroundColor") != r.get("backgroundColor"): d.rectangle((x, y, x + w - 1, y + h - 1), fill=col(e.get("backgroundColor")))
        text(d, (x, y, w, h), screen[e.get("name")].text, font(e.get("font").split(";")[1]), col(e.get("foregroundColor") or "#ffffff"), e.get("halign", "left"), e.get("valign", "top"))
    im.save(out)
