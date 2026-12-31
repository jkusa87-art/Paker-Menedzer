# -*- coding: utf-8 -*-
# SPDX-License-Identifier: GPL-3.0-or-later
# Wyglad jak w programach na telefon i komputer: naglowek, zakladki, kafelki i tabele. Same pola Label i Pixmap, wiec dziala na starych i nowych obrazach.
# build.py kopiuje ten plik do menedzera i skanerow, a rysunki leza w ui/ (tools/make_ui.py).
from __future__ import absolute_import, division
import os

from enigma import getDesktop
from Components.Label import Label
from Components.Pixmap import Pixmap
from Tools.LoadPixmap import LoadPixmap

from . import banner
from .paker import KEYS, esc, native

BG, BAR, CARD, LINE = "#000d1526", "#0013203a", "#0018263f", "#002a3a57"
WHITE, MUTED, DARK = "#00e8eef8", "#009fb0c8", "#000d1526"
GOOD, WARN, BAD, BLUE, ORANGE = "#0034c98b", "#00f5b53d", "#00f0586b", "#003b9eff", "#00f08a24"
UI = os.path.join(os.path.dirname(os.path.abspath(__file__)), "ui")


def art_path(name, size):
    return os.path.join(UI, "%s-%s.png" % (name, size))


class Page(object):
    """Caly ekran w wymiarach 1280x720; przelicza sie na SD, HD, Full HD i 4K."""

    def __init__(self, screen, title, accent, bg=BG, bar=BAR):
        d = getDesktop(0).size()
        self.k = min(d.width() / 1280.0, d.height() / 720.0)
        self.size = "fhd" if self.k >= 1.4 else "hd" if self.k >= 0.9 else "sd"
        self.screen, self.title, self.accent, self.bg, self.bar, self.parts = screen, title, accent, bg, bar, []
        self.widgets, self.images = {}, {}

    def n(self, *a):
        return ",".join(str(int(round(x * self.k))) for x in a)

    def box(self, x, y, w, h, color, z=-1):
        self.parts.append('<eLabel position="%s" size="%s" backgroundColor="%s" zPosition="%d"/>' % (self.n(x, y), self.n(w, h), color, z))

    def label(self, name, x, y, w, h, font, fg=WHITE, bg=None, halign="left", valign="center", z=3, clear=False):
        self.widgets[name] = "text"
        self.parts.append('<widget name="%s" position="%s" size="%s" font="Regular;%d" foregroundColor="%s" backgroundColor="%s" transparent="%d" halign="%s" valign="%s" zPosition="%d"/>' % (
            name, self.n(x, y), self.n(w, h), max(10, int(round(font * self.k))), fg, bg or self.bg, clear, halign, valign, z))

    def pic(self, name, x, y, w, h, z=2, art=""):
        self.widgets[name] = "pic"
        self.parts.append('<widget name="%s" position="%s" size="%s" zPosition="%d" alphatest="on" scale="1"%s/>' % (
            name, self.n(x, y), self.n(w, h), z, ' pixmap="%s"' % esc(art_path(art, self.size)) if art else ""))

    def head(self, right=True):
        """Pasek u gory z ikona i nazwa programu."""
        self.box(0, 0, 1280, 72, self.bar)
        self.pic("brand", 36, 10, 52, 52, 2, "brand")
        self.label("title", 98, 8, 560, 34, 24, bg=self.bar)
        self.label("sub", 98, 40, 560, 24, 15, MUTED, self.bar)
        if right:
            self.label("side", 660, 12, 584, 48, 18, MUTED, self.bar, halign="right")

    def keys(self):
        for i, (name, color) in enumerate(KEYS):
            self.label(name, 36 + i * 304, 614, 296, 28, 17, halign="center")
            self.box(36 + i * 304, 643, 296, 4, color)
        self.parts.append(banner.xml(self.k))

    def xml(self):
        return native('<screen position="center,center" size="%s" title="%s" backgroundColor="%s" flags="wfNoBorder">%s</screen>') % (
            self.n(1280, 720), esc(self.title), self.bg, "".join(self.parts))

    def create(self):
        """Po Screen.__init__: pola, o ktorych mowi wyglad."""
        for name, kind in self.widgets.items():
            self.screen[name] = Label("") if kind == "text" else Pixmap()
        self.ads = banner.Banner(self.screen, self.k)
        if "title" in self.widgets:
            self.screen["title"].setText(self.title)

    def art(self, name):
        if name not in self.images:
            path = name if name.startswith("/") else art_path(name, self.size)
            self.images[name] = LoadPixmap(native(path)) if os.path.exists(path) else None
        return self.images[name]

    def put(self, name, picture):
        widget = self.screen[name]
        data = self.art(picture) if picture else None
        if data is None or not getattr(widget, "instance", None):
            widget.hide()
        else:
            widget.instance.setPixmap(data)
            widget.show()

    def see(self, name, on):
        (self.screen[name].show if on else self.screen[name].hide)()

    def write(self, name, value, on=True):
        if on:
            self.screen[name].setText(native(value))
        self.see(name, on)

    def place(self, name, x, y, w, h):
        from enigma import ePoint, eSize
        widget = getattr(self.screen[name], "instance", None)
        if widget:
            widget.resize(eSize(max(1, int(round(w * self.k))), max(1, int(round(h * self.k)))))
            widget.move(ePoint(int(round(x * self.k)), int(round(y * self.k))))


