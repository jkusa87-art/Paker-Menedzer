# -*- coding: utf-8 -*-
from __future__ import print_function
import json, os, shutil, sys, tarfile, tempfile, time, unittest
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import fake
TMP = tempfile.mkdtemp()
def unpack(ipk, dest):
    with open(ipk, "rb") as f: d = f.read()
    assert d[:8] == b"!<arch>\n"; i = 8
    while i < len(d):
        name, size = d[i:i+16].decode().strip(), int(d[i+48:i+58]); body = d[i+60:i+60+size]; i += 60 + size + size % 2
        if name == "data.tar.gz":
            p = os.path.join(TMP, "d.tgz")
            with open(p, "wb") as f: f.write(body)
            t = tarfile.open(p); t.extractall(dest); t.close()
DIST = os.path.join(fake.ROOT, "dist"); R = os.path.join(TMP, "r")
for n in os.listdir(DIST):
    if n.endswith(".ipk"): unpack(os.path.join(DIST, n), R)
EXT = os.path.join(R, "usr/lib/enigma2/python/Plugins/Extensions")
sys.path.insert(0, EXT)
from PakerManager import core, plugin as mp
def dist(req, timeout=0):   # zamiast internetu: pliki z dist/
    url = req.get_full_url()
    assert url.startswith("https://pakersoft.com/enigma2/"), url
    return open(os.path.join(DIST, url.split("/")[-1].split("?")[0]), "rb")
core.urlopen = dist
from PakerIPScanner import net, oui, plugin as ip
from PakerWiFiScanner import plugin as wp, wifi
VER = json.load(open(os.path.join(fake.ROOT, "ipscanner", "meta.json")))["version"]
IPPKG = "enigma2-plugin-extensions-paker-ipscanner"
def pump(cond, s=15):
    end = time.time() + s
    while time.time() < end:
        fake.tick()
        if cond(): return
        time.sleep(0.02)
    raise AssertionError("timeout")
def status(**v):
    with open(os.path.join(TMP, "status"), "w") as f:
        for p, x in v.items(): f.write("Package: %s\nVersion: %s\nStatus: install user installed\nArchitecture: all\n\n" % (p.replace("_", "-"), x))

class Core(unittest.TestCase):
    def test_versions(self):
        k = core.version_key
        self.assertTrue(k("1.10.0") > k("1.9.7")); self.assertEqual(k("1.9.7-r0"), k("1.9.7"))
    def test_reject_injection(self):
        good = core.bundled()[0]; self.assertTrue(core.check(good))
        for key, bad in (("package", "enigma2-plugin-x; reboot"), ("package", "enigma2-plugin-x\n"), ("url", "http://x/a.ipk"), ("url", "../../a.ipk"), ("sha256", ""), ("id", "../x"), ("size", 0), ("folder", "../a")):
            a = dict(good); a[key] = bad; self.assertFalse(core.check(a), key)
    def test_status_file(self):
        p = os.path.join(TMP, "s2")
        with open(p, "w") as f: f.write("Package: a\nVersion: 1.0\nStatus: install ok installed\n\nPackage: b\nVersion: 2\nStatus: deinstall ok config-files\n\nPackage: c\nVersion: 3\nStatus: unknown ok not-installed\n")
        self.assertEqual(core.installed([p]), {"a": "1.0"})
    def test_damaged(self):
        a = dict([x for x in core.bundled() if x["id"] == "ip-scanner"][0]); a["sha256"] = "0" * 64
        self.assertRaises(core.BadPackage, core.download, a, None, TMP)
        self.assertEqual([x for x in os.listdir(TMP) if x.endswith(".ipk")], [])
    def test_online_merge(self):
        with open(os.path.join(core.BUNDLE, "catalog.json"), "rb") as f: raw = f.read()
        d = json.loads(raw.decode("utf-8"))
        for a in d["apps"]:
            if a["id"] == "ip-scanner": a["version"] = "9.0.0"
        old = core.fetch; core.fetch = lambda *a: json.dumps(d).encode("utf-8")
        try: apps, on = core.load_catalog()
        finally: core.fetch = old
        self.assertTrue(on); self.assertEqual([a["version"] for a in apps if a["id"] == "ip-scanner"], ["9.0.0"])

