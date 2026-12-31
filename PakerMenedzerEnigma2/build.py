#!/usr/bin/env python3
"""Buduje pakiety .ipk i katalog dla dekoderów Enigma2.
Użycie: python3 build.py <folder z repozytorium jkusa87-art.github.io> [manager ipscanner wifiscanner radio iptv video]
Bez nazw buduje wszystko. Budujemy tylko to, co ma nowy numer wersji.
Pliki trafiają do enigma2/ na stronie, a listę programów robi scripts/enigma2.py z apps.json."""
import gzip, io, json, pathlib, shutil, subprocess, sys, tarfile, time
from PIL import Image

ROOT = pathlib.Path(__file__).parent.resolve()
DIST = ROOT / "dist"
STAMP = int(time.time())  # Python na dekoderze rozpoznaje zmieniony plik po dacie, wiec data musi byc prawdziwa


BG, PANEL = (0x10, 0x1a, 0x26, 255), (0x18, 0x26, 0x36, 255)   # shared/paker.py


def png(path, size, back=None):
    """back: jednolite tlo. Czesc dekoderow przepisuje polprzezroczyste punkty wprost na ekran i przeswituje przez nie telewizja."""
    im = Image.open(path).convert("RGBA").resize((size, size), Image.LANCZOS)
    if back:
        im = Image.alpha_composite(Image.new("RGBA", im.size, back), im)
    out = io.BytesIO()
    im.save(out, "PNG", optimize=True)
    return out.getvalue()


def targz(files):
    raw = io.BytesIO()
    with tarfile.open(fileobj=raw, mode="w", format=tarfile.GNU_FORMAT) as t:
        dirs = sorted({str(p) for f in files for p in pathlib.PurePosixPath(f).parents if str(p) != "."})
        for d in ["."] + dirs:
            i = tarfile.TarInfo("./" + d if d != "." else ".")
            i.type, i.mode, i.mtime = tarfile.DIRTYPE, 0o755, STAMP
            t.addfile(i)
        for name, (data, mode) in sorted(files.items()):
            i = tarfile.TarInfo("./" + name)
            i.size, i.mode, i.mtime = len(data), mode, STAMP
            t.addfile(i, io.BytesIO(data))
    return gzip.compress(raw.getvalue(), 9, mtime=STAMP)


def ipk(meta, plugin):
    base = "usr/lib/enigma2/python/Plugins/Extensions/%s/" % meta["folder"]
    control = ("Package: {package}\nVersion: {version}\nArchitecture: all\nSection: extra\nPriority: optional\n"
               "Maintainer: PakerSoft.com <PakerSoft@gmail.com>\nHomepage: https://pakersoft.com\nLicense: GPL-3.0\n"
               "Description: {summary}\n").format(**meta)
    postrm = ('#!/bin/sh\n[ -n "$D" ] && exit 0\nd=/%s\n[ -f "$d"plugin.py ] || rm -rf "$d"\nexit 0\n' % base)
    controls = {"control": (control.encode(), 0o644), "postrm": (postrm.encode(), 0o755)}
    data_files = {base + k: (v, 0o644) for k, v in plugin.items()}
    if meta["folder"] == "PakerIPTV":
        # Install the directory as package data, even if postinst is deferred.
        # playlists.txt itself is user-owned and must never be replaced by opkg.
        data_files["etc/enigma2/pakeriptv/README.txt"] = (
            b"IPTV by Paker\nThe plugin creates playlists.txt on installation or GUI restart.\n"
            b"One M3U URL per line, or paste a complete M3U playlist.\n", 0o644)
        postinst = """#!/bin/sh
set -e
d="${D:-}/etc/enigma2/pakeriptv"
old="${D:-}/etc/enigma2/Iptv by Paker/playlists.txt"
[ -f "$old" ] || old="${D:-}/etc/Iptv by Paker/playlists.txt"
f="$d/playlists.txt"
umask 077
mkdir -p "$d"
if [ ! -f "$f" ]; then
    [ ! -e "$f" ] && [ ! -L "$f" ] || exit 1
    if [ -f "$old" ]; then
        (set -C; cat "$old" > "$f")
    else
        (set -C; printf '%s\\n' '# IPTV by Paker: one M3U URL per line, or paste a complete M3U playlist.' > "$f")
    fi
fi
[ -f "$f" ] || exit 1
exit 0
"""
        controls["postinst"] = (postinst.encode(), 0o755)
    parts = (("debian-binary", b"2.0\n"),
             ("control.tar.gz", targz(controls)),
             ("data.tar.gz", targz(data_files)))
    out = b"!<arch>\n"
    for name, data in parts:
        out += ("%-16s%-12d%-6d%-6d%-8s%-10d`\n" % (name, STAMP, 0, 0, "100644", len(data))).encode() + data + (b"\n" if len(data) % 2 else b"")
    return out


