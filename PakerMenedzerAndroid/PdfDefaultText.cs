namespace PakerMenedzer.Droid;

internal static class FileDefaultText
{
    // Same 14 supported languages and order as L.Codes; no remote strings.
    private static string Text(params string[] values)
    {
        var index = Array.IndexOf(L.Codes, L.Lang);
        return values[index < 0 ? 1 : index];
    }

    internal static string SetDefault => Text(
        "Ustaw jako domyślną", "Set as default", "Als Standard festlegen", "Définir par défaut", "Establecer como predeterminada",
        "Imposta come predefinita", "Definir como padrão", "Als standaard instellen", "Nastavit jako výchozí", "Nastaviť ako predvolenú",
        "Установити за замовчуванням", "Установить по умолчанию", "Varsayılan yap", "设为默认应用");

    internal static string TestPdf => Text(
        "Otwórz próbny PDF", "Open sample PDF", "Beispiel-PDF öffnen", "Ouvrir le PDF d’essai", "Abrir PDF de prueba", "Apri PDF di prova",
        "Abrir PDF de exemplo", "Voorbeeld-PDF openen", "Otevřít zkušební PDF", "Otvoriť skúšobné PDF", "Відкрити тестовий PDF",
        "Открыть тестовый PDF", "Örnek PDF’yi aç", "打开示例 PDF");

    internal static string Settings => Text(
        "Ustawienia", "Settings", "Einstellungen", "Paramètres", "Ajustes", "Impostazioni", "Configurações", "Instellingen", "Nastavení",
        "Nastavenia", "Налаштування", "Настройки", "Ayarlar", "设置");

    internal static string Help => Text(
        "Menedżer nie zmienia domyślnej aplikacji. Otwórz bezpieczny, przykładowy PDF. Jeżeli Android pokaże wybór, wybierz aplikację i „Zawsze”, jeśli jest dostępne. Jeżeli otworzy się inna aplikacja, w ustawieniach Androida znajdź ją na liście aplikacji, poszukaj „Otwórz domyślnie” i usuń domyślne przypisanie, jeśli system udostępnia tę opcję. Nazwy i dostępność zależą od telefonu. Wróć i spróbuj ponownie. Możesz pominąć ten krok.",
        "Manager does not change the default app. Open a safe sample PDF. If Android offers a choice, select the app and Always if available. If another app opens, find it in Android app settings, look for Open by default and clear its default association if your system offers that option. Names and availability vary by device. Return and try again. You can skip this step.",
        "Der Manager ändert die Standard-App nicht. Öffnen Sie eine sichere Beispiel-PDF. Falls Android eine Auswahl anbietet, wählen Sie die App und, falls verfügbar, Immer. Öffnet sich eine andere App, suchen Sie in den Android-App-Einstellungen nach ihr, unter Standardmäßig öffnen, und löschen Sie gegebenenfalls die Standardzuordnung. Bezeichnungen und Verfügbarkeit variieren je nach Gerät. Kehren Sie zurück und versuchen Sie es erneut. Sie können diesen Schritt überspringen.",
        "Le gestionnaire ne change pas l’application par défaut. Ouvrez un PDF d’essai sans risque. Si Android propose un choix, sélectionnez l’application et Toujours si disponible. Si une autre application s’ouvre, trouvez-la dans les paramètres des applications Android, cherchez Ouvrir par défaut et effacez l’association par défaut si cette option existe. Les noms et les options varient selon l’appareil. Revenez et réessayez. Vous pouvez ignorer cette étape.",
        "El gestor no cambia la aplicación predeterminada. Abre un PDF de prueba seguro. Si Android ofrece una elección, elige la aplicación y Siempre si está disponible. Si se abre otra aplicación, búscala en los ajustes de aplicaciones de Android, busca Abrir de forma predeterminada y borra la asociación si el sistema lo permite. Los nombres y opciones dependen del dispositivo. Vuelve e inténtalo de nuevo. Puedes omitir este paso.",
        "Il gestore non cambia l’app predefinita. Apri un PDF di prova sicuro. Se Android offre una scelta, seleziona l’app e Sempre se disponibile. Se si apre un’altra app, trovala nelle impostazioni delle app Android, cerca Apri per impostazione predefinita e cancella l’associazione se il sistema lo consente. Nomi e disponibilità variano in base al dispositivo. Torna indietro e riprova. Puoi saltare questo passaggio.",
        "O gerenciador não altera o aplicativo padrão. Abra um PDF de exemplo seguro. Se o Android oferecer uma escolha, selecione o aplicativo e Sempre, se disponível. Se outro aplicativo abrir, encontre-o nas configurações de aplicativos do Android, procure Abrir por padrão e limpe a associação se o sistema oferecer essa opção. Os nomes e a disponibilidade variam conforme o dispositivo. Volte e tente novamente. Você pode pular esta etapa.",
        "De beheerder wijzigt de standaard-app niet. Open een veilige voorbeeld-PDF. Als Android een keuze biedt, selecteer dan de app en Altijd als dat beschikbaar is. Als een andere app opent, zoek die dan in de Android-appinstellingen, zoek Standaard openen en wis de standaardkoppeling als het systeem die optie biedt. Namen en beschikbaarheid verschillen per apparaat. Ga terug en probeer opnieuw. U kunt deze stap overslaan.",
        "Správce nemění výchozí aplikaci. Otevřete bezpečné zkušební PDF. Pokud Android nabídne výběr, zvolte aplikaci a Vždy, je-li to dostupné. Jestliže se otevře jiná aplikace, najděte ji v nastavení aplikací Androidu, vyhledejte Otevírat ve výchozím nastavení a vymažte výchozí přiřazení, pokud to systém umožňuje. Názvy a dostupnost se liší podle zařízení. Vraťte se a zkuste to znovu. Tento krok můžete přeskočit.",
        "Správca nemení predvolenú aplikáciu. Otvorte bezpečné skúšobné PDF. Ak Android ponúkne výber, vyberte aplikáciu a Vždy, ak je to dostupné. Ak sa otvorí iná aplikácia, nájdite ju v nastaveniach aplikácií Androidu, vyhľadajte Otvoriť predvolene a vymažte predvolené priradenie, ak to systém umožňuje. Názvy a dostupnosť závisia od zariadenia. Vráťte sa a skúste znova. Tento krok môžete preskočiť.",
        "Менеджер не змінює програму за замовчуванням. Відкрийте безпечний тестовий PDF. Якщо Android запропонує вибір, оберіть програму та Завжди, якщо доступно. Якщо відкриється інша програма, знайдіть її в налаштуваннях програм Android, знайдіть Відкривати за замовчуванням і скиньте асоціацію, якщо система пропонує таку можливість. Назви й доступність залежать від пристрою. Поверніться та спробуйте ще раз. Цей крок можна пропустити.",
        "Менеджер не меняет приложение по умолчанию. Откройте безопасный тестовый PDF. Если Android предложит выбор, выберите приложение и Всегда, если доступно. Если откроется другое приложение, найдите его в настройках приложений Android, найдите Открывать по умолчанию и сбросьте соответствие, если система предлагает такую возможность. Названия и доступность зависят от устройства. Вернитесь и попробуйте снова. Этот шаг можно пропустить.",
        "Yönetici varsayılan uygulamayı değiştirmez. Güvenli bir örnek PDF açın. Android seçim sunarsa uygulamayı ve varsa Her zaman seçeneğini seçin. Başka bir uygulama açılırsa onu Android uygulama ayarlarında bulun, Varsayılan olarak aç seçeneğini arayın ve sistem izin veriyorsa varsayılan eşleştirmeyi temizleyin. Adlar ve kullanılabilirlik cihaza göre değişir. Geri dönüp tekrar deneyin. Bu adımı atlayabilirsiniz.",
        "管理器不会更改默认应用。请打开安全的示例 PDF。如果 Android 提供选择，请选择应用，并在可用时选择始终。如果打开了其他应用，请在 Android 应用设置中找到它，查找默认打开，并在系统提供该选项时清除默认关联。名称和可用性因设备而异。返回后重试。您可以跳过此步骤。");

