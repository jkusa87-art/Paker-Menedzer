# Menedżer aplikacji Paker

Jeden program do instalowania i aktualizowania całej rodziny Paker na Windows:
**Paker by Paker**, **PDF Reader by Paker**, **PDF Editor by Paker**, **Print to PDF by Paker** – i każdego nowego programu z rodziny.

- pokazuje, które programy masz, w jakiej wersji, i czy jest nowsza,
- instaluje brakujące jednym kliknięciem (pojedynczo albo wszystkie naraz),
- przy każdym uruchomieniu sam się aktualizuje, a potem aktualizuje zainstalowane programy (można wyłączyć),
- nowe programy z rodziny pojawiają się automatycznie (etykieta „Nowość”).

**Pobierz:** [Paker-Menedzer-Windows.exe](https://github.com/jkusa87-art/Paker-Menedzer/releases/latest/download/Paker-Menedzer-Windows.exe) · strona: https://jkusa87-art.github.io/

## Multimedia

Zakładka „Multimedia” to programy do filmów i muzyki. Pierwszy z nich to **Wideo by Paker** – YouTube w oknie Paker
(oficjalny odtwarzacz, wyszukiwanie, a po zalogowaniu na konto Google subskrypcje, playlisty i polubione):
https://jkusa87-art.github.io/wideo/

## Rozrywka

Zakładka „Rozrywka” to klasyczne gry do zabicia czasu: Pasjans, Pająk, FreeCell, Saper, Kierki, Piramida, TriPeaks, Sudoku i Mahjong. Uruchamiają się
ze strony https://jkusa87-art.github.io/gry/ (bez internetu – z kopii wbudowanej w program), a ich źródła leżą w folderze [`gry/`](gry) – to zwykła strona WWW, która
działa też na telefonie.

## Android

Menedżer jest też na telefon i tablet (`PakerMenedzerAndroid`, Android 8+). Ma te same zakładki co wersja na Windows i tę samą listę
programów (`apps.json`), ale pokazuje tylko to, co działa na Androidzie:

- **aplikacje na Androida** – katalog informacyjny, sprawdzenie wersji oraz uruchamianie już zainstalowanych aplikacji; projekt 1.2.16 nie pobiera, nie instaluje i nie usuwa APK.
- **programy w przeglądarce** (np. Debloat Pro, Paker Web, Office by Paker) – „Otwórz online” oraz skrót na ekran główny,
- **gry** z zakładki Rozrywka – działają w aplikacji, bez internetu; też ze skrótem na ekran główny,
- „Prześlij uwagi” (e-mail lub GitHub, z danymi o wersji i telefonie) oraz informacja o numerze opublikowanego wydania Menedżera, bez instalowania aktualizacji.

Aplikacja dopisuje się do listy sama: w `apps.json` wystarczy dopisać w pozycji blok `"android": { "package": "…", "repo": "…", "asset": "…" }`
(`repo` i `asset` są opcjonalne – domyślnie repozytorium programu i pierwszy plik `.apk` z najnowszego wydania).
Plik `Paker-Menedzer-Android.apk` dołącza do wydania ten sam przepis „Wydanie” (potrzebuje sekretów `ANDROID_KEYSTORE_BASE64` i `ANDROID_KEYSTORE_PASSWORD`).

## Jak to działa

- Jedna lista programów dla wszystkich: plik [`apps.json`](https://jkusa87-art.github.io/apps.json) w repozytorium
  strony. Z niego powstają karty na stronie oraz listy w Menedżerze na Windows i na Androida – dopisanie (albo usunięcie)
  wpisu zmienia wszystkie trzy, bez wydawania nowej wersji. Pliki `PakerMenedzer/apps.json` nie trzeba edytować:
  to kopia na czas bez internetu, pobierana ze strony przy każdym budowaniu.
- Każdy system pokazuje to, co na nim działa: programy w przeglądarce i gry wszędzie, aplikacje na Androida (blok
  `android`) są prezentowane w katalogu telefonu, instalatory Windows (`asset`) tylko komputer.
- Najnowsza wersja programu to wydanie „latest” w jego repozytorium na GitHubie; zainstalowana wersja – wpis
  w Panelu sterowania (klucz `…\CurrentVersion\Uninstall\<uninstallKey>`, wartość `DisplayVersion`).
- Instalatory uruchamiane są po cichu (`/S`). Programy instalowane dla wszystkich użytkowników (PDF Reader,
  PDF Editor, Print to PDF) poproszą o zgodę administratora.

## Wydanie nowej wersji

Releases → Draft a new release → znacznik `vX.Y.Z` → Publish. Przepis „Wydanie” zbuduje instalator i dołączy go
do wydania. Wersję testową buduje wypchnięcie gałęzi `test-X.Y.Z` (plik w „Artifacts” przebiegu).

Licencja: GNU GPL v3.

## Standard

Program trzyma się [standardu programów Paker](https://jkusa87-art.github.io/STANDARD.md): instalator, ikona i animacja, 14 języków, motyw, pasek banerowy.

## Paker Intelligence Engine / Smart Scan

Windows: Ustawienia → Smart Scan. Android: przycisk Smart Scan. W obu wersjach
skan jest uruchamiany wyłącznie po zgodzie. Rozpoznawanie wielu profili działa na
lokalnych regułach i znanych możliwościach aplikacji, nie na historii użycia ani
treści plików. Nie wysyła ani nie zapisuje wyników. Profile można zmienić przed
wyświetleniem listy. Android rozpoznaje jedynie pakiety widoczne zgodnie z
ograniczeniami systemu; Windows odczytuje wpisy rejestru deinstalacji.
Niewykryty program nie oznacza pewności jego braku. Windows: Smart Install wymaga wyboru i akceptacji listy, korzysta z istniejącej weryfikacji instalatorów i zgody systemowej. Android: wyłącznie rekomendacje; brak ścieżki instalacji i aktualizacji APK zgodnie z aktywnym wstrzymaniem wydania.
Smart Scan jedynie informuje o budżecie pamięci, CPU i wolnym miejscu – nie certyfikuje
zgodności sprzętowej. Aktualizacje działają jak wcześniej.

EN: Smart Scan uses opt-in local registry/visible-package inventory and a shared
rule-based engine. Multiple suggested profiles are editable. A missing capability
is not proof that no app exists; unknown or unpublished apps are never auto-installed.
Windows users select and confirm each batch; Android is read-only under the release hold. No new Android permissions or AI API.

SDK contract: `Shared/IntelligenceEngine.cs` (version 1) consumes platform-neutral
`SmartApp` and `SmartHardware` records; the engine is a local recommendation
component, not a remote LLM. A catalogue entry can optionally declare
`smartCapabilities` (array of known capability IDs; unknown values are ignored).
Do not label media players as video editors or infer that a tool is insecure
or unused from the app inventory. External programs are detection signals;
third-party installation, usage monitoring, migration and repair automation
are outside this version.
