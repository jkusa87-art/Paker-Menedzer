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
def typ(s): cmd("input text " + s.replace(" ", "%s")); time.sleep(0.7)
def vault(name="Sejf"): return cmd(f"ls -d {ROOT}/{name}*").split("\n")[0].strip()
def log(): return sh("logcat", "-d", "-s", "PAKERPROBA:I")

sh("root"); time.sleep(3); sh("wait-for-device"); cmd("settings put global hide_error_dialogs 1; am force-stop com.google.android.apps.nexuslauncher; am broadcast -a android.intent.action.CLOSE_SYSTEM_DIALOGS; settings put global window_animation_scale 0; settings put global transition_animation_scale 0; settings put global animator_duration_scale 0")
print(sh("install", "-r", APK)); print(sh("install", "-r", "czytnik.apk")); sh("logcat", "-c"); start()
early = sh("logcat", "-d", "-b", "crash")
if "FATAL" in early: shot("awaria-na-starcie"); check(False, "Pulpit pada przy starcie"); print(early[:4000]); sys.exit(1)
for _ in range(90):
    if "done" in log(): break
    time.sleep(1)
print(log()); L = log()
check("versions 3" in L, "trzy wersje na Dysku"); check("keystore True" in L, "zgoda szyfrowana kluczem Androida"); check("https 401 400 True" in L, "prawdziwe połączenie z Google"); check("error" not in L, "próba bez błędów")
check(all(find(t, wait=15) for t in ["Umowa.docx", "Faktury", "Sejf", "zdjęcie.png", "nowy.txt"]), "ikony na pulpicie"); shot("pulpit")
check(bool(find("Czytnik PDF")) and exists("pdf-reader.pakerapp"), "zainstalowany program ma ikonę"); check(cmd(f"ls {ROOT}").count(".pakerapp") == 1, "bez skrótów do niezainstalowanych"); cmd(f"cd {ROOT}; echo '{{\"app\":\"office\"}}' > office.pakerapp; chown $(stat -c %u:%g .) office.pakerapp"); start(); check(exists("office.pakerapp") and not find("Office by Paker", wait=2), "skrót do niezainstalowanego jest ukryty"); check(bool(find("Umowa.docx")), "reszta ikon na miejscu")
tap("Umowa.docx", long=True); shot("menu-pliku"); tap("Wcześniejsze wersje…"); check(bool(find(r".*najnowsza na Dysku Google.*")), "lista wersji"); shot("wersje")
tap(r"1[,.]5\S* .B.*", last=True); shot("wersja-menu"); tap("Przywróć tę wersję"); time.sleep(3); check(size("Umowa.docx") == "1500", "przywrócenie najstarszej wersji"); shot("po-przywroceniu")
time.sleep(5); tap("Dysk Google"); shot("menu-dysku"); tap(r"Historia synchronizacji…"); check(bool(find("Przywrócono wcześniejszą wersję")), "przywrócenie w historii"); check(bool(find("Wysłano zmiany na Dysk Google")), "wysłane zmiany w historii"); shot("historia")
tap("Umowa.docx"); shot("wpis-menu"); tap("Pokaż plik"); check(bool(find("Umowa.docx")) and not find("Historia synchronizacji", wait=1), "pokaż plik")
tap("Umowa.docx", long=True); tap("Wcześniejsze wersje…"); find(r".*najnowsza na Dysku Google.*"); tap(r"3\S* .B.*"); tap("Zapisz jako osobny plik"); time.sleep(3); check("(20" in cmd(f"ls '{ROOT}'"), "wersja jako osobny plik")
tap("Umowa.docx", long=True); tap("Przenieś do kosza"); check(not exists("Umowa.docx"), "do kosza"); tap("Kosz"); shot("kosz"); tap("Umowa.docx", last=True); tap("Przywróć"); check(exists("Umowa.docx"), "przywrócenie z kosza"); key("KEYCODE_BACK")
tap("＋ (Nowy|Dodaj)"); shot("menu-nowy"); tap("Folder"); shot("nazwa-folderu"); tap("OK"); check(exists("Nowy folder"), "nowy folder"); tap("Faktury"); check(bool(find("styczeń.pdf")), "wejście do folderu"); shot("folder"); key("KEYCODE_BACK"); check(bool(find("nowy.txt")), "powrót z folderu")
tap("＋ (Nowy|Dodaj)"); tap("Dokument"); tap("OK"); check(exists("Dokument.docx"), "nowy dokument"); time.sleep(1)
tap("nowy.txt"); shot("edytor"); [key("KEYCODE_" + c) for c in "MLEKO"]; shot("edytor-po"); tap("Zapisz"); t = cmd(f"cat '{ROOT}/nowy.txt'"); check("zakupy\r\nmleko" in t.lower() or "zakupy\nmleko" in t.lower(), "edycja tekstu: " + repr(t))
tap("nowy.txt", long=True); tap("Zmień nazwę"); shot("zmiana-nazwy"); cmd("input text lista"); tap("OK"); check(exists("lista.txt"), "zmiana nazwy")
tap("lista.txt", long=True); tap("Przenieś do folderu…"); shot("przenoszenie"); tap("Faktury"); check(exists("Faktury/lista.txt"), "przeniesienie do folderu")
tap("＋ (Nowy|Dodaj)"); tap("Kopiuj ze Zdjęć Google…"); check(bool(find(r"Zaznaczysz zdjęcia.*")), "opis kopiowania ze Zdjęć"); shot("zdjecia-opis"); tap("Wybierz zdjęcia…"); check(bool(find(r"Zaznacz zdjęcia na stronie Google.*", wait=5)), "czeka na wybór zdjęć"); shot("zdjecia-wybor")
check(bool(find(r"Skopiowano: 3\..*nie przygotował: 1.*", wait=30)), "podsumowanie zdjęć"); shot("zdjecia-koniec"); tap("OK"); check("photos https://photos.google.com/picker/s1" in log(), "adres wyboru zdjęć")
check(all(exists("Zdjęcia Google/" + f) for f in ("Morze.jpg", "Plaża.jpg", "Fale.mp4")), "zdjęcia w folderze, rozszerzenia zgodne z treścią"); tap("Zdjęcia Google"); shot("zdjecia-folder"); key("KEYCODE_BACK")
tap("＋ (Nowy|Dodaj)"); tap("Kopiuj ze Zdjęć Google…"); tap("Wybierz zdjęcia…"); check(bool(find(r"Już były w folderze: 3\..*", wait=30)), "bez powtórzonych zdjęć"); tap("OK")
tap("＋ (Nowy|Dodaj)"); tap("Kopiuj ze Zdjęć Google…"); tap("Wybierz zdjęcia…"); time.sleep(1); cmd(f"am force-stop {PKG}"); start(); check(bool(find(r"Już były w folderze: 3\..*|Skopiowano: 3\..*", wait=30)), "wybór dokończony po zamknięciu programu"); shot("zdjecia-po-zamknieciu"); tap("OK")
# Sejf
tap("Sejf"); shot("sejf-haslo"); typ("zle haslo"); tap("Otwórz"); check(bool(find("Nieprawidłowe hasło.", wait=20)), "złe hasło"); shot("sejf-zle-haslo"); typ("tajne haslo"); tap("Otwórz"); check(bool(find("tajne.txt", wait=20)), "Sejf otwarty"); shot("sejf-otwarty")
tap("tajne.txt"); check(bool(find("sekret")), "tekst z Sejfu"); typ("dopisek "); tap("Zapisz"); tap("tajne.txt"); check(bool(find("(?s).*dopisek.*")), "zmiana zapisana w Sejfie"); shot("sejf-tekst"); tap("ANULUJ|Anuluj")
check("dopisek" not in cmd(f"grep -rl dopisek /data/data/{PKG}/files; grep -r dopisek /data/data/{PKG}/files"), "treść nie leży nigdzie jawnie"); tap("zdjęcie.png"); shot("sejf-zdjecie"); key("KEYCODE_BACK"); check(not cmd(f"ls /data/data/{PKG}/files/sejf-otwarte").strip(), "tekst i zdjęcie bez kopii na dysku")
tap("Faktury"); check(bool(find("styczeń.pdf")), "folder w Sejfie"); shot("sejf-folder"); key("KEYCODE_BACK"); check(bool(find("tajne.txt")), "powrót w Sejfie")
tap("＋ (Nowy|Dodaj)"); tap("Folder"); tap("OK"); check(bool(find("Nowy folder")), "nowy folder w Sejfie"); tap("tajne.txt", long=True); shot("sejf-menu-pliku"); tap("Przenieś do folderu…"); tap("Nowy folder", last=True); check(not find("tajne.txt", wait=1), "przeniesienie w Sejfie")
tap("Hasło"); shot("sejf-menu"); tap("Zmień hasło…"); typ("tajne haslo"); key("KEYCODE_ENTER"); typ("nowe haslo 2"); key("KEYCODE_ENTER"); typ("nowe haslo 2"); shot("sejf-zmiana-hasla"); tap("Zmień hasło", last=True); time.sleep(6)
if find("OK", wait=2): tap("OK")
tap("Zamknij Sejf"); check(bool(find("Umowa.docx")), "Sejf zamknięty"); tap("Sejf"); typ("nowe haslo 2"); key("KEYCODE_ENTER"); check(bool(find("Nowy folder", wait=20)), "nowe hasło działa"); key("KEYCODE_POWER"); time.sleep(3); key("KEYCODE_WAKEUP"); cmd("wm dismiss-keyguard"); time.sleep(2)
if find("OK", wait=3): tap("OK")
check(bool(find("Umowa.docx")), "zgaszenie ekranu zamyka Sejf")
start(); tap("Dokument.docx", long=True); tap("Włóż do Sejfu…"); typ("nowe haslo 2"); tap("Otwórz"); check(bool(find("Pliki są już w Sejfie.*", wait=25)), "pytanie o oryginał"); shot("sejf-wlozone"); tap("Usuń na zawsze"); check(not exists("Dokument.docx"), "oryginał usunięty"); check(bool(find("Dokument.docx")), "plik w Sejfie"); key("KEYCODE_BACK")
start(); tap("＋ (Nowy|Dodaj)"); tap("Nowy Sejf…"); shot("sejf-nowy"); typ("abc"); tap("Załóż Sejf"); check(bool(find("Hasło musi mieć.*")), "za krótkie hasło"); typ("drugie haslo"); key("KEYCODE_ENTER"); typ("drugie haslo"); tap("Załóż Sejf"); check(bool(find("To jedyny ratunek.*", wait=25)), "klucz awaryjny"); shot("sejf-klucz"); K = [x[0] for x in nodes() if re.fullmatch(r"[0-9A-Z-]{19}\n[0-9A-Z-]{19}", x[0])]
tap("Mam ten klucz.*"); tap("Gotowe"); check(bool(find("Pusto.*")), "nowy Sejf jest pusty"); key("KEYCODE_BACK"); tap("Sejf", last=True); drugi = not find("Dokument.docx", wait=1)
if find("Nie pamiętam hasła", wait=2):
    a = vault(); tap("Nie pamiętam hasła"); shot("sejf-ratunek"); typ(K[0].replace("\n", "-") if K else "x"); key("KEYCODE_ENTER"); typ("trzecie haslo"); key("KEYCODE_ENTER"); typ("trzecie haslo"); tap("Otwórz"); ok = bool(find("Pusto.*", wait=25)); 
    if not ok: tap("ANULUJ|Anuluj"); tap("Sejf"); tap("Nie pamiętam hasła"); typ(K[0].replace("\n", "-") if K else "x"); key("KEYCODE_ENTER"); typ("trzecie haslo"); key("KEYCODE_ENTER"); typ("trzecie haslo"); tap("Otwórz"); ok = bool(find("Pusto.*", wait=25))
    check(ok, "klucz awaryjny otwiera Sejf"); key("KEYCODE_BACK")
