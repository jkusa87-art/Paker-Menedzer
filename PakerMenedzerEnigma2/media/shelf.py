# -*- coding: utf-8 -*-
# SPDX-License-Identifier: GPL-3.0-or-later
"""Wyglad jak na Androidzie dla ekranow HD i wiekszych: radio - zakladki i kafelki stacji, IPTV i wideo - menu z boku i lista z logo.
Wszystko to zwykle pola Label i Pixmap z kryjacym tlem, wiec dziala na starych i nowych obrazach i nic nie przeswituje."""
from __future__ import absolute_import, division, unicode_literals
import os
from xml.sax.saxutils import escape

from Components.Label import Label
from Components.Pixmap import Pixmap
from Tools.LoadPixmap import LoadPixmap

from . import banner
from .core import native, text
from .paker import KEYS, make_timer
from .settings import ACCENT

BG, BAR, CARD, WHITE, MUTED, DARK = "#000d1526", "#0013203a", "#0018263f", "#00e8eef8", "#009fb0c8", "#000d1526"
UI = os.path.join(os.path.dirname(os.path.abspath(__file__)), "ui")
TILES = 10


class Plan(object):
    """Wymiary jak dla 1280x720; pozycje pol w kafelku sa wzgledem jego rogu."""
    def __init__(self, radio):
        self.radio = radio
        if radio:
            self.cols, self.rows, self.x, self.y, self.w, self.h, self.gx, self.gy = 4, 4, 36, 118, 293, 92, 12, 8
            self.logo, self.title, self.sub, self.star = (12, 10, 72, 72), (96, 14, 188, 32, 19), (96, 48, 160, 28, 15), (260, 50, 24, 24)
            self.nav, self.nx, self.ny, self.nw, self.nh, self.ngx, self.ngy, self.nchars = 6, 282, 14, 152, 44, 158, 0, 11
            self.chars, self.subchars, self.big = 18, 20, (96, 10, 188, 72, 19)
        else:
            self.cols, self.rows, self.x, self.y, self.w, self.h, self.gx, self.gy = 1, 8, 256, 120, 586, 56, 0, 4
            self.logo, self.title, self.sub, self.star = (10, 6, 64, 44), (86, 3, 456, 28, 20), (86, 29, 488, 20, 15), (550, 6, 24, 24)
            self.nav, self.nx, self.ny, self.nw, self.nh, self.ngx, self.ngy, self.nchars = 11, 16, 82, 208, 42, 0, 48, 17
            self.chars, self.subchars, self.big = 42, 60, (86, 6, 456, 44, 20)
        self.cells = self.cols * self.rows

    def cell(self, i):
        return self.x + i % self.cols * (self.w + self.gx), self.y + i // self.cols * (self.h + self.gy)


