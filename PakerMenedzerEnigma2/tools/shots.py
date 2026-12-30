import sys, os, time, subprocess, tempfile
sys.path[:0] = [os.path.dirname(os.path.abspath(__file__))]
import preview, fake
sys.path.insert(0, sys.argv[1]); out = sys.argv[2]
from PakerManager import core, plugin as m
from PakerIPScanner import net, plugin as ip
have = {"enigma2-plugin-extensions-paker-remote": "1.9.6"}
core.installed = lambda *a: dict(have, **{"enigma2-plugin-extensions-paker-manager": "0.1.0"})
core.fetch = lambda *a: open(sys.argv[3], "rb").read()
def run(s, cond):
    for c in s.onLayoutFinish: c()
    while not cond(): fake.tick(); time.sleep(.02)
for w, h in ((1920, 1080), (1280, 720), (720, 576)):
    fake.Size.w, fake.Size.h = w, h
    s = m.PakerManager(fake.Session()); run(s, lambda: s.apps); s["list"].setIndex(1)
    core_ = s; preview.draw(s, "%s/menedzer-%d.png" % (out, h))
    ip.KNOWN = tempfile.mktemp(); open(ip.KNOWN, "w").write('{"A4:2B:B0:11:22:01":"","00:11:32:AA:10:20":"nas","3C:52:82:01:02:03":"DRUKARKA-HP","D8:BB:C1:77:88:99":"KOMPUTER-SERWIS"}')
    net.own = lambda: ("eth0", "192.168.1.20", "255.255.255.0", "00:1A:2B:3C:4D:5E")
    def work(t):
        for x in (("192.168.1.1", "A4:2B:B0:11:22:01", "router"), ("192.168.1.20", "00:1A:2B:3C:4D:5E", None), ("192.168.1.31", "00:11:32:AA:10:20", "nas"), ("192.168.1.44", "3C:52:82:01:02:03", "DRUKARKA-HP"), ("192.168.1.57", "84:F3:EB:0A:0B:0C", "telefon")): t.emit(x)
        return True
    net.scan = work; q = ip.PakerIPScanner(fake.Session()); run(q, lambda: "Znal" in q["state"].text); q["list"].setIndex(4)
    preview.draw(q, "%s/skaner-%d.png" % (out, h))
