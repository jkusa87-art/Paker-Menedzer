# -*- coding: utf-8 -*-
"""Radio, IPTV i Wideo z gotowych pakietow (dist/), na Pythonie 2.7 i 3. Serwer Xtream, portal Stalker, lista M3U i przewodnik sa udawane, ale rozmowa z nimi idzie przez prawdziwe HTTP."""
from __future__ import print_function, unicode_literals
import base64, gzip, importlib, io, json, os, shutil, sys, tarfile, tempfile, threading, time, unittest
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import fake
try:
    from http.server import BaseHTTPRequestHandler, HTTPServer
    from urllib.parse import urlsplit, parse_qs
except ImportError:
    from BaseHTTPServer import BaseHTTPRequestHandler, HTTPServer
    from urlparse import urlsplit, parse_qs
TMP = tempfile.mkdtemp(); DIST = os.path.join(fake.ROOT, "dist")
def unpack(ipk):
    with open(ipk, "rb") as f: d = f.read()
    i = 8
    while i < len(d):
        name, size = d[i:i+16].decode().strip(), int(d[i+48:i+58])
        if name == "data.tar.gz":
            p = os.path.join(TMP, "d.tgz")
            with open(p, "wb") as f: f.write(d[i+60:i+60+size])
            t = tarfile.open(p); t.extractall(TMP); t.close()
        i += 60 + size + size % 2
for n in ("Radio", "IPTV", "Video"): unpack(os.path.join(DIST, n + "-Enigma2.ipk"))
sys.path.insert(0, os.path.join(TMP, "usr/lib/enigma2/python/Plugins/Extensions"))
P = dict((a, importlib.import_module(str("Paker%s.plugin" % f))) for a, f in (("radio", "Radio"), ("iptv", "IPTV"), ("video", "Video")))
core, I, R = P["iptv"].core, P["iptv"].iptv, P["radio"].radio
b64 = lambda s: base64.b64encode(s.encode("utf-8")).decode("ascii")
NOW = int(time.time())
xt = lambda t: time.strftime(str("%Y%m%d%H%M%S +0000"), time.gmtime(t))

class Server(BaseHTTPRequestHandler):
    seen, busy, api, video = [], 0, True, b"\x47" * 20000
    def log_message(self, *a): pass
    def out(self, body, code=200, kind="application/json", **head):
        body = body if isinstance(body, bytes) else body.encode("utf-8") if not isinstance(body, (dict, list)) else json.dumps(body).encode("utf-8")
        self.send_response(code); self.send_header(str("Content-Type"), str(kind)); self.send_header(str("Content-Length"), str(len(body)))
        for k, v in head.items(): self.send_header(str(k), str(v))
        self.end_headers(); self.wfile.write(body)
    def do_GET(self):
        u = urlsplit(self.path); q = dict((k, v[0]) for k, v in parse_qs(u.query).items()); Server.seen.append((self.path, dict(self.headers.items())))
        base = "http://127.0.0.1:%d" % PORT
        if u.path == "/player_api.php":
            if not Server.api: return self.out("<html>", 404)
            if q["password"] != "p&ż" .encode("utf-8").decode("utf-8") and q["password"] != str("p&ż".encode("utf-8")): return self.out({"user_info": {"auth": 0}})
            a = q.get("action")
            if a is None: return self.out({"user_info": {"auth": 1, "exp_date": str(NOW + 86400 * 30), "max_connections": "1"}})
            if a.endswith("_categories"): return self.out([{"category_id": "1", "category_name": "PL| Ogólne"}, {"category_id": 2, "category_name": "XXX Adults"}])
            if a == "get_live_streams":
                rows = [{"num": 7, "name": "TVP 1 HD", "stream_id": 11, "category_id": "1", "stream_icon": "", "tv_archive": 1, "tv_archive_duration": "3"}, {"num": 8, "name": "Polsat]}", "stream_id": 12, "category_id": "1"}, {"num": 9, "name": "Nocny", "stream_id": 13, "category_id": "2"}]
                return self.out([r for r in rows if q.get("category_id") in (None, r["category_id"])])
            if a == "get_vod_streams": return self.out([{"name": "Film", "stream_id": 21, "category_id": "1", "container_extension": "mkv"}])
            if a == "get_series": return self.out([{"name": "Serial", "series_id": 31, "category_id": "1", "plot": "Opis"}])
            if a == "get_vod_info": return self.out({"info": {"plot": "Fabuła"}})
            if a == "get_series_info": return self.out({"episodes": {"2": [{"id": "9", "episode_num": 1, "title": "S2 pierwszy", "season": 2, "container_extension": "mp4"}], "1": [{"id": "8", "episode_num": 2, "title": "drugi", "season": 1}, {"id": "7", "episode_num": "1", "title": "pierwszy", "season": 1}]}})
            if a in ("get_short_epg", "get_simple_data_table"):
                e = lambda t, s, l: {"title": b64(t), "description": b64("opis " + t), "start_timestamp": str(s), "stop_timestamp": str(s + l), "start": "2026-12-30 18:05:00"}
                return self.out({"epg_listings": [e("Były", NOW - 7200, 3600), e("Wiadomości", NOW - 600, 1800), e("Później", NOW + 1200, 1800)]})
        if u.path == "/portal.php":
            if "mac=00%3A1A%3A79%3AAA%3ABB%3ACC" not in self.headers.get("Cookie", ""): return self.out("Authorization failed.")
            a = q["action"]
            if a == "handshake": return self.out({"js": {"token": "TOK"}})
            if self.headers.get("Authorization") != "Bearer TOK": return self.out("Authorization failed.")
            if a == "get_genres": return self.out({"js": [{"id": "*", "title": "All"}, {"id": "5", "title": "Info"}]})
            if a == "get_ordered_list":
                rows = [{"id": str(n), "name": "Kanał %d" % n, "number": str(n), "cmd": "ffmpeg http://localhost/ch/%d_" % n, "tv_genre_id": "5"} for n in (1, 2, 3)]; p = int(q["p"])
                return self.out({"js": {"total_items": 3, "max_page_items": 2, "data": rows[p * 2 - 2:p * 2]}})
            if a == "create_link": return self.out({"js": {"cmd": "ffmpeg %s/live.ts?stream=&t=1" % base}})
            if a == "get_short_epg": return self.out({"js": [{"start_timestamp": NOW - 60, "stop_timestamp": NOW + 600, "name": "Na żywo", "descr": ""}]})
            return self.out({"js": {"id": 1}})
        if u.path in ("/lista.m3u", "/get.php"):
            if Server.busy: Server.busy -= 1; return self.out("", 503)
            return self.out(M3U.replace("BASE", base).encode("utf-8-sig"), kind="audio/x-mpegurl")
        if u.path == "/moved": return self.out("", 308, Location=base + "/lista.m3u")
        if u.path == "/epg.gz":
            z = io.BytesIO(); g = gzip.GzipFile(fileobj=z, mode="wb"); g.write(XML.encode("utf-8")); g.close(); return self.out(z.getvalue(), kind="application/gzip")
        if u.path == "/live.ts": return self.out(Server.video, kind="video/mp2t")
        if u.path == "/hls": return self.out("#EXTM3U\n#EXT-X-VERSION:3\n", kind="application/vnd.apple.mpegurl")
        self.out("nie ma", 404)
M3U = '''#EXTM3U url-tvg="BASE/epg.gz"
#EXTINF:-1 tvg-id="tvp1.pl" tvg-chno="5" group-title="Polska, info" catchup="append" catchup-days="2",Śląsk
#EXTVLCOPT:http-user-agent=Moj Odtwarzacz
http://example.com/a
#EXTINF:-1 group-title="Polska, info",PL| TVP 2 FHD
rtmp://example.com/b
#EXTINF:-1 group-title="Sport",Sport
http://user:pass@example.com/c|User-Agent=Kodi%20X&Referer=http://r.pl/
#EXTINF:-1 group-title="Filmy",Film (2020)
http://example.com/movie/u/p/1.mkv
#EXTINF:-1 group-title="Seriale",Dom S01E02
http://example.com/series/u/p/3.mkv
#EXTINF:-1 group-title="Seriale",Dom S01E01
http://example.com/series/u/p/2.mkv
to nie jest adres
'''
XML = '''<?xml version="1.0"?><tv><channel id="tvp1.pl"><display-name>TVP 1</display-name></channel><channel id="TVP2"><display-name lang="pl">TVP2 HD</display-name></channel><channel id="x"><display-name>Obcy</display-name></channel>
<programme start="%s" stop="%s" channel="tvp1.pl"><title lang="pl">Teleexpress &amp; pogoda</title><desc>D</desc></programme>
<programme start="%s" stop="%s" channel="TVP2"><title>Panorama</title></programme><programme start="%s" stop="%s" channel="x"><title>Nie</title></programme></tv>''' % ((xt(NOW - 60), xt(NOW + 600)) * 3)
SERVER = HTTPServer(("127.0.0.1", 0), Server); PORT = SERVER.server_port; BASE = "http://127.0.0.1:%d" % PORT
T = threading.Thread(target=SERVER.serve_forever); T.daemon = True; T.start()
A, B, C = [dict(core.item(n, "http://example.com/%d" % i), live=1, no=i + 1) for i, n in enumerate(("Łódź", "Żary", "Ćmielów"))]

