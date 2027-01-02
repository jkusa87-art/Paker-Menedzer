# -*- coding: utf-8 -*-
# SPDX-License-Identifier: GPL-3.0-or-later
"""Radio, IPTV i Cale Twoje Wideo by Paker na dekodery Enigma2 (Python 2.7 i 3). Jeden kod, trzy programy: rozni je settings.py."""
from __future__ import absolute_import, unicode_literals
import os
import random
import re
import sys
import threading
import time
try:
    import queue
except ImportError:
    import Queue as queue
from xml.sax.saxutils import escape

from Components.ActionMap import ActionMap, NumberActionMap
from Components.Label import Label
from Components.MenuList import MenuList
from Components.Pixmap import Pixmap
from Plugins.Plugin import PluginDescriptor
from Screens.ChoiceBox import ChoiceBox
from Screens.MessageBox import MessageBox
from Screens.Screen import Screen
from Screens.VirtualKeyBoard import VirtualKeyBoard
from enigma import eServiceReference, getDesktop

from . import core, iptv, music, radio, shelf, subscreen, youtube
from .form import PakerForm
from .paker import BG, KEYS, PANEL, ROW, descriptor, lang, make_timer, pick, plugin_icon
from .settings import ACCENT, APP, NAMES, PACKAGE, VERSION
from .tasks import RECORDER, picture
from .texts import CODES, T
from .update import Shell, Updater, _ as update_text

TEXT, MUTED = "#00ffffff", "#00a9b8c6"
STATE = "/etc/enigma2/%s.json" % PACKAGE
SERVICEAPP = "/usr/lib/enigma2/python/Plugins/SystemPlugins/ServiceApp"
EXTEPLAYER = "/usr/bin/exteplayer3"
YOUTUBE = "/usr/lib/enigma2/python/Plugins/Extensions/YouTube"
YOUTUBE_CMD = "opkg update; opkg install enigma2-plugin-extensions-youtube"
EXTE_CMD = "opkg update; opkg install exteplayer3 enigma2-plugin-systemplugins-serviceapp"
PAUSES = (2, 2, 5, 10, 15, 20, 30, 30, 30, 30)   # System Stabilnego Obrazu: przerwy (s) przed kolejnymi probami
STALL, NO_START, STEADY = 12, 25, 60             # s bez ruchu obrazu / bez startu / dobrego obrazu, po ktorym liczymy proby od nowa
MOVING = set()                                   # odtwarzacze, ktore na tym dekoderze podaja pozycje obrazu na zywo
LOCAL = ("/media", "/mnt", "/hdd")


def _(key, **kw):
    value = core.text(pick(dict(zip(CODES, T[key]))))
    for k, v in kw.items():
        value = value.replace("{%s}" % k, core.text(v))
    return value


TITLE = core.text(pick(NAMES))


def country():
    """Kraj z ustawien dekodera, np. pl_PL -> PL."""
    try:
        from Components.Language import language
        code = language.getLanguage()[3:5].upper()
    except Exception:
        code = ""
    return core.text(code) if len(code) == 2 and code.isalpha() else {"pl": "PL", "de": "DE", "cs": "CZ", "sk": "SK", "uk": "UA"}.get(core.text(lang()), "GB")


def site(url):
    """Nazwa serwera z adresu, bez loginu i portu."""
    return re.sub(r"^[^@/]*@", "", url.split("://", 1)[1]).split("/")[0].split(":")[0].lower() if "://" in url else ""


def fit(value, chars, lines):
    """Tyle calych linii, ile miesci pole; reszta to wielokropek zamiast liter ucietych w polowie."""
    out = []
    for part in core.text(value).split("\n"):
        now, wide = "", 0
        for word in re.findall(r"[\u2e80-\uffff]|[^\s\u2e80-\uffff]+\s*|\s+", part):
            size = sum(2 if c >= "\u2e80" else 1 for c in word.rstrip())
            if now and wide + size > chars:
                out.append(now.rstrip())
                now, wide = "", 0
            now += word
            wide += size + len(word) - len(word.rstrip())
        out.append(now.rstrip())
    if len(out) <= lines:
        return core.text(value)
    out = out[:lines]
    out[-1] = out[-1][:chars - 1].rstrip(" ,.;:-") + "…"
    return "\n".join(out)


