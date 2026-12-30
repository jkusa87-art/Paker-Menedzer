# -*- coding: utf-8 -*-
# Skaner IP by Paker na dekodery Enigma2.
from __future__ import absolute_import
import glob
import os
import re

from Components.ActionMap import ActionMap
from Components.Label import Label
from Components.Sources.List import List
from Plugins.Plugin import PluginDescriptor
from Screens.ChoiceBox import ChoiceBox
from Screens.MessageBox import MessageBox
from Screens.Screen import Screen
from Screens.VirtualKeyBoard import VirtualKeyBoard

from . import net
from .paker import ACCENT, DIM, PANEL, TEXT, Skin, Task, native, pick, read_json, save_json, plugin_icon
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
        s = Skin(app_name())
        s.frame()
        s.box(30, 80, 1100, 450, PANEL)
        s.listbox(30, 80, 1100, 450, 45, (22, 19), (
            ("text", 15, 0, 200, 45, 0, "LEFT", ACCENT),
            ("text", 225, 0, 500, 45, 0, "LEFT", TEXT),
            ("text", 735, 0, 220, 45, 1, "LEFT", DIM),
            ("text", 965, 0, 110, 45, 1, "RIGHT", ACCENT)))
        self.skin = s.xml()
        Screen.__init__(self, session)
        for n in ("title", "side", "state", "red", "green", "yellow", "blue"):
            self[n] = Label("")
        self["title"].setText(app_name())
        self["red"].setText(_("close"))
        self["green"].setText(_("again"))
        self["yellow"].setText(_("ports"))
        self["blue"].setText(_("wake"))
        self["list"] = List([])
        self["actions"] = ActionMap(["OkCancelActions", "ColorActions"], {
            "ok": self.choose, "yellow": self.ports, "cancel": self.close, "red": self.close, "green": self.start, "blue": self.wake}, -1)
        self.task, self.port_task, self.me, self.rows, self.known = None, None, None, {}, {}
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

    def start(self):
        if self.task and not self.task.finished:
            return
        self.me, self.rows, self.known = net.own(), {}, read_json(KNOWN, {})
        self["side"].setText("%s / %s" % self.me[1:3] if self.me else "")
        self["list"].setList([])
        self["state"].setText(_("scanning") % 0)
        self.task = Task(net.scan, self.done, self.progress)

    def progress(self, news):
        for ip, mac, name in news:
            old = self.rows.get(ip)
            self.rows[ip] = (mac, name or (old[1] if old else "") or "")
        self.fill()
        self["state"].setText(_("scanning") % len(self.rows))

    def fill(self):
        c = self["list"].getCurrent()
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
        self["list"].setList(rows)
        if c:
            for i, r in enumerate(rows):
                if r[0][1] == c[0][1]:
                    self["list"].setIndex(i)

    def done(self, ok, error):
        if error:
            self["state"].setText(_("error") % error)
            return
        if not ok:
            self["state"].setText(_("nonet"))
            return
        self.fill()
        self["state"].setText(_("found") % len(self.rows))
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
        c = self["list"].getCurrent()
        if c:
            rows = [(_("ports"), self.ports), (_("rename"), self.rename), (_("wake"), self.wake), (_("export"), self.export)]
            self.session.openWithCallback(lambda x: x and x[1](), ChoiceBox, title="%s  %s" % (c[1], c[2]), list=rows)

    def rename(self):
        mac = self["list"].getCurrent()[0][1]

        def save(value):
            if value is None:
                return
            value = value.decode("utf-8", "replace") if isinstance(value, bytes) else value
            value = " ".join(value.split())[:40]
            if value:
                self.names[mac] = value
            else:
                self.names.pop(mac, None)
            self.keep(NAMES, self.names)
            self.fill()
        self.session.openWithCallback(save, VirtualKeyBoard, title=_("rename"), text=native(self.names.get(mac, "")))

    def keep(self, path, value):
        try:
            save_json(path, value)
        except (IOError, OSError) as e:
            print("[PakerIPScanner] %s" % e)

    def export(self):
        """Lista do Excela na pendrive albo dysk, a bez nich do /tmp (do pobrania przez FTP)."""
        disks = [p for p in ["/media/hdd"] + sorted(glob.glob("/media/*")) if os.path.ismount(os.path.realpath(p)) and os.access(p, os.W_OK)]
        path = os.path.join(disks[0] if disks else "/tmp", "paker-ip-scanner.csv")
        quote = lambda v: '"%s"' % re.sub(r"^([=+@-])", r"'\1", native(v)).replace('"', '""')
        try:
            with open(path, "wb") as f:
                text = "\r\n".join(";".join(quote(v) for v in r[1:5]) for r in self["list"].list) + "\r\n"
                f.write(b"\xef\xbb\xbf" + (text if isinstance(text, bytes) else text.encode("utf-8")))
            self["state"].setText("%s %s" % (_("saved"), path))
        except (IOError, OSError) as e:
            self["state"].setText(_("error") % e)

    def ports(self):
        c = self["list"].getCurrent()
        if not c or not c[0][0] or (self.port_task and not self.port_task.finished):
            return
        ip = c[0][0]
        self["state"].setText(_("checking") % native(ip))

        def show(result, error):
            self["state"].setText(_("found") % len(self.rows))
            text = "\n".join("%d  %s" % p for p in result or []) or _("noports")
            self.session.open(MessageBox, "%s\n\n%s" % (native(ip), text), MessageBox.TYPE_INFO)
        self.port_task = Task(lambda t: net.open_ports(ip), show)

    def wake(self):
        c = self["list"].getCurrent()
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
    return PluginDescriptor(name=app_name(), description=_("desc"), where=PluginDescriptor.WHERE_PLUGINMENU, icon=plugin_icon(), fnc=main)
