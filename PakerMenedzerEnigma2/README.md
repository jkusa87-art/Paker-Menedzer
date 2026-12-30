# Menedżer aplikacji Paker na dekodery Enigma2 (wersja testowa)

Instaluje, aktualizuje, otwiera i usuwa programy Paker pilotem, na dekoderach z OpenATV, OpenPLi, OpenViX, Egami, DreamOS i podobnymi (Python 2.7 i 3). Niesprawdzony jeszcze na prawdziwym dekoderze.

Instalacja przez SSH albo Telnet: `wget -qO- https://pakersoft.com/enigma2/install.sh | sh`

Wybrane programy: `… | sh -s radio iptv video`, wszystko: `… | sh -s all`.

- `manager/` – menedżer, `ipscanner/` – Skaner IP, `media/` – wspólny kod Radia, IPTV i Wideo (w `radio/`, `iptv/`, `video/` są tylko numery wersji), `shared/paker.py` – wspólny wygląd i praca w tle.
- `python3 build.py <folder strony jkusa87-art.github.io> [nazwy]` buduje pakiety `.ipk` prosto do `enigma2/` na stronie i odświeża listę programów. Przed wydaniem podnieś wersję w `meta.json`.
- `python3 tests/test_all.py` i `tests/test_media.py` (także na Pythonie 2.7, po zbudowaniu wszystkiego) sprawdzają gotowe pakiety w udawanej Enigmie, `tools/check_templates.py` – listę na prawdziwym kodzie openATV i OpenPLi, `tools/shots.py` rysuje podgląd ekranów.
- Nowy program: [WYMAGANIA-WTYCZKI.md](WYMAGANIA-WTYCZKI.md) i pole `enigma2` w `apps.json` strony.