def build(app, width, height):
    p, k = Plan(app == "radio"), min(width / 1280.0, height / 720.0)
    size = "fhd" if k >= 1.4 else "hd"

    def xy(x, y):
        return "%d,%d" % (round(x * k), round(y * k))

    def label(name, x, y, w, h, font, fg=WHITE, bg=BG, valign="center", halign="left", z=2):
        return ('<widget name="%s" position="%s" size="%s" font="Regular;%d" foregroundColor="%s" backgroundColor="%s" transparent="0" valign="%s" halign="%s" zPosition="%d" />'
                % (name, xy(x, y), xy(w, h), max(12, round(font * k)), fg, bg, valign, halign, z))

    def pixmap(name, x, y, w, h, z=2, picture=""):
        return '<widget name="%s" position="%s" size="%s" zPosition="%d"%s alphatest="on" scale="1" />' % (
            name, xy(x, y), xy(w, h), z, ' pixmap="%s"' % escape(os.path.join(UI, "%s-%s.png" % (picture, size)), {'"': "&quot;"}) if picture else "")

    def box(x, y, w, h, color, z=-1):
        return '<eLabel position="%s" size="%s" backgroundColor="%s" zPosition="%d" />' % (xy(x, y), xy(w, h), color, z)
    out = ['<screen name="PakerMedia%s" position="center,center" size="%s" flags="wfNoBorder" backgroundColor="%s">' % (app, xy(1280, 720), BG),
           box(0, 0, 1280, 72, BAR), pixmap("brand", 36, 10, 52, 52, 2, "brand")]
    if p.radio:
        out += [label("headline", 98, 12, 178, 48, 21, bg=BAR), label("subtitle", 36, 82, 600, 34, 21), label("status", 640, 82, 470, 34, 17, MUTED, halign="right"),
                label("count", 1120, 82, 124, 34, 17, MUTED, halign="right"), box(0, 520, 1280, 88, BAR),
                label("detail_head", 36, 524, 580, 32, 21, ACCENT, BAR), label("detail", 36, 556, 580, 46, 16, MUTED, BAR, "top"),
                label("now_head", 640, 524, 604, 32, 17, MUTED, BAR), label("now", 640, 556, 604, 46, 21, WHITE, BAR, "top"), label("message", 36, 280, 1208, 100, 24, MUTED, halign="center", z=5)]
    else:
        out += [label("headline", 98, 12, 700, 48, 24, bg=BAR), label("clock", 1000, 12, 244, 48, 22, MUTED, BAR, halign="right"), box(0, 72, 240, 538, BAR),
                label("subtitle", 256, 80, 480, 36, 19), label("count", 740, 80, 102, 36, 17, MUTED, halign="right"), box(858, 80, 386, 526, CARD),
                pixmap("picture", 874, 362, 354, 200, 3), label("detail_head", 874, 90, 354, 60, 21, ACCENT, CARD), label("detail", 874, 156, 354, 200, 18, WHITE, CARD, "top"),
                label("status", 874, 566, 354, 38, 15, MUTED, CARD), label("message", 266, 240, 566, 200, 22, MUTED, halign="center", z=5)]
    for i in range(p.nav):
        x, y = p.nx + i * p.ngx, p.ny + i * p.ngy
        out += [pixmap("nb%d" % i, x, y, p.nw, p.nh, 1, "pill"), pixmap("ni%d" % i, x + 10, y + (p.nh - 24) // 2, 24, 24, 3),
                label("nt%d" % i, x + 42, y + 5, p.nw - 48, p.nh - 10, 18, WHITE, BAR), label("na%d" % i, x + 42, y + 5, p.nw - 48, p.nh - 10, 18, DARK, ACCENT)]
    for i in range(p.cells):
        x, y = p.cell(i)

        def at(spec):
            return (x + spec[0], y + spec[1]) + spec[2:]
        out += [pixmap("cb%d" % i, x, y, p.w, p.h, 1), pixmap("cl%d" % i, *at(p.logo)), pixmap("cs%d" % i, *at(p.star)),
                label("ct%d" % i, *(at(p.title) + (WHITE, CARD))), label("cu%d" % i, *(at(p.sub) + (MUTED, CARD))), label("cv%d" % i, *(at(p.big) + (WHITE, CARD)))]
        if p.radio:
            out.append(label("cn%d" % i, *(at((p.logo[0] + 6, p.logo[1] + 18, 60, 36, 24)) + (WHITE, CARD, "center", "center", 4))).replace('transparent="0"', 'transparent="1"'))
        else:
            out += [label("cn%d" % i, *(at((p.logo[0] + 4, p.logo[1] + 6, 56, 32, 20)) + (WHITE, CARD, "center", "center", 4))).replace('transparent="0"', 'transparent="1"'),
                    label("cp%d" % i, x + p.title[0], y + 51, 480, 3, 12, ACCENT, ACCENT)]
    for i, (name, color) in enumerate(KEYS):
        out += [label(name, 36 + i * 304, 614, 296, 26, 17, halign="center"), box(36 + i * 304, 641, 296, 4, color)]
    out.append(label("footer", 36, 647, 1208, 20, 13, MUTED))
    out.append(banner.xml(k))
    return "".join(out) + "</screen>"


class Decoder(object):
    """Jeden dekoder obrazkow i kolejka: logo wczytuja sie po jednym, wiec ekran sie nie zacina."""
    def __init__(self):
        self.loader, self.link, self.jobs, self.job = None, None, [], None
        self.timer = make_timer(self, self.finish)

    def add(self, path, w, h, color, done):
        self.jobs.append((path, w, h, color, done))
        self.run()

    def run(self):
        while self.job is None and self.jobs:
            self.job = self.jobs.pop(0)
            path, w, h, color, _done = self.job
            try:
                from enigma import ePicLoad
                if self.loader is None:
                    self.loader = ePicLoad()
                    try:
                        self.loader.PictureData.get().append(self.finish)
                    except AttributeError:   # DreamOS
                        self.link = self.loader.PictureData.connect(self.finish)
                self.loader.setPara((w, h, 1, 1, False, 1, native(color)))
                self.timer.start(8000, True)   # uszkodzony obrazek nie moze zatrzymac kolejki
                if self.loader.startDecode(native(path)):
                    self.finish()
            except Exception as e:
                print("[Paker] obrazek: %s" % e)
                self.job = None

    def finish(self, info=None):
        self.timer.stop()
        job, self.job = self.job, None
        if job is None:
            return
        try:
            data = self.loader.getData() if info is not None else None
            if data is not None:
                job[4](data)
        except Exception as e:
            print("[Paker] obrazek: %s" % e)
        self.run()

    def close(self):
        self.timer.stop()
        self.jobs, self.job = [], None
        if self.loader is not None:
            try:
                self.loader.PictureData.get().remove(self.finish)
            except (AttributeError, ValueError):
                pass
            self.loader, self.link = None, None


class Shelf(object):
    """Lista na ekranie z takimi samymi metodami jak MenuList. W IPTV i wideo ekran glowny to menu z boku, a reszta poziomow to lista."""
    def __init__(self, screen, app, scale, cell, fetch, logos):
        self.screen, self.plan, self.scale = screen, Plan(app == "radio"), scale
        self.cell, self.fetch, self.logos = cell, fetch, logos   # (wiersz) -> opis kafelka, (adres, wynik), czy pokazywac logo
        self.size = "fhd" if scale >= 1.4 else "hd"
        self.rows, self.index, self.page, self.home, self.onSelectionChanged = [], 0, -1, False, []
        self.nav, self.focus, self.active, self.nav_index, self.ready = [], "grid", -1, 0, False
        self.shown, self.cache, self.images, self.queue, self.loading, self.lit = {}, {}, {}, [], 0, None
        self.decoder = Decoder()
        p = self.plan
        for i in range(p.nav):
            screen["nb%d" % i], screen["ni%d" % i], screen["nt%d" % i], screen["na%d" % i] = Pixmap(), Pixmap(), Label(""), Label("")
        for i in range(p.cells):
            for n in ("cb", "cl", "cs"):
                screen[n + "%d" % i] = Pixmap()
            for n in ("ct", "cu", "cv", "cn") + (() if p.radio else ("cp",)):
                screen[n + "%d" % i] = Label("")
        self.ads = banner.Banner(screen, scale)
        for n in ("count", "message") + (("now_head", "now") if p.radio else ("clock",)):
            screen[n] = Label("")

    # to samo co MenuList
    def setList(self, rows):
        self.rows, self.index, self.page = rows, 0, -1
        if not rows:
            self.draw()

    def getSelectedIndex(self):
        return self.index

    def moveToIndex(self, i):
        if not self.rows:
            return
        self.index = max(0, min(i, len(self.rows) - 1))
        self.draw()
        for f in self.onSelectionChanged:
            f()

    def step(self, by):
        if self.rows:
            self.moveToIndex(self.index + by)

    def pageUp(self):
        self.step(-self.plan.cells)

    def pageDown(self):
        self.step(self.plan.cells)

    # klawisze
    def side(self):
        """Czy pilot chodzi teraz po menu, a nie po liscie."""
        return self.focus == "nav" and not self.home and bool(self.nav)

    def to_nav(self):
        if self.nav:
            self.focus, self.nav_index = "nav", max(0, self.active)
            self.draw()

    def to_grid(self):
        self.focus = "grid"
        self.draw()

    def nav_step(self, by):
        self.nav_index = max(0, min(len(self.nav) - 1, self.nav_index + by))
        self.draw_nav()

    def up(self):
        if self.side():
            if not self.plan.radio:
                self.nav_step(-1)
        elif self.plan.radio and self.index < self.plan.cols:
            self.to_nav()
        elif self.index == 0 and self.rows:
            self.moveToIndex(len(self.rows) - 1)
        else:
            self.step(-self.plan.cols)

    def down(self):
        if self.side():
            if self.plan.radio:
                if self.rows:
                    self.to_grid()
            else:
                self.nav_step(1)
        elif not self.plan.radio and self.rows and self.index == len(self.rows) - 1:
            self.moveToIndex(0)
        elif self.plan.radio and self.index // self.plan.cols == (len(self.rows) - 1) // self.plan.cols:
            pass
        else:
            self.step(self.plan.cols)

    # rysowanie
    def art(self, name):
        if name not in self.images:
            path = os.path.join(UI, "%s-%s.png" % (name, self.size))
            self.images[name] = LoadPixmap(native(path)) if os.path.exists(path) else None
        return self.images[name]

    def put(self, name, picture):
        """Obrazek w polu; pole tylko pokazujemy i chowamy, wiec tlo zostaje kryjace."""
        widget = self.screen[name]
        if picture is None or not getattr(widget, "instance", None):
            widget.hide()
            return
        widget.instance.setPixmap(picture)
        widget.show()

    def write(self, name, value):
        value = native(value)
        if self.shown.get(name) != value:
            self.shown[name] = value
            self.screen[name].setText(value)

    def see(self, name, on):
        (self.screen[name].show if on else self.screen[name].hide)()

    def message(self, value):
        self.write("message", value)
        self.see("message", bool(value))

    def set_nav(self, rows, active):
        self.nav, self.active = rows[:self.plan.nav] if self.plan.radio else rows, active

    def draw_nav(self):
        if not self.ready:
            return
        p = self.plan
        lit = self.index if self.home else self.nav_index if self.side() else self.active
        first = max(0, min(lit - p.nav + 2, len(self.nav) - p.nav)) if len(self.nav) > p.nav else 0
        for i in range(p.nav):
            row = self.nav[first + i] if first + i < len(self.nav) else None
            on = row is not None and first + i == lit
            self.see("nb%d" % i, on)
            self.put("ni%d" % i, self.art("nav-%s%s" % (row["icon"], "-on" if on else "")) if row else None)
            for name, show in (("nt%d" % i, row is not None and not on), ("na%d" % i, on)):
                if show:
                    self.write(name, row["short"][:p.nchars - 1].rstrip() + "…" if len(row["short"]) > p.nchars else row["short"])
                self.see(name, show)

    def draw(self):
        if not self.ready:
            return
        p = self.plan
        rows = [] if self.home else self.rows
        page = self.index // p.cells if rows else 0
        self.draw_nav()
        lit = self.index % p.cells if rows and not self.side() else None
        if page != self.page:
            self.page, self.queue, self.lit = page, [], None
            for i in range(p.cells):
                n = page * p.cells + i
                self.draw_cell(i, rows[n] if n < len(rows) else None, i == lit)
            self.pump()
        elif lit != self.lit:
            for i in (self.lit, lit):
                if i is not None:
                    self.put("cb%d" % i, self.art("card-on" if i == lit else "card"))
        self.lit = lit
        self.write("count", "%d / %d" % (self.index + 1, len(rows)) if rows else "")

    def redraw(self):
        """Po doczytaniu przewodnika: te same wiersze, nowe opisy."""
        if self.page >= 0 and not self.home:
            self.page = -1
            self.draw()

    def draw_cell(self, i, row, on):
        info = self.cell(row) if row is not None else None
        self.put("cb%d" % i, self.art("card-on" if on else "card") if info else None)
        pair = info is not None and bool(info["sub"])
        for n, on_ in (("ct", pair), ("cu", pair), ("cv", info is not None and not pair)):   # bez drugiego wiersza nazwa ma cale pole
            self.see(n + "%d" % i, on_)
        if info is None:
            for n in ("cl", "cs", "cn") + (() if self.plan.radio else ("cp",)):
                self.see(n + "%d" % i, False)
            self.screen_url(i, "")
            return
        if pair:
            self.write("ct%d" % i, cut(info["title"], self.plan.chars))
            self.write("cu%d" % i, cut(info["sub"], self.plan.subchars))
        else:
            self.write("cv%d" % i, cut(info["title"], self.plan.chars * 2 - 4 if self.plan.radio else self.plan.chars))
        self.put("cs%d" % i, self.art("star") if info.get("star") else None)
        if not self.plan.radio:
            part = info.get("part")
            bar = self.screen["cp%d" % i]
            if part is not None and getattr(bar, "instance", None):
                from enigma import eSize
                bar.instance.resize(eSize(max(1, int(480 * self.scale * part)), max(2, int(3 * self.scale))))
            self.see("cp%d" % i, part is not None)
        url = info.get("logo") or ""
        self.screen_url(i, url)
        ready = self.cache.get(url) if url else None
        self.letters(i, info, ready is None)
        if ready is not None:
            self.picture(i, ready)
        elif url and url not in self.cache and self.logos():
            self.queue.append(url)

    def screen_url(self, i, url):
        self.shown["url%d" % i] = url

    def letters(self, i, info, on):
        """Zamiast logo: ikona albo kolorowe pole z inicjalami, jak na Androidzie."""
        widget = getattr(self.screen["cl%d" % i], "instance", None)
        if on and widget is not None:
            self.place(i, None)
        word = "" if info.get("icon") else initials(info["name"])
        if on:
            self.put("cl%d" % i, self.art("icon-%s" % info["icon"] if info.get("icon") else "tile-%d" % tile(info["name"])))
            self.write("cn%d" % i, word)
        self.see("cn%d" % i, on and bool(word))

    def place(self, i, size):
        """Logo ma rozne proporcje: srodkujemy je w polu."""
        from enigma import ePoint, eSize
        x, y = self.plan.cell(i)
        x, y, w, h = [int(round(v * self.scale)) for v in (x + self.plan.logo[0], y + self.plan.logo[1], self.plan.logo[2], self.plan.logo[3])]
        sw, sh = size or (w, h)
        self.screen["cl%d" % i].instance.resize(eSize(min(w, sw), min(h, sh)))
        self.screen["cl%d" % i].instance.move(ePoint(x + max(0, w - sw) // 2, y + max(0, h - sh) // 2))

    def picture(self, i, data):
        if getattr(self.screen["cl%d" % i], "instance", None):
            self.see("cl%d" % i, False)
            self.place(i, (data.size().width(), data.size().height()))
            self.put("cl%d" % i, data)
            self.see("cn%d" % i, False)

    def pump(self):
        """Najwyzej trzy logo pobierane naraz i tylko dla widocznej strony."""
        while self.queue and self.loading < 3:
            url = self.queue.pop(0)
            if url in self.cache:
                continue
            if len(self.cache) > 80:
                self.cache.clear()
            self.cache[url] = None
            self.loading += 1
            self.fetch(url, lambda path, url=url: self.fetched(url, path))

    def fetched(self, url, path):
        self.loading -= 1
        if path:
            w, h = [int(round(v * self.scale)) for v in self.plan.logo[2:]]
            self.decoder.add(path, w, h, CARD, lambda data: self.decoded(url, data))
        self.pump()

    def decoded(self, url, data):
        self.cache[url] = data
        for i in range(self.plan.cells):
            if self.shown.get("url%d" % i) == url:
                self.picture(i, data)

    def close(self):
        self.ready, self.queue = False, []
        self.decoder.close()


def cut(value, chars):
    value = " ".join(text(value).split())
    return value[:chars - 1].rstrip(" ,.;:-") + "…" if len(value) > chars else value


def initials(name):
    words = [w for w in "".join(c if c.isalnum() else " " for c in text(name)).split() if w]
    return ((words[0][0] + words[1][0]) if len(words) > 1 else words[0][:2] if words else "?").upper()


def tile(name):
    return sum(ord(c) * (i + 1) for i, c in enumerate(text(name))) % TILES
