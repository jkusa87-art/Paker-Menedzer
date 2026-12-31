# -*- coding: utf-8 -*-
# Menedzer aplikacji Paker na dekodery Enigma2.
from __future__ import absolute_import
import os
import time

from Components.ActionMap import ActionMap
from Components.PluginComponent import plugins
from Plugins.Plugin import PluginDescriptor
from Screens.MessageBox import MessageBox
from Screens.Screen import Screen
from Tools.Directories import SCOPE_PLUGINS, resolveFilename

from . import core, update
from .board import Board, Page, Tabs, cut
from .paker import ACCENT, Task, descriptor, native, pick, plugin_icon
from .texts import CODES, NAME, T
from .update import Shell


INK, SOFT = "#00f3f6fb", "#00b3bfd3"


def app_name():
    return pick(dict(zip(CODES, NAME)))


def _(key):
    return pick(dict(zip(CODES, T[key])))


def find_plugin(folder):
    for p in plugins.getPlugins(PluginDescriptor.WHERE_PLUGINMENU):
        if os.path.basename((getattr(p, "path", None) or "").rstrip("/")) == folder:
            return p
    return None


class PakerManager(Screen):
    def __init__(self, session):
        p = self.page = Page(self, app_name(), ACCENT, "#000b101b", "#00141b2a")
        p.head()
        self.tabs = Tabs(p, 36, 80, 232, 40, 5, 12, 20)
        self.tabs.changed = self.fill
        self.board = Board(p, 36, 128, 598, 92, 2, 4, 12, 8, (
            ("icon", "pic", 16, 18, 56, 56, 0, "", ()), ("name", "text", 88, 7, 370, 30, 20, "left", (INK,)),
            ("text", "text", 88, 37, 370, 22, 14, "left", (SOFT,)), ("state", "text", 88, 60, 370, 24, 14, "left", (SOFT, "#0086efac", "#00fdba74")),
            ("btn", "pic", 470, 26, 112, 40, 0, "", ()), ("do", "text", 474, 32, 104, 28, 15, "center", ("#00110b04", INK))), self.view, clear=True, tabs=self.tabs)
        p.label("message", 36, 280, 1208, 120, 22, SOFT, halign="center", z=6)
        p.box(0, 528, 1280, 82, "#00141b2a")
        p.label("name", 36, 530, 760, 28, 20, ACCENT, "#00141b2a")
        p.label("info", 36, 558, 760, 50, 15, INK, "#00141b2a", valign="top")
        p.label("ver", 820, 530, 424, 26, 15, SOFT, "#00141b2a", halign="right")
        p.label("ok", 820, 556, 424, 26, 16, ACCENT, "#00141b2a", halign="right")
        p.label("state", 820, 582, 424, 26, 15, SOFT, "#00141b2a", halign="right")
        p.keys()
        self.skin = p.xml()
        Screen.__init__(self, session)
        p.create()
        self["sub"].setText(_("desc"))
        self["side"].setText("pakersoft.com")
        self["blue"].setText(_("refresh"))
        self.board.onSelectionChanged.append(self.show_app)
        self.icon = {"sd": 32, "hd": 56, "fhd": 84}[p.size]
        self.apps, self.have, self.task, self.shell, self.busy, self.asked = [], {}, None, None, False, False
        self.batch = None   # "Aktualizuj wszystko": {queue, all, good, bad}
        self["actions"] = ActionMap(["OkCancelActions", "ColorActions", "DirectionActions", "ChannelSelectBaseActions", "MenuActions"], {
            "up": self.board.up, "down": self.board.down, "left": self.board.left, "right": self.board.right,
            "nextBouquet": self.board.pageUp, "prevBouquet": self.board.pageDown,
            "ok": self.enter, "cancel": self.leave, "red": self.ask_remove, "green": self.install, "yellow": self.yellow, "menu": self.remarks, "blue": self.load}, -1)
        self.onLayoutFinish.append(self.begin)
        self.onClose.append(self.cleanup)

    def begin(self):
        self.board.ready = True
        self.tabs.set([_("all")])
        self.page.see("message", False)
        self.load()

    def groups(self):
        """Zakladki jak na telefonie: wszystkie, dzialy z katalogu, zainstalowane."""
        out = [(None, _("all"))]
        for a in self.apps:
            if a.get("section") and isinstance(a.get("group"), dict) and a["section"] not in [k for k, _n in out]:
                out.append((a["section"], pick(a["group"])))
        return out[:4] + [("+", _("mine"))]

    def view(self, app):
        st = core.state(app, self.have)
        own = app["id"] == "manager"
        version = native(self.have.get(app["package"]) or app["version"]).split("-r")[0]
        hue = app.get("hue") if isinstance(app.get("hue"), int) else 25
        return {"card": "app-%d" % (int(hue + 22) % 360 // 45 * 45), "icon": native(core.icon_path(app, self.icon)), "name": cut(pick(app["names"]), 34), "text": cut(pick(app["desc"]).split("\n")[0], 46),
                "state": (0 if st == "new" else 1 if st == "ok" else 2, "%s  %s" % (_(st), version if st == "ok" else native(app["version"]))),
                "btn": "" if own and st == "ok" else "btn2" if st == "ok" else "btn",
                "do": "" if own and st == "ok" else (1 if st == "ok" else 0, cut({"new": _("install"), "update": _("upgrade"), "ok": self.big(_("open"))}[st], 13))}

    def big(self, word):
        """otworz -> Otworz (w tekstach jest mala litera, bo stoi po "OK -")."""
        word = word.decode("utf-8") if isinstance(word, bytes) else word
        return native(word[:1].upper() + word[1:])

    def cleanup(self):
        if self.task:
            self.task.cancel()
        if self.shell:
            self.shell.done = None

    def leave(self):
        # samej instalacji nie przerywamy w polowie, ale pobieranie mozna porzucic, a zawieszona instalacja nie blokuje wyjscia
        if self.shell and self.shell.done and time.time() - self.since < 180:
            return
        self.close()

    def waiting(self):
        """Programy z nowsza wersja; menedzer na koncu, bo podmienia sam siebie."""
        return sorted([a for a in self.apps if core.state(a, self.have) == "update"], key=lambda a: a["id"] == "manager")

    def yellow(self):
        if self.waiting():
            self.update_all()
        else:
            self.remarks()

    def remarks(self):
        self.session.open(MessageBox, _("remarks_info") + "\n\npakersoft.com/feedback\npakersoft@gmail.com\n\n" + _("remarks_box") + "\n" + core.about_box(self.have), MessageBox.TYPE_INFO)

    def current(self):
        return self.board.getCurrent()

    def load(self):
        if self.busy:
            return
        self.cleanup()
        self["state"].setText(_("loading"))
        self.task = Task(lambda t: core.load_catalog(), self.loaded)

    def loaded(self, result, error):
        self.apps, online = result or ([], False)
        self["state"].setText(_("online") if online else _("offline"))
        self.fill()
        if not self.asked:   # tylko raz na otwarcie, nie po "Odswiez"
            self.asked = True
            found = update.newer(self.apps, "enigma2-plugin-extensions-paker-manager") if online else None
            if found:
                update.ask(self.session, found[0], found[1], self.upgrade_self)

    def fill(self):
        self.have = core.installed()
        count = len(self.waiting())
        self["yellow"].setText("%s (%d)" % (_("upgrade_all"), count) if count else _("remarks"))   # uwagi sa zawsze pod MENU
        now = self.current()
        groups = self.groups()
        self.tabs.set([n for _k, n in groups])
        key = groups[self.tabs.index][0]
        shown = [a for a in self.apps if key is None or (a["package"] in self.have if key == "+" else a.get("section") == key)]
        self.board.index = next((i for i, a in enumerate(shown) if now and a["id"] == now["id"]), 0)
        self.board.setList(shown)
        self.show_app()

    def show_app(self):
        a = self.current()
        if not a:
            for n in ("name", "info", "ver", "ok", "red", "green"):
                self[n].setText("")
            return
        st, have = core.state(a, self.have), self.have.get(a["package"])
        self["name"].setText(pick(a["names"]))
        self["info"].setText(pick(a["desc"]))
        ver = "%s %s" % (_("version"), native(a["version"]))
        self["ver"].setText(ver + (", %s %s" % (_("have"), native(have)) if have and st == "update" else "") + ",  " + ("%.1f MB" % (a["size"] / 1048576.0) if a["size"] >= 1048576 else "%d KB" % (a["size"] // 1024 + 1)))
        self["green"].setText({"new": _("install"), "update": _("upgrade"), "ok": _("again")}[st])
        own = a["id"] == "manager"
        self["red"].setText(_("remove") if st != "new" and not own else "")
        self["ok"].setText("" if own and st == "ok" else "OK – " + (_("install") if st == "new" else _("upgrade") if st == "update" else _("open")))

    def upgrade_self(self):
        self.tabs.index = 0
        self.fill()
        self.board.setIndex(0)   # menedzer jest zawsze pierwszy
        self.install()

    # instalacja -----------------------------------------------------------
    def install(self):
        a = self.current()
        if a and not self.busy:
            self.fetch_app(a)

    def update_all(self):
        todo = self.waiting()
        if todo and not self.busy:
            self.batch = {"queue": todo[1:], "all": len(todo), "good": 0, "bad": []}
            self.fetch_app(todo[0])

    def step(self, key):
        b = self.batch
        return "%s%s: %s" % ("%d/%d  " % (b["all"] - len(b["queue"]), b["all"]) if b else "", _(key), pick(self.app["names"]))

    def fetch_app(self, a):
        self.busy, self.app = True, a
        self.fresh = a["package"] not in self.have
        self["state"].setText(self.step("downloading"))
        self.task = Task(lambda t: core.download(a, t), self.downloaded, self.progress)

    def progress(self, news):
        self["state"].setText("%s  %d%%" % (self.step("downloading"), news[-1]))

    def downloaded(self, path, error):
        if error:
            print("[PakerManager] pobieranie: %r" % error)
            self.fail(_("space") if isinstance(error, core.NoSpace) else _("bad") if isinstance(error, core.BadPackage) else _("net"))
            return
        self.path = path
        self["state"].setText("%s…" % self.step("installing"))
        self.since = time.time()
        self.shell = Shell(core.commands(self.app["package"], path), self.installed)

    def installed(self, code, output):
        try:
            os.unlink(self.path)
        except OSError:
            pass
        # opkg potrafi zwrocic 0 mimo bledu, wiec sprawdzamy, co naprawde jest zainstalowane
        have = core.installed().get(self.app["package"])
        if code or not have or core.version_key(have) != core.version_key(self.app["version"]):
            self.fail(_("failed") + "\n" + output[-400:])
            return
        if self.batch:
            self.batch["good"] += 1
            self.next()
            return
        self.finish()
        if not self.fresh or self.app["id"] == "manager":
            self.session.openWithCallback(self.restart, MessageBox, _("restart"), MessageBox.TYPE_YESNO)

    def finish(self):
        self.busy = False
        try:
            plugins.readPluginList(resolveFilename(SCOPE_PLUGINS))
        except Exception as e:
            print("[PakerManager] lista wtyczek: %s" % e)
        self["state"].setText("%s: %s" % (_("done"), pick(self.app["names"])))
        self.fill()

    def next(self):
        """Kolejny program z "Aktualizuj wszystko"; blad jednego nie zatrzymuje reszty, a o restart pytamy raz, na koncu."""
        b = self.batch
        self.fill()
        if b["queue"]:
            self.fetch_app(b["queue"].pop(0))
            return
        self.batch, bad = None, "\n\n".join(b["bad"])
        if not b["good"]:
            self.fail(bad)
            return
        self.finish()
        self["state"].setText("%s: %d/%d" % (_("done"), b["good"], b["all"]))
        self.session.openWithCallback(self.restart, MessageBox, (bad + "\n\n" if bad else "") + _("restart"), MessageBox.TYPE_YESNO)

    def fail(self, text):
        if self.batch:
            self.batch["bad"].append("%s: %s" % (pick(self.app["names"]), text[:300]))
            self.next()
            return
        self.busy = False
        self["state"].setText("")
        self.fill()
        self.session.open(MessageBox, text, MessageBox.TYPE_ERROR)

    def restart(self, yes):
        if yes:
            from Screens.Standby import TryQuitMainloop
            self.session.open(TryQuitMainloop, 3)

    # usuwanie i otwieranie -------------------------------------------------
    def ask_remove(self):
        a = self.current()
        if a and not self.busy and a["id"] != "manager" and a["package"] in self.have:
            self.app = a
            self.session.openWithCallback(self.remove, MessageBox, _("remove_ask") + "\n" + pick(a["names"]), MessageBox.TYPE_YESNO, default=False)

    def remove(self, yes):
        if yes:
            self.busy = True
            self["state"].setText("%s: %s…" % (_("removing"), pick(self.app["names"])))
            self.since = time.time()
            self.shell = Shell(core.commands(self.app["package"]), self.removed)

    def removed(self, code, output):
        if self.app["package"] in core.installed():
            self.fail(_("failed") + "\n" + output[-400:])
        else:
            self.finish()

    def enter(self):
        if self.tabs.focus:
            self.board.down()
        elif self.current() and core.state(self.current(), self.have) == "update":   # przycisk na kafelku mowi "Aktualizuj"
            self.install()
        else:
            self.open_app()

    def open_app(self):
        a = self.current()
        if not a or self.busy or a["id"] == "manager":
            return
        if a["package"] not in self.have:
            self.install()
            return
        p = find_plugin(a["folder"])
        if p:
            p(session=self.session)
        else:
            self.session.open(MessageBox, _("norun"), MessageBox.TYPE_INFO, timeout=8)


def main(session, **kwargs):
    session.open(PakerManager)


def Plugins(**kwargs):
    return [descriptor(-70, name=app_name(), description=_("desc"), where=w, icon=plugin_icon(), fnc=main)
            for w in (PluginDescriptor.WHERE_PLUGINMENU, PluginDescriptor.WHERE_EXTENSIONSMENU)]
