using System.Globalization;

namespace Paker.Menedzer.Linux;

/// <summary>Teksty w 14 językach; kolejność jak w Codes. Język: wybrany ręcznie, potem systemu, a gdy go nie ma – angielski.</summary>
internal static class L
{
    public static readonly string[] Codes = { "pl", "en", "de", "fr", "es", "it", "pt", "nl", "cs", "sk", "uk", "ru", "tr", "zh" };
    public static readonly string[] Names = { "Polski", "English", "Deutsch", "Français", "Español", "Italiano", "Português", "Nederlands", "Čeština", "Slovenčina", "Українська", "Русский", "Türkçe", "中文" };
    public static string Language { get; private set; } = "en";

    public static void Init(string wanted)
    {
        var system = (Environment.GetEnvironmentVariable("LC_ALL") is { Length: > 1 } a ? a
            : Environment.GetEnvironmentVariable("LC_MESSAGES") is { Length: > 1 } m ? m
            : Environment.GetEnvironmentVariable("LANG") ?? "en")[..2].ToLowerInvariant();
        Language = Codes.Contains(wanted) ? wanted : Codes.Contains(system) ? system : "en";
    }

    public static string T(string key) => Text[key][Array.IndexOf(Codes, Language)];

    /// <summary>Teksty Pulpitu: te same, co na Windows i Androidzie (PakerMenedzer/Teksty.cs, kluczem jest tekst polski).</summary>
    public static string Pick(string pl, string en) => Language switch
    {
        "pl" => pl, "en" => en,
        _ => PakerMenedzer.Teksty.More.TryGetValue(pl, out var t) && Array.IndexOf(PakerMenedzer.Teksty.Codes, Language) is >= 0 and var i ? t[i] : en,
    };

    // program działa bez biblioteki ICU, więc nazwy dni i miesięcy ma własne; tydzień od poniedziałku
    private static readonly string[] MonthNames =
    {
        "styczeń,luty,marzec,kwiecień,maj,czerwiec,lipiec,sierpień,wrzesień,październik,listopad,grudzień", "January,February,March,April,May,June,July,August,September,October,November,December",
        "Januar,Februar,März,April,Mai,Juni,Juli,August,September,Oktober,November,Dezember", "janvier,février,mars,avril,mai,juin,juillet,août,septembre,octobre,novembre,décembre",
        "enero,febrero,marzo,abril,mayo,junio,julio,agosto,septiembre,octubre,noviembre,diciembre", "gennaio,febbraio,marzo,aprile,maggio,giugno,luglio,agosto,settembre,ottobre,novembre,dicembre",
        "janeiro,fevereiro,março,abril,maio,junho,julho,agosto,setembro,outubro,novembro,dezembro", "januari,februari,maart,april,mei,juni,juli,augustus,september,oktober,november,december",
        "leden,únor,březen,duben,květen,červen,červenec,srpen,září,říjen,listopad,prosinec", "január,február,marec,apríl,máj,jún,júl,august,september,október,november,december",
        "січень,лютий,березень,квітень,травень,червень,липень,серпень,вересень,жовтень,листопад,грудень", "январь,февраль,март,апрель,май,июнь,июль,август,сентябрь,октябрь,ноябрь,декабрь",
        "Ocak,Şubat,Mart,Nisan,Mayıs,Haziran,Temmuz,Ağustos,Eylül,Ekim,Kasım,Aralık", "1月,2月,3月,4月,5月,6月,7月,8月,9月,10月,11月,12月",
    };
    private static readonly string[] DayNames =
    {
        "poniedziałek,wtorek,środa,czwartek,piątek,sobota,niedziela", "Monday,Tuesday,Wednesday,Thursday,Friday,Saturday,Sunday", "Montag,Dienstag,Mittwoch,Donnerstag,Freitag,Samstag,Sonntag",
        "lundi,mardi,mercredi,jeudi,vendredi,samedi,dimanche", "lunes,martes,miércoles,jueves,viernes,sábado,domingo", "lunedì,martedì,mercoledì,giovedì,venerdì,sabato,domenica",
        "segunda-feira,terça-feira,quarta-feira,quinta-feira,sexta-feira,sábado,domingo", "maandag,dinsdag,woensdag,donderdag,vrijdag,zaterdag,zondag", "pondělí,úterý,středa,čtvrtek,pátek,sobota,neděle",
        "pondelok,utorok,streda,štvrtok,piatok,sobota,nedeľa", "понеділок,вівторок,середа,четвер,п’ятниця,субота,неділя", "понедельник,вторник,среда,четверг,пятница,суббота,воскресенье",
        "Pazartesi,Salı,Çarşamba,Perşembe,Cuma,Cumartesi,Pazar", "星期一,星期二,星期三,星期四,星期五,星期六,星期日",
    };
    private static readonly string[] DayMarks = { "pn,wt,śr,cz,pt,so,nd", "Mo,Tu,We,Th,Fr,Sa,Su", "Mo,Di,Mi,Do,Fr,Sa,So", "lu,ma,me,je,ve,sa,di", "lu,ma,mi,ju,vi,sá,do", "lu,ma,me,gi,ve,sa,do", "2ª,3ª,4ª,5ª,6ª,sá,do", "ma,di,wo,do,vr,za,zo", "po,út,st,čt,pá,so,ne", "po,ut,st,št,pi,so,ne", "пн,вт,ср,чт,пт,сб,нд", "пн,вт,ср,чт,пт,сб,вс", "Pt,Sa,Ça,Pe,Cu,Ct,Pa", "一,二,三,四,五,六,日" };
    private static string[] Mine(string[] all) => all[Array.IndexOf(Codes, Language)].Split(',');
    public static string Month(DateTime d) => Mine(MonthNames)[d.Month - 1] + " " + d.Year;
    public static string Day(DateTime d) => Mine(DayNames)[((int)d.DayOfWeek + 6) % 7];
    public static string[] Marks => Mine(DayMarks);
    public static string Date(DateTime d) => Language switch { "en" => d.ToString("d MMM yyyy"), "zh" => d.ToString("yyyy-MM-dd"), "fr" or "es" or "it" or "pt" => d.ToString("dd'/'MM'/'yyyy"), "nl" => d.ToString("dd-MM-yyyy"), _ => d.ToString("dd.MM.yyyy") };

