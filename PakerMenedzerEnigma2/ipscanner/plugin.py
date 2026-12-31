# -*- coding: utf-8 -*-
# Skaner IP by Paker na dekodery Enigma2.
from __future__ import absolute_import
import glob
import os
import re
import time

from Components.ActionMap import ActionMap
from Plugins.Plugin import PluginDescriptor
from Screens.ChoiceBox import ChoiceBox
from Screens.MessageBox import MessageBox
from Screens.Screen import Screen
from Screens.VirtualKeyBoard import VirtualKeyBoard

from . import net
from . import oui
from .board import BLUE, CARD, MUTED, ORANGE, WHITE, Board, Page, cut
from .form import PakerForm
from .paker import Task, native, pick, read_json, save_json, plugin_icon, descriptor, lang
from .texts import CODES, NAME, T
from .update import Updater


NAMES = "/etc/enigma2/paker-ipscanner-nazwy.json"  # {mac: wlasna nazwa}
KNOWN = "/etc/enigma2/paker-ipscanner.json"  # {mac: nazwa} - urzadzenia widziane wczesniej

def app_name():
    return pick(dict(zip(CODES, NAME)))


def _(key):
    return pick(dict(zip(CODES, T[key])))


class PakerIPScanner(Screen):
    def __init__(self, session):
        p = self.page = Page(self, app_name(), BLUE)
        p.head()
        p.pic("rangeb", 36, 82, 300, 40, 1, "range")
        p.label("range", 52, 87, 268, 30, 18, WHITE, CARD)
        p.label("state", 350, 82, 894, 40, 17, MUTED, halign="right")
        for name, x, w in (("h_ip", 84, 150), ("h_name", 240, 250), ("h_mac", 540, 190), ("h_vendor", 738, 230), ("h_ports", 972, 160), ("h_ping", 1140, 104)):
            p.label(name, x, 128, w, 26, 15, MUTED)
        self.board = Board(p, 36, 156, 1208, 44, 1, 9, 0, 4, (
            ("kind", "pic", 12, 10, 24, 24, 0, "", ()), ("ip", "text", 48, 6, 150, 32, 18, "left", (WHITE, MUTED)),
            ("name", "text", 204, 6, 230, 32, 18, "left", (WHITE, MUTED)), ("newb", "pic", 426, 10, 62, 24, 0, "", ()), ("new", "text", 430, 12, 54, 20, 11, "center", (WHITE,)),
            ("mac", "text", 504, 6, 186, 32, 16, "left", (MUTED,)), ("vendor", "text", 702, 6, 226, 32, 15, "left", (WHITE,)),
            ("ports", "text", 936, 6, 164, 32, 15, "left", (MUTED,)), ("dot", "pic", 1106, 16, 12, 12, 0, "", ()), ("ping", "text", 1124, 6, 78, 32, 16, "left", (WHITE,))), self.view, newbg=("new", ORANGE))
        p.label("message", 36, 260, 1208, 160, 22, MUTED, halign="center", z=6)
        p.label("detail", 36, 588, 1208, 24, 15, MUTED)
        p.keys()
        self.skin = p.xml()
        Screen.__init__(self, session)
        p.create()
        for key in ("ip", "name", "mac", "vendor", "ports"):
            self["h_" + key].setText(_("col_" + key))
        self["h_ping"].setText("Ping")
        self["sub"].setText(_("desc"))
        self["red"].setText(_("close"))
        self["green"].setText(_("again"))
        self["yellow"].setText(_("ports"))
        self["blue"].setText(_("wake"))
        self["actions"] = ActionMap(["OkCancelActions", "ColorActions", "DirectionActions", "ChannelSelectBaseActions"], {
            "ok": self.choose, "yellow": self.ports, "cancel": self.close, "red": self.close, "green": self.start, "blue": self.wake,
            "up": self.board.up, "down": self.board.down, "left": self.board.left, "right": self.board.right,
            "nextBouquet": self.board.pageUp, "prevBouquet": self.board.pageDown}, -1)
        self.started, self.info = 0, {}
        self.board.onSelectionChanged.append(self.describe)
        self.onLayoutFinish.append(self.board_ready)
        self.task, self.port_task, self.me, self.rows, self.known, self.took = None, None, None, {}, {}, 0
        self.names = read_json(NAMES, {})
        self.onLayoutFinish.append(self.start)
        self.onLayoutFinish.append(self.watch_version)
        self.onClose.append(self.cleanup)

    def watch_version(self):
        self.updater = Updater(self, "enigma2-plugin-extensions-paker-ipscanner", lambda: not self.task or not self.task.finished)

    def cleanup(self):
        for t in (self.task, self.port_task):
            if t:
                t.cancel()
        oui.free()

    def board_ready(self):
        self.board.ready = True
        self.board.setList([])

    # kafelki tabeli ------------------------------------------------------------
    def kind(self, ip, name, vendor, ports):
        """Rodzaj urzadzenia z producenta, portow i nazwy - te same zasady co w Skanerze IP na komputer (to tylko podpowiedz)."""
        text = ("%s %s" % (native(vendor), name)).lower()
        has = lambda *n: any(p in ports for p in n)
        like = lambda words: re.search(words, text)
        if self.me and ip == self.me[1] or has(8001) or like(r"roku|vizio|samsung|lg elec|lg innotek|sony|\btv\b|chromecast|zgemma|enigma"):
            return "tv"
        if has(554) or like("hikvision|dahua|camera|kamera|reolink|ezviz|axis comm"):
            return "camera"
        if has(9100, 631) or like("printer|drukark|canon|epson|brother|xerox|lexmark|kyocera|ricoh"):
            return "printer"
        if like("synology|qnap|western digital|asustor") or has(5000) and has(139, 445) or has(8006):
            return "nas"
        if like("tp-link|mercusys|netgear|d-link|ubiquiti|mikrotik|zyxel|tenda|router|huawei|keenetic|linksys|cisco") or re.search(r"\.(1|254)$", ip) and has(53, 80, 443):
            return "router"
        if like("espressif|tuya|shelly|sonoff|home-?assistant|yeelight|philips lighting|allterco") or has(1883, 8123):
            return "iot"
        if has(3389, 445) or like("microsoft|intel|dell|lenovo|desktop|laptop|asus|msi|gigabyte|hewlett|hp inc"):
            return "pc"
        return "phone" if like("apple|xiaomi|motorola|oneplus") else ""

    def view(self, row):
        (ip, mac), shown, name, _mac, mark = row[:5]
        ms, ports = self.info.get(mac, (None, None))[:2] if ip else (None, None)
        vendor = oui.vendor(mac)
        kind = self.kind(ip, name, vendor, ports or []) or ("phone" if oui.private(mac) else "unknown")
        return {"kind": "kind-" + kind, "ip": (0 if ip else 1, shown), "name": (0 if ip else 1, cut(name, 22 if mark else 30)), "newb": "new" if mark else "", "new": cut(mark, 8),
                "mac": _mac, "vendor": cut(native(vendor) or (_("private") if oui.private(mac) else "-"), 25), "ports": cut(", ".join("%d" % p for p in ports), 20) if ports else "-" if ports is not None else "",
                "dot": "" if ms is None else "ping-0" if ms < 15 else "ping-1" if ms < 60 else "ping-2", "ping": "" if ms is None else "%d ms" % ms}

    def describe(self):
        c = self.board.getCurrent()
        ports = self.info.get(c[0][1], (None, None))[1] if c and c[0][0] else None
        names = dict(net.PORTS)
        self["detail"].setText("%s   %s" % (c[1], ",  ".join("%d %s" % (p, names.get(p, "")) for p in ports)) if ports else "")

    def summary(self):
        fresh = sum(1 for r in self.board.list if r[4])
        return "  ·  ".join([_("found") % len(self.rows)] + ([_("news") % fresh] if fresh else []) + ([_("took") % ("%.1f" % self.took)] if self.took else []))

    def start(self):
        if self.task and not self.task.finished:
            return
        self.me, self.rows, self.known, self.info = net.own(), {}, read_json(KNOWN, {}), {}
        self.started, self.took = time.time(), 0
        self["side"].setText(self.me[1] if self.me else "")
        area = net.hosts(self.me[1], self.me[2]) if self.me else []
        self["range"].setText("%s - %s" % (area[0], area[-1].split(".")[-1]) if area else "")
        self.page.write("message", _("empty") if self.me else "", bool(self.me))
        self.board.setList([])
        self["state"].setText(_("scanning") % 0)
        self.task = Task(net.scan, self.done, self.progress)

    def progress(self, news):
        for item in news:
            ip, mac, name = item[:3]
            old, was = self.rows.get(ip), self.info.get(mac, (None, None))
            self.info[mac] = (item[3] if len(item) > 3 else was[0], item[4] if len(item) > 4 else was[1])
            self.rows[ip] = (mac, name or (old[1] if old else "") or "")
        self.fill()
        self["state"].setText(_("scanning") % len(self.rows))

    def fill(self):
        c = self.board.getCurrent()
        rows = []
        for ip in sorted(self.rows, key=net.to_int):
            mac, name = self.rows[ip]
            if self.me and ip == self.me[1]:
                name, mark = _("me"), ""
            else:
                mark = _("fresh") if self.known and mac not in self.known else ""
            rows.append(((ip, mac), native(ip), native(self.names.get(mac) or name or self.known.get(mac, "") or "–"), native(mac), mark))
        seen = set(mac for mac, _n in self.rows.values())
        if self.task and self.task.finished:  # zapamietane, a teraz wylaczone - zeby bylo kogo obudzic
            for mac in sorted(self.known):
                if mac not in seen:
                    rows.append((("", mac), "–", "%s (%s)" % (native(self.names.get(mac) or self.known[mac] or "?"), _("offline")), native(mac), ""))
        self.board.list = rows
        self.board.setList(rows)
        self.page.see("message", not rows)
        if c:
            for i, r in enumerate(rows):
                if r[0][1] == c[0][1]:
                    self.board.setIndex(i)

    def done(self, ok, error):
        if error:
            self["state"].setText(_("error") % error)
            return
        if not ok:
            self["state"].setText("")
            self.page.write("message", _("nonet"))
            return
        self.took = time.time() - self.started
        self.fill()
        self["state"].setText(self.summary())
        known = dict(self.known)
        for ip, (mac, name) in self.rows.items():
            if ip != self.me[1]:
                known[mac] = name or known.get(mac, "")
        if known != self.known:
            try:
                save_json(KNOWN, known)
            except (IOError, OSError) as e:
                print("[PakerIPScanner] %s" % e)

    def choose(self):
        """OK: co zrobic z urzadzeniem."""
        c = self.board.getCurrent()
        if c:
            rows = [(_("ports"), self.ports), (_("rename"), self.rename), (_("wake"), self.wake), (_("approve"), self.approve), (_("export"), self.export)]
            self.session.openWithCallback(lambda x: x and x[1](), ChoiceBox, title="%s  %s" % (c[1], c[2]), list=rows)

    def approve(self):
        """Nowe urzadzenia staja sie znane juz teraz, a nie dopiero przy nastepnym skanowaniu."""
        for ip, (mac, name) in self.rows.items():
            if not self.me or ip != self.me[1]:
                self.known[mac] = name or self.known.get(mac, "")
        self.keep(KNOWN, self.known)
        self.fill()
        self["state"].setText(_("approved"))

    def rename(self):
        mac = self.board.getCurrent()[0][1]

        def save(value):
            if value is None:
                return
            value = value[0] if isinstance(value, list) else value   # okno Paker oddaje liste pol
            value = value.decode("utf-8", "replace") if isinstance(value, bytes) else value
            value = " ".join(value.split())[:40]
            if value:
                self.names[mac] = value
            else:
                self.names.pop(mac, None)
            self.keep(NAMES, self.names)
            self.fill()
        if lang() == "zh":   # znaki chinskie wybiera sie w klawiaturze systemu
            self.session.openWithCallback(save, VirtualKeyBoard, title=_("rename"), text=native(self.names.get(mac, "")))
        else:
            self.session.openWithCallback(save, PakerForm, _("rename"), [("", self.names.get(mac, ""), "text")])

    def keep(self, path, value):
        try:
            save_json(path, value)
        except (IOError, OSError) as e:
            print("[PakerIPScanner] %s" % e)

    def extra(self, row):
        ms, ports = self.info.get(row[0][1], (None, None)) if row[0][0] else (None, None)
        return (native(oui.vendor(row[0][1])), " ".join("%d" % p for p in ports or []), "" if ms is None else "%d ms" % ms)

    def export(self):
        """Lista do Excela na pendrive albo dysk, a bez nich do /tmp (do pobrania przez FTP)."""
        disks = [p for p in ["/media/hdd"] + sorted(glob.glob("/media/*")) if os.path.ismount(os.path.realpath(p)) and os.access(p, os.W_OK)]
        path = os.path.join(disks[0] if disks else "/tmp", "paker-ip-scanner.csv")
        quote = lambda v: '"%s"' % re.sub(r"^([=+@-])", r"'\1", native(v)).replace('"', '""')
        try:
            with open(path, "wb") as f:
                text = "\r\n".join(";".join(quote(v) for v in r[1:5] + self.extra(r)) for r in self.board.list) + "\r\n"
                f.write(b"\xef\xbb\xbf" + (text if isinstance(text, bytes) else text.encode("utf-8")))
            self["state"].setText("%s %s" % (_("saved"), path))
        except (IOError, OSError) as e:
            self["state"].setText(_("error") % e)

    def ports(self):
        c = self.board.getCurrent()
        if not c or not c[0][0] or (self.port_task and not self.port_task.finished):
            return
        ip = c[0][0]
        self["state"].setText(_("checking") % native(ip))

        def show(result, error):
            self["state"].setText(self.summary())
            text = "\n".join("%d  %s" % p for p in result or []) or _("noports")
            self.session.open(MessageBox, "%s\n\n%s" % (native(ip), text), MessageBox.TYPE_INFO)
        self.port_task = Task(lambda t: net.open_ports(ip), show)

    def wake(self):
        c = self.board.getCurrent()
        if not c or not self.me:
            return
        try:
            net.wake(c[0][1], self.me[1], self.me[2])
            self["state"].setText(_("woken") % native(c[0][1]))
        except (IOError, OSError, ValueError) as e:
            self["state"].setText(_("error") % e)


def main(session, **kwargs):
    session.open(PakerIPScanner)


def Plugins(**kwargs):
    return descriptor(-30, name=app_name(), description=_("desc"), where=PluginDescriptor.WHERE_PLUGINMENU, icon=plugin_icon(), fnc=main)
