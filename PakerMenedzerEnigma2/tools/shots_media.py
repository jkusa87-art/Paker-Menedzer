"""Podgląd Radia, IPTV i Wideo: python3 tools/shots_media.py <folder Extensions> <folder na PNG>"""
import sys, os, importlib, tempfile
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import preview, fake
sys.path.insert(0, sys.argv[1])
ROWS = {"Radio": ["RMF FM", "Radio ZET", "Eska", "Polskie Radio Trójka", "TOK FM", "Antyradio", "Radio Maryja", "VOX FM"], "IPTV": ["Kanał pierwszy", "Kanał drugi", "Informacje", "Sport", "Filmy"], "Video": ["Wakacje 2026.mp4", "Film rodzinny.mkv"]}
for app, names in ROWS.items():
    for w, h in ((1280, 720), (1920, 1080), (720, 576)):
        for lang in ("pl_PL", "de_DE") if h != 1080 else ("pl_PL",):
            fake.Size.w, fake.Size.h, fake.LANG[0] = w, h, lang
            for m in [k for k in sys.modules if k.startswith("Paker" + app)]: del sys.modules[m]
            m = importlib.import_module("Paker%s.plugin" % app); m.STATE = tempfile.mktemp()
            s = m.PakerMedia(fake.Session()); rows = [m.core.item(n, "http://example.com/%d" % i, "Polska") for i, n in enumerate(names)]
            if app == "Video": rows.insert(0, {"name": "Filmy", "url": "/media/usb/Filmy", "group": "", "directory": True})
            s.replace(rows); s["items"].moveToIndex(1); preview.draw(s, "%s/%s-%d-%s.png" % (sys.argv[2], app, h, lang[:2]))