class Manager(unittest.TestCase):
    def setUp(self):
        status(); core.OPKG_STATUS = (os.path.join(TMP, "status"),); core.DPKG_STATUS = (); core.OPKG = "/bin/sh"
        core.installed.__defaults__ = (core.OPKG_STATUS,)
        self.fetch = core.fetch
        def nofetch(*a): raise IOError("offline")
        core.fetch = nofetch
        fake.Container.log = []; self.s = fake.Session(); self.m = mp.PakerManager(self.s)
        for c in self.m.onLayoutFinish: c()
        pump(lambda: self.m.apps); self.pick("ip-scanner")
    def tearDown(self): core.fetch = self.fetch
    def pick(self, i): self.m.board.setIndex([a["id"] for a in self.m.board.list].index(i))
    def test_install_open_remove(self):
        m = self.m
        self.assertEqual(m["green"].text, "Zainstaluj"); self.assertIn("Brak połączenia", m["state"].text)
        def ok(cmd):
            self.assertTrue(os.path.exists(cmd.split()[-1])); status(**{IPPKG.replace("-", "_"): VER}); return 0, "ok"
        fake.Container.run = staticmethod(ok); m.open_app(); pump(lambda: not m.busy)
        self.assertEqual(fake.Container.log, ["opkg install --force-reinstall /tmp/%s.ipk" % IPPKG])
        self.assertFalse(os.path.exists("/tmp/%s.ipk" % IPPKG)); self.assertEqual(m["red"].text, "Usuń"); self.assertEqual(self.s.opened, [])
        calls = []; p = lambda session: calls.append(1)
        class P(object):
            path = "/x/Extensions/PakerIPScanner"
            def __call__(self, session): calls.append(session)
        fake.Plugins.items = [P()]; m.open_app(); self.assertEqual(calls, [self.s])
        def rm(cmd): status(); return 0, ""
        fake.Container.run = staticmethod(rm); self.s.answer = True; m.ask_remove()
        self.assertEqual(fake.Container.log[-1], "opkg remove " + IPPKG); self.assertEqual(m["red"].text, "")
    def test_failure_with_zero_exit(self):
        fake.Container.run = staticmethod(lambda c: (0, "zażółć błąd"))
        self.m.install(); pump(lambda: not self.m.busy)
        self.assertIn("zażółć", self.s.opened[-1][1]); self.assertEqual(self.m["green"].text, "Zainstaluj")
    def test_update_asks_restart(self):
        status(**{IPPKG.replace("-", "_"): "0.0.9"}); self.m.fill(); self.assertEqual(self.m["green"].text, "Aktualizuj")
        def ok(cmd): status(**{IPPKG.replace("-", "_"): VER}); return 0, ""
        fake.Container.run = staticmethod(ok); self.s.answer = True; self.m.install(); pump(lambda: not self.m.busy)
        self.assertEqual(self.s.opened[-1], ("TryQuitMainloop", 3))
    def test_tabs_and_tiles(self):
        m = self.m; ids = lambda: [a["id"] for a in m.board.list]; self.assertEqual([m["t%s%d" % ("a" if i == 0 else "t", i)].text for i in range(4)], ["Wszystkie", "Sieć i internet", "Multimedia", "Zainstalowane"])
        self.assertEqual(sorted(ids()), ["ip-scanner", "iptv", "radio", "remote", "video", "wifi-scanner"]); m.board.setIndex(0); self.assertIn("app-", m["b0"].instance.pixmap); self.assertTrue(m["b0"].instance.pixmap.endswith("-on-fhd.png"), m["b0"].instance.pixmap)
        m.board.up(); self.assertTrue(m.tabs.focus); self.assertFalse("-on-" in m["b0"].instance.pixmap); m.board.right(); self.assertEqual(sorted(ids()), ["ip-scanner", "remote", "wifi-scanner"]); m.board.right(); self.assertEqual(sorted(ids()), ["iptv", "radio", "video"])
        m.board.right(); self.assertEqual((ids(), m["name"].text, m["green"].text), ([], "", "")); m.enter(); self.assertTrue(m.tabs.focus); m.install(); m.ask_remove(); m.board.right(); m.board.left(); m.enter(); self.assertFalse(m.tabs.focus)
        m.board.setIndex(1); m.board.down(); self.assertEqual(m.board.index, 2); m.tabs.index = 0; status(**{IPPKG.replace("-", "_"): "0.0.9"}); m.fill(); self.pick("ip-scanner")
        i = m.board.index; self.assertEqual((m["dob%d" % i].shown, m["doa%d" % i].text, m["statec%d" % i].shown), (False, "Aktualizuj", True)); calls = []; m.install = lambda: calls.append(1); m.enter(); self.assertEqual(calls, [1])
    def test_old_catalog_without_groups(self):
        m = self.m; m.apps = [dict((k, v) for k, v in a.items() if k not in ("section", "group", "hue")) for a in m.apps]; m.fill(); self.assertEqual(len(m.tabs.names), 2); self.assertEqual(len(m.board.list), 6)
    def test_update_all(self):
        m = self.m; self.assertEqual(m["yellow"].text, "Prześlij uwagi"); m.yellow(); self.assertIn("feedback", self.s.opened[-1][1])
        by = dict((a["id"], a) for a in m.apps); ids = ["ip-scanner", "wifi-scanner", "video"]; have = dict((by[i]["package"], "0.0.1") for i in ids); put = lambda: status(**dict((k.replace("-", "_"), v) for k, v in have.items()))
        def shell(cmd):
            pkg = [i for i in ids if by[i]["package"] in cmd][0]
            if pkg == "video": return 1, "brak miejsca"
            have[by[pkg]["package"]] = by[pkg]["version"]; put(); return 0, ""
        old = fake.Container.run; fake.Container.run = staticmethod(shell); quits = lambda: len([o for o in self.s.opened if o[0] == "TryQuitMainloop"])
        try:
            put(); m.fill(); self.assertEqual(m["yellow"].text, "Aktualizuj wszystko (3)"); self.s.answer = True; n = len(self.s.opened); m.yellow(); self.assertIn("1/3", m["state"].text); m.yellow()
            pump(lambda: not m.busy and m.batch is None); self.assertEqual(len([c for c in fake.Container.log if "install" in c]), 3)
            asked = self.s.opened[n]; self.assertIn("brak miejsca", asked[1]); self.assertIn("2/3", m["state"].text); self.assertEqual((len(self.s.opened) - n, quits()), (2, 1)); self.assertEqual(m["yellow"].text, "Aktualizuj wszystko (1)")
            m.yellow(); pump(lambda: not m.busy); self.assertIn("brak miejsca", self.s.opened[-1][1]); self.assertEqual(quits(), 1); self.assertFalse(m.closed if hasattr(m, "closed") else False)
        finally: fake.Container.run = old
        m.apps = [dict(a) for a in m.apps]; man = dict(by["ip-scanner"], id="manager", package="x"); m.apps.insert(0, man); m.have = {"x": "0.0.1", by["ip-scanner"]["package"]: "0.0.1"}; self.assertEqual([a["id"] for a in m.waiting()], ["ip-scanner", "manager"])
    def test_no_exit_while_busy(self):
        self.m.busy = True; self.m.shell = type("S", (), {"done": 1})(); self.m.since = time.time(); self.m.leave(); self.assertFalse(self.m.closed); self.m.since -= 200; self.m.leave(); self.assertTrue(self.m.closed)
    def test_languages(self):
        for t in (mp.T, ip.T, wp.T):
            for k, v in t.items(): self.assertEqual((k, len(v), len(set(x.count("%") for x in v))), (k, 14, 1))
        self.assertEqual((len(mp.NAME), len(ip.NAME)), (14, 14))
    def test_remarks(self):
        self.m.remarks(); self.assertIn("pakersoft@gmail.com", self.s.opened[-1][1])
    def test_english(self):
        fake.LANG[0] = "sv_SE"
        try: self.assertEqual(mp._("install"), "Install")
        finally: fake.LANG[0] = "pl_PL"

