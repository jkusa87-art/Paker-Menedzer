# Smart Hardware — source-checked release configurations (1.3.6)

PL: Dane odczytano z konkretnych commitów opublikowanych wydań, z plików projektu lub workflow. Sprawdzono nazwy rzeczywistych publicznych artefaktów w metadanych GitHub. Nie są to pomiary binariów, pełne wymagania ani test działania. Nowy tag, inny plik lub pakiet automatycznie traci dopasowanie dowodu. RAM, GPU, miejsce instalacji i rzeczywista emulacja pozostają nieustalone bez danych producenta. Android poniżej API 26 nie uruchomi samego Menedżera, ale model wymagań zachowuje poprawną semantykę dla innych aplikacji.

EN: source configuration, not a binary audit or runtime guarantee. Exact release binding only.

| Application | Tag | Platform | Configuration | Source |
|---|---|---|---|---|
| Paker | v1.8.16 | windows | win-x64 | [źródło](https://github.com/jkusa87-art/Paker/blob/4dd520d66dd02ef73ee04f1d6aca7b2e46b7b1f5/Paker/Paker.csproj) |
| Paker | v1.8.16 | android | API 26, arm64-v8a/armeabi-v7a/x86_64 | [źródło](https://github.com/jkusa87-art/Paker/blob/4dd520d66dd02ef73ee04f1d6aca7b2e46b7b1f5/PakerAndroid/PakerAndroid.csproj) |
| PDF-Reader-by-Paker | v0.11.7 | windows | win-x64 | [źródło](https://github.com/jkusa87-art/PDF-Reader-by-Paker/blob/187955e051bdb49b46e1a634f4725a7a8804e0a8/.github/workflows/wydanie.yml) |
| PDF-Reader-by-Paker | v0.11.7 | android | API 26, arm64-v8a/armeabi-v7a/x86_64 | [źródło](https://github.com/jkusa87-art/PDF-Reader-by-Paker/blob/187955e051bdb49b46e1a634f4725a7a8804e0a8/PakerReaderAndroid/PakerReaderAndroid.csproj) |
| PDF-Editor-by-Paker | v0.20.10 | windows | win-x64 | [źródło](https://github.com/jkusa87-art/PDF-Editor-by-Paker/blob/f97cefd8c740e7b3898762947e5ea974e72eb0f0/.github/workflows/wydanie.yml) |
| PDF-Editor-by-Paker | v0.20.10 | android | API 26, arm64-v8a/armeabi-v7a/x86_64 | [źródło](https://github.com/jkusa87-art/PDF-Editor-by-Paker/blob/f97cefd8c740e7b3898762947e5ea974e72eb0f0/PakerEditorAndroid/PakerEditorAndroid.csproj) |
| IP-Scanner-by-Paker | v0.3.6 | windows | win-x64 | [źródło](https://github.com/jkusa87-art/IP-Scanner-by-Paker/blob/3416cf9ec9b86e3a6d208857118cdb221e536d86/.github/workflows/wydanie.yml) |
| WiFi-Scanner-by-Paker | v1.1.15 | android | API 24, ABI nieustalone | [źródło](https://github.com/jkusa87-art/WiFi-Scanner-by-Paker/blob/779f2a519f86186c2b9f946435b6dac0eaa048de/android/app/build.gradle) |
| Battery-Info-by-Paker | v0.6.13 | android | API 26, ABI nieustalone | [źródło](https://github.com/jkusa87-art/Battery-Info-by-Paker/blob/4360470964664e998d969150736c163aadd29b12/android/app/build.gradle) |
| HardCheck-by-Paker | v0.1.17 | android | API 24, ABI nieustalone | [źródło](https://github.com/jkusa87-art/HardCheck-by-Paker/blob/ea5b836ccd3270b94ec231b38037b2df305b8d7b/android/app/build.gradle) |