start()
# karteczki, ramki, zegar, kalendarz
def add(what): tap("＋ (Nowy|Dodaj)"); tap(what)
add("Karteczka"); typ("kupic mleko"); shot("karteczka-edycja"); tap("Gotowe"); check(bool(find("kupic mleko")), "karteczka"); add("☐ Zegar"); add("☐ Kalendarz"); shot("dodatki")
add("Ramka na ikony"); tap("OK"); check(bool(find("Umowa.docx")), "wybór ikon do ramki"); tap("Umowa.docx"); tap("Faktury"); shot("ramka-wybor"); tap("OK"); shot("ramka"); U = cmd(f"cat /data/data/{PKG}/files/pulpit-uklad.json"); check("Umowa.docx" in U and "Faktury" in U, "ikony w ramce")
tap("Ramka"); shot("ramka-menu"); tap("Kolor"); tap("☐ Zielony"); tap("Umowa.docx", long=True); shot("ikona-w-ramce"); tap("Zmień nazwę"); typ("Kontrakt"); tap("OK"); check("Kontrakt.docx" in cmd(f"cat /data/data/{PKG}/files/pulpit-uklad.json"), "zmiana nazwy nie wyrzuca z ramki"); tap("Kontrakt.docx", long=True); tap("Zmień nazwę"); typ("Umowa"); tap("OK")
tap("Umowa.docx", long=True); tap("Do ramki…"); tap("Wyjmij z ramki"); check("Umowa.docx" not in cmd(f"cat /data/data/{PKG}/files/pulpit-uklad.json").split('"Sizes"')[0].split('"Frames"')[-1], "wyjęcie z ramki")
start(); check(bool(find("kupic mleko")) and bool(find("Ramka")), "dodatki po ponownym uruchomieniu"); shot("dodatki-po-starcie"); start(theme="light"); shot("dodatki-jasny"); cmd("settings put system accelerometer_rotation 0; settings put system user_rotation 1"); time.sleep(3); shot("dodatki-bokiem"); cmd("settings put system user_rotation 0"); time.sleep(2)
cmd("wm size 1920x1080; wm density 320"); start(); time.sleep(3); key("KEYCODE_DPAD_DOWN"); shot("dodatki-telewizor"); key("KEYCODE_DPAD_RIGHT", "KEYCODE_DPAD_RIGHT", "KEYCODE_DPAD_DOWN"); shot("dodatki-pilot"); key("KEYCODE_MENU"); shot("dodatki-pilot-menu"); key("KEYCODE_BACK"); cmd("wm size reset; wm density reset"); time.sleep(3); start()
start()
# PIN
def cog():
    x = [n for n in nodes() if n[3] and re.search("Ustawienia", n[3])]; cmd(f"input tap {x[0][1]} {x[0][2]}") if x else check(False, "przycisk ustawień: " + str([n[3] for n in nodes() if n[3]])); time.sleep(1.5)