    // Display the named fixed sample format in the already localized workflow.
    internal static string TestFile(FileDefaults.Sample sample) => TestPdf.Replace("PDF", sample.Format);
    internal static string HelpFor(FileDefaults.Sample sample) => Help.Replace("PDF", sample.Format);

    internal static string Unavailable => Text(
        "Nie udało się otworzyć pliku lub ustawień. Wybierz ustawienia aplikacji ręcznie.", "Could not open the file or settings. Open app settings manually.",
        "Datei oder Einstellungen konnten nicht geöffnet werden. Öffnen Sie die App-Einstellungen manuell.", "Impossible d’ouvrir le fichier ou les paramètres. Ouvrez manuellement les paramètres des applications.",
        "No se pudo abrir el archivo o los ajustes. Abre manualmente los ajustes de aplicaciones.", "Impossibile aprire il file o le impostazioni. Apri manualmente le impostazioni delle app.",
        "Não foi possível abrir o arquivo ou as configurações. Abra as configurações de aplicativos manualmente.", "Het bestand of de instellingen konden niet worden geopend. Open de appinstellingen handmatig.",
        "Soubor nebo nastavení nelze otevřít. Otevřete nastavení aplikací ručně.", "Súbor alebo nastavenia sa nepodarilo otvoriť. Otvorte nastavenia aplikácií ručne.",
        "Не вдалося відкрити файл або налаштування. Відкрийте налаштування програм вручну.", "Не удалось открыть файл или настройки. Откройте настройки приложений вручную.",
        "Dosya veya ayarlar açılamadı. Uygulama ayarlarını elle açın.", "无法打开文件或设置。请手动打开应用设置。");
}
