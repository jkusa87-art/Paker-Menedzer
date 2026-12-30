# -*- coding: utf-8 -*-
"""Radio, IPTV i Wideo z gotowych pakietow (dist/), na Pythonie 2.7 i 3. Czesc testow bezpieczenstwa pochodzi z pierwszej wersji tych wtyczek."""
from __future__ import print_function, unicode_literals
import importlib, os, shutil, sys, tarfile, tempfile, time, unittest
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import fake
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
core = P["radio"].core
A, B, C = [core.item(n, "http://example.com/%d" % i) for i, n in enumerate(("Łódź", "Żary", "Ćmielów"))]

class Media(unittest.TestCase):
    def make(self, app):
        m = P[app]; m.STATE = os.path.join(TMP, app + ".json")
        if app == "iptv":
            m.core.IPTV_PLAYLISTS = os.path.join(TMP, "etc", "enigma2", "pakeriptv", "playlists.txt")
            m.core.LEGACY_IPTV_PLAYLISTS = (os.path.join(TMP, "legacy-newer.txt"), os.path.join(TMP, "legacy-older.txt"))
            for old in m.core.LEGACY_IPTV_PLAYLISTS:
                if os.path.exists(old): os.unlink(old)
            if os.path.exists(m.core.IPTV_PLAYLISTS): os.unlink(m.core.IPTV_PLAYLISTS)
            if os.path.exists(m.core.xtream_path()): os.unlink(m.core.xtream_path())
        if os.path.exists(m.STATE): os.unlink(m.STATE)
        s = m.PakerMedia(fake.Session()); s.replace([A, B, C]); return m, s
    def test_languages_and_fit(self):
        from xml.etree import ElementTree as ET
        for app, m in P.items():
            for k, v in m.T.items(): self.assertEqual((k, len(v), len(set(core.text(x).count("%s") for x in v))), (k, 14, 1))
            self.assertEqual(sorted(m.NAMES), sorted(m.CODES))
            for w, h in ((640, 480), (720, 576), (1280, 720), (1920, 1080), (3840, 2160)):
                r = ET.fromstring(m.build_skin(w, h).encode("utf-8")); W, H = map(int, r.get("size").split(","))
                for e in r:
                    x, y = map(int, e.get("position").split(",")); a, b = map(int, e.get("size").split(","))
                    self.assertTrue(x + a <= W <= w and y + b <= H <= h, (w, e.attrib))
                    if e.get("pixmap"): self.assertTrue(os.path.exists(e.get("pixmap")))
            d = m.Plugins()[0]; self.assertTrue(isinstance(d.name, str) and isinstance(d.description, str))
    def test_radio_plays_and_tv_returns(self):
        m, s = self.make("radio"); s["actions"]["down"](); s.activate()
        self.assertEqual((s.session.nav.now.url, s.session.nav.now.kind), (core.native(B["url"]), 4097))
        s.close(); self.assertEqual(s.session.nav.now, "TVP1")
    def test_country(self):
        m = P["radio"]
        for code, want in (("pl_PL", "PL"), ("de_AT", "AT"), ("en_US", "US"), ("cs", "CZ"), ("fi", "GB")):
            fake.LANG[0] = str(code); self.assertEqual(m.country(), want)
        fake.LANG[0] = str("pl_PL")
    def test_iptv_zapping(self):
        m, s = self.make("iptv"); s.activate(); cb, a, k = s.session.calls[-1]
        p = a[0](s.session, *a[1:], **k); self.assertEqual(p.skinName, "MoviePlayer")
        p.up(); self.assertEqual(s.session.nav.now.url, core.native(B["url"])); p.down(); p.down()
        self.assertEqual(s.session.nav.now.url, core.native(C["url"])); self.assertEqual(p.cur_service.url, core.native(C["url"])); self.assertEqual(s.selected(), C)
        p.leavePlayer(); self.assertTrue(p.closed and not p.asked); self.assertEqual(s.session.nav.now, "TVP1")
    def test_video_player_never_offers_delete(self):
        m, s = self.make("video"); s.activate(); cb, a, k = s.session.calls[-1]; p = a[0](s.session, *a[1:], **k)
        p.up(); self.assertFalse(p.asked); p.doEofInternal(True); self.assertTrue(p.closed and not p.asked)
        self.assertEqual([core.service_type(x) for x in ("/media/hdd/a.ts", "/media/usb/a.mkv", "http://x.pl/a.ts")], [1, 4097, 4097])
    def test_playlist_from_stick(self):
        m, s = self.make("iptv"); f = os.path.join(TMP, "kanały.m3u")
        with open(core.native(f), "wb") as h: h.write('#EXTM3U\n#EXTINF:-1 group-title="Polska, info",Śląsk\nhttp://example.com/a\nhttp://example.com/b\n'.encode("utf-8"))
        old = m.core.playlists; m.core.playlists = lambda: [f]
        try: s.primary()
        finally: m.core.playlists = old
        cb, a, k = s.session.calls[-1]; self.assertEqual(len(k["list"]), 3); self.assertTrue(all(isinstance(r[0], str) for r in k["list"]))
        cb(k["list"][0]); end = time.time() + 5
        while s.busy and time.time() < end: s.poll(); time.sleep(.01)
        self.assertEqual([(r["name"], r["group"]) for r in s.visible], [("Śląsk", "Polska, info"), ("TV 2", "")])
        self.assertEqual([r["name"] for r in m.core.load_state(m.STATE)["catalog"]], ["Śląsk", "TV 2"]); self.assertEqual(os.stat(m.STATE).st_mode & 0o777, 0o600)
        s.primary(); cb, a, k = s.session.calls[-1]; cb(k["list"][-1]); self.assertEqual(s.session.calls[-1][1][0], "VirtualKeyBoard")
    def test_xtream_url(self):
        c = P["iptv"].core
        self.assertEqual(c.xtream_url("https://example.com:8443/", "a+b &", "p?#/"),
                         "https://example.com:8443/get.php?username=a%2Bb+%26&password=p%3F%23%2F&type=m3u_plus&output=ts")
        self.assertEqual(c.xtream_url("example.com", "u", "p").split("?")[0], "https://example.com/get.php")
        self.assertEqual(c.xtream_url("http://example.com:8080/portal/player_api.php", "u", "p").split("?")[0], "http://example.com:8080/portal/get.php")
        for server in ("", "https://", "http://", "ftp://example.com", "https://example.com?x=1", "https://u:p@example.com", "https://example.com#fragment", "https://example.com:99999"):
            self.assertRaises(ValueError, c.xtream_url, server, "u", "p")
        self.assertRaises(ValueError, c.xtream_url, "example.com", "", "p")
        self.assertRaises(ValueError, c.xtream_url, "example.com", "u", "p\n")
    def test_xtream_flow_and_persistence(self):
        m, s = self.make("iptv"); c = m.core; c.ensure_iptv_playlists()
        original = b"#EXTM3U\n#EXTINF:-1,Existing\nhttps://example.com/existing\n"
        with open(c.IPTV_PLAYLISTS, "wb") as f: f.write(original)
        seen = []; old = c.read_url
        try:
            c.read_url = lambda url: (seen.append(url) or "#EXTM3U\n#EXTINF:-1 group-title=\"News\",Listed\nhttps://example.com/channel.ts\n")
            s.primary(); cb, args, kw = s.session.calls[-1]; cb(next(row for row in kw["list"] if row[1] == "xtream:add"))
            self.assertEqual(s.session.calls[-1][2]["text"], "https://")
            s.session.calls[-1][0]("https://example.com:8443")
            s.session.calls[-1][0]("SECRET_USER")
            s.session.calls[-1][0]("SECRET_PASS")
            end = time.time() + 5
            while s.busy and time.time() < end: s.poll(); time.sleep(.01)
            self.assertEqual(len(seen), 1); self.assertEqual(s.visible[0]["name"], "Listed")
            self.assertEqual(c.xtream_sources(), seen)
            self.assertEqual(os.stat(c.xtream_path()).st_mode & 0o777, 0o600)
            with open(c.IPTV_PLAYLISTS, "rb") as f: self.assertEqual(f.read(), original)
            c.add_xtream_source(seen[0]); self.assertEqual(c.xtream_sources(), seen)
            s.primary(); choices = s.session.calls[-1][2]["list"]
            self.assertTrue(all("SECRET" not in label for label, value in choices))
            s.delete_xtream(); s.session.calls[-1][0](s.session.calls[-1][2]["list"][0]); self.assertEqual(c.xtream_sources(), [])
        finally: c.read_url = old
        s.close()
    def test_xtream_failed_or_cancelled_not_saved(self):
        m, s = self.make("iptv"); c = m.core
        s.add_xtream(); s.session.calls[-1][0](None); self.assertEqual(c.xtream_sources(), [])
        old = c.read_url
        try:
            c.read_url = lambda url: "invalid response"
            s.xtream_password("https://example.com", "u", "p")
            end = time.time() + 5
            while s.busy and time.time() < end: s.poll(); time.sleep(.01)
            self.assertEqual(c.xtream_sources(), []); self.assertEqual(s.catalog, [A, B, C])
        finally: c.read_url = old
        s.close()
    def test_iptv_config_created_and_preserved(self):
        m, s = self.make("iptv")
        path = m.core.IPTV_PLAYLISTS
        self.assertEqual(m.core.configured_playlists(), [])
        self.assertEqual(os.stat(path).st_mode & 0o777, 0o600)
        content = b"# comment\r\nhttps://example.com/get.php?username=PRIVATE&password=SECRET\r\nhttps://example.com/other.m3u\nhttps://example.com/other.m3u\n"
        with open(path, "wb") as f: f.write(content)
        m.core.ensure_iptv_playlists()
        with open(path, "rb") as f: self.assertEqual(f.read(), content)
        self.assertEqual(len(m.core.configured_playlists()), 2)
        s.primary()
        choices = s.session.calls[-1][2]["list"]
        self.assertEqual(len([v for label, v in choices if v.startswith("https://example.com")]), 2)
        self.assertTrue(all("PRIVATE" not in label and "SECRET" not in label for label, value in choices))
        s.close()
    def test_iptv_config_migration(self):
        m, s = self.make("iptv")
        path, old = m.core.IPTV_PLAYLISTS, m.core.LEGACY_IPTV_PLAYLISTS[1]
        data = b"https://example.com/previous.m3u\n"
        with open(old, "wb") as f: f.write(data)
        self.assertEqual(m.core.configured_playlists(), ["https://example.com/previous.m3u"])
        with open(path, "rb") as f: self.assertEqual(f.read(), data)
        self.assertEqual(os.stat(path).st_mode & 0o777, 0o600)
        with open(path, "wb") as f: f.write(b"https://example.com/new.m3u\n")
        m.core.ensure_iptv_playlists()
        self.assertEqual(m.core.configured_playlists(), ["https://example.com/new.m3u"])
        with open(old, "rb") as f: self.assertEqual(f.read(), data)
        # 0.2.2 is preferred if both historical paths exist.
        os.unlink(path)
        with open(m.core.LEGACY_IPTV_PLAYLISTS[0], "wb") as f: f.write(b"https://example.com/latest.m3u\n")
        self.assertEqual(m.core.configured_playlists(), ["https://example.com/latest.m3u"])
        s.close()
    def test_iptv_config_created_on_plugin_scan(self):
        m, s = self.make("iptv")
        path = m.core.IPTV_PLAYLISTS
        self.assertFalse(os.path.exists(path))
        m.Plugins()
        self.assertTrue(os.path.isfile(path))
        with open(path, "wb") as f: f.write(b"https://example.com/keep.m3u\n")
        m.Plugins()
        self.assertEqual(m.core.configured_playlists(), ["https://example.com/keep.m3u"])
        s.close()
    def test_iptv_config_import_and_refresh(self):
        m, s = self.make("iptv")
        s.favorite()
        m.core.ensure_iptv_playlists()
        with open(m.core.IPTV_PLAYLISTS, "wb") as f:
            f.write('#EXTM3U\n#EXTINF:-1,Łódź\nhttp://example.com/one\n'.encode("utf-8-sig"))
        s.initialize()
        end = time.time() + 5
        while s.busy and time.time() < end: s.poll(); time.sleep(.01)
        self.assertEqual([r["name"] for r in s.visible], ["Łódź"])
        self.assertEqual(s.favorites, [A])
        with open(m.core.IPTV_PLAYLISTS, "wb") as f: f.write(b"https://example.com/new.m3u\n")
        old = m.core.read_url
        try:
            m.core.read_url = lambda url: "#EXTM3U\n#EXTINF:-1,New\nhttp://example.com/new"
            s.primary()
            cb, args, kw = s.session.calls[-1]
            cb(kw["list"][0])
            end = time.time() + 5
            while s.busy and time.time() < end: s.poll(); time.sleep(.01)
            self.assertEqual([r["name"] for r in s.visible], ["New"])
        finally:
            m.core.read_url = old
        s.close()
    def test_invalid_iptv_config(self):
        m, s = self.make("iptv")
        m.core.ensure_iptv_playlists()
        with open(m.core.IPTV_PLAYLISTS, "wb") as f: f.write(b"file:///etc/passwd\n")
        self.assertRaises(ValueError, m.core.configured_playlists)
        s.initialize()
        self.assertEqual(s.catalog, [A, B, C])
        s.close()
    def test_favorites_and_options(self):
        for app in P:
            m, s = self.make(app); s.favorite(); s.toggle_favorites(); self.assertEqual(s.visible, [A]); s.options()
            self.assertTrue(all(isinstance(r[0], str) for r in s.session.calls[-1][2]["list"])); s.option_selected(("", "favorite")); self.assertEqual(s.visible, []); s.close()
    def test_folder_with_polish_names(self):
        d = os.path.realpath(TMP); os.mkdir(core.native(d + "/Żółte filmy")); open(core.native(d + "/Święta.mkv"), "w").close()
        real = core.os.path.realpath; core.os.path.realpath = lambda p: core.native("/media" + core.text(real(p))[len(d):]) if core.text(real(p)).startswith(d) else core.native("/media") if core.text(p) == "/media" else real(p)
        ls, isd, isf = os.listdir, os.path.isdir, os.path.isfile; back = lambda p: core.native(d + core.text(p)[6:]) if core.text(p).startswith("/media") else p
        os.listdir, os.path.isdir, os.path.isfile = (lambda p: ls(back(p))), (lambda p: isd(back(p))), (lambda p: isf(back(p)))
        try:
            rows = core.media_entries("/media"); names = [(r["name"], bool(r.get("directory"))) for r in rows]
            m, s = self.make("video"); s.play([r for r in rows if r["name"] == "Święta.mkv"][0]); self.assertEqual(s.session.calls[-1][1][1].url, core.native("/media/Święta.mkv"))
        finally: os.listdir, os.path.isdir, os.path.isfile = ls, isd, isf; core.os.path.realpath = real
        self.assertTrue(("Żółte filmy", True) in names and ("Święta.mkv", False) in names, names)
    def test_security(self):
        for u in ("http://127.0.0.1", "http://192.168.1.1", "http://0x7f.0.0.1", "http://10.0.0.1", "http://100.64.0.1", "file:///etc/passwd", "http://a@b.pl"): self.assertFalse(core.valid_url(u, public=True), u)
        ssl, core.ssl = core.ssl, None
        try: self.assertRaises(ValueError, core.read_url, "https://example.com/")
        finally: core.ssl = ssl
        self.assertRaises(ValueError, core.media_entries, "/etc")
    def test_live_catalog(self):
        try: rows = core.radio_catalog("", "PL")
        except IOError as e: self.skipTest("brak sieci: %s" % e)
        print("stacje z PL:", len(rows)); self.assertTrue(len(rows) > 20)

if __name__ == "__main__":
    try: unittest.main()
    finally: shutil.rmtree(TMP, ignore_errors=True)