def offline(*a, **k): raise IOError("offline")
for f in ("Radio", "IPTV", "Video"): importlib.import_module(str("Paker%s.packages" % f)).fetch = offline   # wersje sprawdza osobny test

class Media(unittest.TestCase):
    def make(self, app, keep=False, start=True):
        m = P[app]; m.STATE = os.path.join(TMP, app + ".json"); m.PLAYING.clear(); m.SLEEP.off(); m.country = lambda: "PL"
        m.core.IPTV_PLAYLISTS = os.path.join(TMP, "etc", "enigma2", "pakeriptv", "playlists.txt"); m.core.playlists = lambda: []
        m.iptv.free_guides = lambda c: []
        m.core.LEGACY_IPTV_PLAYLISTS = (os.path.join(TMP, "legacy-newer.txt"), os.path.join(TMP, "legacy-older.txt"))
        if not keep:
            shutil.rmtree(os.path.dirname(m.core.IPTV_PLAYLISTS), True)
            for p in m.core.LEGACY_IPTV_PLAYLISTS + (m.STATE,):
                if os.path.exists(p): os.unlink(p)
        m.radio.api = self.api; self.asked = []
        s = m.PakerMedia(fake.Session())
        if start:
            for f in s.onLayoutFinish: f()
            self.wait(s)
        return m, s
    def api(self, path, **q):
        self.asked.append((path, q))
        if "states" in path: return [{"name": "Śląskie", "stationcount": 9}]
        if "countries" in path: return [{"name": "Poland", "iso_3166_1": "PL", "stationcount": 3}]
        if "byuuid" in path: return [{"stationuuid": "0" * 36, "name": "RMF FM", "url": "http://nowy.example.com/rmf"}]
        return [{"stationuuid": "0" * 36, "name": "RMF FM", "url_resolved": "http://rs.example.com/rmf", "countrycode": "PL", "country": "Poland", "codec": "MP3", "bitrate": 128, "tags": "pop"}, {"name": "Domowe", "url": "http://192.168.1.1/x"}, {"name": "RMF FM", "url": "https://rs.example.com/rmf/"}]
    def wait(self, s, cond=None, limit=8):
        end = time.time() + limit
        while time.time() < end:
            fake.tick()
            if not s.busy and not s.waiting and (not cond or cond()): return
            time.sleep(.005)
        raise AssertionError("za dlugo: " + s["status"].text)
    def names(self, s): return [core.text(r["name"]) for r in s.visible]
    def go(self, s, name):
        i = [i for i, n in enumerate(self.names(s)) if n == name]; self.assertTrue(i, (name, self.names(s)))
        s.shelf.moveToIndex(i[0]); s.activate(); self.wait(s)
    def player(self, s):
        cb, a, k = s.session.calls[-1]; self.assertEqual(a[0].__name__, "PakerPlayer"); p = a[0](s.session, *a[1:], **k)
        for f in p.onLayoutFinish: f()
        def end(): p.leavePlayer(); cb()
        p.end = end; return p
    def answer(self, s, value): cb, a, k = s.session.calls[-1]; cb([value] if getattr(a[0], "__name__", "") == "PakerForm" and value is not None else value if value is None else core.native(value))
    def pick(self, s, n): cb, a, k = s.session.calls[-1]; cb(k["list"][n] if isinstance(n, int) else [r for r in k["list"] if core.text(r[0]).startswith(n)][0])
    def keyboard(self, s):
        cb, a, k = s.session.calls[-1]; self.assertEqual(a[0].__name__, "PakerForm"); f = a[0](s.session, *a[1:], **k); f.callback = cb
        for x in f.onLayoutFinish: x()
        return f
    def type(self, f, value):
        """Pisze samymi strzalkami i OK, jak z pilota."""
        for c in value:
            for _i in range(5):
                hit = [(r, i) for r, row in enumerate(f.rows) for i, key in enumerate(row) if key[0] in ("c" + c, "c" + c.lower()) and (key[0] == "c" + c or f.plane in ("abc", "cyr"))]
                if hit: break
                self.goto(f, [(r, i) for r, row in enumerate(f.rows) for i, key in enumerate(row) if key[0] in ("set",)][0]); f.press()
            if c != c.lower(): self.goto(f, [(r, i) for r, row in enumerate(f.rows) for i, key in enumerate(row) if key[0] == "up"][0]); f.press()
            self.goto(f, hit[-1]); f.press()
    def goto(self, f, spot):
        for _i in range(9):
            if f.row == spot[0]: break
            (f.down if f.row < spot[0] else f.up)()
        for _i in range(20):
            if f.col == spot[1]: break
            f.right_key()
        self.assertEqual((f.row, f.col), spot)
    def form(self, s, *values):
        """Wszystkie pola i klawiatura na jednym ekranie."""
        f = self.keyboard(s); self.assertEqual(len(f.names), len(values)); f.save(); self.assertFalse(f.closed); self.assertIn("Nieprawidłowy adres", core.text(f["note"].text))
        for i, v in enumerate(values):
            self.assertEqual(f.at, i); self.assertTrue(f["box%d" % i].instance.pixmap.endswith("field-on-%s.png" % f.page.size)); f.wipe(); self.type(f, v); self.assertEqual(f.typed[i], v)
            self.assertEqual(core.text(f["kgo"].text), "Gotowe" if i == len(values) - 1 else "Dalej"); self.goto(f, (4, len(f.rows[4]) - 1)); f.press()
        self.assertTrue(f.closed)
    def test_cursor(self):
        """Poprawka w srodku tekstu i powrot do wczesniejszego pola."""
        m, s = self.make("iptv"); s.add_xtream(); f = self.keyboard(s); val = lambda i: core.text(f["val%d" % i].text); f.wipe(); self.type(f, "http://sexrwer"); f.field_down(); self.type(f, "jan"); f.field_down(); self.type(f, "abc")
        while f.row >= 0: f.up()
        self.assertEqual((f.at, val(2)), (2, "abc|")); f.left_key(); self.assertEqual(val(2), "ab|c"); f.up(); f.up(); f.up(); self.assertEqual((f.at, val(0), val(1), val(2)), (0, "http://sexrwer|", "jan", "abc"))
        for _i in range(4): f.left_key()
        f.press(); self.assertEqual((f.at, f.row > 0, val(0)), (0, True, "http://sex|rwer")); f.erase(); self.type(f, "r"); f.erase(); self.assertEqual(f.typed[0], "http://serwer")
        self.goto(f, (4, [k[0] for k in f.rows[4]].index("left"))); f.press(); f.press(); self.assertEqual(val(0), "http://|serwer"); f.right_key(); f.press(); self.assertEqual(val(0), "http://s|erwer"); f.digit(7); self.assertEqual(f.typed[0], "http://s7erwer")
        while f.row >= 0: f.up()
        f.down(); f.down(); self.assertEqual((f.at, f.row), (2, -1)); f.down(); self.assertTrue(f.row > 0 and f.at == 2); [f.move(-1) for _i in range(9)]; f.erase(); self.assertEqual((f.caret, f.typed[2]), (0, "abc"))
        f.typed[2] = "x" * 200; [f.move(1) for _i in range(300)]; self.assertTrue(val(2).endswith("x|") and len(val(2)) == 50); [f.move(-1) for _i in range(150)]; self.assertIn("|", val(2)); [f.move(-1) for _i in range(150)]; self.assertTrue(val(2).startswith("|x"))
    def test_keyboard(self):
        m, s = self.make("video"); s.search(); f = self.keyboard(s); self.assertEqual(core.text(f["kgo"].text), "Szukaj"); self.type(f, "Żółw 7"); f.digit(5); self.assertEqual(f.typed, ["Żółw 75"]); f.erase(); self.assertEqual(core.text(f["val0"].text), "Żółw 7|"); f.leave(); self.assertTrue(f.closed)
        for code in m.CODES:
            fake.LANG[0] = core.native(code + "_XX")
            try:
                for kind in ("text", "url", "pin"):
                    s.session.calls.append((lambda v: None, (sys.modules[s.form.__func__.__globals__["PakerForm"].__module__].PakerForm, "T", [("a", "", kind), ("b", "", "text")]), {})); f = self.keyboard(s)
                    for _i in range(4):
                        for r, row in enumerate(f.rows):
                            self.assertTrue(len(row) <= (16 if r == 0 else 12), (code, row))
                            if r: self.assertTrue(row[0][3] >= 0 and row[-1][3] + row[-1][2] <= f.wide, (code, row))
                        for r in range(4):
                            for i in range(len(f.rows[r + 1])): self.assertTrue(os.path.exists(f["kb%d_%d" % (r, i)].instance.pixmap)); f.row, f.col = r + 1, i; f.draw(); self.assertTrue(f["kb%d_%d" % (r, i)].instance.pixmap.endswith("-on-%s.png" % f.page.size))
                        f.plane = f.next_plane(); f.draw()
            finally: fake.LANG[0] = "pl_PL" if str is bytes else "pl_PL"
    def test_television_is_silent(self):
        for app in P:
            m = P[app]; nav = fake.Nav; m2, s = self.make(app, start=False); tv = m.eServiceReference(1, 0, core.native("tvp")); s.previous = tv; s.session.nav.now = tv
            s.tv_off(); self.assertIsNone(s.session.nav.now); s.closed = True; s.tv_on(); self.assertIs(s.session.nav.now, tv)
        m, s = self.make("radio", start=False); s.previous = tv; s.session.nav.now = tv; s.tv_off(); row = core.item("RMF", "http://rs.example.com/rmf"); s.remember = lambda r: None; s.play_radio(row); self.assertEqual(s.session.nav.now.url, row["url"])
        s.stop_radio(); self.assertIsNone(s.session.nav.now); s.play_radio(row); s.closed = True; s.stop_radio(); self.assertIs(s.session.nav.now, tv)
    def test_youtube_sound(self):
        m, s = self.make("video"); val = lambda v: type(str("V"), (), {"value": v, "save": lambda me: None})(); yt = type(str("Y"), (), {"player": val("4097"), "useDashMP4": val(True)})
        fake.mod(core.native("Components.config"), config=type(str("C"), (), {"plugins": type(str("P"), (), {"YouTube": yt})})); [fake.mod(core.native(n)) for n in ("Plugins.Extensions", "Plugins.Extensions.YouTube", "Plugins.Extensions.YouTube.YouTubeUi")]
        s.has_exte = lambda: False; s.tune_youtube(); self.assertEqual((yt.player.value, yt.useDashMP4.value), ("4097", False)); yt.useDashMP4.value = True; s.tune_youtube(); self.assertTrue(yt.useDashMP4.value)   # wybor uzytkownika zostaje
        s.has_exte = lambda: True; s.tune_youtube(); self.assertEqual((yt.player.value, yt.useDashMP4.value), ("5002", True))
    def test_youtube_pictures(self):
        """Miniatury w cudzej liscie: w tle, po powrocie do listy zostaja, a zle adresy nie przerywaja reszty."""
        yt = importlib.import_module(str("PakerVideo.youtube")); self.assertEqual(yt.better("https://i.ytimg.com/vi/a-B_1/default.jpg?x=1"), "https://i.ytimg.com/vi/a-B_1/mqdefault.jpg"); self.assertEqual(yt.better("https://yt3.ggpht.com/abc"), "https://yt3.ggpht.com/abc")
        net = []
        class YouTubeMain(fake.Screen):   # tyle, ile robi wtyczka Taapata
            def setEntryList(self):
                for e in self.yts[0]["entry_list"]:
                    if e[2]: continue
                    if e[0] in self.thumbnails: self.updateThumbnails(e[0])
                    elif e[1]: net.append(e[1])
            def decodeThumbnail(self, i, image=None): pass
            def updateThumbnails(self, i, delete=False):
                for n, e in enumerate(self.yts[0].get("entry_list", [])):
                    if e[0] == i and i in self.thumbnails: t = self.thumbnails[i]; self.yts[0]["entry_list"][n] = (e[0], e[1], self.thumbnails["default"] if t is True else t)
        ui = type(str("UI"), (), {"YouTubeMain": YouTubeMain}); asked = []
        def load(url):
            asked.append(url)
            if "zly" in url: raise IOError("404")
            return "" if "mqdefault" in url and "bez" in url else core.native("/tmp/x.jpg")
        self.assertTrue(yt.improve(ui, load)); self.assertFalse(yt.improve(ui, load)); self.assertFalse(yt.improve(type(str("U"), (), {}), load))
        s = YouTubeMain(fake.Session()); s.thumbnails = {"default": "ikona"}; s["thumbnail"] = fake.Widget(); row = lambda n: (n, "https://i.ytimg.com/vi/%s/default.jpg" % n, None)
        first = [row("a%d" % i) for i in range(6)] + [row("zly"), row("bez"), ("menu", "", None)]; s.yts = [{"entry_list": first}]; s.setEntryList(); self.assertEqual((net, first[0][2]), ([], "ikona"))
        pic = lambda l: [e[0] for e in l if isinstance(e[2], fake.Decoded)]; end = time.time() + 5
        while time.time() < end and len(pic(first)) < 7: time.sleep(.01); fake.tick()
        self.assertEqual(pic(first), ["a0", "a1", "a2", "a3", "a4", "a5", "bez"]); self.assertEqual(first[6][2], "ikona"); self.assertEqual((first[0][2].size().width()), 150 if fake.Size.w >= 1900 else 100)
        n = len(asked); again = [row("a1"), row("b")]; s.yts = [{"entry_list": again}]; s.setEntryList(); self.assertEqual(pic(again), ["a1"]); s.close(); [c() for c in s.onClose]; time.sleep(.05); fake.tick(); self.assertEqual(pic(again), ["a1"]); self.assertFalse([u for u in asked[n:] if "/a1/" in u])
    def test_order_and_banner(self):
        self.assertTrue(P["iptv"].Plugins()[0].weight < P["radio"].Plugins()[0].weight < P["video"].Plugins()[0].weight < 0)
        m, s = self.make("radio"); first = s["ad_text"].text; self.assertEqual(core.text(s["ad_more"].text), "Zobacz na PakerSoft.com"); s.shelf.ads.turn(); self.assertNotEqual(first, s["ad_text"].text); self.assertTrue(os.path.exists(s["ad_icon"].instance.pixmap))
        self.assertNotIn("radio", [a["id"] for a in importlib.import_module(str("PakerRadio.banner_data")).ADS])
    def add_xtream(self, s):
        self.go(s, "Listy kanałów"); self.go(s, "Dodaj konto Xtream Codes"); self.form(s, BASE, "u", "p&ż"); self.wait(s)

    def test_languages_and_fit(self):
        from xml.etree import ElementTree as ET
        for app, m in P.items():
            for k, v in m.T.items(): self.assertEqual((k, len(v), len(set(core.text(x).count("%") + core.text(x).count("{") for x in v))), (k, 14, 1))
            self.assertEqual(sorted(m.NAMES), sorted(m.CODES))
            for w, h in ((640, 480), (720, 576), (1280, 720), (1920, 1080), (3840, 2160)):
                for skin in (m.build_skin(w, h), m.build_bar_skin(w, h)):
                    r = ET.fromstring(skin.encode("utf-8")); W, H = map(int, r.get("size").split(","))
                    for e in r:
                        x, y = map(int, e.get("position").split(",")); a, b = map(int, e.get("size").split(","))
                        self.assertTrue(x + a <= W + 1 <= w + 1 and y + b <= H + 1 <= h + 1, (w, e.attrib))
                        if e.get("pixmap"): self.assertTrue(os.path.exists(e.get("pixmap")))
            d = m.Plugins()[0]; self.assertTrue(isinstance(d.name, str) and isinstance(d.description, str))
    def test_text_fits(self):
        m = P["iptv"]; long_ = "Radio gra dalej po wyjściu: Wyłączone"
        self.assertEqual(m.fit(long_, 26, 2), long_); self.assertEqual(m.fit("a\nb", 32, 7), "a\nb"); x = m.fit("słowo " * 60, 32, 7); self.assertEqual(len(x.split("\n")), 7); self.assertTrue(x.endswith("…") and max(map(len, x.split("\n"))) <= 32)
        self.assertEqual(len(m.fit("频" * 100, 32, 3).split("\n")), 3); self.assertEqual(m.fit("", 26, 2), "")
        self.assertEqual(m.Plugins()[0].icon, "plugin.png"); fake.mod(core.native("Components.PluginList"), BT_SCALE=1); sys.modules["Components"].PluginList = sys.modules["Components.PluginList"]
        self.assertEqual(m.Plugins()[0].icon, "plugin-hd.png"); del sys.modules["Components"].PluginList; del sys.modules["Components.PluginList"]
        for n in P: self.assertTrue(os.path.exists(os.path.join(os.path.dirname(P[n].__file__), "plugin-hd.png")))
    def lit(self, s): return [core.text(s["na%d" % i].text) for i in range(s.shelf.plan.nav) if s["na%d" % i].shown and s["nb%d" % i].shown]
    def test_tiles_and_tabs(self):
        """Radio: gora z pierwszego rzedu wchodzi na zakladki, boki chodza po nich, dol wraca; strony i kafelki."""
        m, s = self.make("radio"); self.assertEqual(self.lit(s), ["Polska"]); rows = [dict(core.item("Stacja %d" % i, "http://e.pl/%d" % i, "Poland · pop"), info="MP3") for i in range(18)]
        s.open_rows("x", rows); n = s.shelf; on = lambda: [i for i in range(16) if s["cb%d" % i].shown and core.text(s["cb%d" % i].instance.pixmap).split("/")[-1].startswith("card-on")]
        self.assertEqual(on(), [0]); n.down(); s.right(); self.assertEqual((n.index, on()), (5, [5])); n.pageDown(); self.assertEqual((n.index, core.text(s["ct0"].text), s["cb2"].shown, core.text(s["count"].text)), (17, "Stacja 16", False, "18 / 18"))
        n.down(); self.assertEqual(n.index, 17); n.up(); self.assertEqual((n.index, core.text(s["ct0"].text)), (13, "Stacja 0")); [n.up() for _i in range(4)]; self.assertTrue(n.side()); self.assertEqual(on(), [])
        s.right(); s.right(); s.right(); self.assertEqual(self.lit(s), ["Gatunek"]); n.down(); self.assertFalse(n.side()); self.assertEqual(on(), [1]); n.up(); [s.right() for _i in range(3)]; s.activate(); self.wait(s)
        self.assertEqual((self.names(s)[0], self.lit(s), len(s.stack)), ("Pop i przeboje", ["Gatunek"], 2)); n.up(); [s.right() for _i in range(9)]; self.assertEqual(self.lit(s), ["Więcej"]); s.activate(); self.assertEqual(len(s.stack), 1); self.go(s, "Ustawienia"); self.assertEqual(self.lit(s), ["Więcej"]); s.close()
    def test_side_menu(self):
        m, s = self.make("iptv"); self.assertTrue(s["message"].shown); self.assertEqual(self.lit(s), ["Ulubione"]); self.add_xtream(s); self.assertEqual(self.lit(s), ["TV na żywo"]); s.right(); self.wait(s); self.assertEqual((len(s.stack), self.lit(s), s["message"].shown), (2, ["TV na żywo"], False))
        self.go(s, "PL| Ogólne"); s.left(); self.assertTrue(s.shelf.side()); s.shelf.down(); self.assertEqual(self.lit(s), ["Filmy"]); s.back(); self.assertEqual((len(s.stack), self.lit(s)), (3, ["TV na żywo"]))
        s.left(); s.shelf.down(); s.activate(); self.wait(s); self.assertEqual((len(s.stack), self.lit(s)), (2, ["Filmy"])); s.open_settings(); self.assertEqual(self.lit(s), ["Ustawienia"]); s.back(); self.assertEqual(self.lit(s), ["Filmy"]); s.back(); self.assertEqual(self.lit(s), ["Filmy"]); s.back(); self.assertTrue(s.closed)
    def test_logos(self):
        m, s = self.make("iptv"); got = []; self.addCleanup(setattr, m, "picture", m.picture); m.picture = lambda u: got.append(u) or ("" if u.endswith("/2") else "/tmp/x.png")
        rows = [dict(core.item("Kanał %d" % i, "http://e.pl/s%d" % i), live=1, no=i + 1, logo="http://e.pl/%d" % (i % 4)) for i in range(20)]; s.open_rows("x", rows, "channels"); self.wait(s, lambda: s.shelf.cache.get("http://e.pl/3"))
        for _i in range(9): fake.tick()
        self.assertEqual((sorted(set(got))[:4], s["cn0"].shown, s["cn2"].shown, core.text(s["cn2"].text)), (["http://e.pl/%d" % i for i in range(4)], False, True, "K2")); self.assertEqual(s["cl0"].instance.box, (96, 33)); self.assertIsInstance(s["cl0"].instance.pixmap, fake.Decoded)
        s.settings["logos"] = False; s.back(); s.shelf.cache.clear(); s.open_rows("x", rows, "channels"); self.assertTrue(s["cn0"].shown); self.assertEqual(s["cl0"].instance.box, (96, 66)); s.close(); fake.tick()
        self.assertEqual([m.shelf.initials(x) for x in ("RMF FM", "Żary", "", "- 5", "频道")], ["RF", "ŻA", "?", "5", "频道"])
    def test_youtube(self):
        m, s = self.make("video"); self.assertIn("YouTube", self.names(s)); opened = []; plugin = type(str("P"), (), {"path": "/usr/lib/enigma2/python/Plugins/Extensions/YouTube", "__call__": lambda me, **k: opened.append(k)})(); items = fake.Plugins.items; ex, isd, run = m.os.path.exists, m.os.path.isdir, fake.Container.run
        try:
            m.os.path.exists = lambda p: p == "/usr/bin/opkg" or ex(p); s.session.answer = False; self.go(s, "YouTube"); self.assertEqual((opened, s.shell), ([], None))
            s.session.answer = True; fake.Container.run = staticmethod(lambda c: (1, "brak")); self.go(s, "YouTube"); self.assertIn("Nie udało", core.text(s.session.opened[-1][1]))
            m.os.path.isdir = lambda p: p == m.YOUTUBE or isd(p); fake.Container.run = staticmethod(lambda c: setattr(fake.Plugins, "items", [plugin]) or (0, "")); self.go(s, "YouTube"); self.assertEqual(opened, [{"session": s.session}]); self.assertIn("enigma2-plugin-extensions-youtube", fake.Container.log[-1])
            self.go(s, "YouTube"); self.assertIn("exteplayer3", fake.Container.log[-1]); self.assertEqual(len(opened), 1)   # raz proponuje odtwarzacz z dzwiekiem
            n = len(fake.Container.log); self.go(s, "YouTube"); self.assertEqual((len(opened), len(fake.Container.log)), (2, n))
        finally: fake.Plugins.items = items; m.os.path.exists, m.os.path.isdir = ex, isd; fake.Container.run = run
        s.close()
    def test_sd_keeps_list(self):
        fake.Size.w, fake.Size.h = 720, 576
        try: m, s = self.make("radio"); self.assertIn("items", s); self.assertEqual(self.names(s)[0], "RMF FM"); s.left(); s.right(); s.activate(); s.watch(); s.back(); self.go(s, "Gatunek"); s.close()
        finally: fake.Size.w, fake.Size.h = 1920, 1080
    def test_all_languages_open(self):
        try:
            for code in ("pl_PL", "en_GB", "de_DE", "uk_UA", "zh_CN", "sv_SE"):
                fake.LANG[0] = str(code)
                for app in P: m, s = self.make(app); s.options(); s.open_settings(); s.close()
        finally: fake.LANG[0] = str("pl_PL")

    # IPTV
    def test_xtream(self):
        m, s = self.make("iptv"); self.assertEqual(self.names(s)[:2], ["Ulubione", "Ostatnio oglądane"]); self.add_xtream(s)
        self.assertEqual(self.names(s)[:3], ["TV na żywo", "Filmy", "Seriale"]); self.assertIn("Ważna do", core.text(s["status"].text))
        self.assertEqual(os.stat(m.core.xtream_path()).st_mode & 0o777, 0o600)
        self.go(s, "TV na żywo"); self.assertEqual(self.names(s), ["Wszystkie kanały", "PL| Ogólne", "XXX Adults"])
        self.go(s, "PL| Ogólne"); self.assertEqual(self.names(s), ["TVP 1 HD", "Polsat]}"]); self.wait(s, lambda: "Wiadomości" in core.text(s["detail"].text)); self.assertIn("Później", core.text(s["detail"].text))
        s.activate(); p = self.player(s); self.assertEqual(s.session.nav.now.url, core.native(BASE + "/live/u/p%26%C5%BC/11.ts")); self.assertIn("Wiadomości", core.text(p.bar["now"].text)); self.assertTrue(p.bar["name"].text.startswith("7  TVP 1"))
        p["PakerZap"]["nextBouquet"](); self.assertTrue(s.session.nav.now.url.endswith("/12.ts")); p.up(); self.assertTrue(s.session.nav.now.url.endswith("/11.ts"))
        p.digit(8); fake.tick(); self.assertTrue(s.session.nav.now.url.endswith("/12.ts")); p.end(); self.assertIsNone(s.session.nav.now); self.assertEqual(s.previous, "TVP1"); self.assertEqual(s.selected()["no"], 8)
        s.shelf.moveToIndex(0); s.info(); self.wait(s); self.assertEqual(len(s.visible), 3); self.assertIn("[Archiwum]", self.names(s)[0]); self.assertEqual(s.shelf.getSelectedIndex(), 1)
        s.shelf.moveToIndex(0); s.activate(); p = self.player(s); self.assertEqual(s.session.nav.now.url, core.native(BASE + "/timeshift/u/p%26%C5%BC/60/2026-12-30:18-05/11.ts")); p.end()
        s.back(); s.back(); s.back(); self.go(s, "Filmy"); self.go(s, "PL| Ogólne"); self.wait(s, lambda: "Fabuła" in core.text(s["detail"].text)); s.activate(); p = self.player(s); self.assertTrue(s.session.nav.now.url.endswith("/movie/u/p%26%C5%BC/21.mkv")); p.end()
        s.back(); s.back(); self.go(s, "Seriale"); self.go(s, "PL| Ogólne"); self.go(s, "Serial"); self.assertEqual(self.names(s), ["Sezon 1", "Sezon 2"]); self.go(s, "Sezon 1"); self.assertEqual(self.names(s), ["pierwszy", "drugi"])
        s.activate(); p = self.player(s); p.doEofInternal(True); self.assertTrue(s.session.nav.now.url.endswith("/8.mp4") and not p.closed); p.doEofInternal(True); self.assertTrue(p.closed)
        s.search_for("tvp"); self.wait(s); self.assertEqual(self.names(s), ["TVP 1 HD"]); s.close()
        m, s = self.make("iptv", True); self.assertEqual(self.names(s)[0], "Wszystkie kanały"); s.back(); self.assertEqual(self.names(s)[0], "TV na żywo"); s.close()   # po ponownym otwarciu lista jest od razu
    def test_wrong_password(self):
        m, s = self.make("iptv"); self.go(s, "Listy kanałów"); self.go(s, "Dodaj konto Xtream Codes"); self.form(s, BASE, "u", "zle"); self.wait(s)
        self.assertIn("odrzucił", core.text(s["status"].text)); self.assertEqual(m.core.xtream_sources(), []); s.close()
    def test_xtream_without_api_uses_m3u(self):
        Server.api = False
        try: m, s = self.make("iptv"); self.add_xtream(s); self.assertIsNone(s.server); self.assertEqual(len(s.playlist.channels), 3); s.close()
        finally: Server.api = True
    def test_m3u(self):
        m, s = self.make("iptv"); Server.busy = 1; old = core.time.sleep; s.add_url("127.0.0.1:%d/moved" % PORT); self.wait(s, lambda: s.guide_state == "ready", 12); p = s.playlist
        self.assertEqual([(r["name"], r["group"]) for r in p.channels], [("Śląsk", "Polska, info"), ("PL| TVP 2 FHD", "Polska, info"), ("Sport", "Sport")])
        self.assertEqual((p.channels[0]["ua"], p.channels[0]["no"], p.channels[2]["ua"], p.channels[2]["ref"]), ("Moj Odtwarzacz", 5, "Kodi X", "http://r.pl/"))
        self.assertEqual([x[2] for r in p.channels[:2] for x in s.programmes(r)], ["Teleexpress & pogoda", "Panorama"]); self.assertEqual(s.programmes(p.channels[2]), [])
        self.go(s, "Seriale"); self.go(s, "Seriale"); self.go(s, "Dom"); self.assertEqual(self.names(s), ["Dom S01E01", "Dom S01E02"]); s.back(); s.back(); s.back()
        self.go(s, "TV na żywo"); self.go(s, "Polska, info"); s.activate(); p = self.player(s); self.assertEqual(s.session.nav.now.url, "http://example.com/a#User-Agent=Moj Odtwarzacz"); p.down(); self.assertEqual(s.session.nav.now.url, "rtmp://example.com/b"); p.end()
        s.filter = ""; s.apply_filter("slask"); self.assertEqual(self.names(s), ["Śląsk"]); s.back(); self.assertEqual(len(s.visible), 2); s.close()
    def test_live_reconnects(self):
        m, s = self.make("iptv"); s.settings["guard"] = False; s.open_rows("x", [A, B], "channels"); s.activate(); p = self.player(s); n = s.session.nav.count
        for i in range(3): p.doEofInternal(True); fake.tick(); self.assertEqual(s.session.nav.count, n + i + 1); self.assertFalse(p.closed)
        p.doEofInternal(True); self.assertTrue(p.closed); s.close()
    def guarded(self, players=(4097,), rows=None):
        """Zegar i pozycja obrazu pod kontrola testu."""
        m, s = self.make("iptv"); m.MOVING.clear(); s.players = lambda: [(0, "Auto")] + [(k, "Player %d" % k) for k in players]
        clock = [1000.0]; old = m.time.time; self.addCleanup(setattr, m, "time", m.time)
        m.time = type(str("Time"), (), dict((k, staticmethod(getattr(m.time, k))) for k in ("sleep", "strftime", "localtime"))); m.time.time = staticmethod(lambda: clock[0])
        s.open_rows("x", rows or [dict(A), dict(B)], "channels"); s.activate(); self.wait(s); p = self.player(s); nav = s.session.nav; nav.at = 0
        def run(seconds, moving):
            for i in range(seconds // 3):
                clock[0] += 3; nav.at += 3 if moving else 0; p.guard()
        self.addCleanup(setattr, nav, "at", 0); return m, s, p, nav, run
    def test_guard_restarts_frozen_picture(self):
        m, s, p, nav, run = self.guarded(); n = nav.count; run(60, True); self.assertEqual((nav.count, p.tries), (n, 0))
        run(9, False); self.assertFalse(p.retrying); run(6, False); self.assertTrue(p.retrying); self.assertIsNone(nav.now); self.assertIn("(1/10)", core.text(p.bar["name"].text) + core.text(p.bar["now"].text) if "now" in p.bar else str([core.text(x.text) for x in p.bar.values()]))
        p.retry(); self.assertEqual((nav.count, nav.now.url), (n + 1, A["url"])); nav.at = 0; run(90, True); self.assertEqual(nav.count, n + 1)
        run(15, False); self.assertEqual(p.tries, 1)   # po minucie dobrego obrazu liczymy od nowa
        p.retry(); p.seekstate = p.SEEK_STATE_PAUSE = (1, 0, 0, "||"); run(300, False); self.assertFalse(p.retrying); p.seekstate = None
        nav.at = 0
        for i in range(9): run(27, False); self.assertTrue(p.retrying, i); p.retry()
        self.assertEqual(p.tries, 9); nav.at = 0; run(27, False); p.retry(); self.assertEqual(p.tries, 10); run(27, False); self.assertTrue(p.closed); s.close()
    def test_guard_without_position(self):
        """Dekoder, ktory nie podaje pozycji: dobrego obrazu nie wolno przerywac."""
        m, s, p, nav, run = self.guarded(); n = nav.count; run(3600, False); self.assertEqual(nav.count, n); self.assertFalse(p.retrying)
        p.doEofInternal(True); p.doEofInternal(True); self.assertEqual(p.tries, 1); p.retry(); self.assertEqual(nav.count, n + 1); p.paker_zap(1); self.assertEqual((p.tries, nav.now.url), (0, B["url"])); p.end(); s.close()
    def test_spare_player(self):
        m, s, p, nav, run = self.guarded((4097, 5002)); kinds = [nav.now.type]
        for i in range(3): p.doEofInternal(False); p.retry(); kinds.append(nav.now.type)
        self.assertEqual(kinds, [4097, 4097, 5002, 4097]); p.doEofInternal(False); p.retry(); self.assertEqual((nav.now.type, nav.now.name), (5002, core.native("Łódź"))); run(30, True)
        self.assertEqual(s.settings["spares"], {"example.com": 5002}); p.paker_zap(1); self.assertEqual(nav.now.type, 5002); p.end()
        s.settings["player"] = 4097; self.assertEqual(s.service_kind(A["url"]), 4097); self.assertEqual(s.spares(), []); s.settings["player"] = 0; s.settings["spare"] = False; self.assertEqual(s.service_kind(A["url"]), 4097); s.close()
        self.assertEqual([m.site(u) for u in ("http://u:p@Host.pl:8080/x", "rtmp://a.b/c", "/media/x")], ["host.pl", "a.b", ""])
    def test_guard_with_stalker_and_quarterpounder(self):
        qp = fake.mod(core.native("Plugins.Extensions.QuarterPounder.plugin"), ENABLE=True); self.addCleanup(sys.modules.pop, "Plugins.Extensions.QuarterPounder.plugin")
        m, s = self.make("iptv"); s.server = m.iptv.Stalker(BASE + "/c/", "00:1A:79:AA:BB:CC"); s.open_rows("x", s.server.items(), "channels"); s.activate(); self.wait(s); p = self.player(s); self.assertIs(qp.ENABLE, False)
        n = s.session.nav.count; p.doEofInternal(True); p.retry(); self.assertTrue(p.waits); self.wait(s); self.assertFalse(p.waits); self.assertEqual(s.session.nav.count, n + 1); p.end(); self.assertIs(qp.ENABLE, True); s.close()
    def test_install_exteplayer(self):
        m, s = self.make("iptv"); have = []; real = m.os.path.exists; m.PakerMedia.has_exte = staticmethod(lambda: bool(have)); s.session.answer = True; old = fake.Container.run
        try:
            fake.Container.run = staticmethod(lambda c: (1, "brak")); s.install_exte(); self.assertIn("Nie udało", core.text(s.session.opened[-1][1])); self.assertIsNone(s.shell)
            fake.Container.run = staticmethod(lambda c: have.append(1) or (0, "ok")); s.install_exte(); self.assertEqual(s.session.opened[-1], ("TryQuitMainloop", 3)); self.assertIn((5002, "ExtePlayer3 (5002)"), s.players())
        finally: fake.Container.run = old
        s.open_settings(); self.assertIn("System Stabilnego Obrazu: Włączone", self.names(s)); self.go(s, "System Stabilnego Obrazu: Włączone"); self.assertIn("System Stabilnego Obrazu: Wyłączone", self.names(s)); s.close()
    def test_stalker(self):
        m, s = self.make("iptv"); self.go(s, "Listy kanałów"); self.go(s, "Dodaj portal Stalker (adres MAC)"); self.form(s, BASE + "/c/", "00-1a-79-aa-bb-cc"); self.wait(s)
        self.assertEqual(self.names(s)[0:2], ["TV na żywo", "Ulubione"]); self.go(s, "TV na żywo"); self.go(s, "Info"); self.assertEqual(self.names(s), ["Kanał 1", "Kanał 2", "Kanał 3"])
        s.shelf.moveToIndex(1); s.activate(); self.wait(s); p = self.player(s); self.assertTrue(s.session.nav.now.url.startswith(BASE + "/live.ts?stream=2&t=1#User-Agent=Mozilla")); p.end()
        self.wait(s, lambda: "Na żywo" in core.text(s["detail"].text)); s.close()
        m, s = self.make("iptv", True); self.assertIsInstance(s.server, m.iptv.Stalker); s.delete_source(s.source); s.close()
    def test_player_closed_before_link(self):
        m, s = self.make("iptv"); s.server = m.iptv.Stalker(BASE + "/c/", "00:1A:79:AA:BB:CC"); s.open_rows("x", s.server.items(), "channels"); s.activate(); self.wait(s); p = self.player(s); p.up(); p.end(); p.__dict__.clear(); self.wait(s); s.close()
    def test_pin_and_groups(self):
        m, s = self.make("iptv"); self.add_xtream(s); s.open_settings(); self.go(s, "Kontrola rodzicielska: Wyłączone"); self.answer(s, "12"); self.assertIn("od 4 do 8", core.text(s["status"].text)); self.answer(s, "1234"); s.back()
        self.go(s, "TV na żywo"); self.go(s, "Wszystkie kanały"); self.assertNotIn("Nocny", self.names(s)); s.back(); n = len(s.stack)
        self.go(s, "XXX Adults"); self.answer(s, "0000"); self.wait(s); self.assertEqual(len(s.stack), n); self.go(s, "XXX Adults"); self.answer(s, "1234"); self.wait(s); self.assertEqual(self.names(s), ["Nocny"]); s.back()
        s.shelf.moveToIndex(1); s.options(); self.pick(s, "Zablokuj grupę"); self.answer(s, "1234"); self.assertTrue(s.locked("live", "PL| Ogólne")); s.options(); self.pick(s, "Ukryj grupę"); self.assertEqual(self.names(s), ["Wszystkie kanały", "XXX Adults"]); s.close()
    def test_bouquet(self):
        d = os.path.join(TMP, "e2"); os.path.isdir(d) or os.mkdir(d); index = os.path.join(d, "bouquets.tv")
        with open(index, "wb") as f: f.write(b'#NAME User\n#SERVICE 1:7:1:0:0:0:0:0:0:0:FROM BOUQUET "userbouquet.favourites.tv" ORDER BY bouquet\n')
        rows = [dict(A, name="A: B", url="http://x.pl:80/a%20b"), dict(A, url="stalker:x")]
        for _i in range(2): self.assertEqual(I.save_bouquet("Łódź – IPTV", rows, 4097, d), 1)
        with open(index, "rb") as f: t = f.read().decode("utf-8")
        self.assertEqual((t.count("userbouquet.paker_lodz_iptv.tv"), t.count("favourites")), (1, 1))
        with open(os.path.join(d, "userbouquet.paker_lodz_iptv.tv"), "rb") as f: t = f.read().decode("utf-8")
        self.assertIn("#SERVICE 4097:0:1:0:0:0:0:0:0:0:http%3a//x.pl%3a80/a%2520b:A  B\n", t)
    def test_catchup(self):
        p = (NOW - 7200, NOW - 3600, "x", "", ""); r = lambda **k: dict(A, url="http://x.pl/s/index.m3u8", cud=1, **k)
        self.assertEqual(I.catchup_url(r(cu="append"), p), "http://x.pl/s/index.m3u8?utc=%d&lutc=%d" % (p[0], int(time.time())))
        self.assertEqual(I.catchup_url(r(cu="flussonic"), p), "http://x.pl/s/index-%d-3600.m3u8" % p[0]); self.assertEqual(I.catchup_url(r(cu="default", cus="?b=${start}&d={duration}"), p), "http://x.pl/s/index.m3u8?b=%d&d=3600" % p[0])
        self.assertEqual(I.catchup_url(r(cu="append"), (NOW - 9 * 86400, NOW - 9 * 86400 + 60, "", "", "")), "")
    def test_names_and_adult(self):
        self.assertEqual([I.epg_name(x) for x in ("PL| TVP 2 FHD", "TVP2 HD", "[PL] Canal+ Sport 4K", "Łódź.pl")], ["tvp2", "tvp2", "canalplussport", "lodz"])
        self.assertEqual([I.adult(x) for x in ("XXX", "Dla dorosłych", "18+", "Adult Swim", "Sussex", "Filmy")], [True, True, True, False, False, False])
    def test_big_list(self):
        rows = ["#EXTM3U"]; [rows.extend(('#EXTINF:-1 group-title="G%d",Kanał %d' % (i % 40, i), "http://x.pl/%d" % i)) for i in range(60000)]
        data = "\n".join(rows).encode("utf-8"); t = time.time(); p = I.parse_m3u(core.lines(data[i:i + 65536] for i in range(0, len(data), 65536)), 50000)
        self.assertEqual((len(p.channels), p.truncated, len(core.groups(p.channels))), (50000, True, 40)); print("60 tys. kanalow: %.1f s" % (time.time() - t))
        items = json.dumps([{"a": "ż]}\"" * 9, "n": i} for i in range(5000)], ensure_ascii=False); items = items if isinstance(items, bytes) else items.encode("utf-8")
        self.assertEqual([x["n"] for x in I.json_items(items[i:i + 777] for i in range(0, len(items), 777))], list(range(5000)))
        self.assertRaises(ValueError, list, I.json_items([b'{"user_info":{"auth":0}}']))
    def test_config_file(self):
        m, s = self.make("iptv"); c = m.core; path = c.IPTV_PLAYLISTS; self.assertEqual(os.stat(path).st_mode & 0o777, 0o600); s.close()
        data = ("# komentarz\r\nfile:///etc/passwd\r\n%s/get.php?username=u&password=p%%26%%C5%%BC\r\n%s/lista.m3u\n" % (BASE, BASE)).encode("utf-8")
        with open(path, "wb") as f: f.write(data)
        m, s = self.make("iptv", True); self.assertEqual(len(c.configured_playlists()), 2); self.assertIsInstance(s.server, m.iptv.Xtream); self.assertEqual(self.names(s)[0], "Wszystkie kanały"); s.back()   # adres get.php sam przechodzi na kategorie
        self.go(s, "Listy kanałów"); self.assertTrue(all("password" not in n for n in self.names(s))); s.close()
        with open(path, "rb") as f: self.assertEqual(f.read(), data)
        with open(path, "wb") as f: f.write('#EXTM3U\n#EXTINF:-1,Własny\nhttp://example.com/one\n'.encode("utf-8-sig"))
        m, s = self.make("iptv", True); s.open_source(path); self.wait(s); self.assertEqual(s.playlist.channels[0]["name"], "Własny"); s.close()
    def test_migration(self):
        m, s = self.make("iptv", start=False); s.close(); os.path.exists(m.core.IPTV_PLAYLISTS) and os.unlink(m.core.IPTV_PLAYLISTS)
        for p, d in zip(m.core.LEGACY_IPTV_PLAYLISTS, (b"https://example.com/newer.m3u\n", b"https://example.com/older.m3u\n")):
            with open(p, "wb") as f: f.write(d)
        self.assertEqual(m.core.configured_playlists(), ["https://example.com/newer.m3u"])
        m, s = self.make("iptv", start=False); s.close(); old = {"favorites": [core.item("Ulubiony", "http://example.com/u")], "catalog": [core.item("Śląsk", "http://example.com/a", "PL")]}
        core.save_state(m.STATE, old); m, s = self.make("iptv", True); self.assertEqual([r["name"] for r in s.playlist.channels], ["Śląsk"]); self.assertEqual([r["name"] for r in s.favorites], ["Ulubiony"]); s.close()
        m, s = self.make("iptv", True); self.assertEqual([r["name"] for r in s.playlist.channels], ["Śląsk"]); s.close()
    def test_xtream_url(self):
        c = core; self.assertEqual(c.xtream_url("https://example.com:8443/", "a+b &", "p?#/"), "https://example.com:8443/get.php?username=a%2Bb+%26&password=p%3F%23%2F&type=m3u_plus&output=ts")
        x = I.Xtream.from_url(c.xtream_url("https://example.com:8443/", "a+b &ż", "p?#/")); self.assertEqual((x.server, x.user, x.password), ("https://example.com:8443", "a+b &ż", "p?#/"))
        for server in ("", "https://", "ftp://example.com", "https://example.com?x=1", "https://u:p@example.com", "https://example.com#f", "https://example.com:99999"): self.assertRaises(ValueError, c.xtream_url, server, "u", "p")
        self.assertRaises(ValueError, c.xtream_url, "example.com", "u", "p\n"); self.assertEqual([I.fix_url(u) for u in ("a.pl:8080/x", "a.pl", "a.pl:443")], ["http://a.pl:8080/x", "https://a.pl", "https://a.pl:443"])

    # Radio
    def test_radio(self):
        m, s = self.make("radio"); self.assertEqual(self.names(s)[0], "RMF FM"); self.assertNotIn("Domowe", self.names(s)); self.assertIn("Radio WaMa", self.names(s)); self.assertEqual(self.names(s).count("RMF FM"), 1)
        s.activate(); self.assertEqual((s.session.nav.now.url, s.session.nav.now.kind), ("http://rs.example.com/rmf", 4097)); s.session.nav.tags = {1: str("Wykonawca"), 2: str("Tytuł") if str is not bytes else "Tytuł".encode("utf-8")}; s.watch(); self.assertIn("Wykonawca - Tytuł", core.text(s["status"].text))
        s.info(); s.favorite(); self.assertTrue(s.label(s.visible[0], "list").startswith("* ")); s.back(); self.go(s, "Zapamiętane utwory"); self.assertEqual(self.names(s), ["Wykonawca - Tytuł"]); s.activate(); self.assertEqual(s.songs, []); s.back()
        s.open_favorites(); self.wait(s); self.assertEqual(s.favorites[0]["url"], "http://nowy.example.com/rmf"); s.options(); self.pick(s, "Przenieś"); self.pick(s, "Nazwa nowego"); self.answer(s, "Poranne"); self.wait(s); self.assertEqual(self.names(s), ["Poranne"]); self.go(s, "Poranne"); self.assertEqual(self.names(s), ["RMF FM"])
        s.close(); self.assertEqual(s.session.nav.now, "TVP1"); self.assertEqual([core.text(r["folder"]) for r in m.core.load_state(m.STATE)["favorites"]], ["Poranne"])
    def test_radio_menus(self):
        m, s = self.make("radio"); s.back()
        for name, param in (("Region", {"state": "Śląskie"}), ("Wybierz kraj", {"countrycode": "PL"}), ("Gatunek", {"tag": "pop"})):
            self.go(s, name); s.activate(); self.wait(s); self.assertTrue(all(self.asked[-1][1].get(k) == v for k, v in param.items()), self.asked[-1]); self.assertEqual(self.names(s)[0], "RMF FM"); s.back(); s.back()
        s.search_for("radiofest"); self.wait(s); self.assertEqual(self.asked[-1][1]["name"], "radio fest"); s.close()
    def test_radio_sleep_and_keep(self):
        m, s = self.make("radio"); s.settings["keep"] = True; s.activate(); s.ask_sleep(); self.pick(s, 0); s.close(); self.assertEqual(s.session.nav.now.url, "http://rs.example.com/rmf"); fake.tick(); self.assertIsNone(s.session.nav.now)
        self.assertFalse(m.PLAYING)
    def test_country(self):
        code = {}; src = io.open(os.path.join(TMP, "usr/lib/enigma2/python/Plugins/Extensions/PakerVideo/plugin.py"), encoding="utf-8").read(); src = src[src.index("def country"):src.index("def clock")]
        code.update(core=core, lang=lambda: fake.LANG[0][:2]); exec(compile("from __future__ import unicode_literals\n" + src.encode("ascii", "ignore").decode("ascii"), str("c"), str("exec")), code)
        for c, want in (("pl_PL", "PL"), ("de_AT", "AT"), ("cs", "CZ"), ("fi", "GB")): fake.LANG[0] = str(c); self.assertEqual(code["country"](), want)
        fake.LANG[0] = str("pl_PL")

    # Wideo i wspolne
    def test_video_resume_and_next(self):
        m, s = self.make("video"); isf = os.path.isfile; os.path.isfile = lambda p: core.text(p).startswith("/media/") or isf(p)
        try:
            rows = [core.item(n, "/media/usb/" + n) for n in ("Żółty.mkv", "b.ts")]; s.open_rows("usb", rows); s.activate(); p = self.player(s); self.assertEqual((s.session.nav.now.url, s.session.nav.now.kind), (core.native("/media/usb/Żółty.mkv"), 4097))
            s.session.nav.at, s.session.nav.total = 600, 6000; p.end(); self.assertEqual(s.resume["/media/usb/Żółty.mkv"], [600, 6000]); s.activate(); self.assertIn("10:00", core.text(s.session.calls[-1][2]["list"][0][0])); self.pick(s, 0); p = self.player(s); fake.tick(); self.assertEqual(s.session.nav.sought, 600)
            p.doEofInternal(True); self.assertEqual((s.session.nav.now.url, s.session.nav.now.kind), ("/media/usb/b.ts", 1)); self.assertNotIn("/media/usb/Żółty.mkv", s.resume); p.up(); self.assertFalse(p.asked); p.end(); s.close()
            st = m.core.load_state(m.STATE); self.assertEqual(sorted(st["resume"]), ["/media/usb/b.ts"])
        finally: os.path.isfile = isf
    def test_video_music(self):
        """Muzyka w Wideo: Audius, utwory z dyskow, losowo, nastepny sam i pasek, ktory nie znika."""
        m, s = self.make("video"); M = m.music; asked, old, disks = [], m.core.read_url, s.disks
        t = lambda n, **k: dict({"id": n, "title": "Utwór " + n, "duration": 185.4, "user": {"name": "Zespół"}, "artwork": {"150x150": "https://img.example.com/%s.jpg" % n}}, **k)
        answer = {"data": [t("AAA1"), t("AAA1"), t("BBB2", user=None, artwork=None, duration="?"), t("CCC3"), t("D1x", is_stream_gated=True), t("D2x", is_delete=True), t("D3x", access={"stream": False}), t("D4x", is_streamable=False), t("../x"), t("D5x", title=""), None, 7]}
        m.core.read_url = lambda url, **k: asked.append(url) or json.dumps(answer)
        try:
            self.go(s, "Muzyka"); self.assertEqual(self.names(s), ["Utwory z dysków", "Popularne teraz", "Szukaj muzyki"])
            self.go(s, "Popularne teraz"); self.assertEqual(self.names(s), ["Odtwarzaj losowo", "Utwór AAA1", "Utwór BBB2", "Utwór CCC3"]); self.assertIn("/trending?limit=", asked[-1])
            row = s.visible[1]; self.assertEqual((row["group"], row["info"], row["logo"]), ("Zespół", "3:05", "https://img.example.com/AAA1.jpg")); self.assertNotIn("logo", s.visible[2])
            self.go(s, "Utwór AAA1"); p = self.player(s); self.assertEqual(core.text(s.session.nav.now.url), M.API + "AAA1/stream?" + M.APP); self.assertEqual(s.session.nav.now.kind, 4097)
            self.assertIsNone(p.paker_subs); self.assertEqual(core.text(p.bar["name"].text), "Utwór AAA1"); self.assertIn("Zespół", core.text(p.bar["now"].text)); self.assertIn("Utwór BBB2", core.text(p.bar["next"].text))
            s.settings["next_ep"] = False; p.doEofInternal(True); self.assertIn("BBB2", core.text(s.session.nav.now.url)); self.assertEqual(core.text(p.bar["name"].text), "Utwór BBB2")
            p.up(); self.assertIn("CCC3", core.text(s.session.nav.now.url)); p.down(); self.assertIn("BBB2", core.text(s.session.nav.now.url)); p.up()
            s.session.nav.at, s.session.nav.total = 100, 185; p.doEofInternal(True); self.assertTrue(p.left_player); p.end(); self.assertEqual(s.resume, {}); self.assertEqual(core.text(s.recent[0]["name"]), "Utwór CCC3")
            s.shelf.moveToIndex(0); s.activate(); p = self.player(s); self.assertEqual(len(p.host.rows), 3); self.assertTrue(p.host.audio); p.end()
            s.back(); self.go(s, "Szukaj muzyki"); self.answer(s, "żółty & kot"); self.wait(s); self.assertIn("search?query=%C5%BC%C3%B3%C5%82ty%20%26%20kot&limit=", asked[-1]); self.assertIn("Utwór AAA1", self.names(s))
            base = os.path.join(TMP, "muzyka"); album = os.path.join(core.native(base), core.native("Płyta")); os.makedirs(album); os.makedirs(os.path.join(base, ".ukryte"))
            for n in ("02 b.flac", "01 ą.MP3", "okładka.jpg", "film.mkv"): open(os.path.join(album, core.native(n)), "w").close()
            open(os.path.join(base, ".ukryte", "x.mp3"), "w").close(); s.disks = lambda: [{"url": base}, {"url": base}]
            s.back(); self.go(s, "Utwory z dysków"); rows = s.visible[1:]; self.assertEqual(sorted(core.text(r["name"]) for r in rows), ["01 ą.MP3", "02 b.flac"]); self.assertEqual(core.text(rows[0]["group"]), "Płyta")
            self.assertEqual(M.songs([base], lambda: True)[:0], []); self.assertFalse(M.is_audio({"url": "/media/usb/film.mkv"})); self.assertFalse(M.is_audio({"url": "http://example.com/a.mp3"}))
            m.core.read_url = lambda url, **k: "[]"; self.assertEqual(M.tracks(), [])
            m.core.read_url = offline; s.back(); s.shelf.moveToIndex(1); s.activate(); self.wait(s); self.assertEqual(self.names(s)[0], "Utwory z dysków")
        finally: m.core.read_url, s.disks = old, disks; s.close()
    def test_subtitle_files(self):
        S = P["video"].subscreen.subs; u = lambda s: s.encode("utf-8"); at = lambda s, x: s.at(x)
        srt = S.parse(S.decode(u("\ufeff1\r\n00:00:01,000 --> 00:00:02,500\r\n<i>Zażółć</i>\r\n{\\an8}gęślą\r\n\r\n2\r\n00:01:00,000 --> 00:01:01,000\r\n2024\r\n\r\n3\n00:01:02,000 --> 00:01:03,000\nA & B < C\n")))
        self.assertEqual([at(srt, x) for x in (999, 1000, 2499, 2500, 60500, 62000)], ["", "Zażółć\ngęślą", "Zażółć\ngęślą", "", "2024", "A & B < C"])
        for code in ("cp1250", "iso-8859-2", "utf-8", "utf-16"): self.assertEqual(S.decode("Zażółć gęślą jaźń ŚĄŹ".encode(code), "pl"), "Zażółć gęślą jaźń ŚĄŹ")
        self.assertEqual(S.decode("Привет".encode("cp1251"), "ru"), "Привет")
        mdvd = S.parse("{1}{1}25.000\n{25}{50}{y:i}Ala|ma kota\n{100}{}Koniec\n"); self.assertEqual((mdvd.frames, mdvd.fps, mdvd.fixed, len(mdvd.rows)), (True, 25.0, True, 2)); self.assertEqual([at(mdvd, x) for x in (900, 1000, 1999, 2000, 4100)], ["", "Ala\nma kota", "Ala\nma kota", "", "Koniec"])
        self.assertFalse(S.parse("{25}{50}a\n{60}{70}b\n").fixed)
        mpl = S.parse("[10][25]/Kursywa|druga\n[30][40]x\n"); self.assertEqual((at(mpl, 1000), at(mpl, 3000)), ("Kursywa\ndruga", "x"))
        tm = S.parse("00:00:01:Raz\n00:00:03:Dwa|trzy\n00:01:00:\n"); self.assertEqual([at(tm, x) for x in (1000, 2400, 2600, 3000, 30000)], ["Raz", "Raz", "", "Dwa\ntrzy", ""])
        ass = S.parse("[Script Info]\nTitle: x\n[Events]\nFormat: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text\nDialogue: 0,0:00:01.50,0:00:03.00,D,,0,0,0,,{\\b1}Tak, wiem\\Ndobrze\nDialogue: 0,0:00:01.50,0:00:03.00,D,,0,0,0,,{\\p1}m 0 0 l 1 1\n"); self.assertEqual((len(ass.rows), at(ass, 1500)), (1, "Tak, wiem\ndobrze"))
        self.assertEqual(at(S.parse("WEBVTT\n\n00:01.000 --> 00:02.000 line:0\nHej\n"), 1500), "Hej"); self.assertEqual(at(S.parse("[INFORMATION]\n\n00:00:01.00,00:00:02.00\nA[br]B\n"), 1500), "A\nB")
        self.assertEqual(S.parse("Opis filmu\nReżyseria: X").rows, [])
    def test_subtitles_in_player(self):
        d = os.path.join(TMP, "filmy"); os.path.isdir(d) or os.makedirs(os.path.join(d, "Napisy")); put = lambda n, t: open(core.native(os.path.join(d, n)), "wb").write(t.encode("cp1250"))
        srt = "1\n00:00:01,000 --> 00:00:09,000\n%s\n\n2\n00:00:20,000 --> 00:00:21,000\nx\n"; put("Żółty.txt", srt % "Żółć"); put("Żółty.mkv", ""); put("b.mkv", ""); put("Napisy/inny.sub", "{0}{100}Klatki\n{200}{300}y\n"); put("czytaj.txt", "Opis")
        m, s = self.make("video"); nav = s.session.nav; f = lambda n: d + "/" + n; s.settings["next_ep"] = True
        real = s.resolve; s.resolve = lambda row, done: done(fake.Ref(4097, 0, core.native(row["url"])))
        s.play_at([core.item(n, f(n)) for n in ("Żółty.mkv", "b.mkv")], 0, 0); p = self.player(s); r = p.paker_subs; line = lambda: core.text(r.window["line8"].text)
        self.assertEqual(r.path, f("Żółty.txt")); nav.at = 5; r.tick(); self.assertEqual((line(), core.text(r.window["line0"].text)), ("Żółć", "Żółć")); nav.at = 15; r.tick(); self.assertEqual(line(), "")
        self.assertIsNone(p.getCurrentServiceSubtitle().getCachedSubtitle()); self.assertEqual(p.getCurrentServiceSubtitle().getSubtitleList(), [])
        p.subtitleSelection(); names = [core.text(x[0]) for x in s.session.calls[-1][2]["list"]]; self.assertEqual(names, ["Wyłącz napisy", "Przesunięcie napisów: 0 s", "Wielkość liter: 2 / 4", "> Żółty.txt", "czytaj.txt", "Napisy/inny.sub"])
        self.pick(s, "Wielkość"); self.assertEqual(m.core.load_state(m.STATE)["settings"]["subs_size"], 2)
        shift = P["video"].subscreen.PakerShift(s.session, r, "Przesunięcie", "x"); [shift.turn(5000) for _ in range(2)]; self.assertEqual((line(), core.text(shift["value"].text)), ("Żółć", "Przesunięcie: +10,0 s")); shift.turn(-500); shift.turn(0); self.assertEqual((r.shift, line()), (0, ""))
        p.subtitleSelection(); self.pick(s, "czytaj"); self.assertEqual(r.path, f("Żółty.txt")); self.assertIn("nie ma napisów", core.text(s.session.opened[-1][1]))
        p.paker_text(); nav.rate = 25000; self.pick(s, "Napisy/inny"); nav.at = 3; r.tick(); self.assertEqual((line(), r.found.fps), ("Klatki", 25.0)); p.subtitleSelection(); self.pick(s, "Klatki na"); self.assertAlmostEqual(r.found.fps, 29.97)
        p.subtitleSelection(); self.pick(s, "Wyłącz"); self.assertIsNone(r.window); self.assertTrue(r.mute)
        nav.tracks = [(2, 0, 4, 0, "pl")]; p.subtitleSelection(); self.pick(s, "Napisy wbudowane"); self.assertTrue(p.system_menu); self.assertFalse(r.mute); self.assertIs(p.getCurrentServiceSubtitle(), nav)
        r.use(f("Żółty.txt")); p.doEofInternal(True); self.assertEqual((r.path, r.video, r.window, r.mute), ("", f("b.mkv"), None, False)); nav.tracks = None
        p.end(); s.settings["subs_auto"] = False; s.play_at([core.item("a", f("Żółty.mkv"))], 0, 0); p = self.player(s); self.assertEqual(p.paker_subs.path, ""); p.subtitleSelection(); self.pick(s, "Żółty.txt"); self.assertIsNotNone(p.paker_subs.window); r = p.paker_subs; p.end(); p.close() if r.window else None; self.assertIsNone(r.window)
        s.resolve = real; s.play_at([core.item("yt", "https://x.pl/a.mp4")], 0, 0); p = self.player(s); p.system_menu = False; p.subtitleSelection(); self.assertTrue(p.system_menu); p.end(); s.open_settings(); self.go(s, "Włączaj napisy same: Wyłączone"); self.assertIn("Włączaj napisy same: Włączone", self.names(s))
    def test_folder_with_polish_names(self):
        d = os.path.realpath(TMP); os.mkdir(core.native(d + "/Żółte filmy")); open(core.native(d + "/Święta.mkv"), "w").close(); open(core.native(d + "/Żółte filmy/Święto lasu.mp4"), "w").close()
        self.assertEqual(sorted(r["name"] for r in core.walk_media(d, "świę")), ["Święta.mkv", "Święto lasu.mp4"]); self.assertRaises(ValueError, core.media_entries, "/etc")
    def test_recorder(self):
        m = P["iptv"]; r = m.RECORDER; c = m.core; old = c.record_folder, c.free_mb; c.record_folder = lambda: TMP; c.free_mb = lambda f: 9999
        try:
            for path, reason in (("/live.ts", ""), ("/hls", "rec_hls"), ("/nic", "rec_fail")):
                self.assertTrue(r.start("Kanał: 1/2", BASE + path)); end = time.time() + 5
                while r.active and time.time() < end: time.sleep(.01)
                self.assertEqual(r.reason, reason, path)
                if not reason: self.assertEqual(os.path.getsize(core.native(r.path)), 20000); self.assertTrue(r.path.endswith("Kanał 1 2.ts"), r.path)
            c.free_mb = lambda f: 10; self.assertFalse(r.start("x", BASE)); c.record_folder = lambda: ""; self.assertFalse(r.start("x", BASE))
        finally: c.record_folder, c.free_mb = old
    def test_picture_size(self):
        from PakerRadio import tasks; import struct
        self.assertEqual(tasks.picture_size(b"\x89PNG\r\n\x1a\n" + b"\0\0\0\rIHDR" + struct.pack(str("!II"), 30, 40) + b"\0" * 8), (".png", 30, 40)); self.assertIsNone(tasks.picture_size(b"RIFFxxxxWEBP" * 4))
        self.assertEqual(tasks.picture_size(b"\xff\xd8\xff\xe0\0\x04ab\xff\xc0\0\x11\x08" + struct.pack(str("!HH"), 50, 60) + b"\0" * 9), (".jpg", 60, 50))
    def test_security(self):
        for u in ("http://127.0.0.1", "http://192.168.1.1", "http://0x7f.0.0.1", "http://10.0.0.1", "http://100.64.0.1", "file:///etc/passwd", "http://a@b.pl"): self.assertFalse(core.valid_url(u, public=True), u)
        try: core.read_url(BASE + "/nic?password=TAJNE"); self.fail()
        except IOError as e: self.assertEqual((core.error_text(e), "TAJNE" in repr(e) + str(e)), ("HTTP 404", False))
        conf = core.curl_config('https://x.pl/"\nurl = "file:///etc/passwd', {"A": "b\r\nC: d"}, 5); self.assertEqual(conf.count("\nurl = "), 1); self.assertNotIn("\nC:", conf)
        self.assertTrue(core.tls_context() is None or len(core.tls_context().get_ca_certs()) >= 25)
    def test_odd_state(self):
        for bad in (b"{", b"[]", b'{"favorites": 5, "resume": [], "songs": [1, ["a"]]}', b'{"favorites": [{"name": 1, "url": "file:///etc/passwd"}, null]}'):
            with open(os.path.join(TMP, "video.json"), "wb") as f: f.write(bad)
            m, s = self.make("video", True); self.assertEqual((s.favorites, s.songs), ([], [])); s.close()
    def test_live_sources(self):
        r = importlib.reload(R) if hasattr(importlib, "reload") else reload(R)   # bez udawanego katalogu
        try: rows = r.stations("PL")
        except IOError as e: self.skipTest("brak sieci: %s" % e)
        self.assertTrue(len(rows) > 100 and all(x["url"].startswith("http") for x in rows)); self.assertTrue(len(r.regions("PL")) > 10); self.assertTrue(len(r.countries()) > 100)

if __name__ == "__main__":
    try: unittest.main()
    finally: shutil.rmtree(TMP, ignore_errors=True)