    public static readonly Dictionary<string, string[]> Text = new()
    {
        ["name"] = new[] { "Menedżer aplikacji Paker", "Paker App Manager", "Paker-App-Manager", "Gestionnaire d’applis Paker", "Gestor de aplicaciones Paker", "Gestore app Paker", "Gerenciador de apps Paker", "Paker-appbeheer", "Správce aplikací Paker", "Správca aplikácií Paker", "Менеджер застосунків Paker", "Менеджер приложений Paker", "Paker Uygulama Yöneticisi", "Paker 应用管理器" },
        ["tag"] = new[] { "Cała rodzina Paker w jednym miejscu", "The whole Paker family in one place", "Die ganze Paker-Familie an einem Ort", "Toute la famille Paker au même endroit", "Toda la familia Paker en un solo lugar", "Tutta la famiglia Paker in un unico posto", "Toda a família Paker num só lugar", "De hele Paker-familie op één plek", "Celá rodina Paker na jednom místě", "Celá rodina Paker na jednom mieste", "Уся родина Paker в одному місці", "Всё семейство Paker в одном месте", "Tüm Paker ailesi tek yerde", "整个 Paker 系列，一处搞定" },
        ["search"] = new[] { "Szukaj programu…", "Search apps…", "Programme suchen…", "Rechercher…", "Buscar programas…", "Cerca programmi…", "Pesquisar…", "Apps zoeken…", "Hledat…", "Hľadať…", "Пошук програм…", "Поиск программ…", "Uygulama ara…", "搜索应用…" },
        ["installed"] = new[] { "Zainstalowane", "Installed", "Installiert", "Installés", "Instalados", "Installati", "Instalados", "Geïnstalleerd", "Nainstalované", "Nainštalované", "Встановлені", "Установленные", "Yüklü", "已安装" },
        ["install"] = new[] { "Zainstaluj", "Install", "Installieren", "Installer", "Instalar", "Installa", "Instalar", "Installeren", "Nainstalovat", "Nainštalovať", "Встановити", "Установить", "Kur", "安装" },
        ["update"] = new[] { "Aktualizuj", "Update", "Aktualisieren", "Mettre à jour", "Actualizar", "Aggiorna", "Atualizar", "Bijwerken", "Aktualizovat", "Aktualizovať", "Оновити", "Обновить", "Güncelle", "更新" },
        ["open"] = new[] { "Otwórz", "Open", "Öffnen", "Ouvrir", "Abrir", "Apri", "Abrir", "Openen", "Otevřít", "Otvoriť", "Відкрити", "Открыть", "Aç", "打开" },
        ["play"] = new[] { "Graj", "Play", "Spielen", "Jouer", "Jugar", "Gioca", "Jogar", "Spelen", "Hrát", "Hrať", "Грати", "Играть", "Oyna", "开始游戏" },
        ["remove"] = new[] { "Odinstaluj", "Uninstall", "Deinstallieren", "Désinstaller", "Desinstalar", "Disinstalla", "Desinstalar", "Verwijderen", "Odinstalovat", "Odinštalovať", "Видалити", "Удалить", "Kaldır", "卸载" },
        ["removeAsk"] = new[] { "Odinstalować {0}? Twoje pliki i ustawienia zostaną.", "Uninstall {0}? Your files and settings will stay.", "{0} deinstallieren? Ihre Dateien und Einstellungen bleiben erhalten.", "Désinstaller {0} ? Vos fichiers et réglages seront conservés.", "¿Desinstalar {0}? Tus archivos y ajustes se conservarán.", "Disinstallare {0}? File e impostazioni resteranno.", "Desinstalar {0}? Os seus ficheiros e definições ficam.", "{0} verwijderen? Je bestanden en instellingen blijven bewaard.", "Odinstalovat {0}? Vaše soubory a nastavení zůstanou.", "Odinštalovať {0}? Vaše súbory a nastavenia zostanú.", "Видалити {0}? Ваші файли й налаштування залишаться.", "Удалить {0}? Ваши файлы и настройки останутся.", "{0} kaldırılsın mı? Dosyaların ve ayarların kalır.", "卸载 {0}？您的文件和设置会保留。" },
        ["cancel"] = new[] { "Anuluj", "Cancel", "Abbrechen", "Annuler", "Cancelar", "Annulla", "Cancelar", "Annuleren", "Zrušit", "Zrušiť", "Скасувати", "Отмена", "İptal", "取消" },
        ["loading"] = new[] { "Wczytuję listę programów…", "Loading the list of apps…", "Programmliste wird geladen…", "Chargement de la liste…", "Cargando la lista de programas…", "Carico l’elenco dei programmi…", "A carregar a lista de programas…", "Lijst met apps laden…", "Načítám seznam programů…", "Načítavam zoznam programov…", "Завантажую список програм…", "Загружаю список программ…", "Uygulama listesi yükleniyor…", "正在加载应用列表…" },
        ["fresh"] = new[] { "Wszystko aktualne.", "Everything is up to date.", "Alles ist aktuell.", "Tout est à jour.", "Todo está al día.", "Tutto è aggiornato.", "Está tudo atualizado.", "Alles is bijgewerkt.", "Vše je aktuální.", "Všetko je aktuálne.", "Усе оновлено.", "Всё обновлено.", "Her şey güncel.", "一切均为最新。" },
        ["offline"] = new[] { "Brak internetu – pokazuję ostatnio zapisaną listę.", "No internet – showing the last saved list.", "Kein Internet – die zuletzt gespeicherte Liste wird angezeigt.", "Pas d’Internet – dernière liste enregistrée affichée.", "Sin internet: se muestra la última lista guardada.", "Nessuna connessione: mostro l’ultimo elenco salvato.", "Sem internet – é mostrada a última lista guardada.", "Geen internet – de laatst opgeslagen lijst wordt getoond.", "Bez internetu – zobrazuji poslední uložený seznam.", "Bez internetu – zobrazujem posledný uložený zoznam.", "Немає інтернету – показую останній збережений список.", "Нет интернета – показываю последний сохранённый список.", "İnternet yok – son kayıtlı liste gösteriliyor.", "无网络，显示上次保存的列表。" },
        ["downloading"] = new[] { "Pobieram: {0}  {1}%", "Downloading: {0}  {1}%", "Wird geladen: {0}  {1}%", "Téléchargement : {0}  {1}%", "Descargando: {0}  {1}%", "Scaricamento: {0}  {1}%", "A transferir: {0}  {1}%", "Downloaden: {0}  {1}%", "Stahuji: {0}  {1}%", "Sťahujem: {0}  {1}%", "Завантажую: {0}  {1}%", "Скачиваю: {0}  {1}%", "İndiriliyor: {0}  %{1}", "正在下载：{0}  {1}%" },
        ["done"] = new[] { "Gotowe: {0}. Znajdziesz go też w menu programów.", "Done: {0}. It is also in your app menu.", "Fertig: {0}. Auch im Programmmenü zu finden.", "Terminé : {0}. Aussi dans le menu des applications.", "Listo: {0}. También está en el menú de aplicaciones.", "Fatto: {0}. È anche nel menu delle applicazioni.", "Concluído: {0}. Também está no menu de aplicações.", "Klaar: {0}. Staat ook in het programmamenu.", "Hotovo: {0}. Najdete ho i v nabídce programů.", "Hotovo: {0}. Nájdete ho aj v ponuke programov.", "Готово: {0}. Він також є в меню програм.", "Готово: {0}. Есть и в меню программ.", "Tamam: {0}. Uygulama menüsünde de bulunur.", "完成：{0}。也可在应用菜单中找到。" },
        ["removed"] = new[] { "Odinstalowano: {0}", "Uninstalled: {0}", "Deinstalliert: {0}", "Désinstallé : {0}", "Desinstalado: {0}", "Disinstallato: {0}", "Desinstalado: {0}", "Verwijderd: {0}", "Odinstalováno: {0}", "Odinštalované: {0}", "Видалено: {0}", "Удалено: {0}", "Kaldırıldı: {0}", "已卸载：{0}" },
        ["failed"] = new[] { "Nie udało się zainstalować: {0}. Sprawdź internet i wolne miejsce, potem spróbuj ponownie.", "Could not install: {0}. Check your internet and free space, then try again.", "Installation fehlgeschlagen: {0}. Internet und freien Speicher prüfen und erneut versuchen.", "Installation impossible : {0}. Vérifiez Internet et l’espace libre, puis réessayez.", "No se pudo instalar: {0}. Comprueba internet y el espacio libre e inténtalo de nuevo.", "Installazione non riuscita: {0}. Controlla internet e lo spazio libero, poi riprova.", "Não foi possível instalar: {0}. Verifique a internet e o espaço livre e tente de novo.", "Installeren mislukt: {0}. Controleer internet en vrije ruimte en probeer opnieuw.", "Nepodařilo se nainstalovat: {0}. Zkontrolujte internet a volné místo a zkuste to znovu.", "Nepodarilo sa nainštalovať: {0}. Skontrolujte internet a voľné miesto a skúste znova.", "Не вдалося встановити: {0}. Перевірте інтернет і вільне місце, потім спробуйте ще раз.", "Не удалось установить: {0}. Проверьте интернет и свободное место и попробуйте снова.", "Kurulamadı: {0}. İnterneti ve boş alanı kontrol edip tekrar dene.", "安装失败：{0}。请检查网络和可用空间后重试。" },
        ["damaged"] = new[] { "Plik nie zgadza się z wydaniem, więc go nie zainstalowano: {0}", "The file does not match the release, so it was not installed: {0}", "Die Datei stimmt nicht mit der Veröffentlichung überein und wurde nicht installiert: {0}", "Le fichier ne correspond pas à la version publiée, il n’a pas été installé : {0}", "El archivo no coincide con la versión publicada y no se ha instalado: {0}", "Il file non corrisponde alla versione pubblicata e non è stato installato: {0}", "O ficheiro não corresponde à versão publicada e não foi instalado: {0}", "Het bestand komt niet overeen met de uitgave en is niet geïnstalleerd: {0}", "Soubor neodpovídá vydání, proto nebyl nainstalován: {0}", "Súbor nezodpovedá vydaniu, preto nebol nainštalovaný: {0}", "Файл не збігається з випуском, тому його не встановлено: {0}", "Файл не совпадает с выпуском, поэтому не установлен: {0}", "Dosya sürümle eşleşmiyor, bu yüzden kurulmadı: {0}", "文件与发布版本不符，未安装：{0}" },
        ["noStart"] = new[] { "Nie udało się uruchomić: {0}", "Could not start: {0}", "Start fehlgeschlagen: {0}", "Démarrage impossible : {0}", "No se pudo iniciar: {0}", "Avvio non riuscito: {0}", "Não foi possível iniciar: {0}", "Starten mislukt: {0}", "Nepodařilo se spustit: {0}", "Nepodarilo sa spustiť: {0}", "Не вдалося запустити: {0}", "Не удалось запустить: {0}", "Başlatılamadı: {0}", "无法启动：{0}" },
        ["selfReady"] = new[] { "Nowa wersja menedżera jest gotowa. Włączy się przy następnym uruchomieniu.", "A new version of the manager is ready. It will start next time you open it.", "Eine neue Version des Managers ist bereit und startet beim nächsten Öffnen.", "Une nouvelle version du gestionnaire est prête. Elle démarrera à la prochaine ouverture.", "Hay una versión nueva del gestor. Se usará la próxima vez que lo abras.", "È pronta una nuova versione del gestore. Partirà alla prossima apertura.", "Há uma versão nova do gestor. Será usada na próxima abertura.", "Er staat een nieuwe versie van de beheerder klaar. Die start de volgende keer.", "Nová verze správce je připravena. Spustí se při příštím otevření.", "Nová verzia správcu je pripravená. Spustí sa pri ďalšom otvorení.", "Нова версія менеджера готова. Вона ввімкнеться під час наступного запуску.", "Новая версия менеджера готова. Включится при следующем запуске.", "Yöneticinin yeni sürümü hazır. Bir sonraki açılışta çalışacak.", "管理器新版本已就绪，下次启动时生效。" },
        ["settings"] = new[] { "Ustawienia", "Settings", "Einstellungen", "Paramètres", "Ajustes", "Impostazioni", "Definições", "Instellingen", "Nastavení", "Nastavenia", "Налаштування", "Настройки", "Ayarlar", "设置" },
        ["language"] = new[] { "Język", "Language", "Sprache", "Langue", "Idioma", "Lingua", "Idioma", "Taal", "Jazyk", "Jazyk", "Мова", "Язык", "Dil", "语言" },
        ["sysLang"] = new[] { "Język systemu", "System language", "Systemsprache", "Langue du système", "Idioma del sistema", "Lingua di sistema", "Idioma do sistema", "Systeemtaal", "Jazyk systému", "Jazyk systému", "Мова системи", "Язык системы", "Sistem dili", "系统语言" },
        ["auto"] = new[] { "System", "System", "System", "Système", "Sistema", "Sistema", "Sistema", "Systeem", "Systém", "Systém", "Система", "Система", "Sistem", "系统" },
        ["light"] = new[] { "Jasny", "Light", "Hell", "Clair", "Claro", "Chiaro", "Claro", "Licht", "Světlý", "Svetlý", "Світла", "Светлая", "Açık", "浅色" },
        ["dark"] = new[] { "Ciemny", "Dark", "Dunkel", "Sombre", "Oscuro", "Scuro", "Escuro", "Donker", "Tmavý", "Tmavý", "Темна", "Тёмная", "Koyu", "深色" },
        ["feedback"] = new[] { "Prześlij uwagi", "Send feedback", "Feedback senden", "Donner votre avis", "Enviar comentarios", "Invia feedback", "Enviar feedback", "Feedback sturen", "Poslat zpětnou vazbu", "Poslať spätnú väzbu", "Надіслати відгук", "Отправить отзыв", "Geri bildirim gönder", "发送反馈" },
        ["empty"] = new[] { "Brak wyników. Spróbuj innej nazwy.", "No matches. Try another name.", "Keine Treffer.", "Aucun résultat.", "Sin resultados.", "Nessun risultato.", "Sem resultados.", "Geen resultaten.", "Žádné výsledky.", "Žiadne výsledky.", "Нічого не знайдено.", "Ничего не найдено.", "Sonuç yok.", "没有结果" },
        ["ok"] = new[] { "OK", "OK", "OK", "OK", "OK", "OK", "OK", "OK", "OK", "OK", "OK", "OK", "Tamam", "确定" },
    };
}