class Update(unittest.TestCase):
    """Pytanie o nowa wersje po otwarciu programu, dla kazdej wtyczki."""
    def setUp(self):
        import importlib
        self.status = os.path.join(TMP, "status"); fake.Container.log = []; self.apps = []
        with open(os.path.join(DIST, "..", "manager", "meta.json")) as f: self.manager = json.load(f)["package"]
        with open(os.path.join(EXT, "PakerManager", "packages", "catalog.json"), "rb") as f: self.catalog = json.loads(f.read().decode("utf-8"))
        for folder, cls, i in (("PakerRadio", "PakerMedia", "radio"), ("PakerIPTV", "PakerMedia", "iptv"), ("PakerVideo", "PakerMedia", "video"), ("PakerIPScanner", "PakerIPScanner", "ip-scanner"), ("PakerWiFiScanner", "PakerWiFiScanner", "wifi-scanner")):
            m = importlib.import_module(folder + ".plugin"); u = importlib.import_module(folder + ".update"); p = u.packages
            p.installed.__defaults__ = ((self.status,),); p.OPKG = "/bin/sh"; p.urlopen = dist; u.SKIPPED = os.path.join(TMP, "skip.json")
            p.fetch = lambda *a: json.dumps(self.catalog).encode("utf-8")
            a = [a for a in self.catalog["apps"] if a["id"] == i][0]; self.apps.append((m, cls, u, a))
        if os.path.exists(u.SKIPPED): os.unlink(u.SKIPPED)
    def open(self, m, cls, u, have, a, choice=None, busy=False):
        status(**{a["package"].replace("-", "_"): have}); s = fake.Session(); s.choice = choice; s.answer = choice == "update" or getattr(s, "answer", None)
        class Empty(fake.Screen):
            pass
        x = Empty(s); x.execing = not busy; x.up = u.Updater(x, a["package"]); pump(lambda: x.up.task.finished); [fake.tick() for _i in range(4)]; return s, x
    def test_update(self):
        for m, cls, u, a in self.apps:
            def ok(cmd): self.assertTrue(os.path.exists(cmd.split()[-1])); status(**{a["package"].replace("-", "_"): str(a["version"])}); return 0, ""
            fake.Container.run = staticmethod(ok); s, x = self.open(m, cls, u, "0.0.1", a, "update"); s.answer = True
            t = s.opened[0][1]; self.assertTrue("Znaleziono nową wersję" in t and "Dostępna jest wersja %s, a masz 0.0.1." % str(a["version"]) in t, t); self.assertEqual([str(l[0]) for l in s.calls[0][2]["list"]], ["Aktualizuj", "Pomiń"])
            pump(lambda: s.box.closed); self.assertEqual(fake.Container.log[-1], "opkg install --force-reinstall /tmp/%s.ipk" % a["package"]); self.assertEqual(s.opened[-1], ("TryQuitMainloop", 3)); x.close()
    def test_skip_only_this_version(self):
        m, cls, u, a = self.apps[1]
        self.assertEqual(len(self.open(m, cls, u, "0.0.1", a, "skip")[0].opened), 1); self.assertEqual(self.open(m, cls, u, "0.0.1", a)[0].opened, [])
        a["version"] = "99.0"; self.assertEqual(len(self.open(m, cls, u, "0.0.1", a)[0].opened), 1); self.assertEqual(len(self.open(m, cls, u, "0.0.1", a)[0].opened), 1)   # EXIT: pyta znowu
    def test_quiet(self):
        m, cls, u, a = self.apps[0]; self.assertEqual(self.open(m, cls, u, str(a["version"]), a)[0].opened, [])
        s, x = self.open(m, cls, u, "0.0.1", a, None, True); self.assertEqual(s.opened, []); x.execing = True; fake.tick(); self.assertEqual(len(s.opened), 1)   # dopiero po filmie
        def no(*k): raise IOError("offline")
        u.packages.fetch = no; self.assertEqual(self.open(m, cls, u, "0.0.1", a)[0].opened, [])
        u.packages.fetch = lambda *k: b"<html>"; self.assertEqual(self.open(m, cls, u, "0.0.1", a)[0].opened, [])
    def test_failure(self):
        m, cls, u, a = self.apps[2]; fake.Container.run = staticmethod(lambda c: (0, "brak miejsca")); s, x = self.open(m, cls, u, "0.0.1", a, "update"); pump(lambda: s.box.closed); self.assertIn("brak miejsca", s.opened[-1][1])
        a["sha256"] = "0" * 64; n = len(fake.Container.log); s, x = self.open(m, cls, u, "0.0.1", a, "update"); pump(lambda: s.box.closed); self.assertIn("uszkodzony", s.opened[-1][1]); self.assertEqual(len(fake.Container.log), n)
    def test_real_screens_check(self):
        for m, cls, u, a in self.apps:
            status(**{a["package"].replace("-", "_"): "0.0.1"}); m.STATE = os.path.join(TMP, "x.json"); s = fake.Session(); x = getattr(m, cls)(s)
            if hasattr(m, "core"): x.home = lambda: []; m.core.IPTV_PLAYLISTS = os.path.join(TMP, "p", "l.txt"); m.radio.api = lambda *k, **q: []
            elif hasattr(m, "net"): m.net.scan = lambda t: True; m.KNOWN = os.path.join(TMP, "k.json")
            else: self.addCleanup(setattr, m.wifi, "cards", m.wifi.cards); m.wifi.cards = lambda *k: []
            for c in x.onLayoutFinish: c()
            pump(lambda: s.opened); self.assertIn("a masz 0.0.1", s.opened[0][1]); x.close()
    def test_manager_itself(self):
        d = dict(self.catalog); mine = dict(d["apps"][0], id="manager", package=self.manager, version="99.0"); d["apps"] = [mine] + d["apps"]; old = core.fetch, core.installed.__defaults__
        core.fetch = lambda *a: json.dumps(d).encode("utf-8"); core.installed.__defaults__ = ((self.status,),); mp.update.SKIPPED = os.path.join(TMP, "skip.json"); status(**{self.manager.replace("-", "_"): "0.0.1"})
        try:
            s = fake.Session(); x = mp.PakerManager(s); x.load(); pump(lambda: x.apps); self.assertIn("Dostępna jest wersja 99.0", s.opened[0][1]); x.load(); pump(lambda: x.task.finished); [fake.tick() for _i in range(3)]; self.assertEqual(len(s.opened), 1)
        finally: core.fetch, core.installed.__defaults__ = old

