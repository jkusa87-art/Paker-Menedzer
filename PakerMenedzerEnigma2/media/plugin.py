# -*- coding: utf-8 -*-
# SPDX-License-Identifier: GPL-3.0-or-later
"""PakerSoft Enigma2 extension for Python 2.7 and 3."""
from __future__ import absolute_import, unicode_literals
import os
import threading
try:
    import queue
except ImportError:
    import Queue as queue
from xml.sax.saxutils import escape

from Components.ActionMap import ActionMap
from Components.Label import Label
from Components.MenuList import MenuList
from Components.Pixmap import Pixmap
from Plugins.Plugin import PluginDescriptor
from Screens.ChoiceBox import ChoiceBox
from Screens.Screen import Screen
from Screens.VirtualKeyBoard import VirtualKeyBoard
from enigma import eServiceReference, eTimer, getDesktop

from . import core
from .paker import BG as _BG, KEYS, PANEL as _PANEL, ROW as _ROW, lang, pick
from .settings import ACCENT, APP, NAMES, PACKAGE, VERSION
from .texts import CODES, T

BG, PANEL, ROW, TEXT, MUTED = _BG, _PANEL, _ROW, "#ffffff", "#a9b8c6"
STATE = "/etc/enigma2/%s.json" % PACKAGE


def _(key):
    return core.text(pick(dict(zip(CODES, T[key]))))


TITLE = core.text(pick(NAMES))


def country():
    """Kraj z ustawien dekodera, np. pl_PL -> PL."""
    try:
        from Components.Language import language
        code = language.getLanguage()[3:5].upper()
    except Exception:
        code = ""
    return core.text(code) if len(code) == 2 and code.isalpha() else {"pl": "PL", "de": "DE", "cs": "CZ", "sk": "SK", "uk": "UA"}.get(core.text(lang()), "GB")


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


def brand(scale):
    """Logo w gotowym rozmiarze, bo starsze dekodery nie skaluja obrazkow."""
    return os.path.join(os.path.dirname(os.path.abspath(__file__)), "brand-%s.png" % ("fhd" if scale >= 1.4 else "hd"))


def build_skin(width, height):
    if width <= 800:
        return build_sd_skin(width, height)

    scale = min(width / 1280.0, height / 720.0)
    def xy(x, y):
        return "%d,%d" % (round(x * scale), round(y * scale))
    def font(n):
        return "Regular;%d" % max(12, round(n * scale))
    def label(name, x, y, w, h, size, fg=TEXT, bg=BG, valign="center", extra=""):
        return ('<widget name="%s" position="%s" size="%s" font="%s" foregroundColor="%s"'
                ' backgroundColor="%s" transparent="0" valign="%s"%s />'
                % (name, xy(x, y), xy(w, h), font(size), fg, bg, valign, extra))
    def box(x, y, w, h, color):
        return '<eLabel position="%s" size="%s" backgroundColor="%s" zPosition="-1" />' % (xy(x, y), xy(w, h), color)
    out = ['<screen name="PakerMedia%s" position="center,center" size="%s" flags="wfNoBorder" backgroundColor="%s">' %
           (APP, xy(1184, 648), BG)]
    out.append('<widget name="brand" position="%s" size="%s" pixmap="%s" alphatest="blend" scale="1" />' %
               (xy(28, 14), xy(80, 80), escape(brand(scale), {'"': '&quot;'})))
    out += [label("headline", 126, 14, 1026, 43, 29),
            label("subtitle", 126, 57, 1026, 34, 20, MUTED),
            '<widget name="items" position="%s" size="%s" font="%s" itemHeight="%d" scrollbarMode="showOnDemand" backgroundColor="%s" foregroundColor="%s" backgroundColorSelected="%s" foregroundColorSelected="#ffffff" />' %
            (xy(28, 108), xy(730, 436), font(24), max(24, round(44*scale)), PANEL, TEXT, ROW),
            box(784, 108, 368, 436, PANEL), box(0, 0, 1184, 6, ACCENT),
            label("detail_head", 802, 116, 332, 42, 24, ACCENT, PANEL),
            label("detail", 802, 162, 332, 230, 22, TEXT, PANEL, "top"),
            label("status", 802, 400, 332, 134, 20, MUTED, PANEL, "bottom")]
    for i, (name, color) in enumerate(KEYS):
        out += [label(name, 28 + i * 284, 556, 272, 38, 21, extra=' halign="center"'), box(28 + i * 284, 596, 272, 5, color)]
    out.append(label("footer", 28, 610, 1124, 26, 16, MUTED))
    return "".join(out) + "</screen>"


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
            '<widget name="items" position="%s" size="%s" font="Regular;%d" itemHeight="%d" scrollbarMode="showOnDemand" backgroundColor="%s" foregroundColor="%s" backgroundColorSelected="%s" foregroundColorSelected="#ffffff" />' %
            (xy(14, 64), xy(652, 326), max(14, int(round(22 * scale))), max(24, int(round(32 * scale))), PANEL, TEXT, ROW),
            box(0, 0, 680, 4, ACCENT),
            label("detail_head", 14, 394, 652, 22, 17, ACCENT),
            label("detail", 14, 417, 652, 32, 17),
            label("status", 14, 450, 652, 26, 16, MUTED)]
    for i, (name, color) in enumerate(KEYS):
        out += [label(name, 14 + i * 164, 480, 158, 26, 16, extra=' halign="center"'), box(14 + i * 164, 508, 158, 4, color)]
    out.append(label("footer", 14, 515, 652, 18, 14, MUTED))
    return "".join(out) + "</screen>"


