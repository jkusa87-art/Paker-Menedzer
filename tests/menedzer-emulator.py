#!/usr/bin/env python3
"""Menedżer na emulatorze: telefon, tablet, radio samochodowe (bez baterii) albo prawdziwy Android TV. Argumenty: .apk, folder na zdjęcia, telefon|telewizor."""
import os, re, subprocess, sys, time, xml.etree.ElementTree as ET
APK, OUT, KIND = sys.argv[1:4]; os.makedirs(OUT, exist_ok=True)
PKG = "io.github.jkusa87art.pakermenedzer"; bad = n = 0
def sh(*a, raw=False):
    r = subprocess.run(["adb", *a], capture_output=True); return r.stdout if raw else r.stdout.decode("utf-8", "replace")
def cmd(s): return sh("shell", s)
def check(ok, what):
    global bad; print(("OK   " if ok else "BŁĄD ") + what, flush=True); bad += not ok
def shot(name):
    global n; n += 1; time.sleep(1); open(f"{OUT}/{KIND}-{n:02}-{name}.png", "wb").write(sh("exec-out", "screencap", "-p", raw=True))
def nodes():
    for _ in range(4):
        x = sh("exec-out", "uiautomator dump /dev/tty 2>/dev/null"); i, j = x.find("<?xml"), x.rfind("</hierarchy>")
        if i >= 0 and j > 0:
            r = []
            for e in ET.fromstring(x[i:j + 12].split("?>", 1)[1]).iter("node"):
                a, b, c, d = map(int, re.findall(r"-?\d+", e.get("bounds"))); r.append(((e.get("text") or "").replace("\u00a0", " "), (a + c) // 2, (b + d) // 2, e.get("content-desc") or ""))
            return r
        time.sleep(1)
    return []
def find(text, wait=8, scroll=0):
    end = time.time() + wait
    while True:
        m = [x for x in nodes() if re.fullmatch(text, x[0], re.S) or re.fullmatch(text, x[3], re.S)]
        if m: return m[0]
        if time.time() > end:
            if scroll <= 0: return None
            scroll -= 1; w, h = map(int, re.findall(r"(\d+)x(\d+)", cmd("wm size"))[-1]); land = "land" in cmd("dumpsys configuration 2>/dev/null; am get-config | head -1") or w > h
            if land and w < h: w, h = h, w
            x = w * 2 // 3; cmd(f"input swipe {x} {h * 7 // 10} {x} {h * 4 // 10} 500"); time.sleep(1); end = time.time()
def tap(text, scroll=0):
    f = find(text, scroll=scroll)
    if not f: check(False, "nie widać: " + text); shot("brak"); print([x[0] for x in nodes() if x[0]]); return
    cmd(f"input tap {f[1]} {f[2]}"); time.sleep(1.5)
def key(*k): [cmd("input keyevent KEYCODE_" + x) for x in k]; time.sleep(0.8)
def start(clear=False, lang="pl-PL"):
    cmd(f"am force-stop {PKG}"); 
    if clear: cmd(f"pm clear {PKG}")
    cmd(f"cmd locale set-app-locales {PKG} --locales {lang}"); print(cmd(f"am start -W -n $(cmd package resolve-activity --brief {PKG} | tail -1)")); time.sleep(14)
    if find("LATER|Później", wait=1): tap("LATER|Później")

cmd("settings put global hide_error_dialogs 1; settings put global window_animation_scale 0; settings put global transition_animation_scale 0; settings put global animator_duration_scale 0; settings put secure immersive_mode_confirmations confirmed; cmd uimode night no")
print(sh("install", "-r", APK))
if KIND == "telewizor":
    start(lang="en-US"); shot("start")
    check(bool(find("TV|Telewizor")), "Android TV rozpoznany bez pytania"); check(not find("What device is this\\?|Co to za urządzenie\\?", wait=1), "bez pytania")
    check(bool(find("TV Launcher by Paker|Launcher na telewizor by Paker")), "Launcher na początku"); check(not find("Office & documents|CAD by Paker", wait=1), "bez reszty programów")
    key("DPAD_DOWN", "DPAD_DOWN"); shot("pilot-lewa"); key("DPAD_RIGHT"); shot("pilot-kafel"); key("DPAD_RIGHT", "DPAD_DOWN", "DPAD_DOWN"); shot("pilot-dalej")
    key("MENU"); check(bool(find("Device type|Typ urządzenia")), "typ urządzenia w ustawieniach"); shot("ustawienia"); key("BACK")
    for _ in range(40): cmd("input keyevent KEYCODE_DPAD_DOWN")
    time.sleep(1); shot("koniec-listy"); check(bool(find("Show all apps|Pokaż wszystkie programy")), "przycisk wszystkich programów"); key("DPAD_UP"); key("DPAD_CENTER"); time.sleep(2); shot("wszystkie"); check(bool(find("Files|Pliki")), "pilot włącza pełną listę")
    # ten sam widok co po przejściu na sąsiednią grupę i z powrotem, czyli lista od samej góry
    top = lambda: sorted((x[2], x[1], x[0]) for x in nodes() if x[0] and x[2] < 700)
    after = top(); key("CHANNEL_UP"); other = top(); key("CHANNEL_DOWN"); again = top(); shot("wszystkie-od-gory")
    check(len(after) > 3 and other != again and after == again, "pełna lista zaczyna się od góry")
    cmd("cmd uimode night yes"); start(lang="en-US"); shot("ciemny")
else:
    # Office do 0.65 miał w APK numer „1.0”, więc Menedżer pisał „1.0.0 · aktualna” i nie proponował nowszego
    import urllib.request
    office = "https://github.com/jkusa87-art/Office-by-Paker/releases/"
    for name, path in ("stary", "download/v0.65.6"), ("nowy", "latest/download"): urllib.request.urlretrieve(f"{office}{path}/Office-Android.apk", f"office-{name}.apk")
    check("Success" in sh("install", "-r", "office-stary.apk"), "stary Office zainstalowany"); start()
    check(bool(find("Zainstalowano starą wersję · dostępna [\\d.]+", wait=20, scroll=3)), "stary Office ma aktualizację"); shot("stary-office"); check(not find(".*1\\.0\\.0 · aktualna", wait=1), "stary Office nie udaje aktualnego")
    check("Success" in sh("install", "-r", "office-nowy.apk"), "nowy Office wchodzi na stary"); start()
    check(bool(find("Zainstalowano 0\\.65\\.\\d+ · aktualna", wait=20, scroll=3)), "nowy Office jest aktualny"); shot("nowy-office"); cmd("pm uninstall io.github.jkusa87art.office")
    start(); shot("telefon"); check(not find("Co to za urządzenie\\?", wait=1), "telefon rozpoznany bez pytania"); check(bool(find("Edytor PDF by Paker", scroll=4)), "telefon widzi wszystko"); shot("telefon-nizej")
    tap("Ustawienia"); shot("ustawienia"); check(bool(find("Wykryj sam \\(Telefon lub tablet\\)")), "wykryty telefon"); tap("Telewizor"); check(bool(find("Launcher na telewizor by Paker")), "ręcznie telewizor: Launcher pierwszy"); shot("telefon-jako-telewizor")
    tap("Pokaż wszystkie programy", scroll=14); check(bool(find("Biurowe")), "pełna lista"); tap("Pokaż krótką listę", scroll=14); check(bool(find("Launcher na telewizor by Paker")), "z powrotem krótka")
    tap("Ustawienia"); tap("Telefon lub tablet"); tap("Szukaj.*"); cmd("input text launcher"); time.sleep(2); check(bool(find("Launcher na telewizor by Paker")), "szukanie znajduje Launcher także na telefonie"); shot("szukanie")
    cmd("cmd uimode night yes"); start(); shot("telefon-ciemny"); cmd("cmd uimode night no")
    # radio samochodowe: poziomy ekran i brak baterii
    cmd("dumpsys battery set present 0; wm size 1280x720; wm density 160"); time.sleep(3); start(clear=True); shot("radio-pytanie"); check(bool(find("Co to za urządzenie\\?")), "radio: jedno pytanie")
    tap("Radio samochodowe"); shot("radio"); check(bool(find("Radio by Paker")), "radio: krótka lista"); check(not find("Launcher na telewizor by Paker|CAD by Paker", wait=1), "radio: bez Launchera i reszty"); tap("Gry"); shot("radio-gry"); check(bool(find("Pasjans")), "radio: gry")
    start(); check(not find("Co to za urządzenie\\?", wait=1) and bool(find("Radio samochodowe")), "wybór zapamiętany"); cmd("wm size 1024x600"); time.sleep(2); start(); shot("radio-1024")
    cmd("dumpsys battery reset; wm size 1600x2560; wm density 320"); time.sleep(3); start(clear=True); shot("tablet"); check(bool(find("Biurowe")), "tablet widzi wszystko"); cmd("wm size reset; wm density reset"); time.sleep(3)
    for lang in "de-DE", "ru-RU", "zh-CN": start(lang=lang); key("MENU"); shot("jezyk-" + lang[:2]); key("BACK")
crash = sh("logcat", "-d", "-b", "crash"); check("FATAL" not in crash, "bez awarii"); print(crash[:3000]); sys.exit(1 if bad else 0)