MEDIA = {"radio": ("Radio", "#00f08a24"), "iptv": ("IPTV", "#003b9eff"), "video": ("Video", "#00ff7a1a")}


def media(folder):
    """Radio, IPTV i Wideo to jeden kod (media/) z innymi ustawieniami; nazwa i ikona z apps.json strony."""
    m = json.loads((ROOT / folder / "meta.json").read_text())
    app = next(a for a in json.loads((SITE / "apps.json").read_text("utf-8"))["apps"] if a["id"] == folder)
    icon = SITE / app["icon"].split("/", 3)[3].split("?")[0]
    files = {p.name: p.read_bytes() for p in (ROOT / "media").glob("*.py")}
    files["paker.py"] = (ROOT / "shared/paker.py").read_bytes()
    files["board.py"] = (ROOT / "shared/board.py").read_bytes()
    files.update(form())
    files.update(ads(folder))
    files.update(updater())
    files["settings.py"] = ("# -*- coding: utf-8 -*-\nfrom __future__ import unicode_literals\nAPP = %r\nPACKAGE = %r\nVERSION = %r\nACCENT = %r\nNAMES = %s\n" % (
        folder, m["package"], m["version"], MEDIA[folder][1], json.dumps(app["names"], ensure_ascii=False))).encode()
    files.update(browser(folder))
    files["brand-sd.png"] = png(icon, 48, back=BG)
    files.update({"ui/brand-%s.png" % k: png(icon, n, back=(0x13, 0x20, 0x3a, 255)) for k, n in (("sd", 29), ("hd", 52), ("fhd", 78))})
    files.update({"ui/" + p.name: p.read_bytes() for p in (ROOT / "art/ui" / folder).glob("*.png")})   # tools/make_ui.py
    return files


def browser(folder):
    """Ikona w przeglądarce wtyczek (tools/make_icons.py)."""
    return {"plugin.png": (ROOT / "art" / ("wtyczka-%s-maly.png" % folder)).read_bytes(), "plugin-hd.png": (ROOT / "art" / ("wtyczka-%s.png" % folder)).read_bytes()}


ADS = ("paker", "iptv", "radio", "video", "remote", "phone-link", "photo", "office", "pdf-editor", "qr")


def ads(folder):
    """Pasek na dole: wybrane programy z banners.json strony, bez samego siebie."""
    rows = {b["id"]: b for b in json.loads((SITE / "banners.json").read_text("utf-8"))["banners"]}
    rows = [rows[i] for i in ADS if i in rows and i != folder]
    apps = {a["id"]: a for a in json.loads((SITE / "apps.json").read_text("utf-8"))["apps"]}

    def words(b):
        """Nazwa i haslo z apps.json; haslo tylko wtedy, gdy zmiesci sie obok nazwy."""
        title = {k: "Paker" if v == "Paker by Paker" else v for k, v in (b.get("titles") or {"en": b["title"]}).items()}
        tag = {} if b["id"] == "video" else apps[b["id"]].get("tagline") or {}   # haslo Wideo mowi o serwisach, ktorych na dekoderze nie ma
        return {"id": b["id"], "title": title, "text": {k: v for k, v in tag.items() if len(v) + len(title.get(k, title["en"])) <= 66}}
    files = {"banner.py": (ROOT / "shared/banner.py").read_bytes()}
    files["banner_data.py"] = ("# -*- coding: utf-8 -*-\nfrom __future__ import unicode_literals\nADS = %s\n" % json.dumps(
        [words(b) for b in rows], ensure_ascii=False)).encode()
    for k, n in (("hd", 42), ("fhd", 63)):
        files.update({"ui/ad-%s-%s.png" % (b["id"], k): png(SITE / b["icon"], n, back=(0x18, 0x26, 0x3f, 255)) for b in rows})
        files["ui/ad-pill-%s.png" % k] = (ROOT / "art/ui" / ("ad-pill-%s.png" % k)).read_bytes()
    return files


