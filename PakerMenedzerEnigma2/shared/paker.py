# -*- coding: utf-8 -*-
# Wspolna czesc wtyczek Paker na dekodery Enigma2 (Python 2.7 i 3). build.py kopiuje ten plik do kazdej wtyczki.
from __future__ import absolute_import
import json
import os
import tempfile
import threading

from enigma import eTimer, getDesktop
from Components.Language import language

BG, PANEL, ROW, TEXT, DIM, ACCENT = "#00101a26", "#00182636", "#00294664", "#00ffffff", "#00a9b8c6", "#00f08a24"
KEYS = (("red", "#00c03030"), ("green", "#0030a030"), ("yellow", "#00c0a020"), ("blue", "#003060c0"))


def native(s):
    # Python 2: enigma2 oczekuje bajtow UTF-8, Python 3: zwyklego napisu
    if isinstance(s, str):
        return s
    return s.decode("utf-8", "replace") if isinstance(s, bytes) else s.encode("utf-8")


def lang():
    try:
        return language.getLanguage()[:2]
    except Exception:
        return "en"


def pick(d):
    """Tekst w jezyku dekodera, a gdy go nie ma - po angielsku."""
    return native(d.get(lang()) or d.get("en") or "") if isinstance(d, dict) else native(d or "")


def plugin_icon():
    """Ikona w przegladarce wtyczek. Nowsze obrazy skaluja ja do skory (ostra jest wieksza), starsze by ja uciely - dla nich 100x40."""
    try:
        from Components import PluginList
        if hasattr(PluginList, "BT_SCALE"):
            return "plugin-hd.png"
    except Exception:
        pass
    return "plugin.png"


def descriptor(weight, **values):
    """Wpis w przegladarce wtyczek. Waga ustawia programy Paker obok siebie, na gorze i zawsze w tej samej kolejnosci."""
    from Plugins.Plugin import PluginDescriptor
    try:
        return PluginDescriptor(weight=weight, **values)
    except TypeError:   # obraz bez wag
        return PluginDescriptor(**values)


def make_timer(owner, fnc):
    t = eTimer()
    try:
        t.callback.append(fnc)
    except AttributeError:  # DreamOS
        owner.timer_connections = getattr(owner, "timer_connections", [])
        owner.timer_connections.append(t.timeout.connect(fnc))
    return t


def read_json(path, default):
    try:
        with open(path) as f:
            v = json.load(f)
        return v if isinstance(v, type(default)) else default
    except (IOError, OSError, ValueError):
        return default


def save_json(path, value):
    fd, tmp = tempfile.mkstemp(prefix=".paker-", dir=os.path.dirname(path))
    try:
        with os.fdopen(fd, "w") as f:
            json.dump(value, f)
        os.rename(tmp, path)
    finally:
        if os.path.exists(tmp):
            os.unlink(tmp)


class Task(object):
    """Praca w tle; wynik i postep wracaja do glownego watku (tylko on moze ruszac ekran)."""

    def __init__(self, work, done, progress=None):
        self.work, self.done, self.progress = work, done, progress
        self.cancelled, self.finished, self.result, self.error = False, False, None, None
        self.news, self.lock = [], threading.Lock()
        self.timer = make_timer(self, self.poll)
        self.thread = threading.Thread(target=self.run)
        self.thread.daemon = True
        self.thread.start()
        self.timer.start(200, False)

    def emit(self, item):
        with self.lock:
            self.news.append(item)

    def run(self):
        try:
            self.result = self.work(self)
        except Exception as e:
            self.error = e
        self.finished = True

    def poll(self):
        finished = self.finished
        with self.lock:
            news, self.news = self.news, []
        if self.cancelled:
            self.timer.stop()
            return
        if news and self.progress:
            self.progress(news)
        if finished:
            self.timer.stop()
            self.done(self.result, self.error)

    def cancel(self):
        self.cancelled = True
        self.timer.stop()


def esc(s):
    return s.replace("&", "&amp;").replace("<", "&lt;").replace('"', "&quot;")


class Skin(object):
    """Wspolny wyglad. Wymiary podajemy jak dla 1280x720; przeliczaja sie na SD, HD, Full HD i 4K."""
    W, H = 1160, 640

    def __init__(self, title):
        d = getDesktop(0).size()
        self.k = min(d.width() / 1280.0, d.height() / 720.0)
        self.title, self.parts = title, []

    def n(self, *a):
        return ",".join(str(int(x * self.k)) for x in a)

    def box(self, x, y, w, h, color):
        self.parts.append('<eLabel position="%s" size="%s" backgroundColor="%s" zPosition="-1"/>' % (self.n(x, y), self.n(w, h), color))

    def label(self, name, x, y, w, h, font, color=TEXT, back=BG, extra=""):
        self.parts.append('<widget name="%s" position="%s" size="%s" font="Regular;%s" foregroundColor="%s" backgroundColor="%s" %s/>' % (
            name, self.n(x, y), self.n(w, h), self.n(font), color, back, extra))

    def listbox(self, x, y, w, h, row, fonts, cells):
        """cells: (typ, x, y, w, h, nr_czcionki, wyrownanie, kolor); tekst nr i to pole i+1 elementu listy."""
        out = []
        for i, (kind, cx, cy, cw, ch, font, align, color) in enumerate(cells):
            pos = "pos=(%s),size=(%s)" % (self.n(cx, cy), self.n(cw, ch))
            if kind == "png":
                out.append("MultiContentEntryPixmapAlphaTest(%s,png=%d)" % (pos, i + 1))
            else:
                c = "0x%06x" % int(color[3:], 16)
                out.append("MultiContentEntryText(%s,font=%d,flags=RT_HALIGN_%s|RT_VALIGN_CENTER,text=%d,color=%s,color_sel=%s)" % (pos, font, align, i + 1, c, c))
        self.parts.append(
            '<widget source="list" render="Listbox" position="%s" size="%s" backgroundColor="%s" backgroundColorSelected="%s" scrollbarMode="showOnDemand">'
            '<convert type="TemplatedMultiContent">{"template":[%s],"fonts":[%s],"itemHeight":%s}</convert></widget>' % (
                self.n(x, y), self.n(w, h), PANEL, ROW, ",".join(out),
                ",".join('gFont("Regular",%s)' % self.n(f) for f in fonts), self.n(row)))

    def frame(self, keys=("red", "green", "yellow", "blue")):
        """Naglowek i kolorowe przyciski jak na pilocie."""
        self.box(0, 0, self.W, 6, ACCENT)
        self.label("title", 30, 20, 800, 46, 32, extra='valign="center"')
        self.label("side", 830, 20, 300, 46, 20, DIM, extra='valign="center" halign="right"')
        self.label("state", 30, 540, 1100, 32, 20, DIM, extra='valign="center"')
        for i, (name, color) in enumerate(KEYS):
            if name in keys:
                self.box(30 + i * 280, 620, 260, 5, color)
            self.label(name, 30 + i * 280, 580, 260, 38, 20, extra='valign="center" halign="center"')

    def xml(self):
        return '<screen position="center,center" size="%s" title="%s" backgroundColor="%s" flags="wfNoBorder">%s</screen>' % (
            self.n(self.W, self.H), esc(self.title), BG, "".join(self.parts))
