# -*- coding: utf-8 -*-
"""Udawana Enigma2: pozwala uruchomic wtyczki na komputerze, na Pythonie 2.7 i 3."""
import os, sys, types
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

def mod(name, **kw):
    m = types.ModuleType(name); m.__dict__.update(kw); sys.modules[name] = m; return m

class Timer(object):
    all = []
    def __init__(self): self.callback = []; self.on = False; Timer.all.append(self)
    def start(self, ms, once): self.on, self.once, self.ms = True, once, ms
    def stop(self): self.on = False
def tick():
    for t in list(Timer.all):
        if t.on and t.ms != 8000:   # straznik dekodera obrazkow odzywa sie dopiero, gdy dekoder milczy
            t.on = not t.once
            for c in list(t.callback): c()

class Size(object):
    w, h = 1920, 1080
    def width(self): return Size.w
    def height(self): return Size.h
class Desk(object):
    def size(self): return Size()

RESERVED = set(n for n in dir(dict) if n[:2] != "__") | set("""show hide close execBegin execEnd doClose setTitle getTitle setFocus applySkin createGUIScreen deleteGUIScreen createSummary addSummary
removeSummary getRelatedScreen callLater setImage getImage setDesktop reloadSkin showHelp setAnimationMode screenContentChanged setStandAlone getStandAlone isStandAlone isAlreadyShown scale desktop instance
renderer parent helpList shown already_shown alreadyShown active_components summaries additionalWidgets mandatoryWidgets handledWidgets ignoreWidgets standAlone stand_alone close_on_next_exec""".split())
class Screen(dict):
    def __setattr__(self, name, value):
        assert name not in RESERVED or name in ("shown", "instance"), "pole ekranu Enigmy: " + name
        dict.__setattr__(self, name, value)
    def __init__(self, session): self.session = session; self.onLayoutFinish = []; self.onClose = []; self.closed = False; self.execing = True
    def close(self, *a):
        assert not self.closed; self.closed = True
        for c in self.onClose: c()
        if getattr(self, "callback", None): self.callback(*a)
    def show(self): self.shown = True
    def hide(self): self.shown = False
class Size2(object):
    def __init__(self, w, h): assert isinstance(w, int) and isinstance(h, int); self.w, self.h = w, h
    def width(self): return self.w
    def height(self): return self.h
class Instance(object):
    """Pole na ekranie: zapamietuje obrazek, miejsce i rozmiar."""
    def __init__(self): self.pixmap = self.at = self.box = None
    def setPixmap(self, p): assert p is not None; self.pixmap = p
    def move(self, p): self.at = (p.w, p.h)
    def resize(self, s): self.box = (s.w, s.h)
class Widget(object):
    shown = True
    def __init__(self, *a): self.instance = Instance()
    def show(self): self.shown = True
    def hide(self): self.shown = False
class Decoded(object):
    def __init__(self, path, w, h): self.path, self.s = path, Size2(w, h)
    def size(self): return self.s
