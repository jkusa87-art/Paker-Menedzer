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
from PakerIPScanner import net, plugin as ip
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
    def pick(self, i): self.m["list"].setIndex([a["id"] for a in self.m.apps].index(i))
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
    def test_no_exit_while_busy(self):
        self.m.busy = True; self.m.leave(); self.assertFalse(self.m.closed)
    def test_languages(self):
        for t in (mp.T, ip.T):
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
        for folder, cls, i in (("PakerRadio", "PakerMedia", "radio"), ("PakerIPTV", "PakerMedia", "iptv"), ("PakerVideo", "PakerMedia", "video"), ("PakerIPScanner", "PakerIPScanner", "ip-scanner")):
            m = importlib.import_module(folder + ".plugin"); u = importlib.import_module(folder + ".update"); p = u.packages
            p.installed.__defaults__ = ((self.status,),); p.OPKG = "/bin/sh"; p.urlopen = dist; u.SKIPPED = os.path.join(TMP, "skip.json")
            p.fetch = lambda *a: json.dumps(self.catalog).encode("utf-8")
            a = [a for a in self.catalog["apps"] if a["id"] == i][0]; self.apps.append((m, cls, u, a))
        if os.path.exists(u.SKIPPED): os.unlink(u.SKIPPED)
    def open(self, m, cls, u, have, a, choice=None, busy=False):
        status(**{a["package"].replace("-", "_"): have}); s = fake.Session(); s.choice = choice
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
            else: m.net.scan = lambda t: True; m.KNOWN = os.path.join(TMP, "k.json")
            for c in x.onLayoutFinish: c()
            pump(lambda: s.opened); self.assertIn("a masz 0.0.1", s.opened[0][1]); x.close()
    def test_manager_itself(self):
        d = dict(self.catalog); mine = dict(d["apps"][0], id="manager", package=self.manager, version="99.0"); d["apps"] = [mine] + d["apps"]; old = core.fetch, core.installed.__defaults__
        core.fetch = lambda *a: json.dumps(d).encode("utf-8"); core.installed.__defaults__ = ((self.status,),); mp.update.SKIPPED = os.path.join(TMP, "skip.json"); status(**{self.manager.replace("-", "_"): "0.0.1"})
        try:
            s = fake.Session(); x = mp.PakerManager(s); x.load(); pump(lambda: x.apps); self.assertIn("Dostępna jest wersja 99.0", s.opened[0][1]); x.load(); pump(lambda: x.task.finished); [fake.tick() for _i in range(3)]; self.assertEqual(len(s.opened), 1)
        finally: core.fetch, core.installed.__defaults__ = old

class Net(unittest.TestCase):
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
        ip.KNOWN = os.path.join(TMP, "known.json"); s = ip.PakerIPScanner(fake.Session())
        old = net.scan, net.own; net.own = lambda: ("eth0", "192.168.1.5", "255.255.255.0", "AA:AA:AA:AA:AA:05")
        a, b = ("192.168.1.10", "AA:AA:AA:AA:AA:10", u"żółw"), ("192.168.1.2", "AA:AA:AA:AA:AA:02", "router")
        try:
            def run(*items):
                def work(t):
                    for i in items: t.emit(i)
                    return True
                net.scan = work; s.start(); pump(lambda: "Znalezione" in s["state"].text)
                return [r[1:] for r in s["list"].list]
            r = run(a, b); self.assertEqual([x[0] for x in r], ["192.168.1.2", "192.168.1.10"]); self.assertEqual(r[0][3], "")
            ip.NAMES = os.path.join(TMP, "names.json"); s["list"].setIndex(1); s.choose(); cb, x, k = s.session.calls[-1]; self.assertTrue(all(isinstance(q[0], str) for q in k["list"])); cb(k["list"][1]); s.session.calls[-1][0]("Lodówka"); self.assertEqual(s["list"].list[1][2], "Lodówka")
            s.export(); csv = [w for w in s["state"].text.split() if w.endswith(".csv")][0]
            with open(csv, "rb") as f: t = f.read().decode("utf-8-sig")
            os.unlink(csv); self.assertIn(u'"192.168.1.10";"Lod\u00f3wka";', t); s.names = {}
            r = run(b, ("192.168.1.30", "AA:AA:AA:AA:AA:30", ""))
            self.assertEqual(r[1][3], "NOWE"); self.assertEqual(r[2][0], "–"); self.assertIn("żółw", r[2][1])
        finally: net.scan, net.own = old

if __name__ == "__main__":
    try: unittest.main(verbosity=1)
    finally: shutil.rmtree(TMP, ignore_errors=True)
