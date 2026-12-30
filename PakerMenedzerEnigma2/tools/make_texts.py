"""Dokłada do media/texts.py tłumaczenia z programów na telefon i komputer (i18n/strings*.txt), żeby nazwy były wszędzie takie same.
Użycie: python3 tools/make_texts.py <folder z repozytoriami IPTV-by-Paker i Radio-by-Paker>"""
import glob, pathlib, pprint, sys
ROOT = pathlib.Path(__file__).resolve().parents[1]; sys.path.insert(0, str(ROOT / "media")); import texts
rows = {}
for f in sorted(glob.glob(sys.argv[1] + "/IPTV-by-Paker/i18n/strings*.txt")) + sorted(glob.glob(sys.argv[1] + "/Radio-by-Paker/i18n/strings*.txt")):
    for line in open(f, encoding="utf-8"):
        p = line.rstrip("\n").split("|")
        if len(p) == 14: rows.setdefault(p[0], tuple(p))
USE = {
    "live_tv": "TV na żywo", "movies": "Filmy", "series": "Seriale", "all_channels": "Wszystkie kanały", "no_group": "Bez grupy", "recent": "Ostatnio oglądane",
    "played": "Ostatnio słuchane", "continue": "Kontynuuj oglądanie", "search": "Szukaj", "settings": "Ustawienia", "playlists": "Listy kanałów", "refresh": "Aktualizuj",
    "guide": "Przewodnik TV", "guide_url": "Adres przewodnika TV (XMLTV)", "guide_load": "Pobieram przewodnik TV…", "guide_none": "Brak informacji o programie",
    "next": "Następnie", "archive": "Archiwum", "no_archive": "Ten kanał nie ma archiwum dla tego programu.", "season": "Sezon {s}", "portal": "Adres portalu", "mac": "Adres MAC",
    "del_list": "Usuń listę", "del_ask": "Usunąć listę „{n}”?", "valid": "Ważna do: {d}", "player": "Odtwarzacz", "auto": "Automatycznie", "format": "Format strumienia",
    "hide_group": "Ukryj grupę", "hidden": "Ukryte grupy", "lock_group": "Zablokuj grupę (PIN)", "unlock_group": "Odblokuj grupę", "pin": "Podaj PIN", "pin_new": "Nowy PIN (4–8 cyfr)",
    "pin_set": "Ustaw PIN", "pin_bad": "Nieprawidłowy PIN.", "pin_saved": "PIN zapisany.", "pin_rule": "PIN musi mieć od 4 do 8 cyfr.", "pin_first": "Najpierw ustaw PIN w Kontroli rodzicielskiej.",
    "parental": "Kontrola rodzicielska", "resume": "Wznów od {t}", "start": "Od początku", "next_ep": "Włączaj następny odcinek", "on": "Włączone", "off": "Wyłączone",
    "record": "Nagraj", "record_stop": "Zatrzymaj nagrywanie", "recording": "Nagrywam: {n}", "recorded": "Nagranie zapisane:", "recordings": "Nagrania", "rec_own": "Nagrywaj tylko na własny użytek. Nie publikuj nagrań bez zgody.",
    "rec_fail": "Nie udało się rozpocząć nagrywania.", "rec_space": "Nagrywanie przerwane, sprawdź wolne miejsce.", "rec_hls": "Tego kanału nie da się nagrać.", "no_space": "Za mało miejsca na dysku.",
    "logos": "Pokaż logo kanałów", "folder_move": "Przenieś do folderu", "folder_new": "Nazwa nowego folderu", "folder_none": "Bez folderu", "genre": "Gatunek", "countries": "Wybierz kraj", "world": "Najpopularniejsze na świecie",
    "region": "Region", "sleep": "Timer snu", "sleep_off": "Wyłącz timer", "sleep_in": "Radio wyłączy się za", "sleep_done": "Radio wyłączone przez timer snu.", "history": "Historia utworów",
    "song_save": "Zapamiętaj utwór", "songs": "Zapamiętane utwory", "song_saved": "Zapamiętano:", "song_removed": "Usunięto z zapamiętanych.", "song_del": "Usuń z zapamiętanych", "now_playing": "Teraz gra",
    "station_name": "Nazwa stacji", "tools": "Narzędzia", "nothing": "Nic nie znaleziono.", "sort": "Sortuj", "by_name": "Nazwa A–Z", "by_date": "Ostatnio dodane", "delete": "Usuń", "retry": "Ponawiam połączenie… ({n}/3)",
    "cant_play": "Nie można odtworzyć kanału.", "login_bad": "Serwer odrzucił nazwę użytkownika lub hasło.", "clear": "Wyczyść", "fav_added": "Dodano do ulubionych.", "programmes": "Programy", "hours": "Do końca programu: {t} ({h})",
    "g_religia": "Religia", "g_dzieci": "Dla dzieci", "g_sport": "Sport", "g_discopolo": "Disco polo", "g_info": "Wiadomości i rozmowy", "g_klasyka": "Muzyka klasyczna", "g_jazz": "Jazz i blues", "g_hiphop": "Hip-hop i R&B",
    "g_reggae": "Reggae", "g_latino": "Latino", "g_folk": "Folk i country", "g_rock": "Rock i metal", "g_dance": "Dance i elektroniczna", "g_spokojna": "Spokojna muzyka", "g_dawne": "Dawne przeboje", "g_pop": "Pop i przeboje",
}
OWN = {
    "bouquet": ("Dodaj do listy kanałów dekodera", "Add to the receiver’s channel list", "Zur Senderliste des Receivers hinzufügen", "Ajouter à la liste des chaînes du décodeur", "Añadir a la lista de canales del receptor", "Aggiungi alla lista canali del decoder", "Adicionar à lista de canais do recetor", "Aan de zenderlijst van de ontvanger toevoegen", "Přidat do seznamu kanálů přijímače", "Pridať do zoznamu kanálov prijímača", "Додати до списку каналів ресивера", "Добавить в список каналов ресивера", "Alıcının kanal listesine ekle", "添加到接收机频道列表"),
    "bouquet_done": ("Dodano do listy kanałów dekodera: %d", "Added to the receiver’s channel list: %d", "Zur Senderliste hinzugefügt: %d", "Ajoutées à la liste des chaînes : %d", "Añadidos a la lista de canales: %d", "Aggiunti alla lista canali: %d", "Adicionados à lista de canais: %d", "Toegevoegd aan de zenderlijst: %d", "Přidáno do seznamu kanálů: %d", "Pridané do zoznamu kanálov: %d", "Додано до списку каналів: %d", "Добавлено в список каналов: %d", "Kanal listesine eklendi: %d", "已添加到频道列表：%d"),
    "stalker_add": ("Dodaj portal Stalker (adres MAC)", "Add a Stalker portal (MAC address)", "Stalker-Portal hinzufügen (MAC-Adresse)", "Ajouter un portail Stalker (adresse MAC)", "Añadir portal Stalker (dirección MAC)", "Aggiungi portale Stalker (indirizzo MAC)", "Adicionar portal Stalker (endereço MAC)", "Stalker-portaal toevoegen (MAC-adres)", "Přidat portál Stalker (adresa MAC)", "Pridať portál Stalker (adresa MAC)", "Додати портал Stalker (адреса MAC)", "Добавить портал Stalker (адрес MAC)", "Stalker portalı ekle (MAC adresi)", "添加 Stalker 门户（MAC 地址）"),
    "keep": ("Radio gra dalej po wyjściu", "Keep playing after exit", "Nach dem Beenden weiterspielen", "Continuer après la sortie", "Seguir sonando al salir", "Continua dopo l’uscita", "Continuar após sair", "Doorspelen na afsluiten", "Hrát dál po ukončení", "Hrať ďalej po ukončení", "Грати далі після виходу", "Играть дальше после выхода", "Çıkınca çalmaya devam et", "退出后继续播放"),
    "disks": ("Dyski i sieć", "Disks and network", "Laufwerke und Netzwerk", "Disques et réseau", "Discos y red", "Dischi e rete", "Discos e rede", "Schijven en netwerk", "Disky a síť", "Disky a sieť", "Диски й мережа", "Диски и сеть", "Diskler ve ağ", "磁盘和网络"),
    "hint_list": ("OK – otwórz  ·  EXIT – wróć  ·  INFO – program  ·  0–9 – numer", "OK – open  ·  EXIT – back  ·  INFO – guide  ·  0–9 – number", "OK – öffnen  ·  EXIT – zurück  ·  INFO – Programm  ·  0–9 – Nummer", "OK – ouvrir  ·  EXIT – retour  ·  INFO – programme  ·  0–9 – numéro", "OK – abrir  ·  EXIT – atrás  ·  INFO – guía  ·  0–9 – número", "OK – apri  ·  EXIT – indietro  ·  INFO – guida  ·  0–9 – numero", "OK – abrir  ·  EXIT – voltar  ·  INFO – guia  ·  0–9 – número", "OK – openen  ·  EXIT – terug  ·  INFO – gids  ·  0–9 – nummer", "OK – otevřít  ·  EXIT – zpět  ·  INFO – program  ·  0–9 – číslo", "OK – otvoriť  ·  EXIT – späť  ·  INFO – program  ·  0–9 – číslo", "OK – відкрити  ·  EXIT – назад  ·  INFO – програма  ·  0–9 – номер", "OK – открыть  ·  EXIT – назад  ·  INFO – программа  ·  0–9 – номер", "OK – aç  ·  EXIT – geri  ·  INFO – rehber  ·  0–9 – numara", "OK 打开  ·  EXIT 返回  ·  INFO 节目单  ·  0–9 频道号"),
    "sd_iptv": ("Twoja lista M3U, Xtream albo Stalker", "Your M3U, Xtream or Stalker list", "Ihre M3U-, Xtream- oder Stalker-Liste", "Votre liste M3U, Xtream ou Stalker", "Tu lista M3U, Xtream o Stalker", "La tua lista M3U, Xtream o Stalker", "A sua lista M3U, Xtream ou Stalker", "Uw M3U-, Xtream- of Stalker-lijst", "Váš seznam M3U, Xtream nebo Stalker", "Váš zoznam M3U, Xtream alebo Stalker", "Ваш список M3U, Xtream або Stalker", "Ваш список M3U, Xtream или Stalker", "M3U, Xtream veya Stalker listeniz", "您的 M3U、Xtream 或 Stalker 列表"),
}
T = dict(texts.T)
for key, pl in USE.items():
    if pl not in rows: sys.exit("brak tłumaczenia: " + pl)
    T[key] = rows[pl]
T.update(OWN)
T["desc_iptv"] = OWN["sd_iptv"]; del T["sd_iptv"]
out = "# -*- coding: utf-8 -*-\n# Czesc tekstow pochodzi z programow na telefon i komputer: tools/make_texts.py\nfrom __future__ import unicode_literals\nCODES = %s\nT = {\n" % (tuple(texts.CODES),)
for k in T: out += '    "%s": (%s),\n' % (k, ", ".join('"%s"' % x.replace("\\", "\\\\").replace('"', '\\"') for x in T[k]))
(ROOT / "media/texts.py").write_text(out + "}\n", "utf-8")
print(len(T), "tekstów")
