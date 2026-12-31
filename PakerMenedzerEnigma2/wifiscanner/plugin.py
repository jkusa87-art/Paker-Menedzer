# -*- coding: utf-8 -*-
# Skaner Wi-Fi by Paker na dekodery Enigma2.
from __future__ import absolute_import, division
import glob
import os
import re
import time

from Components.ActionMap import ActionMap
from Plugins.Plugin import PluginDescriptor
from Screens.Screen import Screen

from . import oui, wifi
from .board import BAD, BLUE, CARD, GOOD, MUTED, WARN, WHITE, Board, Page, Tabs, cut
from .paker import make_timer, native, pick, plugin_icon, descriptor
from .texts import CODES, NAME, T
from .update import Shell, Updater

SLOTS = 28   # slupki na wykresie kanalow
DOTS = 10


def app_name():
    return pick(dict(zip(CODES, NAME)))


def _(key):
    return pick(dict(zip(CODES, T[key])))


class PakerWiFiScanner(Screen):
    def __init__(self, session):
        p = self.page = Page(self, app_name(), BLUE)
        p.head()
        self.tabs = Tabs(p, 36, 82, 180, 40, 2)
        self.tabs.changed = self.show_nets
        p.label("state", 440, 82, 804, 40, 17, MUTED, halign="right")
        for name, x, w in (("h_name", 76, 300), ("h_signal", 392, 150), ("h_channel", 556, 80), ("h_band", 640, 100), ("h_security", 746, 150), ("h_vendor", 906, 330)):
            p.label(name, x, 128, w, 26, 15, MUTED)
        self.board = Board(p, 36, 156, 1208, 44, 1, 9, 0, 4, (
            ("dot", "pic", 14, 15, 14, 14, 0, "", ()), ("name", "text", 40, 6, 304, 32, 19, "left", (WHITE, BLUE)),
            ("bars", "pic", 356, 10, 28, 24, 0, "", ()), ("dbm", "text", 392, 6, 110, 32, 17, "left", (GOOD, WARN, BAD)),
            ("channel", "text", 520, 6, 80, 32, 18, "left", (WHITE,)), ("band", "text", 604, 6, 100, 32, 17, "left", (MUTED,)),
            ("security", "text", 710, 6, 150, 32, 17, "left", (BAD, WARN, GOOD, BLUE)), ("vendor", "text", 870, 6, 324, 32, 16, "left", (MUTED,))), self.view, tabs=self.tabs)
        p.label("message", 36, 260, 1208, 200, 22, MUTED, halign="center", z=6)
        p.label("detail", 36, 588, 1208, 24, 16, MUTED)
        # kanaly
        for i in range(2):
            p.pic("rb%d" % i, 36 + i * 610, 134, 598, 96, 1)
            p.label("rn%d" % i, 52 + i * 610, 146, 110, 72, 44, BLUE, CARD, "center")
            p.label("rt%d" % i, 176 + i * 610, 148, 444, 34, 19, WHITE, CARD)
            p.label("ru%d" % i, 176 + i * 610, 182, 444, 34, 15, MUTED, CARD)
        p.label("chart", 36, 240, 1208, 32, 18)
        p.label("axis", 36, 548, 1208, 2, 10, "#002a3a57", "#002a3a57")
        for i in range(SLOTS):
            for c, color in enumerate((GOOD, WARN, BAD)):
                p.label("v%d%s" % (i, "abc"[c]), 40 + i * 43, 460, 30, 88, 10, color, color)
            p.label("vp%d" % i, 34 + i * 43, 280, 42, 20, 12, MUTED, halign="center")
            p.label("vc%d" % i, 34 + i * 43, 552, 42, 24, 14, WHITE, halign="center")
        # szukanie routera
        p.pic("fb", 240, 170, 800, 380, 1)
        p.label("fn", 270, 190, 740, 40, 26, WHITE, CARD, "center")
        for c, color in enumerate((GOOD, WARN, BAD)):
            p.label("fd" + "abc"[c], 270, 250, 740, 130, 96, color, CARD, "center")
            p.label("fl" + "abc"[c], 290, 400, 700, 16, 10, color, color)
        p.label("fm", 270, 430, 740, 36, 20, MUTED, CARD, "center")
        p.label("fh", 270, 476, 740, 40, 17, MUTED, CARD, "center")
        p.keys()
        self.skin = p.xml()
        Screen.__init__(self, session)
        p.create()
        self["actions"] = ActionMap(["OkCancelActions", "ColorActions", "DirectionActions", "ChannelSelectBaseActions"], {
            "ok": self.choose, "cancel": self.back, "red": self.close, "green": self.start, "yellow": self.toggle_finder, "blue": self.export,
            "up": self.move(self.board.up), "down": self.move(self.board.down), "left": self.board.left, "right": self.board.right,
            "nextBouquet": self.board.pageUp, "prevBouquet": self.board.pageDown}, -1)
        self.nets, self.shell, self.card, self.finder, self.band, self.failed, self.gone = [], None, "", "", 0, "", False
        self.board.onSelectionChanged.append(self.describe)
        self.timer = make_timer(self, self.start)
        self.onLayoutFinish.append(self.begin)
        self.onClose.append(self.cleanup)

    def move(self, step):
        return lambda: None if self.finder else step()

    def begin(self):
        self["sub"].setText(_("desc"))
        for key in ("name", "signal", "channel", "band", "security", "vendor"):
            self["h_" + key].setText(_(key))
        self["red"].setText(_("close"))
        self["blue"].setText(_("export"))
        self["green"].setText(_("scan"))
        self.board.ready = True
        self.tabs.set([_("nets"), _("chans")])
        self.show_nets()
        self.updater = Updater(self, "enigma2-plugin-extensions-paker-wifiscanner", lambda: self.shell is not None)
        self.start()

    def cleanup(self):
        self.gone = True
        self.timer.stop()
        oui.free()

    # skanowanie -------------------------------------------------------------
    def start(self):
        self.timer.stop()
        if self.shell is not None or self.gone:
            return
        found = wifi.cards()
        if not found:
            self.nets, self.failed = [], _("nocard")
            self.refresh()
            return
        self.card = found[0]
        self["side"].setText(native(self.card))
        self["state"].setText(_("scanning"))
        shell = Shell(wifi.command(self.card), self.scanned)
        self.shell = shell if shell.done else None

    def scanned(self, code, output):
        self.shell = None
        if self.gone:
            return
        nets, good = wifi.parse(output)
        if good or not self.nets:
            self.nets = nets
        self.failed = "" if self.nets else _("nodata") if good else _("failed")
        self.refresh()
        self.timer.start(4000 if self.finder else 12000, True)   # samo sie odswieza, jak na telefonie

    # ekran ------------------------------------------------------------------
    def refresh(self):
        now = self.board.getCurrent()
        rows = list(self.nets)
        self["state"].setText("%s: %d" % (_("nets"), len(rows)) if rows else "")
        self.board.index = next((i for i, n in enumerate(rows) if now and n["bssid"] == now["bssid"]), self.board.index)
        self.show_nets(rows)

    def show_nets(self, rows=None):
        chans, page = self.tabs.index == 1, self.page
        nets = self.nets if rows is None else rows
        lists = not chans and not self.finder
        for key in ("h_name", "h_signal", "h_channel", "h_band", "h_security", "h_vendor"):
            page.see(key, lists and bool(nets))
        self.board.setList(nets if lists else [])
        page.write("message", self.failed or _("scanning"), not nets)
        self["yellow"].setText(_("finder_end") if self.finder else self.bands()[(self.band + 1) % len(self.bands())] if chans and len(self.bands()) > 1 else "" if chans else _("finder"))
        self.draw_chans(chans and bool(nets) and not self.finder)
        self.draw_finder()
        self.describe()

    def title_of(self, n):
        return native(n["ssid"]) or _("hidden")

    def view(self, n):
        q = wifi.quality(n["dbm"])
        key = sum(bytearray(n["bssid"].encode("ascii")))
        return {"dot": "dot-%d" % (key % DOTS), "name": (1 if n["connected"] else 0, cut(self.title_of(n), 30)), "bars": "bars-%d" % wifi.bars(n["dbm"]),
                "dbm": (q, "%d dBm" % n["dbm"]), "channel": "%d" % n["channel"], "band": native(n["band"]),
                "security": (n["level"], native(n["security"]) or _("open")), "vendor": cut(native(oui.vendor(n["bssid"])) or "-", 34)}

    def describe(self):
        n = self.board.getCurrent()
        if not n:
            weak = sum(1 for x in self.nets if x["level"] == 0)
            self["detail"].setText(_("allowed") + ("   " + _("weak") % weak if weak else "") if self.tabs.index == 1 and self.nets and not self.finder else "")
            return
        parts = [native(n["bssid"]), _("connected") if n["connected"] else "", native(n["standard"]), "%d MHz" % n["width"] if n["width"] else "", _("approx") % wifi.distance(n["dbm"], n["freq"])]
        self["detail"].setText("  \xc2\xb7  ".join(x for x in parts if x) if str is bytes else "  ·  ".join(x for x in parts if x))

    # kanaly -----------------------------------------------------------------
    def bands(self):
        return [b for b in wifi.BANDS if any(n["band"] == b for n in self.nets)] or [wifi.BANDS[0]]

    def draw_chans(self, on):
        page, bands = self.page, self.bands()
        self.band %= len(bands)
        for i in range(2):
            top = wifi.best(self.nets, bands[i]) if on and i < len(bands) else None
            page.put("rb%d" % i, "rec" if top else "")
            page.write("rn%d" % i, "%d" % top[0] if top else "", bool(top))
            page.write("rt%d" % i, _("best") % bands[i] if top else "", bool(top))
            count = sum(1 for n in self.nets if i < len(bands) and n["band"] == bands[i])
            page.write("ru%d" % i, "%s, %d%%" % (_("inband") % count, top[1]) if top else "", bool(top))
        page.write("chart", "%s  %s" % (_("chart"), bands[self.band]), on)
        rows = wifi.loads(self.nets, bands[self.band]) if on else []
        if len(rows) > SLOTS:
            rows = [r for r in rows if r[2]][:SLOTS]
        page.see("axis", on)
        step = min(92, 1208 // max(1, len(rows)))   # malo kanalow: szersze slupki
        for i in range(SLOTS):
            at = 36 + i * step
            row = rows[i] if i < len(rows) else None
            level = 0 if not row or row[1] < 25 else 1 if row[1] < 55 else 2
            height = max(3, row[1] * 2.4) if row else 1
            for c in range(3):
                name = "v%d%s" % (i, "abc"[c])
                if row and c == level:
                    page.place(name, at + 6, 548 - height, step - 12, height)
                page.see(name, bool(row) and c == level)
            if row:
                page.place("vp%d" % i, at, 548 - height - 22, step, 20)
                page.place("vc%d" % i, at, 552, step, 24)
            page.write("vp%d" % i, "%d%%" % row[1] if row and row[1] else "", bool(row and row[1]))
            page.write("vc%d" % i, "%d" % row[0] if row else "", bool(row))

    # szukanie routera ---------------------------------------------------------
    def choose(self):
        if self.tabs.index == 0 and not self.finder and not self.tabs.focus:
            self.toggle_finder()

    def toggle_finder(self):
        if self.finder:
            self.finder = ""
        elif self.tabs.index == 1:
            self.band += 1
        else:
            n = self.board.getCurrent()
            if not n:
                return
            self.finder = n["bssid"]
            self.start()
        self.show_nets()

    def draw_finder(self):
        page = self.page
        n = next((x for x in self.nets if x["bssid"] == self.finder), None) if self.finder else None
        on = bool(self.finder)
        page.put("fb", "finder" if on else "")
        page.write("fn", cut(self.title_of(n), 40) if n else native(self.finder), on)
        q = wifi.quality(n["dbm"]) if n else 2
        for c in range(3):
            page.write("fd" + "abc"[c], "%d" % n["dbm"] if n else "--", on and c == q)
            if n and c == q:
                page.place("fl" + "abc"[c], 290, 400, 700 * max(0.02, min(1.0, (n["dbm"] + 100) / 70.0)), 16)
            page.see("fl" + "abc"[c], bool(n) and c == q)
        page.write("fm", "dBm,  %s %d,  %s" % (_("channel"), n["channel"], _("approx") % wifi.distance(n["dbm"], n["freq"])) if n else "", bool(n))
        page.write("fh", _("hint"), on)

    def back(self):
        if self.finder:
            self.toggle_finder()
        elif self.tabs.focus and self.board.list:
            self.board.down()
        else:
            self.close()

    def export(self):
        """Wyniki do Excela na pendrive albo dysk, a bez nich do /tmp."""
        if not self.nets:
            self["state"].setText(_("noexport"))
            return
        disks = [p for p in ["/media/hdd"] + sorted(glob.glob("/media/*")) if os.path.ismount(os.path.realpath(p)) and os.access(p, os.W_OK)]
        path = os.path.join(disks[0] if disks else "/tmp", "paker-wifi-scanner.csv")
        quote = lambda v: '"%s"' % re.sub(r"^([=+@-])(?!\d+$)", r"'\1", native(v)).replace('"', '""')
        rows = [["SSID", "BSSID", "dBm", _("channel"), "MHz", _("band"), _("security"), _("vendor"), _("standard")]] + [
            [n["ssid"], n["bssid"], str(n["dbm"]), str(n["channel"]), str(n["width"] or ""), n["band"], n["security"] or _("open"), oui.vendor(n["bssid"]), n["standard"]] for n in self.nets]
        try:
            text = "\r\n".join(";".join(quote(v) for v in r) for r in rows) + "\r\n"
            with open(path, "wb") as f:
                f.write(b"\xef\xbb\xbf" + (text if isinstance(text, bytes) else text.encode("utf-8")))
            self["state"].setText("%s %s" % (_("saved"), path))
        except (IOError, OSError) as e:
            self["state"].setText(str(e))


def main(session, **kwargs):
    session.open(PakerWiFiScanner)


def Plugins(**kwargs):
    return descriptor(-20, name=app_name(), description=_("desc"), where=PluginDescriptor.WHERE_PLUGINMENU, icon=plugin_icon(), fnc=main)
