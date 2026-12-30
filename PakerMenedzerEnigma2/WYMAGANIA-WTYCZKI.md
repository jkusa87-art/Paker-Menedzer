# Wymagania dla wtyczki Paker na dekodery Enigma2

Wtyczka spełniająca te punkty podepnie się do Menedżera aplikacji Paker bez przeróbek.

**Pakiet**
- Jeden plik `.ipk` dla wszystkich dekoderów (`Architecture: all`): archiwum `ar` z `debian-binary`, `control.tar.gz`, `data.tar.gz` (gzip, nie xz ani zstd).
- Nazwa pakietu: `enigma2-plugin-extensions-paker-<nazwa>`, np. `enigma2-plugin-extensions-paker-radio`.
- Folder: `/usr/lib/enigma2/python/Plugins/Extensions/Paker<Nazwa>/`, np. `PakerRadio`. W nim `plugin.py`, `__init__.py`, `plugin.png` (100×40).
- Wersja w postaci `0.1.0`. Każda zmiana to wyższy numer.
- `Maintainer: PakerSoft.com <PakerSoft@gmail.com>`, licencja GPL-3.0.
- Daty plików w pakiecie prawdziwe, nie stałe. Inaczej po aktualizacji Python może użyć starego `.pyc`.
- Instalacja nie restartuje dekodera ani Enigmy. Robi to Menedżer, za zgodą użytkownika.

**Kod**
- Ten sam kod działa na Pythonie 2.7 i 3 (stare i nowe obrazy: OpenATV, OpenPLi, OpenViX, Egami, DreamOS).
- Tylko biblioteka standardowa i moduły Enigmy2. Bez `requests`, `six`, `pip`.
- `Plugins()` zwraca wpis `WHERE_PLUGINMENU`; Menedżer otwiera program przez `fnc(session, **kwargs)`.
- Internet i dłuższe prace w tle (wątek), a ekran zmienia tylko główny wątek (`eTimer`). Obraz TV nie może się zaciąć.
- Do etykiet w Pythonie 2 idą bajty UTF-8, w Pythonie 3 zwykły napis.
- Po wyjściu wraca poprzedni kanał TV, a timery i wątki są zatrzymane.
- Ustawienia w `/etc/enigma2/paker-<nazwa>.json`.

**Wygląd i obsługa**
- Całość obsługiwana pilotem: strzałki, OK, EXIT i cztery kolorowe przyciski, opisane na dole ekranu.
- Wymiary przeliczane na SD (720×576), HD i Full HD. Kolory jak w `shared/paker.py`: tło `#101a26`, panel `#182636`, zaznaczenie `#294664`, akcent `#f08a24`.
- 14 języków: pl, en, de, fr, es, it, pt, nl, cs, sk, uk, ru, tr, zh. Język z ustawień dekodera, a gdy go brak – angielski.

**Do wpisu w katalogu potrzebne są**
- plik `.ipk` o stałej nazwie `<Nazwa>-Enigma2.ipk` w najnowszym wydaniu programu na GitHubie; nazwa, opis i ikona są brane z `apps.json`.
