# Menedżer aplikacji Paker

Jeden program do instalowania i aktualizowania całej rodziny Paker na Windows:
**Paker by Paker**, **PDF Reader by Paker**, **PDF Editor by Paker**, **Print to PDF by Paker** – i każdego nowego programu z rodziny.

- pokazuje, które programy masz, w jakiej wersji, i czy jest nowsza,
- instaluje brakujące jednym kliknięciem (pojedynczo albo wszystkie naraz),
- przy każdym uruchomieniu sam się aktualizuje, a potem aktualizuje zainstalowane programy (można wyłączyć),
- nowe programy z rodziny pojawiają się automatycznie (etykieta „Nowość”).

**Pobierz:** [Paker-Menedzer-Windows.exe](https://github.com/jkusa87-art/Paker-Menedzer/releases/latest/download/Paker-Menedzer-Windows.exe) · strona: https://jkusa87-art.github.io/

## Rozrywka

Zakładka „Rozrywka” to klasyczne gry do zabicia czasu: Pasjans, Pająk, FreeCell, Saper, Kierki, Piramida, TriPeaks, Sudoku i Mahjong. Uruchamiają się
ze strony https://jkusa87-art.github.io/gry/ (bez internetu – z kopii wbudowanej w program), a ich źródła leżą w folderze [`gry/`](gry) – to zwykła strona WWW, która
działa też na telefonie.

## Jak to działa

- Lista programów to plik [`apps.json`](https://jkusa87-art.github.io/apps.json) na stronie. Dopisanie tam programu
  wystarczy, żeby pojawił się u wszystkich użytkowników Menedżera – bez wydawania nowej wersji. Kopia listy jest też
  wbudowana w program (gdy nie ma internetu).
- Najnowsza wersja programu to wydanie „latest” w jego repozytorium na GitHubie; zainstalowana wersja – wpis
  w Panelu sterowania (klucz `…\CurrentVersion\Uninstall\<uninstallKey>`, wartość `DisplayVersion`).
- Instalatory uruchamiane są po cichu (`/S`). Programy instalowane dla wszystkich użytkowników (PDF Reader,
  PDF Editor, Print to PDF) poproszą o zgodę administratora.

## Wydanie nowej wersji

Releases → Draft a new release → znacznik `vX.Y.Z` → Publish. Przepis „Wydanie” zbuduje instalator i dołączy go
do wydania. Wersję testową buduje wypchnięcie gałęzi `test-X.Y.Z` (plik w „Artifacts” przebiegu).

Licencja: GNU GPL v3.
