# Prywatność – Pulpit Paker i Dysk Google

Połączenie z Google jest dobrowolne. Bez niego Pulpit działa tylko na tym komputerze.

- **Logowanie** odbywa się na stronie Google w Twojej przeglądarce. Program nie widzi hasła. Zgoda jest wystawiona na nazwę „PakerSoft”.
- **Zakres:** program prosi tylko o dostęp do plików, które sam tworzy (`drive.file`), i o adres e-mail konta, żeby pokazać, z którym kontem jest połączony. Zgoda na Dysk jest wspólna dla programów Paker. Reszty Dysku Pulpit nie widzi.
- **Co wysyła:** pliki, foldery i skróty z folderu „Pulpit Paker” trafiają wprost z komputera na Twój Dysk Google. PakerSoft nie ma do nich dostępu i nie prowadzi serwera, przez który by przechodziły.
- **Sejf:** pliki z Sejfu są szyfrowane na tym komputerze, zanim trafią na Dysk Google. Hasło i klucz awaryjny nigdzie nie są wysyłane i PakerSoft ich nie zna. Na Dysku widać liczbę zaszyfrowanych plików, ich przybliżony rozmiar i daty, ale nie nazwy ani treść. Pliki, które były na Dysku przed włożeniem do Sejfu, Google trzyma w koszu do 30 dni.
- **Co zostaje na komputerze:** zgoda Google zaszyfrowana przez Windows (DPAPI) oraz lista zsynchronizowanych plików, miejsca ikon, tapeta i historia synchronizacji (nazwy plików i daty, ostatnie 1000 wpisów; można ją wyczyścić).
- **Android:** zgoda Google jest zaszyfrowana kluczem z Android Keystore i nie trafia do kopii zapasowej telefonu, tak samo jak pliki Pulpitu. Pliki leżą w prywatnej pamięci Menedżera; inna aplikacja dostaje tylko ten plik, który w niej otworzysz albo jej udostępnisz.
- **Bez reklam i bez uczenia modeli:** dane z Google służą tylko do synchronizacji Pulpitu. Korzystanie z danych z interfejsów Google odbywa się zgodnie z [Google API Services User Data Policy](https://developers.google.com/terms/api-services-user-data-policy), w tym z zasadami Limited Use.
- **Odłączenie:** ikona chmury → „Odłącz to konto”. Pliki zostają w obu miejscach. Zgodę u Google cofniesz na [myaccount.google.com/permissions](https://myaccount.google.com/permissions); dotyczy to też innych programów Paker połączonych z tym kontem.

---

# Privacy – Paker Desktop and Google Drive

Connecting to Google is optional. You sign in on Google’s page in your own browser and the consent is issued to “PakerSoft”. The program asks only for files it creates (`drive.file`), a permission shared by Paker programs, and for your account e-mail address, shown in the program. Files from the “Paker Desktop” folder go directly from your computer to your Google Drive; PakerSoft has no access to them and runs no server for them. The Google permission is stored on your computer encrypted by Windows (DPAPI). Google data is used only to sync the desktop, never for ads or training models. The use of information received from Google APIs will adhere to the [Google API Services User Data Policy](https://developers.google.com/terms/api-services-user-data-policy), including the Limited Use requirements. Files in the vault are encrypted on your computer before they reach Google Drive; the password and the emergency key are never sent anywhere. Drive shows only the number, approximate size and dates of the encrypted files. Disconnect with the cloud icon → “Disconnect this account”; files stay in both places. The sync history (file names and dates, the last 1000 entries) is kept only on this computer and can be cleared. On Android the permission is encrypted with an Android Keystore key, and neither it nor the desktop files are included in the phone’s cloud backup; other apps get only the file you open in them or share.

Kontakt / contact: pakersoft@gmail.com