def player_class():
    """Odtwarzacz systemowy, ale bez pytan o liste nagran i usuwanie pliku; w IPTV gora/dol i CH+/CH- zmieniaja kanal."""
    from Screens.InfoBar import MoviePlayer

    class PakerPlayer(MoviePlayer):
        def __init__(self, session, service, neighbour=None):
            self.neighbour = neighbour
            MoviePlayer.__init__(self, session, service)
            self.skinName = "MoviePlayer"

        def handleLeave(self, how):
            self.is_closing = True
            self.close()

        def leavePlayerOnExit(self):
            self.leavePlayer()

        def doEofInternal(self, playing):
            if self.execing and playing:
                self.handleLeave("quit")

        def showMovies(self):
            pass

        def paker_zap(self, step):
            ref = self.neighbour(step) if self.neighbour else None
            if ref is not None:
                self.cur_service = ref
                self.session.nav.playService(ref)
                if hasattr(self, "doShow"):
                    self.doShow()

        def up(self):
            self.paker_zap(1)

        def down(self):
            self.paker_zap(-1)

        channelUp, channelDown = up, down

    return PakerPlayer


class PakerMedia(Screen):
    def __init__(self, session):
        size = getDesktop(0).size()
        self.sd = size.width() <= 800
        self.skin = core.native(build_skin(size.width(), size.height()))
        Screen.__init__(self, session)
        self["brand"] = Pixmap()
        self["headline"] = make_label(TITLE)
        self["subtitle"] = make_label(_("desc_" + APP) + "  ·  " + VERSION)
        self["items"] = MenuList([])
        self["detail_head"] = make_label(_("selected"))
        self["detail"] = make_label("")
        self["status"] = make_label(_("ready"))
        self["red"] = make_label(_("close"))
        self["green"] = make_label(_("primary_" + APP))
        self["yellow"] = make_label(_("favorites"))
        self["blue"] = make_label(_("options"))
        self["footer"] = make_label(_("hint"))
        self["actions"] = ActionMap([core.native(ctx) for ctx in ("OkCancelActions", "ColorActions", "MenuActions", "DirectionActions")], {
            "ok": self.activate, "cancel": self.back, "red": self.back,
            "green": self.primary, "yellow": self.toggle_favorites, "blue": self.options,
            "menu": self.options, "up": self["items"].up, "down": self["items"].down,
            "left": self["items"].pageUp, "right": self["items"].pageDown}, -2)
        self.state = core.load_state(STATE)
        self.favorites = self.state.get("favorites", [])
        self.catalog = self.state.get("catalog", [])
        self.visible = []
        self.show_favorites = False
        self.group = ""
        self.filter = ""
        self.folder = None
        self.started_radio = False
        self.closed = False
        self.busy = False
        self.previous = current_service(session.nav)
        self.results = queue.Queue()
        self.timer = eTimer()
        self.timer_callbacks = None
        self.timer_connection = None
        if hasattr(self.timer, "callback"):
            self.timer_callbacks = self.timer.callback
        elif hasattr(self.timer.timeout, "get"):
            self.timer_callbacks = self.timer.timeout.get()
        else:
            self.timer_connection = self.timer.timeout.connect(self.poll)
        if self.timer_callbacks is not None:
            self.timer_callbacks.append(self.poll)
        self["items"].onSelectionChanged.append(self.selection)
        self.onLayoutFinish.append(self.initialize)
        self.onClose.append(self.cleanup)

    def set_text(self, name, value):
        self[name].setText(core.native(value))

    def initialize(self):
        # MenuList uses a native listbox, and old skins may ignore font/itemHeight.
        width = getDesktop(0).size().width()
        height = getDesktop(0).size().height()
        try:
            from enigma import gFont
            scale = min(width / 720.0, height / 576.0) if self.sd else min(width / 1280.0, height / 720.0)
            self["items"].l.setFont(gFont(core.native("Regular"), max(14, int(round((22 if self.sd else 24) * scale)))))
            self["items"].l.setItemHeight(max(24, int(round((32 if self.sd else 44) * scale))))
        except (AttributeError, TypeError, ImportError):
            pass
        self.refresh()
        if APP == "radio" and not self.catalog:
            self.fetch_catalog("")
        elif APP == "iptv":
            try:
                sources = core.configured_playlists() + core.xtream_sources()
                if len(sources) == 1:
                    self.import_playlist(sources[0])
                elif sources and not self.catalog:
                    self.pick_playlist()
                elif not self.catalog:
                    self.set_text("detail", core.IPTV_PLAYLISTS)
            except (OSError, IOError, ValueError):
                self.set_text("status", _("load_error"))
        elif APP == "video" and not self.catalog:
            self.open_folder("/media")

    def selection(self):
        entry = self.selected()
        if entry:
            self.set_text("detail", entry["name"] + ("  ·  " if self.sd else "\n\n") + (_("folder") if entry.get("directory") else entry.get("group", "")))
        else:
            self.set_text("detail", _("empty"))

    def selected(self):
        try:
            i = self["items"].getSelectedIndex()
            return self.visible[i] if 0 <= i < len(self.visible) else None
        except (AttributeError, TypeError):
            return None

    def refresh(self):
        source = self.favorites if self.show_favorites else self.catalog
        self.visible = [r for r in source if (not self.group or r.get("group") == self.group)
                        and (not self.filter or core.folded(self.filter) in core.folded(r["name"]))]
        names = ["[ %s ]" % r["name"] if r.get("directory") else r["name"] for r in self.visible]
        self["items"].setList([core.native(name) for name in names])
        self.set_text("status", "%s: %d" % (_("favorites") if self.show_favorites else _("library"), len(self.visible)))
        self.selection()

    def persist(self):
        try:
            # Local folder listings are rebuilt; never persist directory shortcuts.
            catalog = [] if APP == "video" else self.catalog
            core.save_state(STATE, {"favorites": self.favorites, "catalog": catalog})
        except (OSError, IOError, ValueError):
            self.set_text("status", _("save_error"))

    def worker(self, function, on_done):
        if self.busy:
            self.set_text("status", _("loading"))
            return
        self.busy = True
        self.set_text("status", _("loading"))
        # Do not dereference Screen after Enigma2 calls doClose()/clears its dict.
        results = self.results
        def task():
            try:
                results.put((on_done, function(), True))
            except Exception:
                results.put((on_done, None, False))
        thread = threading.Thread(target=task)
        thread.daemon = True
        thread.start()
        self.timer.start(200, False)

    def poll(self):
        if self.closed:
            return
        try:
            callback, result, ok = self.results.get_nowait()
        except queue.Empty:
            return
        self.timer.stop()
        self.busy = False
        if ok:
            callback(result)
        else:
            self.set_text("status", _("load_error"))

    def replace(self, rows):
        self.catalog = rows
        self.show_favorites = False
        self.group = self.filter = ""
        self.refresh()
        self.persist()

    def fetch_catalog(self, query):
        if query is not None:
            self.worker(lambda: core.radio_catalog(query, country()), self.replace)

    def ask(self, title, callback, text=""):
        def convert(value):
            if not self.closed:
                callback(None if value is None else core.text(value))
        self.session.openWithCallback(convert, VirtualKeyBoard, title=core.native(title), text=core.native(text))

    def primary(self):
        if APP == "radio":
            self.ask(_("ask_station"), self.fetch_catalog)
        elif APP == "iptv":
            self.pick_playlist()
        else:
            choices = [(p, p) for p in ("/media", "/mnt", "/hdd") if os.path.isdir(p)]
            self.session.openWithCallback(self.choose_folder, ChoiceBox, title=core.native(_("primary_video")), list=choice_rows(choices))

    def choose_folder(self, choice):
        if choice:
            self.open_folder(choice[1])

    def open_folder(self, path):
        def done(rows):
            self.folder = core.text(path)
            self.replace(rows)
        self.worker(lambda: core.media_entries(path), done)

    def pick_playlist(self):
        """Najpierw pliki z pendrive'a: dlugi adres trudno wpisac pilotem."""
        rows = []
        if APP == "iptv":
            try:
                # Do not expose provider usernames/passwords in the choice labels.
                rows = [(_("config_list") + " %d" % (i + 1), source)
                        for i, source in enumerate(core.configured_playlists())]
            except (OSError, IOError, ValueError):
                self.set_text("status", _("load_error"))
            try:
                rows += [("Xtream Codes %d" % (i + 1), source)
                         for i, source in enumerate(core.xtream_sources())]
            except (OSError, IOError, ValueError):
                self.set_text("status", _("load_error"))
        rows += [(p, p) for p in core.playlists() if not any(value == p for label, value in rows)]
        if APP == "iptv":
            rows.append((_("xtream_add"), "xtream:add"))
        rows.append((_("type_url"), ""))
        self.session.openWithCallback(self.playlist_picked, ChoiceBox, title=core.native(_("pick_list")), list=choice_rows(rows))

    def playlist_picked(self, choice):
        if not choice or self.closed:
            return
        if choice[1] == "xtream:add":
            self.add_xtream()
        elif choice[1]:
            self.import_playlist(choice[1])
        else:
            self.ask(_("ask_url"), self.import_playlist, "http://")

    def add_xtream(self):
        if self.busy or self.closed:
            return
        self.ask(_("xtream_host"), self.xtream_server, "https://")

    def xtream_server(self, server):
        if server is None or self.closed:
            return
        # Validate before asking for credentials; never implicitly downgrade HTTPS.
        try:
            core.xtream_url(server, "test", "test")
        except ValueError:
            self.set_text("status", _("bad_url"))
            return
        self.ask(_("xtream_user"), lambda username: self.xtream_username(server, username))

    def xtream_username(self, server, username):
        if username is None or self.closed:
            return
        if not username.strip():
            self.set_text("status", _("xtream_invalid"))
            return
        self.ask(_("xtream_pass"), lambda password: self.xtream_password(server, username, password))

    def xtream_password(self, server, username, password):
        if password is None or self.closed:
            return
        try:
            source = core.xtream_url(server, username, password)
        except ValueError:
            self.set_text("status", _("xtream_invalid"))
            return
        def load():
            rows = core.load_playlist(source)
            core.add_xtream_source(source)
            return rows
        self.worker(load, self.replace)

    def delete_xtream(self):
        try:
            sources = core.xtream_sources()
        except (OSError, IOError, ValueError):
            self.set_text("status", _("load_error"))
            return
        choices = [("Xtream Codes %d" % (i + 1), source) for i, source in enumerate(sources)]
        if choices:
            self.session.openWithCallback(self.xtream_delete_selected, ChoiceBox, title=core.native(_("xtream_remove")), list=choice_rows(choices))

    def xtream_delete_selected(self, choice):
        if choice and not self.closed:
            try:
                core.remove_xtream_source(choice[1])
            except (OSError, IOError, ValueError):
                self.set_text("status", _("save_error"))

    def import_playlist(self, source):
        if source:
            self.worker(lambda: (core.load_configured_playlist if APP == "iptv" else core.load_playlist)(source.strip()), self.replace)

    def toggle_favorites(self):
        self.show_favorites = not self.show_favorites
        self.group = self.filter = ""
        self.refresh()

    def favorite(self):
        row = self.selected()
        if not row or row.get("directory"):
            return
        if any(f["url"] == row["url"] for f in self.favorites):
            self.favorites = [f for f in self.favorites if f["url"] != row["url"]]
        else:
            self.favorites.append(row)
        self.refresh()
        self.persist()

    def options(self):
        choices = [(_("fav_toggle"), "favorite"),
                   (_("filter"), "filter"),
                   (_("direct"), "direct")]
        if APP == "iptv":
            choices.append((_("groups"), "groups"))
            choices.append((_("xtream_remove"), "xtream_remove"))
        if APP == "radio":
            choices.append((_("country"), "refresh"))
            choices.append((_("primary_iptv"), "playlist"))
            choices.append((_("stop"), "stop"))
        if APP == "video" and self.folder:
            choices.append((_("parent"), "parent"))
        self.session.openWithCallback(self.option_selected, ChoiceBox, title=core.native(_("options")), list=choice_rows(choices))

    def option_selected(self, choice):
        if not choice:
            return
        action = choice[1]
        if action == "favorite":
            self.favorite()
        elif action == "filter":
            self.ask(_("filter"), self.apply_filter)
        elif action == "direct":
            self.ask(_("direct"), self.direct, "http://")
        elif action == "xtream_remove":
            self.delete_xtream()
        elif action == "groups":
            source = self.favorites if self.show_favorites else self.catalog
            choices = [(_("all"), "")] + [(g, g) for g in core.groups(source)]
            self.session.openWithCallback(self.choose_group, ChoiceBox, title=core.native(_("groups")), list=choice_rows(choices))
        elif action == "refresh":
            self.fetch_catalog("")
        elif action == "playlist":
            self.pick_playlist()
        elif action == "stop":
            self.restore_radio()
        elif action == "parent":
            parent = os.path.dirname(self.folder.rstrip("/"))
            if parent and parent != "/":
                self.open_folder(parent)
            else:
                self.primary()

    def choose_group(self, choice):
        if choice:
            self.group = choice[1]
            self.filter = ""
            self.refresh()

    def apply_filter(self, value):
        if value is not None:
            self.filter = value.strip()
            self.refresh()

    def direct(self, url):
        if url:
            url = url.strip()
            if core.valid_url(url):
                self.play(core.item(url.split("://", 1)[1].split("/")[0], url))
            else:
                self.set_text("status", _("bad_url"))

    def activate(self):
        row = self.selected()
        if not row:
            return
        if row.get("directory"):
            self.open_folder(row["url"])
        else:
            self.play(row)

    def play(self, row):
        url = row["url"]
        if not core.valid_url(url) and not (url.startswith("/") and os.path.isfile(core.native(url))):
            self.set_text("status", _("gone"))
            return
        try:
            ref = eServiceReference(core.service_type(url), 0, core.native(url))
            ref.setName(core.native(row["name"]))
            if APP == "radio":
                self.started_radio = True
                result = self.session.nav.playService(ref)
                if result not in (0, None):
                    self.restore_radio()
                    self.set_text("status", _("unsupported"))
                else:
                    self.set_text("status", _("playing") % row["name"])
            else:
                self.session.openWithCallback(self.movie_closed, player_class(), ref, self.neighbour if APP == "iptv" else None)
        except Exception:
            self.set_text("status", _("unsupported"))

    def neighbour(self, step):
        """Nastepny kanal z biezacej listy; zaznaczenie idzie razem z nim."""
        rows = [i for i, r in enumerate(self.visible) if core.valid_url(r["url"])]
        if self.closed or not rows:
            return None
        now = self["items"].getSelectedIndex()
        at = rows[(rows.index(now) + step) % len(rows)] if now in rows else rows[0]
        self["items"].moveToIndex(at)
        ref = eServiceReference(4097, 0, core.native(self.visible[at]["url"]))
        ref.setName(core.native(self.visible[at]["name"]))
        return ref

    def movie_closed(self, *args):
        if not self.closed:
            self.refresh()

    def restore_radio(self):
        if self.started_radio:
            self.started_radio = False
            try:
                if self.previous is not None:
                    self.session.nav.playService(self.previous)
                else:
                    self.session.nav.stopService()
            except Exception:
                pass
            if not self.closed:
                self.set_text("status", _("stopped"))

    def back(self):
        if self.show_favorites or self.group or self.filter:
            self.show_favorites = False
            self.group = self.filter = ""
            self.refresh()
        else:
            self.close()

    def cleanup(self):
        self.closed = True
        self.timer.stop()
        if self.timer_callbacks is not None and self.poll in self.timer_callbacks:
            self.timer_callbacks.remove(self.poll)
        self.timer_connection = None
        self.restore_radio()


def main(session, **kwargs):
    session.open(PakerMedia)


def Plugins(**kwargs):
    # Enigma2 calls this when scanning installed extensions.  Create IPTV
    # configuration even if the package's postinst was deferred and no
    # IPTV screen has been opened yet.  Retry later if /etc is unavailable.
    if APP == "iptv":
        try:
            core.ensure_iptv_playlists()
        except (OSError, IOError):
            print("[PakerIPTV] Cannot initialize playlist configuration")
    return [PluginDescriptor(name=core.native(TITLE), description=core.native(_("desc_" + APP)),
            where=PluginDescriptor.WHERE_PLUGINMENU, icon=core.native("plugin.png"), fnc=main, needsRestart=False)]
