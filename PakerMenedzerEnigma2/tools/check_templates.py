"""Przepuszcza szablon listy przez prawdziwy TemplatedMultiContent i MultiContent z openATV/OpenPLi."""
import sys, types, os, xml.etree.ElementTree as ET
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "tests")); import fake
sys.path.insert(0, sys.argv[1]); E2 = sys.argv[2]
from PakerManager import plugin as m
from PakerIPScanner import plugin as ip
skins = [m.PakerManager(None).skin, ip.PakerIPScanner(None).skin]
class Any(types.ModuleType):
    def __getattr__(self, n):
        if n.startswith("__"): raise AttributeError(n)
        if n[0].isupper() and "_" in n: return 1
        return type(n, (), {"__init__": lambda s, *a, **k: None, "TYPE_TEXT": 0, "TYPE_PIXMAP_ALPHATEST": 1, "orVertical": 0, "orHorizontal": 1, "orGrid": 2})
for n in list(sys.modules):
    if n.split(".")[0] in ("Components", "Tools"): del sys.modules[n]
sys.modules["enigma"] = Any("enigma"); s = Any("skin"); s.getSkinFactor = lambda: 1; s.parseColor = lambda c: c; sys.modules["skin"] = s
sl = types.ModuleType("Components.Converter.StringList"); sl.StringList = type("StringList", (), {"__init__": lambda s, a: None}); sys.path.insert(0, E2)
for n in ("Components.Converter.StringList",): sys.modules[n] = sl
lb = types.ModuleType("Components.Renderer.Listbox"); lb.Listbox = object; sys.modules["Components.Renderer.Listbox"] = lb
for n in ("Tools", "Tools.Directories", "Tools.LoadPixmap"): sys.modules[n] = Any(n)
from Components.Converter.TemplatedMultiContent import TemplatedMultiContent
for x in skins:
    t = TemplatedMultiContent(ET.fromstring(x).find(".//convert").text).template
    print("OK", len(t["template"]), "pol, wysokosc", t["itemHeight"])