IWLIST = u"""wlan0     Scan completed :
          Cell 01 - Address: 50:C7:BF:00:00:01
                    ESSID:"S\\xC4\\x85siad"
                    Mode:Managed  Frequency:2.437 GHz (Channel 6)
                    Quality=52/70  Signal level=-58 dBm  Noise level=-95 dBm
                    Encryption key:on
                    IE: IEEE 802.11i/WPA2 Version 1
          Cell 02 - Address: 50:C7:BF:00:00:02
                    ESSID:""
                    Frequency:5.18 GHz (Channel 36)
                    Quality=60/100  Signal level=60/100
                    Encryption key:off
          Cell 03 - Address: 50:C7:BF:00:00:03
                    ESSID:"stary"
                    Channel:11
                    Quality:3  Signal level:0  Noise level:0
                    Encryption key:on

=PAKER=
wlan0     IEEE 802.11bgn  ESSID:"x"
          Mode:Managed  Frequency:2.437 GHz  Access Point: 50:C7:BF:00:00:01
"""
IW = u"""BSS f4:f2:6d:00:00:09(on wlan0) -- associated
\tfreq: 5180
\tcapability: ESS Privacy SpectrumMgmt (0x0111)
\tsignal: -61.00 dBm
\tSSID: Dom 5G
\tRSN:\t * Version: 1
\t\t * Authentication suites: PSK SAE
\tHT operation:
\t\t * secondary channel offset: above
\tVHT operation:
\t\t * channel width: 1 (80 MHz)
\t\t * center freq segment 1: 42
\t\t * center freq segment 2: 0
\tWMM:\t * Parameter version 1
BSS f4:f2:6d:00:00:0a(on wlan0)
\tfreq: 2412.0
\tcapability: ESS (0x0401)
\tsignal: -80.00 dBm
\tSSID: Gosc
"""