cog(); shot("ustawienia"); tap("PIN na wejście"); typ("2580"); key("KEYCODE_ENTER"); typ("2580"); shot("pin-ustaw"); tap("Ustaw PIN"); time.sleep(2)
if find("OK", wait=5): tap("OK")
start(); check(bool(find("Pulpit jest zablokowany")) and not find("Umowa.docx", wait=1), "PIN zasłania Pulpit"); shot("pin"); [tap(c) for c in "1111"]; tap("✓"); check(bool(find("Nieprawidłowy PIN.")), "zły PIN"); shot("pin-zly"); [key("KEYCODE_" + c) for c in "2580"]; key("KEYCODE_ENTER"); check(bool(find("kupic mleko")), "dobry PIN")
key("KEYCODE_POWER"); time.sleep(2); key("KEYCODE_WAKEUP"); cmd("wm dismiss-keyguard"); time.sleep(2); check(bool(find("Pulpit jest zablokowany")), "PIN po zgaszeniu ekranu"); cmd("wm size 1920x1080; wm density 320"); start(); shot("pin-telewizor"); key("KEYCODE_DPAD_RIGHT", "KEYCODE_DPAD_CENTER"); shot("pin-telewizor-pilot"); cmd("wm size reset; wm density reset"); time.sleep(3); start()
[tap(c) for c in "2580"]; tap("✓"); find("kupic mleko"); cog(); tap("PIN na wejście"); shot("pin-menu"); tap("Wyłącz PIN"); start(); check(bool(find("kupic mleko")), "PIN wyłączony")
tap("＋ (Nowy|Dodaj)"); tap("☑ Zegar"); tap("＋ (Nowy|Dodaj)"); tap("☑ Kalendarz"); tap("kupic mleko", long=True); tap("Usuń karteczkę"); tap("Usuń karteczkę"); tap("Ramka"); tap("Usuń ramkę.*"); check(not find("kupic mleko", wait=1), "usuwanie dodatków"); shot("bez-dodatkow")
# okno „Dodaj”, aplikacje z telefonu, przeciąganie i widżet
def prefs(): return cmd(f"cat /data/data/{PKG}/shared_prefs/pulpit.xml")
def pull(x, y, a, b, name=""):
    m = "input motionevent "; steps = "; ".join(f"{m}MOVE {x + (a - x) * i // 8} {y + (b - y) * i // 8}" for i in range(1, 9))
    cmd(f"{m}DOWN {x} {y}; sleep 1.2; {steps}; {m}MOVE {a} {b}; sleep 0.4"); name and shot(name); cmd(f"{m}UP {a} {b}"); time.sleep(2)