def form():
    """Okno z polami i klawiatura Paker."""
    return {"form.py": (ROOT / "shared/form.py").read_bytes(), **{"ui/" + p.name: p.read_bytes() for p in (ROOT / "art/ui/form").glob("*.png")}}


def updater():
    """Pytanie „Aktualizuj / Pomiń” po otwarciu programu; pobieranie i teksty są te same co w menedżerze."""
    return {name: (ROOT / src).read_bytes() for name, src in (("update.py", "shared/update.py"), ("certs.pem", "shared/certs.pem"),
                                                              ("packages.py", "manager/core.py"), ("update_texts.py", "manager/texts.py"))}


def sources(folder):
    if folder in MEDIA:
        return media(folder)
    d = ROOT / folder
    files = {p.name: p.read_bytes() for p in d.glob("*.py")}
    files["paker.py"] = (ROOT / "shared/paker.py").read_bytes()
    files.update(browser(folder))
    files.update(ads(folder))
    if folder == "ipscanner":
        files.update(form())
    files.update({n: (ROOT / "shared" / n).read_bytes() for n in ("board.py",) + (("oui.py", "oui.gz") if folder != "manager" else ())})
    icon = SITE / "img" / {"manager": "menedzer.png", "ipscanner": "ip-scanner.png", "wifiscanner": "wifi-scanner.png"}[folder]
    files.update({"ui/brand-%s.png" % k: png(icon, n, back=(0x14, 0x1b, 0x2a, 255) if folder == "manager" else (0x13, 0x20, 0x3a, 255)) for k, n in (("sd", 29), ("hd", 52), ("fhd", 78))})
    files.update({"ui/" + p.name: p.read_bytes() for p in (ROOT / "art/ui" / folder).glob("*.png")})   # tools/make_ui.py
    files.update({k: v for k, v in updater().items() if folder != "manager" or k in ("update.py", "certs.pem")})
    return files


def package(folder, name, extra=None):
    m = json.loads((ROOT / folder / "meta.json").read_text())
    data = ipk(m, {**sources(folder), **(extra or {})})
    (DIST / name).write_bytes(data)
    shutil.copy(DIST / name, SITE / "enigma2" / name)
    print(name, m["version"], len(data))


def catalog(*args):
    subprocess.run([sys.executable, SITE / "scripts/enigma2.py", *args], check=True)


SITE = pathlib.Path(sys.argv[1]).resolve()
WANTED = sys.argv[2:] or ["ipscanner", "wifiscanner", *MEDIA, "manager"]
shutil.rmtree(DIST, ignore_errors=True)
DIST.mkdir()
if "ipscanner" in WANTED:
    package("ipscanner", "IPScanner-Enigma2.ipk")
if "wifiscanner" in WANTED:
    package("wifiscanner", "WiFiScanner-Enigma2.ipk")
for name, (file, _) in MEDIA.items():
    if name in WANTED:
        package(name, file + "-Enigma2.ipk")
if "manager" in WANTED:
    catalog("--bez-menedzera")   # tę listę menedżer ma w środku na wypadek braku internetu
    package("manager", "Paker-Menedzer-Enigma2.ipk", {"icon.png": png(ROOT / "art/manager.png", 56, back=PANEL), "packages/catalog.json": (SITE / "enigma2/catalog.json").read_bytes()})
catalog()