class WiFi(unittest.TestCase):
    def test_iwlist(self):
        nets, good = wifi.parse(IWLIST); self.assertTrue(good); a, b, c = nets
        self.assertEqual((a["ssid"], a["channel"], a["dbm"], a["security"], a["connected"]), (u"S\u0105siad", 6, -58, "WPA2", True)); self.assertEqual((b["ssid"], b["channel"], b["band"], b["dbm"], b["level"], b["security"]), ("", 36, "5 GHz", -70, 0, ""))
        self.assertEqual((c["channel"], c["security"], c["level"]), (11, "WEP", 0)); self.assertEqual(wifi.parse(IWLIST.encode("utf-8"))[0][0]["bssid"], "50:C7:BF:00:00:01")
    def test_iw(self):
        nets, good = wifi.parse(IW + "\n=PAKER=\nConnected to f4:f2:6d:00:00:09 (on wlan0)\n"); a, b = nets
        self.assertEqual((a["ssid"], a["security"], a["level"], a["width"], a["center"], a["standard"], a["connected"]), ("Dom 5G", "WPA2/WPA3", 3, 80, 5210, "Wi-Fi 5", True)); self.assertEqual((b["security"], b["level"], b["channel"]), ("", 0, 1))
        self.assertEqual([r[0] for r in wifi.loads(nets, "5 GHz") if r[2]], [36, 40, 44, 48]); self.assertEqual(wifi.best(nets, "2.4 GHz")[0], 6); self.assertIsNone(wifi.best(nets, "6 GHz"))
    def test_nothing(self):
        self.assertEqual(wifi.parse("wlan0  Interface doesn't support scanning.\n=PAKER=\n"), ([], False)); self.assertEqual(wifi.parse("wlan0  No scan results\n=PAKER=\n"), ([], True)); self.assertEqual([wifi.channel_of(f) for f in (2412, 2484, 5180, 5955, 900)], [1, 14, 36, 1, 0])
        d = os.path.join(TMP, "net"); os.makedirs(os.path.join(d, "wlan1", "phy80211")); os.makedirs(os.path.join(d, "eth0")); os.makedirs(os.path.join(d, "x;reboot", "wireless")); self.assertEqual(wifi.cards(d), ["wlan1"])
    def test_screen(self):
        old = wifi.cards, fake.Container.run; wp.Updater = lambda *a: None
        try:
            wifi.cards = lambda *a: []; s = wp.PakerWiFiScanner(fake.Session()); [f() for f in s.onLayoutFinish]; self.assertIn("nie ma karty", s["message"].text); self.assertTrue(s["message"].shown); s.toggle_finder(); s.export(); s.choose(); self.assertEqual(s.finder, "")
            wifi.cards = lambda *a: ["wlan0"]; fake.Container.run = staticmethod(lambda c: (0, IWLIST)); s.start(); self.assertIn("iwlist wlan0 scan", fake.Container.log[-1]); self.assertEqual(len(s.board.list), 3); self.assertFalse(s["message"].shown)
            self.assertEqual((s["nameb0"].text, s["nameb0"].shown, s["namea1"].text, s["securitya1"].text, s["channela2"].text), ("Sąsiad", True, "(ukryta)", "Otwarta", "11")); self.assertIn("ok. ", s["detail"].text)
            s.board.setIndex(1); s.start(); self.assertEqual(s.board.index, 1); s.choose(); self.assertEqual((s.finder, s["fdb"].text, s["fdb"].shown, s["h_name"].shown), ("50:C7:BF:00:00:02", "-70", True, False)); s.back(); self.assertFalse(s["fdb"].shown); self.assertFalse(s.closed)
            s.board.setIndex(0); s.board.up(); s.board.right(); self.assertEqual((s["rn0"].shown, s["vc0"].text, s["yellow"].text, s["rowb"].shown if "rowb" in s else False), (True, "1", "5 GHz", False)); s.toggle_finder(); self.assertEqual(s["vc0"].text, "36"); s.board.left(); self.assertFalse(s["rn0"].shown); self.assertEqual(len(s.board.list), 3)
            s.export(); path = s["state"].text.split()[-1]
            with open(path, "rb") as f: t = f.read().decode("utf-8-sig")
            os.unlink(path); self.assertIn(u'"S\u0105siad";"50:C7:BF:00:00:01";"-58";', t); s.close(); s.scanned(0, ""); s.start()
        finally: wifi.cards, fake.Container.run = old

