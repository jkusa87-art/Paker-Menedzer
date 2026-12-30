"""Podgląd Radia, IPTV i Wideo: python3 tools/shots_media.py <folder Extensions> <folder na PNG>"""
import sys, os, importlib, tempfile, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import preview, fake
sys.path.insert(0, sys.argv[1])
ROWS = {"Radio": ["RMF FM", "Radio ZET", "Eska", "Polskie Radio Trójka", "TOK FM", "Antyradio", "Radio Maryja", "VOX FM"], "IPTV": ["Kanał pierwszy HD", "Kanał drugi HD", "Informacje", "Sport", "Filmy"], "Video": ["Wakacje 2026.mp4", "Film rodzinny.mkv"]}
for app, names in ROWS.items():
    for w, h in ((720, 576),):  # HD i Full HD: nowy wygląd z media/shelf.py
        for lang in ("pl_PL", "de_DE", "ru_RU") if h != 1080 else ("pl_PL",):
            fake.Size.w, fake.Size.h, fake.LANG[0] = w, h, lang
            for m in [k for k in sys.modules if k.startswith("Paker" + app)]: del sys.modules[m]
            m = importlib.import_module("Paker%s.plugin" % app); m.STATE = tempfile.mktemp()
            s = m.PakerMedia(fake.Session()); out = lambda n: "%s/%s-%d-%s-%s.png" % (sys.argv[2], app, h, lang[:2], n)
            if app == "IPTV": s.source, s.server = "x", m.iptv.Xtream("http://x.pl", "u", "p"); s.server.exp = time.time() + 1e6
            s.open_rows(m.TITLE, s.home(), "home"); preview.draw(s, out("start"))
            rows = [dict(m.core.item(n, "http://example.com/%d" % i, "Polska"), no=i + 1, live=1) if app == "IPTV" else m.core.item(n, "http://example.com/%d" % i, "Polska") for i, n in enumerate(names)]
            now = int(time.time()); s.epg["http://example.com/1"] = (0, [(now - 900, now + 1800, "Wiadomości wieczorne", "Przegląd najważniejszych wydarzeń dnia z kraju i ze świata.", ""), (now + 1800, now + 5400, "Film fabularny", "", "")])
            if app == "Video": rows.insert(0, {"name": "Filmy", "url": "/media/usb/Filmy", "group": "", "directory": True})
            s.open_rows("Polska", rows, "channels"); s.shelf.moveToIndex(1); preview.draw(s, out("lista"))
            s.open_settings(); preview.draw(s, out("ustawienia"))
            if app == "IPTV": b = m.PakerBar(None); b.fill(*m.Host(s, rows, 1).bar()); preview.draw(b, out("pasek"))