class PicLoad(object):
    """Dekoder obrazkow: wynik przychodzi pozniej, jak w dekoderze; zepsuty plik nie daje danych."""
    real = staticmethod(lambda path, w, h: Decoded(path, w, h // 2))
    def __init__(self):
        self.cb = []; self.PictureData = self; self.data = None; self.t = Timer(); self.t.callback.append(lambda: [c("") for c in list(self.cb)])
    def get(self): return self.cb
    def setPara(self, p): assert len(p) == 7 and isinstance(p[6], str); self.p = p
    def startDecode(self, path): assert isinstance(path, str); self.data = PicLoad.real(path, self.p[0], self.p[1]); self.t.start(1, True); return 0
    def getData(self): return self.data
class Label(Widget):
    def __init__(self, t): Widget.__init__(self); self.text = t
    def setText(self, t):
        assert isinstance(t, str), repr(t)
        self.text = t
class List(object):
    def __init__(self, l): self.list = l; self.i = 0; self.onSelectionChanged = []
    def setList(self, l): self.list = l; self.i = min(self.i, max(0, len(l) - 1))
    def getCurrent(self): return self.list[self.i] if self.list else None
    def getIndex(self): return self.i
    def setIndex(self, i):
        self.i = i
        for c in self.onSelectionChanged: c()
class Container(object):
    """Uruchamia skrypt podstawiony przez test."""
    run = staticmethod(lambda cmd: (0, ""))
    log = []
    def __init__(self): self.appClosed = []; self.dataAvail = []
    def execute(self, cmd):
        assert isinstance(cmd, str); Container.log.append(cmd); code, out = Container.run(cmd)
        for c in self.dataAvail: c(out if isinstance(out, bytes) else out.encode("utf-8"))
        for c in self.appClosed: c(code)
        return 0
class MessageBox(object):
    TYPE_YESNO, TYPE_INFO, TYPE_WARNING, TYPE_ERROR = range(4)
class Session(object):
    def __init__(self): self.opened = []; self.answer = False; self.choice = None; self.nav = Nav(); self.calls = []
    def open(self, *a, **k): self.opened.append(a)
    def instantiateDialog(self, cls, *a, **k): return cls(self, *a, **k)
    def deleteDialog(self, d): d.close()
    def openWithCallback(self, cb, *a, **k):
        self.opened.append(a); self.calls.append((cb, a, k))
        if a and a[0] is MessageBox: cb(self.choice if "list" in k else self.answer)
        elif a and getattr(a[0], "__name__", "") == "PakerUpdate":   # ekran postepu dziala naprawde
            self.box = a[0](self, *a[1:], **k); self.box.callback = cb
            for c in self.box.onLayoutFinish: c()
class PD(object):
    WHERE_PLUGINMENU, WHERE_EXTENSIONSMENU = 1, 2
    def __init__(self, **k): self.__dict__.update(k)
class Plugins(object):
    items = []
    def getPlugins(self, w): return self.items
    def readPluginList(self, d): pass
class Menu(object):
    def __init__(self, rows): self.rows, self.index, self.onSelectionChanged = rows, 0, []
    def setList(self, rows):
        assert all(isinstance(r, str) for r in rows); self.rows = rows; self.index = 0
    def getSelectedIndex(self): return self.index
    def moveToIndex(self, i):
        self.index = i
        for c in self.onSelectionChanged: c()
    def up(self): self.moveToIndex(max(0, self.index - 1))
    def down(self): self.moveToIndex(min(len(self.rows) - 1, self.index + 1))
    pageUp, pageDown = up, down
class Ref(object):
    def __init__(self, kind, flags, url):
        assert isinstance(url, str); self.kind = self.type = kind; self.url = url
    def setName(self, n):
        assert isinstance(n, str); self.name = n
    def getName(self): return self.name
    def getPath(self): return self.url
class MoviePlayer(Screen):
    """Najwazniejsze zachowania odtwarzacza z openATV/OpenPLi: pyta przy wyjsciu, gora/dol otwiera liste nagran."""
    def __init__(self, session, service, slist=None, lastservice=None):
        Screen.__init__(self, session); self.cur_service = service; self.execing = True; self.asked = False
        self.last = session.nav.now; session.nav.playService(service); self.onClose.append(lambda: session.nav.playService(self.last))
    def leavePlayer(self): self.handleLeave("ask")
    def handleLeave(self, how): self.asked = True
    def showMovies(self): self.asked = True
    def up(self): self.showMovies()
    def subtitleSelection(self): self.system_menu = True
    def getCurrentServiceSubtitle(self): return self.session.nav.getCurrentService()
class Nav(object):
    def __init__(self): self.now = "TVP1"
    def getCurrentlyPlayingServiceReference(self): return self.now
    def playService(self, ref, forceRestart=False): self.now = ref; self.count = getattr(self, "count", 0) + 1
    def stopService(self): self.now = None
    def getCurrentService(self): return self
    def info(self): return self
    def seek(self): return self
    tags, at, total, sought = {}, 0, 0, None
    def getInfoString(self, k): return self.tags.get(k, "")
    rate, tracks = -1, None
    def getInfo(self, k): return self.rate
    def subtitle(self): return self
    def getSubtitleList(self): return self.tracks
    def getPlayPosition(self): return [0, self.at * 90000]
    def getLength(self): return [0, self.total * 90000]
    def seekTo(self, p): self.sought = p // 90000
LANG = ["pl_PL"]
class Language(object):
    def getLanguage(self): return LANG[0]
for p in ("Components", "Components.Sources", "Plugins", "Screens", "Tools"):
    mod(p)
mod("enigma", eServiceReference=Ref, eTimer=Timer, getDesktop=lambda n: Desk(), eConsoleAppContainer=Container, ePoint=Size2, eSize=Size2, ePicLoad=PicLoad,
    iServiceInformation=type("I", (), {"sTagArtist": 1, "sTagTitle": 2, "sFrameRate": 3}), eDVBDB=type("DB", (), {"getInstance": classmethod(lambda c: c), "reloadBouquets": classmethod(lambda c: setattr(c, "reloaded", True))}))
def amap(ctx, d, prio):
    assert all(isinstance(c, str) for c in ctx) and all(callable(f) for f in d.values()); return d
mod("Components.ActionMap", ActionMap=amap, NumberActionMap=amap)
mod("Components.Label", Label=Label); mod("Components.Language", language=Language())
mod("Components.PluginComponent", plugins=Plugins()); mod("Components.Sources.List", List=List)
mod("Plugins.Plugin", PluginDescriptor=PD); mod("Screens.MessageBox", MessageBox=MessageBox); mod("Screens.Screen", Screen=Screen)
mod("Screens.Standby", TryQuitMainloop="TryQuitMainloop")
mod("Tools.Directories", SCOPE_PLUGINS=0, resolveFilename=lambda s: "/"); mod("Tools.LoadPixmap", LoadPixmap=lambda p: p if isinstance(p, str) else 1 / 0)
mod("Components.MenuList", MenuList=Menu); mod("Components.Pixmap", Pixmap=Widget)
mod("Screens.ChoiceBox", ChoiceBox="ChoiceBox"); mod("Screens.VirtualKeyBoard", VirtualKeyBoard="VirtualKeyBoard"); mod("Screens.InfoBar", MoviePlayer=MoviePlayer)