class Names(unittest.TestCase):
    def test_nothing_hides_enigma_screen(self):
        """Ekran Enigmy to slownik: metoda get albo show w naszej klasie psuje klawisze lub pokazywanie okna."""
        import importlib
        for folder in sorted(os.listdir(EXT)):
            for part in ("plugin", "update"):
                m = importlib.import_module("%s.%s" % (folder, part))
                for c in list(vars(m).values()):
                    if isinstance(c, type) and issubclass(c, fake.Screen) and c.__module__ == m.__name__:
                        self.assertEqual(sorted(set(vars(c)) & fake.RESERVED - set(["close"])), [], "%s.%s" % (folder, c.__name__))
    def test_download_can_be_left(self):
        import threading
        stop = threading.Event(); old = core.download; core.download = lambda a, t: stop.wait(5)
        s = fake.Session(); m = mp.PakerManager(s)
        try:
            for c in m.onLayoutFinish: c()
            pump(lambda: m.apps); m.board.setIndex(1); m.install(); self.assertTrue(m.busy); m.leave(); self.assertTrue(m.closed)
        finally: stop.set(); core.download = old

class About(unittest.TestCase):
    def test_line_for_reports(self):
        import io
        try: import builtins as b
        except ImportError: import __builtin__ as b
        files = {"/proc/stb/info/boxtype": "h9s\n", "/etc/image-version": "creator=OpenPLi\nversion=9.2\n"}; real = b.open
        def fake_open(path, *a, **k):
            if path in files: return io.StringIO(files[path] if str is not bytes else files[path].decode("ascii"))
            raise IOError(path)
        b.open = fake_open
        try: line = core.about_box({"enigma2-plugin-extensions-paker-manager": "0.2.4", "enigma2-plugin-extensions-pakeriptv": "0.4.4", "inny": "1"}); 
        finally: b.open = real
        self.assertEqual(line, "h9s, OpenPLi 9.2, Python %d.%d, manager 0.2.4, iptv 0.4.4" % sys.version_info[:2]); self.assertIn("Python", core.about_box({}))
        from PakerManager.banner_data import ADS
        self.assertEqual(ADS[0]["title"]["pl"], "Paker")

