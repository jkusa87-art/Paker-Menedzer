# Menedżer aplikacji Paker na dekodery Enigma2 (wersja testowa)

Instaluje, aktualizuje, otwiera i usuwa programy Paker pilotem, na dekoderach z OpenATV, OpenPLi, OpenViX, Egami, DreamOS i podobnymi (Python 2.7 i 3). Niesprawdzony jeszcze na prawdziwym dekoderze.

Opcja 1 – sam Menedżer; wybierasz i instalujesz wtyczki potem pilotem. SSH (zalecane): `wget -qO- https://pakersoft.com/enigma2/install.sh | sh`

Opcja 2 – Menedżer razem ze wszystkimi dostępnymi wtyczkami: `wget -qO- https://pakersoft.com/enigma2/install.sh | sh -s all`.

Tylko wybrane wtyczki (bez Menedżera): `… | sh -s radio iptv video`.

## Co potrafią Radio, IPTV i Wideo (od 0.3.0)

- **IPTV**: listy M3U (także duże), Xtream Codes i portale Stalker (adres MAC), filmy i seriale z sezonami, przewodnik TV (od dostawcy, z listy albo darmowy dla kraju), archiwum, wznawianie filmów, numery kanałów z pilota, ukrywanie i blokowanie grup PIN-em, nagrywanie na dysk, dodawanie grupy do zwykłej listy kanałów dekodera.
- **Radio**: kraj, regiony, gatunki, cały świat, szukanie, tytuł granego utworu, zapamiętane utwory (INFO), ulubione w folderach, nagrywanie, timer snu, granie po wyjściu z programu.
- **Całe Twoje Wideo i Muzyka**: dyski i zasoby sieciowe, szukanie w podfolderach, wznawianie, następny plik sam. Od 0.6.0 także muzyka: utwory z dysków, popularne i szukanie w otwartym serwisie Audius (bez konta), odtwarzanie losowe i następny utwór sam; gdy gra, góra/dół i CH+/CH- zmieniają utwór. Serwisów takich jak YouTube i Netflix na dekoderze nie ma.
- Odtwarzacz do wyboru w Ustawieniach (GStreamer, DVB, a gdy są zainstalowane także GstPlayer i ExtePlayer3).

## Nowa wersja

Po otwarciu programu (`shared/update.py`) wyskakuje pytanie „Znaleziono nową wersję”: **Aktualizuj** pobiera, sprawdza sumę i instaluje, a potem pyta o restart interfejsu; **Pomiń** dotyczy tylko tej jednej wersji (`/etc/enigma2/paker-pominiete.json`); EXIT pyta przy następnym otwarciu. Podczas filmu i nagrywania pytanie czeka. Pomoc i Dostęp Zdalny aktualizuje się z menedżera.

## IPTV – listy bez wpisywania pilotem

Plik `/etc/enigma2/pakeriptv/playlists.txt` powstaje przy instalacji albo po Restart GUI, a aktualizacja go nie zmienia. Przez SFTP wklej w każdym wierszu adres własnej listy M3U, adres `get.php` od dostawcy Xtream albo ścieżkę do pliku M3U; można też wkleić całą treść M3U. Błędny wiersz jest pomijany. Adres `get.php` program sam zamienia na kategorie Xtream, a gdy serwer ich nie podaje – wczytuje zwykłą listę. Konta dodane pilotem są w `xtream.json` i `stalker.json` w tym samym folderze (tylko dla administratora dekodera, dane nieszyfrowane). W menu widać sam serwer, nigdy login ani hasło.

- `manager/` – menedżer, `ipscanner/` – Skaner IP, `media/` – wspólny kod Radia, IPTV i Wideo (w `radio/`, `iptv/`, `video/` są tylko numery wersji; `texts.py` uzupełnia `tools/make_texts.py` z tłumaczeń programów na telefon i komputer), `shared/paker.py` – wspólny wygląd i praca w tle.
- `python3 build.py <folder strony jkusa87-art.github.io> [nazwy]` buduje pakiety `.ipk` prosto do `enigma2/` na stronie i odświeża listę programów. Przed wydaniem podnieś wersję w `meta.json`.
- `python3 tests/test_all.py` i `tests/test_media.py` (także na Pythonie 2.7, po zbudowaniu wszystkiego) sprawdzają gotowe pakiety w udawanej Enigmie, `tools/check_templates.py` – listę na prawdziwym kodzie openATV i OpenPLi, `tools/check_api.py` – czy potrzebne funkcje i klawisze są w źródłach różnych obrazów, `tools/shots.py` rysuje podgląd ekranów.
- Nowy program: [WYMAGANIA-WTYCZKI.md](WYMAGANIA-WTYCZKI.md) i pole `enigma2` w `apps.json` strony.
