# -*- coding: utf-8 -*-
# Menedzer aplikacji Paker na dekodery Enigma2.
from __future__ import absolute_import
import os

from enigma import eConsoleAppContainer
from Components.ActionMap import ActionMap
from Components.Label import Label
from Components.PluginComponent import plugins
from Components.Sources.List import List
from Plugins.Plugin import PluginDescriptor
from Screens.MessageBox import MessageBox
from Screens.Screen import Screen
from Tools.Directories import SCOPE_PLUGINS, resolveFilename
from Tools.LoadPixmap import LoadPixmap

from . import core
from .paker import ACCENT, DIM, PANEL, TEXT, Skin, Task, native, pick
from .texts import CODES, NAME, T


def app_name():
    return pick(dict(zip(CODES, NAME)))


def _(key):
    return pick(dict(zip(CODES, T[key])))


def find_plugin(folder):
    for p in plugins.getPlugins(PluginDescriptor.WHERE_PLUGINMENU):
        if os.path.basename((getattr(p, "path", None) or "").rstrip("/")) == folder:
            return p
    return None


class Shell(object):
    """Polecenie systemowe bez blokowania telewizora."""

    def __init__(self, cmd, done):
        self.done, self.output = done, []
        self.app = eConsoleAppContainer()
        try:
            self.app.appClosed.append(self.closed)
            self.app.dataAvail.append(self.data)
        except AttributeError:  # DreamOS
            self.links = [self.app.appClosed.connect(self.closed), self.app.dataAvail.connect(self.data)]
        if self.app.execute(native(cmd)):
            self.closed(-1)

    def data(self, text):
        self.output.append(native(text))

    def closed(self, code):
        if self.done:
            done, self.done = self.done, None
            done(code, "".join(self.output))


class PakerManager(Screen):
    def __init__(self, session):
        s = Skin(app_name())
        s.frame()
        self.icon = 84 if s.k >= 1.4 else 56 if s.k >= 1 else 32
        s.box(30, 80, 640, 450, PANEL)
        s.listbox(30, 80, 640, 450, 75, (24, 19), (
            ("png", 12, 9, 56, 56, 0, "", ""),
            ("text", 84, 8, 540, 34, 0, "LEFT", TEXT),
            ("text", 84, 40, 540, 28, 1, "LEFT", DIM)))
        s.box(690, 80, 440, 450, PANEL)
        s.label("name", 710, 95, 400, 70, 26, ACCENT, PANEL, 'valign="center"')
        s.label("info", 710, 175, 400, 230, 21, TEXT, PANEL)
        s.label("ver", 710, 415, 400, 60, 19, DIM, PANEL)
        s.label("ok", 710, 485, 400, 34, 21, ACCENT, PANEL, 'valign="center"')
        self.skin = s.xml()
        Screen.__init__(self, session)
        for n in ("title", "side", "state", "red", "green", "yellow", "blue", "name", "info", "ver", "ok"):
            self[n] = Label("")
        self["title"].setText(app_name())
        self["side"].setText("pakersoft.com")
        self["blue"].setText(_("refresh"))
        self["yellow"].setText(_("remarks"))
        self["list"] = List([])
        self["list"].onSelectionChanged.append(self.show_app)
        self.apps, self.have, self.task, self.shell, self.busy = [], {}, None, None, False
        self["actions"] = ActionMap(["OkCancelActions", "ColorActions"], {
            "ok": self.open_app, "cancel": self.leave, "red": self.ask_remove, "green": self.install, "yellow": self.remarks, "blue": self.load}, -1)
        self.onLayoutFinish.append(self.load)
        self.onClose.append(self.cleanup)

    def cleanup(self):
        if self.task:
            self.task.cancel()

    def leave(self):
        # w trakcie instalacji nie zamykamy, zeby nie zostawic jej w polowie bez informacji
        if not self.busy:
            self.close()

    def remarks(self):
        self.session.open(MessageBox, _("remarks_info") + "\n\npakersoft.com/feedback\npakersoft@gmail.com", MessageBox.TYPE_INFO)

    def current(self):
        c = self["list"].getCurrent()
        return c[0] if c else None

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

    def fill(self):
        self.have = core.installed()
        index = self["list"].getIndex() or 0
        self["list"].setList([(a, LoadPixmap(native(core.icon_path(a, self.icon))), pick(a["names"]), _(core.state(a, self.have))) for a in self.apps])
        if self.apps:
            self["list"].setIndex(min(index, len(self.apps) - 1))
        self.show_app()

    def show_app(self):
        a = self.current()
        if not a:
            return
        st, have = core.state(a, self.have), self.have.get(a["package"])
        self["name"].setText(pick(a["names"]))
        self["info"].setText(pick(a["desc"]))
        ver = "%s %s" % (_("version"), native(a["version"]))
        self["ver"].setText(ver + (", %s %s" % (_("have"), native(have)) if have and st == "update" else "") + "\n" + ("%.1f MB" % (a["size"] / 1048576.0) if a["size"] >= 1048576 else "%d KB" % (a["size"] // 1024 + 1)))
        self["green"].setText({"new": _("install"), "update": _("upgrade"), "ok": _("again")}[st])
        own = a["id"] == "manager"
        self["red"].setText(_("remove") if st != "new" and not own else "")
        self["ok"].setText("" if own else "OK – " + (_("install") if st == "new" else _("open")))

    # instalacja -----------------------------------------------------------
    def install(self):
        a = self.current()
        if not a or self.busy:
            return
        self.busy, self.app = True, a
        self.fresh = a["package"] not in self.have
        self["state"].setText("%s: %s" % (_("downloading"), pick(a["names"])))
        self.task = Task(lambda t: core.download(a, t), self.downloaded, self.progress)

    def progress(self, news):
        self["state"].setText("%s: %s  %d%%" % (_("downloading"), pick(self.app["names"]), news[-1]))

    def downloaded(self, path, error):
        if error:
            print("[PakerManager] pobieranie: %r" % error)
            self.fail(_("space") if isinstance(error, core.NoSpace) else _("bad") if isinstance(error, core.BadPackage) else _("net"))
            return
        self.path = path
        self["state"].setText("%s: %s…" % (_("installing"), pick(self.app["names"])))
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

    def fail(self, text):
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
            self.shell = Shell(core.commands(self.app["package"]), self.removed)

    def removed(self, code, output):
        if self.app["package"] in core.installed():
            self.fail(_("failed") + "\n" + output[-400:])
        else:
            self.finish()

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
    return [PluginDescriptor(name=app_name(), description=_("desc"), where=w, icon="plugin.png", fnc=main)
            for w in (PluginDescriptor.WHERE_PLUGINMENU, PluginDescriptor.WHERE_EXTENSIONSMENU)]