class Net(unittest.TestCase):
    def test_vendor(self):
        self.assertEqual((oui.vendor("50:C7:BF:00:00:01"), oui.vendor("9A:2F:44:1E:C0:6B"), oui.vendor(""), oui.private("9A:2F:44:1E:C0:6B")), ("TP-LINK", "", "", True)); self.assertEqual(oui.vendor("00:00:00:11:22:33"), "XEROX")
    def test_ports_and_ping(self):
        import socket
        a = socket.socket(); a.bind(("127.0.0.1", 0)); a.listen(1); old = net.PORTS; net.PORTS = ((a.getsockname()[1], "x"), (1, "y"))
        try: self.assertEqual(net.open_ports("127.0.0.1"), [(a.getsockname()[1], "x")])
        finally: net.PORTS = old; a.close()
        self.assertIn(type(net.ping("127.0.0.1")), (int, type(None))); self.assertEqual(net.checksum(b"\x08\x00\x00\x00"), 0xf7ff)
    def test_kinds(self):
        s = ip.PakerIPScanner(fake.Session()); s.me = ("eth0", "10.0.0.5", "255.255.255.0", "x")
        self.assertEqual([s.kind(*a) for a in (("10.0.0.5", "", "", []), ("10.0.0.1", "", "", [80]), ("10.0.0.7", "", "", [9100]), ("10.0.0.8", "homeassistant", "", []), ("10.0.0.9", "x", "", []))], ["tv", "router", "printer", "iot", ""])
    def test_hosts(self):
        self.assertEqual(len(net.hosts("192.168.1.20", "255.255.255.0")), 254)
        h = net.hosts("10.0.5.9", "255.255.0.0"); self.assertEqual((h[0], h[-1]), ("10.0.5.1", "10.0.5.254"))
    def test_arp(self):
        p = os.path.join(TMP, "arp")
        with open(p, "w") as f: f.write("IP address HW type Flags HW address Mask Device\n192.168.1.1 0x1 0x2 aa:bb:cc:dd:ee:ff * eth0\n192.168.1.9 0x1 0x0 00:00:00:00:00:00 * eth0\n192.168.1.7 0x1 0x2 aa:bb:cc:dd:ee:01 * wlan0\n")
        self.assertEqual(net.arp(p, "eth0"), {"192.168.1.1": "AA:BB:CC:DD:EE:FF"})
    def test_magic(self):
        m = net.magic("AA:BB:CC:DD:EE:FF"); self.assertEqual(len(m), 102); self.assertEqual(m[6:12], b"\xaa\xbb\xcc\xdd\xee\xff")
    def test_netbios(self):
        d = b"\0" * 56 + b"\x02" + b"WORKGROUP      \x00\x80\x00" + b"KOMPUTER       \x00\x00\x00"
        self.assertEqual(net.netbios_name(d), "KOMPUTER")
    def test_real_scan(self):
        me = net.own()
        if not me: self.skipTest("brak sieci")
        class T(object):
            cancelled = False; out = []
            def emit(self, x): self.out.append(x)
        self.assertTrue(net.scan(T())); self.assertEqual(T.out[0][0], me[1])
    def test_screen_known_devices(self):
        ip.KNOWN = os.path.join(TMP, "known.json"); s = ip.PakerIPScanner(fake.Session()); s.board_ready()
        old = net.scan, net.own; net.own = lambda: ("eth0", "192.168.1.5", "255.255.255.0", "AA:AA:AA:AA:AA:05")
        a, b = ("192.168.1.10", "AA:AA:AA:AA:AA:10", u"żółw"), ("192.168.1.2", "AA:AA:AA:AA:AA:02", "router")
        try:
            def run(*items):
                def work(t):
                    for i in items: t.emit(i)
                    return True
                net.scan = work; s.start(); pump(lambda: "Znalezione" in s["state"].text)
                return [r[1:] for r in s.board.list]
            r = run(a, b); self.assertEqual([x[0] for x in r], ["192.168.1.2", "192.168.1.10"]); self.assertEqual(r[0][3], ""); self.assertEqual(s["ipa0"].text, "192.168.1.2")
            ip.NAMES = os.path.join(TMP, "names.json"); s.board.setIndex(1); s.choose(); cb, x, k = s.session.calls[-1]; self.assertTrue(all(isinstance(q[0], str) for q in k["list"])); cb(k["list"][1]); s.session.calls[-1][0]("Lodówka"); self.assertEqual(s.board.list[1][2], "Lodówka")
            s.export(); csv = [w for w in s["state"].text.split() if w.endswith(".csv")][0]
            with open(csv, "rb") as f: t = f.read().decode("utf-8-sig")
            os.unlink(csv); self.assertIn(u'"192.168.1.10";"Lod\u00f3wka";', t); s.names = {}
            r = run(b, ("192.168.1.30", "AA:AA:AA:AA:AA:30", ""))
            self.assertEqual(r[1][3], "NOWE"); self.assertEqual(r[2][0], "–"); self.assertIn("żółw", r[2][1])
        finally: net.scan, net.own = old

if __name__ == "__main__":
    try: unittest.main(verbosity=1)
    finally: shutil.rmtree(TMP, ignore_errors=True)
