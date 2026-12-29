# Prywatność – anonimowy licznik użytkowników w Menedżerze Paker

Licznik jest dobrowolny i domyślnie wyłączony. Menedżer pyta o zgodę raz, najwcześniej dzień po pierwszym uruchomieniu. Bez odpowiedzi „Tak” niczego nie wysyła, a wszystkie funkcje działają tak samo.

- **Co się dzieje po zgodzie:** raz w tygodniu i raz w miesiącu, przy uruchomieniu, Menedżer pobiera z GitHuba mały plik licznika. Jego nazwa zawiera tylko tydzień albo miesiąc i system: Windows lub Android.
- **Co widzi PakerSoft:** łączną liczbę pobrań każdego pliku. Nie widzi, kto i skąd go pobrał.
- **Czego nie ma w żądaniu:** identyfikatora, nazwy, konta, wersji programu ani listy programów.
- **Co widzi GitHub:** adres IP i zwykłe dane połączenia, tak jak przy sprawdzaniu aktualizacji ([polityka prywatności GitHuba](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement)).
- **Co zostaje na urządzeniu:** Twój wybór, dzień pierwszego uruchomienia i ostatnio policzony tydzień i miesiąc.
- **Zmiana zgody:** ustawienia → „Anonimowy licznik użytkowników”. Po wyłączeniu nic więcej nie jest wysyłane.
- W wydaniu z Microsoft Store licznika nie ma. Liczby są publiczne w [wydaniu „licznik”](https://github.com/jkusa87-art/Paker-Menedzer/releases/tag/licznik).

---

# Prywatność – Pulpit Paker, Dysk Google i Zdjęcia Google

Połączenie z Google jest dobrowolne. Bez niego Pulpit działa tylko na tym komputerze.

- **Logowanie** odbywa się na stronie Google w Twojej przeglądarce. Program nie widzi hasła. Zgoda jest wystawiona na nazwę „PakerSoft”.
- **Zakres:** program prosi tylko o dostęp do plików, które sam tworzy (`drive.file`), i o adres e-mail konta, żeby pokazać, z którym kontem jest połączony. Zgoda na Dysk jest wspólna dla programów Paker. Reszty Dysku Pulpit nie widzi.
- **Zdjęcia Google** (funkcja pojawi się po weryfikacji przez Google) to osobna, dobrowolna zgoda (`photospicker.mediaitems.readonly`), o którą program prosi dopiero po wybraniu „Kopiuj ze Zdjęć Google…”. Program dostaje tylko te zdjęcia i filmy, które sam zaznaczysz na stronie Google, i kopiuje je wprost na to urządzenie. Reszty biblioteki nie widzi i niczego w niej nie zmienia. Jeśli Pulpit jest połączony z Dyskiem Google, kopie trafiają też na Twój Dysk. Zgodę usuniesz z programu w tym samym oknie; Dysk działa wtedy dalej.
- **Co wysyła:** pliki, foldery i skróty z folderu „Pulpit Paker” trafiają wprost z komputera na Twój Dysk Google. PakerSoft nie ma do nich dostępu i nie prowadzi serwera, przez który by przechodziły.
- **Sejf:** pliki z Sejfu są szyfrowane na Twoim urządzeniu, zanim trafią na Dysk Google. Hasło i klucz awaryjny nigdzie nie są wysyłane i PakerSoft ich nie zna. Na Dysku widać liczbę zaszyfrowanych plików, ich przybliżony rozmiar i daty, ale nie nazwy ani treść. Pliki, które były na Dysku przed włożeniem do Sejfu, Google trzyma w koszu do 30 dni.
- **Co zostaje na komputerze:** zgoda Google zaszyfrowana przez Windows (DPAPI) oraz lista zsynchronizowanych plików, miejsca ikon, tapeta i historia synchronizacji (nazwy plików i daty, ostatnie 1000 wpisów; można ją wyczyścić).
- **Android:** zgoda Google jest zaszyfrowana kluczem z Android Keystore i nie trafia do kopii zapasowej telefonu, tak samo jak pliki Pulpitu. Pliki leżą w prywatnej pamięci Menedżera; inna aplikacja dostaje tylko ten plik, który w niej otworzysz albo jej udostępnisz.
- **Bez reklam i bez uczenia modeli:** dane z Google służą tylko do synchronizacji Pulpitu i do kopiowania zdjęć, które wybierzesz. Korzystanie z danych z interfejsów Google odbywa się zgodnie z [Google API Services User Data Policy](https://developers.google.com/terms/api-services-user-data-policy), w tym z zasadami Limited Use.
- **Odłączenie:** ikona chmury → „Odłącz to konto”. Pliki zostają w obu miejscach. Zgodę u Google cofniesz na [myaccount.google.com/permissions](https://myaccount.google.com/permissions); dotyczy to też innych programów Paker połączonych z tym kontem.

---

# Privacy – Paker Desktop, Google Drive and Google Photos

Connecting to Google is optional. You sign in on Google’s page in your own browser and the consent is issued to “PakerSoft”. The program asks only for files it creates (`drive.file`), a permission shared by Paker programs, and for your account e-mail address, shown in the program. Files from the “Paker Desktop” folder go directly from your computer to your Google Drive; PakerSoft has no access to them and runs no server for them. The Google permission is stored on your computer encrypted by Windows (DPAPI). Google Photos (this feature will appear once Google has verified it) uses a separate optional permission (`photospicker.mediaitems.readonly`), requested only when you choose “Copy from Google Photos…”. The program receives only the photos and videos you select on Google’s page and copies them directly to your device; it does not see or change the rest of your library. If the desktop is connected to Google Drive, the copies are also saved to your Drive. You can remove this permission from the program in the same window. Google data is used only to sync the desktop and to copy the photos you select, never for ads or training models. The use of information received from Google APIs will adhere to the [Google API Services User Data Policy](https://developers.google.com/terms/api-services-user-data-policy), including the Limited Use requirements. Files in the vault are encrypted on your computer before they reach Google Drive; the password and the emergency key are never sent anywhere. Drive shows only the number, approximate size and dates of the encrypted files. Disconnect with the cloud icon → “Disconnect this account”; files stay in both places. The sync history (file names and dates, the last 1000 entries) is kept only on this computer and can be cleared. On Android the permission is encrypted with an Android Keystore key, and neither it nor the desktop files are included in the phone’s cloud backup; other apps get only the file you open in them or share.

---

# Privacy – anonymous user counter in Paker Manager

The counter is optional and off by default. The manager asks once, no earlier than the day after the first start. Unless you answer “Yes”, nothing is sent and all features work the same. If you agree, once a week and once a month, on start, the manager downloads a small counter file from GitHub. Its name contains only the week or month and the system (Windows or Android). PakerSoft sees only the total number of downloads of each file. The request contains no identifier, name, account, program version or list of programs. GitHub sees the IP address and ordinary connection data, as it does when checking for updates ([GitHub privacy statement](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement)). Your choice, the day of the first start and the last counted week and month stay on your device. Change your choice in the settings → “Anonymous user counter”. The Microsoft Store edition has no counter.

Kontakt / contact: pakersoft@gmail.com
