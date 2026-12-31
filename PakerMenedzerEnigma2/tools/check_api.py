"""Sprawdza, czy wszystko, czego wtyczki używają z Enigmy2, jest w prawdziwych źródłach różnych obrazów.
Użycie: python3 tools/check_api.py <folder ze źródłami, np. atv80, pli92, vix…>"""
import pathlib, re, sys
NEED = {   # plik (bez .py) -> nazwy, które muszą w nim być
    "Components/MenuList": ("setList", "getSelectedIndex", "moveToIndex", "pageUp", "pageDown", "up", "down", "onSelectionChanged"),
    "Components/ActionMap": ("ActionMap", "NumberActionMap"), "Components/Language": ("getLanguage", "language"), "Components/Pixmap": ("Pixmap",), "Components/Label": ("Label",),
    "Components/Sources/List": ("List", "setList", "getCurrent", "getIndex", "setIndex", "onSelectionChanged"), "Components/PluginComponent": ("readPluginList", "getPlugins"),
    "Screens/InfoBar": ("MoviePlayer", "leavePlayer", "leavePlayerOnExit", "handleLeave", "doEofInternal", "InfoBarSubtitleSupport", "up", "down", "cur_service"), "Screens/ChoiceBox": ("ChoiceBox", "list", "title"),
    "Screens/VirtualKeyBoard": ("VirtualKeyBoard", "title"), "Screens/MessageBox": ("TYPE_YESNO", "TYPE_INFO", "TYPE_ERROR", "timeout", "default"), "Screens/Standby": ("TryQuitMainloop",),
    "Tools/LoadPixmap": ("LoadPixmap",), "Tools/Directories": ("SCOPE_PLUGINS", "resolveFilename"), "Plugins/Plugin": ("WHERE_PLUGINMENU", "WHERE_EXTENSIONSMENU", "needsRestart")}
KEYS = {"OkCancelActions": ("ok", "cancel"), "ColorActions": ("red", "green", "yellow", "blue"), "MenuActions": ("menu",), "DirectionActions": ("up", "down", "left", "right"),
        "ChannelSelectBaseActions": ("nextBouquet", "prevBouquet"), "EPGSelectActions": ("info",), "InfobarTeletextActions": ("startTeletext",), "InfobarSubtitleSelectionActions": ("subtitleSelection",), "NumberActions": tuple("0123456789")}
bad = 0
for tree in sorted(p for p in pathlib.Path(sys.argv[1]).iterdir() if (p / "lib/python/Screens/InfoBar.py").exists()):
    miss = []
    for name, words in NEED.items():
        files = [f for f in (tree / "lib/python" / (name + ".py"),) if f.exists()]
        src = "".join(f.read_text("utf-8", "replace") for f in files)
        miss += [name] if not src else ["%s.%s" % (name, w) for w in words if not re.search(r"\b%s\b" % w, src)]
    nav = "".join(f.read_text("utf-8", "replace") for f in list((tree / "lib/python").glob("Navigation*.py")) + [tree / "mytest.py", tree / "lib/python/StartEnigma.py"] if f.exists())
    miss += [w for w in ("instantiateDialog", "deleteDialog", "openWithCallback") if w not in nav]
    keys = re.sub(r"<!--.*?-->", "", (tree / "data/keymap.xml").read_text("utf-8", "replace"), flags=re.S)
    for ctx, acts in KEYS.items():
        body = "".join(re.findall(r'<map context="%s"[^>]*>(.*?)</map>' % ctx, keys, re.S))
        miss += ["%s:%s" % (ctx, a) for a in acts if 'mapto="%s"' % a not in body]
    print("%-8s %s" % (tree.name, "OK" if not miss else ", ".join(miss))); bad += bool(miss)
sys.exit(bad)