def filesize(n):
    return "" if not n else "%.1f GB" % (n / 1073741824.0) if n >= 1073741824 else "%d MB" % (n // 1048576 + 1)


def clock(stamp):
    return core.text(time.strftime(core.native("%H:%M"), time.localtime(stamp)))


def length(seconds):
    return "%d:%02d:%02d" % (seconds // 3600, seconds // 60 % 60, seconds % 60) if seconds >= 3600 else "%d:%02d" % (seconds // 60, seconds % 60)


def make_label(value):
    return Label(core.native(value))


def choice_rows(rows):
    return [(core.native(label), value) for label, value in rows]


def current_service(nav):
    for method in ("getCurrentlyPlayingServiceOrGroup", "getCurrentlyPlayingServiceReference"):
        getter = getattr(nav, method, None)
        if getter:
            ref = getter()
            if ref is not None:
                return ref
    return getattr(nav, "currentlyPlayingServiceReference", None)


def build_skin(width, height):
    if width <= 800:
        return build_sd_skin(width, height)

    return shelf.build(APP, width, height)


def build_sd_skin(width, height):
    # A single large list, no cramped two-column layout on SD sets.
    scale = min(width / 720.0, height / 576.0)
    def xy(x, y):
        return "%d,%d" % (round(x * scale), round(y * scale))
    def label(name, x, y, w, h, size, fg=TEXT, bg=BG, valign="center", extra=""):
        return ('<widget name="%s" position="%s" size="%s" font="Regular;%d" foregroundColor="%s"'
                ' backgroundColor="%s" transparent="0" valign="%s"%s />'
                % (name, xy(x, y), xy(w, h), max(12, int(round(size * scale))), fg, bg, valign, extra))
    def box(x, y, w, h, color):
        return '<eLabel position="%s" size="%s" backgroundColor="%s" zPosition="-1" />' % (xy(x, y), xy(w, h), color)
    out = ['<screen name="PakerMediaSD%s" position="center,center" size="%s" flags="wfNoBorder" backgroundColor="%s">' %
           (APP, xy(680, 536), BG)]
    icon = os.path.join(os.path.dirname(__file__), "brand-sd.png")
    out.append('<widget name="brand" position="%s" size="%s" pixmap="%s" alphatest="blend" scale="1" />' %
               (xy(14, 8), xy(48, 48), escape(icon, {'"': '&quot;'})))
    out += [label("headline", 72, 4, 594, 32, 24),
            label("subtitle", 72, 36, 594, 22, 16, MUTED),
            '<widget name="items" position="%s" size="%s" font="Regular;%d" itemHeight="%d" valign="center" scrollbarMode="showOnDemand" backgroundColor="%s" foregroundColor="%s" backgroundColorSelected="%s" foregroundColorSelected="#ffffff" />' %
            (xy(14, 64), xy(652, 326), max(14, int(round(22 * scale))), max(24, int(round(32 * scale))), PANEL, TEXT, ROW),
            box(0, 0, 680, 4, ACCENT),
            label("detail_head", 14, 394, 652, 22, 17, ACCENT),
            label("detail", 14, 417, 652, 32, 17),
            label("status", 14, 450, 652, 26, 16, MUTED)]
    for i, (name, color) in enumerate(KEYS):
        out += [label(name, 14 + i * 164, 480, 158, 26, 16, extra=' halign="center"'), box(14 + i * 164, 508, 158, 4, color)]
    out.append(label("footer", 14, 515, 652, 18, 14, MUTED))
    return "".join(out) + "</screen>"


def build_bar_skin(width, height):
    """Pasek na dole obrazu: numer i nazwa kanalu, co leci teraz i potem."""
    k = min(width / 1280.0, height / 720.0)

    def xy(x, y):
        return "%d,%d" % (int(x * k), int(y * k))
    row = '<widget name="%s" position="%s" size="%s" font="Regular;%d" foregroundColor="%s" backgroundColor="%s" valign="center" />'
    return "".join((
        '<screen name="PakerBar" position="%d,%d" size="%s" flags="wfNoBorder" backgroundColor="%s">' % ((width - int(1100 * k)) // 2, height - int(190 * k), xy(1100, 140), BG),
        '<eLabel position="0,0" size="%s" backgroundColor="%s" />' % (xy(1100, 4), ACCENT),
        row % ("name", xy(24, 10), xy(1052, 44), max(16, int(30 * k)), TEXT, BG),
        row % ("now", xy(24, 56), xy(1052, 36), max(14, int(23 * k)), TEXT, BG),
        row % ("next", xy(24, 94), xy(1052, 34), max(13, int(20 * k)), MUTED, BG), "</screen>"))


class PakerBar(Screen):
    def __init__(self, session):
        size = getDesktop(0).size()
        self.skin = core.native(build_bar_skin(size.width(), size.height()))
        Screen.__init__(self, session)
        for name in ("name", "now", "next"):
            self[name] = Label("")

    def fill(self, name, now="", after=""):
        for key, value in (("name", name), ("now", now), ("next", after)):
            self[key].setText(core.native(value))


def player_class():
    """Odtwarzacz systemowy (dzwiek, napisy, przewijanie, nagrywanie dekodera), ale bez pytan o liste nagran i usuwanie pliku.
    W IPTV gora/dol i CH+/CH- zmieniaja kanal, a cyfry wybieraja numer."""
    from Screens.InfoBar import MoviePlayer

    class PakerPlayer(MoviePlayer):
        ENABLE_RESUME_SUPPORT = False   # o wznowienie pytamy sami, tak samo na kazdym obrazie

        def __init__(self, session, service, host):
            self.host, self.bar, self.left_player, self.digits, self.tries, self.seek_left = host, None, False, "", 0, 0
            self.tried, self.waits, self.pounder = time.time(), False, None
            self.guard_reset()
            self.paker_subs = None
            MoviePlayer.__init__(self, session, service)
            self.skinName = "MoviePlayer"
            self.bar_timer = make_timer(self, self.bar_hide)
            self.seek_timer = make_timer(self, self.seek_start)
            self.retry_timer = make_timer(self, self.retry)
            self.digit_timer = make_timer(self, self.digits_done)
            self.guard_timer = make_timer(self, self.guard)
            if host.live or host.audio:   # przy muzyce pasek zostaje na ekranie, bo nie ma obrazu
                if host.guarded:
                    self.guard_timer.start(3000, False)
                    self.pounder_hold()
                self["PakerZap"] = ActionMap([core.native("ChannelSelectBaseActions")], {"nextBouquet": lambda: self.paker_zap(1), "prevBouquet": lambda: self.paker_zap(-1)}, -3)
                self["PakerNumbers"] = NumberActionMap([core.native("NumberActions")], dict((core.native(str(n)), self.digit) for n in range(10)), -3)
                self["PakerInfo"] = ActionMap([core.native("EPGSelectActions")], {"info": self.bar_show}, -3)
                self.bar = session.instantiateDialog(PakerBar)
                self.onLayoutFinish.append(self.bar_show)
            if not host.live and not host.audio:
                self.paker_subs = subscreen.Reader(self, _, host.screen.option, host.screen.keep_option)
                self["PakerSubsKey"] = ActionMap([core.native("InfobarTeletextActions")], {"startTeletext": self.paker_text}, -3)   # nie kazdy pilot ma SUBTITLE
                self.onLayoutFinish.append(lambda: self.paker_subs.start(self.host.row()["url"]))
            if not host.live and host.resume_at:
                self.seek_left = 20
                self.seek_timer.start(700, False)
            self.onClose.append(self.paker_cleanup)

        def paker_cleanup(self):
            for t in (self.bar_timer, self.seek_timer, self.retry_timer, self.digit_timer, self.guard_timer):
                t.stop()
            if self.paker_subs is not None:
                self.paker_subs.off()
            if self.pounder is not None:
                self.pounder.ENABLE, self.pounder = True, None
            if self.bar is not None:
                self.session.deleteDialog(self.bar)
                self.bar = None

        # napisy: z pliku pokazujemy sami, wbudowane w film - system
        def subtitleSelection(self):
            show = getattr(super(PakerPlayer, self), "subtitleSelection", lambda: 0)
            if self.paker_subs is None or not self.paker_subs.video:
                return show()
            self.paker_subs.menu(show)

        def getCurrentServiceSubtitle(self):
            if self.paker_subs is not None and self.paker_subs.mute:
                return subscreen.Silent()   # inaczej system wlaczylby drugie napisy na nasze
            return super(PakerPlayer, self).getCurrentServiceSubtitle()

        def paker_text(self):
            if core.text(self.host.row()["url"]).lower().endswith((".ts", ".m2ts")):
                return 0   # nagranie z telewizji ma prawdziwa telegazete
            return self.subtitleSelection()

        # wyjscie i koniec pliku
        def leavePlayer(self):
            self.handleLeave("quit")

        def leavePlayerOnExit(self):
            self.handleLeave("quit")

        def handleLeave(self, how):
            if self.left_player:
                return
            self.left_player = self.is_closing = True
            self.host.position(self.paker_position())
            self.close()

        def paker_position(self):
            try:
                seek = self.session.nav.getCurrentService().seek()
                at, all_ = seek.getPlayPosition(), seek.getLength()
                return (at[1] // 90000 if not at[0] else 0, all_[1] // 90000 if not all_[0] else 0)
            except Exception:
                return (0, 0)

        def seek_start(self):
            """Przewiniecie do miejsca, w ktorym skonczono; dopiero gdy odtwarzacz zna dlugosc filmu."""
            self.seek_left -= 1
            if self.paker_position()[1] > 0 or self.seek_left <= 0:
                self.seek_timer.stop()
                try:
                    self.session.nav.getCurrentService().seek().seekTo(int(self.host.resume_at) * 90000)
                except Exception:
                    pass

        def doEofInternal(self, playing):
            if not self.execing or self.left_player:
                return
            if self.host.live:   # serwer zerwal polaczenie
                if self.again():
                    return
            elif playing:
                self.host.position((0, 0))   # obejrzane do konca
                row = self.host.after()
                if row:
                    self.host.resolve(row, self.paker_play)
                    return
            if playing or self.host.live:
                self.handleLeave("eof")

        def again(self):
            """Nastepna proba po przerwie; False, gdy proby sie skonczyly."""
            if self.retrying:
                return True
            if time.time() - self.tried > STEADY:
                self.tries = 0
            limit = len(PAUSES) if self.host.guarded else 3
            if self.tries >= limit:
                return False
            self.tries, self.retrying = self.tries + 1, True
            if self.host.guarded:
                self.session.nav.stopService()   # wiele kont pozwala na jedno polaczenie: stare zamykamy przed nowym
                if self.tries > 1:
                    self.cur_service = self.host.spare(self.cur_service)
            if self.bar is not None:
                self.bar_timer.stop()
                self.bar.fill(self.host.bar()[0], _("retry", n=self.tries).replace("/3", "/%d" % limit), self.host.player_name(self.cur_service) if self.tries > 1 else "")
                self.bar.show()
            self.retry_timer.start(PAUSES[self.tries - 1] * 1000 if self.host.guarded else 2000, True)
            return True

        def retry(self):
            self.retry_timer.stop()
            if self.left_player:
                return
            self.guard_reset()
            self.tried = time.time()
            self.bar_timer.start(5000, True)
            if self.host.guarded and self.host.row()["url"].startswith("stalker:"):   # portal wydaje adres tylko na jedno wlaczenie
                self.waits, kind = True, self.host.kind(self.cur_service)
                self.host.resolve(self.host.row(), lambda ref: self.paker_play(self.host.switch(ref, kind)))
                return
            try:
                self.session.nav.playService(self.cur_service, forceRestart=True)
            except TypeError:
                self.session.nav.playService(self.cur_service)

        # System Stabilnego Obrazu: obraz potrafi stanac bez zadnego bledu, wiec pilnujemy pozycji odtwarzania
        def guard_reset(self):
            self.retrying, self.waits, self.moves, self.mark, self.moved = False, False, 0, 0, time.time()

        def guard(self):
            if self.left_player or self.retrying:
                return
            now = time.time()
            if getattr(self, "seekstate", 0) == getattr(self, "SEEK_STATE_PAUSE", 1):   # pauza
                self.moved = now
                return
            kind = self.host.kind(self.cur_service)
            at = 0 if self.waits else self.paker_position()[0]
            if at and abs(at - self.mark) >= 2:
                self.mark, self.moved, self.moves = at, now, self.moves + 1
                if self.moves >= 3:
                    MOVING.add(kind)
                if self.moves == 5:
                    self.host.works(self.cur_service)
                return
            # dekoder, ktory nie podaje pozycji na zywo, wznawiamy tylko po zerwanym polaczeniu
            limit = STALL if self.moves >= 3 else NO_START if self.waits or kind in MOVING else 0
            if limit and now - self.moved >= limit:
                print("[Paker] obraz stoi %d s, wznawiam" % (now - self.moved))
                if not self.again():
                    self.handleLeave("eof")

        def pounder_hold(self):
            """QuarterPounder robi to samo; na czas naszego odtwarzania zostaje jeden system, zeby nie wznawialy oba naraz."""
            module = sys.modules.get(core.native("Plugins.Extensions.QuarterPounder.plugin"))
            if getattr(module, "ENABLE", False) is True:
                self.pounder, module.ENABLE = module, False

        def paker_play(self, ref):
            if ref is not None and not self.left_player:
                self.retry_timer.stop()
                self.guard_reset()
                self.tried = time.time()
                self.cur_service = ref
                self.session.nav.playService(ref)
                if self.paker_subs is not None:
                    self.paker_subs.start(self.host.row()["url"])
                self.bar_show()

        # przelaczanie
        def paker_zap(self, step):
            row = self.host.neighbour(step) if self.host.live or self.host.audio else None
            if row:
                self.tries = 0
                self.host.resolve(row, self.paker_play)
                self.bar_show()

        def up(self):
            self.paker_zap(1)

        def down(self):
            self.paker_zap(-1)

        channelUp, channelDown = up, down

        def showMovies(self):
            pass

        def digit(self, n):
            self.digits = (self.digits + "%d" % n)[-5:]
            if self.bar is not None:
                self.bar.fill(self.digits)
                self.bar.show()
            self.digit_timer.start(1500, True)

        def digits_done(self):
            self.digit_timer.stop()
            n, self.digits = int(self.digits or 0), ""
            row = self.host.by_number(n)
            if row:
                self.tries = 0
                self.host.resolve(row, self.paker_play)
            self.bar_show()

        def bar_show(self):
            if self.bar is not None:
                self.bar.fill(*self.host.bar())
                self.bar.show()
                if not self.host.audio:
                    self.bar_timer.start(5000, True)

        def bar_hide(self):
            self.bar_timer.stop()
            if self.bar is not None:
                self.bar.hide()

    return PakerPlayer


class Host(object):
    """Laczy odtwarzacz z lista: nastepny kanal, numer, pasek, miejsce zatrzymania. Zyje tyle, co odtwarzacz."""

    def __init__(self, screen, rows, index, resume_at=0):
        self.screen, self.rows, self.index, self.resume_at = screen, rows, index, resume_at
        self.live, self.closed = bool(rows[index].get("live")), False
        self.audio = not self.live and music.is_audio(rows[index])
        self.guarded = self.live and screen.option("guard", True)

    # System Zapasowego Odtwarzacza
    @staticmethod
    def kind(ref):
        return getattr(ref, "type", 0)

    def player_name(self, ref):
        return dict(self.screen.players()).get(self.kind(ref), "")

    def spare(self, ref):
        """Ten sam adres w nastepnym odtwarzaczu; bez zmian, gdy uzytkownik wybral odtwarzacz albo innego nie ma."""
        kinds = self.screen.spares()
        if self.kind(ref) not in kinds or len(kinds) < 2:
            return ref
        return self.switch(ref, kinds[(kinds.index(self.kind(ref)) + 1) % len(kinds)])

    def switch(self, ref, kind):
        if ref is None or self.kind(ref) == kind:
            return ref
        other = eServiceReference(kind, 0, ref.getPath())
        other.setName(ref.getName())
        return other

    def works(self, ref):
        self.screen.keep_player(core.text(ref.getPath()), self.kind(ref))

    def row(self):
        return self.rows[self.index]

    def neighbour(self, step):
        self.index = (self.index + step) % len(self.rows)
        return self.row()

    def by_number(self, n):
        for i, r in enumerate(self.rows):
            if r.get("no") == n:
                self.index = i
                return r
        if 0 < n <= len(self.rows) and not any(r.get("no") for r in self.rows):
            self.index = n - 1
            return self.row()
        return None

    def after(self):
        """Nastepny odcinek albo plik z tego samego folderu."""
        if self.index + 1 < len(self.rows) and (self.audio or self.screen.option("next_ep", True)):
            self.index += 1
            return self.row()
        return None

    def resolve(self, row, done):
        self.screen.remember(row)
        self.screen.resolve(row, lambda ref: None if self.closed else done(ref))

    def bar(self):
        row = self.row()
        if self.audio:
            after = self.rows[self.index + 1] if self.index + 1 < len(self.rows) else None
            return (row["name"], "  ·  ".join(x for x in (row.get("group"), row.get("info")) if x), "%s  %s" % (_("next"), after["name"]) if after else "")
        now, after = iptv.now_next(self.screen.programmes(row))
        return ("%s%s" % ("%d  " % row["no"] if row.get("no") else "", row["name"]),
                "%s–%s  %s" % (clock(now[0]), clock(now[1]), now[2]) if now else row.get("group", ""),
                "%s  %s  %s" % (_("next"), clock(after[0]), after[2]) if after else "")

    def position(self, where):
        at, total = where
        self.screen.save_position(self.row(), at, total)


class Level(object):
    def __init__(self, title, rows, kind="list", reload=None):
        self.title, self.rows, self.kind, self.reload, self.index, self.filter = title, rows, kind, reload, 0, ""
        self.active = ""   # pozycja menu, z ktorej otwarto te liste


class Sleep(object):
    """Timer snu dziala tez po wyjsciu z programu."""
    def __init__(self):
        self.timer, self.at, self.session = None, 0, None

    def set(self, session, minutes):
        self.off()
        if minutes:
            self.session, self.at = session, time.time() + minutes * 60
            self.timer = self.timer or make_timer(self, self.fire)
            self.timer.start(minutes * 60000, True)

    def off(self):
        self.at = 0
        if self.timer:
            self.timer.stop()

    def fire(self):
        self.off()
        if PLAYING.get("row"):
            PLAYING.clear()
            self.session.nav.stopService()


SLEEP = Sleep()
PLAYING = {}   # {"row": stacja, "before": kanal sprzed radia}; zostaje, gdy radio gra po zamknieciu ekranu


class PakerMedia(Screen):
    def __init__(self, session):
        size = getDesktop(0).size()
        self.sd = size.width() <= 800
        self.skin = core.native(build_skin(size.width(), size.height()))
        Screen.__init__(self, session)
        self["brand"] = Pixmap()
        self["picture"] = Pixmap()
        self["headline"] = make_label(TITLE)
        self["subtitle"] = make_label(_("desc_" + APP) + "  ·  " + VERSION)
        self.zoom = min(size.width() / 1280.0, size.height() / 720.0)
        if self.sd:
            self.shelf = self["items"] = MenuList([])
        else:   # kafelki albo menu z lista, jak na Androidzie
            self.shelf = shelf.Shelf(self, APP, self.zoom, self.cell, self.fetch_logo, lambda: self.option("logos", True))
        for name, value in (("detail_head", ""), ("detail", ""), ("status", ""), ("red", _("close")), ("green", _("search")),
                            ("yellow", _("favorites") + " +/–"), ("blue", _("options")), ("footer", _("hint_list" if APP == "iptv" else "hint"))):
            self[name] = make_label(value)
        n = core.native
        self["actions"] = ActionMap([n(c) for c in ("OkCancelActions", "ColorActions", "MenuActions", "DirectionActions")], {
            "ok": self.activate, "cancel": self.back, "red": self.close, "green": self.search, "yellow": self.favorite,
            "blue": self.options, "menu": self.options, "up": self.shelf.up, "down": self.shelf.down, "left": self.left, "right": self.right,
            "upRepeated": self.shelf.up, "downRepeated": self.shelf.down,   # OpenPLi: przytrzymana strzalka
            "leftRepeated": self.left, "rightRepeated": self.right}, -2)
        self["more"] = ActionMap([n("ChannelSelectBaseActions")], {"nextBouquet": self.shelf.pageUp, "prevBouquet": self.shelf.pageDown}, -2)
        self["info"] = ActionMap([n("EPGSelectActions")], {"info": self.info}, -2)
        self["numbers"] = NumberActionMap([n("NumberActions")], dict((n(str(i)), self.digit) for i in range(10)), -2)
        state = core.load_state(STATE)
        self.favorites, self.recent, self.songs = [list(state.get(k) or []) for k in ("favorites", "recent", "songs")]
        self.settings, self.resume = dict(state.get("settings") or {}), dict(state.get("resume") or {})
        self.old_catalog = state.get("catalog") or []   # lista z wersji 0.2
        self.stack, self.visible, self.digits = [], [], ""
        self.closed, self.busy, self.generation, self.waiting = False, False, 0, 0
        self.shell = None
        self.source, self.server, self.playlist, self.epg, self.unlocked = "", None, None, {}, set()
        self.guide_state, self.song, self.history, self.picture_url, self.error = "", "", [], "", None
        self.previous = PLAYING.get("before") if PLAYING else current_service(session.nav)
        self.quiet = bool(PLAYING)   # telewizja wylaczona na czas programu
        self.results = queue.Queue()
        self.poll_timer = make_timer(self, self.poll)
        self.detail_timer = make_timer(self, self.detail_later)
        self.digit_timer = make_timer(self, self.digits_done)
        self.watch_timer = make_timer(self, self.watch)
        self.active = "country" if APP == "radio" else ""   # otwarta pozycja menu
        self.shelf.onSelectionChanged.append(self.selection)
        self.onLayoutFinish.append(self.initialize)
        self.onClose.append(self.cleanup)

    # --- ekran ---------------------------------------------------------------
    def set_text(self, name, value):
        self[name].setText(core.native(value))

    def status(self, value):
        self.set_text("status", value)

    def initialize(self):
        if self.sd:   # starsze obrazy pomijaja wielkosc liter i wiersza z wygladu, wiec ustawiamy je tez tutaj
            size = getDesktop(0).size()
            try:
                from enigma import gFont
                scale = min(size.width() / 720.0, size.height() / 576.0)
                self["items"].l.setFont(gFont(core.native("Regular"), max(14, int(round(22 * scale)))))
                self["items"].l.setItemHeight(max(24, int(round(32 * scale))))
            except (AttributeError, TypeError, ImportError):
                pass
        else:
            self.shelf.ready = True
            self.now_bar()
        self["picture"].hide()
        self.tv_off()
        self.open_rows(TITLE, self.home(), "home", self.home)
        self.watch_timer.start(3000, False)
        self.updater = Updater(self, PACKAGE, lambda: self.busy or RECORDER.active)
        if APP == "iptv":
            keys = [key for _label, key in self.sources()]
            last = self.settings.get("source") or self.migrate()
            if last in keys or last and last.startswith("/") and os.path.isfile(core.native(last)):   # plik z pendrive'a tez pamietamy
                self.open_source(last, start=True)
            elif keys:
                self.open_source(keys[0], start=True)
        elif APP == "radio" and not self.favorites and not PLAYING:
            self.load(_("country"), lambda: radio.stations(country()))

    def tv_off(self):
        """W programie nie gra kanal z tla; wraca po wyjsciu. Wlaczonego timeshiftu nie ruszamy, zeby nie przepadl."""
        if self.quiet or self.previous is None:
            return
        try:
            from Screens.InfoBar import InfoBar
            bar = InfoBar.instance
            if bar is not None and hasattr(bar, "timeshiftEnabled") and bar.timeshiftEnabled():
                return
        except Exception as e:
            print("[Paker] timeshift: %s" % e)
        self.quiet = True
        self.session.nav.stopService()

    def tv_on(self):
        if self.quiet and not PLAYING.get("row") and self.previous is not None and current_service(self.session.nav) is None:
            self.session.nav.playService(self.previous)

    def migrate(self):
        """Kanaly wczytane w wersji 0.2 trafiaja do zwyklego pliku M3U, zeby po aktualizacji nic nie zniknelo."""
        if not self.old_catalog:
            return ""
        path = os.path.join(os.path.dirname(core.IPTV_PLAYLISTS), "kanaly-0.2.m3u")
        body = ["#EXTM3U"] + ['#EXTINF:-1 group-title="%s",%s\n%s' % (r["group"].replace('"', "'"), r["name"], r["url"]) for r in self.old_catalog]
        try:
            iptv.write(path, ("\n".join(body) + "\n").encode("utf-8"))
            os.chmod(core.native(path), 0o600)
        except (IOError, OSError):
            return ""
        return path

    def level(self):
        return self.stack[-1]

    def open_rows(self, title, rows, kind="list", reload=None, index=0):
        if self.stack:
            self.level().index = max(0, self.shelf.getSelectedIndex() or 0)
        self.stack.append(Level(title, rows, kind, reload))
        self.level().index, self.level().active = index, self.active
        self.refresh()

    def refresh(self):
        level = self.level()
        self.active = level.active
        want = iptv.fold(level.filter)
        self.visible = [r for r in level.rows if want in iptv.fold(r["name"])] if want else list(level.rows)
        if self.sd:
            self.shelf.setList([core.native(self.label(r, level.kind)) for r in self.visible])
        else:
            home = level.kind == "home" and len(self.stack) == 1
            self.shelf.home, self.shelf.focus = home and APP != "radio", "grid"
            rows = [x for x in (self.visible if home else self.stack[0].rows) if APP != "radio" or x.get("tab")]
            active = [n for n, x in enumerate(rows) if x.get("nav") == ("more" if home else self.active)]
            if APP == "radio":
                rows = rows + [{"name": _("more"), "icon": "list", "nav": "more"}]
                active = active or [len(rows) - 1]
            self.shelf.set_nav([dict(x, short=self.short(x)) for x in rows], active[0] if active else -1)
            self.shelf.message("")
            self.shelf.setList(self.visible)
            if not self.visible:
                self.shelf.message(_("nothing"))
            elif self.shelf.home and not self.source and APP == "iptv":
                self.shelf.message("%s\n\n%s" % (_("welcome", n=TITLE), _("welcome_text")))
            elif self.shelf.home:
                self.shelf.message("%s\n\n%s" % (TITLE, _("desc_" + APP)))
        if self.visible:
            self.shelf.moveToIndex(min(level.index, len(self.visible) - 1))
        path = [x.title for x in self.stack[1:]]
        self.set_text("subtitle", "  ›  ".join(path[-3:]) if path else _("desc_" + APP) + "  ·  " + VERSION)
        self.set_text("footer", _("hint_list" if APP == "iptv" else "hint"))
        self.show_status()
        self.selection()

    # --- wyglad z Androida: menu, kafelki ---------------------------------------
    def short(self, row):
        if row.get("nav") == "country":
            return {"PL": "Polska", "DE": "Deutschland", "CZ": "Česko", "SK": "Slovensko", "UA": "Україна", "FR": "France", "ES": "España", "IT": "Italia", "PT": "Portugal",
                    "NL": "Nederland", "TR": "Türkiye", "GB": "UK", "AT": "Österreich"}.get(country(), country())
        return _("tab_world") if row.get("nav") == "world" else row["name"]

    def cell(self, row):
        """Co pokazac w kafelku: tytul, drugi wiersz, logo albo ikona, gwiazdka i postep programu."""
        kind = self.level().kind
        out = {"name": row["name"], "title": ("%d  " % row["no"] if row.get("no") else "") + row["name"], "sub": "", "logo": "" if row.get("do") else row.get("logo", ""),
               "star": not row.get("do") and kind != "favorites" and self.is_favorite(row)}
        if row.get("do") or row.get("directory"):
            out["icon"] = row.get("icon") or {"settings": "gear", "sources": "list", "programmes": "now"}.get(kind) or {"genre": "tag", "songs": "tag", "history": "tag"}.get(self.active, "dir")
            out["sub"] = "%d" % row["count"] if row.get("count") else (_("folder") if row.get("directory") else row.get("group") or "").split("\n")[0]
        elif APP == "radio":
            parts = [x for x in (row.get("group") or "").split(" · ")[1:] if x]
            out["sub"] = " · ".join([x for x in (parts[-1] if parts else "", row.get("info", "")) if x])
        elif row.get("live"):
            now, _after = iptv.now_next(self.programmes(row))
            out["sub"] = "%s–%s  %s" % (clock(now[0]), clock(now[1]), now[2]) if now else row.get("group", "")
            if now and now[1] > now[0]:
                out["part"] = max(0.0, min(1.0, (time.time() - now[0]) / float(now[1] - now[0])))
        else:
            saved = self.resume.get(row["url"])
            if not row.get("logo"):
                out["icon"] = "tag" if music.is_audio(row) else "film"
            if saved:
                out["sub"] = _("resume", t=length(saved[0]))
                if saved[1]:
                    out["part"] = min(1.0, saved[0] / float(saved[1]))
            else:
                out["sub"] = " · ".join(x for x in (filesize(row.get("size")), row.get("info", ""), row.get("group", "")) if x)
        return out

    def redraw(self):
        if not self.sd and not self.closed:
            self.shelf.redraw()

    def fetch_logo(self, url, done):
        if not core.valid_url(url):
            done("")
            return
        self.worker(lambda: picture(url), done, True, lambda e: done(""))

    def left(self):
        if self.sd:
            self.shelf.pageUp()
        elif APP == "radio":
            if self.shelf.side():
                self.shelf.nav_step(-1)
            else:
                self.shelf.step(-1)
        elif not self.shelf.home and not self.shelf.side():
            self.shelf.to_nav()

    def right(self):
        if self.sd:
            self.shelf.pageDown()
        elif APP == "radio":
            if self.shelf.side():
                self.shelf.nav_step(1)
            else:
                self.shelf.step(1)
        elif self.shelf.home:
            self.activate()
        elif self.shelf.side():
            if self.visible:
                self.shelf.to_grid()
        else:
            self.shelf.pageDown()

    def open_nav(self):
        """OK na zakladce albo pozycji menu: jak wybranie jej na ekranie glownym."""
        nav = self.shelf.nav[self.shelf.nav_index].get("nav")
        self.shelf.focus = "grid"
        del self.stack[1:]
        self.level().filter = ""
        rows = self.stack[0].rows
        found = next((i for i, x in enumerate(rows) if x.get("nav") == nav), None)
        self.level().index = found or 0
        self.refresh()
        if found is not None:
            self.activate()

    def now_bar(self):
        if self.sd:
            return
        if APP != "radio":
            self.shelf.write("clock", clock(time.time()))
            return
        row = PLAYING.get("row")
        self.shelf.write("now_head", _("now_playing") if row else "")
        self.shelf.write("now", fit(row["name"] + ("\n" + self.song if self.song else ""), 52, 2) if row else _("choose"))

    def label(self, row, kind):
        if row.get("directory"):
            return "[ %s ]" % row["name"]
        text = row["name"]
        if kind != "home" and row.get("no"):
            text = "%d  %s" % (row["no"], text)
        if row.get("count"):
            text += "  (%d)" % row["count"]
        if not row.get("do") and kind != "favorites" and self.is_favorite(row):
            text = "* " + text
        return text

    def show_status(self):
        parts = []
        if RECORDER.active:
            parts.append(_("recording", n=RECORDER.name))
        elif self.level().kind == "home" and self.source and self.server_note():
            parts.append(self.server_note())
        elif self.level().kind != "home" and (self.sd or not self.visible):
            parts.append("%d" % len(self.visible) if self.visible else _("nothing"))
        if SLEEP.at:
            parts.append("%s %d min" % (_("sleep_in"), max(1, int((SLEEP.at - time.time()) / 60 + 1))))
        self.status("  ·  ".join(parts))

    def server_note(self):
        exp = getattr(self.server, "exp", 0)
        return _("valid", d=time.strftime(core.native("%Y-%m-%d"), time.localtime(exp))) if exp else ""

    def selected(self):
        i = self.shelf.getSelectedIndex()
        return self.visible[i] if i is not None and 0 <= i < len(self.visible) else None

    def selection(self):
        row = self.selected()
        lines = 1 if self.sd or APP == "radio" else 2
        self.set_text("detail_head", fit(row["name"] if row else self.level().title if self.stack else "", 60 if self.sd else 46 if APP == "radio" else 30, lines))
        self.set_text("detail", self.describe(row) if row else (_("empty") if self.stack and self.level().kind == "home" else _("nothing")))
        self.picture_hide()
        if row and not row.get("do"):
            self.detail_timer.start(600, True)

    def describe(self, row):
        out = []
        if row.get("do"):
            return row.get("group", "")
        if APP == "radio" and PLAYING.get("row") and PLAYING["row"]["url"] == row["url"]:
            out += [_("now_playing") + ":", self.song or row["name"], ""]
        if row.get("live"):
            now, after = iptv.now_next(self.programmes(row))
            if now:
                out.append("%s–%s  %s" % (clock(now[0]), clock(now[1]), now[2]))
            if after:
                out.append("%s  %s  %s" % (_("next"), clock(after[0]), after[2]))
            if now and now[3] and not self.sd:
                out += ["", now[3][:260]]
        saved = self.resume.get(row["url"])
        if saved:
            out.append(_("resume", t=length(saved[0])))
        if row.get("directory"):
            out.append(_("folder"))
        if row.get("size"):
            out.append(filesize(row["size"]))
        if row.get("plot"):
            out.append(row["plot"][:420])
        out += [x for x in (row.get("group"), row.get("info")) if x and not (row.get("live") and len(out) > 2)]
        if self.sd or APP == "radio":
            return fit("  ·  ".join(x for x in out if x), 76 if self.sd else 70, 2)
        return fit("\n".join(out), 36, 9)

    # --- praca w tle ---------------------------------------------------------
    def worker(self, function, done, quiet=False, failed=None):
        """Internet i dysk w tle; wynik wraca do glownego watku, bo tylko on moze ruszac ekran."""
        if not quiet:
            self.generation += 1
            self.busy = True
            self.status(_("loading"))
        results, mark = self.results, None if quiet else self.generation

        def task():
            try:
                results.put((mark, done, function(), None, failed))
            except Exception as e:
                results.put((mark, done, None, e, failed))
        self.waiting += 1
        thread = threading.Thread(target=task)
        thread.daemon = True
        thread.start()
        self.poll_timer.start(150, False)

    def poll(self):
        while not self.closed:
            try:
                mark, done, result, error, failed = self.results.get_nowait()
            except queue.Empty:
                return
            self.waiting -= 1
            if self.waiting <= 0:
                self.poll_timer.stop()
            if mark is not None:
                if mark != self.generation:
                    continue   # uzytkownik poszedl juz gdzie indziej
                self.busy = False
            if error is None:
                done(result)
            elif failed:
                failed(error)
            elif mark is not None:
                self.show_error(error)

    def show_error(self, error):
        self.error = error
        if not self.sd and self.level().kind == "home" and APP == "radio":
            self.refresh()
        if isinstance(error, ValueError) and "Login" in str(error):
            self.status(_("login_bad"))
        else:
            why = core.error_text(error)
            self.status(_("load_error") + (" (%s)" % why if why else ""))

    def load(self, title, function, kind="list", post=None):
        def again():
            return function()
        self.worker(function, lambda rows: self.open_rows(title, post(rows) if post else rows, kind, again if not post else None))

    def menu(self, name, action, hint="", **more):
        row = {"name": name, "url": "", "group": hint, "do": action}
        row.update(more)
        return row

    # --- ekran glowny --------------------------------------------------------
    def home(self):
        m = self.menu
        favorites = m(_("favorites"), self.open_favorites, count=len(self.favorites), nav="fav", icon="mark", tab=1)
        recent = m(_("played" if APP == "radio" else "recent"), lambda: self.open_rows(_("played" if APP == "radio" else "recent"), self.recent, "recent"), count=len(self.recent), nav="recent", icon="hist")
        recordings = m(_("recordings"), self.open_recordings, nav="rec", icon="rec")
        if APP == "radio":
            here = country()
            return [m(_("country"), lambda: self.load(_("country"), lambda: radio.stations(here)), nav="country", icon="pin", tab=1),
                    favorites, recent,
                    m(_("region"), lambda: self.load(_("region"), lambda: radio.regions(here), "list", lambda rows: [
                        m(n, lambda n=n: self.load(n, lambda: radio.stations(here, state=n)), count=c, icon="pin") for n, c in rows]), nav="region", icon="map", tab=1),
                    m(_("genre"), self.open_genres, nav="genre", icon="tag", tab=1),
                    m(_("countries"), lambda: self.load(_("countries"), radio.countries, "list", lambda rows: [
                        m(n, lambda n=n, c=c: self.load(n, lambda: radio.stations(c)), count=k, icon="globe") for n, c, k in rows]), nav="countries", icon="globe"),
                    m(_("world"), lambda: self.load(_("world"), radio.stations), nav="world", icon="globe", tab=1),
                    m(_("songs"), self.open_songs, count=len(self.songs), nav="songs", icon="star"),
                    m(_("history"), lambda: self.open_rows(_("history"), [m(t, lambda t=t: self.save_song(t)) for t in reversed(self.history)]), nav="history", icon="hist"),
                    recordings, m(_("primary_iptv"), self.pick_playlist, nav="lists", icon="plus"), m(_("direct"), self.ask_direct, icon="ext"), m(_("settings"), self.open_settings, nav="settings", icon="gear")]
        if APP == "video":
            going = [r for r in self.recent if r["url"] in self.resume]
            return [m(_("disks"), lambda: self.load(_("disks"), self.disks), nav="disks", icon="dir"), m(_("music"), self.open_music, _("music_hint"), nav="music", icon="tag"), m(_("continue"), lambda: self.open_rows(_("continue"), going, "recent"), count=len(going), nav="going", icon="play"),
                    favorites, recent, recordings, m("YouTube", self.open_youtube, _("yt_hint"), icon="youtube"), m(_("search"), self.search, icon="search"), m(_("direct"), self.ask_direct, icon="ext"), m(_("settings"), self.open_settings, nav="settings", icon="gear")]
        out = []
        p = self.playlist
        if self.source:
            out.append(m(_("live_tv"), lambda: self.open_groups("live"), nav="live", icon="tv"))
            if p is None and isinstance(self.server, iptv.Xtream) or p is not None and p.movies:
                out.append(m(_("movies"), lambda: self.open_groups("movie"), nav="movie", icon="film"))
            if p is None and isinstance(self.server, iptv.Xtream) or p is not None and p.series:
                out.append(m(_("series"), lambda: self.open_groups("series"), nav="series", icon="series"))
        going = [r for r in self.recent if r["url"] in self.resume]
        out += [favorites, recent]
        if going:
            out.append(m(_("continue"), lambda: self.open_rows(_("continue"), going, "recent"), count=len(going), nav="going", icon="play"))
        return out + [recordings, m(_("playlists"), self.pick_playlist, nav="lists", icon="list"), m(_("direct"), self.ask_direct, icon="ext"), m(_("settings"), self.open_settings, nav="settings", icon="gear")]

    def rehome(self):
        self.stack[0].rows, self.stack[0].index = self.home(), 0
        del self.stack[1:]
        self.refresh()

    def open_favorites(self):
        folders = []
        for r in self.favorites:
            if r.get("folder") and r["folder"] not in folders:
                folders.append(r["folder"])
        rows = [self.menu(f, lambda f=f: self.open_rows(f, [r for r in self.favorites if r.get("folder") == f], "favorites"), count=sum(r.get("folder") == f for r in self.favorites)) for f in folders]
        self.open_rows(_("favorites"), rows + [r for r in self.favorites if not r.get("folder")], "favorites")
        if APP == "radio" and self.favorites:   # stacja mogla zmienic adres

            def done(rows):
                fresh = dict((r["id"], r) for r in rows if r.get("id"))
                for r in self.favorites:
                    if r.get("id") in fresh:
                        r["url"] = fresh[r["id"]]["url"]
                self.persist()
            old = [dict(r) for r in self.favorites]
            self.worker(lambda: radio.refresh(old), done, True, lambda e: None)

    def open_genres(self):
        here = country()
        self.open_rows(_("genre"), [self.menu(_("g_" + key), lambda key=key, tag=tag: self.load(_("g_" + key), lambda: radio.stations(here, tag=tag) or radio.stations(tag=tag))) for key, tag in radio.GENRES])

    def open_recordings(self):
        folder = core.record_folder()
        if not folder:
            self.status(_("nothing"))
            return
        self.worker(lambda: sorted([r for r in core.media_entries(folder) if not r.get("directory")], key=lambda r: -r.get("time", 0)), lambda rows: self.open_rows(_("recordings"), rows))

    # --- IPTV: listy ---------------------------------------------------------
    def stalker_path(self):
        return os.path.join(os.path.dirname(core.IPTV_PLAYLISTS), "stalker.json")

    def stalkers(self):
        try:
            with open(core.native(self.stalker_path()), "rb") as f:
                rows = core.json.loads(f.read(65536).decode("utf-8"))
            return [r for r in rows if isinstance(r, dict) and core.valid_url(r.get("server")) and iptv.norm_mac(r.get("mac"))]
        except (IOError, OSError, ValueError, TypeError):
            return []

    def sources(self):
        """[(nazwa, klucz)]. W nazwie jest tylko serwer, nigdy login ani haslo."""
        out = []

        def host(url):
            return core.text(core.urlsplit(url).hostname or "")
        for kind, reader in ((_("config_list"), core.configured_playlists), ("Xtream Codes", core.xtream_sources)):
            try:
                for i, s in enumerate(reader()):
                    out.append(("%s %d%s" % (kind if kind != "Xtream Codes" or iptv.Xtream.from_url(s) else "M3U", i + 1, " – " + host(s) if core.valid_url(s) else ""), s))
            except (OSError, IOError, ValueError):
                self.status(_("load_error"))
        out += [("Stalker – %s" % host(r["server"]), "stalker|%s|%s" % (iptv.norm_mac(r["mac"]), r["server"])) for r in self.stalkers()]
        return out

    def pick_playlist(self):
        """Wlasne listy, pliki z pendrive'a i dodawanie nowych."""
        m = self.menu
        known = self.sources() if APP == "iptv" else []
        rows = [m(("> " if key == self.source else "") + label, lambda key=key: self.open_source(key), key=key) for label, key in known]
        have = [key for _l, key in known]
        rows += [m(p, lambda p=p: self.open_source(p)) for p in core.playlists() if p not in have]
        if APP == "iptv":
            rows += [m(_("xtream_add"), self.add_xtream), m(_("stalker_add"), self.add_stalker)]
        rows.append(m(_("type_url"), lambda: self.form(_("ask_url"), [("", "http://", "url")], lambda v: "" if core.valid_url(iptv.fix_url(v[0])) and v[0] != "http://" else _("bad_url"), lambda v: self.add_url(v[0]))))
        self.open_rows(_("playlists") if APP == "iptv" else _("primary_iptv"), rows, "sources")
        self.set_text("footer", core.IPTV_PLAYLISTS if APP == "iptv" else _("pick_list"))

    def connect(self, key):
        """(serwer, lista M3U albo None) – w tle."""
        if key.startswith("stalker|"):
            _s, mac, url = key.split("|", 2)
            server = iptv.Stalker(url, mac)
            server.login()
            return server, None
        server = iptv.Xtream.from_url(key)
        if server:
            try:
                server.exp = server.check()["exp"]
                return server, None
            except core.HttpStatus as e:
                if e.code in (401, 403):
                    raise ValueError("Login")
            except ValueError as e:
                if "Login" in str(e):
                    raise
            except (IOError, OSError):
                pass   # serwer bez API: zostaje zwykla lista M3U
        return None, iptv.load_m3u(key)

    def open_source(self, key, saved=None, start=False):
        def done(result):
            if saved:
                saved()
            self.server, self.playlist = result
            self.source, self.epg, self.guide_state = key, {}, ""
            if APP == "radio":   # w radiu lista M3U to po prostu stacje
                self.open_rows(os.path.basename(key.split("?")[0]) or _("primary_iptv"), result[1].channels)
                return
            self.settings["source"] = key
            self.persist()
            self.rehome()
            if start and not self.sd and self.visible[0].get("nav") == "live":   # po otwarciu programu od razu TV na zywo, jak na Androidzie
                self.activate()
            if self.playlist and self.playlist.channels and core.RAM >= 300:
                self.load_guide()
        self.worker(lambda: self.connect(key), done)

    def add_url(self, url):
        url = iptv.fix_url(url or "")
        if not url or url == "http://":
            return
        if not core.valid_url(url):
            self.status(_("bad_url"))
            return
        self.open_source(url, (lambda: core.add_xtream_source(url)) if APP == "iptv" else None)

    def form(self, title, fields, check, done):
        def closed(values):
            if values and not self.closed:
                done(values)
        self.session.openWithCallback(closed, PakerForm, title, fields, check)

    def add_xtream(self):
        def url_of(values):
            return core.xtream_url(iptv.fix_url(values[0]), values[1], values[2])

        def check(values):
            try:
                core.xtream_url(iptv.fix_url(values[0]), "test", "test")
            except ValueError:
                return _("bad_url")
            try:
                if not values[1] or not values[2]:
                    raise ValueError("empty")
                url_of(values)
            except ValueError:
                return _("xtream_invalid")
            return ""

        def done(values):
            url = url_of(values)
            self.open_source(url, lambda: core.add_xtream_source(url))

        def caption(key):   # "Xtream Codes - login" -> "Login"
            name = _(key).split(" – ")[-1].strip()
            return name[:1].upper() + name[1:]
        self.form(_("xtream_add"), [(caption("xtream_host"), "http://", "url"), (caption("xtream_user"), "", "text"), (caption("xtream_pass"), "", "text")], check, done)

    def add_stalker(self):
        def check(values):
            url = iptv.fix_url(values[0])
            if url == "http://" or not core.valid_url(url):
                return _("bad_url")
            return "" if iptv.norm_mac(values[1]) else _("mac") + "?"

        def done(values):
            url, value = iptv.fix_url(values[0]), iptv.norm_mac(values[1])
            rows = [r for r in self.stalkers() if (r["server"], r["mac"]) != (url, value)] + [{"server": url, "mac": value}]
            self.open_source("stalker|%s|%s" % (value, url), lambda: (core.ensure_iptv_playlists(), core.save_state(core.native(self.stalker_path()), rows)))
        self.form(_("stalker_add"), [(_("portal"), "http://", "url"), (_("mac"), "00:1A:79:", "text")], check, done)

    def delete_source(self, key):
        def sure(yes):
            if not yes or self.closed:
                return
            try:
                if key.startswith("stalker|"):
                    rows = [r for r in self.stalkers() if "stalker|%s|%s" % (iptv.norm_mac(r["mac"]), r["server"]) != key]
                    core.save_state(core.native(self.stalker_path()), rows)
                elif key in core.xtream_sources():
                    core.remove_xtream_source(key)
                else:
                    self.status(core.IPTV_PLAYLISTS)
                    return
            except (OSError, IOError, ValueError):
                self.status(_("save_error"))
                return
            if key == self.source:
                self.source, self.server, self.playlist = "", None, None
                self.settings.pop("source", None)
                self.persist()
            self.rehome()
        self.session.openWithCallback(sure, MessageBox, core.native(_("del_ask", n=dict((k, v) for v, k in self.sources()).get(key, ""))), MessageBox.TYPE_YESNO)

    # --- IPTV: grupy, kanaly, filmy, seriale ----------------------------------
    def group_id(self, kind, name):
        return "%s/%s" % (kind, name)

    def locked(self, kind, name):
        """Grupa za PIN-em: zablokowana recznie albo dla doroslych, gdy PIN jest ustawiony."""
        key = self.group_id(kind, name)
        if not self.settings.get("pin") or key in self.unlocked or key in self.settings.get("open", []):
            return False
        return key in self.settings.get("locked", []) or iptv.adult(name)

    def allowed(self, kind, rows):
        hidden = set(self.settings.get("hidden", []))
        return [r for r in rows if self.group_id(kind, r.get("group", "")) not in hidden and not self.locked(kind, r.get("group", ""))
                and not (self.settings.get("pin") and iptv.adult(r["name"]) and self.group_id(kind, r.get("group", "")) not in self.unlocked)]

    def open_groups(self, kind):
        title = _({"live": "live_tv", "movie": "movies", "series": "series"}[kind])
        if self.playlist is not None:
            rows = {"live": self.playlist.channels, "movie": self.playlist.movies, "series": self.playlist.series}[kind]
            self.show_groups(kind, title, [(None, g, c) for g, c in core.groups(rows)], rows)
        else:
            server = self.server
            self.worker(lambda: [(cid, name, 0) for cid, name in server.categories(kind)], lambda found: self.show_groups(kind, title, found, None))

    def show_groups(self, kind, title, found, rows):
        def make():
            hidden = self.settings.get("hidden", [])
            out = [self.menu(_("all_channels") if kind == "live" else _("all"), lambda: self.open_group(kind, None, None, rows))]
            for cid, name, count in found:
                gid = self.group_id(kind, name)
                if gid not in hidden:
                    out.append(self.menu(name or _("no_group"), lambda cid=cid, name=name: self.open_group(kind, cid, name, rows), _("unlock_group") if self.locked(kind, name) else "", count=count, gid=gid, cid=cid, kind=kind, gname=name))
            return out
        self.open_rows(title, make(), "groups", make)

    def open_group(self, kind, cid, name, rows, sure=False):
        if name is not None and not sure and self.locked(kind, name):
            self.ask_pin(lambda: (self.unlocked.add(self.group_id(kind, name)), self.open_group(kind, cid, name, rows, True)))
            return
        title = name or (_("all_channels") if kind == "live" else _("all"))

        def ready(found):
            if name is None:
                found = self.allowed(kind, found)
            if kind == "series":
                found = [dict(r, do=lambda r=r: self.open_series(r)) for r in found]
            self.open_rows(title, found, "channels" if kind == "live" else "list")
        if rows is not None:
            ready([r for r in rows if name is None or r["group"] == name])
        else:
            server = self.server
            self.worker(lambda: server.items(kind, cid), ready)

    def open_series(self, show):
        def ready(seasons):
            rows = [self.menu(_("season", s=n), lambda n=n, eps=eps: self.open_rows(_("season", s=n), eps), count=len(eps)) for n, eps in seasons]
            if len(rows) == 1:
                rows[0]["do"]()
            else:
                self.open_rows(show["name"], rows)
        if show.get("eps"):
            ready(iptv.m3u_seasons(show))
        else:
            server = self.server
            self.worker(lambda: server.seasons(show), ready)

    # --- przewodnik ------------------------------------------------------------
    def programmes(self, row):
        found = self.epg.get(row["url"])
        return found[1] if found else []

    def load_guide(self, force=False):
        """Przewodnik XMLTV dla listy M3U: adres z ustawien, z listy, a na koncu darmowy dla kraju."""
        if self.guide_state == "loading" or not self.playlist or (self.guide_state and not force):
            return
        urls = [u for u in [self.settings.get("guide")] if u] or self.playlist.epg + iptv.free_guides(country())
        rows, self.guide_state = self.playlist.channels, "loading"

        def work():
            error = None
            for url in urls:
                try:
                    found = iptv.load_xmltv(url, rows)
                    if found:
                        return found
                except (IOError, OSError, ValueError) as e:
                    error = e
            if error:
                raise error
            return {}

        def done(found):
            self.guide_state = "ready"
            stamp = time.time() + 6 * 3600
            for url, items in found.items():
                self.epg[url] = (stamp, items)
            self.redraw()
            self.selection()

        def failed(error):
            self.guide_state = "failed"
        self.worker(work, done, True, failed)

    def fetch_epg(self, row, then=None, full=False):
        server, url = self.server, row["url"]
        if server is None or not row.get("sid") or not row.get("live"):
            return False

        def done(found):
            self.epg[url] = (time.time() + 600, found)
            self.redraw()
            if then:
                then()
            elif self.selected() and self.selected()["url"] == url:
                self.set_text("detail", self.describe(self.selected()))
        self.worker(lambda: server.programmes(row, full), done, then is None, (lambda e: None) if then is None else None)
        return True

    def detail_later(self):
        """Program, opis i obrazek dopiero, gdy zaznaczenie sie zatrzyma."""
        self.detail_timer.stop()
        row = self.selected()
        if not row or self.busy:
            return
        found = self.epg.get(row["url"])
        if APP == "iptv" and row.get("live") and (not found or found[0] < time.time()):
            self.fetch_epg(row)
        if row.get("vod") and row.get("sid") and "plot" not in row and isinstance(self.server, iptv.Xtream):
            server = self.server

            def plot(value):
                row["plot"] = value
                if self.selected() is row:
                    self.set_text("detail", self.describe(row))
            row["plot"] = ""
            self.worker(lambda: server.movie(row["sid"]), plot, True, lambda e: None)
        url = row.get("logo")
        if url and not self.sd and APP != "radio" and self.option("logos", True) and core.valid_url(url):
            self.picture_url = url
            self.worker(lambda: picture(url), lambda path: self.picture_show(url, path), True, lambda e: None)

    def info(self):
        """INFO: caly program kanalu; to, co bylo, mozna wlaczyc z archiwum."""
        row = self.selected()
        if APP == "radio":
            self.save_song()
            return
        if not row or not row.get("live"):
            return

        def show():
            now, items = time.time(), self.programmes(row)
            if not items:
                self.status(_("guide_load") if self.guide_state == "loading" else _("guide_none"))
                return
            rows, at = [], 0
            for i, p in enumerate(items):
                if p[1] <= now:
                    at = i + 1
                past = iptv.catchup_url(row, p, self.server) if p[1] <= now else ""
                name = "%s %s  %s" % (core.text(time.strftime(core.native("%d.%m"), time.localtime(p[0]))), clock(p[0]), p[2])
                rows.append(self.menu(name + ("  [%s]" % _("archive") if past else ""), lambda p=p, past=past: self.open_programme(row, p, past), p[3]))
            self.open_rows(row["name"], rows, "programmes", None, min(at, len(rows) - 1))
        if not self.fetch_epg(row, show, True):
            if self.playlist and self.guide_state != "ready":
                self.load_guide(True)
            show()

    def open_programme(self, row, programme, past):
        if past:
            self.play_row(dict(core.item(programme[2] or row["name"], past, row["name"]), vod=1, ua=row.get("ua", ""), ref=row.get("ref", "")))
        elif programme[0] <= time.time() < programme[1]:
            self.play_row(row)
        else:
            self.status(_("no_archive") if programme[1] < time.time() else clock(programme[0]))

    # --- obrazek --------------------------------------------------------------
    def picture_hide(self):
        self.picture_url = ""
        self["picture"].hide()

    def picture_show(self, url, path):
        if self.sd or not path or url != self.picture_url or not getattr(self["picture"], "instance", None):
            return
        size = [int(round(v * self.zoom)) for v in (354, 200)]

        def done(data):
            if not self.closed and url == self.picture_url:
                from enigma import ePoint, eSize
                w, h = data.size().width(), data.size().height()
                x, y = [int(round(v * self.zoom)) for v in (874, 362)]
                self["picture"].instance.resize(eSize(min(w, size[0]), min(h, size[1])))
                self["picture"].instance.move(ePoint(x + max(0, size[0] - w) // 2, y + max(0, size[1] - h) // 2))
                self["picture"].instance.setPixmap(data)
                self["picture"].show()
        self.shelf.decoder.add(path, size[0], size[1], shelf.CARD, done)

    # --- odtwarzanie ------------------------------------------------------------
    def option(self, key, default):
        return self.settings.get(key, default)

    def service_kind(self, url):
        kind = core.service_type(url)
        chosen = self.option("player", 0)
        if url.startswith("/"):
            return kind
        if not chosen:
            good, spares = self.option("spares", {}).get(site(url)), self.spares()
            kind = good if good in spares else kind
        return chosen or kind

    def spares(self):
        """Odtwarzacze do proby po kolei; pusto, gdy system jest wylaczony albo odtwarzacz wybrano recznie."""
        if APP != "iptv" or self.option("player", 0) or not self.option("spare", True) or not self.option("guard", True):
            return []
        return [k for k, _n in self.players() if k in (4097, 5002, 5001)]

    def keep_player(self, url, kind):
        """Obraz ruszyl: dla tego serwera zaczynamy od razu od odtwarzacza, ktory dziala."""
        name, known = site(url), dict(self.option("spares", {}))
        if not name or kind not in self.spares() or known.get(name, 4097) == kind:
            return
        if len(known) > 50:
            known = {}
        known[name] = kind
        self.settings["spares"] = known
        self.persist()

    def reference(self, row, url):
        head = ["%s=%s" % (k, row[f]) for k, f in (("User-Agent", "ua"), ("Referer", "ref")) if row.get(f)]
        full = url + ("#" + "&".join(head) if head and url.startswith("http") else "")
        ref = eServiceReference(self.service_kind(url), 0, core.native(full))
        ref.setName(core.native(row["name"]))
        return ref

    def resolve(self, row, done):
        """Gotowy adres; portal Stalker wydaje go dopiero przy wlaczaniu."""
        url = row["url"]
        if url.startswith("stalker:"):
            server = self.server if isinstance(self.server, iptv.Stalker) else None
            if server is None:
                self.status(_("gone"))
                return
            self.worker(lambda: server.play_url(row), lambda found: done(self.reference(row, found)))
        elif core.valid_stream(url) or url.startswith(tuple(r + "/" for r in LOCAL)) and os.path.isfile(core.native(url)):
            done(self.reference(row, url))
        else:
            self.status(_("gone"))

    def activate(self):
        if self.busy:
            return
        if not self.sd and self.shelf.side():
            self.open_nav()
            return
        row = self.selected()
        if not row:
            return
        if row.get("nav"):
            self.active = row["nav"]
        if row.get("do"):
            row["do"]()
        elif row.get("directory"):
            self.open_folder(row["url"], row["name"])
        elif row["url"].startswith("series:"):
            self.open_series(row)
        else:
            self.play_row(row)

    def play_row(self, row):
        if APP == "radio":
            self.play_radio(row)
            return
        rows = [r for r in self.visible if not r.get("do") and not r.get("directory") and bool(r.get("live")) == bool(row.get("live")) and music.is_audio(r) == music.is_audio(row)]
        index = next((i for i, r in enumerate(rows) if r is row), None)
        if index is None:
            rows, index = [row], 0
        saved = self.resume.get(row["url"])
        if saved and not row.get("live") and not music.is_audio(row):
            choices = [(_("resume", t=length(saved[0])), saved[0]), (_("start"), 0)]
            self.session.openWithCallback(lambda c: c and self.play_at(rows, index, c[1]), ChoiceBox, title=core.native(row["name"]), list=choice_rows(choices))
        else:
            self.play_at(rows, index, 0)

    def play_at(self, rows, index, at):
        host = Host(self, rows, index, at)
        row = rows[index]

        def start(ref):
            self.remember(row)
            try:
                self.session.openWithCallback(lambda *a: self.player_closed(host), player_class(), ref, host)
            except Exception as e:
                print("[Paker] odtwarzacz: %r" % e)
                self.status(_("unsupported"))
        self.resolve(row, start)

    def player_closed(self, host):
        host.closed = True
        if self.closed:
            return
        row = host.row()
        if row in self.visible:
            self.level().index = self.visible.index(row)
        self.refresh()

    def remember(self, row):
        self.recent = [core.record(row)] + [r for r in self.recent if r["url"] != row["url"]][:59]
        self.stack[0].rows = self.home()
        self.persist()

    def save_position(self, row, at, total):
        if row.get("live") or music.is_audio(row):
            return
        if at > 60 and (not total or at < total * 0.95):
            self.resume[row["url"]] = [int(at), int(total)]
            keep = set(r["url"] for r in self.recent)
            self.resume = dict((k, v) for k, v in self.resume.items() if k in keep)
        else:
            self.resume.pop(row["url"], None)
        self.stack[0].rows = self.home()
        self.persist()

    # --- radio ----------------------------------------------------------------------
    def play_radio(self, row):
        before = PLAYING.get("before") if PLAYING else self.previous
        if row["url"].startswith("/"):
            url = row["url"]
        elif core.valid_stream(row["url"]):
            url = row["url"]
        else:
            self.status(_("gone"))
            return
        result = self.session.nav.playService(self.reference(row, url))
        PLAYING.clear()
        PLAYING.update(row=row, before=before)
        self.song = ""
        self.now_bar()
        self.remember(row)
        self.set_text("detail", self.describe(row))
        self.status(_("playing") % row["name"] if result in (0, None) else _("unsupported"))

    def stop_radio(self):
        if PLAYING.get("row"):
            before = PLAYING.get("before")
            PLAYING.clear()
            SLEEP.off()
            try:   # w otwartym programie zostaje cisza, kanal wraca dopiero po wyjsciu
                self.session.nav.playService(before) if before is not None and (self.closed or not self.quiet) else self.session.nav.stopService()
            except Exception as e:
                print("[Paker] powrot do kanalu: %s" % e)
            if not self.closed:
                self.song = ""
                self.now_bar()
                self.status(_("stopped"))

    def watch(self):
        """Co trzy sekundy: zegar, tytul utworu i stan nagrywania."""
        self.now_bar()
        if RECORDER.reason:
            self.status(_(RECORDER.reason))
            RECORDER.reason = ""
        if not PLAYING.get("row"):
            return
        title = ""
        try:
            from enigma import iServiceInformation as tag
            info = self.session.nav.getCurrentService().info()
            artist, song = [radio.tidy(info.getInfoString(k)) for k in (tag.sTagArtist, tag.sTagTitle)]
            title = "%s - %s" % (artist, song) if artist and song and artist.lower() not in song.lower() else song or artist
        except Exception:
            pass
        if title and title != self.song:
            self.song = title
            self.now_bar()
            self.history = [t for t in self.history if t != title][-49:] + [title]
            row = self.selected()
            if row and row["url"] == PLAYING["row"]["url"]:
                self.set_text("detail", self.describe(row))
            if not self.busy:
                self.status("%s: %s" % (PLAYING["row"]["name"], title))

    def save_song(self, title=None):
        if not title and not PLAYING.get("row"):
            return
        station = PLAYING["row"]["name"] if PLAYING.get("row") else ""
        title = title or self.song or station
        stamp = core.text(time.strftime(core.native("%Y-%m-%d %H:%M"), time.localtime()))
        self.songs = [[title, station, stamp]] + [s for s in self.songs if s[0] != title][:499]
        self.stack[0].rows = self.home()
        self.persist()
        self.status("%s %s" % (_("song_saved"), title))

    def open_songs(self):
        def make():
            return [self.menu(s[0], lambda s=s: self.drop_song(s), "%s\n%s\n\nOK – %s" % (s[1], s[2], _("song_del"))) for s in self.songs]
        self.open_rows(_("songs"), make(), "list", make)

    def drop_song(self, song):
        self.songs = [s for s in self.songs if s is not song]
        self.stack[0].rows = self.home()
        self.persist()
        level = self.level()
        level.index = self.shelf.getSelectedIndex() or 0
        level.rows = level.reload()
        self.refresh()
        self.status(_("song_removed"))

    # --- pliki ------------------------------------------------------------------------
    def disks(self):
        out, seen = [], []
        for base in ("/media", "/mnt"):
            try:
                names = sorted(os.listdir(core.native(base)))
            except OSError:
                continue
            for name in names:
                path = os.path.join(core.native(base), name)
                real = os.path.realpath(path)
                if os.path.isdir(path) and real not in seen and not name.startswith(core.native(".")):
                    try:
                        if not os.path.ismount(real) and not os.listdir(real):
                            continue   # pusty punkt montowania
                    except OSError:
                        continue
                    seen.append(real)
                    out.append({"name": core.text(name), "url": core.text(path), "group": "", "directory": True})
        return out

    def open_folder(self, path, name):
        def read():
            rows = core.media_entries(path)
            return sorted(rows, key=lambda r: (not r.get("directory"), -r.get("time", 0))) if self.option("sort", "name") == "date" else rows
        self.load(name, read)

    # --- muzyka w Wideo --------------------------------------------------------------------
    def open_music(self):
        m = self.menu
        self.open_rows(_("music"), [
            m(_("music_disks"), lambda: self.load_music(_("music_disks"), self.disk_songs), icon="dir"),
            m(_("music_now"), lambda: self.load_music(_("music_now"), music.tracks), "Audius", icon="star"),
            m(_("music_search"), lambda: self.ask(_("music_search"), self.find_music, search=True), "Audius", icon="search")])

    def load_music(self, title, function):
        self.load(title, lambda: self.with_shuffle(function()))

    def with_shuffle(self, rows):
        return [self.menu(_("shuffle"), self.shuffle, icon="play")] + rows if len(rows) > 1 else rows

    def shuffle(self):
        rows = [r for r in self.visible if music.is_audio(r)]
        random.shuffle(rows)
        if rows:
            self.play_at(rows, 0, 0)

    def disk_songs(self):
        stamp = self.generation   # czytane juz w tle, po zwiekszeniu licznika
        return music.songs([d["url"] for d in self.disks()], lambda: stamp != self.generation or self.closed)

    def find_music(self, query):
        if query.strip():
            self.load_music("%s: %s" % (_("music_search"), query.strip()), lambda: music.tracks(query.strip()))

    # --- szukanie, ulubione, opcje --------------------------------------------------------
    def ask(self, title, callback, text="", kind="text", search=False):
        def typed(values):
            if not self.closed and values is not None:
                callback(core.text(values[0]))
        if lang() != "zh" or kind != "text":   # znaki chinskie wybiera sie w klawiaturze systemu
            self.session.openWithCallback(typed, PakerForm, title, [("", text, kind)], None, search)
            return

        def convert(value):
            if not self.closed and value is not None:
                callback(core.text(value))
        self.session.openWithCallback(convert, VirtualKeyBoard, title=core.native(title), text=core.native(text))

    def search(self):
        self.ask(_("ask_station") if APP == "radio" else _("search"), self.search_for, search=True)

    def search_for(self, query):
        query = query.strip()
        if not query:
            if APP == "radio":
                self.load(_("country"), lambda: radio.stations(country()))
            return
        title = "%s: %s" % (_("search"), query)
        if APP == "radio":
            self.load(title, lambda: radio.stations(name=query))
        elif APP == "video":
            def find():
                out, stamp = [], self.generation   # czytane juz w tle, po zwiekszeniu licznika
                for disk in self.disks():
                    out += core.walk_media(disk["url"], query, 500 - len(out), lambda: stamp != self.generation or self.closed)
                    if len(out) >= 500:
                        break
                return out
            self.load(title, find)
        elif self.playlist is not None:
            want, p = iptv.fold(query), self.playlist
            hit = lambda rows: [r for r in rows if want in iptv.fold(r["name"])]
            series = [dict(r, do=lambda r=r: self.open_series(r)) for r in self.allowed("series", hit(p.series))]
            self.open_rows(title, (self.allowed("live", hit(p.channels)) + self.allowed("movie", hit(p.movies)) + series)[:1000])
        elif self.server is not None:
            server = self.server

            def ask():
                out = [("live", r) for r in server.items("live", None, query)]
                if isinstance(server, iptv.Xtream) and len(out) < 1000:
                    for kind in ("movie", "series"):
                        try:
                            out += [(kind, r) for r in server.items(kind, None, query)]
                        except (IOError, OSError, ValueError):
                            pass
                return out

            def ready(found):
                rows = []
                for kind in ("live", "movie", "series"):
                    part = self.allowed(kind, [r for k, r in found if k == kind])
                    rows += [dict(r, do=lambda r=r: self.open_series(r)) for r in part] if kind == "series" else part
                self.open_rows(title, rows[:1000])
            self.worker(ask, ready)
        else:
            self.level().filter = query
            self.refresh()

    def is_favorite(self, row):
        return any(f["url"] == row.get("url") or (f.get("id") and f.get("id") == row.get("id")) for f in self.favorites)

    def favorite(self):
        row = self.selected()
        if not row or row.get("directory") or not row.get("url"):
            self.open_favorites()
            return
        if self.is_favorite(row):
            self.favorites = [f for f in self.favorites if f["url"] != row["url"] and not (f.get("id") and f.get("id") == row.get("id"))]
            if self.level().kind == "favorites":
                self.level().rows = [r for r in self.level().rows if r is not row]
        else:
            self.favorites.append(core.record(row))
        self.stack[0].rows = self.home()
        self.persist()
        self.level().index = self.shelf.getSelectedIndex() or 0
        self.refresh()

    def options(self):
        row, level, c = self.selected(), self.level(), []
        plain = row is not None and not row.get("do") and not row.get("directory")
        if plain and self.is_favorite(row):
            c.append((_("folder_move"), self.move_to_folder))
        if RECORDER.active:
            c.append((_("record_stop"), RECORDER.stop))
        elif APP == "iptv" and plain and row.get("live") or APP == "radio" and PLAYING.get("row"):
            c.append((_("record"), self.record))
        if APP == "radio":
            if PLAYING.get("row"):
                c += [(_("song_save"), self.save_song), (_("stop"), self.stop_radio)]
            c.append((_("sleep"), self.ask_sleep))
        if APP == "iptv":
            if plain and row.get("live"):
                c.append((_("guide"), self.info))
            if row and row.get("gid"):
                locked = row["gid"] in self.settings.get("locked", []) or iptv.adult(row["gname"]) and row["gid"] not in self.settings.get("open", [])
                c += [(_("unlock_group") if locked and self.settings.get("pin") else _("lock_group"), lambda: self.toggle_lock(row)), (_("hide_group"), lambda: self.hide_group(row))]
            if level.kind == "channels" or row and row.get("gid") and row.get("kind") == "live":
                c.append((_("bouquet"), lambda: self.to_bouquet(row)))
            if row and row.get("key"):
                c.append((_("del_list"), lambda: self.delete_source(row["key"])))
        if level.rows and level.kind != "home":
            c.append((_("filter"), lambda: self.ask(_("filter"), self.apply_filter, level.filter, search=True)))
        if level.kind == "recent" and level.rows:
            c.append((_("clear"), self.clear_recent))
        if level.reload and level.kind == "list":
            c.append((_("refresh"), self.reload))
        c += [(_("direct"), self.ask_direct), (_("settings"), self.open_settings)]
        self.session.openWithCallback(lambda x: x and not self.closed and x[1](), ChoiceBox, title=core.native(_("options")), list=choice_rows(c))

    def reload(self):
        level = self.level()

        def done(rows):
            level.rows = rows
            self.refresh()
        self.worker(level.reload, done)

    def apply_filter(self, value):
        self.level().filter, self.level().index = value.strip(), 0
        self.refresh()

    def clear_recent(self):
        self.recent, self.resume = [], {}
        self.persist()
        self.rehome()

    def move_to_folder(self):
        row = self.selected()
        entry = next((f for f in self.favorites if f["url"] == row["url"]), None)
        if entry is None:
            return
        folders = sorted(set(f["folder"] for f in self.favorites if f.get("folder")))

        def put(name):
            name = core.clean(name, 40)
            if name:
                entry["folder"] = name
            else:
                entry.pop("folder", None)
            self.persist()
            self.rehome()
            self.open_favorites()
        rows = [(_("folder_none"), lambda: put(""))] + [(f, lambda f=f: put(f)) for f in folders] + [(_("folder_new"), lambda: self.ask(_("folder_new"), put))]
        self.session.openWithCallback(lambda x: x and x[1](), ChoiceBox, title=core.native(_("folder_move")), list=choice_rows(rows))

    def ask_direct(self):
        def play(url):
            url = iptv.fix_url(url)
            if core.valid_stream(url):
                row = core.item(url.split("://", 1)[1].split("/")[0].split("@")[-1], url)
                self.play_row(row)
            else:
                self.status(_("bad_url"))
        self.ask(_("direct"), play, "http://", "url")

    # --- nagrywanie, timer ------------------------------------------------------------------
    def record(self):
        row = PLAYING["row"] if APP == "radio" else self.selected()
        if not core.record_folder():
            self.status(_("no_space"))
            return

        def begin(url):
            programme = iptv.now_next(self.programmes(row))[0] if row.get("live") else None
            name = "%s %s" % (row["name"], programme[2]) if programme else row["name"]
            if RECORDER.start(name, url, row.get("ua", ""), row.get("ref", ""), APP == "radio"):
                self.session.open(MessageBox, core.native("%s\n\n%s" % (_("recording", n=name), _("rec_own"))), MessageBox.TYPE_INFO, timeout=6)
                self.show_status()
            else:
                self.status(_("no_space"))
        if row["url"].startswith("stalker:"):
            server = self.server
            self.worker(lambda: server.play_url(row), begin)
        elif core.valid_url(row["url"]):
            begin(row["url"])
        else:
            self.status(_("rec_hls"))

    def ask_sleep(self):
        rows = [("%d min" % n, n) for n in (15, 30, 45, 60, 90, 120)] + [(_("sleep_off"), 0)]

        def chosen(c):
            if c and not self.closed:
                SLEEP.set(self.session, c[1])
                self.show_status()
        self.session.openWithCallback(chosen, ChoiceBox, title=core.native(_("sleep")), list=choice_rows(rows))

    # --- PIN, grupy, lista kanalow dekodera ------------------------------------------------------
    def ask_pin(self, then):
        def check(value):
            if value == self.settings.get("pin"):
                then()
            else:
                self.status(_("pin_bad"))
        self.ask(_("pin"), check, kind="pin")

    def set_pin(self):
        def save(value):
            value = value.strip()
            if value and not re.match(r"^\d{4,8}$", value):
                self.status(_("pin_rule"))
                return
            self.settings["pin"] = value
            self.unlocked = set()
            self.persist()
            self.reopen_settings()
            self.status(_("pin_saved") if value else _("off"))

        def new():
            self.ask(_("pin_new"), save, kind="pin")
        self.ask_pin(new) if self.settings.get("pin") else new()

    def flip(self, key, value, on):
        rows = [x for x in self.settings.get(key, []) if x != value]
        self.settings[key] = rows + [value] if on else rows

    def regroup(self):
        self.persist()
        level = self.level()
        level.index = self.shelf.getSelectedIndex() or 0
        if level.kind == "groups" and level.reload:
            level.rows = level.reload()
        self.refresh()

    def toggle_lock(self, row):
        if not self.settings.get("pin"):
            self.status(_("pin_first"))
            return
        gid = row["gid"]

        def go():
            lock = not (gid in self.settings.get("locked", []) or iptv.adult(row["gname"]) and gid not in self.settings.get("open", []))
            self.flip("locked", gid, lock)
            self.flip("open", gid, not lock)
            self.unlocked.discard(gid)
            self.regroup()
        self.ask_pin(go)

    def hide_group(self, row):
        self.flip("hidden", row["gid"], True)
        self.regroup()

    def to_bouquet(self, row):
        group = row if row and row.get("gid") else None
        name = "%s – %s" % (group["gname"] if group else self.level().title, "IPTV by Paker")

        def save(rows):
            try:
                count = iptv.save_bouquet(name, rows, self.option("player", 0) or 4097)
                from enigma import eDVBDB
                eDVBDB.getInstance().reloadBouquets()
                self.status(_("bouquet_done") % count if count else _("cant_play"))
            except (IOError, OSError):
                self.status(_("save_error"))
        if not group:
            save([r for r in self.level().rows if not r.get("do")])
        elif self.locked("live", group["gname"]):
            self.status(_("pin_first") if not self.settings.get("pin") else _("pin"))
        elif self.playlist is not None:
            save([r for r in self.playlist.channels if r["group"] == group["gname"]])
        else:
            server = self.server
            self.worker(lambda: server.items("live", group["cid"]), save)

    # --- ustawienia --------------------------------------------------------------------------------
    def keep_option(self, key, value):
        self.settings[key] = value
        self.persist()

    def setting_rows(self):
        m, on = self.menu, lambda v: _("on") if v else _("off")

        def flip(key, default):
            def go():
                self.settings[key] = not self.option(key, default)
                self.reopen_settings()
            return go
        rows = []
        if APP != "video":
            rows.append(m("%s: %s" % (_("logos"), on(self.option("logos", True))), flip("logos", True)))
        if APP == "radio":
            rows.append(m("%s: %s" % (_("keep"), on(self.option("keep", False))), flip("keep", False)))
        else:
            rows.append(m("%s: %s" % (_("next_ep"), on(self.option("next_ep", True))), flip("next_ep", True)))
        players = self.players()
        now = self.option("player", 0)

        def turn():
            keys = [k for k, _n in players]
            self.settings["player"] = keys[(keys.index(now) + 1) % len(keys)] if now in keys else 0
            self.reopen_settings()
        if APP == "iptv":
            rows.append(m("%s: %s" % (_("guard"), on(self.option("guard", True))), flip("guard", True), _("guard_hint")))
            if self.option("guard", True) and not now:
                rows.append(m("%s: %s" % (_("spare"), on(self.option("spare", True))), flip("spare", True), _("spare_hint")))
        rows.append(m("%s: %s" % (_("player"), dict(players).get(now, _("auto"))), turn))
        if APP == "iptv" and os.path.exists("/usr/bin/opkg") and not self.has_exte():
            rows.append(m(_("exte"), self.install_exte, _("exte_hint")))
        if APP == "video":
            rows.append(m("%s: %s" % (_("subs_auto"), on(self.option("subs_auto", True))), flip("subs_auto", True), _("subs_hint")))

            def order():
                self.settings["sort"] = "name" if self.option("sort", "name") == "date" else "date"
                self.reopen_settings()
            rows.append(m("%s: %s" % (_("sort"), _("by_date") if self.option("sort", "name") == "date" else _("by_name")), order))
        if APP == "iptv":
            def guide(url):
                url = iptv.fix_url(url) if url.strip() not in ("", "http://") else ""
                if url and not core.valid_url(url):
                    self.status(_("bad_url"))
                    return
                self.settings["guide"], self.guide_state = url, ""
                self.reopen_settings()
                self.load_guide(True)
            rows += [m(_("guide_url"), lambda: self.ask(_("guide_url"), guide, self.settings.get("guide") or "http://", "url"), self.settings.get("guide") or _("auto")),
                     m("%s: %s" % (_("parental"), on(bool(self.settings.get("pin")))), self.set_pin, _("pin_set"))]
            if self.settings.get("hidden"):
                def restore():
                    self.settings["hidden"] = []
                    self.reopen_settings()
                rows.append(m(_("hidden"), restore, _("all"), count=len(self.settings["hidden"])))
        rows.append(m("%s %s" % (TITLE, VERSION), lambda: None, "pakersoft.com\npakersoft@gmail.com\n\nGNU GPL v3"))
        return rows

    @staticmethod
    def has_exte():
        return os.path.exists(EXTEPLAYER) and os.path.exists(SERVICEAPP)

    def install_exte(self):
        """ExtePlayer3 z serwera obrazu, ktory ma dekoder, wiec wersja zawsze do niego pasuje."""
        def ready():
            self.reopen_settings()
            self.session.openWithCallback(self.restart, MessageBox, update_text("restart"), MessageBox.TYPE_YESNO)
        self.install(EXTE_CMD, "%s?\n\n%s" % (_("exte"), _("exte_hint")), self.has_exte, ready, _("exte_fail"))

    def restart(self, yes):
        if yes:
            from Screens.Standby import TryQuitMainloop
            self.session.open(TryQuitMainloop, 3)

    def install(self, command, question, check, ready, problem):
        if self.shell is not None:
            return

        def finished(code, output):
            self.shell = None
            good = check()
            if not good:
                print("[Paker] instalacja: %s" % output[-400:])
            if self.closed:
                return
            self.status(_("ready") if good else problem)
            if good:
                ready()
            else:
                self.session.open(MessageBox, core.native(problem), MessageBox.TYPE_ERROR)

        def go(yes):
            if yes:
                self.status(core.text(update_text("installing")) + "…")
                job = Shell(command, finished)
                self.shell = job if job.done else None
        self.session.openWithCallback(go, MessageBox, core.native(question), MessageBox.TYPE_YESNO)

    # --- YouTube -----------------------------------------------------------------
    @staticmethod
    def youtube():
        """Osobna wtyczka YouTube (autor Taapat, GPL): sama szuka filmow, loguje sie i odtwarza."""
        from Components.PluginComponent import plugins
        for p in plugins.getPlugins([PluginDescriptor.WHERE_PLUGINMENU, PluginDescriptor.WHERE_EXTENSIONSMENU]):
            if os.path.basename((getattr(p, "path", None) or "").rstrip("/")) == "YouTube":
                return p
        return None

    def dress_youtube(self):
        """Dzwiek i miniatury we wtyczce YouTube."""
        self.tune_youtube()
        try:
            __import__(core.native("Plugins.Extensions.YouTube.YouTubeUi"))
            youtube.improve(sys.modules[core.native("Plugins.Extensions.YouTube.YouTubeUi")], picture)
        except Exception as e:
            print("[Paker] miniatury YouTube: %s" % e)

    def tune_youtube(self):
        """Osobny obraz i dzwiek (DASH) gra tylko ExtePlayer3; inaczej film jest niemy. Ustawiamy raz, potem rzadzi uzytkownik."""
        want = "exte" if self.has_exte() else "plain"
        if self.settings.get("yt_mode") == want:
            return
        try:
            __import__(core.native("Plugins.Extensions.YouTube.YouTubeUi"))
            from Components.config import config
            options = config.plugins.YouTube
            options.player.value = core.native("5002" if want == "exte" else "4097")
            options.useDashMP4.value = want == "exte"
            options.player.save()
            options.useDashMP4.save()
        except Exception as e:
            print("[Paker] ustawienia YouTube: %s" % e)
            return
        self.settings["yt_mode"] = want
        self.persist()

    def open_youtube(self):
        found = self.youtube()
        if found:
            if not self.has_exte() and not self.settings.get("yt_asked") and os.path.exists("/usr/bin/opkg"):
                self.settings["yt_asked"] = True
                self.persist()
                self.install(EXTE_CMD, _("yt_sound"), self.has_exte, lambda: self.session.openWithCallback(self.restart, MessageBox, update_text("restart"), MessageBox.TYPE_YESNO), _("exte_fail"))
                return
            self.dress_youtube()
            found(session=self.session)
            return
        if not os.path.exists("/usr/bin/opkg"):
            self.status(_("yt_fail"))
            return

        def check():
            if not os.path.isdir(YOUTUBE):
                return False
            from Components.PluginComponent import plugins
            from Tools.Directories import SCOPE_PLUGINS, resolveFilename
            try:
                plugins.readPluginList(resolveFilename(SCOPE_PLUGINS))
            except Exception as e:
                print("[Paker] lista wtyczek: %s" % e)
            return True

        def ready():
            again = self.youtube()
            if again:
                self.dress_youtube()
                again(session=self.session)
            else:
                self.session.openWithCallback(self.restart, MessageBox, update_text("restart"), MessageBox.TYPE_YESNO)
        self.install(YOUTUBE_CMD, _("yt_ask"), check, ready, _("yt_fail"))

    def players(self):
        """Ktorymi odtwarzaczami dysponuje ten dekoder."""
        out = [(0, _("auto")), (4097, "GStreamer (4097)"), (1, "DVB (1)")]
        if os.path.exists("/usr/bin/gstplayer") and os.path.exists(SERVICEAPP):
            out.append((5001, "GstPlayer (5001)"))
        if self.has_exte():
            out.append((5002, "ExtePlayer3 (5002)"))
        if os.path.exists("/var/lib/dpkg/status"):
            out.append((8193, "DreamOS (8193)"))
        return out

    def open_settings(self):
        self.active = "settings"
        self.open_rows(_("settings"), self.setting_rows(), "settings")

    def reopen_settings(self):
        self.persist()
        level = self.level()
        if level.kind == "settings":
            level.index = self.shelf.getSelectedIndex() or 0
            level.rows = self.setting_rows()
            self.refresh()

    # --- cyfry, wyjscie --------------------------------------------------------------------------------
    def digit(self, n):
        self.digits = (self.digits + "%d" % n)[-5:]
        self.status(self.digits)
        self.digit_timer.start(1200, True)

    def digits_done(self):
        self.digit_timer.stop()
        n, self.digits = int(self.digits or 0), ""
        index = next((i for i, r in enumerate(self.visible) if r.get("no") == n), n - 1)
        if 0 <= index < len(self.visible):
            self.shelf.moveToIndex(index)
        self.show_status()

    def persist(self):
        try:
            core.save_state(STATE, {"favorites": [core.record(r) for r in self.favorites], "recent": self.recent, "songs": self.songs,
                                    "settings": self.settings, "resume": self.resume})
        except (OSError, IOError, ValueError):
            self.status(_("save_error"))

    def back(self):
        if not self.busy and not self.sd and self.shelf.side() and self.visible:
            self.shelf.to_grid()
            return
        if self.busy:   # przerwanie wczytywania
            self.generation += 1
            self.busy = False
            self.refresh()
        elif self.level().filter:
            self.level().filter = ""
            self.refresh()
        elif len(self.stack) > 1:
            self.stack.pop()
            self.refresh()
        else:
            self.close()

    def cleanup(self):
        self.closed = True
        self.generation += 1
        for t in (self.poll_timer, self.detail_timer, self.digit_timer, self.watch_timer):
            t.stop()
        if not self.sd:
            self.shelf.close()
        if APP == "radio" and not self.option("keep", False):
            self.stop_radio()
        self.tv_on()


def main(session, **kwargs):
    session.open(PakerMedia)


def Plugins(**kwargs):
    # Enigma2 wola to przy przegladaniu wtyczek: plik na listy powstaje takze wtedy, gdy instalator pakietu go nie utworzyl.
    if APP == "iptv":
        try:
            core.ensure_iptv_playlists()
        except (OSError, IOError):
            print("[PakerIPTV] nie mozna utworzyc playlists.txt")
    return [descriptor({"iptv": -60, "radio": -50}.get(APP, -40), name=core.native(TITLE), description=core.native(_("desc_" + APP)),
            where=PluginDescriptor.WHERE_PLUGINMENU, icon=plugin_icon(), fnc=main, needsRestart=False)]
