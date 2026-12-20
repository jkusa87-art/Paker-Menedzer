namespace Paker.Core.Assistant;

/// <summary>Shared pilot labels and exact local command phrases; no translation service required.</summary>
public sealed record AssistantWords(string Title, string Advisor, string Guide, string Executor, string Command, string Run,
    string Help, string Unknown, string Confirm, string Offline)
{
    public static AssistantWords For(string code) => All.TryGetValue(code, out var row) ? row : All["en"];
    public static bool IsSupported(string code) => All.ContainsKey(code);
    private static readonly Dictionary<string, AssistantWords> All = new(StringComparer.Ordinal)
    {
        ["pl"] = new("Asystent Paker","Doradca","Przewodnik","Wykonawca","Polecenie","Wykonaj","pomoc","Nie rozpoznano polecenia lub jest niedostępne.","Otworzyć okno rozpakowywania?","Pilotaż tekstowy • offline"),
        ["en"] = new("Paker Assistant","Advisor","Guide","Executor","Command","Run","help","Unknown or unavailable command.","Open the extraction dialog?","Text pilot • offline"),
        ["de"] = new("Paker-Assistent","Berater","Anleitung","Ausführen","Befehl","Start","hilfe","Unbekannter oder nicht verfügbarer Befehl.","Entpackdialog öffnen?","Textpilot • offline"),
        ["fr"] = new("Assistant Paker","Conseiller","Guide","Exécution","Commande","Exécuter","aide","Commande inconnue ou indisponible.","Ouvrir la fenêtre d’extraction ?","Pilote texte • hors ligne"),
        ["es"] = new("Asistente Paker","Asesor","Guía","Ejecutor","Comando","Ejecutar","ayuda","Comando desconocido o no disponible.","¿Abrir el diálogo de extracción?","Piloto de texto • sin conexión"),
        ["it"] = new("Assistente Paker","Consulente","Guida","Esecuzione","Comando","Esegui","aiuto","Comando sconosciuto o non disponibile.","Aprire la finestra di estrazione?","Pilota testuale • offline"),
        ["pt"] = new("Assistente Paker","Conselheiro","Guia","Executor","Comando","Executar","ajuda","Comando desconhecido ou indisponível.","Abrir a janela de extração?","Piloto de texto • offline"),
        ["nl"] = new("Paker-assistent","Adviseur","Gids","Uitvoerder","Opdracht","Uitvoeren","help","Onbekende of niet beschikbare opdracht.","Dialoog voor uitpakken openen?","Tekstpilot • offline"),
        ["cs"] = new("Asistent Paker","Poradce","Průvodce","Vykonavatel","Příkaz","Spustit","nápověda","Neznámý nebo nedostupný příkaz.","Otevřít dialog rozbalení?","Textový pilot • offline"),
        ["sk"] = new("Asistent Paker","Poradca","Sprievodca","Vykonávateľ","Príkaz","Spustiť","pomoc","Neznámy alebo nedostupný príkaz.","Otvoriť dialóg rozbalenia?","Textový pilot • offline"),
        ["uk"] = new("Асистент Paker","Порадник","Посібник","Виконавець","Команда","Виконати","допомога","Невідома або недоступна команда.","Відкрити вікно розпакування?","Текстовий пілот • офлайн"),
        ["ru"] = new("Помощник Paker","Советник","Руководство","Исполнитель","Команда","Выполнить","помощь","Неизвестная или недоступная команда.","Открыть окно распаковки?","Текстовый пилот • офлайн"),
        ["tr"] = new("Paker Asistanı","Danışman","Rehber","Uygulayıcı","Komut","Çalıştır","yardım","Bilinmeyen veya kullanılamayan komut.","Çıkarma penceresi açılsın mı?","Metin pilotu • çevrimdışı"),
        ["zh"] = new("Paker 助手","顾问","向导","执行","命令","运行","帮助","未知或不可用的命令。","打开解压窗口？","文本试用 • 离线")
    };
}
