# Menedżer aplikacji Paker na dekodery Enigma2 (wersja testowa)

Instaluje, aktualizuje, otwiera i usuwa programy Paker pilotem, na dekoderach z OpenATV, OpenPLi, OpenViX, Egami, DreamOS i podobnymi (Python 2.7 i 3). Niesprawdzony jeszcze na prawdziwym dekoderze.

Opcja 1 – sam Menedżer; wybierasz i instalujesz wtyczki potem pilotem. SSH (zalecane): `wget -qO- https://pakersoft.com/enigma2/install.sh | sh`

Opcja 2 – Menedżer razem ze wszystkimi dostępnymi wtyczkami: `wget -qO- https://pakersoft.com/enigma2/install.sh | sh -s all`.

Tylko wybrane wtyczki (bez Menedżera): `… | sh -s radio iptv video`.

## IPTV – listy bez wpisywania pilotem

Wtyczka 0.2.2 tworzy przy instalacji plik `/etc/enigma2/Iptv by Paker/playlists.txt`; aktualizacja nie nadpisuje go. Jeżeli istnieje plik z wersji 0.2.1 w `/etc/Iptv by Paker/playlists.txt`, a nowego jeszcze nie ma, jego zawartość jest kopiowana do nowej lokalizacji; stary plik pozostaje jako kopia. Przez SFTP (lub edytor na dekoderze) wklej pełny adres własnej listy M3U/M3U8 w każdym wierszu, albo całą treść M3U z nagłówkiem `#EXTM3U`. Obsługiwane są też ścieżki bezwzględne do istniejących plików M3U. Nie wstawiaj danych logowania do publicznych zgłoszeń. Jedno źródło ładuje się automatycznie po otwarciu IPTV; przy wielu wybierz listę zielonym przyciskiem. Zielony przycisk również ponownie odczytuje plik po zmianie. Wklejone adresy dostawców nie są pokazywane w menu; ulubione i ręczne dodawanie list pozostają dostępne. Kod wtyczki pozostaje w katalogu Plugins/Extensions/PakerIPTV – nie przenoś tych plików do /etc.

- `manager/` – menedżer, `ipscanner/` – Skaner IP, `media/` – wspólny kod Radia, IPTV i Wideo (w `radio/`, `iptv/`, `video/` są tylko numery wersji), `shared/paker.py` – wspólny wygląd i praca w tle.
- `python3 build.py <folder strony jkusa87-art.github.io> [nazwy]` buduje pakiety `.ipk` prosto do `enigma2/` na stronie i odświeża listę programów. Przed wydaniem podnieś wersję w `meta.json`.
- `python3 tests/test_all.py` i `tests/test_media.py` (także na Pythonie 2.7, po zbudowaniu wszystkiego) sprawdzają gotowe pakiety w udawanej Enigmie, `tools/check_templates.py` – listę na prawdziwym kodzie openATV i OpenPLi, `tools/shots.py` rysuje podgląd ekranów.
- Nowy program: [WYMAGANIA-WTYCZKI.md](WYMAGANIA-WTYCZKI.md) i pole `enigma2` w `apps.json` strony.
