# -*- coding: utf-8 -*-
# Pytanie o nowa wersje zaraz po otwarciu programu: "Aktualizuj" albo "Pomin", tak samo jak na Androidzie i komputerze.
# build.py kopiuje ten plik do kazdej wtyczki razem z packages.py (pobieranie i sprawdzanie pakietow z menedzera).
from __future__ import absolute_import
import os

from enigma import eConsoleAppContainer
from Components.ActionMap import ActionMap
from Components.Label import Label
from Screens.MessageBox import MessageBox
from Screens.Screen import Screen

try:
    from . import packages
    from .update_texts import CODES, T
except ImportError:  # menedzer ma te czesci u siebie
    from . import core as packages
    from .texts import CODES, T
from .paker import ACCENT, Skin, Task, make_timer, native, pick, read_json, save_json

MANAGER = "enigma2-plugin-extensions-paker-manager"
SKIPPED = "/etc/enigma2/paker-pominiete.json"  # {pakiet: pominieta wersja}


def _(key):
    return pick(dict(zip(CODES, T[key])))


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


def newer(apps, package):
    """Wpis z katalogu, gdy jest nowszy niz zainstalowany i nie zostal pominiety."""
    have = packages.installed()
    for app in apps:
        if app["package"] == package and packages.state(app, have) == "update" and read_json(SKIPPED, {}).get(package) != app["version"]:
            return app, have[package]
    return None


def find(package):
    apps = packages.parse(packages.fetch(packages.CATALOG_URL, packages.MAX_CATALOG))
    return newer(apps, package) or newer(apps, MANAGER)   # nowego menedzera moze zaproponowac kazda wtyczka Paker


def ask(session, app, have, update):
    text = "%s\n\n%s\n%s" % (_("found"), pick(app["names"]), _("available").replace("{v}", native(app["version"])).replace("{m}", native(have)))

    def answer(choice):
        if choice == "update":
            update()
        elif choice == "skip":   # dotyczy tylko tej jednej wersji; EXIT pyta przy nastepnym otwarciu
            skipped = read_json(SKIPPED, {})
            skipped[app["package"]] = app["version"]
            try:
                save_json(SKIPPED, skipped)
            except (IOError, OSError) as e:
                print("[Paker] pomijanie wersji: %s" % e)
    session.openWithCallback(answer, MessageBox, text, MessageBox.TYPE_YESNO, list=[(_("upgrade"), "update"), (_("skip"), "skip")])


class PakerUpdate(Screen):
    """Pobranie, sprawdzenie i instalacja; oddaje None po przerwaniu, "" po udanej instalacji albo opis bledu."""

    def __init__(self, session, app):
        s = Skin(pick(app["names"]))
        s.W, s.H = 800, 200
        s.box(0, 0, s.W, 6, ACCENT)
        s.label("title", 30, 24, 740, 46, 28, extra='valign="center"')
        s.label("state", 30, 90, 740, 70, 24, extra='valign="center"')
        self.skin = s.xml()
        Screen.__init__(self, session)
        self["title"], self["state"] = Label("%s %s" % (pick(app["names"]), native(app["version"]))), Label("")
        self["actions"] = ActionMap(["OkCancelActions"], {"cancel": self.leave}, -1)
        self.app, self.path, self.shell, self.task = app, None, None, None
        self.onLayoutFinish.append(self.start)

    def start(self):
        self["state"].setText("%s…" % _("downloading"))
        self.task = Task(lambda t: packages.download(self.app, t), self.downloaded, self.progress)

    def leave(self):
        if self.shell is None:   # instalacji w polowie nie przerywamy
            self.task.cancel()
            self.close(None)

    def progress(self, news):
        self["state"].setText("%s  %d%%" % (_("downloading"), news[-1]))

    def downloaded(self, path, error):
        if error:
            print("[Paker] aktualizacja: %s" % type(error).__name__)
            self.close(_("space") if isinstance(error, packages.NoSpace) else _("bad") if isinstance(error, packages.BadPackage) else _("net"))
            return
        self.path = path
        self["state"].setText("%s…" % _("installing"))
        self.shell = True
        self.shell = Shell(packages.commands(self.app["package"], path), self.installed)

    def installed(self, code, output):
        try:
            os.unlink(self.path)
        except OSError:
            pass
        # opkg potrafi zwrocic 0 mimo bledu, wiec sprawdzamy, co naprawde jest zainstalowane
        have = packages.installed().get(self.app["package"])
        good = not code and have and packages.version_key(have) == packages.version_key(self.app["version"])
        self.close("" if good else _("failed") + "\n" + output[-400:])


class Updater(object):
    """Sprawdza w tle raz na otwarcie programu. Bez internetu nic nie pokazuje. Pyta dopiero, gdy ekran programu jest
    na wierzchu (nie na filmie ani na klawiaturze) i nic waznego nie trwa, np. nagrywanie."""

    def __init__(self, screen, package, busy=lambda: False):
        self.screen, self.package, self.busy, self.found = screen, package, busy, None
        self.timer = make_timer(self, self.show)
        screen.onClose.append(self.stop)
        self.task = Task(lambda t: find(package), self.checked)

    def stop(self):
        self.screen = None
        self.task.cancel()
        self.timer.stop()

    def checked(self, found, error):
        if error:
            print("[Paker] sprawdzanie wersji: %s" % type(error).__name__)
        if found and self.screen is not None:
            self.found = found
            self.timer.start(1000, False)

    def show(self):
        if self.screen is None or not self.screen.execing or self.busy():
            return
        self.timer.stop()
        app, have = self.found
        session = self.screen.session

        def restart(yes):
            if yes:
                from Screens.Standby import TryQuitMainloop
                session.open(TryQuitMainloop, 3)

        def finished(problem):
            if problem:
                session.open(MessageBox, problem, MessageBox.TYPE_ERROR)
            elif problem is not None:
                session.openWithCallback(restart, MessageBox, _("restart"), MessageBox.TYPE_YESNO)
        ask(session, app, have, lambda: session.openWithCallback(finished, PakerUpdate, app))
