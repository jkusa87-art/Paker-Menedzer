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



def open_scan():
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
    tap("^OK$")
    find("^Documents & office$")
    state = ElementTree.fromstring(adb("exec-out","cat","/sdcard/paker-qa.xml"))
    boxes = {node.get("text"): node.get("checked")=="true" for node in state.iter("node")
             if node.get("package")==APP and node.get("checkable")=="true"}
    assert "Documents & office" in boxes and "Video & audio" in boxes, boxes
    return boxes


def save_choice(choice):
    tap("^Recommendations$")
    find("Remember only selected profiles")
    tap(choice)
    find("^Recommended apps$")
    find("Optional Paker alternatives")
    find("Office|PDF")
    tap("^OK$")
    find("^For me$")
    find("Local recommendations")


def restart():
    adb("shell","am","force-stop",APP)
    assert inspect("1.3.13","10313")==after


packages = adb("shell","pm","list","packages","-3")
original = open_scan()
assert not original["Documents & office"] and not original["Video & audio"], original
tap("^Documents & office$")
save_choice("^This session only$")
restart()
assert open_scan()==original
print("PASS: voluntary local recommendations with alternatives, temporary choice gone after restart",flush=True)
tap("^Documents & office$")
tap("^Video & audio$")
save_choice("^Remember$")
restart()
saved = open_scan()
assert saved["Documents & office"] and saved["Video & audio"], saved
print("PASS: two profiles retained after explicit consent and process restart",flush=True)
tap("^Cancel$")
tap("^Settings$")
tap("^Reset saved profile$")
find(r"1\.3\.13")
restart()
assert open_scan()==original
tap("^Cancel$")
assert packages == adb("shell","pm","list","packages","-3")
print("PASS: reset persisted across restart, no applications installed in Smart Scan",flush=True)
