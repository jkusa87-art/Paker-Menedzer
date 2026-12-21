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


### Smart Workspace 1.3.1

- **Smart Profile:** wybór profili działa w bieżącej sesji; opcjonalny zapis wyłącznie ich identyfikatorów w ustawieniach lokalnych. W menu można usunąć zapis. Wyniki skanowania nie są zapisywane.
- **Smart Catalog:** zakładka „Dla mnie” szereguje katalog według pokrycia wybranych potrzeb i umożliwia wyszukiwanie. Zwykłe kategorie pozostają dostępne. Zakładka jest listą dopasowań, nie gwarancją zgodności sprzętowej.
- **Smart Migration (Windows):** eksport jawnie wybranych identyfikatorów programów do pliku `*.pakerpack.json`. Import ma limit rozmiaru, ścisły schemat i weryfikację aktualnego katalogu; ignoruje niedostępne i już zainstalowane pozycje, wymaga zaznaczenia i ponownej zgody na instalację. Nie przenosi konfiguracji, danych osobowych ani plików aplikacji.
- Android pozostaje katalogiem tylko do odczytu. Nie udostępnia importu instalacji ani APK w kanale publicznym.
- Osobny Windows Preview jest wersją próbną (GitHub prerelease, nie latest), bez APK; nie zmienia kanału aktualizacji produkcyjnych.

EN: profiles can optionally be saved locally, the searchable For me tab uses curated capability matching, and Windows Smart Migration exports selected catalogue IDs only. Import checks size, format, availability and explicit user consent. Android remains read-only. Windows preview is not a production update.


### Smart Diagnostics 1.3.2

- Smart Hardware: lokalny RAM fizyczny, architektura, procesory i wolne miejsce dysku danych. Opcjonalne metadane `smartRequirements.windows/android` zawierają `minRamMiB`, `minLogicalProcessors`, `architectures`. Brak lub błąd danych oznacza nieznaną zgodność; znana niezgodność blokuje rekomendowaną instalację w Smart Scan/Migration Windows. Spełnienie deklarowanych parametrów nie gwarantuje działania.
- Smart Repair: plan tylko do odczytu na podstawie wpisu instalacji, znanej wersji i lokalnej ścieżki EXE. Nie wykonuje napraw.
- Smart Cleanup: przegląd nakładających się funkcji wykrytych aplikacji; nie zbiera historii użycia ani nie usuwa aplikacji.
- Smart Portable (Windows): rozpoznaje cztery oficjalne szablony ZIP (Paker, PDF Reader, PDF Editor, IP Scanner), pobiera wyłącznie dokładny plik stabilnego wydania z wymaganym SHA-256 i rozmiarem. Zapis nie nadpisuje pliku i nie rozpakowuje ani nie uruchamia ZIP.
- Zachowano poprawki katalogu z 1.2.17 (mirror, no-cache, Termo i wersjonowane nazwy zasobów) oraz blokadę publicznego wydania Androida.


### Paker Assistant 1.3.5 (pilotaż lokalny)
Po zgodzie użytkownika asystent korzysta z ostatniej kopii katalogu, wykrytych wersji i wybranych profili. Polecenia PL: pomoc, szukaj: Paker, aktualizacje, rekomendacje. EN: help, find: Paker, updates, recommendations. Nie skanuje dodatkowych aplikacji, nie wysyła danych, nie instaluje i nie uruchamia programów. Rekomendacje są informacyjne, bez certyfikacji sprzętowej. Android: wyłącznie lokalny doradca tekstowy; blokada wydania pozostaje aktywna. Wspólny lokalny kontrakt v1 (AssistantController/CatalogAssistant) nie jest pełnym zewnętrznym SDK ani modelem generatywnym. Paker Connect pokazuje jedynie niezweryfikowany stan katalogu w Windows.


### Smart Hardware 1.3.6
Weryfikacja konfiguracji wydania dla siedmiu aplikacji: architektura Windows x64, minimalne API i znane ABI Androida. Dane dotyczą dokładnych tagów i plików; nowe wersje pozostają nieustalone do ponownej weryfikacji. [Dowody źródłowe](SMART_HARDWARE_EVIDENCE.md). Smart Scan i Migration ponownie sprawdzają znane niezgodności przed instalacją; Android pozostaje tylko do odczytu. Nie jest to pełny test kompatybilności, nie szacujemy RAM ani GPU.


### Smart Repair 1.3.7
Windows: po zgodzie lokalny przegląd zarejestrowanych wersji i ścieżek EXE (tylko atrybuty, bez czytania plików). Wybór pojedynczej aplikacji z potwierdzoną starszą wersją lub brakującym zarejestrowanym EXE. Brak cofania wersji, brak ponawiania zablokowanego wydania, brak naprawy przy nieznanej ścieżce, znanej niezgodności lub niewystarczającym/nieznanym miejscu. Ponowna kontrola wydania, stanu, SHA-256 i długości instalatora; normalny widoczny instalator po osobnym potwierdzeniu i ostrzeżeniu o kopii danych. Nie odinstalowuje, nie uruchamia aplikacji, nie naprawia systemu i nie tworzy kopii. Wynik potwierdza wyłącznie oczekiwaną wersję i obecność EXE; nie sprawność. Zwykła instalacja nie raportuje sukcesu bez zarejestrowanej wersji. Android pozostaje tylko do odczytu. EN: single-app explicit-consent interactive repair via verified release, no rollback or automatic repair, result checks version and EXE presence only.


### Smart Intelligence 1.3.9 (preview)

- Windows: po jawnej zgodzie jednorazowe wykrywanie znanych aktualnie otwartych narzędzi w sesji użytkownika. Nie jest to pomiar czasu ani historia użycia; nazwy procesów nie są zapisywane, wysyłane ani używane jako polecenia. Nie odczytujemy tytułów okien lub dokumentów.
- Dwa rodzaje rekomendacji: brakująca funkcja i opcjonalny odpowiednik Paker istniejącego narzędzia. Żadna aplikacja nie jest automatycznie usuwana ani instalowana; pakiet Windows wymaga zaznaczenia i ponownej akceptacji.
- Lokalne preferencje: jawne ukrycie wybranych rekomendacji, reset w oknie Smart Scan; tylko maks. 200 identyfikatorów katalogu. Ukrywanie dotyczy Smart Scan i Dla mnie, nie zwykłych kategorii. Android zapisuje preferencje w katalogu wyłączonym z backupu.
- Android: nadal katalog tylko do odczytu, rozpoznawanie widocznych zainstalowanych pakietów, bez statystyk historii użycia i bez nowych uprawnień. Nie publikujemy APK. Windows Preview nie zmienia stable/latest.
- SDK: wspólny silnik dodaje `RunningCapabilities`, `PakerAlternatives` i `SmartFeedback`. Menedżer plików może integrować te neutralne reguły bez dostępu do danych osobowych; nie jest częścią tego repozytorium.

### Smart Intelligence 1.3.10 — release candidate preview

Windows: consent, local preference save and installation confirmations default to No. Hidden recommendations can now be cleared from Settings without running another scan. Android: same independent reset; saved profiles migrate from legacy preferences to NoBackupFilesDir (previous device backups cannot be retroactively erased). No new Android permissions and no APK publication. Windows hosted release QA verifies the actual stable 1.2.25 and previous 1.3.9 preview assets by pinned SHA-256, then upgrades to the candidate and checks registered/executable version, existing settings and synthetic data before launch and uninstall. This does not substitute for manual UI/device testing or production Android review.