def drag(a, b, side=0):
    f, t = find(a), find(b)
    if not f or not t: check(False, f"przeciąganie: nie widać {a} albo {b}"); shot("brak"); return
    pull(f[1], f[2] - 60, t[1] + side, t[2] - 60)
start(); tap("＋ (Nowy|Dodaj)"); time.sleep(3); shot("dodaj"); check(bool(find("▾  Multimedia.*")) and "▾  Gry" not in str(nodes()), "kategorie: Multimedia rozwinięte, Gry zwinięte")
tap("Szukaj…"); typ("paker"); time.sleep(1); shot("dodaj-tylko-zainstalowane"); check(bool(find("✓ Czytnik PDF by Paker")) and not find(".*(Office|Radio|QR) by Paker", wait=1), "w Dodaj tylko zainstalowane"); start(); tap("＋ (Nowy|Dodaj)"); time.sleep(3)
tap("Szukaj…"); typ("settings"); time.sleep(1); shot("dodaj-szukaj"); tap("Settings", last=True); check(exists("Settings.telefon"), "skrót do aplikacji z telefonu"); check(bool(find("✓ Settings")), "zaznaczone jako dodane")
tap("✓ Settings"); check(not exists("Settings.telefon"), "drugie dotknięcie cofa"); tap("Settings", last=True); tap("Gotowe"); check(bool(find("Settings")), "ikona aplikacji na Pulpicie"); shot("aplikacja-na-pulpicie")
tap("Settings"); time.sleep(3); check("com.android.settings" in cmd("dumpsys activity activities | grep -i resumedactivity"), "aplikacja z telefonu się otwiera"); start()
tap("Settings", long=True); shot("menu-aplikacji"); check(bool(find("Informacje o aplikacji")), "menu aplikacji"); tap("Zmień nazwę"); typ("Opcje"); tap("OK"); check(exists("Opcje.telefon"), "zmiana nazwy aplikacji")
drag("Opcje", "Umowa.docx", -100); shot("po-przestawieniu"); order = prefs(); check(0 < order.find("Opcje.telefon") < order.find("Umowa.docx"), "ikona przestawiona przed inną: " + order[order.find("kolejnosc"):][:300])
drag("Opcje", "Umowa.docx"); shot("laczenie"); tap("OK"); check(bool(cmd(f"ls {ROOT}/*/Opcje.telefon '{ROOT}'/*/Umowa.docx 2>/dev/null").count("\n") >= 2), "ikona na ikonę tworzy folder"); shot("folder-z-dwoch")
cmd(f"cd {ROOT}; mv */Opcje.telefon */Umowa.docx .; chown $(stat -c %u:%g .) Opcje.telefon Umowa.docx"); start(); drag("Opcje", "Faktury"); check(exists("Faktury/Opcje.telefon"), "ikona wpada do folderu")
tap("Faktury"); f = find("Opcje"); u = find("←"); f and u and pull(f[1], f[2] - 60, u[1], u[2])
check(exists("Opcje.telefon"), "ikona wraca z folderu przez strzałkę"); start(); f, u = find("Opcje"), find("Kosz"); pull(f[1], f[2] - 60, u[1], u[2], "nad-koszem"); check(not exists("Opcje.telefon"), "ikona na kosz")
print(sh("install", "-r", "office.apk")); start(); check(bool(find("Office", wait=15)), "nowo zainstalowany program pokazuje się na Pulpicie"); start(theme="light"); shot("pulpit-jasny"); start()
cog(); tap("Układ ikon"); shot("uklad"); tap("Zapisz ten układ"); cog(); tap("Układ ikon"); check(bool(find("Przywróć zapisany układ.*")), "zapisany układ"); tap("☐ Zablokuj ikony"); cog(); tap("Ułóż ikony"); shot("zablokowane"); check(bool(find("Ikony są zablokowane.*")), "blokada ikon"); start(); cog(); tap("Układ ikon"); tap("☑ Zablokuj ikony")
tap("＋ (Nowy|Dodaj)"); tap("Ułóż ikony"); shot("uloz"); tap("Aplikacje do folderów według kategorii"); shot("uloz-pytanie"); tap("Ułóż ikony", last=True); time.sleep(4); shot("ulozone"); check(cmd(f"ls {ROOT}/*/*.pakerapp").count("pakerapp") >= 2, "aplikacje w folderach kategorii")
tap("＋ (Nowy|Dodaj)"); tap("Szukaj…"); typ("calendar"); time.sleep(1); tap("Calendar", last=True); tap("Gotowe"); tap("＋ (Nowy|Dodaj)"); tap("Widżet na ekranie telefonu"); time.sleep(4); shot("widzet-pytanie"); print([x[0] for x in nodes() if x[0]])
tap("Add( to home screen| automatically)|Add to Home screen", last=True); time.sleep(3); key("KEYCODE_HOME"); time.sleep(6); shot("widzet"); check(bool(find("Faktury")) and bool(find("Umowa.docx")), "widżet pokazuje ikony")
tap("Faktury"); time.sleep(5); check(bool(find("styczeń.pdf")), "widżet otwiera folder"); key("KEYCODE_HOME"); time.sleep(3); tap("Calendar"); time.sleep(4); check("calendar" in cmd("dumpsys activity activities | grep -i resumedactivity").lower(), "widżet otwiera aplikację od razu"); key("KEYCODE_HOME"); time.sleep(2); tap("＋"); time.sleep(5); check(bool(find("▾  Utwórz.*")), "plus w widżecie otwiera Dodaj"); shot("widzet-dodaj"); start()
tap("Dysk Google"); tap("Odłącz to konto"); shot("odlaczanie"); tap("Odłącz to konto", last=True); time.sleep(1); shot("bez-dysku"); check(bool(find("Pliki są tylko na tym urządzeniu.*")), "bez Dysku widać ostrzeżenie")
tap("Dysk Google"); shot("dysk-odlaczony"); tap("Połącz z Dyskiem Google…"); shot("pytanie-o-dysk"); tap("ANULUJ|Anuluj")
cmd("settings put system accelerometer_rotation 0; settings put system user_rotation 1"); time.sleep(3); shot("bokiem"); check(bool(find("＋ (Nowy|Dodaj)")), "telefon bokiem"); cmd("settings put system user_rotation 0"); time.sleep(2)
cmd("wm size 1920x1080; wm density 320"); start(); key("KEYCODE_DPAD_DOWN"); start(theme="light"); time.sleep(6); shot("telewizor-start"); key("KEYCODE_DPAD_CENTER"); check(bool(find("styczeń.pdf|Czytnik PDF|Office")), "pilot otwiera folder"); key("KEYCODE_BACK", "KEYCODE_DPAD_RIGHT", "KEYCODE_DPAD_DOWN"); shot("telewizor-pilot"); key("KEYCODE_MENU"); shot("telewizor-menu"); key("KEYCODE_BACK", "KEYCODE_DPAD_LEFT", "KEYCODE_DPAD_LEFT", "KEYCODE_DPAD_LEFT", "KEYCODE_DPAD_LEFT"); shot("telewizor-przyciski"); cmd("wm size reset; wm density reset"); time.sleep(3)
for lang, theme in ("de", "light"), ("ru", "dark"), ("zh", "light"): start(lang, theme); time.sleep(6); shot("jezyk-" + lang)
start(); cmd(f"am force-stop {PKG}"); cmd(f"monkey -p {PKG} -c android.intent.category.LAUNCHER 1"); time.sleep(12); shot("menedzer"); 
if find("LATER|Później", wait=2): tap("LATER|Później")
tap(r"Pulpit Paker \(wersja testowa\)"); check(bool(find("wersja testowa")), "wejście z Menedżera"); key("KEYCODE_BACK"); check(bool(find(r"Pulpit Paker \(wersja testowa\)")), "powrót do Menedżera")
crash = sh("logcat", "-d", "-b", "crash"); open(f"{OUT}/awarie.txt", "w").write(crash); check("FATAL" not in crash, "bez awarii"); print(crash[:3000]); sys.exit(1 if bad else 0)
