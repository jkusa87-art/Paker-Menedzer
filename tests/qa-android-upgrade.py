"""Disposable emulator only. No uninstall, permission grants or changes to device security."""
import re
import subprocess
import time
from xml.etree import ElementTree

APP = "io.github.jkusa87art.pakermenedzer"


def adb(*args, timeout=60):
    return subprocess.check_output(["adb", *args], timeout=timeout, text=True).strip()


def ui():
    adb("shell", "uiautomator", "dump", "/sdcard/paker-qa.xml", timeout=20)
    tree = ElementTree.fromstring(adb("exec-out", "cat", "/sdcard/paker-qa.xml"))
    return [(e.get("text") or e.get("content-desc") or "", e.get("bounds"), e.get("package"))
            for e in tree.iter("node")]


def find(pattern, seconds=30):
    end = time.monotonic() + seconds
    labels = []
    while time.monotonic() < end:
        try:
            labels = ui()
        except (ElementTree.ParseError, subprocess.SubprocessError):
            time.sleep(1)
            continue
        for label, bounds, package in labels:
            if package == APP and re.search(pattern, label, re.I):
                return bounds
        time.sleep(1)
    raise RuntimeError((pattern, [x[0][:80] for x in labels[:18]]))


def tap(pattern):
    left, top, right, bottom = map(int, re.findall(r"\d+", find(pattern)))
    adb("shell", "input", "tap", str((left+right)//2), str((top+bottom)//2))
    time.sleep(0.7)


def inspect(version, code):
    state = adb("shell", "dumpsys", "package", APP)
    assert "versionName=" + version in state
    assert "versionCode=" + code + " " in state
    first = re.search(r"firstInstallTime=([^\r\n]+)", state).group(1).strip()
    uid = re.search(r"uid:(\d+)", adb("shell","pm","list","packages","-U",APP)).group(1)
    activity = adb("shell", "cmd", "package", "resolve-activity", "--brief",
                   "-a", "android.intent.action.MAIN", "-c", "android.intent.category.LAUNCHER",
                   APP).splitlines()[-1].strip()
    assert activity.startswith(APP + "/"), activity
    result = adb("shell", "am", "start", "-W", "-n", activity)
    assert "Status: ok" in result, result
    find(re.escape(version))
    time.sleep(3)
    assert adb("shell","pidof",APP)
    print("Launch, UI and installed version verified", version, uid, first, flush=True)
    return uid, first


subprocess.run(["bash","tests/qa-export-file-manager.sh"], check=True)
print(adb("install","apk/stable.apk",timeout=180))
before = inspect("1.2.25","10225")
adb("shell","am","force-stop",APP)
print(adb("install","-r","apk/new.apk",timeout=180))
after = inspect("1.3.13","10313")
assert before == after, (before,after)
print("Same UID and firstInstallTime after in-place upgrade",flush=True)
# Refresh reads the current public version and checks asset availability asynchronously.
# A click during refresh dismisses Settings without opening any consent dialog.
for attempt in range(6):
    tap(r"^(Settings|Ustawienia)$")
    tap(r"^Smart Scan$")
    try:
        find(r"Allow local analysis|Czy zezwalasz na lokalną analizę", seconds=8)
        break
    except RuntimeError:
        if attempt == 5:
            raise
        find(r"1\.3\.13")
tap(r"^(Cancel|Anuluj)$")
find(r"1\.3\.13")
assert adb("shell","pidof",APP)
print("Smart Scan consent shown, cancelled and returned to main screen", flush=True)


# The only test file on the fresh device is the document saved by File Manager.
# Only interact with the platform document picker, never with an install prompt.
def choose_pack():
    end = time.monotonic() + 50
    opened = False
    while time.monotonic() < end:
        items = [item for item in ui() if item[2] in
                 ("com.android.documentsui", "com.google.android.documentsui")]
        for pattern in [r"^Paker\.pakerpack(?:\.json)?$", r"^(?:Show roots|Open navigation drawer)$", r"^Downloads$"]:
            if pattern.startswith("^(?:Show") and opened:
                continue
            hits = [b for text, b, _ in items if re.search(pattern,text,re.I)]
            if not hits:
                continue
            left, top, right, bottom = map(int, re.findall(r"\d+", hits[0]))
            adb("shell", "input", "tap", str((left+right)//2), str((top+bottom)//2))
            if pattern.startswith("^Paker"):
                return
            opened = True
            break
        time.sleep(1)
    raise RuntimeError(("No exported document found", [item[0] for item in items]))


packages = adb("shell", "pm", "list", "packages", "-3")
tap(r"^(Settings|Ustawienia)$")
try:
    find(r"^Import Paker pack$|^Wczytaj zestaw Paker$",seconds=5)
except RuntimeError:
    width, height = map(int, re.findall(r"\d+", adb("shell","wm","size"))[-2:])
    adb("shell", "input", "swipe", str(width//2), str(height*2//3),str(width//2), str(height//3),"450")
tap(r"^Import Paker pack$|^Wczytaj zestaw Paker$")
find(r"\.pakerpack\.json")
tap(r"^Choose file$|^Wybierz plik$")
choose_pack()
find(r"(Paker pack|Zestaw Paker) · 1/1",seconds=40)
tree = ElementTree.fromstring(adb("exec-out", "cat", "/sdcard/paker-qa.xml"))
rows = [node for node in tree.iter("node") if node.get("package")==APP and node.get("checkable")=="true"]
assert len(rows)==1 and rows[0].get("checked")=="false", [r.get("text") for r in rows]
tap("Office")
tap(r"^Show selected$|^Pokaż wybrane$")
find(r"Session pack|Zestaw na tę sesję")
find("Office")
assert packages == adb("shell", "pm", "list", "packages", "-3")
tap("^Clear pack$|^Wyczyść zestaw$")
find(r"1\.3\.13")
assert not any("Session pack" in x[0] or "Zestaw na tę sesję" in x[0] for x in ui())
print("PASS: SDK pack saved by File Manager, read using DocumentsUI, default unchecked, reviewed, cleared and no apps installed", flush=True)
