#!/usr/bin/env python3
"""Pulpit Paker na emulatorze Androida: dotyk, pilot i zdjęcia ekranu. Argumenty: plik .apk, folder na zdjęcia."""
import os, re, subprocess, sys, time, xml.etree.ElementTree as ET
APK, OUT = sys.argv[1], sys.argv[2]; os.makedirs(OUT, exist_ok=True)
PKG = "io.github.jkusa87art.pakermenedzer"; ROOT = f"/data/data/{PKG}/files/Pulpit"; bad = 0; n = 0
def sh(*a, raw=False):
    r = subprocess.run(["adb", *a], capture_output=True); return r.stdout if raw else r.stdout.decode("utf-8", "replace")
def cmd(s): return sh("shell", s)
def check(ok, what):
    global bad; print(("OK   " if ok else "BŁĄD ") + what, flush=True); bad += not ok
def shot(name):
    global n; n += 1; time.sleep(1); open(f"{OUT}/{n:02}-{name}.png", "wb").write(sh("exec-out", "screencap", "-p", raw=True))
def nodes():
    for _ in range(4):
        x = sh("exec-out", "uiautomator dump /dev/tty 2>/dev/null"); i = x.find("<?xml"); j = x.rfind("</hierarchy>")
        if i >= 0 and j > 0:
            r = []
            for e in ET.fromstring(x[i:j + 12].split("?>", 1)[1]).iter("node"):
                a, b, c, d = map(int, re.findall(r"-?\d+", e.get("bounds"))); r.append((e.get("text") or "", (a + c) // 2, (b + d) // 2, e.get("content-desc") or ""))
            return r
        time.sleep(1)
    return []
def find(text, last=False, wait=8):
    end = time.time() + wait
    while True:
        m = [x for x in nodes() if re.fullmatch(text, x[0], re.S | re.I)]
        if m: return m[-1 if last else 0]
        if time.time() > end: return None
        time.sleep(0.5)
def tap(text, long=False, last=False):
    f = find(text, last)
    if not f: check(False, "nie widać: " + text); shot("brak"); print([x[0] for x in nodes() if x[0]]); return False
    x, y = f[1:3]; cmd(f"input swipe {x} {y} {x} {y} 900" if long else f"input tap {x} {y}"); time.sleep(1); return True
def key(*k): [cmd("input keyevent " + x) for x in k]; time.sleep(0.7)
def exists(p): return "tak" in cmd(f"[ -e '{ROOT}/{p}' ] && echo tak")
def size(p): return cmd(f"stat -c %s '{ROOT}/{p}'").strip()
def start(lang="pl", theme="dark"): cmd(f"am force-stop {PKG}"); time.sleep(1); print(cmd(f"am start -W -n {PKG}/{PKG}.PulpitActivity --es lang {lang} --es theme {theme}")); time.sleep(4)
def log(): return sh("logcat", "-d", "-s", "PAKERPROBA:I")

sh("root"); time.sleep(3); sh("wait-for-device"); cmd("settings put global hide_error_dialogs 1; am force-stop com.google.android.apps.nexuslauncher; am broadcast -a android.intent.action.CLOSE_SYSTEM_DIALOGS; settings put global window_animation_scale 0; settings put global transition_animation_scale 0; settings put global animator_duration_scale 0")
print(sh("install", "-r", APK)); sh("logcat", "-c"); start()
for _ in range(90):
    if "done" in log(): break
    time.sleep(1)
print(log()); L = log()
check("versions 3" in L, "trzy wersje na Dysku"); check("keystore True" in L, "zgoda szyfrowana kluczem Androida"); check("https 401 400 True" in L, "prawdziwe połączenie z Google"); check("error" not in L, "próba bez błędów")
check(all(find(t, wait=15) for t in ["Umowa.docx", "Faktury", "Sejf", "zdjęcie.png", "nowy.txt"]), "ikony na pulpicie"); shot("pulpit")
tap("Umowa.docx", long=True); shot("menu-pliku"); tap("Wcześniejsze wersje…"); check(bool(find(r".*najnowsza na Dysku Google.*")), "lista wersji"); shot("wersje")
tap(r"1[,.]5\S* .B.*", last=True); shot("wersja-menu"); tap("Przywróć tę wersję"); time.sleep(3); check(size("Umowa.docx") == "1500", "przywrócenie najstarszej wersji"); shot("po-przywroceniu")
time.sleep(5); tap("Dysk Google"); shot("menu-dysku"); tap(r"Historia synchronizacji…"); check(bool(find("Przywrócono wcześniejszą wersję")), "przywrócenie w historii"); check(bool(find("Wysłano zmiany na Dysk Google")), "wysłane zmiany w historii"); shot("historia")
tap("Umowa.docx"); shot("wpis-menu"); tap("Pokaż plik"); check(bool(find("Umowa.docx")) and not find("Historia synchronizacji", wait=1), "pokaż plik")
tap("Umowa.docx", long=True); tap("Wcześniejsze wersje…"); find(r".*najnowsza na Dysku Google.*"); tap(r"3\S* .B.*"); tap("Zapisz jako osobny plik"); time.sleep(3); check("(20" in cmd(f"ls '{ROOT}'"), "wersja jako osobny plik")
tap("Umowa.docx", long=True); tap("Przenieś do kosza"); check(not exists("Umowa.docx"), "do kosza"); tap("Kosz"); shot("kosz"); tap("Umowa.docx", last=True); tap("Przywróć"); check(exists("Umowa.docx"), "przywrócenie z kosza"); key("KEYCODE_BACK")
tap("＋ Nowy"); shot("menu-nowy"); tap("Folder"); shot("nazwa-folderu"); tap("OK"); check(exists("Nowy folder"), "nowy folder"); tap("Faktury"); check(bool(find("styczeń.pdf")), "wejście do folderu"); shot("folder"); key("KEYCODE_BACK"); check(bool(find("nowy.txt")), "powrót z folderu")
tap("＋ Nowy"); tap("Dokument"); tap("OK"); check(exists("Dokument.docx"), "nowy dokument"); time.sleep(1)
tap("nowy.txt"); shot("edytor"); [key("KEYCODE_" + c) for c in "MLEKO"]; shot("edytor-po"); tap("Zapisz"); t = cmd(f"cat '{ROOT}/nowy.txt'"); check("zakupy\r\nmleko" in t.lower() or "zakupy\nmleko" in t.lower(), "edycja tekstu: " + repr(t))
tap("nowy.txt", long=True); tap("Zmień nazwę"); shot("zmiana-nazwy"); cmd("input text lista"); tap("OK"); check(exists("lista.txt"), "zmiana nazwy")
tap("lista.txt", long=True); tap("Przenieś do folderu…"); shot("przenoszenie"); tap("Faktury"); check(exists("Faktury/lista.txt"), "przeniesienie do folderu")
tap("＋ Nowy"); tap("Kopiuj ze Zdjęć Google…"); check(bool(find(r"Zaznaczysz zdjęcia.*")), "opis kopiowania ze Zdjęć"); shot("zdjecia-opis"); tap("Wybierz zdjęcia…"); check(bool(find(r"Zaznacz zdjęcia na stronie Google.*", wait=5)), "czeka na wybór zdjęć"); shot("zdjecia-wybor")
check(bool(find(r"Skopiowano: 3\..*nie przygotował: 1.*", wait=30)), "podsumowanie zdjęć"); shot("zdjecia-koniec"); tap("OK"); check("photos https://photos.google.com/picker/s1" in log(), "adres wyboru zdjęć")
check(all(exists("Zdjęcia Google/" + f) for f in ("Morze.jpg", "Plaża.jpg", "Fale.mp4")), "zdjęcia w folderze, rozszerzenia zgodne z treścią"); tap("Zdjęcia Google"); shot("zdjecia-folder"); key("KEYCODE_BACK")
tap("＋ Nowy"); tap("Kopiuj ze Zdjęć Google…"); tap("Wybierz zdjęcia…"); check(bool(find(r"Już były w folderze: 3\..*", wait=30)), "bez powtórzonych zdjęć"); tap("OK")
tap("＋ Nowy"); tap("Kopiuj ze Zdjęć Google…"); tap("Wybierz zdjęcia…"); time.sleep(1); cmd(f"am force-stop {PKG}"); start(); check(bool(find(r"Już były w folderze: 3\..*|Skopiowano: 3\..*", wait=30)), "wybór dokończony po zamknięciu programu"); shot("zdjecia-po-zamknieciu"); tap("OK")
tap("Sejf"); shot("sejf"); tap("OK"); tap("＋ Nowy"); tap("Dodaj skrót do programu"); shot("skroty"); key("KEYCODE_BACK")
tap("Dysk Google"); tap("Odłącz to konto"); shot("odlaczanie"); tap("Odłącz to konto", last=True); time.sleep(1); shot("bez-dysku"); check(bool(find("Pliki są tylko na tym urządzeniu.*")), "bez Dysku widać ostrzeżenie")
tap("Dysk Google"); shot("dysk-odlaczony"); tap("Połącz z Dyskiem Google…"); shot("pytanie-o-dysk"); tap("ANULUJ|Anuluj")
cmd("settings put system accelerometer_rotation 0; settings put system user_rotation 1"); time.sleep(3); shot("bokiem"); check(bool(find("＋ Nowy")), "telefon bokiem"); cmd("settings put system user_rotation 0"); time.sleep(2)
cmd("wm size 1920x1080; wm density 320"); start(); key("KEYCODE_DPAD_DOWN"); start(theme="light"); time.sleep(6); shot("telewizor-start"); key("KEYCODE_DPAD_CENTER"); check(bool(find("styczeń.pdf")), "pilot otwiera folder"); key("KEYCODE_BACK", "KEYCODE_DPAD_RIGHT", "KEYCODE_DPAD_DOWN"); shot("telewizor-pilot"); key("KEYCODE_MENU"); shot("telewizor-menu"); key("KEYCODE_BACK", "KEYCODE_DPAD_LEFT", "KEYCODE_DPAD_LEFT", "KEYCODE_DPAD_LEFT", "KEYCODE_DPAD_LEFT"); shot("telewizor-przyciski"); cmd("wm size reset; wm density reset"); time.sleep(3)
for lang, theme in ("de", "light"), ("ru", "dark"), ("zh", "light"): start(lang, theme); time.sleep(6); shot("jezyk-" + lang)
start(); cmd(f"am force-stop {PKG}"); cmd(f"monkey -p {PKG} -c android.intent.category.LAUNCHER 1"); time.sleep(12); shot("menedzer"); 
if find("LATER|Później", wait=2): tap("LATER|Później")
tap(r"Pulpit Paker \(wersja testowa\)"); check(bool(find("wersja testowa")), "wejście z Menedżera"); key("KEYCODE_BACK"); check(bool(find(r"Pulpit Paker \(wersja testowa\)")), "powrót do Menedżera")
crash = sh("logcat", "-d", "-b", "crash"); open(f"{OUT}/awarie.txt", "w").write(crash); check("FATAL" not in crash, "bez awarii"); print(crash[:3000]); sys.exit(1 if bad else 0)
