# Bezpieczeństwo / Security

## Zgłaszanie problemów

Jeżeli repozytorium udostępnia prywatne zgłoszenia podatności GitHub, użyj zakładki Security → Report a vulnerability. W przeciwnym razie poproś właściciela repozytorium o prywatny kanał kontaktu, bez publikowania szczegółów umożliwiających wykorzystanie podatności ani danych użytkowników w Issues.

If private vulnerability reporting is enabled, use GitHub Security → Report a vulnerability. Otherwise request a private contact channel from the repository owner without posting exploit details or personal data in public Issues.

## Integralność pobierania

Menedżer akceptuje stabilne wydania repozytoriów właściciela jkusa87-art. Pobranie wymaga znanego rozmiaru, SHA-256 z metadanych GitHub Releases, zgodności nazwy pliku i dozwolonego adresu HTTPS. W przypadku braku lub niezgodności instalator nie zostanie uruchomiony. Android sprawdza dodatkowo nazwę pakietu i korzysta z systemowej weryfikacji podpisu.

Skrót z GitHub Releases potwierdza zgodność pobranych bajtów z metadanymi GitHuba, ale **nie jest niezależnym podpisem wydawniczym**. Nie chroni przed sytuacją przejęcia konta wydawcy lub całego zaufanego kanału wydania. Wymaga to oddzielnego klucza wydawniczego, podpisanego manifestu oraz zaufanego publicznego klucza w Menedżerze. Klucza prywatnego nie należy umieszczać w repozytorium.

The SHA-256 release digest verifies downloaded bytes against GitHub release metadata, not independent publisher identity. A separate signed release manifest and pinned publisher key are a subsequent hardening step.

## Testy

`dotnet run --project tests/ReleaseIntegrity/ReleaseIntegrity.csproj -c Release`

Testy wykorzystują syntetyczne dane i atrapę HTTP. Nie uruchamiają instalatorów ani nie modyfikują systemu.

## Wydania od 1.2.15

Przekierowanie latest musi dotyczyć właściwego repozytorium i stabilnego numeru. Brak pliku lub błąd sieci nie jest traktowany jako gotowy instalator. Android pobiera wersję wskazaną w aktualnie wyświetlonym katalogu, nie zmienia jej w trakcie instalacji. Katalog ma ograniczony rozmiar, kontrolę wersji schematu oraz unikalnych identyfikatorów; zapis cache jest atomowy.

Workflow buduje Windows i Android z jednej migawki katalogu i gier. Publikuje komplet jako draft, dopiero po kompilacjach, testach i porównaniu certyfikatu Android z v1.2.12, v1.2.13 i v1.2.14. Nie zastępuje istniejących wydań.