class Tabs(object):
    """Zakladki: strzalki na boki zmieniaja je od razu."""

    def __init__(self, page, x, y, w, h, count, gap=8, chars=16):
        self.page, self.count, self.chars, self.names, self.index, self.focus, self.changed = page, count, chars, [], 0, False, None
        for i in range(count):
            at = x + i * (w + gap)
            page.pic("tb%d" % i, at, y, w, h, 1)
            page.label("tt%d" % i, at + 10, y + 5, w - 20, h - 10, 17, MUTED, CARD, "center")
            page.label("ta%d" % i, at + 10, y + 5, w - 20, h - 10, 17, DARK, page.accent, "center")

    def set(self, names):
        self.names = names[:self.count]
        self.index = min(self.index, max(0, len(self.names) - 1))
        self.draw()

    def step(self, by):
        old, self.index = self.index, max(0, min(len(self.names) - 1, self.index + by))
        self.draw()
        if old != self.index and self.changed:
            self.changed()

    def enter(self, on):
        self.focus = on
        self.draw()

    def draw(self):
        for i in range(self.count):
            on, have = i == self.index, i < len(self.names)
            self.page.put("tb%d" % i, ("tab-focus" if self.focus else "tab-on") if on and have else "tab" if have else "")
            name = cut(self.names[i], self.chars) if have else ""
            self.page.write("tt%d" % i, name, have and not on)
            self.page.write("ta%d" % i, name, have and on)


class Board(object):
    """Kafelki albo tabela. cells: (nazwa, "text"|"pic", x, y, w, h, czcionka, wyrownanie, kolory); view(wiersz) oddaje {nazwa: wartosc},
    a przy kilku kolorach (nr_koloru, tekst). Metody listy sa takie jak w Components.Sources.List."""

    def __init__(self, page, x, y, w, h, cols, rows, gx, gy, cells, view, clear=False, tabs=None, newbg=None):
        """newbg: (nazwa, kolor) pola na kolorowym tle, np. plakietka NOWE."""
        self.page, self.cols, self.rows, self.count, self.cells, self.view, self.tabs = page, cols, rows, cols * rows, cells, view, tabs
        self.list, self.index, self.first, self.shown, self.ready, self.onSelectionChanged = [], 0, -1, [None] * (cols * rows), False, []
        for i in range(self.count):
            cx, cy = x + i % cols * (w + gx), y + i // cols * (h + gy)
            page.pic("b%d" % i, cx, cy, w, h, 1)
            for name, kind, dx, dy, dw, dh, font, halign, colors in cells:
                if kind == "pic":
                    page.pic("%s%d" % (name, i), cx + dx, cy + dy, dw, dh)
                else:
                    for c, color in enumerate(colors):
                        page.label("%s%s%d" % (name, "abcdef"[c], i), cx + dx, cy + dy, dw, dh, font, color, newbg[1] if newbg and newbg[0] == name else CARD, halign, clear=clear)

    def setList(self, rows):
        self.list, self.first = rows, -1
        self.index = min(self.index, max(0, len(rows) - 1))
        self.draw()
        self.tell()

    def getCurrent(self):
        return self.list[self.index] if self.list else None

    def getIndex(self):
        return self.index

    def setIndex(self, i):
        self.index = max(0, min(i, len(self.list) - 1))
        self.draw()
        self.tell()

    def tell(self):
        for f in self.onSelectionChanged:
            f()

    def up(self):
        if self.tabs and self.tabs.focus:
            return
        if self.tabs and self.index < self.cols:
            self.tabs.enter(True)
            self.draw()
        elif self.index >= self.cols:
            self.setIndex(self.index - self.cols)

    def down(self):
        if self.tabs and self.tabs.focus:
            if self.list:
                self.tabs.enter(False)
                self.draw()
        elif self.index // self.cols < (len(self.list) - 1) // self.cols:
            self.setIndex(self.index + self.cols)

    def side(self, by):
        if self.tabs and self.tabs.focus:
            self.tabs.step(by)
        elif self.cols > 1:
            self.setIndex(self.index + by)
        else:
            self.setIndex(self.index + by * self.count)

    def left(self):
        self.side(-1)

    def right(self):
        self.side(1)

    def pageUp(self):
        self.setIndex(self.index - self.count)

    def pageDown(self):
        self.setIndex(self.index + self.count)

    def redraw(self):
        self.first = -1
        self.draw()

    def draw(self):
        if not self.ready:
            return
        first = self.index // self.count * self.count
        if first != self.first:
            self.first, self.shown = first, [None] * self.count
        lit = self.index - first if self.list and not (self.tabs and self.tabs.focus) else -1
        for i in range(self.count):
            row = self.list[first + i] if first + i < len(self.list) else None
            state = (row is not None, i == lit)
            if self.shown[i] == state:
                continue
            fresh = self.shown[i] is None
            self.shown[i] = state
            values = self.view(row) if row is not None else {}
            card = values.get("card", "row")
            self.page.put("b%d" % i, card + ("-on" if i == lit else "") if row is not None else "")
            if fresh:
                self.fill(i, values)

    def fill(self, i, values):
        for name, kind, _x, _y, _w, _h, _f, _a, colors in self.cells:
            value = values.get(name)
            if kind == "pic":
                self.page.put("%s%d" % (name, i), value)
                continue
            which, text = value if isinstance(value, tuple) else (0, value)
            for c in range(len(colors)):
                self.page.write("%s%s%d" % (name, "abcdef"[c], i), text or "", bool(text) and c == which)


def uni(value):
    return value.decode("utf-8", "replace") if isinstance(value, bytes) else value


def cut(value, chars):
    """Skraca do liczby znakow (nie bajtow) z wielokropkiem."""
    value = uni(value)
    return native(value[:chars - 1].rstrip() + uni("\xe2\x80\xa6" if str is bytes else "\u2026")) if len(value) > chars else native(value)
