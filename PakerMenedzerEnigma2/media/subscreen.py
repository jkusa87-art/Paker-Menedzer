# -*- coding: utf-8 -*-
# SPDX-License-Identifier: GPL-3.0-or-later
"""Napisy na obrazie, okienko przesuwania w czasie i obsluga napisow w odtwarzaczu."""
from __future__ import absolute_import, division, unicode_literals

import os

from enigma import getDesktop, iServiceInformation
from Components.ActionMap import ActionMap, NumberActionMap
from Components.Label import Label
from Screens.ChoiceBox import ChoiceBox
from Screens.MessageBox import MessageBox
from Screens.Screen import Screen

from . import subs
from .core import native, text
from .paker import lang, make_timer

SIZES = (28, 34, 41, 50)   # w planie 1280x720
RATES = (23.976, 24.0, 25.0, 29.97, 30.0, 50.0, 59.94)
CLEAR = "#ff000000"


class PakerSubs(Screen):
    """Bialy tekst z czarnym obrysem. Obrys to przesuniete kopie, bo starsze obrazy nie maja go w etykiecie."""

    def __init__(self, session, size):
        desk = getDesktop(0).size()
        k = min(desk.width() / 1280.0, desk.height() / 720.0)
        w, h, font = desk.width(), int(size * 6.4 * k), max(14, int(size * k))
        edge = max(1, int(round(font / 16.0)))
        shifts = [(x, y) for x in (-edge, 0, edge) for y in (-edge, 0, edge) if x or y] + [(0, 0)]
        self.lines = ["line%d" % i for i in range(len(shifts))]
        row = '<widget name="%s" position="%d,%d" size="%d,%d" font="Regular;%d" foregroundColor="%s" backgroundColor="' + CLEAR + '" transparent="1" halign="center" valign="bottom" zPosition="%d" />'
        self.skin = native('<screen name="PakerSubs" position="0,%d" size="%d,%d" flags="wfNoBorder" backgroundColor="%s" zPosition="-1">' % (desk.height() - h - int(30 * k), w, h, CLEAR) + "".join(
            row % (name, int(60 * k) + x, edge + y, w - int(120 * k), h - 2 * edge, font, "#00ffffff" if not x and not y else "#00000000", 2 if not x and not y else 1)
            for name, (x, y) in zip(self.lines, shifts)) + "</screen>")
        Screen.__init__(self, session)
        self.now = ""
        for name in self.lines:
            self[name] = Label("")

    def write(self, value):
        if value != self.now:
            self.now = value
            for name in self.lines:
                self[name].setText(native(value))


class PakerShift(Screen):
    """Przesuwanie napisow, gdy film leci w tle."""

    def __init__(self, session, reader, title, hint):
        desk = getDesktop(0).size()
        k = min(desk.width() / 1280.0, desk.height() / 720.0)
        row = '<widget name="%s" position="%d,%d" size="%d,%d" font="Regular;%d" foregroundColor="%s" backgroundColor="#0013203a" halign="center" valign="center" />'
        at = lambda x, y, w, h: tuple(int(v * k) for v in (x, y, w, h))
        self.skin = native('<screen name="PakerShift" position="%d,%d" size="%d,%d" flags="wfNoBorder" backgroundColor="#0013203a">' % ((desk.width() - int(860 * k)) // 2, int(40 * k), int(860 * k), int(130 * k)) + "".join((
            row % (("value",) + at(20, 12, 820, 54) + (max(16, int(32 * k)), "#00ffffff")), row % (("hint",) + at(20, 72, 820, 46) + (max(12, int(18 * k)), "#009fb0c8")))) + "</screen>")
        Screen.__init__(self, session)
        self.reader, self.words = reader, text(title)
        self["value"], self["hint"] = Label(""), Label(native(hint))
        self["actions"] = ActionMap([native(c) for c in ("OkCancelActions", "DirectionActions")], {
            "ok": self.close, "cancel": self.close, "left": lambda: self.turn(-500), "right": lambda: self.turn(500), "down": lambda: self.turn(-5000), "up": lambda: self.turn(5000),
            "leftRepeated": lambda: self.turn(-500), "rightRepeated": lambda: self.turn(500)}, -4)
        self["numbers"] = NumberActionMap([native("NumberActions")], {native("0"): lambda n: self.turn(0)}, -4)
        self.onLayoutFinish.append(self.draw)

    def turn(self, by):
        self.reader.shift = max(-600000, min(600000, self.reader.shift + by)) if by else 0
        self.reader.tick()
        self.draw()

    def draw(self):
        self["value"].setText(native("%s: %s" % (self.words, seconds(self.reader.shift))))


def seconds(shift):
    return ("%+.1f s" % (shift / 1000.0)).replace(".", ",") if shift else "0 s"


class Silent(object):
    """Odpowiedz "film nie ma napisow" dla systemu. Nie None, bo openATV 5-7 wola na niej metody bez sprawdzenia."""
    getCachedSubtitle = staticmethod(lambda: None)
    getSubtitleList = staticmethod(lambda: [])
    enableSubtitles = disableSubtitles = staticmethod(lambda *a: None)


class Reader(object):
    """Napisy jednego odtwarzacza. player: ekran odtwarzacza, words: funkcja z tekstami, option/keep: ustawienia programu."""

    def __init__(self, player, words, option, keep):
        self.player, self._, self.option, self.keep = player, words, option, keep
        self.session, self.window, self.found, self.path, self.files, self.shift, self.video = player.session, None, None, "", [], 0, ""
        self.mute = False   # czy system ma nie pokazywac swoich napisow
        self.timer = make_timer(self, self.tick)

    def start(self, url):
        """Nowy film: szukamy pliku obok niego i wlaczamy pasujacy."""
        self.off()
        self.mute = False
        url = text(url)
        self.video, self.shift, self.files = url if url.startswith("/") else "", 0, []
        if self.video:
            self.files, match = subs.nearby(self.video)
            if match and self.option("subs_auto", True):
                self.use(match)

    def use(self, path):
        try:
            found = subs.load(path, lang())
        except Exception as e:
            print("[Paker] napisy: %s" % e)
            found = None
        if found is None:
            return False
        try:   # napisy systemu moga juz byc wlaczone z tego samego pliku
            if self.found is None and getattr(self.player, "selected_subtitle", None):
                self.player.enableSubtitle(None)
        except Exception as e:
            print("[Paker] napisy systemu: %s" % e)
        self.found, self.path, self.mute = found, path, True
        self.open_window()
        self.timer.start(150, False)
        return True

    def open_window(self):
        self.close_window()
        self.window = self.session.instantiateDialog(PakerSubs, SIZES[self.option("subs_size", 1) % len(SIZES)])
        self.window.show()

    def close_window(self):
        if self.window is not None:
            self.window.hide()
            self.session.deleteDialog(self.window)
            self.window = None

    def off(self):
        self.timer.stop()
        self.found, self.path = None, ""
        self.close_window()

    def tick(self):
        if self.found is None or self.window is None:
            return
        try:
            service = self.session.nav.getCurrentService()
            at = service.seek().getPlayPosition()
            if self.found.frames and not self.found.fixed:
                rate = service.info().getInfo(iServiceInformation.sFrameRate)
                if 10000 <= rate <= 120000:
                    self.found.fps, self.found.fixed = min(RATES + (rate / 1000.0,), key=lambda r: abs(r - rate / 1000.0)), True
        except Exception:
            return
        if not at[0]:
            self.window.write(self.found.at(at[1] // 90 - self.shift))

    # menu --------------------------------------------------------------------------------------------------
    def inside(self):
        """Czy film ma napisy w srodku; te pokazuje system."""
        try:
            tracks = self.session.nav.getCurrentService().subtitle()
            return bool(tracks and tracks.getSubtitleList())
        except Exception:
            return False

    def menu(self, system):
        _ = self._
        if self.video:
            self.files = subs.nearby(self.video)[0]
        rows = []
        if self.found is not None:
            rows += [(_("subs_off"), self.off), ("%s: %s" % (_("subs_shift"), seconds(self.shift)), self.ask_shift)]
        if self.found is not None and self.found.frames:
            rows.append(("%s: %g" % (_("subs_fps"), self.found.fps), self.next_rate))
        if self.found is not None:
            rows.append(("%s: %d / %d" % (_("subs_size"), self.option("subs_size", 1) + 1, len(SIZES)), self.next_size))
        if self.inside():
            rows.append((_("subs_inside"), lambda: self.system(system)))
        folder = os.path.dirname(self.video)
        rows += [("%s%s" % ("> " if path == self.path else "", path[len(folder) + 1:]), lambda path=path: self.choose(path)) for path in self.files]
        if not rows:
            self.session.open(MessageBox, native(_("subs_none")), MessageBox.TYPE_INFO, timeout=12)
            return
        self.session.openWithCallback(lambda x: x and not self.player.left_player and x[1](), ChoiceBox, title=native(_("subs")), list=[(native(name), go) for name, go in rows])

    def system(self, show):
        self.off()
        self.mute = False
        show()

    def choose(self, path):
        if not self.use(path):
            self.session.open(MessageBox, native(self._("subs_bad")), MessageBox.TYPE_ERROR, timeout=8)

    def ask_shift(self):
        self.session.open(PakerShift, self, self._("subs_shift"), self._("subs_shift_hint"))

    def next_size(self):
        self.keep("subs_size", (self.option("subs_size", 1) + 1) % len(SIZES))
        self.open_window()
        self.tick()

    def next_rate(self):
        now = min(range(len(RATES)), key=lambda i: abs(RATES[i] - self.found.fps))
        self.found.fps, self.found.fixed = RATES[(now + 1) % len(RATES)], True
        self.tick()
